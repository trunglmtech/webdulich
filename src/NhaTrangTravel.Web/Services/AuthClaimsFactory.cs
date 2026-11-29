using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Builds the cookie authentication <see cref="ClaimsPrincipal"/> with standardized claim types.
/// </summary>
public static class AuthClaimsFactory
{
    public const string FullNameClaimType = "FullName";

    public static ClaimsPrincipal CreatePrincipal(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Email, user.Email),
            new(FullNameClaimType, user.FullName ?? string.Empty)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
