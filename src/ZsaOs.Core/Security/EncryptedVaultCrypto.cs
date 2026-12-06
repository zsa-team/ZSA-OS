using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace ZsaOs.Core.Security;

public enum VaultReadStatus
{
    Success = 0,
    NotFound = 1,
    LegacyPlaintext = 2,
    TamperDetected = 3,
    RollbackDetected = 4
}

public sealed record VaultReadResult(
    VaultReadStatus Status,
    byte[]? Plaintext,
    long Epoch,
    string Reason);

public sealed record VaultWriteResult(
    long Epoch,
    string Sha256,
    bool AclHardened);

/// <summary>
/// ZSA_VAULT_V2 authenticated local storage encryption (AES-256-GCM + Windows DPAPI + HKDF-SHA256 hardware entropy
/// + HKCU Anti-Rollback Integrity Tracker + NTFS ACL/Attribute hardening + 2-pass Zero-Fill deletion).
/// Uses zero external NuGet dependencies.
/// </summary>
public static class EncryptedVaultCrypto
{
    public const string AlgorithmName = "AES-256-GCM + DPAPI-HKDF";
    public const byte FormatVersion = 2;

    private static readonly byte[] MagicBytes = "ZSA2"u8.ToArray();
    private const int AesKeySizeBytes = 32;
    private const int NonceSizeBytes = 12;
    private const int TagSizeBytes = 16;
    private const int HeaderFixedSizeBeforeKey = 4 + 1 + 2; // Magic(4) + Ver(1) + DpapiKeyLen(2)
    private const int HeaderFixedSizeAfterKey = 8 + NonceSizeBytes + TagSizeBytes; // Epoch(8) + Nonce(12) + Tag(16)

    private const uint CryptProtectUiForbidden = 0x1;
    private const string IntegrityRegistryRoot = @"Software\ZSA_OS\VaultIntegrity";
    private const string InternalPepper = "ZSA-OS-9.4.0-VAULT-V2-PEPPER-AT-MANS-LOMZA-2026";
    private static readonly byte[] HkdfSalt = "ZSA_OS_VAULT_V2_SALT_9400"u8.ToArray();
    private static readonly byte[] HkdfEntropyInfo = "zsa-vault-v2-dpapi-entropy"u8.ToArray();

    private static readonly Lazy<HardwareBinding> CachedBinding = new(ComputeHardwareBinding, isThreadSafe: true);

    private sealed record HardwareBinding(byte[] DpapiEntropy, string MachineFingerprint);

    public static bool HasMagicHeader(ReadOnlySpan<byte> data) =>
        data.Length >= MagicBytes.Length &&
        data[0] == MagicBytes[0] &&
        data[1] == MagicBytes[1] &&
        data[2] == MagicBytes[2] &&
        data[3] == MagicBytes[3];

    public static bool LooksLikeLegacyPlaintextJson(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0 || HasMagicHeader(data))
        {
            return false;
        }

        int offset = 0;
        // Skip optional UTF-8 BOM
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
        {
            offset = 3;
        }

        while (offset < data.Length && data[offset] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
        {
            offset++;
        }

        return offset < data.Length && data[offset] == (byte)'{';
    }

    public static byte[] Seal(ReadOnlySpan<byte> plaintext, string fileLabel, long epoch)
    {
        if (epoch < 1)
        {
            epoch = 1;
        }

        var binding = CachedBinding.Value;
        var aesKey = new byte[AesKeySizeBytes];
        var nonce = new byte[NonceSizeBytes];
        var tag = new byte[TagSizeBytes];
        var ciphertext = new byte[plaintext.Length];

        try
        {
            RandomNumberGenerator.Fill(aesKey);
            RandomNumberGenerator.Fill(nonce);

            var aad = BuildAad(fileLabel, binding.MachineFingerprint, epoch);
            using (var aes = new AesGcm(aesKey, TagSizeBytes))
            {
                aes.Encrypt(nonce, plaintext, ciphertext, tag, aad);
            }

            var dpapiSealedKey = DpapiProtect(aesKey, binding.DpapiEntropy);
            if (dpapiSealedKey.Length > ushort.MaxValue)
            {
                throw new CryptographicException("DPAPI sealed key exceeds envelope limit.");
            }

            int totalLength = HeaderFixedSizeBeforeKey + dpapiSealedKey.Length + HeaderFixedSizeAfterKey + ciphertext.Length;
            var envelope = new byte[totalLength];
            int pos = 0;

            MagicBytes.CopyTo(envelope, pos);
            pos += MagicBytes.Length;

            envelope[pos++] = FormatVersion;

            BinaryPrimitives.WriteUInt16LittleEndian(envelope.AsSpan(pos, 2), (ushort)dpapiSealedKey.Length);
            pos += 2;

            dpapiSealedKey.CopyTo(envelope, pos);
            pos += dpapiSealedKey.Length;

            BinaryPrimitives.WriteInt64LittleEndian(envelope.AsSpan(pos, 8), epoch);
            pos += 8;

            nonce.CopyTo(envelope, pos);
            pos += NonceSizeBytes;

            tag.CopyTo(envelope, pos);
            pos += TagSizeBytes;

            ciphertext.CopyTo(envelope, pos);

            return envelope;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(aesKey);
        }
    }

