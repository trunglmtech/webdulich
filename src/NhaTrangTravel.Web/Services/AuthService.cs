using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Auth;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Default <see cref="IAuthService"/> implementation backed by EF Core, BCrypt, and in-memory login throttling.
/// </summary>
/// <remarks>
/// Case-insensitive lookup decision: on relational providers (SQL Server), uses
/// <c>EF.Functions.Collate(column, "SQL_Latin1_General_CP1_CI_AS")</c> so queries can seek
/// <c>UQ_Users_Username</c> and <c>UQ_Users_Email</c> indexes without wrapping columns in <c>LOWER()</c>.
/// On non-relational providers (EF Core InMemory in automated tests), falls back to
/// <see cref="StringComparison.OrdinalIgnoreCase"/> because <c>EF.Functions.Collate</c> is relational-only.
/// </remarks>
public class AuthService : IAuthService
{
    public const int MinPasswordLength = 6;
    public const int MaxPasswordLength = BcryptPasswordHashService.MaxPasswordLength;
    public const string CaseInsensitiveCollation = "SQL_Latin1_General_CP1_CI_AS";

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

        var user = _db.Database.IsRelational()
            ? await _db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => EF.Functions.Collate(u.Username, CaseInsensitiveCollation) == trimmedUsername,
                    cancellationToken)
            : await _db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => string.Equals(u.Username, trimmedUsername, StringComparison.OrdinalIgnoreCase),
                    cancellationToken);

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

        if (string.IsNullOrEmpty(model.Password) || model.Password.Length < MinPasswordLength)
        {
            throw new ArgumentException(
                $"Mật khẩu phải có ít nhất {MinPasswordLength} ký tự.",
                nameof(model));
        }

        if (model.Password.Length > MaxPasswordLength)
        {
            throw new ArgumentException(
                $"Mật khẩu không được vượt quá {MaxPasswordLength} ký tự.",
                nameof(model));
        }

        var username = model.Username.Trim();
        var email = model.Email.Trim();
        var isRelational = _db.Database.IsRelational();

        var usernameExists = isRelational
            ? await _db.Users
                .AsNoTracking()
                .AnyAsync(
                    u => EF.Functions.Collate(u.Username, CaseInsensitiveCollation) == username,
                    cancellationToken)
            : await _db.Users
                .AsNoTracking()
                .AnyAsync(
                    u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase),
                    cancellationToken);
        if (usernameExists)
        {
            throw new DuplicateAccountException(
                nameof(RegisterViewModel.Username),
                "Tên đăng nhập đã được sử dụng.");
        }

        var emailExists = isRelational
            ? await _db.Users
                .AsNoTracking()
                .AnyAsync(
                    u => EF.Functions.Collate(u.Email, CaseInsensitiveCollation) == email,
                    cancellationToken)
            : await _db.Users
                .AsNoTracking()
                .AnyAsync(
                    u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase),
                    cancellationToken);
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
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx &&
                                           (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            if (sqlEx.Message.Contains("UQ_Users_Username", StringComparison.OrdinalIgnoreCase))
            {
                throw new DuplicateAccountException(
                    nameof(RegisterViewModel.Username),
                    "Tên đăng nhập đã được sử dụng.",
                    ex);
            }

            if (sqlEx.Message.Contains("UQ_Users_Email", StringComparison.OrdinalIgnoreCase))
            {
                throw new DuplicateAccountException(
                    nameof(RegisterViewModel.Email),
                    "Địa chỉ email đã được sử dụng.",
                    ex);
            }

            throw new DuplicateAccountException(
                string.Empty,
                "Tên đăng nhập hoặc địa chỉ email đã được sử dụng.",
                ex);
        }

        return user;
    }
}
