using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Auth;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Default <see cref="IAuthService"/> implementation backed by EF Core, BCrypt, and in-memory login throttling.
/// </summary>
/// <remarks>
/// Case-insensitive lookup decision: uses <c>u.Username.ToLower() == normalizedUsername</c> instead of
/// <c>EF.Functions.Collate</c>. While SQL Server's default CI collation already compares case-insensitively,
/// <c>EF.Functions.Collate</c> is relational-only and throws on EF Core InMemory (used by automated tests).
/// <c>ToLower()</c> works consistently on both SQL Server (regardless of DB collation) and EF InMemory.
/// </remarks>
public class AuthService : IAuthService
{
    private static readonly Lazy<string> DummyHash = new(
        () => BCrypt.Net.BCrypt.HashPassword("timing-equalization-placeholder", BcryptPasswordHashService.WorkFactor));

    private readonly ApplicationDbContext _db;
    private readonly IPasswordHashService _passwordHashService;
    private readonly ILoginThrottle _loginThrottle;

    public AuthService(
        ApplicationDbContext db,
        IPasswordHashService passwordHashService,
        ILoginThrottle loginThrottle)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _passwordHashService = passwordHashService ?? throw new ArgumentNullException(nameof(passwordHashService));
        _loginThrottle = loginThrottle ?? throw new ArgumentNullException(nameof(loginThrottle));
    }

    public async Task<AuthResult> ValidateCredentialsAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var trimmedUsername = username?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmedUsername) || string.IsNullOrEmpty(password))
        {
            return AuthResult.InvalidCredentials();
        }

        var normalizedUsername = trimmedUsername.ToLowerInvariant();

        if (_loginThrottle.IsLockedOut(normalizedUsername, out var lockedUntilUtc))
        {
            return AuthResult.Locked(LoginThrottle.MaxFailedAttempts, lockedUntilUtc);
        }

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username.ToLower() == normalizedUsername, cancellationToken);

        if (user is null)
        {
            // Equalize timing with a real BCrypt verify and apply the same lockout tracking
            // so attackers cannot enumerate existing usernames via latency or lockout behavior.
            _passwordHashService.Verify(password, DummyHash.Value);
            var failed = _loginThrottle.RecordFailure(normalizedUsername);
            return failed.IsLockedOut
                ? AuthResult.Locked(failed.FailedAttempts, failed.LockedUntilUtc)
                : AuthResult.InvalidCredentials(failed.FailedAttempts);
        }

        var isPasswordValid = _passwordHashService.Verify(password, user.PasswordHash);
        if (!isPasswordValid)
        {
            var failed = _loginThrottle.RecordFailure(normalizedUsername);
            return failed.IsLockedOut
                ? AuthResult.Locked(failed.FailedAttempts, failed.LockedUntilUtc)
                : AuthResult.InvalidCredentials(failed.FailedAttempts);
        }

        // Check IsActive only after password verification to avoid an unauthenticated
        // account-state oracle while still informing legitimate locked users (TC-03).
        if (!user.IsActive)
        {
            return AuthResult.Inactive();
        }

        _loginThrottle.Reset(normalizedUsername);
        return AuthResult.Success(user);
    }

    public async Task<User> RegisterAsync(
        RegisterViewModel model,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var username = model.Username.Trim();
        var email = model.Email.Trim();
        var usernameLower = username.ToLowerInvariant();
        var emailLower = email.ToLowerInvariant();

        var usernameExists = await _db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Username.ToLower() == usernameLower, cancellationToken);
        if (usernameExists)
        {
            throw new DuplicateAccountException(
                nameof(RegisterViewModel.Username),
                "Tên đăng nhập đã được sử dụng.");
        }

        var emailExists = await _db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Email.ToLower() == emailLower, cancellationToken);
        if (emailExists)
        {
            throw new DuplicateAccountException(
                nameof(RegisterViewModel.Email),
                "Địa chỉ email đã được sử dụng.");
        }

        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = _passwordHashService.Hash(model.Password),
            FullName = model.FullName?.Trim() ?? string.Empty,
            Role = "User",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            throw new DuplicateAccountException(
                string.Empty,
                "Tên đăng nhập hoặc địa chỉ email đã được sử dụng.",
                ex);
        }

        return user;
    }
}
