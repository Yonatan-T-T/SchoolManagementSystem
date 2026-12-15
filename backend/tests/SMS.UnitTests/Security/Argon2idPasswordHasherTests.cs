using SMS.Infrastructure.Security;
using Xunit;

namespace SMS.UnitTests.Security;

public class Argon2idPasswordHasherTests
{
    private readonly Argon2idPasswordHasher _hasher = new();

    [Fact]
    public void HashPassword_ValidPassword_ReturnsStandardArgon2idFormat()
    {
        string rawPassword = "StrongPassword#2026!";

        string hash = _hasher.HashPassword(rawPassword);

        Assert.NotNull(hash);
        Assert.StartsWith("$argon2id$v=19$m=65536,t=3,p=4$", hash);
        string[] parts = hash.Split('$');
        Assert.Equal(6, parts.Length); // "", "argon2id", "v=19", "m=65536,t=3,p=4", salt, hash
    }

    [Fact]
    public void VerifyPassword_CorrectPassword_ReturnsTrue()
    {
        string rawPassword = "MySecureStaffPassword@123";
        string hash = _hasher.HashPassword(rawPassword);

        bool result = _hasher.VerifyPassword(rawPassword, hash);

        Assert.True(result);
    }

    [Fact]
    public void VerifyPassword_IncorrectPassword_ReturnsFalse()
    {
        string rawPassword = "CorrectPassword123!";
        string wrongPassword = "WrongPassword123!";
        string hash = _hasher.HashPassword(rawPassword);

        bool result = _hasher.VerifyPassword(wrongPassword, hash);

        Assert.False(result);
    }

    [Fact]
    public void VerifyPassword_MalformedHash_ReturnsFalse()
    {
        bool result = _hasher.VerifyPassword("AnyPassword", "malformed_hash_format");

        Assert.False(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void HashPassword_NullOrEmpty_ThrowsArgumentException(string? invalidPassword)
    {
        Assert.Throws<ArgumentException>(() => _hasher.HashPassword(invalidPassword!));
    }
}
