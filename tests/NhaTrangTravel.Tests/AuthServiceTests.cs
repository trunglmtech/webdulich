using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Auth;

namespace NhaTrangTravel.Tests;

public class AuthServiceTests
{
    private readonly BcryptPasswordHashService _hasher = new();

    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"AuthServiceTest_{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private AuthService CreateService(ApplicationDbContext db, IMemoryCache cache)
    {
        var throttle = new LoginThrottle(cache);
        return new AuthService(db, _hasher, throttle);
    }

    private async Task<User> SeedUserAsync(
        ApplicationDbContext db,
        string username = "user01",
        string email = "user01@nhatrang.local",
        string password = "User@123",
        string role = "User",
        bool isActive = true)
    {
        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = _hasher.Hash(password),
            FullName = "Người dùng test",
            Role = role,
            IsActive = isActive,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task ValidateCredentialsAsync_ValidCredentials_ReturnsSuccessWithUser()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var seeded = await SeedUserAsync(db, "admin", "admin@nhatrang.local", "Admin@123", "Admin", true);
        var service = CreateService(db, cache);

        var result = await service.ValidateCredentialsAsync("admin", "Admin@123");

        Assert.True(result.Succeeded);
        Assert.Null(result.FailureReason);
        Assert.NotNull(result.User);
        Assert.Equal(seeded.Id, result.User!.Id);
        Assert.Equal("Admin", result.User.Role);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_UsernameIsCaseInsensitive_ReturnsSuccess()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "user01", "user01@nhatrang.local", "User@123");
        var service = CreateService(db, cache);

