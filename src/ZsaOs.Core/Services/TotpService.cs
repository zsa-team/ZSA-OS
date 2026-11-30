using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace ZsaOs.Core.Services;

/// <summary>
/// Pure RFC 6238 TOTP (HMAC-SHA1, 6 digits, 30s period), RFC 4648 Base32,
/// recovery code generation/hashing, and Windows DPAPI local secret protection.
/// </summary>
public static class TotpService
{
    public const int DefaultDigits = 6;
    public const int DefaultPeriodSeconds = 30;

    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const string RecoveryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("ZSA-OS-9.0-DPAPI-TOTP-ENTROPY");

    public static string GenerateSecretBase32(int numBytes = 20)
    {
        if (numBytes < 10) numBytes = 10;
        var bytes = RandomNumberGenerator.GetBytes(numBytes);
        return EncodeBase32(bytes);
    }

    public static string EncodeBase32(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return string.Empty;

        int outputLength = (data.Length * 8 + 4) / 5;
        var sb = new StringBuilder(outputLength);
        int buffer = data[0];
        int next = 1;
        int bitsLeft = 8;

        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer = (buffer << 8) | data[next++];
                    bitsLeft += 8;
                }
                else
                {
                    int pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }

            int index = (buffer >> (bitsLeft - 5)) & 0x1F;
            bitsLeft -= 5;
            sb.Append(Base32Alphabet[index]);
        }

        return sb.ToString();
    }

    public static string EncodeBase32(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return EncodeBase32(data.AsSpan());
    }

    public static byte[] DecodeBase32(string base32)
    {
        if (string.IsNullOrWhiteSpace(base32))
        {
            return Array.Empty<byte>();
        }

        var cleaned = new StringBuilder(base32.Length);
        foreach (char ch in base32)
        {
            if (char.IsWhiteSpace(ch) || ch is '-' or '=') continue;
            cleaned.Append(char.ToUpperInvariant(ch));
        }

        if (cleaned.Length == 0)
        {
            return Array.Empty<byte>();
        }

        var result = new List<byte>(cleaned.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        for (int i = 0; i < cleaned.Length; i++)
        {
            int val = Base32Alphabet.IndexOf(cleaned[i]);
            if (val < 0)
            {
                throw new FormatException($"Invalid Base32 character '{cleaned[i]}'.");
            }

            buffer = (buffer << 5) | val;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                result.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }

        return result.ToArray();
    }

    public static string BuildOtpAuthUri(string account, string secret, string issuer = "ZSA_OS")
    {
        var safeIssuer = string.IsNullOrWhiteSpace(issuer) ? "ZSA_OS" : issuer.Trim();
        var safeAccount = string.IsNullOrWhiteSpace(account) ? "student" : account.Trim();
        var cleanSecret = (secret ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).Trim().ToUpperInvariant();

        var escapedIssuer = Uri.EscapeDataString(safeIssuer);
        var escapedAccount = Uri.EscapeDataString(safeAccount);

        return $"otpauth://totp/{escapedIssuer}:{escapedAccount}?secret={cleanSecret}&issuer={escapedIssuer}&algorithm=SHA1&digits={DefaultDigits}&period={DefaultPeriodSeconds}";
    }

    public static string ComputeCode(string secretBase32, DateTimeOffset? utcNow = null)
    {
        var key = DecodeBase32(secretBase32);
        if (key.Length == 0)
        {
            throw new ArgumentException("TOTP secret cannot be empty.", nameof(secretBase32));
        }

        var now = (utcNow ?? DateTimeOffset.UtcNow).ToUniversalTime();
        long timestep = now.ToUnixTimeSeconds() / DefaultPeriodSeconds;
        return ComputeCodeForTimestep(key, timestep);
    }

    public static bool VerifyCode(
        string secretBase32,
        string code,
        DateTimeOffset? utcNow = null,
        int allowedDriftSteps = 1)
    {
        if (string.IsNullOrWhiteSpace(secretBase32) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var normalizedCode = string.Concat(code.Where(char.IsDigit));
        if (normalizedCode.Length != DefaultDigits)
        {
            return false;
        }

        byte[] key;
        try
        {
            key = DecodeBase32(secretBase32);
        }
        catch
        {
            return false;
        }

        if (key.Length == 0)
        {
            return false;
        }

        int drift = Math.Clamp(allowedDriftSteps, 0, 5);
        var now = (utcNow ?? DateTimeOffset.UtcNow).ToUniversalTime();
        long currentStep = now.ToUnixTimeSeconds() / DefaultPeriodSeconds;
        var candidateBytes = Encoding.ASCII.GetBytes(normalizedCode);

        bool matched = false;
        for (long offset = -drift; offset <= drift; offset++)
        {
            long step = currentStep + offset;
            if (step < 0) continue;

            var expected = ComputeCodeForTimestep(key, step);
            var expectedBytes = Encoding.ASCII.GetBytes(expected);
            if (CryptographicOperations.FixedTimeEquals(candidateBytes, expectedBytes))
            {
                matched = true;
            }
        }

        return matched;
    }

    public static List<string> GenerateRecoveryCodes(int count = 6)
    {
        int clamped = Math.Clamp(count, 1, 20);
        var codes = new List<string>(clamped);
        Span<byte> randomBytes = stackalloc byte[8];
        Span<char> chars = stackalloc char[9];

        for (int i = 0; i < clamped; i++)
        {
            RandomNumberGenerator.Fill(randomBytes);
            for (int j = 0; j < 4; j++)
            {
                chars[j] = RecoveryAlphabet[randomBytes[j] % RecoveryAlphabet.Length];
            }
            chars[4] = '-';
            for (int j = 0; j < 4; j++)
            {
                chars[5 + j] = RecoveryAlphabet[randomBytes[4 + j] % RecoveryAlphabet.Length];
            }
            codes.Add(new string(chars));
        }

        return codes;
    }

    public static string HashRecoveryCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return string.Empty;
        }

        var normalized = NormalizeRecoveryCode(code);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"zsa-recovery-v9:{normalized}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool VerifyRecoveryCode(string code, string expectedHash)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(expectedHash))
        {
            return false;
        }

        var actualBytes = Encoding.ASCII.GetBytes(HashRecoveryCode(code));
        var expectedBytes = Encoding.ASCII.GetBytes(expectedHash.Trim().ToLowerInvariant());
        if (actualBytes.Length != expectedBytes.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }

    public static bool VerifyRecoveryCode(string code, IEnumerable<string> hashedCodes, out string? matchedHash)
    {
        matchedHash = null;
        if (string.IsNullOrWhiteSpace(code) || hashedCodes is null)
        {
            return false;
        }

        var actual = HashRecoveryCode(code);
        var actualBytes = Encoding.ASCII.GetBytes(actual);

        foreach (var candidate in hashedCodes)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var expectedBytes = Encoding.ASCII.GetBytes(candidate.Trim().ToLowerInvariant());
            if (actualBytes.Length == expectedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
            {
                matchedHash = candidate;
                return true;
            }
        }

        return false;
    }

    public static string ProtectLocalSecret(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
        {
            return string.Empty;
        }

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var protectedBytes = DpapiProtect(plainBytes, DpapiEntropy);
        return Convert.ToBase64String(protectedBytes);
    }

    public static string UnprotectLocalSecret(string protectedBase64)
    {
        if (string.IsNullOrWhiteSpace(protectedBase64))
        {
            return string.Empty;
        }

        var protectedBytes = Convert.FromBase64String(protectedBase64.Trim());
        var plainBytes = DpapiUnprotect(protectedBytes, DpapiEntropy);
        return Encoding.UTF8.GetString(plainBytes);
    }

    private static string ComputeCodeForTimestep(byte[] key, long timestep)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, timestep);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(key, counter, hash);

        int offset = hash[19] & 0x0F;
        int binary =
            ((hash[offset] & 0x7F) << 24) |
            ((hash[offset + 1] & 0xFF) << 16) |
            ((hash[offset + 2] & 0xFF) << 8) |
            (hash[offset + 3] & 0xFF);

        int otp = binary % 1_000_000;
        return otp.ToString("D6");
    }

    private static string NormalizeRecoveryCode(string code) =>
        string.Concat(code.Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private const uint CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        ref DataBlob pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        ref DataBlob pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    private static byte[] DpapiProtect(byte[] input, byte[] entropy)
    {
        var inHandle = GCHandle.Alloc(input, GCHandleType.Pinned);
        var entropyHandle = GCHandle.Alloc(entropy, GCHandleType.Pinned);
        DataBlob outBlob = default;

        try
        {
            var inBlob = new DataBlob { cbData = input.Length, pbData = inHandle.AddrOfPinnedObject() };
            var entropyBlob = new DataBlob { cbData = entropy.Length, pbData = entropyHandle.AddrOfPinnedObject() };

            if (!CryptProtectData(ref inBlob, "ZSA_OS_LOCAL_SECRET", ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob))
            {
                throw new CryptographicException($"Windows DPAPI CryptProtectData failed (Win32 error {Marshal.GetLastWin32Error()}).");
            }

            var output = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
            return output;
        }
        finally
        {
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
            if (inHandle.IsAllocated) inHandle.Free();
            if (entropyHandle.IsAllocated) entropyHandle.Free();
        }
    }

    private static byte[] DpapiUnprotect(byte[] input, byte[] entropy)
    {
        var inHandle = GCHandle.Alloc(input, GCHandleType.Pinned);
        var entropyHandle = GCHandle.Alloc(entropy, GCHandleType.Pinned);
        DataBlob outBlob = default;

        try
        {
            var inBlob = new DataBlob { cbData = input.Length, pbData = inHandle.AddrOfPinnedObject() };
            var entropyBlob = new DataBlob { cbData = entropy.Length, pbData = entropyHandle.AddrOfPinnedObject() };

            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob))
            {
                throw new CryptographicException($"Windows DPAPI CryptUnprotectData failed (Win32 error {Marshal.GetLastWin32Error()}).");
            }

            var output = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, output, 0, outBlob.cbData);
            return output;
        }
        finally
        {
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
            if (inHandle.IsAllocated) inHandle.Free();
            if (entropyHandle.IsAllocated) entropyHandle.Free();
        }
    }
}
