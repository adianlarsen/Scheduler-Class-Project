using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Data;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;
using Microsoft.AspNetCore.Mvc;
using SchedulerTaskStatus = GroupSchedulerApp.Models.TaskStatus;

namespace GroupSchedulerApp.Tests;

// Calls the controllers directly with real repositories on a temporary JSON file,
// the same way RepositoryPersistenceTests works. Each test gets its own file.
public class ControllerTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "GroupSchedulerTests", Guid.NewGuid().ToString("N"));

    private readonly JsonDataStore _store;

    public ControllerTests()
    {
        _store = new JsonDataStore(Path.Combine(_directory, "scheduler.json"));
    }

    // ---------- Helpers ----------

    private User CreateUser(string name)
    {
        return _store.Update(data =>
        {
            var user = new User
            {
                Id = data.NextUserId++,
                Name = name,
                Email = $"{name}@example.com"
            };

            data.Users.Add(user);
            return user;
        });
    }

    private Group CreateGroup(params User[] members)
    {
        var group = new Group { Name = "Project Team" };
        foreach (var member in members)
            group.Members.Add(member);

        return new GroupRepository(_store).Save(group);
    }

    private TaskItem CreateTask(Group group, params User[] members)
    {
        var task = new TaskItem { GroupId = group.Id, Name = "Write intro" };
        foreach (var member in members)
            task.Members.Add(member);

        return new TaskRepository(_store).Save(task);
    }

    private GroupsController GroupsController() =>
        new GroupsController(new GroupRepository(_store));

    private TasksController TasksController() =>
        new TasksController(new TaskRepository(_store), new GroupRepository(_store));

    private SchedulesController SchedulesController() =>
        new SchedulesController(new ScheduleRepository(_store), new MeetingRepository(_store));

    private WorkSessionsController WorkSessionsController() =>
        new WorkSessionsController(
            new MeetingRepository(_store),
            new TaskRepository(_store),
            new ScheduleRepository(_store),
            new GroupRepository(_store));

    private static DateTime At(int hour, int minute = 0) =>
        new DateTime(2026, 12, 5, hour, minute, 0);

    // ---------- Users ----------

    [Fact]
    public void CreateUser_RejectsADuplicateEmail()
    {
        var controller = new UsersController(new UserRepository(_store));

        var first = controller.CreateUser(new CreateUserRequest("Ada", "ada@example.com"));
        var duplicate = controller.CreateUser(new CreateUserRequest("Ada Again", "ADA@example.com"));

        Assert.IsType<CreatedAtActionResult>(first);
        Assert.IsType<BadRequestObjectResult>(duplicate);
    }

    [Fact]
    public void GetUser_ReturnsNotFoundForAnUnknownUser()
    {
        var controller = new UsersController(new UserRepository(_store));

        Assert.IsType<NotFoundResult>(controller.GetUser(999));
    }

    // ---------- Groups ----------

    [Fact]
    public void CreateGroup_RequiresANameAndAnExistingUser()
    {
        var ada = CreateUser("Ada");
        var controller = GroupsController();

        var noName = controller.CreateGroup(new CreateGroupRequest("  ", ada.Id));
        var unknownUser = controller.CreateGroup(new CreateGroupRequest("Project Team", 999));
        var valid = controller.CreateGroup(new CreateGroupRequest("Project Team", ada.Id));

        Assert.IsType<BadRequestObjectResult>(noName);
        Assert.IsType<BadRequestObjectResult>(unknownUser);
        Assert.IsType<CreatedAtActionResult>(valid);
    }

    [Fact]
    public void JoinGroup_RejectsAnUnknownGroupAndAUserWhoAlreadyJoined()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var group = CreateGroup(ada);
        var controller = GroupsController();

        var unknownGroup = controller.JoinGroup(999, new MemberRequest(grace.Id));
        var firstJoin = controller.JoinGroup(group.Id, new MemberRequest(grace.Id));
        var secondJoin = controller.JoinGroup(group.Id, new MemberRequest(grace.Id));

        Assert.IsType<NotFoundObjectResult>(unknownGroup);
        Assert.IsType<OkResult>(firstJoin);
        Assert.IsType<BadRequestObjectResult>(secondJoin);
    }

    [Fact]
    public void RemoveMember_DoesNotRemoveTheLastMember()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup(ada);
        var controller = GroupsController();

        var result = controller.RemoveMember(group.Id, ada.Id);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    // ---------- Schedules and meetings ----------

    [Fact]
    public void ImportSchedule_RejectsMissingDataAndTextThatIsNotACalendar()
    {
        var ada = CreateUser("Ada");
        var controller = SchedulesController();

        var nothingSent = controller.ImportSchedule(new ImportScheduleRequest(ada.Id, null, null));
        var notACalendar = controller.ImportSchedule(new ImportScheduleRequest(ada.Id, null, "hello"));

        Assert.IsType<BadRequestObjectResult>(nothingSent);
        Assert.IsType<BadRequestObjectResult>(notACalendar);
    }

    [Fact]
    public void AddMeeting_RequiresATitleAndSavesAValidMeeting()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup(ada);
        var controller = SchedulesController();

        var noTitle = controller.AddMeeting(new CreateMeetingRequest(group.Id, " ", At(9), At(10)));
        var valid = controller.AddMeeting(new CreateMeetingRequest(group.Id, "Standup", At(9), At(10)));

        Assert.IsType<BadRequestObjectResult>(noTitle);
        Assert.Equal(201, Assert.IsType<ObjectResult>(valid).StatusCode);
    }

    [Fact]
    public void GetCommonAvailability_ValidatesTheRequestAndTheGroup()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup(ada);
        var controller = SchedulesController();

        var missingRange = controller.GetCommonAvailability(group.Id, default, default);
        var backwardsRange = controller.GetCommonAvailability(group.Id, At(12), At(8));
        var unknownGroup = controller.GetCommonAvailability(999, At(8), At(12));
        var valid = controller.GetCommonAvailability(group.Id, At(8), At(12));

        Assert.IsType<BadRequestObjectResult>(missingRange);
        Assert.IsType<BadRequestObjectResult>(backwardsRange);
        Assert.IsType<NotFoundObjectResult>(unknownGroup);
        Assert.IsType<OkObjectResult>(valid);
    }

    // ---------- Tasks ----------

    [Fact]
    public void AddTask_RejectsAnInvalidPriorityAndDefaultsToMedium()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup(ada);
        var controller = TasksController();

        var badPriority = controller.AddTask(new CreateTaskRequest(
            group.Id, "Write intro", null, null, "Urgent", 1, null, null));

        var noPriority = controller.AddTask(new CreateTaskRequest(
            group.Id, "Write intro", null, null, null, 1, null, new List<int> { ada.Id }));

        Assert.IsType<BadRequestObjectResult>(badPriority);

        var created = Assert.IsType<ObjectResult>(noPriority);
        Assert.Equal(201, created.StatusCode);
        Assert.Equal("Medium", Assert.IsType<TaskItem>(created.Value).Priority);
    }

    [Fact]
    public void AddTask_RejectsMembersWhoAreNotInTheGroup()
    {
        var ada = CreateUser("Ada");
        var outsider = CreateUser("Ben");
        var group = CreateGroup(ada);
        var controller = TasksController();

        var result = controller.AddTask(new CreateTaskRequest(
            group.Id, "Write intro", null, null, "High", 1, null, new List<int> { outsider.Id }));

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void UpdateStatus_OnlyAllowsOneColumnAtATime()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup(ada);
        var task = CreateTask(group, ada);
        var controller = TasksController();

        var skipped = controller.UpdateStatus(task.Id, new UpdateStatusRequest("Done"));
        var moved = controller.UpdateStatus(task.Id, new UpdateStatusRequest("In Progress"));
        var invalidName = controller.UpdateStatus(task.Id, new UpdateStatusRequest("Finished"));

        Assert.IsType<BadRequestObjectResult>(skipped);
        Assert.IsType<BadRequestObjectResult>(invalidName);

        var ok = Assert.IsType<OkObjectResult>(moved);
        Assert.Equal(SchedulerTaskStatus.InProgress, Assert.IsType<TaskItem>(ok.Value).Status);
    }

    [Fact]
    public void GetTaskBoard_ReturnsNotFoundForAnUnknownGroup()
    {
        var controller = TasksController();

        Assert.IsType<NotFoundObjectResult>(controller.GetTaskBoard(999));
    }

    // ---------- Work sessions ----------

    [Fact]
    public void ScheduleWorkSession_RejectsAnOverlapForTheSameMembersButAllowsBackToBack()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var group = CreateGroup(ada, grace);
        var task = CreateTask(group, ada, grace);
        var controller = WorkSessionsController();
        var both = new List<int> { ada.Id, grace.Id };

        var first = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(task.Id, At(13), At(14), both));
        var overlap = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(task.Id, At(13, 30), At(14, 30), both));
        var backToBack = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(task.Id, At(14), At(15), both));

        Assert.Equal(201, Assert.IsType<ObjectResult>(first).StatusCode);
        Assert.IsType<ConflictObjectResult>(overlap);
        Assert.Equal(201, Assert.IsType<ObjectResult>(backToBack).StatusCode);
    }

    [Fact]
    public void ScheduleWorkSession_AllowsTheSameTimeForDifferentMembers()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var group = CreateGroup(ada, grace);
        var task = CreateTask(group, ada, grace);
        var controller = WorkSessionsController();

        var adaSession = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(task.Id, At(13), At(14), new List<int> { ada.Id }));
        var graceSession = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(task.Id, At(13), At(14), new List<int> { grace.Id }));

        Assert.Equal(201, Assert.IsType<ObjectResult>(adaSession).StatusCode);
        Assert.Equal(201, Assert.IsType<ObjectResult>(graceSession).StatusCode);
    }

    [Fact]
    public void ScheduleWorkSession_RejectsAnUnknownTaskAndABackwardsTime()
    {
        var controller = WorkSessionsController();

        var unknownTask = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(999, At(13), At(14), null));
        var backwards = controller.ScheduleWorkSession(
            new CreateWorkSessionRequest(1, At(14), At(13), null));

        Assert.IsType<NotFoundObjectResult>(unknownTask);
        Assert.IsType<BadRequestObjectResult>(backwards);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}