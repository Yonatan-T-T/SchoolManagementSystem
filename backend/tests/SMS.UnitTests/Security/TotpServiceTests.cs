using SMS.Infrastructure.Security;
using Xunit;

namespace SMS.UnitTests.Security;

public class TotpServiceTests
{
    private readonly TotpService _totpService = new();

    [Fact]
    public void GenerateSecret_ReturnsValidBase32Key()
    {
        string secret = _totpService.GenerateSecret();

        Assert.NotNull(secret);
        Assert.Equal(32, secret.Length); // 20 bytes * 8 / 5 = 32 Base32 chars
        Assert.Matches("^[A-Z2-7]+$", secret);
    }

    [Fact]
    public void GenerateCode_ThenVerify_ReturnsTrue()
    {
        string secret = _totpService.GenerateSecret();
        string code = _totpService.GenerateCurrentCode(secret);

        Assert.Equal(6, code.Length);
        Assert.True(int.TryParse(code, out _));

        bool isValid = _totpService.VerifyCode(secret, code);
        Assert.True(isValid);
    }

    [Fact]
    public void VerifyCode_WrongCode_ReturnsFalse()
    {
        string secret = _totpService.GenerateSecret();
        string wrongCode = "999999";

        string currentCode = _totpService.GenerateCurrentCode(secret);
        if (wrongCode == currentCode)
        {
            wrongCode = "000000";
        }

        bool isValid = _totpService.VerifyCode(secret, wrongCode);
        Assert.False(isValid);
    }

    [Fact]
    public void GenerateQrCodeUri_FormatsCorrectOtpAuthScheme()
    {
        string email = "registrar@university.edu";
        string secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";

        string uri = _totpService.GenerateQrCodeUri(email, secret);

        Assert.StartsWith("otpauth://totp/", uri);
        Assert.Contains(Uri.EscapeDataString(email), uri);
        Assert.Contains($"secret={secret}", uri);
        Assert.Contains("issuer=UniversitySMS", uri);
        Assert.Contains("digits=6", uri);
        Assert.Contains("period=30", uri);
    }
}
