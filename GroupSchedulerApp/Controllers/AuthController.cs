using GroupSchedulerApp.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace GroupSchedulerApp.Controllers;

// Handles Canvas OAuth authentication and connection status.
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly CanvasAuthService _authService;

    // Receive configuration and authentication services.
    public AuthController(
        IConfiguration configuration,
        CanvasAuthService authService)
    {
        _configuration = configuration;
        _authService = authService;
    }

    // Check whether Canvas OAuth credentials are configured.
    private bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(
            _configuration["Canvas:ClientId"]
        ) &&
        !string.IsNullOrWhiteSpace(
            _configuration["Canvas:ClientSecret"]
        );
    }

    // Redirect the user to Canvas for authorization.
    // GET /api/auth/login
    [HttpGet("login")]
    public IActionResult Login()
    {
        if (!IsConfigured())
        {
            return StatusCode(
                503,
                "Canvas OAuth is not configured."
            );
        }

        var properties = new AuthenticationProperties
        {
            RedirectUri = "/schedule.html?canvas=connected"
        };

        return Challenge(properties, "Canvas");
    }

    // Retrieve the current Canvas connection status.
    // GET /api/auth/status
    [HttpGet("status")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public IActionResult Status()
    {
        bool connected = _authService.IsConnected(User);

        return Ok(new
        {
            configured = IsConfigured(),
            connected = connected,
            name = connected ? User.Identity?.Name : null
        });
    }

    // Disconnect the current Canvas account locally.
    // POST /api/auth/logout
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (Request.Headers["X-Requested-With"] != "XMLHttpRequest")
        {
            return BadRequest("Invalid logout request.");
        }

        _authService.RemoveConnection(User);

        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        return Ok(new
        {
            message = "Canvas disconnected."
        });
    }
}