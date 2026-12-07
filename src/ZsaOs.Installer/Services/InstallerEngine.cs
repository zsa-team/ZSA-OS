using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Installer.Services;

public sealed record InstallProgressReport(int Percent, string Headline, string LogLine);

public sealed class InstallerEngine
{
    public const string DefaultGitHubRepo = "zsa-team/ZSA-OS";

    private const string WebView2ClientGuid = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
    private const string WebView2BootstrapperUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
    private const string DotNet10DesktopRuntimeUrl = "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    public string InstallDirectory { get; }
    public string BackupDirectory { get; }

    public InstallerEngine()
    {
        InstallDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZSA_OS");
        BackupDirectory = Path.Combine(InstallDirectory, "backup");
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZSA-OS-Installer/9.4.3");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public async Task InstallAsync(
        InstallOptions options,
        bool installShell,
        bool installNewsTv,
        bool installMarketAndGames,
        IProgress<InstallProgressReport> progress,
        string? githubRepo = null,
        string? roomNumber = null,
        string? computerNumberOrName = null,
        CancellationToken cancellationToken = default)
    {
        var customization = new WindowsCustomizationService();
        var repo = string.IsNullOrWhiteSpace(githubRepo) ? DefaultGitHubRepo : githubRepo.Trim();
        var effectiveRoom = !string.IsNullOrWhiteSpace(roomNumber)
            ? roomNumber.Trim()
            : (options.RoomNumber ?? string.Empty).Trim();
        var effectivePc = !string.IsNullOrWhiteSpace(computerNumberOrName)
            ? computerNumberOrName.Trim()
            : (options.ComputerNumberOrName ?? string.Empty).Trim();
        var stationDisplayName = !string.IsNullOrWhiteSpace(effectiveRoom) && !string.IsNullOrWhiteSpace(effectivePc)
            ? StationIdentityHelper.FormatStationName(effectiveRoom, effectivePc)
            : (options.StationDisplayName ?? string.Empty).Trim();

        options.RoomNumber = effectiveRoom;
        options.ComputerNumberOrName = effectivePc;
        options.StationDisplayName = stationDisplayName;

        var isDemo = ZsaEdition.IsDemoPresentation;
        var versionLabel = isDemo ? "ZSA OS 9.4.3 Demo" : "ZSA OS 9.4.3";

        Report(progress, 4, $"Przygotowywanie środowiska {versionLabel}...",
            isDemo
                ? "Tworzenie bezpiecznego punktu przywracania ustawień Windows..."
                : "Formatowanie dysku C:... (ŻART! Tworzymy bezpieczny punkt przywracania Windows)");
        await Task.Delay(450, cancellationToken);

        Directory.CreateDirectory(InstallDirectory);
        Directory.CreateDirectory(BackupDirectory);

        // Step A: Microsoft Edge WebView2 Evergreen Runtime check & auto-install
        await EnsureWebView2RuntimeAsync(progress, cancellationToken);

        // Step B: .NET 10 Desktop Runtime (x64) check & auto-install (non-fatal if self-contained)
        await EnsureDotNet10DesktopRuntimeAsync(progress, cancellationToken);

        // Backup Windows snapshot
        Report(progress, 24, "Tworzenie kopii zapasowej Windows...",
            $"Tworzenie kopii zapasowej w: {BackupDirectory}");
        await Task.Run(() => customization.CreateBackupSnapshot(BackupDirectory), cancellationToken);
        Report(progress, 30, "Kopia zapasowa gotowa (100% odwracalna)",
            "Zapisano oryginalną tapetę, ikony, kursory, dźwięki i wpisy rejestru.");
        await Task.Delay(300, cancellationToken);

        // Step C: Stop running ZSA OS processes, then deploy local offline payload OR GitHub Release + SHA-256
        Report(progress, 32, "Zamykanie aktywnych procesów ZSA OS...",
            "Sprawdzanie uruchomionych instancji ZSA_OS i ZSA_OS_Uninstaller przed aktualizacją plików...");
        await Task.Run(() => StopRunningZsaProcesses(progress), cancellationToken);

        Report(progress, 34, $"Wdrażanie pakietu {versionLabel} (Build 9403)...",
            "Sprawdzanie lokalnego pakietu offline lub pobieranie najnowszego wydania z GitHub...");
        await InstallPayloadAsync(repo, progress, cancellationToken);
        var demoFlagPath = Path.Combine(InstallDirectory, ZsaEdition.DemoFlagFileName);
        if (isDemo)
        {
            File.WriteAllText(demoFlagPath, "demo=true\nversion=9.4.3-demo\n");
        }
        else if (File.Exists(demoFlagPath))
        {
            try { File.Delete(demoFlagPath); } catch { }
        }
        await Task.Delay(300, cancellationToken);

        Report(progress, 66, "Konfigurowanie modułu ZSA Guardian 9.4.3 i Kwarantanny...",
            options.EnableGuardian
                ? "Konfigurowanie zapory anty-AI (ZSA Guardian 9.4.3), blokady Torrent, skanera Pobranych i ochrony pracowni..."
                : "ZSA Guardian 9.4.3 wyłączony przez użytkownika (możesz włączyć później w Ustawieniach).");
        await Task.Delay(350, cancellationToken);

        Report(progress, 76, "Nakładanie motywu ZSA OS na Windows...",
            options.EnableAutostart
                ? "Aplikowanie tapety, 63 ikon Indeks ZSA, kursorów, dźwięków, Autostart 2.0 oraz wpisu Programy i funkcje..."
                : "Aplikowanie tapety, 63 ikon Indeks ZSA, kursorów, dźwięków oraz wpisu Programy i funkcje...");
        await Task.Run(() => customization.ApplyZsaCustomization(options, InstallDirectory, BackupDirectory), cancellationToken);
        await Task.Delay(300, cancellationToken);

        Report(progress, 84,
            isDemo
                ? "Konfigurowanie ZSA Store i przeglądarki ZSA Net 9.4.3..."
                : "Konfigurowanie ZSA Market, Centrum Trollingu i ZSA Net 9.4.3...",
            isDemo
                ? "Konfigurowanie modułów edukacyjnych, ZSA Net 9.4.3 i trybu prezentacyjnego..."
                : (installMarketAndGames
                    ? "Zatowarowanie ZSA Market, Centrum Trollingu i instalacja 5 legalnych gier ZSA..."
                    : "Konfigurowanie podstawowego modułu ZSA Market..."));
        await Task.Delay(300, cancellationToken);

        // Step D: Shortcuts (Desktop & Start Menu ZSA OS 9.4.3 ONLY — no Desktop uninstaller shortcut)
        Report(progress, 90, "Tworzenie skrótów ZSA OS 9.4.3 na Pulpicie i w Menu Start...",
            "Tworzenie skrótów „ZSA OS 9.4.3” oraz czyszczenie starszych skrótów (deinstalator dostępny przez Panel Admina 2FA i Ustawienia Windows)...");
        await Task.Run(() => CreateShortcuts(installShell, installNewsTv), cancellationToken);

        Report(progress, 96, "Zapisywanie profilu Dziennika ZSA...",
            string.IsNullOrWhiteSpace(stationDisplayName)
                ? "Zapisywanie początkowych ustawień ZsaSettings (WallpaperMode=borderless) w state.json..."
                : $"Zapisywanie początkowych ustawień stanowiska ({stationDisplayName}) w state.json...");
        await Task.Run(() => SaveInitialSettings(options, installNewsTv, effectiveRoom, effectivePc, stationDisplayName), cancellationToken);
        await Task.Delay(300, cancellationToken);

        Report(progress, 100, $"Instalacja {versionLabel} zakończona pomyślnie",
            $"Gotowe! System {versionLabel} (Build 9403) jest gotowy do uruchomienia.");
    }

