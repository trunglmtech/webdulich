namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Provides secure password hashing and verification.
/// </summary>
// TODO (PR #4): DbSeeder will use IPasswordHashService to hash sample account passwords.
public interface IPasswordHashService
{
    /// <summary>
    /// Hashes a plaintext password using BCrypt with a random salt.
    /// </summary>
    string Hash(string password);

    /// <summary>
    /// Verifies a plaintext password against a stored BCrypt hash.
    /// </summary>
    bool Verify(string password, string hash);
}
