using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class BcryptPasswordHashServiceTests
{
    private readonly BcryptPasswordHashService _service = new();

    [Fact]
    public void Hash_ThenVerify_ReturnsTrueForMatchingPassword()
    {
        const string password = "NhaTrang@2026!BiểnĐẹp";

        var hash = _service.Hash(password);

        Assert.StartsWith("$2", hash);
        Assert.Contains("$12$", hash);
        Assert.Equal(60, hash.Length);
        Assert.True(_service.Verify(password, hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = _service.Hash("CorrectPassword!123");

        Assert.False(_service.Verify("WrongPassword!123", hash));
    }

    [Fact]
    public void Hash_SamePasswordTwice_ProducesDifferentSaltedHashes()
    {
        const string password = "SamePassword@123";

        var firstHash = _service.Hash(password);
        var secondHash = _service.Hash(password);

        Assert.NotEqual(firstHash, secondHash);
        Assert.True(_service.Verify(password, firstHash));
        Assert.True(_service.Verify(password, secondHash));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Hash_NullOrEmptyPassword_ThrowsArgumentException(string? password)
    {
        Assert.Throws<ArgumentException>(() => _service.Hash(password!));
    }

    [Fact]
    public void Hash_PasswordExceeding64Characters_ThrowsArgumentException()
    {
        var longAsciiPassword = new string('a', BcryptPasswordHashService.MaxPasswordLength + 1);

        Assert.Throws<ArgumentException>(() => _service.Hash(longAsciiPassword));
        Assert.False(_service.Verify(longAsciiPassword, "$2a$12$invalidplaceholderhashvalue000000000000000000000000000"));
    }

    [Fact]
    public void Hash_VietnamesePasswordExceeding72Utf8Bytes_ThrowsArgumentException()
    {
        // Each 'ế' is 3 bytes in UTF-8: 25 * 3 = 75 bytes (> 72 bytes) while length is 25 (<= 64 chars).
        var heavyUtf8Password = new string('ế', 25);

        Assert.Throws<ArgumentException>(() => _service.Hash(heavyUtf8Password));
        Assert.False(_service.Verify(heavyUtf8Password, "$2a$12$invalidplaceholderhashvalue000000000000000000000000000"));
    }

    [Theory]
    [InlineData("", "$2a$12$something")]
    [InlineData("ValidPass123!", "")]
    [InlineData("ValidPass123!", "   ")]
    [InlineData("ValidPass123!", "not-a-valid-bcrypt-hash")]
    public void Verify_InvalidInputOrMalformedHash_ReturnsFalse(string password, string hash)
    {
        Assert.False(_service.Verify(password, hash));
    }
}