    public bool TryLaunchZsaOs(out string? errorMessage)
    {
        errorMessage = null;
        var exePath = Path.Combine(InstallDirectory, "ZSA_OS.exe");
        if (!File.Exists(exePath))
        {
            errorMessage = $"Nie znaleziono pliku {exePath}. Sprawdź połączenie z internetem lub zbuduj projekt ZsaOs.Shell.";
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = InstallDirectory,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Nie udało się uruchomić ZSA OS 9.4.3: {ex.Message}";
            return false;
        }
    }

    private static async Task EnsureWebView2RuntimeAsync(
        IProgress<InstallProgressReport> progress,
        CancellationToken cancellationToken)
    {
        Report(progress, 8, "Sprawdzanie środowiska Microsoft Edge WebView2...",
            "Weryfikacja wpisów rejestru Microsoft Edge WebView2 Evergreen Runtime...");

        var detectedVersion = GetInstalledWebView2Version();
        if (!string.IsNullOrWhiteSpace(detectedVersion))
        {
            Report(progress, 14, "Microsoft Edge WebView2 wykryty",
                $"Wykryto Microsoft Edge WebView2 Runtime w wersji {detectedVersion}.");
            return;
        }

        Report(progress, 10, "Pobieranie Microsoft Edge WebView2 Evergreen...",
            "Brak WebView2 Runtime — pobieranie oficjalnego instalatora Microsoft...");

        var tempInstaller = Path.Combine(Path.GetTempPath(), $"MicrosoftEdgeWebview2Setup_{Guid.NewGuid():N}.exe");
        try
        {
            await DownloadFileAsync(WebView2BootstrapperUrl, tempInstaller, progress: null, cancellationToken);
            Report(progress, 12, "Instalowanie Microsoft Edge WebView2 (tryb cichy)...",
                "Uruchamianie MicrosoftEdgeWebview2Setup.exe /silent /install...");

            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = tempInstaller,
                Arguments = "/silent /install",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            if (proc is not null)
            {
                await proc.WaitForExitAsync(cancellationToken);
                Report(progress, 14, "Microsoft Edge WebView2 zainstalowany",
                    proc.ExitCode == 0
                        ? "Microsoft Edge WebView2 Evergreen Runtime został zainstalowany pomyślnie."
                        : $"Instalator WebView2 zakończył działanie z kodem {proc.ExitCode} (kontynuacja instalacji).");
            }
        }
        catch (Exception ex)
        {
            Report(progress, 14, "Pominięto automatyczną instalację WebView2",
                $"Ostrzeżenie: nie udało się automatycznie pobrać/zainstalować WebView2 ({ex.Message}). Kontynuowanie...");
        }
        finally
        {
            TryDeleteFile(tempInstaller);
        }
    }

