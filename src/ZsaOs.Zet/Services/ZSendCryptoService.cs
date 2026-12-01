using System.Security.Cryptography;
using System.Text;

namespace ZsaOs.Zet.Services;

/// <summary>
/// WebCrypto-compatible AES-256-GCM encryption/decryption using PBKDF2-HMAC-SHA256 (100,000 iterations).
/// Wire layout shared with mobile: [ZSA1][16-byte salt][12-byte IV][ciphertext][16-byte GCM tag].
/// Reads older unprefixed payloads and version-one ZSND payloads.
/// </summary>
public static class ZSendCryptoService
{
    public const int SaltSize = 16;
    public const int NonceSize = 12;
    public const int TagSize = 16;
    public const int KeySize = 32;
    public const int Pbkdf2Iterations = 100_000;

    private static ReadOnlySpan<byte> MagicHeader => "ZSA1"u8;

    public static byte[] Encrypt(byte[] plaintext, string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Hasło szyfrowania nie może być puste.", nameof(password));
        }

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var key = DeriveKey(password, salt);

        try
        {
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[TagSize];

            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintext, ciphertext, tag);

            var headerSize = MagicHeader.Length;
            var output = new byte[headerSize + SaltSize + NonceSize + ciphertext.Length + TagSize];
            MagicHeader.CopyTo(output);
            salt.CopyTo(output, headerSize);
            nonce.CopyTo(output, headerSize + SaltSize);
            ciphertext.CopyTo(output, headerSize + SaltSize + NonceSize);
            tag.CopyTo(output, output.Length - TagSize);
            return output;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public static byte[] Decrypt(byte[] encryptedPayload, string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Wprowadź hasło odszyfrowania.", nameof(password));
        }

        var packed = encryptedPayload.AsSpan();
        var offset = packed.StartsWith(MagicHeader) ? MagicHeader.Length
            : packed.StartsWith("ZSND\x01"u8) ? 5 : 0;

        var remaining = encryptedPayload.Length - offset;
        if (remaining < SaltSize + NonceSize + TagSize)
        {
            throw new CryptographicException("Plik zaszyfrowany jest uszkodzony lub niekompletny.");
        }

        var salt = new byte[SaltSize];
        var nonce = new byte[NonceSize];
        var cipherLen = remaining - SaltSize - NonceSize - TagSize;
        var ciphertext = new byte[cipherLen];
        var tag = new byte[TagSize];

        Buffer.BlockCopy(encryptedPayload, offset, salt, 0, SaltSize);
        Buffer.BlockCopy(encryptedPayload, offset + SaltSize, nonce, 0, NonceSize);
        Buffer.BlockCopy(encryptedPayload, offset + SaltSize + NonceSize, ciphertext, 0, cipherLen);
        Buffer.BlockCopy(encryptedPayload, offset + SaltSize + NonceSize + cipherLen, tag, 0, TagSize);

        var key = DeriveKey(password, salt);
        try
        {
            var plaintext = new byte[cipherLen];
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
            return plaintext;
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new CryptographicException("Nieprawidłowe hasło AES-256 lub uszkodzone dane.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] DeriveKey(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            KeySize);
    }
}
