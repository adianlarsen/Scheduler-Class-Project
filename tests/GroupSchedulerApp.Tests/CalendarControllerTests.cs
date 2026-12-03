using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Tests;

public class CalendarControllerTests : StoreTestBase
{
    private CalendarController Controller() =>
        new CalendarController(new CalendarRepository(Store));

    private Meeting CreateMeeting(Group group, int startHour, int endHour) =>
        new MeetingRepository(Store).SaveMeeting(new Meeting
        {
            GroupId = group.Id,
            Title = "Standup",
            Start = At(startHour),
            End = At(endHour)
        });

    private WorkSession CreateSession(TaskItem task, User member, int startHour, int endHour) =>
        new MeetingRepository(Store).SaveWorkSession(new WorkSession
        {
            TaskItemId = task.Id,
            Start = At(startHour),
            End = At(endHour),
            Members = new List<User> { new User { Id = member.Id } }
        });

    [Fact]
    public void GetCalendar_ValidatesTheUserAndTheDateRange()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();

        var unknownUser = controller.GetCalendar(999, At(0), At(23));
        var noStart = controller.GetCalendar(ada.Id, default, At(23));
        var backwards = controller.GetCalendar(ada.Id, At(12), At(8));
        var valid = controller.GetCalendar(ada.Id, At(0), At(23));

        Assert.IsType<NotFoundObjectResult>(unknownUser);
        Assert.IsType<BadRequestObjectResult>(noStart);
        Assert.IsType<BadRequestObjectResult>(backwards);
        Assert.IsType<OkObjectResult>(valid);
    }

    [Fact]
    public void GetCalendar_CombinesCommitmentsMeetingsAndWorkSessions()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var task = CreateTask(group, ada);

        new ScheduleRepository(Store).ChangeBlock(
            ada.Id, null, new TimeBlock { Title = "Gym", Start = At(7), End = At(8) });
        CreateMeeting(group, 9, 10);
        CreateSession(task, ada, 13, 14);

        var result = Controller().GetCalendar(ada.Id, At(0), At(23));

        var events = Assert.IsType<List<CalendarEvent>>(
            Assert.IsType<OkObjectResult>(result).Value);

        Assert.Equal(3, events.Count);
        Assert.Contains(events, e => e.Title == "Gym");
        Assert.Contains(events, e => e.Title == "Standup");
    }

    [Fact]
    public void GetUserGroups_ListsTheUsersGroupsWithMemberCounts()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        CreateGroup("Project Team", ada, grace);
        var controller = Controller();

        var result = controller.GetUserGroups(ada.Id);
        var unknownUser = controller.GetUserGroups(999);

        var groups = Json(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(1, groups.GetArrayLength());
        Assert.Equal(2, groups[0].GetProperty("memberCount").GetInt32());
        Assert.IsType<NotFoundObjectResult>(unknownUser);
    }

    [Fact]
    public void UpdateMeeting_ChecksTheTimeTheTitleAndConflicts()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var group = CreateGroup("Project Team", ada, grace);
        var meeting = CreateMeeting(group, 9, 10);
        var controller = Controller();

        new ScheduleRepository(Store).ChangeBlock(
            grace.Id, null, new TimeBlock { Title = "Class", Start = At(13), End = At(14) });

        var moved = controller.UpdateMeeting(
            meeting.Id, new UpdateMeetingRequest("Standup", At(11), At(12)));
        var conflict = controller.UpdateMeeting(
            meeting.Id, new UpdateMeetingRequest("Standup", At(13, 30), At(14, 30)));
        var blankTitle = controller.UpdateMeeting(
            meeting.Id, new UpdateMeetingRequest(" ", At(11), At(12)));
        var backwards = controller.UpdateMeeting(
            meeting.Id, new UpdateMeetingRequest("Standup", At(12), At(11)));
        var unknown = controller.UpdateMeeting(
            999, new UpdateMeetingRequest("Standup", At(11), At(12)));

        var updated = Assert.IsType<Meeting>(Assert.IsType<OkObjectResult>(moved).Value);
        Assert.Equal(At(11), updated.Start);
        Assert.IsType<ConflictObjectResult>(conflict);
        Assert.IsType<BadRequestObjectResult>(blankTitle);
        Assert.IsType<BadRequestObjectResult>(backwards);
        Assert.IsType<NotFoundObjectResult>(unknown);
    }

    [Fact]
    public void DeleteMeeting_RemovesItButKeepsTheTasksThatPointedAtIt()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var meeting = CreateMeeting(group, 9, 10);
        var tasks = new TaskRepository(Store);
        var task = tasks.Save(new TaskItem
        {
            GroupId = group.Id,
            Name = "Prepare",
            MeetingId = meeting.Id
        });
        var controller = Controller();

        var deleted = controller.DeleteMeeting(meeting.Id);
        var deletedAgain = controller.DeleteMeeting(meeting.Id);

        Assert.IsType<NoContentResult>(deleted);
        Assert.IsType<NotFoundObjectResult>(deletedAgain);
        Assert.Null(tasks.FindById(task.Id)!.MeetingId);
    }

    [Fact]
    public void UpdateWorkSession_ChecksConflictsAndTimes()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var task = CreateTask(group, ada);
        var first = CreateSession(task, ada, 13, 14);
        CreateSession(task, ada, 15, 16);
        var controller = Controller();

        var conflict = controller.UpdateWorkSession(
            first.Id, new UpdateWorkSessionRequest(At(15, 30), At(16, 30)));
        var backwards = controller.UpdateWorkSession(
            first.Id, new UpdateWorkSessionRequest(At(14), At(13)));
        var unknown = controller.UpdateWorkSession(
            999, new UpdateWorkSessionRequest(At(13), At(14)));
        var moved = controller.UpdateWorkSession(
            first.Id, new UpdateWorkSessionRequest(At(14), At(15)));

        Assert.IsType<ConflictObjectResult>(conflict);
        Assert.IsType<BadRequestObjectResult>(backwards);
        Assert.IsType<NotFoundObjectResult>(unknown);
        Assert.IsType<OkObjectResult>(moved);
    }

    [Fact]
    public void DeleteWorkSession_RemovesTheSession()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var task = CreateTask(group, ada);
        var session = CreateSession(task, ada, 13, 14);
        var controller = Controller();

        var deleted = controller.DeleteWorkSession(session.Id);
        var deletedAgain = controller.DeleteWorkSession(session.Id);

        Assert.IsType<NoContentResult>(deleted);
        Assert.IsType<NotFoundObjectResult>(deletedAgain);
    }
}