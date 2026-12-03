using System.Security.Claims;
using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace GroupSchedulerApp.Tests;

public class AuthTests
{
    private static IConfiguration Configuration(bool configured) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(configured
                ? new Dictionary<string, string?>
                {
                    ["Canvas:ClientId"] = "client-id",
                    ["Canvas:ClientSecret"] = "client-secret"
                }
                : new Dictionary<string, string?>())
            .Build();

    private static CanvasAuthService CreateService() =>
        new CanvasAuthService(new MemoryCache(new MemoryCacheOptions()));

    private static AuthController Controller(bool configured) =>
        new AuthController(Configuration(configured), CreateService())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    private static ClaimsPrincipal UserWithConnection(string connectionId) =>
        new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim("CanvasConnectionId", connectionId) }, "test"));

    [Fact]
    public void Status_ReportsWhetherCanvasIsConfigured()
    {
        var notConfigured = Assert.IsType<OkObjectResult>(Controller(false).Status());
        var configured = Assert.IsType<OkObjectResult>(Controller(true).Status());

        var first = System.Text.Json.JsonSerializer.SerializeToElement(notConfigured.Value);
        Assert.False(first.GetProperty("configured").GetBoolean());
        Assert.False(first.GetProperty("connected").GetBoolean());

        var second = System.Text.Json.JsonSerializer.SerializeToElement(configured.Value);
        Assert.True(second.GetProperty("configured").GetBoolean());
        Assert.False(second.GetProperty("connected").GetBoolean());
    }

    [Fact]
    public void Login_Returns503WhenCanvasIsNotConfigured()
    {
        var result = Controller(false).Login();

        Assert.Equal(503, Assert.IsType<ObjectResult>(result).StatusCode);
        Assert.IsType<ChallengeResult>(Controller(true).Login());
    }

    [Fact]
    public async Task Logout_RequiresTheRequestedWithHeader()
    {
        var result = await Controller(true).Logout();

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void CanvasAuthService_KeepsTheTokenOnTheServerUntilItIsRemoved()
    {
        var service = CreateService();
        var connectionId = service.CreateConnection("secret-token", TimeSpan.FromMinutes(5));
        var user = UserWithConnection(connectionId);

        Assert.True(service.IsConnected(user));
        Assert.Equal("secret-token", service.GetAccessToken(user));

        service.RemoveConnection(user);

        Assert.False(service.IsConnected(user));
        Assert.False(service.IsConnected(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Fact]
    public void CanvasAuthService_ExpiresConnections()
    {
        var service = CreateService();
        var connectionId = service.CreateConnection("secret-token", TimeSpan.FromMilliseconds(1));

        Thread.Sleep(100);

        Assert.False(service.IsConnected(UserWithConnection(connectionId)));
    }
}