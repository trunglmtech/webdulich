using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Auth;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Provides credential verification and account registration backed by EF Core and BCrypt.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Validates a username/password pair, enforcing temporary lockout and account active status.
    /// Returns the same <see cref="AuthFailureReason.InvalidCredentials"/> for both nonexistent
    /// usernames and incorrect passwords to prevent username enumeration.
    /// </summary>
    Task<AuthResult> ValidateCredentialsAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new standard user account (<c>Role = "User"</c>, <c>IsActive = true</c>)
    /// after verifying username and email uniqueness and hashing the password with BCrypt.
    /// Throws <see cref="DuplicateAccountException"/> when username or email already exists.
    /// </summary>
    Task<User> RegisterAsync(
        RegisterViewModel model,
        CancellationToken cancellationToken = default);
}

public enum AuthFailureReason
{
    InvalidCredentials,
    AccountLocked,
    AccountInactive
}

public sealed record AuthResult
{
    public bool Succeeded { get; init; }

    public User? User { get; init; }

    public AuthFailureReason? FailureReason { get; init; }

    public int FailedAttempts { get; init; }

    public DateTimeOffset? LockedUntilUtc { get; init; }

    public static AuthResult Success(User user) => new()
    {
        Succeeded = true,
        User = user
    };

    public static AuthResult InvalidCredentials(int failedAttempts = 0) => new()
    {
        Succeeded = false,
        FailureReason = AuthFailureReason.InvalidCredentials,
        FailedAttempts = failedAttempts
    };

    public static AuthResult Locked(int failedAttempts, DateTimeOffset? lockedUntilUtc) => new()
    {
        Succeeded = false,
        FailureReason = AuthFailureReason.AccountLocked,
        FailedAttempts = failedAttempts,
        LockedUntilUtc = lockedUntilUtc
    };

    public static AuthResult Inactive() => new()
    {
        Succeeded = false,
        FailureReason = AuthFailureReason.AccountInactive
    };
}
