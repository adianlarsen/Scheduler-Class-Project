using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Tests;

public class ScheduleEditingTests : StoreTestBase
{
    private const string Calendar =
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
        "BEGIN:VEVENT\r\nDTSTART:20261203T090000\r\nDTEND:20261203T100000\r\nSUMMARY:Biology\r\nEND:VEVENT\r\n" +
        "BEGIN:VEVENT\r\nDTSTART:20261204T090000\r\nDTEND:20261204T100000\r\nSUMMARY:Chemistry\r\nEND:VEVENT\r\n" +
        "END:VCALENDAR\r\n";

    private SchedulesController Controller() =>
        new SchedulesController(new ScheduleRepository(Store), new MeetingRepository(Store));

    private static TimeBlock Block(string title, int startHour, int endHour) =>
        new TimeBlock { Title = title, Start = At(startHour), End = At(endHour) };

    private TimeBlock AddBlock(SchedulesController controller, int userId, TimeBlock block)
    {
        var result = controller.AddBlock(userId, block);
        return Assert.IsType<TimeBlock>(Assert.IsType<ObjectResult>(result).Value);
    }

    // ---------- Personal commitments ----------

    [Fact]
    public void AddBlock_SavesACommitmentWithADefaultTitle()
    {
        var ada = CreateUser("Ada");

        var result = Controller().AddBlock(
            ada.Id, new TimeBlock { Start = At(9), End = At(10) });

        var created = Assert.IsType<ObjectResult>(result);
        Assert.Equal(201, created.StatusCode);

        var block = Assert.IsType<TimeBlock>(created.Value);
        Assert.Equal("Personal Commitment", block.Title);
        Assert.NotEqual(Guid.Empty, block.BlockId);
    }

    [Fact]
    public void AddBlock_RejectsOverlapsBadTimesAndUnknownUsers()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();

        var first = controller.AddBlock(ada.Id, Block("Gym", 9, 10));
        var overlap = controller.AddBlock(
            ada.Id, new TimeBlock { Title = "Study", Start = At(9, 30), End = At(10, 30) });
        var backToBack = controller.AddBlock(ada.Id, Block("Study", 10, 11));
        var backwards = controller.AddBlock(ada.Id, Block("Broken", 15, 14));
        var unknownUser = controller.AddBlock(999, Block("Gym", 9, 10));

