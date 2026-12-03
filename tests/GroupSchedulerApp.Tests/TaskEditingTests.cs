using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;
using Microsoft.AspNetCore.Mvc;
using SchedulerTaskStatus = GroupSchedulerApp.Models.TaskStatus;

namespace GroupSchedulerApp.Tests;

public class TaskEditingTests : StoreTestBase
{
    private TasksController Controller() =>
        new TasksController(new TaskRepository(Store), new GroupRepository(Store));

    private static TaskItem AddTask(
        TasksController controller, Group group, string name, params User[] members)
    {
        var result = controller.AddTask(new CreateTaskRequest(
            group.Id, name, null, null, "Medium", 1, null,
            members.Select(m => m.Id).ToList()));

        return Assert.IsType<TaskItem>(Assert.IsType<ObjectResult>(result).Value);
    }

    [Fact]
    public void GetTask_ReturnsTheTaskOrNotFound()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var task = CreateTask(group, ada);
        var controller = Controller();

        Assert.IsType<OkObjectResult>(controller.GetTask(task.Id));
        Assert.IsType<NotFoundObjectResult>(controller.GetTask(999));
    }

    [Fact]
    public void EditTask_UpdatesTheTaskDetails()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var group = CreateGroup("Project Team", ada, grace);
        var controller = Controller();
        var task = AddTask(controller, group, "Write intro", ada);

        var edited = controller.EditTask(task.Id, new CreateTaskRequest(
            group.Id, " Write the intro ", "Two pages", At(0), "high", 3.0, null,
            new List<int> { ada.Id, grace.Id }));

        var updated = Assert.IsType<TaskItem>(Assert.IsType<OkObjectResult>(edited).Value);
        Assert.Equal("Write the intro", updated.Name);
        Assert.Equal("High", updated.Priority);
        Assert.Equal(3.0, updated.EstimatedHours);
        Assert.Equal(2, updated.Members.Count);
    }

    [Fact]
    public void EditTask_ReturnsNotFoundForAnUnknownTask()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);

        var result = Controller().EditTask(999, new CreateTaskRequest(
            group.Id, "Write intro", null, null, "Low", 1.0, null, null));

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public void DeleteTask_RemovesTheTaskAndReportsMissingOnes()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var task = CreateTask(group, ada);
        var controller = Controller();

        var deleted = controller.DeleteTask(task.Id);
        var deletedAgain = controller.DeleteTask(task.Id);

        Assert.IsType<NoContentResult>(deleted);
        Assert.IsType<NotFoundObjectResult>(deletedAgain);
    }

    [Fact]
    public void UpdateStatus_AcceptsFriendlySpellingsAndMovesBackOneColumn()
    {
        var ada = CreateUser("Ada");
        var group = CreateGroup("Project Team", ada);
        var task = CreateTask(group, ada);
        var controller = Controller();

        var forward = controller.UpdateStatus(task.Id, new UpdateStatusRequest("in-progress"));
        var back = controller.UpdateStatus(task.Id, new UpdateStatusRequest("To Do"));

        Assert.IsType<OkObjectResult>(forward);

        var moved = Assert.IsType<TaskItem>(Assert.IsType<OkObjectResult>(back).Value);
        Assert.Equal(SchedulerTaskStatus.ToDo, moved.Status);
    }
}