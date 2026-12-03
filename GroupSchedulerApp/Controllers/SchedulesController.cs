using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;
using GroupSchedulerApp.Importers;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Controllers;

// Request for importing busy times or calendar files.
public record ImportScheduleRequest(
    int UserId,
    List<TimeBlock>? BusyBlocks,
    string? IcsContent
);

// Request for creating a group meeting.
public record CreateMeetingRequest(
    int GroupId,
    string Title,
    DateTime Start,
    DateTime End
);

// Represents a recurring class.
public record ClassMeetingRequest(
    string Name,
    List<string> Days,
    string StartTime,
    string EndTime
);

// Request for importing a semester of classes.
public record ClassTimesRequest(
    int UserId,
    DateTime SemesterStart,
    DateTime SemesterEnd,
    List<ClassMeetingRequest> Classes
);

// Handles schedule imports, recurring classes,
// group meetings and common availability.
[ApiController]
[Route("api/schedules")]
public class SchedulesController : ControllerBase
{
    private readonly ScheduleRepository _schedules;
    private readonly MeetingRepository _meetings;

    public SchedulesController(
        ScheduleRepository schedules,
        MeetingRepository meetings)
    {
        _schedules = schedules;
        _meetings = meetings;
    }

    // Import a calendar file or manually entered busy blocks.
    // POST /api/schedules/import
    [HttpPost("import")]
    public IActionResult ImportSchedule(
        ImportScheduleRequest request)
    {
        List<TimeBlock> blocks;

        if (request.UserId <= 0)
        {
            return BadRequest("A valid user ID is required.");
        }

        // Parse an uploaded ICS calendar.
        if (!string.IsNullOrWhiteSpace(request.IcsContent))
        {
            try
            {
                blocks = ScheduleImporter.ParseSchedule(
                    request.IcsContent
                );
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // Otherwise, use manually entered busy blocks.
        else if (request.BusyBlocks != null)
        {
            blocks = request.BusyBlocks;
        }
        else
        {
            return BadRequest(
                "Send busy blocks or calendar (.ics) text."
            );
        }

        try
        {
            var saved = _schedules.SaveForUser(
                request.UserId,
                blocks
            );

            return Ok(saved);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // Convert recurring class times into busy blocks.
    // Existing busy blocks are preserved.
    // POST /api/schedules/class-times
    [HttpPost("class-times")]
    public IActionResult ImportClassTimes(
        ClassTimesRequest request)
    {
        if (request.UserId <= 0)
        {
            return BadRequest("A valid user ID is required.");
        }

        if (request.SemesterStart == default ||
            request.SemesterEnd == default)
        {
            return BadRequest(
                "The semester start and end dates are required."
            );
        }

        var first = request.SemesterStart.Date;
        var last = request.SemesterEnd.Date;

        if (last < first)
        {
            return BadRequest(
                "The semester end date must not precede the start date."
            );
        }

        if ((last - first).TotalDays > 366)
        {
            return BadRequest(
                "The semester can be at most one year long."
            );
        }

        if (request.Classes == null ||
            request.Classes.Count == 0)
        {
            return BadRequest("Add at least one class.");
        }

        var meetings = new List<ClassMeeting>();

        // Validate each submitted class.
        foreach (var item in request.Classes)
        {
            if (item == null)
            {
                return BadRequest("Invalid class information.");
            }

            var label = string.IsNullOrWhiteSpace(item.Name)
                ? "A class"
                : item.Name.Trim();

            var days = new List<DayOfWeek>();

            foreach (var text in item.Days ?? new List<string>())
            {
                if (!ClassScheduleBuilder.TryParseDay(
                    text, out var day))
                {
                    return BadRequest(
                        $"\"{text}\" is not a day of the week."
                    );
                }

                if (!days.Contains(day))
                {
                    days.Add(day);
                }
            }

            if (days.Count == 0)
            {
                return BadRequest(
                    $"{label} needs at least one meeting day."
                );
            }

            if (!ClassScheduleBuilder.TryParseTime(
                    item.StartTime, out var start) ||
                !ClassScheduleBuilder.TryParseTime(
                    item.EndTime, out var end))
            {
                return BadRequest(
                    $"{label} needs valid start and end times."
                );
            }

            if (end <= start)
            {
                return BadRequest(
                    $"{label} must end after it starts."
                );
            }

            meetings.Add(
                new ClassMeeting(label, days, start, end)
            );
        }

        // Generate recurring busy blocks for the semester.
        var newBlocks = ClassScheduleBuilder.BuildBusyBlocks(
            first,
            last,
            meetings
        );

        // Retrieve existing busy blocks.
        var existing = _schedules
            .FindByUser(request.UserId)?.BusyBlocks
            ?? new List<TimeBlock>();

        // Prevent duplicate time blocks.
        var known = existing
            .Select(b => (b.Start, b.End))
            .ToHashSet();

        var added = newBlocks
            .Where(b => known.Add((b.Start, b.End)))
            .ToList();

        try
        {
            var saved = _schedules.SaveForUser(
                request.UserId,
                existing.Concat(added).ToList()
            );

            return Ok(new
            {
                saved.Id,
                saved.UserId,
                blocksAdded = added.Count,
                totalBlocks = saved.BusyBlocks.Count
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // Create a new group meeting.
    // POST /api/schedules/meetings
    [HttpPost("meetings")]
    public IActionResult AddMeeting(
        CreateMeetingRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest("Meeting title is required.");
        }

        if (request.Start == default ||
            request.End <= request.Start)
        {
            return BadRequest(
                "The meeting end must be after the start."
            );
        }

        // Retrieve the group's existing schedules.
        var schedules = _schedules.FindByGroup(
            request.GroupId
        );

        if (schedules == null)
        {
            return NotFound("Group not found.");
        }

        // Check for personal commitments, existing meetings
        // and work sessions before creating the meeting.
        var busyByMember = BuildBusyBlocks(
            request.GroupId,
            schedules
        );

        var range = new TimeBlock
        {
            Start = request.Start,
            End = request.End
        };

        var free = FindCommonAvailability(
            busyByMember,
            range
        );

        bool available =
            free.Count == 1 &&
            free[0].Start == request.Start &&
            free[0].End == request.End;

        if (!available)
        {
            return Conflict(
                "The selected meeting time conflicts with " +
                "an existing schedule, meeting or work session."
            );
        }

        try
        {
            var saved = _meetings.SaveMeeting(
                new Meeting
                {
                    GroupId = request.GroupId,
                    Title = request.Title.Trim(),
                    Start = request.Start,
                    End = request.End
                }
            );

            return StatusCode(201, saved);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // Retrieve common availability for a group.
    // GET /api/schedules/group/{groupId}/availability
    [HttpGet("group/{groupId}/availability")]
    public IActionResult GetCommonAvailability(
        int groupId,
        [FromQuery] DateTime start,
        [FromQuery] DateTime end,
        [FromQuery] int minMinutes = 0)
    {
        if (start == default || end == default)
        {
            return BadRequest(
                "The start and end dates are required."
            );
        }

        if (end <= start)
        {
            return BadRequest(
                "The end of the range must be after the start."
            );
        }

        if (minMinutes < 0)
        {
            return BadRequest(
                "Minimum duration cannot be negative."
            );
        }

        var schedules = _schedules.FindByGroup(groupId);

        if (schedules == null)
        {
            return NotFound("Group not found.");
        }

        // Combine all sources of unavailable time.
        var busyByMember = BuildBusyBlocks(
            groupId,
            schedules
        );

        var range = new TimeBlock
        {
            Start = start,
            End = end
        };

        // Filter results by the requested minimum duration.
        var free = FindCommonAvailability(
            busyByMember,
            range
        )
        .Where(b =>
            (b.End - b.Start).TotalMinutes >= minMinutes)
        .ToList();

        return Ok(new
        {
            groupId,
            start,
            end,
            schedulesCounted = schedules.Count,
            freeBlocks = free
        });
    }

    // Combine personal schedules, group meetings
    // and work sessions into one collection.
    private List<IEnumerable<TimeBlock>> BuildBusyBlocks(
        int groupId,
        List<Schedule> schedules)
    {
        // Personal busy times.
        var busyByMember = schedules
            .Select(s => (IEnumerable<TimeBlock>)s.BusyBlocks)
            .ToList();

        // Existing group meetings.
        var meetingBlocks = _meetings
            .ForGroupMembers(groupId)
            .Select(m => new TimeBlock
            {
                Start = m.Start,
                End = m.End
            })
            .ToList();

        busyByMember.Add(meetingBlocks);

        // Existing work sessions involving group members.
        var workSessionBlocks = _meetings
            .FindWorkSessionsForGroupMembers(groupId)
            .Select(w => new TimeBlock
            {
                Start = w.Start,
                End = w.End
            })
            .ToList();

        busyByMember.Add(workSessionBlocks);

        return busyByMember;
    }

    // Find the time blocks shared by all group members.
    // Sort busy intervals and identify gaps between them.
    public static List<TimeBlock> FindCommonAvailability(
        IEnumerable<IEnumerable<TimeBlock>> busyByMember,
        TimeBlock range)
    {
        var allBusy = busyByMember
            .SelectMany(blocks => blocks)
            .Where(b =>
                b.Start < range.End &&
                b.End > range.Start)
            .OrderBy(b => b.Start)
            .ToList();

        var free = new List<TimeBlock>();

        var cursor = range.Start;

        foreach (var block in allBusy)
        {
            // A gap exists before the next busy block.
            if (block.Start > cursor)
            {
                free.Add(new TimeBlock
                {
                    Start = cursor,
                    End = block.Start
                });
            }

            // Move past the current busy block.
            if (block.End > cursor)
            {
                cursor = block.End;
            }

            // Stop when the search range has been covered.
            if (cursor >= range.End)
            {
                break;
            }
        }

        // Include any remaining available time.
        if (cursor < range.End)
        {
            free.Add(new TimeBlock
            {
                Start = cursor,
                End = range.End
            });
        }

        return free;
    }

    // Add an individual commitment without replacing the schedule.
    [HttpPost("user/{userId:int}/blocks")]
    public IActionResult AddBlock(
        int userId,
        TimeBlock block)
    {
        return ChangeBlock(userId, null, block);
    }

    // Edit an existing personal commitment.
    [HttpPut("user/{userId:int}/blocks/{id:guid}")]
    public IActionResult EditBlock(
        int userId,
        Guid id,
        TimeBlock block)
    {
        return ChangeBlock(userId, id, block);
    }

    // Delete an individual personal commitment.
    [HttpDelete("user/{userId:int}/blocks/{id:guid}")]
    public IActionResult DeleteBlock(
        int userId,
        Guid id)
    {
        return ChangeBlock(userId, id, null);
    }

    // Shared response handling for personal schedule operations.
    private IActionResult ChangeBlock(
        int userId,
        Guid? id,
        TimeBlock? block)
    {
        try
        {
            var result = _schedules.ChangeBlock(
                userId,
                id,
                block
            );

            if (block == null)
                return NoContent();

            if (id.HasValue)
                return Ok(result);

            return StatusCode(201, result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }


    // Preview an imported calendar without saving anything.
    // POST /api/schedules/import/preview
    [HttpPost("import/preview")]
    public IActionResult PreviewCalendar(
        ImportScheduleRequest request)
    {
        if (request.UserId <= 0)
            return BadRequest("A valid user ID is required.");

        if (string.IsNullOrWhiteSpace(request.IcsContent))
            return BadRequest("Select a calendar file.");

        if (request.IcsContent.Length > 5000000)
            return BadRequest("The calendar file is too large.");

        try
        {
            var blocks = ScheduleImporter.ParseSchedule(
                request.IcsContent
            );

            if (blocks.Count == 0)
            {
                return BadRequest(
                    "No usable scheduled events were found."
                );
            }

            var existing = _schedules
                .FindByUser(request.UserId)?.BusyBlocks
                ?? new List<TimeBlock>();

            var known = existing
                .Select(b => (
                    b.Start,
                    b.End,
                    Title: (b.Title ?? "")
                        .Trim()
                        .ToUpperInvariant()
                ))
                .ToHashSet();

            var preview = blocks.Select(block =>
            {
                var title = block.Title ?? "Imported Event";

                var key = (
                    block.Start,
                    block.End,
                    title.Trim().ToUpperInvariant()
                );

                bool duplicate = !known.Add(key);

                return new
                {
                    title,
                    block.Start,
                    block.End,
                    duplicate
                };
            }).ToList();

            return Ok(new
            {
                total = preview.Count,
                newEvents = preview.Count(e => !e.duplicate),
                duplicates = preview.Count(e => e.duplicate),
                events = preview
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    // Merge calendar events without replacing existing commitments.
    // POST /api/schedules/import/merge
    [HttpPost("import/merge")]
    public IActionResult MergeCalendar(
        ImportScheduleRequest request)
    {
        if (request.UserId <= 0)
            return BadRequest("A valid user ID is required.");

        if (string.IsNullOrWhiteSpace(request.IcsContent))
            return BadRequest("Select a calendar file.");

        if (request.IcsContent.Length > 5000000)
            return BadRequest("The calendar file is too large.");

        try
        {
            var blocks = ScheduleImporter.ParseSchedule(
                request.IcsContent
            );

            var result = _schedules.MergeCalendar(
                request.UserId,
                blocks
            );

            return Ok(new
            {
                added = result.Added,
                skipped = result.Skipped,
                total = result.Total
            });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

}
