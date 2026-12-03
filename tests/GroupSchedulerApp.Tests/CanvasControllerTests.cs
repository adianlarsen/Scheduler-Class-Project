using System.Net;
using System.Security.Claims;
using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Models;
using GroupSchedulerApp.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace GroupSchedulerApp.Tests;

// Tests the Canvas controller without connecting to Canvas.
public class CanvasControllerTests : IDisposable
{
    private readonly MemoryCache _cache =
        new MemoryCache(new MemoryCacheOptions());

    // Simulates a response from Canvas.
    private class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(
                new HttpResponseMessage(_status)
                {
                    Content = new StringContent(_body)
                });
        }
    }

    // Creates an HTTP client using the simulated response.
    private class TestClientFactory : IHttpClientFactory
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public TestClientFactory(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public HttpClient CreateClient(string name)
        {
            return new HttpClient(new StubHandler(_status, _body))
            {
                BaseAddress = new Uri("https://canvas.test/")
            };
        }
    }

    // Creates a controller with a simulated Canvas connection.
    private CanvasController CreateController(
        HttpStatusCode status,
        string body,
        bool connected = true)
    {
        var factory = new TestClientFactory(status, body);
        var authService = new CanvasAuthService(_cache);

        var context = new DefaultHttpContext();

        if (connected)
        {
            string connectionId = authService.CreateConnection(
                "fake-test-token",
                TimeSpan.FromMinutes(10));

            var claims = new[]
            {
                new Claim("CanvasConnectionId", connectionId)
            };

            context.User = new ClaimsPrincipal(
                new ClaimsIdentity(claims, "Test"));
        }

        return new CanvasController(factory, authService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = context
            }
        };
    }

    // Check that course information is returned correctly.
    [Fact]
    public async Task GetCourses_ReturnsTheCoursesFromCanvas()
    {
        var controller = CreateController(
            HttpStatusCode.OK,
            """
            [
                {
                    "id": 101,
                    "name": "Software Engineering",
                    "course_code": "CS 3450"
                }
            ]
            """);

        var result = await controller.GetCourses(
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);

        var courses = Assert.IsType<List<CanvasCourse>>(ok.Value);

        var course = Assert.Single(courses);

        Assert.Equal(101L, course.CanvasCourseId);
        Assert.Equal("Software Engineering", course.Name);
        Assert.Equal("CS 3450", course.CourseCode);
    }

    // Check what happens when the user hasn't connected Canvas.
    [Fact]
    public async Task GetCourses_Returns401WhenNotConnected()
    {
        var controller = CreateController(
            HttpStatusCode.OK, "[]", false);

        var result = await controller.GetCourses(
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    // Check what happens when Canvas rejects authorization.
    [Fact]
    public async Task GetCourses_Returns401WhenAuthorizationExpires()
    {
        var controller = CreateController(
            HttpStatusCode.Unauthorized, "{}");

        var result = await controller.GetCourses(
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    // Check what happens when Canvas denies access.
    [Fact]
    public async Task GetCourses_Returns403WhenAccessIsDenied()
    {
        var controller = CreateController(
            HttpStatusCode.Forbidden, "{}");

        var result = await controller.GetCourses(
            CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result);

        Assert.Equal(403, response.StatusCode);
    }

    // Check what happens when Canvas has a server error.
    [Fact]
    public async Task GetCourses_Returns502WhenCanvasFails()
    {
        var controller = CreateController(
            HttpStatusCode.InternalServerError, "{}");

        var result = await controller.GetCourses(
            CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result);

        Assert.Equal(502, response.StatusCode);
    }

    // Check that an empty course list is handled correctly.
    [Fact]
    public async Task GetCourses_ReturnsEmptyListWhenNoCoursesExist()
    {
        var controller = CreateController(
            HttpStatusCode.OK, "[]");

        var result = await controller.GetCourses(
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);

        var courses = Assert.IsType<List<CanvasCourse>>(ok.Value);

        Assert.Empty(courses);
    }

    // Check that courses missing required information are skipped.
    [Fact]
    public async Task GetCourses_SkipsCoursesThatAreMissingFields()
    {
        var controller = CreateController(
            HttpStatusCode.OK,
            """
            [
                {
                    "id": 5
                },
                {
                    "id": 6,
                    "name": "Databases",
                    "course_code": "CS 3810"
                }
            ]
            """);

        var result = await controller.GetCourses(
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);

        var courses = Assert.IsType<List<CanvasCourse>>(ok.Value);

        var course = Assert.Single(courses);

        Assert.Equal(6L, course.CanvasCourseId);
    }

    // Check what happens when Canvas returns invalid JSON.
    [Fact]
    public async Task GetCourses_Returns502ForInvalidJson()
    {
        var controller = CreateController(
            HttpStatusCode.OK, "Invalid JSON");

        var result = await controller.GetCourses(
            CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result);

        Assert.Equal(502, response.StatusCode);
    }

    public void Dispose()
    {
        _cache.Dispose();
    }
}
