using GroupSchedulerApp.Importers;
using GroupSchedulerApp.Services;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace GroupSchedulerApp.Controllers;

// Retrieves courses for the connected Canvas user.
[ApiController]
[Route("api/canvas")]
public class CanvasController : ControllerBase
{
    private readonly IHttpClientFactory _clientFactory;
    private readonly CanvasAuthService _authService;

    public CanvasController(
        IHttpClientFactory clientFactory,
        CanvasAuthService authService)
    {
        _clientFactory = clientFactory;
        _authService = authService;
    }

    // GET /api/canvas/courses
    [HttpGet("courses")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetCourses(
        CancellationToken cancellationToken)
    {
        string? accessToken =
            _authService.GetAccessToken(User);

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Unauthorized(
                "Connect your Canvas account first."
            );
        }

        try
        {
            using var client =
                _clientFactory.CreateClient("Canvas");

            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    accessToken
                );

            var importer = new CanvasImporter(client);

            var courses = await importer.GetCoursesAsync(
                cancellationToken
            );

            return Ok(courses);
        }
        catch (HttpRequestException ex)
            when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            _authService.RemoveConnection(User);

            return Unauthorized(
                "Canvas authorization expired. Please reconnect."
            );
        }
        catch (HttpRequestException ex)
            when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            return StatusCode(
                403,
                "Canvas denied permission to retrieve courses."
            );
        }
        catch (HttpRequestException)
        {
            return StatusCode(
                502,
                "Unable to retrieve Canvas courses."
            );
        }
        catch (JsonException)
        {
            return StatusCode(
                502,
                "Canvas returned an unexpected response."
            );
        }
        catch (InvalidOperationException)
        {
            return StatusCode(
                502,
                "Canvas returned invalid course information."
            );
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(
                504,
                "The Canvas request timed out."
            );
        }
    }
}