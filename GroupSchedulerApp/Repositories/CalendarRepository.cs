using GroupSchedulerApp.Data;
using GroupSchedulerApp.Models;

namespace GroupSchedulerApp.Repositories;

// Handles calendar queries and event management.
public class CalendarRepository
{
    private readonly JsonDataStore _store;

    public CalendarRepository(JsonDataStore store)
    {
        _store = store;
    }

    // Retrieve all groups belonging to a user.
    public List<Group> FindGroupsByUser(int userId)
    {
        return _store.Read(data =>
            data.Groups
                .Where(g => g.Members.Any(m => m.Id == userId))
                .OrderBy(g => g.Name)
                .ToList()
        );
    }

    // Check whether a user exists.
    public bool UserExists(int userId)
    {
        return _store.Read(data =>
            data.Users.Any(u => u.Id == userId)
        );
    }

    // Check whether a group exists.
    public bool GroupExists(int groupId)
    {
        return _store.Read(data =>
            data.Groups.Any(g => g.Id == groupId)
        );
    }

    // Retrieve a user's personal schedule.
    public Schedule? FindScheduleByUser(int userId)
    {
        return _store.Read(data =>
            data.Schedules.FirstOrDefault(
                s => s.UserId == userId
            )
        );
    }

    // Retrieve all meetings belonging to a group.
    public List<Meeting> FindMeetingsByGroup(int groupId)
    {
        return _store.Read(data =>
            data.Meetings
                .Where(m => m.GroupId == groupId)
                .OrderBy(m => m.Start)
                .ToList()
        );
    }

    // Retrieve work sessions associated with a group's tasks.
    public List<WorkSession> FindWorkSessionsByGroup(int groupId)
    {
        return _store.Read(data =>
        {
            var taskIds = data.Tasks
                .Where(t => t.GroupId == groupId)
                .Select(t => t.Id)
                .ToHashSet();

            return data.WorkSessions
                .Where(w => taskIds.Contains(w.TaskItemId))
                .OrderBy(w => w.Start)
                .ToList();
        });
    }

    // Combine personal schedules, meetings, work sessions
    // and task deadlines into a single calendar.
    public List<CalendarEvent> GetUserCalendar(
        int userId,
        DateTime start,
        DateTime end)
    {
        return _store.Read(data =>
        {
            var events = new List<CalendarEvent>();

            // Find every group containing this user.
            var groups = data.Groups
                .Where(g => g.Members.Any(m => m.Id == userId))
                .ToDictionary(g => g.Id);

            // Retrieve personal busy times.
            var schedule = data.Schedules
                .FirstOrDefault(s => s.UserId == userId);

            if (schedule != null)
            {
                int blockNumber = 0;

                foreach (var block in schedule.BusyBlocks)
                {
                    blockNumber++;

                    if (block.Start >= end || block.End <= start)
                    {
                        continue;
                    }

                    events.Add(new CalendarEvent
                    {
                        Id = blockNumber,
                        BlockId = block.BlockId,
                        Title = block.Title ?? "Personal Commitment",
                        EventType = "Busy",
                        Start = block.Start,
                        End = block.End,
                        Description = "Scheduled busy time"
                    });
                }
            }

            // Retrieve group meetings.
            foreach (var meeting in data.Meetings)
            {
                if (!groups.TryGetValue(
                    meeting.GroupId, out var group))
                {
                    continue;
                }

                if (meeting.Start >= end || meeting.End <= start)
                {
                    continue;
                }

                events.Add(new CalendarEvent
                {
                    Id = meeting.Id,
                    Title = meeting.Title,
                    EventType = "Meeting",
                    Start = meeting.Start,
                    End = meeting.End,
                    GroupId = group.Id,
                    GroupName = group.Name,
                    Participants = group.Members
                        .Select(m => m.Name)
                        .ToList()
                });
            }

            // Retrieve tasks and their deadlines.
            foreach (var task in data.Tasks)
            {
                if (!groups.TryGetValue(
                    task.GroupId, out var group))
                {
                    continue;
                }

                if (task.Date.HasValue &&
                    task.Date.Value >= start &&
                    task.Date.Value < end)
                {
                    events.Add(new CalendarEvent
                    {
                        Id = task.Id,
                        Title = task.Name,
                        EventType = "Task",
                        Start = task.Date.Value,
                        End = task.Date.Value,
                        GroupId = group.Id,
                        GroupName = group.Name,
                        TaskId = task.Id,
                        Description = task.Description,
                        Participants = task.Members
                            .Select(m => m.Name)
                            .ToList()
                    });
                }

                // Retrieve work sessions for this task.
                var sessions = data.WorkSessions
                    .Where(w =>
                        w.TaskItemId == task.Id &&
                        w.Members.Any(m => m.Id == userId) &&
                        w.Start < end &&
                        w.End > start);

                foreach (var session in sessions)
                {
                    events.Add(new CalendarEvent
                    {
                        Id = session.Id,
                        Title = task.Name,
                        EventType = "WorkSession",
                        Start = session.Start,
                        End = session.End,
                        GroupId = group.Id,
                        GroupName = group.Name,
                        TaskId = task.Id,
                        Description = "Scheduled work session",
                        Participants = session.Members
                            .Select(m => m.Name)
                            .ToList()
                    });
                }
            }

            return events
                .OrderBy(e => e.Start)
                .ToList();
        });
    }

