using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Data;
using GroupSchedulerApp.Importers;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Tests;

public class ClassTimesTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "GroupSchedulerTests", Guid.NewGuid().ToString("N"));

    private readonly JsonDataStore _store;

    public ClassTimesTests()
    {
        _store = new JsonDataStore(Path.Combine(_directory, "scheduler.json"));
    }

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

    private SchedulesController Controller() =>
        new SchedulesController(new ScheduleRepository(_store), new MeetingRepository(_store));

    // December 1, 2026 is a Tuesday, so Monday and Wednesday classes
    // meet on December 2, 7, and 9 in this range.
    private static ClassTimesRequest Request(int userId, params string[] days) =>
        new(userId,
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 9),
            new List<ClassMeetingRequest>
            {
                new("Software Engineering", days.ToList(), "10:00", "10:50")
            });

    // ---------- ClassScheduleBuilder ----------

    [Fact]
    public void BuildBusyBlocks_CreatesABlockForEachMeetingDay()
    {
        var meeting = new ClassMeeting(
            "Software Engineering",
            new List<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Wednesday },
            new TimeOnly(10, 0),
            new TimeOnly(10, 50));

        var blocks = ClassScheduleBuilder.BuildBusyBlocks(
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 9), new[] { meeting });

        Assert.Equal(3, blocks.Count);
        Assert.Equal(new DateTime(2026, 12, 2, 10, 0, 0), blocks[0].Start);
        Assert.Equal(new DateTime(2026, 12, 2, 10, 50, 0), blocks[0].End);
        Assert.Equal(new DateTime(2026, 12, 7, 10, 0, 0), blocks[1].Start);
        Assert.Equal(new DateTime(2026, 12, 9, 10, 0, 0), blocks[2].Start);
    }

    [Fact]
    public void TryParseDay_AcceptsFullNamesAndAbbreviations()
    {
        Assert.True(ClassScheduleBuilder.TryParseDay("Monday", out var monday));
        Assert.Equal(DayOfWeek.Monday, monday);

        Assert.True(ClassScheduleBuilder.TryParseDay("wed", out var wednesday));
        Assert.Equal(DayOfWeek.Wednesday, wednesday);

        Assert.False(ClassScheduleBuilder.TryParseDay("Funday", out _));
        Assert.False(ClassScheduleBuilder.TryParseDay("Mo", out _));
    }

    [Fact]
    public void TryParseTime_AcceptsTwentyFourHourTimes()
    {
        Assert.True(ClassScheduleBuilder.TryParseTime("9:30", out var morning));
        Assert.Equal(new TimeOnly(9, 30), morning);

        Assert.True(ClassScheduleBuilder.TryParseTime("14:15", out var afternoon));
        Assert.Equal(new TimeOnly(14, 15), afternoon);

        Assert.False(ClassScheduleBuilder.TryParseTime("25:00", out _));
        Assert.False(ClassScheduleBuilder.TryParseTime("noon", out _));
    }

    // ---------- ImportClassTimes ----------

    [Fact]
    public void ImportClassTimes_SavesBlocksAndDoesNotDuplicateOnASecondImport()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();

        var first = controller.ImportClassTimes(Request(ada.Id, "Mon", "Wed"));
        var second = controller.ImportClassTimes(Request(ada.Id, "Mon", "Wed"));

        Assert.IsType<OkObjectResult>(first);
        Assert.IsType<OkObjectResult>(second);

        var saved = new ScheduleRepository(_store).FindByUser(ada.Id);
        Assert.NotNull(saved);
        Assert.Equal(3, saved!.BusyBlocks.Count);
    }

    [Fact]
    public void ImportClassTimes_KeepsTheUsersExistingBusyTimes()
    {
        var ada = CreateUser("Ada");
        var schedules = new ScheduleRepository(_store);

        schedules.SaveForUser(ada.Id, new List<TimeBlock>
        {
            new TimeBlock
            {
                Start = new DateTime(2026, 12, 3, 9, 0, 0),
                End = new DateTime(2026, 12, 3, 10, 0, 0)
            }
        });

        Controller().ImportClassTimes(Request(ada.Id, "Mon", "Wed"));

        Assert.Equal(4, schedules.FindByUser(ada.Id)!.BusyBlocks.Count);
    }

    [Fact]
    public void ImportClassTimes_RejectsBadInput()
    {
        var ada = CreateUser("Ada");
        var controller = Controller();

        var badDay = controller.ImportClassTimes(Request(ada.Id, "Funday"));
        var noDays = controller.ImportClassTimes(Request(ada.Id));
        var unknownUser = controller.ImportClassTimes(Request(999, "Mon"));

        var backwardsClass = controller.ImportClassTimes(new ClassTimesRequest(
            ada.Id, new DateTime(2026, 12, 1), new DateTime(2026, 12, 9),
            new List<ClassMeetingRequest>
            {
                new("Software Engineering", new List<string> { "Mon" }, "11:00", "10:00")
            }));

        var backwardsSemester = controller.ImportClassTimes(new ClassTimesRequest(
            ada.Id, new DateTime(2026, 12, 9), new DateTime(2026, 12, 1),
            new List<ClassMeetingRequest>
            {
                new("Software Engineering", new List<string> { "Mon" }, "10:00", "10:50")
            }));

        var noClasses = controller.ImportClassTimes(new ClassTimesRequest(
            ada.Id, new DateTime(2026, 12, 1), new DateTime(2026, 12, 9),
            new List<ClassMeetingRequest>()));

        Assert.IsType<BadRequestObjectResult>(badDay);
        Assert.IsType<BadRequestObjectResult>(noDays);
        Assert.IsType<BadRequestObjectResult>(unknownUser);
        Assert.IsType<BadRequestObjectResult>(backwardsClass);
        Assert.IsType<BadRequestObjectResult>(backwardsSemester);
        Assert.IsType<BadRequestObjectResult>(noClasses);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}