        Assert.Equal(201, Assert.IsType<ObjectResult>(first).StatusCode);
        Assert.IsType<ConflictObjectResult>(overlap);
        Assert.Equal(201, Assert.IsType<ObjectResult>(backToBack).StatusCode);
        Assert.IsType<BadRequestObjectResult>(backwards);
        Assert.IsType<NotFoundObjectResult>(unknownUser);
    }

    [Fact]
    public void EditBlock_CanExtendACommitmentWithoutConflictingWithItself()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();
        var created = AddBlock(controller, ada.Id, Block("Gym", 9, 10));

        var edited = controller.EditBlock(
            ada.Id,
            created.BlockId,
            new TimeBlock { Title = "Gym", Start = At(9), End = At(10, 30) });

        var block = Assert.IsType<TimeBlock>(Assert.IsType<OkObjectResult>(edited).Value);
        Assert.Equal(created.BlockId, block.BlockId);
        Assert.Equal(At(10, 30), block.End);

        var unknown = controller.EditBlock(ada.Id, Guid.NewGuid(), Block("Gym", 9, 10));
        Assert.IsType<NotFoundObjectResult>(unknown);
    }

    [Fact]
    public void DeleteBlock_RemovesTheCommitment()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();
        var created = AddBlock(controller, ada.Id, Block("Gym", 9, 10));

        var deleted = controller.DeleteBlock(ada.Id, created.BlockId);
        var deletedAgain = controller.DeleteBlock(ada.Id, created.BlockId);

        Assert.IsType<NoContentResult>(deleted);
        Assert.IsType<NotFoundObjectResult>(deletedAgain);
        Assert.Empty(new ScheduleRepository(Store).FindByUser(ada.Id)!.BusyBlocks);
    }

    // ---------- Meeting conflicts ----------

    [Fact]
    public void AddMeeting_RejectsATimeThatConflictsWithAMembersCommitment()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var group = CreateGroup("Project Team", ada, grace);
        var controller = Controller();

        AddBlock(controller, grace.Id, Block("Class", 10, 11));

        var conflict = controller.AddMeeting(
            new CreateMeetingRequest(group.Id, "Standup", At(10, 30), At(11, 30)));
        var backToBack = controller.AddMeeting(
            new CreateMeetingRequest(group.Id, "Standup", At(11), At(12)));

        Assert.IsType<ConflictObjectResult>(conflict);
        Assert.Equal(201, Assert.IsType<ObjectResult>(backToBack).StatusCode);
    }

    [Fact]
    public void AddMeeting_RejectsAConflictWithAMeetingInAnotherGroup()
    {
        var ada = CreateUser("Ada");
        var grace = CreateUser("Grace");
        var ben = CreateUser("Ben");
        var groupOne = CreateGroup("Team One", ada, grace);
        var groupTwo = CreateGroup("Team Two", ada, ben);
        var controller = Controller();

        var first = controller.AddMeeting(
            new CreateMeetingRequest(groupOne.Id, "Team One sync", At(13), At(14)));
        var overlap = controller.AddMeeting(
            new CreateMeetingRequest(groupTwo.Id, "Team Two sync", At(13, 30), At(14, 30)));
        var afterwards = controller.AddMeeting(
            new CreateMeetingRequest(groupTwo.Id, "Team Two sync", At(14), At(15)));

        Assert.Equal(201, Assert.IsType<ObjectResult>(first).StatusCode);
        Assert.IsType<ConflictObjectResult>(overlap);
        Assert.Equal(201, Assert.IsType<ObjectResult>(afterwards).StatusCode);
    }

    // ---------- Calendar import preview and merge ----------

    [Fact]
    public void PreviewCalendar_ValidatesTheRequest()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();

        var noUser = controller.PreviewCalendar(new ImportScheduleRequest(0, null, Calendar));
        var blank = controller.PreviewCalendar(new ImportScheduleRequest(ada.Id, null, " "));
        var noEvents = controller.PreviewCalendar(new ImportScheduleRequest(
            ada.Id, null, "BEGIN:VCALENDAR\r\nEND:VCALENDAR\r\n"));

        Assert.IsType<BadRequestObjectResult>(noUser);
        Assert.IsType<BadRequestObjectResult>(blank);
        Assert.IsType<BadRequestObjectResult>(noEvents);
    }

    [Fact]
    public void MergeCalendar_AddsNewEventsAndSkipsRepeatedImports()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();
        var request = new ImportScheduleRequest(ada.Id, null, Calendar);

        var first = Assert.IsType<OkObjectResult>(controller.MergeCalendar(request));
        var second = Assert.IsType<OkObjectResult>(controller.MergeCalendar(request));
        var preview = Assert.IsType<OkObjectResult>(controller.PreviewCalendar(request));

        Assert.Equal(2, Json(first.Value).GetProperty("added").GetInt32());

        var again = Json(second.Value);
        Assert.Equal(0, again.GetProperty("added").GetInt32());
        Assert.Equal(2, again.GetProperty("skipped").GetInt32());
        Assert.Equal(2, again.GetProperty("total").GetInt32());

        var previewJson = Json(preview.Value);
        Assert.Equal(0, previewJson.GetProperty("newEvents").GetInt32());
        Assert.Equal(2, previewJson.GetProperty("duplicates").GetInt32());
    }

    [Fact]
    public void MergeCalendar_RejectsUnknownUsersAndMissingFiles()
    {
        var controller = Controller();

        var unknownUser = controller.MergeCalendar(new ImportScheduleRequest(999, null, Calendar));
        var noFile = controller.MergeCalendar(new ImportScheduleRequest(1, null, null));
        var noUserId = controller.MergeCalendar(new ImportScheduleRequest(0, null, Calendar));

        Assert.IsType<NotFoundObjectResult>(unknownUser);
        Assert.IsType<BadRequestObjectResult>(noFile);
        Assert.IsType<BadRequestObjectResult>(noUserId);
    }
}