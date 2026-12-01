using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Services;

/// <summary>
/// Offline ECDSA P-256 license key verifier for ZSA OS 9.0.1.
/// Contains ONLY the public verification key PEM (NEVER any private key or secret Stripe key).
/// Format: ZSA8-&lt;PLAN&gt;-&lt;EXPIRY_YYYYMMDD|LIFE&gt;-&lt;RAND&gt;-&lt;B64URL_SIG&gt; (also accepts ZSA9- prefix)
/// </summary>
public static class LicenseService
{
    public const string DefaultPublicKeyPem = """
-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEIcMlpF9hSEpovWAzxkYDux+OLu9i
6mEd6PYFEm6OjTeTKJMHxupD3YS4IzFGqm1nkXHQdpGKkSjeSnhxc7JNsA==
-----END PUBLIC KEY-----
""";

    public static LicenseVerificationResult VerifyKey(
        string? rawKey,
        string? overridePublicKeyPem = null,
        DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, string.Empty,
                "Wprowadź klucz licencyjny ZSA OS 9.0.1.");
        }

        var trimmed = rawKey.Trim();
        var upper = trimmed.ToUpperInvariant();

        // Built-in school/demo test keys (clearly marked as blik_demo)
        if (upper is "ZSA8-DEMO-MONTHLY" or "ZSA9-DEMO-MONTHLY")
        {
            return new LicenseVerificationResult(
                true, "monthly", "monthly", "blik_demo", current.AddDays(30), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZSA Premium Miesięczny (tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-ANNUAL" or "ZSA9-DEMO-ANNUAL")
        {
            return new LicenseVerificationResult(
                true, "annual", "annual", "blik_demo", current.AddDays(365), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZSA Premium Roczny (tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-MAX-M" or "ZSA9-DEMO-MAX-M")
        {
            return new LicenseVerificationResult(
                true, "max_monthly", "monthly", "blik_demo", current.AddDays(30), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZSA MAX Miesięczny (30 dni • tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-MAX-Y" or "ZSA9-DEMO-MAX-Y" or "ZSA8-DEMO-MAX" or "ZSA9-DEMO-MAX")
        {
            return new LicenseVerificationResult(
                true, "max_annual", "annual", "blik_demo", current.AddDays(365), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZSA MAX Roczny -40% (365 dni • tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-ULTRA-M" or "ZSA9-DEMO-ULTRA-M")
        {
            return new LicenseVerificationResult(
                true, "ultra_monthly", "monthly", "blik_demo", current.AddDays(30), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZSA ULTRA All-in-One Miesięczny (30 dni • tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-ULTRA-Y" or "ZSA9-DEMO-ULTRA-Y" or "ZSA8-DEMO-ULTRA" or "ZSA9-DEMO-ULTRA")
        {
            return new LicenseVerificationResult(
                true, "ultra_annual", "annual", "blik_demo", current.AddDays(365), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZSA ULTRA All-in-One Roczny -40% (365 dni • tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-ZSEND-M" or "ZSA9-DEMO-ZSEND-M")
        {
            return new LicenseVerificationResult(
                true, "zsend_pro_monthly", "monthly", "blik_demo", current.AddDays(30), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZET PRO Miesięczny (30 dni • tryb BLIK Demo).");
        }
        if (upper is "ZSA8-DEMO-ZSEND-Y" or "ZSA9-DEMO-ZSEND-Y" or "ZSA9-DEMO-ZSEND")
        {
            return new LicenseVerificationResult(
                true, "zsend_pro_annual", "annual", "blik_demo", current.AddDays(365), MaskKey(upper),
                "Aktywowano klucz demonstracyjny ZET PRO Roczny -40% (365 dni • tryb BLIK Demo).");
        }

        var parts = trimmed.Split('-', 5, StringSplitOptions.None);
        var prefixUpper = parts.Length > 0 ? parts[0].Trim().ToUpperInvariant() : string.Empty;
        if (parts.Length != 5 || prefixUpper is not ("ZSA8" or "ZSA9"))
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Nieprawidłowy format klucza. Oczekiwano: ZSA8-PLAN-DATA-KOD-PODPIS (lub ZSA9-...).");
        }

        var planUpper = parts[1].Trim().ToUpperInvariant();
        var expiryUpper = parts[2].Trim().ToUpperInvariant();
        var randUpper = parts[3].Trim().ToUpperInvariant();
        var sigToken = parts[4].Trim();

        if (planUpper is not (
            "MONTHLY" or "ANNUAL" or
            "MAX" or "MAX_M" or "MAX_Y" or "MAX_MONTHLY" or "MAX_ANNUAL" or
            "ULTRA" or "ULTRA_M" or "ULTRA_Y" or "ULTRA_MONTHLY" or "ULTRA_ANNUAL" or
            "ZSEND" or "ZSEND_M" or "ZSEND_Y" or "ZSEND_PRO" or "ZSEND_PRO_MONTHLY" or "ZSEND_PRO_ANNUAL"))
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Nieznany poziom pakietu w kluczu licencyjnym.");
        }

        if (randUpper.Length < 4 || randUpper.Length > 24 || !randUpper.All(char.IsLetterOrDigit))
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Nieprawidłowy identyfikator losowy w kluczu licencyjnym.");
        }

        DateTimeOffset? expiresAt = null;
        if (expiryUpper != "LIFE")
        {
            if (expiryUpper.Length != 8 ||
                !DateTime.TryParseExact(expiryUpper, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedDate))
            {
                return new LicenseVerificationResult(
                    false, "free", "none", "none", null, MaskKey(trimmed),
                    "Nieprawidłowa data ważności w kluczu licencyjnym.");
            }

            expiresAt = new DateTimeOffset(parsedDate.Year, parsedDate.Month, parsedDate.Day, 23, 59, 59, TimeSpan.Zero);
            if (expiresAt < current)
            {
                return new LicenseVerificationResult(
                    false, "free", "none", "none", expiresAt, MaskKey(trimmed),
                    $"Klucz licencyjny wygasł dnia {parsedDate:yyyy-MM-dd}.");
            }
        }

        byte[] signatureBytes;
        try
        {
            signatureBytes = DecodeBase64Url(sigToken);
        }
        catch
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Uszkodzony podpis Base64URL w kluczu licencyjnym.");
        }

        if (signatureBytes.Length < 60)
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Podpis kryptograficzny ECDSA jest niekompletny.");
        }

        var pem = string.IsNullOrWhiteSpace(overridePublicKeyPem) ? DefaultPublicKeyPem : overridePublicKeyPem;
        var payload = $"{prefixUpper}-{planUpper}-{expiryUpper}-{randUpper}";
        var payloadBytes = Encoding.UTF8.GetBytes(payload);

        bool verified;
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(pem);

            verified = ecdsa.VerifyData(
                payloadBytes,
                signatureBytes,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

            if (!verified)
            {
                verified = ecdsa.VerifyData(
                    payloadBytes,
                    signatureBytes,
                    HashAlgorithmName.SHA256,
                    DSASignatureFormat.Rfc3279DerSequence);
            }
        }
        catch
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Błąd podczas weryfikacji kryptograficznej ECDSA P-256.");
        }

        if (!verified)
        {
            return new LicenseVerificationResult(
                false, "free", "none", "none", null, MaskKey(trimmed),
                "Podpis kryptograficzny klucza licencyjnego jest nieprawidłowy.");
        }

        string planId = planUpper switch
        {
            "MAX_M" or "MAX_MONTHLY" => "max_monthly",
            "MAX_Y" or "MAX_ANNUAL" => "max_annual",
            "MAX" => expiryUpper == "LIFE" ? "max" : "max_annual",
            "ULTRA_M" or "ULTRA_MONTHLY" => "ultra_monthly",
            "ULTRA_Y" or "ULTRA_ANNUAL" => "ultra_annual",
            "ULTRA" => expiryUpper == "LIFE" ? "ultra" : "ultra_annual",
            "ZSEND_M" or "ZSEND_PRO_MONTHLY" => "zsend_pro_monthly",
            "ZSEND_Y" or "ZSEND_PRO_ANNUAL" or "ZSEND" or "ZSEND_PRO" => "zsend_pro_annual",
            "ANNUAL" => "annual",
            _ => "monthly"
        };
        string billingCycle = planId switch
        {
            "max_monthly" or "ultra_monthly" or "zsend_pro_monthly" => "monthly",
            "max_annual" or "ultra_annual" or "zsend_pro_annual" => "annual",
            "max" or "ultra" => expiryUpper == "LIFE" ? "lifetime" : "annual",
            _ => planId
        };
        string planLabel = planId switch
        {
            "max_monthly" => "ZSA MAX Miesięczny",
            "max_annual" => "ZSA MAX Roczny (-40%)",
            "max" => "ZSA MAX",
            "ultra_monthly" => "ZSA ULTRA All-in-One Miesięczny",
            "ultra_annual" => "ZSA ULTRA All-in-One Roczny (-40%)",
            "ultra" => "ZSA ULTRA All-in-One",
            "zsend_pro_monthly" => "ZET PRO Miesięczny",
            "zsend_pro_annual" => "ZET PRO Roczny (-40%)",
            "annual" => "ZSA Premium Roczny (-40%)",
            _ => "ZSA Premium Miesięczny"
        };

        return new LicenseVerificationResult(
            true,
            planId,
            billingCycle,
            "license_key",
            expiresAt,
            MaskKey(trimmed),
            $"Klucz zweryfikowany pomyślnie! Aktywowano pakiet {planLabel}.");
    }

    public static string SignKeyWithEcdsa(string plan, string expiryToken, string randToken, ECDsa privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        var planUpper = plan.Trim().ToUpperInvariant();
        var expiryUpper = expiryToken.Trim().ToUpperInvariant();
        var randUpper = randToken.Trim().ToUpperInvariant();
        var payload = $"ZSA8-{planUpper}-{expiryUpper}-{randUpper}";
        var sig = privateKey.SignData(
            Encoding.UTF8.GetBytes(payload),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{payload}-{EncodeBase64Url(sig)}";
    }

    public static string BuildAdminGrantCanonicalPayload(AdminSignedGrant grant)
    {
        ArgumentNullException.ThrowIfNull(grant);
        var expStr = grant.ExpiresAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        return $"GRANT|{grant.GrantId.Trim()}|{grant.TargetDeviceId.Trim()}|{grant.GrantType.Trim()}|{grant.Amount}|{grant.DurationMinutes}|{expStr}";
    }

    public static string SignAdminGrantWithEcdsa(AdminSignedGrant grant, ECDsa privateKey)
    {
        ArgumentNullException.ThrowIfNull(grant);
        ArgumentNullException.ThrowIfNull(privateKey);

        var payload = BuildAdminGrantCanonicalPayload(grant);
        var sig = privateKey.SignData(
            Encoding.UTF8.GetBytes(payload),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return EncodeBase64Url(sig);
    }

    public static AdminGrantVerificationResult VerifyAdminGrantSignature(
        AdminSignedGrant? grant,
        string currentDeviceId,
        string? overridePublicKeyPem = null,
        DateTimeOffset? now = null)
    {
        if (grant is null)
        {
            return new AdminGrantVerificationResult(false, "Brak danych grantu administratora.");
        }

        if (string.IsNullOrWhiteSpace(grant.GrantId) ||
            string.IsNullOrWhiteSpace(grant.TargetDeviceId) ||
            string.IsNullOrWhiteSpace(grant.GrantType) ||
            string.IsNullOrWhiteSpace(grant.Signature))
        {
            return new AdminGrantVerificationResult(false, "Niekompletny grant administratora (brak wymaganych pól lub podpisu).");
        }

        var target = grant.TargetDeviceId.Trim();
        var device = currentDeviceId?.Trim() ?? string.Empty;
        bool deviceMatches = string.Equals(target, "ALL", StringComparison.OrdinalIgnoreCase) ||
                             (!string.IsNullOrWhiteSpace(device) && string.Equals(target, device, StringComparison.OrdinalIgnoreCase));
        if (!deviceMatches)
        {
            return new AdminGrantVerificationResult(false, $"Grant jest przeznaczony dla innego urządzenia ({target}).");
        }

        var current = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var expiresUtc = grant.ExpiresAtUtc.ToUniversalTime();
        if (expiresUtc <= current)
        {
            return new AdminGrantVerificationResult(false, $"Grant administratora wygasł dnia {expiresUtc:yyyy-MM-dd HH:mm} UTC.");
        }

        byte[] signatureBytes;
        try
        {
            signatureBytes = DecodeBase64Url(grant.Signature.Trim());
        }
        catch
        {
            return new AdminGrantVerificationResult(false, "Uszkodzony podpis Base64URL w grancie administratora.");
        }

        if (signatureBytes.Length < 60)
        {
            return new AdminGrantVerificationResult(false, "Podpis kryptograficzny ECDSA grantu jest niekompletny.");
        }

        var pem = string.IsNullOrWhiteSpace(overridePublicKeyPem) ? DefaultPublicKeyPem : overridePublicKeyPem;

        // Support ISO-8601 round-trip ("O"), JS Date.toISOString ("yyyy-MM-ddTHH:mm:ss.fffZ"), and whole-second UTC ("yyyy-MM-ddTHH:mm:ssZ")
        string[] candidateExpiryFormats =
        {
            expiresUtc.ToString("O", CultureInfo.InvariantCulture),
            expiresUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            expiresUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
        };

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(pem);

            foreach (var expToken in candidateExpiryFormats.Distinct(StringComparer.Ordinal))
            {
                var payload = $"GRANT|{grant.GrantId.Trim()}|{target}|{grant.GrantType.Trim()}|{grant.Amount}|{grant.DurationMinutes}|{expToken}";
                var payloadBytes = Encoding.UTF8.GetBytes(payload);

                if (ecdsa.VerifyData(payloadBytes, signatureBytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation) ||
                    ecdsa.VerifyData(payloadBytes, signatureBytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
                {
                    return new AdminGrantVerificationResult(true, "Podpis ECDSA P-256 grantu administratora zweryfikowany pomyślnie.");
                }
            }
        }
        catch
        {
            return new AdminGrantVerificationResult(false, "Błąd podczas weryfikacji kryptograficznej ECDSA P-256 grantu.");
        }

        return new AdminGrantVerificationResult(false, "Podpis kryptograficzny grantu administratora jest nieprawidłowy.");
    }

    public static string MaskKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        var trimmed = key.Trim();
        var parts = trimmed.Split('-', 5);
        if (parts.Length >= 4)
        {
            var tail = parts[^1];
            var last4 = tail.Length >= 4 ? tail[^4..] : tail;
            return $"{parts[0].ToUpperInvariant()}-{parts[1].ToUpperInvariant()}-****-{last4}";
        }
        return trimmed.Length <= 8 ? trimmed : $"{trimmed[..4]}****{trimmed[^4..]}";
    }

    public static PremiumSubscriptionState BuildSubscriptionState(
        string planId,
        string activatedVia,
        string? licenseKeyMasked = null,
        int? days = null,
        DateTimeOffset? explicitExpiresAt = null,
        int preservedSecondsWasted = 0,
        DateTimeOffset? now = null)
    {
        var current = now ?? DateTimeOffset.Now;
        var normPlan = (planId ?? "free").Trim().ToLowerInvariant();
        var normVia = string.IsNullOrWhiteSpace(activatedVia) ? "none" : activatedVia.Trim().ToLowerInvariant();

        return normPlan switch
        {
            "monthly" => new PremiumSubscriptionState
            {
                PlanId = "monthly",
                BillingCycle = "monthly",
                ActivatedVia = normVia,
                StartedAt = current,
                ExpiresAt = explicitExpiresAt ?? current.AddDays(days is > 0 ? days.Value : 30),
                LicenseKeyMasked = licenseKeyMasked ?? string.Empty,
                MaxDevices = 2,
                HasTrollImmunity = false,
                HasWindowsAccess = false,
                HasTorrentExemption = false,
                HasBypassExemption = false,
                HasSilentVeyon = false,
                TrollLimit5h = 2,
                TrollLimitWeekly = 6,
                CanTrollAllPcs = false,
                CoinRewardBonusPercent = 0,
                IncludesAllStoreAppsPro = false,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            },
            "annual" => new PremiumSubscriptionState
            {
                PlanId = "annual",
                BillingCycle = "annual",
                ActivatedVia = normVia,
                StartedAt = current,
                ExpiresAt = explicitExpiresAt ?? current.AddDays(days is > 0 ? days.Value : 365),
                LicenseKeyMasked = licenseKeyMasked ?? string.Empty,
                MaxDevices = 3,
                HasTrollImmunity = false,
                HasWindowsAccess = false,
                HasTorrentExemption = false,
                HasBypassExemption = false,
                HasSilentVeyon = false,
                TrollLimit5h = 4,
                TrollLimitWeekly = 15,
                CanTrollAllPcs = false,
                CoinRewardBonusPercent = 0,
                IncludesAllStoreAppsPro = false,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            },
            "max_monthly" => new PremiumSubscriptionState
            {
                PlanId = "max_monthly",
                BillingCycle = "monthly",
                ActivatedVia = normVia,
                StartedAt = current,
                ExpiresAt = explicitExpiresAt ?? current.AddDays(days is > 0 ? days.Value : 30),
                LicenseKeyMasked = licenseKeyMasked ?? string.Empty,
                MaxDevices = 5,
                HasTrollImmunity = true,
                HasWindowsAccess = true,
                HasTorrentExemption = true,
                HasBypassExemption = true,
                HasSilentVeyon = true,
                TrollLimit5h = 10,
                TrollLimitWeekly = 40,
                CanTrollAllPcs = true,
                CoinRewardBonusPercent = 0,
                IncludesAllStoreAppsPro = false,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            },
            "max_annual" or "max" => new PremiumSubscriptionState
            {
                PlanId = "max_annual",
                BillingCycle = "annual",
                ActivatedVia = normVia,
                StartedAt = current,
                ExpiresAt = explicitExpiresAt ?? current.AddDays(days is > 0 ? days.Value : 365),
                LicenseKeyMasked = licenseKeyMasked ?? string.Empty,
                MaxDevices = 5,
                HasTrollImmunity = true,
                HasWindowsAccess = true,
                HasTorrentExemption = true,
                HasBypassExemption = true,
                HasSilentVeyon = true,
                TrollLimit5h = 10,
                TrollLimitWeekly = 40,
                CanTrollAllPcs = true,
                CoinRewardBonusPercent = 0,
                IncludesAllStoreAppsPro = false,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            },
            "ultra_monthly" => new PremiumSubscriptionState
            {
                PlanId = "ultra_monthly",
                BillingCycle = "monthly",
                ActivatedVia = normVia,
                StartedAt = current,
                ExpiresAt = explicitExpiresAt ?? current.AddDays(days is > 0 ? days.Value : 30),
                LicenseKeyMasked = licenseKeyMasked ?? string.Empty,
                MaxDevices = 10,
                HasTrollImmunity = true,
                HasWindowsAccess = true,
                HasTorrentExemption = true,
                HasBypassExemption = true,
                HasSilentVeyon = true,
                TrollLimit5h = 25,
                TrollLimitWeekly = 100,
                CanTrollAllPcs = true,
                CoinRewardBonusPercent = 25,
                IncludesAllStoreAppsPro = true,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            },
            "ultra_annual" or "ultra" => new PremiumSubscriptionState
            {
                PlanId = "ultra_annual",
                BillingCycle = "annual",
                ActivatedVia = normVia,
                StartedAt = current,
                ExpiresAt = explicitExpiresAt ?? current.AddDays(days is > 0 ? days.Value : 365),
                LicenseKeyMasked = licenseKeyMasked ?? string.Empty,
                MaxDevices = 10,
                HasTrollImmunity = true,
                HasWindowsAccess = true,
                HasTorrentExemption = true,
                HasBypassExemption = true,
                HasSilentVeyon = true,
                TrollLimit5h = 25,
                TrollLimitWeekly = 100,
                CanTrollAllPcs = true,
                CoinRewardBonusPercent = 25,
                IncludesAllStoreAppsPro = true,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            },
            _ => new PremiumSubscriptionState
            {
                PlanId = "free",
                BillingCycle = "none",
                ActivatedVia = "none",
                StartedAt = null,
                ExpiresAt = null,
                LicenseKeyMasked = string.Empty,
                MaxDevices = 1,
                HasTrollImmunity = false,
                HasWindowsAccess = false,
                HasTorrentExemption = false,
                HasBypassExemption = false,
                HasSilentVeyon = false,
                TrollLimit5h = 0,
                TrollLimitWeekly = 0,
                CanTrollAllPcs = false,
                CoinRewardBonusPercent = 0,
                IncludesAllStoreAppsPro = false,
                TotalSecondsWastedOnFree = preservedSecondsWasted
            }
        };
    }

    private static string EncodeBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static byte[] DecodeBase64Url(string input)
    {
        var s = input.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
            case 1: throw new FormatException("Invalid base64url length.");
        }
        return Convert.FromBase64String(s);
    }
}
