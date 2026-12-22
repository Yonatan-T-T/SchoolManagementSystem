using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Security;

public class AesSensitiveDataProtector : ISensitiveDataProtector
{
    private readonly byte[] _key;

    public AesSensitiveDataProtector(IConfiguration configuration)
        : this(configuration["Security:DataProtectionKey"] ?? string.Empty)
    {
    }

    /// <summary>For tools and tests that have the key but no configuration.</summary>
    public AesSensitiveDataProtector(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey))
            throw new InvalidOperationException("Security:DataProtectionKey is not configured.");

        byte[] keyBytes = Encoding.UTF8.GetBytes(rawKey);
        _key = SHA256.HashData(keyBytes); // 256-bit key
    }

    public string Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return plainText;

        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);

        // 12-byte nonce (standard for AES-GCM)
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] cipherText = new byte[plainBytes.Length];
        byte[] tag = new byte[16]; // 128-bit authentication tag

        using var aesGcm = new AesGcm(_key, 16);
        aesGcm.Encrypt(nonce, plainBytes, cipherText, tag);

        // Format: [12-byte nonce][16-byte tag][ciphertext] -> Base64
        byte[] combined = new byte[nonce.Length + tag.Length + cipherText.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherText, 0, combined, nonce.Length + tag.Length, cipherText.Length);

        return "enc$" + Convert.ToBase64String(combined);
    }

    public string Unprotect(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText) || !cipherText.StartsWith("enc$"))
            return cipherText;

        byte[] combined = Convert.FromBase64String(cipherText[4..]);

        if (combined.Length < 12 + 16)
            throw new CryptographicException("Invalid ciphertext payload length.");

        byte[] nonce = new byte[12];
        byte[] tag = new byte[16];
        byte[] cipherBytes = new byte[combined.Length - 12 - 16];

        Buffer.BlockCopy(combined, 0, nonce, 0, 12);
        Buffer.BlockCopy(combined, 12, tag, 0, 16);
        Buffer.BlockCopy(combined, 28, cipherBytes, 0, cipherBytes.Length);

        byte[] plainBytes = new byte[cipherBytes.Length];

        using var aesGcm = new AesGcm(_key, 16);
        aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
