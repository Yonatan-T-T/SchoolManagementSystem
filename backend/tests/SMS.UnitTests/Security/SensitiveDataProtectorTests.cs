using Microsoft.Extensions.Configuration;
using SMS.Infrastructure.Security;
using Xunit;

namespace SMS.UnitTests.Security;

public class SensitiveDataProtectorTests
{
    private readonly AesSensitiveDataProtector _protector;

    public SensitiveDataProtectorTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:DataProtectionKey"] = "TestSensitiveDataProtectionKey32BytesLong!"
            })
            .Build();

        _protector = new AesSensitiveDataProtector(configuration);
    }

    [Fact]
    public void Protect_EncryptsDataWithEncPrefix()
    {
        string ssn = "123-45-6789";

        string encrypted = _protector.Protect(ssn);

        Assert.NotNull(encrypted);
        Assert.StartsWith("enc$", encrypted);
        Assert.NotEqual(ssn, encrypted);
    }

    [Fact]
    public void Unprotect_DecryptsBackToOriginalText()
    {
        string nationalId = "ID-987654321-XYZ";

        string encrypted = _protector.Protect(nationalId);
        string decrypted = _protector.Unprotect(encrypted);

        Assert.Equal(nationalId, decrypted);
    }

    [Fact]
    public void Unprotect_TamperedCiphertext_ThrowsCryptographicException()
    {
        string data = "SensitiveFinancialRecord";
        string encrypted = _protector.Protect(data);

        // Tamper with the base64 content
        string rawBase64 = encrypted.Substring(4);
        byte[] bytes = Convert.FromBase64String(rawBase64);
        bytes[^1] ^= 0xFF; // Flip last byte of ciphertext/tag
        string tampered = "enc$" + Convert.ToBase64String(bytes);

        Assert.ThrowsAny<Exception>(() => _protector.Unprotect(tampered));
    }
}
