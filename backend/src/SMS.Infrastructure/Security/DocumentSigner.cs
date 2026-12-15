using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Security;

/// <summary>
/// Key for signing issued documents (transcripts, letters). Kept apart from the JWT secret so rotating one
/// never invalidates the other. When <see cref="SecretKey"/> is empty the JWT secret is used, which keeps documents
/// issued before this setting existed verifiable.
/// </summary>
public class DocumentSigningSettings
{
    public const string SectionName = "DocumentSigning";
    public const int MinKeyLength = 32;

    /// <summary>Key used to sign new documents. At least 32 characters.</summary>
    public string? SecretKey { get; set; }

    /// <summary>Keys that signed documents in the past. They verify only; they never sign. Add the old key here when rotating.</summary>
    public string[] PreviousKeys { get; set; } = [];
}

/// <summary>HMAC-SHA256 under a key derived from the signing secret, with a purpose label so it can never collide with JWT use.</summary>
public sealed class DocumentSigner : IDocumentSigner
{
    private readonly byte[] _signKey;
    private readonly List<byte[]> _verifyKeys;

    public DocumentSigner(IOptions<JwtSettings> jwt, IOptions<DocumentSigningSettings> signing)
    {
        string? dedicated = signing.Value.SecretKey;
        if (!string.IsNullOrWhiteSpace(dedicated) && dedicated.Length < DocumentSigningSettings.MinKeyLength)
            throw new InvalidOperationException($"DocumentSigning:SecretKey must be at least {DocumentSigningSettings.MinKeyLength} characters.");

        _signKey = Derive(string.IsNullOrWhiteSpace(dedicated) ? jwt.Value.SecretKey : dedicated);
        _verifyKeys = new List<byte[]> { _signKey };
        foreach (var old in signing.Value.PreviousKeys.Where(k => !string.IsNullOrWhiteSpace(k)))
            _verifyKeys.Add(Derive(old));
    }

    private static byte[] Derive(string secret)
    {
        using var derive = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return derive.ComputeHash(Encoding.UTF8.GetBytes("sms-document-signing-v1"));
    }

    private static string Mac(byte[] key, string payload) =>
        Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

    public string Sign(string payload) => Mac(_signKey, payload);

    public bool Verify(string payload, string signature)
    {
        var given = Encoding.ASCII.GetBytes(signature ?? string.Empty);
        bool ok = false;
        foreach (var key in _verifyKeys) // no early exit: same work whichever key matches
            ok |= CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Mac(key, payload)), given);
        return ok;
    }
}
