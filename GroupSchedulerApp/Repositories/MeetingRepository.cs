using GroupSchedulerApp.Data;
using GroupSchedulerApp.Models;

namespace GroupSchedulerApp.Repositories;

// Saves meetings and work sessions using the shared JSON store.
public class MeetingRepository
{
    private readonly JsonDataStore _store;

    public MeetingRepository(JsonDataStore store) => _store = store;

    public Meeting SaveMeeting(Meeting meeting)
    {
        if (meeting.End <= meeting.Start)
            throw new ArgumentException("Meeting end must be after start.");

        return _store.Update(data =>
        {
            if (!data.Groups.Any(g => g.Id == meeting.GroupId))
                throw new ArgumentException("The group does not exist.");

            var people = data.Groups
                .Single(g => g.Id == meeting.GroupId)
                .Members
                .Select(m => m.Id)
                .ToHashSet();

            if (CalendarRepository.HasConflict(
                data,
                people,
                meeting.Start,
                meeting.End,
                excludedMeetingId: meeting.Id))
            {
                throw new InvalidOperationException(
                    "Meeting time is already booked."
                );
            }

            Meeting saved;

            if (meeting.Id == 0)
            {
                saved = new Meeting { Id = data.NextMeetingId++ };
                data.Meetings.Add(saved);
            }
            else
            {
                saved = data.Meetings.FirstOrDefault(m => m.Id == meeting.Id)
                    ?? throw new KeyNotFoundException("Meeting not found.");
            }

            saved.GroupId = meeting.GroupId;
            saved.Title = meeting.Title;
            saved.Start = meeting.Start;
            saved.End = meeting.End;

            meeting.Id = saved.Id;
            return saved;
        });
    }

    public List<Meeting> FindByGroup(int groupId) =>
        _store.Read(data => data.Meetings
            .Where(m => m.GroupId == groupId)
            .OrderBy(m => m.Start)
            .ToList());

    public Meeting? FindMeetingById(int id) =>
        _store.Read(data => data.Meetings.FirstOrDefault(m => m.Id == id));

    // Save replaces the full work-session member list.
    public WorkSession SaveWorkSession(WorkSession session)
    {
        if (session.End <= session.Start)
            throw new ArgumentException("Work session end must be after start.");

        return _store.Update(data =>
        {
            if (!data.Tasks.Any(t => t.Id == session.TaskItemId))
                throw new ArgumentException("The task does not exist.");

            var memberIds = session.Members.Select(u => u.Id).ToHashSet();
            var members = data.Users
                .Where(u => memberIds.Contains(u.Id)).ToList();

            if (members.Count != memberIds.Count)
                throw new ArgumentException("One or more users do not exist.");

            if (CalendarRepository.HasConflict(
                data,
                memberIds,
                session.Start,
                session.End,
                excludedSessionId: session.Id))
            {
                throw new InvalidOperationException(
                    "Work session time is already booked."
                );
            }

            WorkSession saved;

            if (session.Id == 0)
            {
                saved = new WorkSession { Id = data.NextWorkSessionId++ };
                data.WorkSessions.Add(saved);
            }
            else
            {
                saved = data.WorkSessions
                    .FirstOrDefault(w => w.Id == session.Id)
                    ?? throw new KeyNotFoundException("Work session not found.");
            }

            saved.TaskItemId = session.TaskItemId;
            saved.Start = session.Start;
            saved.End = session.End;
            saved.Members = members;

            // Keep User.WorkSessions consistent with WorkSession.Members.
            foreach (var user in data.Users)
            {
                foreach (var previous in user.WorkSessions
                    .Where(w => w.Id == saved.Id).ToList())
                {
                    user.WorkSessions.Remove(previous);
                }

                if (memberIds.Contains(user.Id))
                    user.WorkSessions.Add(saved);
            }

            session.Id = saved.Id;
            return saved;
        });
    }

    public List<WorkSession> FindWorkSessionsByTask(int taskItemId) =>
        _store.Read(data => data.WorkSessions
            .Where(w => w.TaskItemId == taskItemId)
            .OrderBy(w => w.Start)
            .ToList());

    // Retrieve work sessions involving any member of a group.
    public List<WorkSession> FindWorkSessionsForGroupMembers(int groupId)
    {
        return _store.Read(data =>
        {
            var group = data.Groups
                .FirstOrDefault(g => g.Id == groupId);

            if (group == null)
            {
                return new List<WorkSession>();
            }

            var memberIds = group.Members
                .Select(m => m.Id)
                .ToHashSet();

            return data.WorkSessions
                .Where(w => w.Members.Any(
                    m => memberIds.Contains(m.Id)))
                .OrderBy(w => w.Start)
                .ToList();
        });
    }

    // Retrieve meetings affecting selected participants
    // across all groups they belong to.
    public List<Meeting> ForMembers(IEnumerable<int> memberIds)
    {
        var people = memberIds.ToHashSet();

        return _store.Read(data =>
        {
            var groupIds = data.Groups
                .Where(g => g.Members.Any(
                    m => people.Contains(m.Id)))
                .Select(g => g.Id)
                .ToHashSet();

            return data.Meetings
                .Where(m => groupIds.Contains(m.GroupId))
                .OrderBy(m => m.Start)
                .ToList();
        });
    }

    // Retrieve meetings affecting any member of a group.
    public List<Meeting> ForGroupMembers(int groupId)
    {
        var memberIds = _store.Read(data =>
            data.Groups
                .Where(g => g.Id == groupId)
                .SelectMany(g => g.Members)
                .Select(m => m.Id)
                .ToList()
        );

        return ForMembers(memberIds);
    }

}