        var result = await service.ValidateCredentialsAsync("  UsEr01  ", "User@123");

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Equal("user01", result.User!.Username);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_WrongPassword_ReturnsInvalidCredentials()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "user01", "user01@nhatrang.local", "User@123");
        var service = CreateService(db, cache);

        var result = await service.ValidateCredentialsAsync("user01", "WrongPass@1");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.Equal(AuthFailureReason.InvalidCredentials, result.FailureReason);
        Assert.Equal(1, result.FailedAttempts);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_NonExistentUser_ReturnsSameInvalidCredentialsReason()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(db, cache);

        var result = await service.ValidateCredentialsAsync("khongtontai", "AnyPass@123");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.Equal(AuthFailureReason.InvalidCredentials, result.FailureReason);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_InactiveAccountWithValidPassword_ReturnsAccountInactive()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "lockeduser", "locked@nhatrang.local", "Locked@123", isActive: false);
        var service = CreateService(db, cache);

        var result = await service.ValidateCredentialsAsync("lockeduser", "Locked@123");

        Assert.False(result.Succeeded);
        Assert.Null(result.User);
        Assert.Equal(AuthFailureReason.AccountInactive, result.FailureReason);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_InactiveAccountWithWrongPassword_ReturnsInvalidCredentials()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "lockeduser", "locked@nhatrang.local", "Locked@123", isActive: false);
        var service = CreateService(db, cache);

        var result = await service.ValidateCredentialsAsync("lockeduser", "WrongPass");

        Assert.False(result.Succeeded);
        Assert.Equal(AuthFailureReason.InvalidCredentials, result.FailureReason);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_FiveWrongAttempts_LocksOutEvenWithCorrectPasswordNext()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "user01", "user01@nhatrang.local", "User@123");
        var service = CreateService(db, cache);

        for (var i = 1; i <= 4; i++)
        {
            var attempt = await service.ValidateCredentialsAsync("user01", "WrongPass");
            Assert.Equal(AuthFailureReason.InvalidCredentials, attempt.FailureReason);
        }

        var fifth = await service.ValidateCredentialsAsync("user01", "WrongPass");
        Assert.False(fifth.Succeeded);
        Assert.Equal(AuthFailureReason.AccountLocked, fifth.FailureReason);
        Assert.NotNull(fifth.LockedUntilUtc);

        var sixthWithCorrectPassword = await service.ValidateCredentialsAsync("user01", "User@123");
        Assert.False(sixthWithCorrectPassword.Succeeded);
        Assert.Equal(AuthFailureReason.AccountLocked, sixthWithCorrectPassword.FailureReason);
    }

    [Fact]
    public async Task ValidateCredentialsAsync_SuccessBeforeLockout_ResetsThrottleCounter()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "user01", "user01@nhatrang.local", "User@123");
        var service = CreateService(db, cache);

        for (var i = 0; i < 4; i++)
        {
            await service.ValidateCredentialsAsync("user01", "WrongPass");
        }

        var success = await service.ValidateCredentialsAsync("user01", "User@123");
        Assert.True(success.Succeeded);

        var afterResetFail = await service.ValidateCredentialsAsync("user01", "WrongPass");
        Assert.Equal(AuthFailureReason.InvalidCredentials, afterResetFail.FailureReason);
        Assert.Equal(1, afterResetFail.FailedAttempts);
    }

    [Fact]
    public async Task RegisterAsync_ValidModel_CreatesActiveStandardUserWithBcryptHash()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(db, cache);

        var model = new RegisterViewModel
        {
            Username = "new_user.01",
            Email = "newuser01@nhatrang.local",
            FullName = "Nguyễn Văn A",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var created = await service.RegisterAsync(model);

        Assert.True(created.Id > 0);
        Assert.Equal("new_user.01", created.Username);
        Assert.Equal("newuser01@nhatrang.local", created.Email);
        Assert.Equal("Nguyễn Văn A", created.FullName);
        Assert.Equal("User", created.Role);
        Assert.True(created.IsActive);
        Assert.NotEqual(default, created.CreatedAt);
        Assert.NotEqual(model.Password, created.PasswordHash);
        Assert.True(_hasher.Verify(model.Password, created.PasswordHash));
    }

    [Fact]
    public async Task RegisterAsync_DuplicateUsernameCaseInsensitive_ThrowsDuplicateAccountException()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "user01", "user01@nhatrang.local", "User@123");
        var service = CreateService(db, cache);

        var model = new RegisterViewModel
        {
            Username = "USER01",
            Email = "other@nhatrang.local",
            FullName = "Trùng tên",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var ex = await Assert.ThrowsAsync<DuplicateAccountException>(() => service.RegisterAsync(model));
        Assert.Equal(nameof(RegisterViewModel.Username), ex.FieldName);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmailCaseInsensitive_ThrowsDuplicateAccountException()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await SeedUserAsync(db, "user01", "user01@nhatrang.local", "User@123");
        var service = CreateService(db, cache);

        var model = new RegisterViewModel
        {
            Username = "user02",
            Email = "USER01@NHATRANG.LOCAL",
            FullName = "Trùng email",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var ex = await Assert.ThrowsAsync<DuplicateAccountException>(() => service.RegisterAsync(model));
        Assert.Equal(nameof(RegisterViewModel.Email), ex.FieldName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    public async Task RegisterAsync_PasswordShorterThanSixCharacters_ThrowsArgumentException(string shortPassword)
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(db, cache);

        var model = new RegisterViewModel
        {
            Username = "shortpass_user",
            Email = "shortpass@nhatrang.local",
            FullName = "Short Pass",
            Password = shortPassword,
            ConfirmPassword = shortPassword
        };

        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAsync(model));
    }

    [Fact]
    public async Task RegisterAsync_PasswordLongerThanSixtyFourCharacters_ThrowsArgumentException()
    {
        await using var db = CreateDb();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(db, cache);

        var longPassword = new string('a', 65);
        var model = new RegisterViewModel
        {
            Username = "longpass_user",
            Email = "longpass@nhatrang.local",
            FullName = "Long Pass",
            Password = longPassword,
            ConfirmPassword = longPassword
        };

        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAsync(model));
    }

    [Fact]
    public void RegisterViewModel_PasswordExceeding72Utf8Bytes_FailsValidation()
    {
        var vietnamesePassword = new string('ệ', 30); // 30 chars (<=64) but 90 UTF-8 bytes (>72)
        var model = new RegisterViewModel
        {
            Username = "valid_user",
            Email = "valid@nhatrang.local",
            Password = vietnamesePassword,
            ConfirmPassword = vietnamesePassword
        };

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(RegisterViewModel.Password)));
    }
}
