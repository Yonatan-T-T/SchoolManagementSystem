using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Security;

public class Argon2idPasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;       // 128-bit salt
    private const int HashSize = 32;       // 256-bit derived key
    private const int Iterations = 3;      // t = 3
    private const int MemoryCostKb = 65536;// m = 64 MB
    private const int Lanes = 4;           // p = 4 parallelism

    public string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("Password cannot be null or empty.", nameof(password));

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = GenerateHash(password, salt, Iterations, MemoryCostKb, Lanes);

        // Standard Modular Crypt Format: $argon2id$v=19$m=65536,t=3,p=4$<salt>$<hash>
        return $"$argon2id$v=19$m={MemoryCostKb},t={Iterations},p={Lanes}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string hashedPassword)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hashedPassword))
            return false;

        try
        {
            var parts = hashedPassword.Split('$');
            if (parts.Length != 6 || parts[1] != "argon2id")
                return false;

            // Parse parameters
            var paramParts = parts[3].Split(',');
            int memory = int.Parse(paramParts[0].Replace("m=", ""));
            int iterations = int.Parse(paramParts[1].Replace("t=", ""));
            int parallelism = int.Parse(paramParts[2].Replace("p=", ""));

            byte[] salt = Convert.FromBase64String(parts[4]);
            byte[] expectedHash = Convert.FromBase64String(parts[5]);

            byte[] computedHash = GenerateHash(password, salt, iterations, memory, parallelism);

            return CryptographicOperations.FixedTimeEquals(computedHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }

    private static byte[] GenerateHash(string password, byte[] salt, int iterations, int memoryKb, int parallelism)
    {
        byte[] passwordBytes = Encoding.UTF8.GetBytes(password);

        var builder = new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13)
            .WithIterations(iterations)
            .WithMemoryAsKB(memoryKb)
            .WithParallelism(parallelism)
            .WithSalt(salt);

        var generator = new Argon2BytesGenerator();
        generator.Init(builder.Build());

        byte[] result = new byte[HashSize];
        generator.GenerateBytes(passwordBytes, result, 0, result.Length);

        return result;
    }
}
