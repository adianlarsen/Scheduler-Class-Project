using GroupSchedulerApp.Data;
using GroupSchedulerApp.Repositories;
using GroupSchedulerApp.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using System.Security.Claims;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Register controllers and prevent circular JSON references.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler =
            System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

// All repositories share one JSON data store.
builder.Services.AddSingleton<JsonDataStore>(_ =>
    new JsonDataStore(Path.Combine(
        builder.Environment.ContentRootPath,
        "App_Data",
        "scheduler.json"
    ))
);

// Register existing repositories.
builder.Services.AddScoped<GroupRepository>();
builder.Services.AddScoped<MeetingRepository>();
builder.Services.AddScoped<ScheduleRepository>();
builder.Services.AddScoped<TaskRepository>();
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<CalendarRepository>();

// Register temporary server-side Canvas storage.
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<CanvasAuthService>();

// Canvas configuration.
const string canvasBaseUrl = "https://snow.instructure.com";

var clientId = builder.Configuration["Canvas:ClientId"];
var clientSecret = builder.Configuration["Canvas:ClientSecret"];

bool canvasConfigured =
    !string.IsNullOrWhiteSpace(clientId) &&
    !string.IsNullOrWhiteSpace(clientSecret);

// Register the HTTP client used for Canvas API requests.
builder.Services.AddHttpClient("Canvas", client =>
{
    client.BaseAddress = new Uri(canvasBaseUrl + "/");
    client.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false
    });

// Register authentication cookies.
var authentication = builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme =
            CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.Cookie.Name = "GroupScheduler.Canvas";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        options.ExpireTimeSpan = TimeSpan.FromMinutes(55);
        options.SlidingExpiration = false;

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = 401;
            return Task.CompletedTask;
        };
    });

// Only register Canvas OAuth when credentials are available.
// The rest of the application can run without Canvas.
if (canvasConfigured)
{
    authentication.AddOAuth("Canvas", options =>
    {
        options.ClientId = clientId!;
        options.ClientSecret = clientSecret!;

        options.CallbackPath = "/signin-canvas";

        options.AuthorizationEndpoint =
            canvasBaseUrl + "/login/oauth2/auth";

        options.TokenEndpoint =
            canvasBaseUrl + "/login/oauth2/token";

        options.SignInScheme =
            CookieAuthenticationDefaults.AuthenticationScheme;

        // Request permission to read the user's courses.
        options.Scope.Add("url:GET|/api/v1/courses");

        // Keep tokens out of authentication cookies.
        options.SaveTokens = false;

        options.Events = new OAuthEvents
        {
            OnCreatingTicket = context =>
            {
                if (string.IsNullOrWhiteSpace(context.AccessToken))
                {
                    throw new InvalidOperationException(
                        "Canvas did not return an access token."
                    );
                }

                var authService = context.HttpContext
                    .RequestServices
                    .GetRequiredService<CanvasAuthService>();

                var response = context.TokenResponse
                    .Response?.RootElement;

                if (response is not JsonElement tokenData ||
                    !tokenData.TryGetProperty("user", out var user) ||
                    !user.TryGetProperty("id", out var id))
                {
                    throw new InvalidOperationException(
                        "Canvas did not return user information."
                    );
                }

                string canvasUserId = id.ToString();

                string name = user.TryGetProperty(
                    "name", out var userName
                )
                    ? userName.GetString() ?? "Canvas User"
                    : "Canvas User";

                var lifetime = TimeSpan.FromMinutes(55);

                if (tokenData.TryGetProperty(
                        "expires_in", out var expiration) &&
                    expiration.TryGetInt32(out int seconds))
                {
                    if (seconds <= 0)
                    {
                        throw new InvalidOperationException(
                            "Canvas authorization has expired."
                        );
                    }

                    lifetime = TimeSpan.FromSeconds(
                        Math.Min(seconds, 3300)
                    );
                }

                string connectionId =
                    authService.CreateConnection(
                        context.AccessToken,
                        lifetime
                    );

                context.Identity!.AddClaim(
                    new Claim(
                        ClaimTypes.NameIdentifier,
                        canvasUserId
                    )
                );

                context.Identity.AddClaim(
                    new Claim(ClaimTypes.Name, name)
                );

                context.Identity.AddClaim(
                    new Claim(
                        "CanvasConnectionId",
                        connectionId
                    )
                );

                return Task.CompletedTask;
            },

            OnRemoteFailure = context =>
            {
                context.HandleResponse();

                context.Response.Redirect(
                    "/index.html?canvas=error"
                );

                return Task.CompletedTask;
            }
        };
    });
}

builder.Services.AddAuthorization();

var app = builder.Build();

// Assign permanent IDs to existing personal commitments.
var storeForMigration =
    app.Services.GetRequiredService<JsonDataStore>();

if (storeForMigration.Read(data =>
    data.Schedules.Any(s =>
        s.BusyBlocks.Any(b => b.BlockId == Guid.Empty))))
{
    storeForMigration.Update(data =>
    {
        foreach (var block in data.Schedules
            .SelectMany(s => s.BusyBlocks))
        {
            if (block.BlockId == Guid.Empty)
                block.BlockId = Guid.NewGuid();
        }
    });
}

// Serve frontend files.
app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

// Authentication must run before authorization.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();