using Microsoft.Extensions.Caching.Memory;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// In-memory login failure counter and temporary lockout mechanism.
/// Tracks failed login attempts per normalized lowercase username: 5 consecutive failures
/// lock the username for 15 minutes; a successful login clears the counter.
/// Note: Counters are stored in <see cref="IMemoryCache"/> and reset when the application restarts.
/// This is intentionally accepted for the 3-table academic project scope (no extra DB columns/tables).
/// </summary>
public class LoginThrottle : ILoginThrottle
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private const string CacheKeyPrefix = "login-fail:";

    private readonly IMemoryCache _cache;
    private readonly TimeProvider _timeProvider;
    private readonly object _sync = new();

    public LoginThrottle(IMemoryCache cache, TimeProvider? timeProvider = null)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public bool IsLockedOut(string username, out DateTimeOffset? lockedUntilUtc)
    {
        lockedUntilUtc = null;
        var key = BuildCacheKey(username);
        if (key is null)
        {
            return false;
        }

        lock (_sync)
        {
            if (!_cache.TryGetValue<ThrottleState>(key, out var state) || state is null)
            {
                return false;
            }

            if (state.LockedUntilUtc is null)
            {
                return false;
            }

            var now = _timeProvider.GetUtcNow();
            if (state.LockedUntilUtc.Value <= now)
            {
                _cache.Remove(key);
                return false;
            }

            lockedUntilUtc = state.LockedUntilUtc;
            return true;
        }
    }

    public LoginThrottleResult RecordFailure(string username)
    {
        var key = BuildCacheKey(username);
        if (key is null)
        {
            return new LoginThrottleResult(0, false, null);
        }

        lock (_sync)
        {
            var now = _timeProvider.GetUtcNow();
            var state = _cache.TryGetValue<ThrottleState>(key, out var existing) && existing is not null
                ? existing
                : null;

            // If a previous lockout expired (based on TimeProvider), start fresh.
            if (state?.LockedUntilUtc is not null && state.LockedUntilUtc.Value <= now)
            {
                state = null;
            }

            // If already locked, keep the existing lock window intact.
            if (state?.LockedUntilUtc is not null && state.LockedUntilUtc.Value > now)
            {
                return new LoginThrottleResult(state.FailedAttempts, true, state.LockedUntilUtc);
            }

            var nextCount = (state?.FailedAttempts ?? 0) + 1;
            DateTimeOffset? lockedUntil = nextCount >= MaxFailedAttempts
                ? now.Add(LockoutDuration)
                : null;

            var updated = new ThrottleState(nextCount, lockedUntil);
            _cache.Set(key, updated, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = LockoutDuration
            });

            return new LoginThrottleResult(nextCount, lockedUntil is not null, lockedUntil);
        }
    }

    public void Reset(string username)
    {
        var key = BuildCacheKey(username);
        if (key is null)
        {
            return;
        }

        lock (_sync)
        {
            _cache.Remove(key);
        }
    }

    private static string? BuildCacheKey(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return null;
        }

        return CacheKeyPrefix + username.Trim().ToLowerInvariant();
    }

    private sealed record ThrottleState(int FailedAttempts, DateTimeOffset? LockedUntilUtc);
}
