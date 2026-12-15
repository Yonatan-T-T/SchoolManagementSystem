using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using SMS.Domain.Entities.Security;
using SMS.Infrastructure.Security;
using Xunit;

namespace SMS.UnitTests.Security;

public class JwtTokenServiceTests
{
    private readonly JwtTokenService _jwtService;
    private readonly JwtSettings _jwtSettings;

    public JwtTokenServiceTests()
    {
        _jwtSettings = new JwtSettings
        {
            SecretKey = "SuperSecretKeyForUniversitySMSTestingPurposes2026!#$",
            Issuer = "TestIssuer",
            Audience = "TestAudience",
            AccessTokenLifetimeMinutes = 10,
            RefreshTokenLifetimeDays = 7
        };
        _jwtService = new JwtTokenService(Options.Create(_jwtSettings));
    }

    [Fact]
    public void GenerateAccessToken_CreatesValidJwtWithExpectedClaimsAnd10MinuteExpiry()
    {
        var user = new User("student@university.edu", "hashed_pw", "John", "Doe");
        user.EnableMfa("TESTMFASECRET");

        var roles = new[] { "Student" };

        var (token, expiresAtUtc) = _jwtService.GenerateAccessToken(user, roles);

        Assert.NotNull(token);
        Assert.True(expiresAtUtc > DateTime.UtcNow.AddMinutes(9));
        Assert.True(expiresAtUtc <= DateTime.UtcNow.AddMinutes(11));

        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(token);

        Assert.Equal(_jwtSettings.Issuer, jwt.Issuer);
        Assert.Contains(_jwtSettings.Audience, jwt.Audiences);

        var subClaim = jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub);
        Assert.NotNull(subClaim);
        Assert.Equal(user.Id.ToString(), subClaim.Value);

        var emailClaim = jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email);
        Assert.NotNull(emailClaim);
        Assert.Equal(user.Email, emailClaim.Value);

        var roleClaim = jwt.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        Assert.NotNull(roleClaim);
        Assert.Equal("Student", roleClaim.Value);
    }

    [Fact]
    public void GenerateRefreshToken_ReturnsActiveRefreshTokenWithSha256Hash()
    {
        var userId = Guid.NewGuid();
        var ip = "192.168.1.100";
        var fingerprint = "Chrome-Windows-Agent";

        var refreshToken = _jwtService.GenerateRefreshToken(userId, ip, fingerprint);

        Assert.NotNull(refreshToken);
        Assert.Equal(userId, refreshToken.UserId);
        Assert.Equal(ip, refreshToken.CreatedByIp);
        Assert.Equal(fingerprint, refreshToken.DeviceFingerprint);
        Assert.False(string.IsNullOrEmpty(refreshToken.TokenHash));
        Assert.True(refreshToken.IsActive);
        Assert.False(refreshToken.IsExpired);
        Assert.False(refreshToken.IsRevoked);
        Assert.True(refreshToken.ExpiresAtUtc > DateTime.UtcNow.AddDays(6));
    }
}
