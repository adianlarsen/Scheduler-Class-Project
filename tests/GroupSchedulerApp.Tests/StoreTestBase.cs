using System.Text.Json;
using GroupSchedulerApp.Data;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Repositories;

namespace GroupSchedulerApp.Tests;

// Shared setup for tests that need a real JSON store in a temporary folder.
public abstract class StoreTestBase : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "GroupSchedulerTests", Guid.NewGuid().ToString("N"));

    protected readonly JsonDataStore Store;

    protected StoreTestBase()
    {
        Store = new JsonDataStore(Path.Combine(_directory, "scheduler.json"));
    }

    protected User CreateUser(string name)
    {
        return Store.Update(data =>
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

    protected Group CreateGroup(string name, params User[] members)
    {
        var group = new Group { Name = name };
        foreach (var member in members)
            group.Members.Add(member);

        return new GroupRepository(Store).Save(group);
    }

    protected TaskItem CreateTask(Group group, params User[] members)
    {
        var task = new TaskItem { GroupId = group.Id, Name = "Write intro" };
        foreach (var member in members)
            task.Members.Add(member);

        return new TaskRepository(Store).Save(task);
    }

    // A time on December 5, 2026 (or another day in December).
    protected static DateTime At(int hour, int minute = 0, int day = 5) =>
        new DateTime(2026, 12, day, hour, minute, 0);

    // Lets tests read the properties of anonymous objects that controllers return.
    protected static JsonElement Json(object? value) =>
        JsonSerializer.SerializeToElement(value);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }
}