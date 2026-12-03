using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using System.Security.Cryptography;

namespace GroupSchedulerApp.Services;

// Manages temporary Canvas connections.
//
// Access tokens remain in server memory.
// The browser receives an authentication cookie containing
// a reference to the connection.
public class CanvasAuthService
{
    private readonly IMemoryCache _cache;

    public CanvasAuthService(IMemoryCache cache)
    {
        _cache = cache;
    }

    // Create a temporary connection for an authorized Canvas user.
    public string CreateConnection(
        string accessToken,
        TimeSpan lifetime)
    {
        string connectionId = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32)
        );

        _cache.Set(
            $"canvas:{connectionId}",
            accessToken,
            lifetime
        );

        return connectionId;
    }

    // Retrieve the current user's Canvas access token.
    public string? GetAccessToken(ClaimsPrincipal user)
    {
        string? connectionId =
            user.FindFirst("CanvasConnectionId")?.Value;

        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return null;
        }

        return _cache.Get<string>($"canvas:{connectionId}");
    }

    // Determine whether a valid local connection exists.
    public bool IsConnected(ClaimsPrincipal user)
    {
        return !string.IsNullOrWhiteSpace(
            GetAccessToken(user)
        );
    }

    // Remove the current local connection.
    public void RemoveConnection(ClaimsPrincipal user)
    {
        string? connectionId =
            user.FindFirst("CanvasConnectionId")?.Value;

        if (!string.IsNullOrWhiteSpace(connectionId))
        {
            _cache.Remove($"canvas:{connectionId}");
        }
    }
}