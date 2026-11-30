using System.Diagnostics;
using System.Security;
using System.Text.Json;
using Microsoft.Win32;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Windows;

public sealed class WindowsCustomizationService
{
    private const string BackupFileName = "backup.json";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "ZSA_OS";
    private const string AutostartTaskName = "ZSA_OS_Autostart";
    private const string InstantLogonTaskName = "ZSA_OS_InstantLogon";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZSA_OS";
    private const string CursorsKeyPath = @"Control Panel\Cursors";
    private const string DesktopClsidIconsPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID";
    private const string OemInfoKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation";

    private static readonly string[] CursorValueNames = { "Arrow", "Hand", "Wait", "AppStarting", "IBeam" };

    // Desktop CLSID -> icon file in assets/icons/
    private static readonly Dictionary<string, (string SubKey, string IconFile)> DesktopClsidMap = new()
    {
        ["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"] = ("DefaultIcon", "drive.ico"),      // Ten komputer
        ["{645FF040-5081-101B-9F08-00AA002F954E}"] = ("DefaultIcon", "folder.ico"),     // Kosz
        ["{59031A47-3F72-44A7-89C5-5595FE6B30EE}"] = ("DefaultIcon", "app.ico"),        // Pliki użytkownika
        ["{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"] = ("DefaultIcon", "browser.ico")     // Sieć
    };

