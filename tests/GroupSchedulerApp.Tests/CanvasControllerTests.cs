using System.Net;
using GroupSchedulerApp.Controllers;
using GroupSchedulerApp.Importers;
using GroupSchedulerApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace GroupSchedulerApp.Tests;

// Uses a fake HTTP handler, so these tests never contact Canvas.
public class CanvasControllerTests
{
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
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body)
            });
    }

    private static IConfiguration Configured() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Canvas:BaseUrl"] = "https://canvas.test",
                ["Canvas:AccessToken"] = "test-token"
            })
            .Build();

    private static CanvasController CreateController(
        HttpStatusCode status, string body, IConfiguration configuration)
    {
        var client = new HttpClient(new StubHandler(status, body))
        {
            BaseAddress = new Uri("https://canvas.test/")
        };

        return new CanvasController(new CanvasImporter(client), configuration);
    }

    [Fact]
    public async Task GetCourses_ReturnsTheCoursesFromCanvas()
    {
        var controller = CreateController(
            HttpStatusCode.OK,
            "[{\"id\":101,\"name\":\"Software Engineering\",\"course_code\":\"CS 3450\"}]",
            Configured());

        var result = await controller.GetCourses(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var courses = Assert.IsType<List<CanvasCourse>>(ok.Value);
        var course = Assert.Single(courses);
        Assert.Equal(101L, course.CanvasCourseId);
        Assert.Equal("Software Engineering", course.Name);
        Assert.Equal("CS 3450", course.CourseCode);
    }

    [Fact]
    public async Task GetCourses_Returns502WhenCanvasRejectsTheToken()
    {
        var controller = CreateController(
            HttpStatusCode.Unauthorized, "{}", Configured());

        var result = await controller.GetCourses(CancellationToken.None);

        Assert.Equal(502, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task GetCourses_Returns503WhenCanvasIsNotConfigured()
    {
        var empty = new ConfigurationBuilder().Build();
        var controller = CreateController(HttpStatusCode.OK, "[]", empty);

        var result = await controller.GetCourses(CancellationToken.None);

        Assert.Equal(503, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task GetCourses_SkipsCoursesThatAreMissingFields()
    {
        // Canvas can return restricted courses that have an id but no name.
        var controller = CreateController(
            HttpStatusCode.OK,
            "[{\"id\":5},{\"id\":6,\"name\":\"Databases\",\"course_code\":\"CS 3810\"}]",
            Configured());

        var result = await controller.GetCourses(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var courses = Assert.IsType<List<CanvasCourse>>(ok.Value);
        var course = Assert.Single(courses);
        Assert.Equal(6L, course.CanvasCourseId);
    }
}