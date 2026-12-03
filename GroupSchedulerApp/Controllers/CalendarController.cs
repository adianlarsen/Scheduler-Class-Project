using GroupSchedulerApp.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Controllers;

// Request used to edit an existing meeting.
public record UpdateMeetingRequest(
    string Title,
    DateTime Start,
    DateTime End
);

// Request used to edit an existing work session.
public record UpdateWorkSessionRequest(
    DateTime Start,
    DateTime End
);

[ApiController]
[Route("api/calendar")]
public class CalendarController : ControllerBase
{
    private readonly CalendarRepository _calendar;

    public CalendarController(CalendarRepository calendar)
    {
        _calendar = calendar;
    }

    // Retrieve a user's calendar for a particular date range.
    [HttpGet("user/{userId}")]
    public IActionResult GetCalendar(
        int userId,
        [FromQuery] DateTime start,
        [FromQuery] DateTime end)
    {
        if (!_calendar.UserExists(userId))
        {
            return NotFound("User not found.");
        }

        if (start == default || end <= start)
        {
            return BadRequest("Invalid date range.");
        }

        var events = _calendar.GetUserCalendar(
            userId,
            start,
            end
        );

        return Ok(events);
    }

    // Retrieve all groups belonging to a user.
    [HttpGet("/api/users/{userId}/groups")]
    public IActionResult GetUserGroups(int userId)
    {
        if (!_calendar.UserExists(userId))
        {
            return NotFound("User not found.");
        }

        var groups = _calendar.FindGroupsByUser(userId)
            .Select(g => new
            {
                g.Id,
                g.Name,
                memberCount = g.Members.Count
            });

        return Ok(groups);
    }

    // Retrieve personal busy blocks.
    [HttpGet("/api/schedules/user/{userId}")]
    public IActionResult GetUserSchedule(int userId)
    {
        if (!_calendar.UserExists(userId))
        {
            return NotFound("User not found.");
        }

        var schedule = _calendar.FindScheduleByUser(userId);

        if (schedule == null)
        {
            return Ok(new
            {
                userId,
                busyBlocks = Array.Empty<object>()
            });
        }

        return Ok(new
        {
            schedule.Id,
            schedule.UserId,
            schedule.BusyBlocks
        });
    }

    // Retrieve a group's meetings.
    [HttpGet("/api/schedules/group/{groupId}/meetings")]
    public IActionResult GetGroupMeetings(int groupId)
    {
        if (!_calendar.GroupExists(groupId))
        {
            return NotFound("Group not found.");
        }

        return Ok(_calendar.FindMeetingsByGroup(groupId));
    }

    // Retrieve a group's work sessions.
    [HttpGet("/api/work-sessions/group/{groupId}")]
    public IActionResult GetGroupWorkSessions(int groupId)
    {
        if (!_calendar.GroupExists(groupId))
        {
            return NotFound("Group not found.");
        }

        var sessions = _calendar
            .FindWorkSessionsByGroup(groupId)
            .Select(w => new
            {
                w.Id,
                w.TaskItemId,
                w.Start,
                w.End,
                members = w.Members.Select(m => new
                {
                    m.Id,
                    m.Name
                })
            });

        return Ok(sessions);
    }

    // Edit a meeting.
    [HttpPut("/api/schedules/meetings/{meetingId}")]
    public IActionResult UpdateMeeting(
        int meetingId,
        UpdateMeetingRequest request)
    {
        try
        {
            var meeting = _calendar.UpdateMeeting(
                meetingId,
                request.Title,
                request.Start,
                request.End
            );

            if (meeting == null)
            {
                return NotFound("Meeting not found.");
            }

            return Ok(meeting);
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

    // Delete a meeting.
    [HttpDelete("/api/schedules/meetings/{meetingId}")]
    public IActionResult DeleteMeeting(int meetingId)
    {
        if (!_calendar.DeleteMeeting(meetingId))
        {
            return NotFound("Meeting not found.");
        }

        return NoContent();
    }

    // Edit a work session.
    [HttpPut("/api/work-sessions/{sessionId}")]
    public IActionResult UpdateWorkSession(
        int sessionId,
        UpdateWorkSessionRequest request)
    {
        try
        {
            var session = _calendar.UpdateWorkSession(
                sessionId,
                request.Start,
                request.End
            );

            if (session == null)
            {
                return NotFound("Work session not found.");
            }

            return Ok(new
            {
                session.Id,
                session.TaskItemId,
                session.Start,
                session.End
            });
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

    // Delete a work session.
    [HttpDelete("/api/work-sessions/{sessionId}")]
    public IActionResult DeleteWorkSession(int sessionId)
    {
        if (!_calendar.DeleteWorkSession(sessionId))
        {
            return NotFound("Work session not found.");
        }

        return NoContent();
    }
}