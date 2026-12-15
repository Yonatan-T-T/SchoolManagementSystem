using Microsoft.Extensions.Options;
using SMS.Infrastructure.Security;

namespace SMS.UnitTests.Security;

public class DocumentSignerTests
{
    private const string Jwt1 = "jwt-secret-number-one-0123456789abcdef";
    private const string Jwt2 = "jwt-secret-number-two-0123456789abcdef";
    private const string Doc1 = "document-key-number-one-0123456789ab";
    private const string Doc2 = "document-key-number-two-0123456789ab";

    private static DocumentSigner Make(string jwt, string? key = null, params string[] previous) =>
        new(Options.Create(new JwtSettings { SecretKey = jwt }), Options.Create(new DocumentSigningSettings { SecretKey = key, PreviousKeys = previous }));

    [Fact]
    public void WithoutADedicatedKey_FallsBackToTheJwtSecret_SoOldDocumentsStillVerify()
    {
        var sig = Make(Jwt1).Sign("payload");
        Assert.True(Make(Jwt1).Verify("payload", sig));
    }

    [Fact]
    public void WithADedicatedKey_RotatingTheJwtSecretDoesNotInvalidateDocuments()
    {
        var sig = Make(Jwt1, Doc1).Sign("payload");
        Assert.True(Make(Jwt2, Doc1).Verify("payload", sig));
    }

    [Fact]
    public void RotatedKey_VerifiesOldDocuments_ButSignsWithTheNewKey()
    {
        var oldSig = Make(Jwt1, Doc1).Sign("payload");
        var rotated = Make(Jwt1, Doc2, Doc1);
        Assert.True(rotated.Verify("payload", oldSig));
        Assert.NotEqual(oldSig, rotated.Sign("payload"));
        Assert.False(Make(Jwt1, Doc2).Verify("payload", oldSig)); // without the previous key it no longer verifies
    }

    [Fact]
    public void MovingFromJwtFallbackToADedicatedKey_KeepsOldDocumentsWhenTheJwtSecretIsListedAsPrevious()
    {
        var oldSig = Make(Jwt1).Sign("payload");
        Assert.True(Make(Jwt2, Doc1, Jwt1).Verify("payload", oldSig));
    }

    [Fact]
    public void TamperedPayloadOrShortKey_IsRejected()
    {
        var s = Make(Jwt1, Doc1);
        Assert.False(s.Verify("other", s.Sign("payload")));
        Assert.Throws<InvalidOperationException>(() => Make(Jwt1, "too-short"));
    }
}
