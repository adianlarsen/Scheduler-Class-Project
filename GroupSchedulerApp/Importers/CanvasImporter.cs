using System.Net.Http;
using System.Text.Json;
using GroupSchedulerApp.Models;

namespace GroupSchedulerApp.Importers;

// Imports course names, identifiers, and course codes from Canvas.
//
// INTENDED FLOW:
// 1. The backend configures an HttpClient with the Canvas URL and access token.
// 2. The backend calls GetCoursesAsync to retrieve the user's courses.
// 3. The frontend displays the returned courses.
// 4. The user selects courses and enters class meeting days and times.
// 5. The backend converts those entries into schedule busy blocks.
// 6. The backend saves the schedule using JsonDataStore.
//
// RESPONSIBILITIES:
// This importer retrieves course information only.
// It does not determine class times, create busy blocks, or save data.
//
// USAGE:
// Supply an HttpClient configured with the Canvas base URL and
// the user's access token in the Authorization header.
// Never hardcode access tokens or save them in scheduler.json.
//
// STATUS:
// Course retrieval, paging, and JSON parsing are implemented.
// Courses that Canvas returns without a name (for example, restricted
// courses) are skipped.
public class CanvasImporter
{
    // Canvas returns courses in pages. This stops a bad or looping
    // "next" link from making requests forever.
    private const int MaxPages = 20;

    private readonly HttpClient _httpClient;

    // Constructor receives an HttpClient from the backend.
    // Reusing this client avoids creating a new client for every request.
    public CanvasImporter(HttpClient httpClient)
    {
        _httpClient = httpClient
            ?? throw new ArgumentNullException(nameof(httpClient));
    }

    // Retrieves the courses available to the connected Canvas user,
    // following Canvas's "next page" links until there are no more.
    public async Task<List<CanvasCourse>> GetCoursesAsync(
        CancellationToken cancellationToken = default)
    {
        var courses = new List<CanvasCourse>();

        // Ask for 100 courses per page instead of Canvas's default of 10.
        string? nextUrl = "api/v1/courses?per_page=100";
        var pagesRead = 0;

        while (nextUrl != null && pagesRead < MaxPages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Only follow pagination links belonging to the configured Canvas server.
            var baseAddress = _httpClient.BaseAddress
                ?? throw new InvalidOperationException(
                    "Canvas base address is missing."
                );

            if (!Uri.TryCreate(baseAddress, nextUrl, out var requestUrl) ||
                requestUrl.Scheme != baseAddress.Scheme ||
                requestUrl.Host != baseAddress.Host ||
                requestUrl.Port != baseAddress.Port)
            {
                throw new InvalidOperationException(
                    "Canvas returned an invalid pagination URL."
                );
            }

            using var response = await _httpClient.GetAsync(
                requestUrl,
                cancellationToken
            );

            // Throw if the request failed, so an error is not treated as an empty list.
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(json);

            foreach (var course in document.RootElement.EnumerateArray())
            {
                if (TryReadCourse(course, out var parsed))
                    courses.Add(parsed);
            }

            nextUrl = FindNextPageUrl(response);
            pagesRead++;
        }

        return courses;
    }

    // Reads one course. Returns false if it has no usable id or name,
    // which Canvas does for courses the user cannot access.
    private static bool TryReadCourse(JsonElement course, out CanvasCourse result)
    {
        result = new CanvasCourse();

        if (course.ValueKind != JsonValueKind.Object)
            return false;

        if (!course.TryGetProperty("id", out var id) ||
            id.ValueKind != JsonValueKind.Number ||
            !id.TryGetInt64(out var courseId))
        {
            return false;
        }

        if (!course.TryGetProperty("name", out var name) ||
            name.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(name.GetString()))
        {
            return false;
        }

        var code = course.TryGetProperty("course_code", out var codeValue) &&
                   codeValue.ValueKind == JsonValueKind.String
            ? codeValue.GetString() ?? ""
            : "";

        result = new CanvasCourse
        {
            CanvasCourseId = courseId,
            Name = name.GetString()!,
            CourseCode = code
        };

        return true;
    }

    // Canvas puts the next page in a Link header, like:
    // <https://school.instructure.com/api/v1/courses?page=2>; rel="next"
    private string? FindNextPageUrl(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var values))
            return null;

        foreach (var part in string.Join(",", values).Split(','))
        {
            var pieces = part.Split(';');

            var isNext = pieces.Skip(1).Any(p =>
                p.Replace(" ", "").Equals("rel=\"next\"", StringComparison.OrdinalIgnoreCase));

            if (pieces.Length < 2 || !isNext)
                continue;

            var url = pieces[0].Trim().Trim('<', '>');

            // The access token is sent with every request, so only follow
            // links that stay on the Canvas site we are already connected to.
            if (_httpClient.BaseAddress != null &&
                Uri.TryCreate(url, UriKind.Absolute, out var next) &&
                next.Host.Equals(_httpClient.BaseAddress.Host, StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }
        }

        return null;
    }
}