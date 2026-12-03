using System.Net.Http.Headers;
using GroupSchedulerApp.Data;
using GroupSchedulerApp.Importers;
using GroupSchedulerApp.Repositories;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Models contain circular relationships, such as
        // Group.Members -> User.Groups. Skip back-references in API responses.
        // JsonDataStore separately preserves relationships in the saved file.
        options.JsonSerializerOptions.ReferenceHandler =
            System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

// All repositories share one store and one file-access lock.
builder.Services.AddSingleton<JsonDataStore>(_ =>
    new JsonDataStore(Path.Combine(
        builder.Environment.ContentRootPath,
        "App_Data",
        "scheduler.json")));

builder.Services.AddScoped<GroupRepository>();
builder.Services.AddScoped<MeetingRepository>();
builder.Services.AddScoped<TaskRepository>();
builder.Services.AddScoped<ScheduleRepository>();
builder.Services.AddScoped<UserRepository>();

// Canvas: the site URL and access token come from configuration
// (Canvas__BaseUrl and Canvas__AccessToken environment variables),
// never from code or scheduler.json.
builder.Services.AddHttpClient<CanvasImporter>(client =>
{
    var baseUrl = builder.Configuration["Canvas:BaseUrl"];
    var token = builder.Configuration["Canvas:AccessToken"];

    if (!string.IsNullOrWhiteSpace(baseUrl) &&
        Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var uri))
    {
        client.BaseAddress = uri;
    }

    if (!string.IsNullOrWhiteSpace(token))
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }
});

var app = builder.Build();

// The JSON file is created on the first successful storage update.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();
app.Run();