    // Determine whether two time ranges overlap.
    private static bool Overlaps(
        DateTime firstStart,
        DateTime firstEnd,
        DateTime secondStart,
        DateTime secondEnd)
    {
        return firstStart < secondEnd &&
               firstEnd > secondStart;
    }

    // Check participant availability before editing events.
    internal static bool HasConflict(
        AppData data,
        HashSet<int> memberIds,
        DateTime start,
        DateTime end,
        int? excludedMeetingId = null,
        int? excludedSessionId = null)
    {
        // Personal schedule conflicts.
        bool busy = data.Schedules
            .Where(s => memberIds.Contains(s.UserId))
            .SelectMany(s => s.BusyBlocks)
            .Any(b => Overlaps(
                start, end, b.Start, b.End
            ));

        if (busy)
        {
            return true;
        }

        // Meetings in any group containing a participant.
        var groupIds = data.Groups
            .Where(g => g.Members.Any(
                m => memberIds.Contains(m.Id)))
            .Select(g => g.Id)
            .ToHashSet();

        bool meetingConflict = data.Meetings.Any(m =>
            m.Id != excludedMeetingId &&
            groupIds.Contains(m.GroupId) &&
            Overlaps(start, end, m.Start, m.End)
        );

        if (meetingConflict)
        {
            return true;
        }

        // Existing work sessions.
        return data.WorkSessions.Any(w =>
            w.Id != excludedSessionId &&
            w.Members.Any(m => memberIds.Contains(m.Id)) &&
            Overlaps(start, end, w.Start, w.End)
        );
    }

    // Update an existing meeting.
    public Meeting? UpdateMeeting(
        int meetingId,
        string title,
        DateTime start,
        DateTime end)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException(
                "Meeting title is required."
            );
        }

        if (start == default || end <= start)
        {
            throw new ArgumentException(
                "Enter a valid meeting time."
            );
        }

        return _store.Update<Meeting?>(data =>
        {
            var meeting = data.Meetings
                .FirstOrDefault(m => m.Id == meetingId);

            if (meeting == null)
            {
                return null;
            }

            var group = data.Groups
                .FirstOrDefault(g => g.Id == meeting.GroupId);

            if (group == null)
            {
                throw new ArgumentException(
                    "Meeting group does not exist."
                );
            }

            var memberIds = group.Members
                .Select(m => m.Id)
                .ToHashSet();

            if ((meeting.Start != start || meeting.End != end) &&
                HasConflict(
                    data,
                    memberIds,
                    start,
                    end,
                    excludedMeetingId: meetingId))
            {
                throw new InvalidOperationException(
                    "The selected time conflicts with another event."
                );
            }

            meeting.Title = title.Trim();
            meeting.Start = start;
            meeting.End = end;

            return meeting;
        });
    }

    // Delete an existing meeting.
    public bool DeleteMeeting(int meetingId)
    {
        return _store.Update(data =>
        {
            var meeting = data.Meetings
                .FirstOrDefault(m => m.Id == meetingId);

            if (meeting == null)
            {
                return false;
            }

            // Preserve tasks associated with the deleted meeting.
            foreach (var task in data.Tasks
                .Where(t => t.MeetingId == meetingId))
            {
                task.MeetingId = null;
            }

            data.Meetings.Remove(meeting);

            return true;
        });
    }

    // Update the time of an existing work session.
    public WorkSession? UpdateWorkSession(
        int sessionId,
        DateTime start,
        DateTime end)
    {
        if (start == default || end <= start)
        {
            throw new ArgumentException(
                "Enter a valid work session time."
            );
        }

        return _store.Update<WorkSession?>(data =>
        {
            var session = data.WorkSessions
                .FirstOrDefault(w => w.Id == sessionId);

            if (session == null)
            {
                return null;
            }

            var memberIds = session.Members
                .Select(m => m.Id)
                .ToHashSet();

            if (HasConflict(
                data,
                memberIds,
                start,
                end,
                excludedSessionId: sessionId))
            {
                throw new InvalidOperationException(
                    "The selected time conflicts with another event."
                );
            }

            session.Start = start;
            session.End = end;

            return session;
        });
    }

    // Delete a work session and remove user references.
    public bool DeleteWorkSession(int sessionId)
    {
        return _store.Update(data =>
        {
            var session = data.WorkSessions
                .FirstOrDefault(w => w.Id == sessionId);

            if (session == null)
            {
                return false;
            }

            foreach (var user in data.Users)
            {
                var references = user.WorkSessions
                    .Where(w => w.Id == sessionId)
                    .ToList();

                foreach (var reference in references)
                {
                    user.WorkSessions.Remove(reference);
                }
            }

            data.WorkSessions.Remove(session);

            return true;
        });
    }
}