    private static string? GetInstalledWebView2Version()
    {
        try
        {
            using (var hklmWow = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{WebView2ClientGuid}"))
            {
                var pv = hklmWow?.GetValue("pv") as string;
                if (IsValidRuntimeVersion(pv)) return pv;
            }

            using (var hklm = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\EdgeUpdate\Clients\{WebView2ClientGuid}"))
            {
                var pv = hklm?.GetValue("pv") as string;
                if (IsValidRuntimeVersion(pv)) return pv;
            }

            using (var hkcu = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\EdgeUpdate\Clients\{WebView2ClientGuid}"))
            {
                var pv = hkcu?.GetValue("pv") as string;
                if (IsValidRuntimeVersion(pv)) return pv;
            }
        }
        catch
        {
            // Registry access fallback
        }

        return null;
    }

    private static bool IsValidRuntimeVersion(string? version) =>
        !string.IsNullOrWhiteSpace(version) && !string.Equals(version.Trim(), "0.0.0.0", StringComparison.Ordinal);

    private static async Task EnsureDotNet10DesktopRuntimeAsync(
        IProgress<InstallProgressReport> progress,
        CancellationToken cancellationToken)
    {
        Report(progress, 16, "Sprawdzanie .NET 10 Desktop Runtime (x64)...",
            "Uruchamianie `dotnet --list-runtimes` w poszukiwaniu Microsoft.WindowsDesktop.App 10...");

        bool hasDotNet10 = await Task.Run(IsDotNet10DesktopRuntimeInstalled, cancellationToken);
        if (hasDotNet10)
        {
            Report(progress, 21, ".NET 10 Desktop Runtime (x64) wykryty",
                "Wykryto zainstalowane środowisko Microsoft.WindowsDesktop.App 10.x.");
            return;
        }

        Report(progress, 18, "Pobieranie .NET 10 Desktop Runtime (x64)...",
            "Nie wykryto Microsoft.WindowsDesktop.App 10. — pobieranie oficjalnego instalatora Microsoft...");

        var tempInstaller = Path.Combine(Path.GetTempPath(), $"windowsdesktop-runtime-10-win-x64_{Guid.NewGuid():N}.exe");
        try
        {
            await DownloadFileAsync(DotNet10DesktopRuntimeUrl, tempInstaller, progress: null, cancellationToken);
            Report(progress, 20, "Instalowanie .NET 10 Desktop Runtime (x64)...",
                "Uruchamianie instalatora .NET 10 Desktop Runtime (/install /quiet /norestart)...");

            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = tempInstaller,
                Arguments = "/install /quiet /norestart",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            if (proc is not null)
            {
                await proc.WaitForExitAsync(cancellationToken);
                Report(progress, 21, ".NET 10 Desktop Runtime gotowy",
                    proc.ExitCode == 0 || proc.ExitCode == 3010
                        ? ".NET 10 Desktop Runtime (x64) został zainstalowany."
                        : $"Instalator .NET 10 zwrócił kod {proc.ExitCode} (tryb self-contained nadal działa poprawnie).");
            }
        }
        catch (Exception ex)
        {
            Report(progress, 21, "Tryb self-contained (.NET 10 opcjonalny)",
                $"Informacja (niekrytyczna): nie zainstalowano globalnego .NET 10 Desktop Runtime ({ex.Message}). Pakiet self-contained uruchomi się bez niego.");
        }
        finally
        {
            TryDeleteFile(tempInstaller);
        }
    }

    private static bool IsDotNet10DesktopRuntimeInstalled()
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "--list-runtimes",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            if (proc is null)
            {
                return false;
            }

            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(5000);
            return output.Contains("Microsoft.WindowsDesktop.App 10.", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static void StopRunningZsaProcesses(IProgress<InstallProgressReport> progress)
    {
        int currentPid = Environment.ProcessId;
        var processNames = new[] { "ZSA_OS", "ZSA_OS_Uninstaller" };
        int stoppedCount = 0;

        foreach (var procName in processNames)
        {
            Process[] matches;
            try
            {
                matches = Process.GetProcessesByName(procName);
            }
            catch
            {
                continue;
            }

            foreach (var proc in matches)
            {
                try
                {
                    if (proc.Id == currentPid || proc.HasExited)
                    {
                        continue;
                    }

                    bool exited = false;
                    try
                    {
                        if (proc.CloseMainWindow())
                        {
                            exited = proc.WaitForExit(1500);
                        }
                    }
                    catch
                    {
                        // Process may have no main window or already exited
                    }

                    if (!exited && !proc.HasExited)
                    {
                        try
                        {
                            proc.Kill(entireProcessTree: false);
                            proc.WaitForExit(3000);
                        }
                        catch
                        {
                            // Best effort
                        }
                    }

                    stoppedCount++;
                }
                catch
                {
                    // Process already exited or inaccessible
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }

        if (stoppedCount > 0)
        {
            Report(progress, 33, "Zatrzymano uruchomione procesy ZSA OS",
                $"Zamknięto {stoppedCount} aktywny(ch) proces(ów) ZSA OS przed nadpisaniem plików.");
            Thread.Sleep(150);
        }
    }

    private async Task InstallPayloadAsync(
        string githubRepo,
        IProgress<InstallProgressReport> progress,
        CancellationToken cancellationToken)
    {
        var baseDir = AppContext.BaseDirectory;

        // 1. Offline mode: local payload/ folder next to ZSA_OS_Setup.exe
        var payloadDir = Path.Combine(baseDir, "payload");
        if (Directory.Exists(payloadDir))
        {
            Report(progress, 42, "Tryb offline: kopiowanie lokalnego folderu payload/...",
                $"Wykryto lokalny pakiet offline: {payloadDir}");
            int copied = await Task.Run(() => CopyDirectoryRecursive(payloadDir, InstallDirectory, skipOptionalStoreApps: true), cancellationToken);
            Report(progress, 60, "Pliki ZSA OS 9.4.3 skopiowane (tryb offline)",
                $"Skopiowano {copied} plików pakietu ZSA OS 9.4.3 do {InstallDirectory}.");
            return;
        }

        // 2. Offline mode: sibling ZSA_OS.exe next to ZSA_OS_Setup.exe
        var siblingShell = Path.Combine(baseDir, "ZSA_OS.exe");
        if (File.Exists(siblingShell))
        {
            Report(progress, 42, "Tryb offline: kopiowanie plików obok instalatora...",
                $"Wykryto lokalny plik ZSA_OS.exe w {baseDir}");
            int copied = await Task.Run(() => CopyDirectoryRecursive(baseDir, InstallDirectory, skipSetupFiles: true, skipOptionalStoreApps: true), cancellationToken);
            Report(progress, 60, "Pliki ZSA OS 9.4.3 skopiowane (tryb offline)",
                $"Skopiowano {copied} plików pakietu ZSA OS 9.4.3 do {InstallDirectory}.");
            return;
        }

        // 3. Online mode: CDN-first manifest + GitHub API fallback + SHA-256 verification
        try
        {
            await DownloadAndExtractFromGitHubAsync(githubRepo, progress, cancellationToken);
            return;
        }
        catch (Exception ex) when (FindDirectoryUpwards(baseDir, "src") is not null)
        {
            // Dev-mode fallback when running directly from repository build output without internet / release yet
            Report(progress, 44, "Tryb deweloperski: kopiowanie lokalnej kompilacji...",
                $"Nie pobrano wydania online z GitHub ({ex.Message}) — używam lokalnych binariów dev z src/.");
            int copied = await Task.Run(() => CopyDevBuildOutputs(baseDir, progress), cancellationToken);
            Report(progress, 60, "Pliki ZSA OS 9.4.3 skopiowane (tryb dev)",
                copied > 0
                    ? $"Skopiowano {copied} plików deweloperskich ZSA OS 9.4.3 do {InstallDirectory}."
                    : "Tryb deweloperski: nie wykryto skompilowanego ZSA_OS.exe — zastosowano samą konfigurację.");
        }
    }

    internal static string? ExtractSha256FromGitHubDigest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest))
        {
            return null;
        }

        var trimmed = digest.Trim();
        if (trimmed.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["sha256:".Length..].Trim();
        }

        if (trimmed.Length != 64)
        {
            return null;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!isHex)
            {
                return null;
            }
        }

        return trimmed.ToLowerInvariant();
    }

    private sealed record GitHubReleaseAssetMeta(
        string TagName,
        string? ZipDownloadUrl,
        string? VersionJsonUrl,
        string? AuthoritativeZipSha256);

    private static async Task<GitHubReleaseAssetMeta?> TryFetchReleaseMetaFromApiAsync(
        string cleanRepo,
        CancellationToken cancellationToken)
    {
        var apiUrl = $"https://api.github.com/repos/{cleanRepo}/releases/latest";
        using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };

        using var releaseResponse = await SharedHttpClient.SendAsync(req, cancellationToken);
        if (!releaseResponse.IsSuccessStatusCode)
        {
            return null;
        }

        var releaseJson = await releaseResponse.Content.ReadAsStringAsync(cancellationToken);
        using var releaseDoc = JsonDocument.Parse(releaseJson);
        var root = releaseDoc.RootElement;

        var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "latest" : "latest";
        string? zipDownloadUrl = null;
        string? versionJsonUrl = null;
        string? authoritativeDigest = null;

        if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsProp.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                var url = asset.TryGetProperty("browser_download_url", out var urlProp) ? urlProp.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                if (string.Equals(name, "ZSA_OS_Release.zip", StringComparison.OrdinalIgnoreCase))
                {
                    zipDownloadUrl = url;
                    if (asset.TryGetProperty("digest", out var digestProp))
                    {
                        authoritativeDigest = ExtractSha256FromGitHubDigest(digestProp.GetString());
                    }
                }
                else if (string.Equals(name, "version.json", StringComparison.OrdinalIgnoreCase))
                {
                    versionJsonUrl = url;
                }
            }
        }

