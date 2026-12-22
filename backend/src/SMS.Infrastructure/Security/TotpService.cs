using System.Security.Cryptography;
using System.Text;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Security;

public class TotpService : ITotpService
{
    private const int StepDurationSeconds = 30;
    private const int Digits = 6;
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string GenerateSecret()
    {
        byte[] secretBytes = RandomNumberGenerator.GetBytes(20); // 160-bit secret
        return ToBase32String(secretBytes);
    }

    public string GenerateCurrentCode(string secret)
    {
        byte[] secretBytes = FromBase32String(secret);
        long currentTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long currentStep = currentTimestamp / StepDurationSeconds;
        int code = ComputeTotp(secretBytes, currentStep);
        return code.ToString($"D{Digits}");
    }

    public string GenerateQrCodeUri(string email, string secret, string issuer = "UniversitySMS")
    {
        string encodedIssuer = Uri.EscapeDataString(issuer);
        string encodedEmail = Uri.EscapeDataString(email);
        return $"otpauth://totp/{encodedIssuer}:{encodedEmail}?secret={secret}&issuer={encodedIssuer}&algorithm=SHA1&digits={Digits}&period={StepDurationSeconds}";
    }

    public bool VerifyCode(string secret, string code, int allowedDriftSteps = 1) =>
        VerifyCodeStep(secret, code, allowedDriftSteps).HasValue;

    public long? VerifyCodeStep(string secret, string code, int allowedDriftSteps = 1)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code))
            return null;

        code = code.Trim();
        if (code.Length != Digits || !int.TryParse(code, out int parsedCode))
            return null;

        byte[] secretBytes;
        try
        {
            secretBytes = FromBase32String(secret);
        }
        catch
        {
            return null;
        }

        long currentStep = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepDurationSeconds;

        // Check every step in the window (no early exit) and return the latest match.
        long? matched = null;
        for (int i = -allowedDriftSteps; i <= allowedDriftSteps; i++)
        {
            long step = currentStep + i;
            if (ComputeTotp(secretBytes, step) == parsedCode)
                matched = step;
        }

        return matched;
    }

    private static int ComputeTotp(byte[] secretKey, long step)
    {
        byte[] stepBytes = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(stepBytes);
        }

        using var hmac = new HMACSHA1(secretKey);
        byte[] hash = hmac.ComputeHash(stepBytes);

        // Dynamic truncation (RFC 4226)
        int offset = hash[^1] & 0x0F;
        int binaryCode = ((hash[offset] & 0x7F) << 24)
                       | ((hash[offset + 1] & 0xFF) << 16)
                       | ((hash[offset + 2] & 0xFF) << 8)
                       | (hash[offset + 3] & 0xFF);

        int divisor = (int)Math.Pow(10, Digits);
        return binaryCode % divisor;
    }

    private static string ToBase32String(byte[] bytes)
    {
        var sb = new StringBuilder();
        int bits = 0;
        int value = 0;

        foreach (byte b in bytes)
        {
            value = (value << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Base32Alphabet[(value >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }

        if (bits > 0)
        {
            sb.Append(Base32Alphabet[(value << (5 - bits)) & 31]);
        }

        return sb.ToString();
    }

    private static byte[] FromBase32String(string base32)
    {
        string clean = base32.Trim().ToUpperInvariant().Replace("=", "");
        var output = new List<byte>();
        int bits = 0;
        int value = 0;

        foreach (char c in clean)
        {
            int index = Base32Alphabet.IndexOf(c);
            if (index == -1)
                throw new ArgumentException($"Invalid base32 character: {c}");

            value = (value << 5) | index;
            bits += 5;

            if (bits >= 8)
            {
                output.Add((byte)((value >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }

        return output.ToArray();
    }
}
