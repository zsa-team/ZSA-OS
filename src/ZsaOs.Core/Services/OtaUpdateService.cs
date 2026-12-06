using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Services;

/// <summary>
/// GitHub Releases OTA updater with CDN-first manifest check, SemVer comparison, and strict SHA-256 verification.
/// </summary>
public sealed class OtaUpdateService
{
    public const string UpdaterUserAgent = "ZSA-OS-Updater/9.4.1";

    private static readonly TimeSpan CdnManifestTimeout = TimeSpan.FromSeconds(10);

    private static readonly HashSet<string> ExcludedCompanionArchives = new(StringComparer.OrdinalIgnoreCase)
    {
        "ZAS_Release.zip",
        "ZET_Release.zip",
        "ZTV_Release.zip",
        "ZCORD_Release.zip"
    };

    private static readonly HttpClient SharedHttpClient = CreateDefaultClient();
    private readonly HttpClient _http;

    public OtaUpdateService(HttpClient? httpClient = null)
    {
        _http = httpClient ?? SharedHttpClient;
    }

    private static HttpClient CreateDefaultClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UpdaterUserAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task<OtaReleaseInfo> CheckForUpdateAsync(
        string githubRepo,
        string currentVersion,
        CancellationToken ct = default)
    {
        var current = string.IsNullOrWhiteSpace(currentVersion) ? ZsaVersionInfo.AppVersion : currentVersion.Trim();
        var repo = string.IsNullOrWhiteSpace(githubRepo) ? "zsa-team/ZSA-OS" : githubRepo.Trim().Trim('/');

        var result = new OtaReleaseInfo
        {
            CurrentVersion = current,
            LatestVersion = current,
            UpdateAvailable = false
        };

        try
        {
            // 1. CDN-first version.json check (bypasses GitHub API 60 req/hr unauthenticated rate limit)
            var cdnResult = await TryFetchCdnManifestAsync(repo, current, ct).ConfigureAwait(false);
            if (cdnResult is not null)
            {
                return cdnResult;
            }

            // 2. Fallback to GitHub Releases REST API only when CDN version.json is unavailable or invalid
            var url = $"https://api.github.com/repos/{repo}/releases/latest";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd(UpdaterUserAgent);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                result.ErrorMessage = $"GitHub API returned HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}).";
                return result;
            }

            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tagName = GetStringProp(root, "tag_name");
            var releaseName = GetStringProp(root, "name");
            var body = GetStringProp(root, "body");
            var htmlUrl = GetStringProp(root, "html_url");
            var publishedStr = GetStringProp(root, "published_at");

            var latestVersion = NormalizeVersionString(tagName);
            if (string.IsNullOrWhiteSpace(latestVersion))
            {
                latestVersion = NormalizeVersionString(releaseName);
            }

            result.LatestVersion = string.IsNullOrWhiteSpace(latestVersion) ? current : latestVersion;
            result.ReleaseName = string.IsNullOrWhiteSpace(releaseName) ? $"ZSA OS {result.LatestVersion}" : releaseName;
            result.ReleaseNotes = body;
            result.ReleasePageUrl = htmlUrl;
            if (DateTimeOffset.TryParse(publishedStr, out var publishedAt))
            {
                result.PublishedAtUtc = publishedAt.ToUniversalTime();
            }

            string? versionJsonUrl = null;
            string? zipDownloadUrl = null;
            string? zipFileName = null;
            string? zipDigest = null;
            long zipSize = 0;
            int bestZipPriority = int.MaxValue;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = GetStringProp(asset, "name");
                    var downloadUrl = GetStringProp(asset, "browser_download_url");
                    var digest = GetStringProp(asset, "digest");
                    long size = asset.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out var s) ? s : 0;

                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(downloadUrl))
                    {
                        continue;
                    }

                    if (string.Equals(name, "version.json", StringComparison.OrdinalIgnoreCase))
                    {
                        versionJsonUrl = downloadUrl;
                    }
                    else
                    {
                        int priority = GetZipAssetPriority(name);
                        if (priority < bestZipPriority)
                        {
                            bestZipPriority = priority;
                            zipDownloadUrl = downloadUrl;
                            zipFileName = name;
                            zipSize = size;
                            zipDigest = ExtractSha256FromDigest(digest);
                        }
                    }
                }
            }

            // If version.json asset exists, fetch and overlay authoritative metadata
            if (!string.IsNullOrWhiteSpace(versionJsonUrl))
            {
                await TryApplyVersionManifestAsync(versionJsonUrl, result, ct).ConfigureAwait(false);
            }

            // Fallback to release ZIP asset if version.json did not specify a download URL
            if (string.IsNullOrWhiteSpace(result.DownloadUrl) && !string.IsNullOrWhiteSpace(zipDownloadUrl))
            {
                result.DownloadUrl = zipDownloadUrl;
                result.AssetFileName = zipFileName ?? "ZSA_OS_Release.zip";
                result.AssetSizeBytes = zipSize;
            }

            if (string.IsNullOrWhiteSpace(result.ExpectedSha256) && !string.IsNullOrWhiteSpace(zipDigest))
            {
                result.ExpectedSha256 = zipDigest;
            }

            if (string.IsNullOrWhiteSpace(result.AssetFileName) && !string.IsNullOrWhiteSpace(result.DownloadUrl))
            {
                result.AssetFileName = ExtractFileNameFromUrl(result.DownloadUrl);
            }

            result.UpdateAvailable = CompareSemVer(result.LatestVersion, current) > 0;
            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            result.ErrorMessage = $"Błąd sprawdzania aktualizacji OTA: {ex.Message}";
            return result;
        }
    }

    public static int CompareSemVer(string? a, string? b)
    {
        var parsedA = ParseSemVer(a);
        var parsedB = ParseSemVer(b);

        int maxLen = Math.Max(parsedA.Numbers.Length, parsedB.Numbers.Length);
        for (int i = 0; i < maxLen; i++)
        {
            int va = i < parsedA.Numbers.Length ? parsedA.Numbers[i] : 0;
            int vb = i < parsedB.Numbers.Length ? parsedB.Numbers[i] : 0;
            if (va != vb)
            {
                return va.CompareTo(vb);
            }
        }

        // Release without prerelease suffix > prerelease (e.g. 9.4.1 > 9.4.1-beta.1)
        bool aPre = !string.IsNullOrEmpty(parsedA.Prerelease);
        bool bPre = !string.IsNullOrEmpty(parsedB.Prerelease);
        if (!aPre && bPre) return 1;
        if (aPre && !bPre) return -1;
        if (!aPre && !bPre) return 0;

        return string.Compare(parsedA.Prerelease, parsedB.Prerelease, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<OtaDownloadResult> DownloadAndVerifyAsync(
        OtaReleaseInfo info,
        string destDir,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(info);

        if (string.IsNullOrWhiteSpace(info.DownloadUrl))
        {
            return new OtaDownloadResult(false, string.Empty, string.Empty, false, "Brak adresu URL pakietu aktualizacji.");
        }

        Directory.CreateDirectory(destDir);
        var fileName = string.IsNullOrWhiteSpace(info.AssetFileName)
            ? ExtractFileNameFromUrl(info.DownloadUrl)
            : Path.GetFileName(info.AssetFileName);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"ZSA_OS_{NormalizeVersionString(info.LatestVersion)}.zip";
        }

        var finalPath = Path.Combine(destDir, fileName);
        var tempPath = finalPath + ".downloading";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, info.DownloadUrl);
            req.Headers.UserAgent.ParseAdd(UpdaterUserAgent);

            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new OtaDownloadResult(
                    false,
                    string.Empty,
                    string.Empty,
                    false,
                    $"Nie udało się pobrać aktualizacji: HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}).");
            }

            long totalBytes = resp.Content.Headers.ContentLength ?? info.AssetSizeBytes;
            long downloadedBytes = 0;
            int lastReportedPct = -1;

            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var remoteStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await remoteStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    hasher.AppendData(buffer, 0, read);
                    downloadedBytes += read;

                    if (progress is not null && totalBytes > 0)
                    {
                        int pct = (int)Math.Clamp((downloadedBytes * 100L) / totalBytes, 0, 100);
                        if (pct != lastReportedPct)
                        {
                            lastReportedPct = pct;
                            progress.Report(pct);
                        }
                    }
                }
            }

            var actualSha256 = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
            bool shaVerified = false;

            if (!string.IsNullOrWhiteSpace(info.ExpectedSha256))
            {
                var expectedNorm = NormalizeSha256(info.ExpectedSha256);
                if (!string.Equals(actualSha256, expectedNorm, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteFile(tempPath);
                    return new OtaDownloadResult(
                        false,
                        string.Empty,
                        actualSha256,
                        false,
                        $"Błąd weryfikacji SHA-256! Oczekiwano {expectedNorm}, otrzymano {actualSha256}. Plik został usunięty.");
                }

                shaVerified = true;
            }

            File.Move(tempPath, finalPath, overwrite: true);
            progress?.Report(100);

            return new OtaDownloadResult(
                true,
                finalPath,
                actualSha256,
                shaVerified,
                shaVerified
                    ? "Pobrano aktualizację i zweryfikowano sumę kontrolną SHA-256."
                    : "Pobrano aktualizację pomyślnie.");
        }
        catch (OperationCanceledException)
        {
            TryDeleteFile(tempPath);
            throw;
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempPath);
            return new OtaDownloadResult(false, string.Empty, string.Empty, false, $"Błąd pobierania aktualizacji: {ex.Message}");
        }
    }

    private async Task<OtaReleaseInfo?> TryFetchCdnManifestAsync(string repo, string currentVersion, CancellationToken ct)
    {
        try
        {
            long timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var cdnUrl = $"https://github.com/{repo}/releases/latest/download/version.json?t={timestamp}";

            using var req = new HttpRequestMessage(HttpMethod.Get, cdnUrl);
            req.Headers.UserAgent.ParseAdd(UpdaterUserAgent);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

            using var cdnCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cdnCts.CancelAfter(CdnManifestTimeout);

            using var resp = await _http.SendAsync(req, cdnCts.Token).ConfigureAwait(false);
            if (resp.StatusCode != HttpStatusCode.OK)
            {
                return null;
            }

            var json = await resp.Content.ReadAsStringAsync(cdnCts.Token).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var latestVersion = NormalizeVersionString(GetStringProp(root, "version"));
            var downloadUrl = GetStringProp(root, "downloadUrl");
            if (string.IsNullOrWhiteSpace(downloadUrl))
            {
                downloadUrl = GetStringProp(root, "url");
            }

            if (string.IsNullOrWhiteSpace(latestVersion) || string.IsNullOrWhiteSpace(downloadUrl))
            {
                return null;
            }

            if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var parsedUri) ||
                (parsedUri.Scheme != Uri.UriSchemeHttps && parsedUri.Scheme != Uri.UriSchemeHttp))
            {
                return null;
            }

            var tag = GetStringProp(root, "tag");
            if (string.IsNullOrWhiteSpace(tag))
            {
                tag = $"v{latestVersion}";
            }

            var title = GetStringProp(root, "title");
            if (string.IsNullOrWhiteSpace(title))
            {
                title = GetStringProp(root, "name");
            }

            var sha = GetStringProp(root, "sha256");
            if (string.IsNullOrWhiteSpace(sha))
            {
                sha = GetStringProp(root, "expectedSha256");
            }

            var fileName = GetStringProp(root, "fileName");
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = ExtractFileNameFromUrl(downloadUrl);
            }

            var releasePageUrl = GetStringProp(root, "releasePageUrl");
            if (string.IsNullOrWhiteSpace(releasePageUrl))
            {
                releasePageUrl = $"https://github.com/{repo}/releases/tag/{tag}";
            }

            long assetSize = GetInt64Prop(root, "assetSizeBytes");
            if (assetSize <= 0)
            {
                assetSize = GetInt64Prop(root, "size");
            }

            DateTimeOffset? publishedAtUtc = null;
            var releasedStr = GetStringProp(root, "releasedAtUtc");
            if (string.IsNullOrWhiteSpace(releasedStr))
            {
                releasedStr = GetStringProp(root, "publishedAtUtc");
            }
            if (DateTimeOffset.TryParse(releasedStr, out var parsedDate))
            {
                publishedAtUtc = parsedDate.ToUniversalTime();
            }

            return new OtaReleaseInfo
            {
                CurrentVersion = currentVersion,
                LatestVersion = latestVersion,
                ReleaseName = string.IsNullOrWhiteSpace(title) ? $"ZSA OS {latestVersion}" : title,
                ReleaseNotes = ExtractReleaseNotes(root),
                ReleasePageUrl = releasePageUrl,
                DownloadUrl = downloadUrl,
                AssetFileName = fileName,
                ExpectedSha256 = string.IsNullOrWhiteSpace(sha) ? string.Empty : NormalizeSha256(sha),
                AssetSizeBytes = assetSize,
                PublishedAtUtc = publishedAtUtc,
                UpdateAvailable = CompareSemVer(latestVersion, currentVersion) > 0,
                ErrorMessage = string.Empty
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // CDN manifest failed, timed out, or malformed — caller falls back to GitHub Releases API
            return null;
        }
    }

    private static int GetZipAssetPriority(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return int.MaxValue;
        }

        if (ExcludedCompanionArchives.Contains(name))
        {
            return int.MaxValue;
        }

        if (string.Equals(name, "ZSA_OS_Release.zip", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (name.StartsWith("ZSA_OS_", StringComparison.OrdinalIgnoreCase))
        {
            return name.EndsWith("_win-x64.zip", StringComparison.OrdinalIgnoreCase) ? 3 : 2;
        }

        return int.MaxValue;
    }

    private async Task TryApplyVersionManifestAsync(string versionJsonUrl, OtaReleaseInfo target, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, versionJsonUrl);
            req.Headers.UserAgent.ParseAdd(UpdaterUserAgent);
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return;

            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var ver = NormalizeVersionString(GetStringProp(root, "version"));
            if (!string.IsNullOrWhiteSpace(ver))
            {
                target.LatestVersion = ver;
            }

            var dl = GetStringProp(root, "downloadUrl");
            if (string.IsNullOrWhiteSpace(dl)) dl = GetStringProp(root, "url");
            if (!string.IsNullOrWhiteSpace(dl))
            {
                target.DownloadUrl = dl;
            }

            var sha = GetStringProp(root, "sha256");
            if (string.IsNullOrWhiteSpace(sha)) sha = GetStringProp(root, "expectedSha256");
            if (!string.IsNullOrWhiteSpace(sha))
            {
                target.ExpectedSha256 = NormalizeSha256(sha);
            }

            var title = GetStringProp(root, "title");
            if (!string.IsNullOrWhiteSpace(title))
            {
                target.ReleaseName = title;
            }

            var notes = ExtractReleaseNotes(root);
            if (!string.IsNullOrWhiteSpace(notes))
            {
                target.ReleaseNotes = notes;
            }

            var fileName = GetStringProp(root, "fileName");
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                target.AssetFileName = fileName;
            }

            var releasedStr = GetStringProp(root, "releasedAtUtc");
            if (string.IsNullOrWhiteSpace(releasedStr)) releasedStr = GetStringProp(root, "publishedAtUtc");
            if (DateTimeOffset.TryParse(releasedStr, out var parsedDate))
            {
                target.PublishedAtUtc = parsedDate.ToUniversalTime();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Non-fatal: fall back to GitHub release metadata
        }
    }

    private static string ExtractReleaseNotes(JsonElement root)
    {
        var notes = GetStringOrJoinedLinesProp(root, "notes");
        if (!string.IsNullOrWhiteSpace(notes)) return notes;

        var highlights = GetStringOrJoinedLinesProp(root, "highlights");
        if (!string.IsNullOrWhiteSpace(highlights)) return highlights;

        var changelog = GetStringOrJoinedLinesProp(root, "changelog");
        if (!string.IsNullOrWhiteSpace(changelog)) return changelog;

        return string.Empty;
    }

    private static string GetStringOrJoinedLinesProp(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var prop))
        {
            return string.Empty;
        }

        if (prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString()?.Trim() ?? string.Empty;
        }

        if (prop.ValueKind == JsonValueKind.Array)
        {
            var lines = new List<string>();
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var line = item.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        lines.Add(line);
                    }
                }
            }
            return lines.Count > 0 ? string.Join("\n", lines) : string.Empty;
        }

        return string.Empty;
    }

    private static long GetInt64Prop(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(name, out var prop) &&
            prop.ValueKind == JsonValueKind.Number &&
            prop.TryGetInt64(out var val))
        {
            return val;
        }
        return 0;
    }

    private static (int[] Numbers, string Prerelease) ParseSemVer(string? version)
    {
        var norm = NormalizeVersionString(version);
        if (string.IsNullOrEmpty(norm))
        {
            return (new[] { 0, 0, 0 }, string.Empty);
        }

        // Strip build metadata (+...)
        int plusIdx = norm.IndexOf('+');
        if (plusIdx >= 0)
        {
            norm = norm[..plusIdx];
        }

        string prerelease = string.Empty;
        int dashIdx = norm.IndexOf('-');
        if (dashIdx >= 0)
        {
            prerelease = norm[(dashIdx + 1)..];
            norm = norm[..dashIdx];
        }

        var parts = norm.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var nums = new int[Math.Max(3, parts.Length)];
        for (int i = 0; i < parts.Length; i++)
        {
            if (int.TryParse(parts[i], out int val))
            {
                nums[i] = val;
            }
        }

        return (nums, prerelease);
    }

    private static string NormalizeVersionString(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return string.Empty;
        var s = version.Trim();
        if (s.StartsWith('v') || s.StartsWith('V'))
        {
            s = s[1..];
        }
        return s.Trim();
    }

    private static string NormalizeSha256(string sha)
    {
        var trimmed = sha.Trim();
        if (trimmed.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["sha256:".Length..];
        }
        return trimmed.Trim().ToLowerInvariant();
    }

    private static string? ExtractSha256FromDigest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest)) return null;
        var norm = NormalizeSha256(digest);
        return norm.Length == 64 ? norm : null;
    }

    private static string GetStringProp(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(name, out var prop) &&
            prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? string.Empty;
        }
        return string.Empty;
    }

    private static string ExtractFileNameFromUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            var seg = Path.GetFileName(uri.LocalPath);
            if (!string.IsNullOrWhiteSpace(seg)) return seg;
        }
        return "ZSA_OS_Update.zip";
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}
