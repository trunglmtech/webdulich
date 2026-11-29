using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhaTrangTravel.Web.Data;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Custom cookie authentication events that revalidate <c>Users.IsActive</c> against the database
/// (cached for 60 seconds in <see cref="IMemoryCache"/>) so deactivated accounts are signed out promptly,
/// and log access-denied (403) events.
/// </summary>
public class AuthCookieEvents : CookieAuthenticationEvents
{
    public static readonly TimeSpan ActiveStatusCacheDuration = TimeSpan.FromSeconds(60);

    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AuthCookieEvents> _logger;

    public AuthCookieEvents(
        ApplicationDbContext db,
        IMemoryCache cache,
        ILogger<AuthCookieEvents> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public static string BuildActiveCacheKey(int userId) => $"user-active:{userId}";

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var userIdRaw = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdRaw, out var userId))
        {
            _logger.LogWarning("Rejected auth cookie with missing or invalid NameIdentifier claim.");
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        var cacheKey = BuildActiveCacheKey(userId);
        if (!_cache.TryGetValue<bool>(cacheKey, out var isActive))
        {
            var dbStatus = await _db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => (bool?)u.IsActive)
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            isActive = dbStatus == true;

            // Only cache active status (true) so a reactivated user is not locked out
            // by a stale cached false entry for up to 60 seconds.
            if (isActive)
            {
                _cache.Set(cacheKey, true, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = ActiveStatusCacheDuration
                });
            }
        }

        if (!isActive)
        {
            _logger.LogWarning(
                "Rejected auth cookie for inactive or removed user {UserId}; forcing sign-out.",
                userId);
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
        var role = context.HttpContext.User.FindFirstValue(ClaimTypes.Role) ?? "none";

        _logger.LogWarning(
            "Access denied (403) for user {UserId} ({Role}) on path {Path}.",
            userId,
            role,
            context.Request.Path);

        return base.RedirectToAccessDenied(context);
    }
}
