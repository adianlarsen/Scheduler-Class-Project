using System.Text.Json;
using GroupSchedulerApp.Importers;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Controllers;

// Layer 2: Canvas course import.
// Returns the user's Canvas courses so the frontend can show them.
// Turning selected courses into busy blocks comes in a later step.
[ApiController]
[Route("api/canvas")]
public class CanvasController : ControllerBase
{
    private readonly CanvasImporter _canvas;
    private readonly IConfiguration _configuration;

    public CanvasController(CanvasImporter canvas, IConfiguration configuration)
    {
        _canvas = canvas;
        _configuration = configuration;
    }

    [HttpGet("courses")]
    public async Task<IActionResult> GetCourses(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_configuration["Canvas:BaseUrl"]) ||
            string.IsNullOrWhiteSpace(_configuration["Canvas:AccessToken"]))
        {
            return StatusCode(503,
                "Canvas is not configured. Set Canvas__BaseUrl and Canvas__AccessToken.");
        }

        try
        {
            var courses = await _canvas.GetCoursesAsync(cancellationToken);
            return Ok(courses);
        }
        catch (HttpRequestException ex)
        {
            var status = ex.StatusCode.HasValue ? (int)ex.StatusCode.Value : 0;
            return StatusCode(502,
                $"Canvas request failed (status {status}). Check the Canvas URL and access token.");
        }
        catch (Exception ex) when (
            ex is KeyNotFoundException or InvalidOperationException or JsonException)
        {
            return StatusCode(502,
                "Canvas returned an unexpected response, or the Canvas URL is not valid.");
        }
    }
}