using System.Text;
using BCrypt.Net;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// BCrypt-based implementation of <see cref="IPasswordHashService"/> using work factor 12.
/// Throws on passwords exceeding 64 characters or 72 UTF-8 bytes rather than silently truncating,
/// preventing password-collision ambiguity caused by BCrypt's 72-byte input limit (especially with Vietnamese UTF-8 text).
/// </summary>
// TODO (PR #4): DbSeeder will inject IPasswordHashService when seeding admin and user01 accounts.
public class BcryptPasswordHashService : IPasswordHashService
{
    public const int WorkFactor = 12;
    public const int MaxPasswordLength = 64;
    public const int MaxPasswordUtf8Bytes = 72;

    public string Hash(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Password must not be null or empty.", nameof(password));
        }

        if (password.Length > MaxPasswordLength)
        {
            throw new ArgumentException(
                $"Password must not exceed {MaxPasswordLength} characters.",
                nameof(password));
        }

        if (Encoding.UTF8.GetByteCount(password) > MaxPasswordUtf8Bytes)
        {
            throw new ArgumentException(
                $"Password must not exceed {MaxPasswordUtf8Bytes} UTF-8 bytes due to BCrypt's input limit.",
                nameof(password));
        }

        return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(hash))
        {
            return false;
        }

        if (password.Length > MaxPasswordLength ||
            Encoding.UTF8.GetByteCount(password) > MaxPasswordUtf8Bytes)
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (SaltParseException)
        {
            return false;
        }
    }
}
