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
// Basic course retrieval and JSON parsing are implemented.
// Token configuration, pagination, and frontend integration
// still need to be completed.
public class CanvasImporter
{
    private readonly HttpClient _httpClient;

    // Constructor receives an HttpClient from the backend.
    // Reusing this client avoids creating a new client for every request.
    public CanvasImporter(HttpClient httpClient)
    {
        _httpClient = httpClient
            ?? throw new ArgumentNullException(nameof(httpClient));
    }

    // Retrieves the courses available to the connected Canvas user.
    //
    // Returns a list of CanvasCourse objects containing course IDs,
    // course names, and course codes.
    //
    // The cancellation token allows the backend to cancel the request
    // if it is no longer needed.
    public async Task<List<CanvasCourse>> GetCoursesAsync(
        CancellationToken cancellationToken = default)
    {
        // Check whether cancellation has already been requested.
        cancellationToken.ThrowIfCancellationRequested();

        // Send a GET request to the Canvas courses endpoint.
        using var response = await _httpClient.GetAsync(
            "api/v1/courses", cancellationToken);

        // Throw an exception if the request was unsuccessful.
        // This prevents failed requests from being treated as empty lists.
        response.EnsureSuccessStatusCode();

        // Read the JSON response returned by Canvas.
        string json = await response.Content.ReadAsStringAsync(
            cancellationToken);

        // Parse the JSON so individual course properties can be accessed.
        using var document = JsonDocument.Parse(json);

        // Create a list to store the imported courses.
        var courses = new List<CanvasCourse>();

        // Iterate through each course in the JSON response.
        foreach (var course in document.RootElement.EnumerateArray())
        {
            // Convert the JSON properties into a CanvasCourse object
            // and add it to the list of imported courses.
            courses.Add(new CanvasCourse
            {
                CanvasCourseId = course.GetProperty("id").GetInt64(),
                Name = course.GetProperty("name").GetString() ?? "",
                CourseCode = course.GetProperty("course_code").GetString() ?? ""
            });
        }

        // Return the imported courses to the calling method.
        return courses;
    }
}