    public static VaultReadResult Unseal(ReadOnlySpan<byte> envelope, string fileLabel)
    {
        if (envelope.Length < HeaderFixedSizeBeforeKey + HeaderFixedSizeAfterKey)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, 0, "Vault envelope is truncated.");
        }

        if (!HasMagicHeader(envelope))
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, 0, "Invalid vault magic header.");
        }

        byte version = envelope[4];
        if (version != FormatVersion)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, 0, $"Unsupported vault version: {version}.");
        }

        ushort dpapiKeyLen = BinaryPrimitives.ReadUInt16LittleEndian(envelope.Slice(5, 2));
        int minLength = HeaderFixedSizeBeforeKey + dpapiKeyLen + HeaderFixedSizeAfterKey;
        if (dpapiKeyLen == 0 || envelope.Length < minLength)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, 0, "Corrupted DPAPI key length in vault header.");
        }

        int pos = HeaderFixedSizeBeforeKey;
        var dpapiSealedKey = envelope.Slice(pos, dpapiKeyLen).ToArray();
        pos += dpapiKeyLen;

        long epoch = BinaryPrimitives.ReadInt64LittleEndian(envelope.Slice(pos, 8));
        pos += 8;
        if (epoch < 1)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, epoch, "Invalid vault epoch.");
        }

        var nonce = envelope.Slice(pos, NonceSizeBytes);
        pos += NonceSizeBytes;

        var tag = envelope.Slice(pos, TagSizeBytes);
        pos += TagSizeBytes;

        var ciphertext = envelope.Slice(pos);

        var binding = CachedBinding.Value;
        byte[]? aesKey = null;
        try
        {
            aesKey = DpapiUnprotect(dpapiSealedKey, binding.DpapiEntropy);
            if (aesKey.Length != AesKeySizeBytes)
            {
                return new VaultReadResult(VaultReadStatus.TamperDetected, null, epoch, "Invalid unsealed AES key length.");
            }

            var plaintext = new byte[ciphertext.Length];
            var aad = BuildAad(fileLabel, binding.MachineFingerprint, epoch);
            using (var aes = new AesGcm(aesKey, TagSizeBytes))
            {
                aes.Decrypt(nonce, ciphertext, tag, plaintext, aad);
            }

            return new VaultReadResult(VaultReadStatus.Success, plaintext, epoch, "OK");
        }
        catch (AuthenticationTagMismatchException)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, epoch, "AES-256-GCM authentication tag mismatch (file modified or AAD tampered).");
        }
        catch (CryptographicException ex)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, epoch, $"Cryptographic verification failed: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, epoch, $"Vault decryption error: {ex.Message}");
        }
        finally
        {
            if (aesKey is not null)
            {
                CryptographicOperations.ZeroMemory(aesKey);
            }
        }
    }

    public static VaultWriteResult SealToFile(
        string filePath,
        ReadOnlySpan<byte> plaintext,
        string fileLabel,
        bool trackIntegrity = true,
        bool applyHardening = true,
        long? explicitEpoch = null)
    {
        var fullPath = Path.GetFullPath(filePath);
        var directory = Path.GetDirectoryName(fullPath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(directory);

        long nextEpoch;
        if (explicitEpoch.HasValue && explicitEpoch.Value >= 1)
        {
            nextEpoch = explicitEpoch.Value;
        }
        else if (trackIntegrity && TryGetIntegrityRecord(fullPath, out long currentEpoch, out _))
        {
            nextEpoch = currentEpoch + 1;
        }
        else
        {
            nextEpoch = 1;
        }

        var envelope = Seal(plaintext, fileLabel, nextEpoch);
        var sha256 = ComputeSha256Hex(envelope);

        var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(envelope, 0, envelope.Length);
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(fullPath))
            {
                try
                {
                    var attrs = File.GetAttributes(fullPath);
                    if ((attrs & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly)) != 0)
                    {
                        File.SetAttributes(fullPath, FileAttributes.Normal);
                    }
                }
                catch
                {
                    // Best-effort attribute clear before atomic replace
                }
            }

            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch
            {
            }
            throw;
        }

        if (trackIntegrity)
        {
            WriteIntegrityRecord(fullPath, nextEpoch, sha256);
        }

        bool aclHardened = applyHardening && ApplyVaultHardening(directory, fullPath);
        return new VaultWriteResult(nextEpoch, sha256, aclHardened);
    }

    public static VaultReadResult UnsealFromFile(
        string filePath,
        string fileLabel,
        bool verifyIntegrity = true)
    {
        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            return new VaultReadResult(VaultReadStatus.NotFound, null, 0, "Vault file not found.");
        }

        byte[] rawBytes;
        try
        {
            rawBytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception ex)
        {
            return new VaultReadResult(VaultReadStatus.TamperDetected, null, 0, $"Unable to read vault file: {ex.Message}");
        }

        long storedEpoch = 0;
        string storedSha256 = string.Empty;
        bool hasRecord = verifyIntegrity && TryGetIntegrityRecord(fullPath, out storedEpoch, out storedSha256);

        if (LooksLikeLegacyPlaintextJson(rawBytes))
        {
            if (hasRecord)
            {
                return new VaultReadResult(
                    VaultReadStatus.RollbackDetected,
                    null,
                    0,
                    "Plaintext JSON replacement detected after encrypted vault was initialized.");
            }

            return new VaultReadResult(
                VaultReadStatus.LegacyPlaintext,
                rawBytes,
                0,
                "Legacy plaintext JSON detected for first-time migration.");
        }

        var unsealed = Unseal(rawBytes, fileLabel);
        if (unsealed.Status != VaultReadStatus.Success)
        {
            return unsealed;
        }

        if (hasRecord)
        {
            if (unsealed.Epoch < storedEpoch)
            {
                return new VaultReadResult(
                    VaultReadStatus.RollbackDetected,
                    null,
                    unsealed.Epoch,
                    $"Anti-rollback triggered: vault epoch {unsealed.Epoch} is older than recorded epoch {storedEpoch}.");
            }

            var actualSha256 = ComputeSha256Hex(rawBytes);
            if (!string.Equals(actualSha256, storedSha256, StringComparison.OrdinalIgnoreCase))
            {
                return new VaultReadResult(
                    VaultReadStatus.RollbackDetected,
                    null,
                    unsealed.Epoch,
                    "Anti-rollback triggered: vault SHA-256 hash does not match recorded integrity hash.");
            }
        }

        return unsealed;
    }

    public static string GetIntegrityKeyName(string path)
    {
        var normalized = Path.GetFullPath(path).ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash).ToLowerInvariant()[..16];
    }

    public static bool HasIntegrityRecord(string path) =>
        TryGetIntegrityRecord(path, out _, out _);

    public static bool TryGetIntegrityRecord(string path, out long epoch, out string sha256)
    {
        epoch = 0;
        sha256 = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var subKeyPath = $"{IntegrityRegistryRoot}\\{GetIntegrityKeyName(path)}";
            using var key = Registry.CurrentUser.OpenSubKey(subKeyPath, writable: false);
            if (key is null)
            {
                return false;
            }

            var rawEpoch = key.GetValue("Epoch");
            var rawSha = key.GetValue("Sha256") as string;
            if (rawEpoch is null || string.IsNullOrWhiteSpace(rawSha))
            {
                return false;
            }

            epoch = Convert.ToInt64(rawEpoch);
            sha256 = rawSha.Trim().ToLowerInvariant();
            return epoch >= 1 && sha256.Length == 64;
        }
        catch
        {
            return false;
        }
    }

    public static void ClearIntegrityRecordForPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var keyName = GetIntegrityKeyName(path);
            using var root = Registry.CurrentUser.OpenSubKey(IntegrityRegistryRoot, writable: true);
            root?.DeleteSubKeyTree(keyName, throwOnMissingSubKey: false);
        }
        catch
        {
            // Non-fatal cleanup
        }
    }

    public static bool ApplyVaultHardening(string directoryPath, string filePath)
    {
        if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
        {
            try
            {
                var current = File.GetAttributes(filePath);
                File.SetAttributes(filePath, current | FileAttributes.Hidden | FileAttributes.System);
            }
            catch
            {
                // Non-fatal on restricted filesystems
            }
        }

        if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
        {
            return false;
        }

        try
        {
            if (!IsCurrentProcessElevated())
            {
                return false;
            }

            var normalizedDir = Path.GetFullPath(directoryPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!IsSafeDirectoryForAclHardening(normalizedDir))
            {
                return false;
            }

            var dirInfo = new DirectoryInfo(normalizedDir);
            var security = dirInfo.GetAccessControl();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);

            var existingRules = security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
            foreach (FileSystemAccessRule rule in existingRules)
            {
                security.RemoveAccessRuleSpecific(rule);
            }

            const InheritanceFlags inheritFlags = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            var systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var adminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);

            security.AddAccessRule(new FileSystemAccessRule(systemSid, FileSystemRights.FullControl, inheritFlags, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(adminsSid, FileSystemRights.FullControl, inheritFlags, PropagationFlags.None, AccessControlType.Allow));

            using var identity = WindowsIdentity.GetCurrent();
            if (identity.User is not null && !identity.User.Equals(systemSid) && !identity.User.Equals(adminsSid))
            {
                security.AddAccessRule(new FileSystemAccessRule(identity.User, FileSystemRights.FullControl, inheritFlags, PropagationFlags.None, AccessControlType.Allow));
            }

            dirInfo.SetAccessControl(security);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void ZeroFillAndDelete(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            try
            {
                File.SetAttributes(path, FileAttributes.Normal);
            }
            catch
            {
            }

            var info = new FileInfo(path);
            long length = info.Length;
            if (length > 0)
            {
                var buffer = new byte[(int)Math.Min(65536, length)];
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);

                // Pass 1: cryptographically strong random bytes
                long remaining = length;
                while (remaining > 0)
                {
                    int chunk = (int)Math.Min(buffer.Length, remaining);
                    RandomNumberGenerator.Fill(buffer.AsSpan(0, chunk));
                    fs.Write(buffer, 0, chunk);
                    remaining -= chunk;
                }
                fs.Flush(flushToDisk: true);

                // Pass 2: zeros
                Array.Clear(buffer, 0, buffer.Length);
                fs.Seek(0, SeekOrigin.Begin);
                remaining = length;
                while (remaining > 0)
                {
                    int chunk = (int)Math.Min(buffer.Length, remaining);
                    fs.Write(buffer, 0, chunk);
                    remaining -= chunk;
                }
                fs.Flush(flushToDisk: true);
                fs.SetLength(0);
                fs.Flush(flushToDisk: true);
            }
        }
        catch
        {
            // Fall through to File.Delete best-effort
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    private static void WriteIntegrityRecord(string fullPath, long epoch, string sha256)
    {
        try
        {
            var subKeyPath = $"{IntegrityRegistryRoot}\\{GetIntegrityKeyName(fullPath)}";
            using var key = Registry.CurrentUser.CreateSubKey(subKeyPath, writable: true);
            if (key is null) return;
            key.SetValue("Epoch", epoch, RegistryValueKind.QWord);
            key.SetValue("Sha256", sha256, RegistryValueKind.String);
            key.SetValue("UpdatedUtc", DateTimeOffset.UtcNow.ToString("O"), RegistryValueKind.String);
        }
        catch
        {
            // Best-effort when HKCU is restricted
        }
    }

    private static HardwareBinding ComputeHardwareBinding()
    {
        string machineGuid = ReadMachineGuid();
        string machineName = Environment.MachineName ?? "ZSA-HOST";

        var ikm = Encoding.UTF8.GetBytes($"{machineGuid}|{machineName}|{InternalPepper}");
        var entropy = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            ikm,
            outputLength: 32,
            salt: HkdfSalt,
            info: HkdfEntropyInfo);

        var fpHash = SHA256.HashData(Encoding.UTF8.GetBytes($"{machineGuid}|{machineName}|ZSA_FP_V2"));
        var fingerprint = Convert.ToHexString(fpHash).ToLowerInvariant()[..32];

        CryptographicOperations.ZeroMemory(ikm);
        return new HardwareBinding(entropy, fingerprint);
    }

    private static string ReadMachineGuid()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", writable: false);
            var guid = key?.GetValue("MachineGuid") as string;
            if (!string.IsNullOrWhiteSpace(guid))
            {
                return guid.Trim();
            }
        }
        catch
        {
        }

        return "ZSA-FALLBACK-MACHINE-GUID";
    }

    private static byte[] BuildAad(string fileLabel, string machineFingerprint, long epoch)
    {
        var label = string.IsNullOrWhiteSpace(fileLabel) ? "vault" : fileLabel.Trim().ToLowerInvariant();
        return Encoding.UTF8.GetBytes($"ZSA_VAULT_V2|{label}|{machineFingerprint}|epoch={epoch}");
    }

    private static string ComputeSha256Hex(ReadOnlySpan<byte> data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static bool IsCurrentProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsSafeDirectoryForAclHardening(string normalizedDir)
    {
        var root = Path.GetPathRoot(normalizedDir)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(normalizedDir, root, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string[] protectedRoots =
        {
            Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        };

        foreach (var protectedRoot in protectedRoots)
        {
            if (!string.IsNullOrWhiteSpace(protectedRoot) &&
                string.Equals(normalizedDir, protectedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static byte[] DpapiProtect(byte[] plaintext, byte[] entropy)
    {
        var dataIn = AllocBlob(plaintext);
        var entropyBlob = AllocBlob(entropy);
        var dataOut = default(DATA_BLOB);

        try
        {
            if (!CryptProtectData(
                    ref dataIn,
                    szDataDescr: "ZSA_VAULT_V2",
                    ref entropyBlob,
                    pvReserved: IntPtr.Zero,
                    pPromptStruct: IntPtr.Zero,
                    dwFlags: CryptProtectUiForbidden,
                    out dataOut))
            {
                int err = Marshal.GetLastWin32Error();
                throw new CryptographicException($"CryptProtectData failed with Win32 error 0x{err:X8}.");
            }

            var result = new byte[dataOut.cbData];
            Marshal.Copy(dataOut.pbData, result, 0, dataOut.cbData);
            return result;
        }
        finally
        {
            FreeBlob(ref dataIn, zeroFirst: true);
            FreeBlob(ref entropyBlob, zeroFirst: false);
            if (dataOut.pbData != IntPtr.Zero)
            {
                LocalFree(dataOut.pbData);
            }
        }
    }

    private static byte[] DpapiUnprotect(byte[] ciphertext, byte[] entropy)
    {
        var dataIn = AllocBlob(ciphertext);
        var entropyBlob = AllocBlob(entropy);
        var dataOut = default(DATA_BLOB);

        try
        {
            if (!CryptUnprotectData(
                    ref dataIn,
                    ppszDataDescr: IntPtr.Zero,
                    ref entropyBlob,
                    pvReserved: IntPtr.Zero,
                    pPromptStruct: IntPtr.Zero,
                    dwFlags: CryptProtectUiForbidden,
                    out dataOut))
            {
                int err = Marshal.GetLastWin32Error();
                throw new CryptographicException($"CryptUnprotectData failed with Win32 error 0x{err:X8}.");
            }

            var result = new byte[dataOut.cbData];
            Marshal.Copy(dataOut.pbData, result, 0, dataOut.cbData);
            return result;
        }
        finally
        {
            FreeBlob(ref dataIn, zeroFirst: false);
            FreeBlob(ref entropyBlob, zeroFirst: false);
            if (dataOut.pbData != IntPtr.Zero)
            {
                ZeroUnmanaged(dataOut.pbData, dataOut.cbData);
                LocalFree(dataOut.pbData);
            }
        }
    }

    private static DATA_BLOB AllocBlob(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return new DATA_BLOB { cbData = 0, pbData = IntPtr.Zero };
        }

        IntPtr ptr = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return new DATA_BLOB { cbData = bytes.Length, pbData = ptr };
    }

    private static void FreeBlob(ref DATA_BLOB blob, bool zeroFirst)
    {
        if (blob.pbData != IntPtr.Zero)
        {
            if (zeroFirst && blob.cbData > 0)
            {
                ZeroUnmanaged(blob.pbData, blob.cbData);
            }
            Marshal.FreeHGlobal(blob.pbData);
            blob.pbData = IntPtr.Zero;
            blob.cbData = 0;
        }
    }

    private static void ZeroUnmanaged(IntPtr ptr, int length)
    {
        for (int i = 0; i < length; i++)
        {
            Marshal.WriteByte(ptr, i, 0);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DATA_BLOB pDataIn,
        string? szDataDescr,
        ref DATA_BLOB pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DATA_BLOB pDataIn,
        IntPtr ppszDataDescr,
        ref DATA_BLOB pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DATA_BLOB pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);
}