        return new GitHubReleaseAssetMeta(tagName, zipDownloadUrl, versionJsonUrl, authoritativeDigest);
    }

    private async Task DownloadAndExtractFromGitHubAsync(
        string githubRepo,
        IProgress<InstallProgressReport> progress,
        CancellationToken cancellationToken)
    {
        var cleanRepo = githubRepo.Trim().Trim('/');
        string tagName = "latest";
        string? zipDownloadUrl = null;
        string? expectedSha256 = null;
        string? apiAssetDigest = null;

        // Step 1 (CDN-First, zero GitHub API rate limit!): fetch latest/download/version.json directly
        var cdnManifestUrl = $"https://github.com/{cleanRepo}/releases/latest/download/version.json?ts={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        Report(progress, 36, $"Łączenie z GitHub CDN ({cleanRepo})...",
            $"Pobieranie manifestu najnowszego wydania z {cdnManifestUrl}");

        try
        {
            using var cdnReq = new HttpRequestMessage(HttpMethod.Get, cdnManifestUrl);
            cdnReq.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var cdnResp = await SharedHttpClient.SendAsync(cdnReq, cancellationToken);
            if (cdnResp.IsSuccessStatusCode)
            {
                var cdnJson = await cdnResp.Content.ReadAsStringAsync(cancellationToken);
                using var cdnDoc = JsonDocument.Parse(cdnJson);
                var cdnRoot = cdnDoc.RootElement;
                if (cdnRoot.ValueKind == JsonValueKind.Object)
                {
                    var cdnVersion = cdnRoot.TryGetProperty("version", out var vProp) ? vProp.GetString()?.Trim() : null;
                    var cdnTag = cdnRoot.TryGetProperty("tag", out var tProp) ? tProp.GetString()?.Trim() : null;
                    var cdnDownload = cdnRoot.TryGetProperty("downloadUrl", out var dProp) ? dProp.GetString()?.Trim() : null;
                    var cdnSha = cdnRoot.TryGetProperty("sha256", out var sProp) ? ExtractSha256FromGitHubDigest(sProp.GetString()) : null;

                    if (!string.IsNullOrWhiteSpace(cdnDownload) &&
                        Uri.TryCreate(cdnDownload, UriKind.Absolute, out var parsedUri) &&
                        (parsedUri.Scheme == Uri.UriSchemeHttps || parsedUri.Scheme == Uri.UriSchemeHttp))
                    {
                        zipDownloadUrl = cdnDownload;
                        expectedSha256 = cdnSha;
                        tagName = !string.IsNullOrWhiteSpace(cdnTag)
                            ? cdnTag
                            : (!string.IsNullOrWhiteSpace(cdnVersion) ? $"v{cdnVersion.TrimStart('v', 'V')}" : "latest");

                        Report(progress, 38, $"Znaleziono wydanie {tagName} (CDN)",
                            !string.IsNullOrWhiteSpace(expectedSha256)
                                ? $"Pobrano manifest version.json z GitHub CDN (SHA-256: {expectedSha256[..16]}...)."
                                : $"Znaleziono wydanie {tagName} przez GitHub CDN.");
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Fall through to GitHub Releases REST API fallback
        }

        // Step 2 (API Fallback): only if CDN version.json failed or lacked downloadUrl
        if (string.IsNullOrWhiteSpace(zipDownloadUrl))
        {
            var apiUrl = $"https://api.github.com/repos/{cleanRepo}/releases/latest";
            Report(progress, 37, $"Łączenie z GitHub API ({cleanRepo})...",
                $"Manifest CDN niedostępny — pobieranie metadanych najnowszego wydania z {apiUrl}");

            using var apiReq = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            apiReq.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var releaseResponse = await SharedHttpClient.SendAsync(apiReq, cancellationToken);
            if (!releaseResponse.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"GitHub API zwrócił status {(int)releaseResponse.StatusCode} ({releaseResponse.ReasonPhrase}) dla repozytorium {cleanRepo}.");
            }

            var releaseJson = await releaseResponse.Content.ReadAsStringAsync(cancellationToken);
            using var releaseDoc = JsonDocument.Parse(releaseJson);
            var root = releaseDoc.RootElement;

            tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "latest" : "latest";
            string? versionJsonUrl = null;

            if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsProp.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
                    var url = asset.TryGetProperty("browser_download_url", out var urlProp) ? urlProp.GetString() : null;
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                    {
                        continue;
                    }

                    if (string.Equals(name, "ZSA_OS_Release.zip", StringComparison.OrdinalIgnoreCase))
                    {
                        zipDownloadUrl = url;
                        if (asset.TryGetProperty("digest", out var digestProp))
                        {
                            apiAssetDigest = ExtractSha256FromGitHubDigest(digestProp.GetString());
                        }
                    }
                    else if (string.Equals(name, "version.json", StringComparison.OrdinalIgnoreCase))
                    {
                        versionJsonUrl = url;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(zipDownloadUrl))
            {
                throw new InvalidOperationException(
                    $"Wydanie {tagName} w repozytorium {cleanRepo} nie zawiera pliku ZSA_OS_Release.zip.");
            }

            if (!string.IsNullOrWhiteSpace(versionJsonUrl))
            {
                try
                {
                    using var verReq = new HttpRequestMessage(HttpMethod.Get, versionJsonUrl);
                    verReq.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
                    using var verResp = await SharedHttpClient.SendAsync(verReq, cancellationToken);
                    if (verResp.IsSuccessStatusCode)
                    {
                        var versionJson = await verResp.Content.ReadAsStringAsync(cancellationToken);
                        using var versionDoc = JsonDocument.Parse(versionJson);
                        if (versionDoc.RootElement.TryGetProperty("sha256", out var shaProp))
                        {
                            expectedSha256 = ExtractSha256FromGitHubDigest(shaProp.GetString());
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    // Fall back to GitHub native asset.digest below
                }
            }

            if (string.IsNullOrWhiteSpace(expectedSha256) && !string.IsNullOrWhiteSpace(apiAssetDigest))
            {
                expectedSha256 = apiAssetDigest;
            }

            Report(progress, 38, $"Znaleziono wydanie {tagName}",
                !string.IsNullOrWhiteSpace(expectedSha256)
                    ? $"Pobrano metadane wydania {tagName} (SHA-256: {expectedSha256[..Math.Min(16, expectedSha256.Length)]}...)."
                    : $"Znaleziono wydanie {tagName} na GitHub.");
        }

        var tempZipPath = Path.Combine(Path.GetTempPath(), $"ZSA_OS_Release_{Guid.NewGuid():N}.zip");
        try
        {
            Report(progress, 40, $"Pobieranie ZSA_OS_Release.zip ({tagName})...",
                $"Pobieranie pakietu z {zipDownloadUrl}");

            int lastReportedPercent = 40;
            await DownloadFileAsync(
                zipDownloadUrl,
                tempZipPath,
                (downloadedBytes, totalBytes) =>
                {
                    if (totalBytes.HasValue && totalBytes.Value > 0)
                    {
                        double ratio = Math.Clamp((double)downloadedBytes / totalBytes.Value, 0.0, 1.0);
                        int mappedPercent = 40 + (int)(ratio * 15.0);
                        if (mappedPercent > lastReportedPercent)
                        {
                            lastReportedPercent = mappedPercent;
                            double dlMb = downloadedBytes / (1024.0 * 1024.0);
                            double totMb = totalBytes.Value / (1024.0 * 1024.0);
                            Report(progress, mappedPercent,
                                $"Pobieranie ZSA OS {tagName}: {dlMb:F1} / {totMb:F1} MB",
                                $"Pobrano {dlMb:F1} MB z {totMb:F1} MB ({ratio * 100:F0}%)...");
                        }
                    }
                },
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(expectedSha256))
            {
                Report(progress, 56, "Weryfikacja integralności SHA-256...",
                    "Obliczanie sumy kontrolnej SHA-256 pobranego archiwum ZSA_OS_Release.zip...");
                var actualSha256 = await ComputeSha256HexAsync(tempZipPath, cancellationToken);
                if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    // Step 3 (Stale-CDN Self-Healing): verify against GitHub's authoritative asset.digest before failing
                    var authoritativeDigest = apiAssetDigest;
                    if (string.IsNullOrWhiteSpace(authoritativeDigest))
                    {
                        try
                        {
                            var apiMeta = await TryFetchReleaseMetaFromApiAsync(cleanRepo, cancellationToken);
                            authoritativeDigest = apiMeta?.AuthoritativeZipSha256;
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch
                        {
                            // Keep authoritativeDigest null and throw strict mismatch below
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(authoritativeDigest) &&
                        string.Equals(actualSha256, authoritativeDigest, StringComparison.OrdinalIgnoreCase))
                    {
                        Report(progress, 57, "Suma kontrolna SHA-256 zweryfikowana (GitHub API)",
                            $"Uwaga: manifest version.json w CDN był nieaktualny (cache), ale pobrany plik dokładnie zgadza się z autorytatywną sumą SHA-256 GitHub asset.digest ({actualSha256[..16]}...).");
                    }
                    else
                    {
                        throw new InvalidDataException(
                            $"Niezgodność sumy kontrolnej SHA-256! Oczekiwano: {expectedSha256}, otrzymano: {actualSha256}.");
                    }
                }
                else
                {
                    Report(progress, 57, "Suma kontrolna SHA-256 zweryfikowana",
                        $"Integralność pakietu potwierdzona (SHA-256 OK: {actualSha256[..16]}...).");
                }
            }

            Report(progress, 58, "Rozpakowywanie pakietu ZSA OS 9.4.3...",
                $"Rozpakowywanie ZSA_OS_Release.zip do {InstallDirectory} (bez preinstalacji ZET/ZTV/ZAS/ZCord — pobierane na żądanie w ZSA Store)...");
            await Task.Run(() => ExtractReleaseArchiveExcludingStoreApps(tempZipPath, InstallDirectory), cancellationToken);

            Report(progress, 62, $"Pakiet ZSA OS ({tagName}) zainstalowany",
                $"Rozpakowano wydanie {tagName} do {InstallDirectory}.");
        }
        finally
        {
            TryDeleteFile(tempZipPath);
        }
    }

    private static async Task DownloadFileAsync(
        string url,
        string destinationPath,
        Action<long, long?>? progress,
        CancellationToken cancellationToken)
    {
        using var response = await SharedHttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength;
        await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        var buffer = new byte[81920];
        long totalRead = 0;
        int bytesRead;
        while ((bytesRead = await sourceStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            totalRead += bytesRead;
            progress?.Invoke(totalRead, totalBytes);
        }
    }

    private static async Task<string> ComputeSha256HexAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hashBytes = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    private int CopyDevBuildOutputs(string baseDir, IProgress<InstallProgressReport> progress)
    {
        int totalCopied = 0;
        var srcRoot = FindDirectoryUpwards(baseDir, "src");
        if (srcRoot is null)
        {
            return 0;
        }

        var repoRoot = Directory.GetParent(srcRoot)?.FullName;

        var shellOut = FindBuildOutput(Path.Combine(srcRoot, "ZsaOs.Shell"), "ZSA_OS.exe");
        if (shellOut is not null)
        {
            Report(progress, 48, "Kopiowanie powłoki ZSA_OS.exe...",
                $"Znaleziono pakiet dev powłoki: {shellOut}");
            totalCopied += CopyDirectoryRecursive(shellOut, InstallDirectory);
        }

        var uninstallerOut = FindBuildOutput(Path.Combine(srcRoot, "ZsaOs.Uninstaller"), "ZSA_OS_Uninstaller.exe");
        if (uninstallerOut is not null)
        {
            Report(progress, 52, "Kopiowanie modułu ZSA_OS_Uninstaller.exe...",
                $"Kopiowanie modułu przywracania Windows z: {uninstallerOut}");
            totalCopied += CopyDirectoryRecursive(uninstallerOut, InstallDirectory);
        }

        var wwwrootSrc = Path.Combine(srcRoot, "ZsaOs.Shell", "wwwroot");
        if (Directory.Exists(wwwrootSrc))
        {
            totalCopied += CopyDirectoryRecursive(wwwrootSrc, Path.Combine(InstallDirectory, "wwwroot"));
        }

        var shellAssetsSrc = Path.Combine(srcRoot, "ZsaOs.Shell", "assets");
        if (Directory.Exists(shellAssetsSrc))
        {
            totalCopied += CopyDirectoryRecursive(shellAssetsSrc, Path.Combine(InstallDirectory, "assets"));
        }

        if (repoRoot is not null)
        {
            var assetsSrc = Path.Combine(repoRoot, "assets");
            if (Directory.Exists(assetsSrc))
            {
                Report(progress, 56, "Kopiowanie zasobów graficznych i dźwiękowych...",
                    "Kopiowanie tapet, 19 ikon ZSA, kursorów i efektów dźwiękowych...");
                totalCopied += CopyDirectoryRecursive(assetsSrc, Path.Combine(InstallDirectory, "assets"));
            }

            var parentWorkspace = Directory.GetParent(repoRoot)?.FullName;
            if (parentWorkspace is not null)
            {
                var iconsSrc = Path.Combine(parentWorkspace, "icons");
                var iconsDest = Path.Combine(InstallDirectory, "assets", "icons");
                if (Directory.Exists(iconsSrc) && (!Directory.Exists(iconsDest) || !Directory.EnumerateFiles(iconsDest, "*.ico").Any()))
                {
                    totalCopied += CopyDirectoryRecursive(iconsSrc, iconsDest);
                }
            }
        }

        return totalCopied;
    }

    private void SaveInitialSettings(
        InstallOptions options,
        bool installNewsTv,
        string roomNumber,
        string computerNumberOrName,
        string stationDisplayName)
    {
        var statePath = Path.Combine(InstallDirectory, "state.json");
        var store = new StateStore(statePath);
        var state = store.Load();

        if (!string.IsNullOrWhiteSpace(options.UserName))
        {
            state.UserName = options.UserName.Trim();
        }

        state.Settings.BootExamEnabled = options.EnableBootExam;
        state.Settings.GuardianEnabled = options.EnableGuardian;
        state.Settings.AutostartEnabled = options.EnableAutostart;
        state.Settings.SoundEnabled = options.ApplySounds;
        state.Settings.OnlineRssEnabled = installNewsTv;
        state.Settings.WallpaperMode = "borderless";
        state.Settings.RoomNumber = roomNumber;
        state.Settings.ComputerNumberOrName = computerNumberOrName;
        state.Settings.StationDisplayName = stationDisplayName;
        state.Settings.BillingServerUrl = "https://zsa-os-billing-v8.zsa-os.workers.dev";
        state.Settings.GitHubRepo = DefaultGitHubRepo;

        store.Save(state);
    }

    private void CreateShortcuts(bool installShell, bool installNewsTv)
    {
        var desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var startMenuDir = Path.Combine(programsDir, "ZSA OS 9.4.3");
        Directory.CreateDirectory(startMenuDir);

        // Clean up legacy shortcuts (including any old Desktop "Przywróć zwykły Windows.lnk")
        CleanupLegacyShortcuts(desktopDir, programsDir);

        var shellExe = Path.Combine(InstallDirectory, "ZSA_OS.exe");
        var appIcon = Path.Combine(InstallDirectory, "assets", "icons", "app.ico");

        var shellDesc = installNewsTv
            ? "Uruchom ZSA OS 9.4.3 (ZSA 24 TV + Powłoka)"
            : "Uruchom ZSA OS 9.4.3";

        if (installShell)
        {
            CreateShortcutViaPowerShell(
                Path.Combine(desktopDir, "ZSA OS 9.4.3.lnk"),
                shellExe,
                InstallDirectory,
                shellDesc,
                File.Exists(appIcon) ? appIcon : shellExe);

            CreateShortcutViaPowerShell(
                Path.Combine(startMenuDir, "ZSA OS 9.4.3.lnk"),
                shellExe,
                InstallDirectory,
                shellDesc,
                File.Exists(appIcon) ? appIcon : shellExe);
        }

        // Note: Intentionally do NOT place "Przywróć zwykły Windows.lnk" on the Desktop.
        // Uninstaller remains accessible via Admin Panel 2FA and Windows "Apps & Features".
    }

    private static void CleanupLegacyShortcuts(string desktopDir, string programsDir)
    {
        var legacyVersions = new[] { "4.0", "5.0", "6.0", "7.0", "8.0", "9.0", "9.0.1", "9.1.0", "9.1.1", "9.1.2", "9.2.0", "9.3.0", "9.3.1", "9.4.0", "9.4.1", "9.4.2" };
        var staleFiles = new List<string>
        {
            Path.Combine(desktopDir, "Przywróć zwykły Windows.lnk")
        };
        var staleDirs = new List<string>();

        foreach (var ver in legacyVersions)
        {
            var verLabel = $"ZSA OS {ver}";
            var legacyDir = Path.Combine(programsDir, verLabel);
            staleDirs.Add(legacyDir);
            staleFiles.Add(Path.Combine(desktopDir, $"{verLabel}.lnk"));
            staleFiles.Add(Path.Combine(legacyDir, $"{verLabel}.lnk"));
            staleFiles.Add(Path.Combine(legacyDir, "Przywróć zwykły Windows.lnk"));
        }

        foreach (var path in staleFiles)
        {
            TryDeleteFile(path);
        }

        foreach (var dir in staleDirs)
        {
            try
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    Directory.Delete(dir, recursive: false);
                }
            }
            catch
            {
                // Non-fatal
            }
        }
    }

    private static void CreateShortcutViaPowerShell(
        string shortcutPath,
        string targetPath,
        string workingDirectory,
        string description,
        string iconLocation)
    {
        try
        {
            string Esc(string s) => s.Replace("'", "''");
            var script =
                "$ws = New-Object -ComObject WScript.Shell; " +
                $"$sc = $ws.CreateShortcut('{Esc(shortcutPath)}'); " +
                $"$sc.TargetPath = '{Esc(targetPath)}'; " +
                $"$sc.WorkingDirectory = '{Esc(workingDirectory)}'; " +
                $"$sc.Description = '{Esc(description)}'; " +
                $"$sc.IconLocation = '{Esc(iconLocation)},0'; " +
                "$sc.Save()";

            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            proc?.WaitForExit(5000);
        }
        catch
        {
            // Non-fatal in restricted environments
        }
    }

    private static void ExtractReleaseArchiveExcludingStoreApps(string archivePath, string destinationDir)
    {
        var destRoot = Path.GetFullPath(destinationDir);
        Directory.CreateDirectory(destRoot);

        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(normalized) || IsOptionalStoreAppEntry(normalized))
            {
                continue;
            }

            var targetPath = Path.GetFullPath(Path.Combine(destRoot, normalized));
            if (!targetPath.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (normalized.EndsWith('/'))
            {
                Directory.CreateDirectory(targetPath);
                continue;
            }

            var parentDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            ExtractEntryWithRetry(entry, targetPath);
        }
    }

    private static void ExtractEntryWithRetry(ZipArchiveEntry entry, string targetPath)
    {
        const int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                entry.ExtractToFile(targetPath, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                Thread.Sleep(250);
            }
        }
    }

    private static bool IsOptionalStoreAppEntry(string normalizedRelativePath)
    {
        var path = normalizedRelativePath.Replace('\\', '/').TrimStart('/');
        if (path.Equals("apps/zet", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("apps/zet/", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("apps/ztv", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("apps/ztv/", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("apps/zas", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("apps/zas/", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("apps/zcord", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("apps/zcord/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var fileName = Path.GetFileName(path);
        return string.Equals(fileName, "ZET.exe", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fileName, "ZTV.exe", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fileName, "ZAS.exe", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fileName, "ZCORD.exe", StringComparison.OrdinalIgnoreCase);
    }

    private static int CopyDirectoryRecursive(
        string sourceDir,
        string destinationDir,
        bool skipSetupFiles = false,
        bool skipOptionalStoreApps = false,
        string relativePrefix = "")
    {
        int count = 0;
        var srcFull = Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar);
        var dstFull = Path.GetFullPath(destinationDir).TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(srcFull, dstFull, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        Directory.CreateDirectory(destinationDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var fileName = Path.GetFileName(file);
            if (skipSetupFiles && fileName.StartsWith("ZSA_OS_Setup", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relFile = string.IsNullOrEmpty(relativePrefix) ? fileName : $"{relativePrefix}/{fileName}";
            if (skipOptionalStoreApps && IsOptionalStoreAppEntry(relFile))
            {
                continue;
            }

            var destFile = Path.Combine(destinationDir, fileName);
            try
            {
                File.Copy(file, destFile, overwrite: true);
                count++;
            }
            catch
            {
                // Skip locked or transient files gracefully
            }
        }

        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            var dirName = Path.GetFileName(subDir);
            if (string.Equals(dirName, "backup", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relSubDir = string.IsNullOrEmpty(relativePrefix) ? dirName : $"{relativePrefix}/{dirName}";
            if (skipOptionalStoreApps && IsOptionalStoreAppEntry(relSubDir))
            {
                continue;
            }

            count += CopyDirectoryRecursive(
                subDir,
                Path.Combine(destinationDir, dirName),
                skipSetupFiles,
                skipOptionalStoreApps,
                relSubDir);
        }

        return count;
    }

    private static string? FindDirectoryUpwards(string startDir, string targetFolderName)
    {
        var current = new DirectoryInfo(startDir);
        for (int i = 0; i < 8 && current is not null; i++)
        {
            if (string.Equals(current.Name, targetFolderName, StringComparison.OrdinalIgnoreCase))
            {
                return current.FullName;
            }

            var candidate = Path.Combine(current.FullName, targetFolderName);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }

    private static string? FindBuildOutput(string projectDir, string expectedExe)
    {
        var candidates = new[]
        {
            Path.Combine(projectDir, "bin", "Release", "net10.0-windows", "win-x64", "publish"),
            Path.Combine(projectDir, "bin", "Release", "net10.0-windows"),
            Path.Combine(projectDir, "bin", "Debug", "net10.0-windows")
        };

        return candidates.FirstOrDefault(dir => File.Exists(Path.Combine(dir, expectedExe)));
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private static void Report(IProgress<InstallProgressReport> progress, int percent, string headline, string logLine)
    {
        progress.Report(new InstallProgressReport(percent, headline, logLine));
    }
}