    // File extension -> icon file in assets/icons/ (all 19 ZSA icons utilized!)
    private static readonly Dictionary<string, string> ExtensionIconMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".txt"] = "document.ico",
        [".md"] = "document.ico",
        [".pdf"] = "pdf.ico",
        [".doc"] = "word.ico",
        [".docx"] = "word.ico",
        [".xls"] = "excel.ico",
        [".xlsx"] = "excel.ico",
        [".ppt"] = "presentation.ico",
        [".pptx"] = "presentation.ico",
        [".zip"] = "archive.ico",
        [".rar"] = "archive.ico",
        [".7z"] = "archive.ico",
        [".jpg"] = "image.ico",
        [".png"] = "image.ico",
        [".mp3"] = "music.ico",
        [".wav"] = "music.ico",
        [".mp4"] = "video.ico",
        [".mkv"] = "video.ico",
        [".cs"] = "coding.ico",
        [".py"] = "coding.ico",
        [".php"] = "coding.ico",
        [".html"] = "browser.ico",
        [".js"] = "coding.ico",
        [".sql"] = "coding.ico",
        [".ps1"] = "terminal.ico",
        [".bat"] = "terminal.ico",
        [".ini"] = "settings.ico",
        [".json"] = "file.ico"
    };

    private static readonly Dictionary<string, string> SoundEventMap = new()
    {
        [@"AppEvents\Schemes\Apps\.Default\WindowsLogon\.Current"] = "startup.wav",
        [@"AppEvents\Schemes\Apps\.Default\SystemNotification\.Current"] = "news_bumper.wav",
        [@"AppEvents\Schemes\Apps\.Default\SystemExclamation\.Current"] = "alarm.wav",
        [@"AppEvents\Schemes\Apps\.Default\SystemAsterisk\.Current"] = "coin.wav"
    };

    public SnapshotBackup CreateBackupSnapshot(string backupDir)
    {
        Directory.CreateDirectory(backupDir);
        var backupFile = Path.Combine(backupDir, BackupFileName);

        var snapshot = new SnapshotBackup
        {
            CreatedAt = DateTimeOffset.Now,
            OriginalWallpaperPath = Win32Native.GetCurrentWallpaperPath()
        };

        // Copy original wallpaper file if it exists
        if (!string.IsNullOrWhiteSpace(snapshot.OriginalWallpaperPath) && File.Exists(snapshot.OriginalWallpaperPath))
        {
            try
            {
                var ext = Path.GetExtension(snapshot.OriginalWallpaperPath);
                if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
                var copyPath = Path.Combine(backupDir, "original_wallpaper" + ext);
                File.Copy(snapshot.OriginalWallpaperPath, copyPath, overwrite: true);
                snapshot.BackupWallpaperCopyPath = copyPath;
            }
            catch
            {
                // Non-fatal
            }
        }

        // Taskbar visibility
        var taskbar = Win32Native.FindWindow("Shell_TrayWnd", null);
        snapshot.TaskbarWasHidden = taskbar != IntPtr.Zero && !Win32Native.IsWindowVisible(taskbar);

        // HKCU Cursors
        using (var curKey = Registry.CurrentUser.OpenSubKey(CursorsKeyPath))
        {
            foreach (var name in CursorValueNames)
            {
                snapshot.Cursors[name] = curKey?.GetValue(name)?.ToString();
            }
        }

        // HKCU Desktop CLSID Icons
        foreach (var (clsid, (subKey, _)) in DesktopClsidMap)
        {
            var path = $@"{DesktopClsidIconsPath}\{clsid}\{subKey}";
            using var key = Registry.CurrentUser.OpenSubKey(path);
            snapshot.DesktopClsidIcons[clsid] = key?.GetValue(null)?.ToString();
        }

        // HKCU File Extension Icon overrides
        foreach (var ext in ExtensionIconMap.Keys)
        {
            var path = $@"Software\Classes\{ext}\DefaultIcon";
            using var key = Registry.CurrentUser.OpenSubKey(path);
            snapshot.FileExtensionIcons[ext] = key?.GetValue(null)?.ToString();
        }

        // HKCU Sound entries
        foreach (var regPath in SoundEventMap.Keys)
        {
            using var key = Registry.CurrentUser.OpenSubKey(regPath);
            snapshot.SoundEntries[regPath] = key?.GetValue(null)?.ToString();
        }

        // HKCU Autostart
        using (var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath))
        {
            var existing = runKey?.GetValue(RunValueName)?.ToString();
            snapshot.AutostartHadZsa = existing is not null;
            snapshot.PreviousAutostartValue = existing;
        }

        // HKLM OEM Information (read-only)
        try
        {
            using var oemKey = Registry.LocalMachine.OpenSubKey(OemInfoKeyPath);
            if (oemKey is not null)
            {
                snapshot.OemManufacturer = oemKey.GetValue("Manufacturer")?.ToString();
                snapshot.OemModel = oemKey.GetValue("Model")?.ToString();
                snapshot.OemLogo = oemKey.GetValue("Logo")?.ToString();
                snapshot.OemSupportUrl = oemKey.GetValue("SupportURL")?.ToString();
                snapshot.OemSupportHours = oemKey.GetValue("SupportHours")?.ToString();
            }
        }
        catch
        {
            // Ignore read failures on restricted systems
        }

        File.WriteAllText(backupFile, JsonSerializer.Serialize(snapshot, ZsaJsonOptions.Default));
        return snapshot;
    }

    public void ApplyZsaCustomization(InstallOptions options, string installDir, string backupDir)
    {
        Directory.CreateDirectory(backupDir);
        var backupFile = Path.Combine(backupDir, BackupFileName);
        if (!File.Exists(backupFile))
        {
            CreateBackupSnapshot(backupDir);
        }

        var assetsDir = Path.Combine(installDir, "assets");

        // 1. Wallpaper
        if (options.ApplyWallpaper)
        {
            var wp = Path.Combine(assetsDir, "wallpapers", "zsa_wallpaper_static.jpg");
            Win32Native.SetWallpaper(wp);
        }

        // 2. Icons (19 ZSA .ico files via HKCU CLSIDs & HKCU Software\Classes)
        if (options.ApplyIcons)
        {
            var iconsDir = Path.Combine(assetsDir, "icons");
            foreach (var (clsid, (subKey, iconFile)) in DesktopClsidMap)
            {
                var fullIcon = Path.Combine(iconsDir, iconFile);
                if (!File.Exists(fullIcon)) continue;
                using var key = Registry.CurrentUser.CreateSubKey($@"{DesktopClsidIconsPath}\{clsid}\{subKey}");
                key?.SetValue(null, fullIcon);
            }

            foreach (var (ext, iconFile) in ExtensionIconMap)
            {
                var fullIcon = Path.Combine(iconsDir, iconFile);
                if (!File.Exists(fullIcon)) continue;
                using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ext}\DefaultIcon");
                key?.SetValue(null, fullIcon);
            }
        }

        // 3. Cursors
        if (options.ApplyCursors)
        {
            ApplyCursorSet(assetsDir, isGold: false);
        }

        // 4. Sounds
        if (options.ApplySounds)
        {
            var soundsDir = Path.Combine(assetsDir, "sounds");
            foreach (var (regPath, wavFile) in SoundEventMap)
            {
                var fullWav = Path.Combine(soundsDir, wavFile);
                if (!File.Exists(fullWav)) continue;
                using var key = Registry.CurrentUser.CreateSubKey(regPath);
                key?.SetValue(null, fullWav);
            }
        }

        // 5. Autostart 2.0 (HKCU Run + Per-User Scheduled Task + Instant Logon Task)
        if (options.EnableAutostart)
        {
            var shellExe = Path.Combine(installDir, "ZSA_OS.exe");
            ApplyAutostart(shellExe, enabled: true);
            RegisterInstantLogonTask(shellExe);
        }

        // 6. Add/Remove Programs (HKCU Uninstall entry — no admin required!)
        RegisterUninstallEntry(installDir);

        // 7. Optional Admin OEM Branding (gracefully skipped if not elevated)
        if (options.ApplyOemBranding)
        {
            TryApplyOemBranding(assetsDir);
        }

        Win32Native.RefreshCursors();
        Win32Native.RefreshShellIcons();
    }

    public bool RestoreWindowsFromBackup(string backupDir)
    {
        // Always ensure taskbar is visible!
        ShowWindowsTaskbar();

        var backupFile = Path.Combine(backupDir, BackupFileName);
        SnapshotBackup? snapshot = null;

        if (File.Exists(backupFile))
        {
            try
            {
                var json = File.ReadAllText(backupFile);
                snapshot = JsonSerializer.Deserialize<SnapshotBackup>(json, ZsaJsonOptions.Default);
            }
            catch
            {
                snapshot = null;
            }
        }

        if (snapshot is not null)
        {
            // Restore wallpaper
            var wpToRestore = !string.IsNullOrWhiteSpace(snapshot.OriginalWallpaperPath) && File.Exists(snapshot.OriginalWallpaperPath)
                ? snapshot.OriginalWallpaperPath
                : snapshot.BackupWallpaperCopyPath;

            if (!string.IsNullOrWhiteSpace(wpToRestore) && File.Exists(wpToRestore))
            {
                Win32Native.SetWallpaper(wpToRestore);
            }

            // Restore cursors
            using (var curKey = Registry.CurrentUser.CreateSubKey(CursorsKeyPath))
            {
                foreach (var (name, val) in snapshot.Cursors)
                {
                    if (val is null)
                    {
                        curKey?.DeleteValue(name, throwOnMissingValue: false);
                    }
                    else
                    {
                        curKey?.SetValue(name, val);
                    }
                }
            }

            // Restore desktop CLSID icons
            foreach (var (clsid, val) in snapshot.DesktopClsidIcons)
            {
                var subPath = $@"{DesktopClsidIconsPath}\{clsid}\DefaultIcon";
                if (val is null)
                {
                    Registry.CurrentUser.DeleteSubKeyTree($@"{DesktopClsidIconsPath}\{clsid}", throwOnMissingSubKey: false);
                }
                else
                {
                    using var key = Registry.CurrentUser.CreateSubKey(subPath);
                    key?.SetValue(null, val);
                }
            }

            // Restore file extension icons
            foreach (var (ext, val) in snapshot.FileExtensionIcons)
            {
                var subPath = $@"Software\Classes\{ext}\DefaultIcon";
                if (val is null)
                {
                    Registry.CurrentUser.DeleteSubKeyTree(subPath, throwOnMissingSubKey: false);
                }
                else
                {
                    using var key = Registry.CurrentUser.CreateSubKey(subPath);
                    key?.SetValue(null, val);
                }
            }

            // Restore sounds
            foreach (var (regPath, val) in snapshot.SoundEntries)
            {
                using var key = Registry.CurrentUser.CreateSubKey(regPath);
                if (val is null)
                {
                    key?.SetValue(null, string.Empty);
                }
                else
                {
                    key?.SetValue(null, val);
                }
            }

            // Restore OEM info if elevated
            TryRestoreOemBranding(snapshot);
        }

        // Remove autostart (Run key + Scheduled Tasks) & Uninstall entry
        ApplyAutostart(string.Empty, enabled: false);
        RemoveInstantLogonTask();
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);

        Win32Native.RefreshCursors();
        Win32Native.RefreshShellIcons();
        return snapshot is not null;
    }

    public void ApplyAutostart(string exePath, bool enabled)
    {
        if (enabled)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return;

            var command = $"\"{exePath}\" --autostart-delay";
            try
            {
                using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath);
                runKey?.SetValue(RunValueName, command);
            }
            catch
            {
                // Ignore registry write issues on restricted profiles
            }

            var escapedTaskCmd = $"\\\"{exePath}\\\" --autostart-delay";
            TryRunSchtasks($"/Create /TN \"{AutostartTaskName}\" /TR \"{escapedTaskCmd}\" /SC ONLOGON /DELAY 0000:04 /F");
        }
        else
        {
            try
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                runKey?.DeleteValue(RunValueName, throwOnMissingValue: false);
            }
            catch
            {
                // Ignore registry delete issues
            }

            TryRunSchtasks($"/Delete /TN \"{AutostartTaskName}\" /F");
        }
    }

    public void RegisterInstantLogonTask(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return;
        var escapedTaskCmd = $"\\\"{exePath}\\\"";
        TryRunSchtasks($"/Create /F /SC ONLOGON /TN \"{InstantLogonTaskName}\" /TR \"{escapedTaskCmd}\" /RL LIMITED");
    }

    public void RemoveInstantLogonTask()
    {
        TryRunSchtasks($"/Delete /F /TN \"{InstantLogonTaskName}\"");
    }

    private static void TryRunSchtasks(string arguments)
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });

            proc?.WaitForExit(3000);
        }
        catch
        {
            // Gracefully ignore on locked policies or restricted environments
        }
    }

    public void ApplyThemeAssets(string theme, string installDir)
    {
        var assetsDir = Path.Combine(installDir, "assets");
        bool isGold = string.Equals(theme, "gold", StringComparison.OrdinalIgnoreCase);

        var wallpaperPath = Path.Combine(
            assetsDir,
            "wallpapers",
            isGold ? "zsa_wallpaper_vip.jpg" : "zsa_wallpaper_static.jpg");

        if (File.Exists(wallpaperPath))
        {
            Win32Native.SetWallpaper(wallpaperPath);
        }

        ApplyCursorSet(assetsDir, isGold);
        Win32Native.RefreshCursors();
    }

    public void HideWindowsTaskbar()
    {
        var main = Win32Native.FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero)
        {
            Win32Native.ShowWindow(main, Win32Native.SW_HIDE);
        }

        IntPtr secondary = IntPtr.Zero;
        while ((secondary = Win32Native.FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            Win32Native.ShowWindow(secondary, Win32Native.SW_HIDE);
        }
    }

    public void ShowWindowsTaskbar()
    {
        var main = Win32Native.FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero)
        {
            Win32Native.ShowWindow(main, Win32Native.SW_SHOW);
        }

        IntPtr secondary = IntPtr.Zero;
        while ((secondary = Win32Native.FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            Win32Native.ShowWindow(secondary, Win32Native.SW_SHOW);
        }
    }

    private static void ApplyCursorSet(string assetsDir, bool isGold)
    {
        var cursorsDir = Path.Combine(assetsDir, "cursors");
        var arrow = Path.Combine(cursorsDir, isGold ? "zsa_arrow_gold.cur" : "zsa_arrow.cur");
        var hand = Path.Combine(cursorsDir, "zsa_hand.cur");
        var busy = Path.Combine(cursorsDir, "zsa_busy.cur");
        var ibeam = Path.Combine(cursorsDir, "zsa_ibeam.cur");

        using var curKey = Registry.CurrentUser.CreateSubKey(CursorsKeyPath);
        if (curKey is null) return;

        if (File.Exists(arrow)) curKey.SetValue("Arrow", arrow);
        if (File.Exists(hand)) curKey.SetValue("Hand", hand);
        if (File.Exists(busy))
        {
            curKey.SetValue("Wait", busy);
            curKey.SetValue("AppStarting", busy);
        }
        if (File.Exists(ibeam)) curKey.SetValue("IBeam", ibeam);
    }

    private static void RegisterUninstallEntry(string installDir)
    {
        var uninstallerExe = Path.Combine(installDir, "ZSA_OS_Uninstaller.exe");
        var iconPath = Path.Combine(installDir, "assets", "icons", "app.ico");

        using var key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath);
        if (key is null) return;

        key.SetValue("DisplayName", $"{ZsaVersionInfo.DisplayVersion} — {ZsaVersionInfo.EditionName}");
        key.SetValue("DisplayVersion", ZsaVersionInfo.AppVersion);
        key.SetValue("Publisher", "ZSA MANS Technikum Studio");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("UninstallString", $"\"{uninstallerExe}\"");
        key.SetValue("DisplayIcon", iconPath);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static void TryApplyOemBranding(string assetsDir)
    {
        try
        {
            using var oemKey = Registry.LocalMachine.CreateSubKey(OemInfoKeyPath);
            if (oemKey is null) return;

            var logoPath = Path.Combine(assetsDir, "branding", "zsa_oem_logo.bmp");
            oemKey.SetValue("Manufacturer", $"{ZsaVersionInfo.DisplayVersion} • {ZsaVersionInfo.EditionName}");
            oemKey.SetValue("Model", "Stacja Robocza Technikum INF.03");
            if (File.Exists(logoPath))
            {
                oemKey.SetValue("Logo", logoPath);
            }
            oemKey.SetValue("SupportURL", "https://zsa.local/");
            oemKey.SetValue("SupportHours", "Pon-Pt 08:00-15:30 (z wyjątkiem długiej przerwy)");
        }
        catch (UnauthorizedAccessException) { }
        catch (SecurityException) { }
    }

    private static void TryRestoreOemBranding(SnapshotBackup snapshot)
    {
        try
        {
            using var oemKey = Registry.LocalMachine.OpenSubKey(OemInfoKeyPath, writable: true);
            if (oemKey is null) return;

            RestoreOrDelete(oemKey, "Manufacturer", snapshot.OemManufacturer);
            RestoreOrDelete(oemKey, "Model", snapshot.OemModel);
            RestoreOrDelete(oemKey, "Logo", snapshot.OemLogo);
            RestoreOrDelete(oemKey, "SupportURL", snapshot.OemSupportUrl);
            RestoreOrDelete(oemKey, "SupportHours", snapshot.OemSupportHours);
        }
        catch (UnauthorizedAccessException) { }
        catch (SecurityException) { }
    }

    private static void RestoreOrDelete(RegistryKey key, string valueName, string? originalValue)
    {
        if (originalValue is null)
        {
            key.DeleteValue(valueName, throwOnMissingValue: false);
        }
        else
        {
            key.SetValue(valueName, originalValue);
        }
    }
}
