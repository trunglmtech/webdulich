namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Tracks consecutive failed login attempts per username and enforces temporary lockouts.
/// </summary>
public interface ILoginThrottle
{
    /// <summary>
    /// Checks whether the specified username is currently locked out.
    /// </summary>
    bool IsLockedOut(string username, out DateTimeOffset? lockedUntilUtc);

    /// <summary>
    /// Records a failed login attempt for the specified username and returns the updated throttle state.
    /// </summary>
    LoginThrottleResult RecordFailure(string username);

    /// <summary>
    /// Clears the failed attempt counter and lockout state after a successful login.
    /// </summary>
    void Reset(string username);
}

public sealed record LoginThrottleResult(
    int FailedAttempts,
    bool IsLockedOut,
    DateTimeOffset? LockedUntilUtc);
