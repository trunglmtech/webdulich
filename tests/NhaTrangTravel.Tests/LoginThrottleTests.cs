using Microsoft.Extensions.Caching.Memory;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class LoginThrottleTests
{
    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public FakeTimeProvider(DateTimeOffset startUtc)
        {
            _utcNow = startUtc;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    [Fact]
    public void RecordFailure_FewerThanFiveAttempts_DoesNotLockAccount()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var throttle = new LoginThrottle(cache, time);

        for (var i = 1; i <= 4; i++)
        {
            var result = throttle.RecordFailure("user01");
            Assert.Equal(i, result.FailedAttempts);
            Assert.False(result.IsLockedOut);
            Assert.Null(result.LockedUntilUtc);
        }

        Assert.False(throttle.IsLockedOut("user01", out var lockedUntil));
        Assert.Null(lockedUntil);
    }

    [Fact]
    public void RecordFailure_FiveAttempts_LocksAccountForFifteenMinutes()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var start = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var throttle = new LoginThrottle(cache, time);

        LoginThrottleResult? fifth = null;
        for (var i = 1; i <= 5; i++)
        {
            fifth = throttle.RecordFailure("user01");
        }

        Assert.NotNull(fifth);
        Assert.Equal(5, fifth!.FailedAttempts);
        Assert.True(fifth.IsLockedOut);
        Assert.Equal(start.AddMinutes(15), fifth.LockedUntilUtc);

        Assert.True(throttle.IsLockedOut("user01", out var lockedUntil));
        Assert.Equal(start.AddMinutes(15), lockedUntil);
    }

    [Fact]
    public void RecordFailure_NormalizesUsernameCaseAndWhitespace()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var throttle = new LoginThrottle(cache, time);

        throttle.RecordFailure("User01");
        throttle.RecordFailure("USER01");
        throttle.RecordFailure(" user01 ");
        throttle.RecordFailure("uSeR01");
        var fifth = throttle.RecordFailure("USER01");

        Assert.True(fifth.IsLockedOut);
        Assert.True(throttle.IsLockedOut("user01", out _));
        Assert.True(throttle.IsLockedOut("USER01", out _));
    }

    [Fact]
    public void Reset_BeforeFiveFailures_ClearsFailedCounter()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var throttle = new LoginThrottle(cache, time);

        for (var i = 0; i < 4; i++)
        {
            throttle.RecordFailure("user01");
        }

        throttle.Reset("USER01");

        var next = throttle.RecordFailure("user01");
        Assert.Equal(1, next.FailedAttempts);
        Assert.False(next.IsLockedOut);
        Assert.False(throttle.IsLockedOut("user01", out _));
    }

    [Fact]
    public void IsLockedOut_AfterFifteenMinutes_ExpiresLockout()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var start = new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
        var time = new FakeTimeProvider(start);
        var throttle = new LoginThrottle(cache, time);

        for (var i = 0; i < 5; i++)
        {
            throttle.RecordFailure("user01");
        }

        Assert.True(throttle.IsLockedOut("user01", out _));

        time.Advance(TimeSpan.FromMinutes(15).Add(TimeSpan.FromSeconds(1)));

        Assert.False(throttle.IsLockedOut("user01", out var lockedUntil));
        Assert.Null(lockedUntil);

        var nextAttempt = throttle.RecordFailure("user01");
        Assert.Equal(1, nextAttempt.FailedAttempts);
        Assert.False(nextAttempt.IsLockedOut);
    }
}
