using System.Net;
using GroupSchedulerApp.Importers;

namespace GroupSchedulerApp.Tests;

// Uses a fake HTTP handler, so these tests never contact Canvas.
public class CanvasImporterTests
{
    // Returns the given pages in order and records every request it receives.
    private class PagedHandler : HttpMessageHandler
    {
        private readonly Queue<(string Body, string? Link)> _pages;

        public List<string> Urls { get; } = new();

        public PagedHandler(params (string Body, string? Link)[] pages)
        {
            _pages = new Queue<(string Body, string? Link)>(pages);
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.ToString());

            var (body, link) = _pages.Dequeue();
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body)
            };

            if (link != null)
                response.Headers.TryAddWithoutValidation("Link", link);

            return Task.FromResult(response);
        }
    }

    private static CanvasImporter CreateImporter(PagedHandler handler) =>
        new CanvasImporter(new HttpClient(handler)
        {
            BaseAddress = new Uri("https://canvas.test/")
        });

    [Fact]
    public async Task GetCoursesAsync_FollowsTheNextPageLink()
    {
        var handler = new PagedHandler(
            ("[{\"id\":1,\"name\":\"Software Engineering\",\"course_code\":\"CS 3450\"}]",
             "<https://canvas.test/api/v1/courses?page=2&per_page=100>; rel=\"next\", " +
             "<https://canvas.test/api/v1/courses?page=1&per_page=100>; rel=\"first\""),
            ("[{\"id\":2,\"name\":\"Databases\",\"course_code\":\"CS 3810\"}]", null));

        var courses = await CreateImporter(handler).GetCoursesAsync();

        Assert.Equal(2, courses.Count);
        Assert.Equal(2, handler.Urls.Count);
        Assert.Contains("per_page=100", handler.Urls[0]);
    }

    [Fact]
    public async Task GetCoursesAsync_IgnoresANextLinkOnAnotherSite()
    {
        var handler = new PagedHandler(
            ("[{\"id\":1,\"name\":\"Software Engineering\"}]",
             "<https://other.example/api/v1/courses?page=2>; rel=\"next\""));

        var courses = await CreateImporter(handler).GetCoursesAsync();

        // The access token must never be sent to a different host.
        Assert.Single(courses);
        Assert.Single(handler.Urls);
    }

    [Fact]
    public async Task GetCoursesAsync_SkipsCoursesWithoutANameAndDefaultsTheCourseCode()
    {
        var handler = new PagedHandler(
            ("[{\"id\":5},{\"id\":6,\"name\":\"Databases\"}]", null));

        var courses = await CreateImporter(handler).GetCoursesAsync();

        var course = Assert.Single(courses);
        Assert.Equal(6L, course.CanvasCourseId);
        Assert.Equal("Databases", course.Name);
        Assert.Equal("", course.CourseCode);
    }
}