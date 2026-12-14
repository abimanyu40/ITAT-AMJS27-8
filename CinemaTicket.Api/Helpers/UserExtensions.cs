using System.Security.Claims;

namespace CinemaTicket.Api.Helpers;

public static class userExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue("userId") ?? user.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    public static string? GetEmail(this ClaimsPrincipal user) => user.FindFirstValue("email");
    public static string? GetUsername(this ClaimsPrincipal user) => user.FindFirstValue("username");
    public static string? GetRole(this ClaimsPrincipal user) => user.FindFirstValue("role");
}