using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed class DesktopIconItem
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public bool IsDirectory { get; init; }
    public bool IsPublic { get; init; }
    public string Extension { get; init; } = string.Empty;
    public string IconUrl { get; init; } = string.Empty;
    public int Col { get; set; }
    public int Row { get; set; }
}

public sealed class DesktopGridCoord
{
    public int Col { get; set; }
    public int Row { get; set; }
}

/// <summary>
/// Manages real interactive desktop icons on Pulpit for ZSA OS 9.3.0.
/// Reads %USERPROFILE%\Desktop + Public Desktop (or IncognitoDesktopPath when Incognito is active),
/// maps extensions to assets/icons/*.ico (encoded as PNG/ICO data URLs with Icon.ExtractAssociatedIcon fallback),
/// watches live via FileSystemWatcher, persists grid coordinates in %LocalAppData%\ZSA_OS\desktop_layout.json,
/// and supports Open, Rename, CreateNewFolder, and Delete (Recycle Bin normally, zero-fill in Incognito).
/// </summary>
public sealed class DesktopIconsService : IDisposable
{
    private const int DefaultMaxRowsPerColumn = 8;

    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOERRORUI = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    private static readonly Dictionary<string, string> ExtensionToAssetIcon = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "pdf.ico",
        [".doc"] = "word.ico",
        [".docx"] = "word.ico",
        [".odt"] = "word.ico",
        [".xls"] = "excel.ico",
        [".xlsx"] = "excel.ico",
        [".ods"] = "excel.ico",
        [".ppt"] = "presentation.ico",
        [".pptx"] = "presentation.ico",
        [".odp"] = "presentation.ico",
        [".txt"] = "txt.ico",
        [".rtf"] = "rtf.ico",
        [".md"] = "markdown.ico",
        [".markdown"] = "markdown.ico",
        [".csv"] = "csv.ico",
        [".json"] = "json.ico",
        [".xml"] = "xml.ico",
        [".yml"] = "yaml.ico",
        [".yaml"] = "yaml.ico",
        [".html"] = "html.ico",
        [".htm"] = "html.ico",
        [".css"] = "css.ico",
        [".scss"] = "css.ico",
        [".ini"] = "ini.ico",
        [".cfg"] = "ini.ico",
        [".conf"] = "config.ico",
        [".log"] = "log.ico",
        [".zip"] = "archive.ico",
        [".rar"] = "archive.ico",
        [".7z"] = "archive.ico",
        [".tar"] = "archive.ico",
        [".gz"] = "archive.ico",
        [".png"] = "image.ico",
        [".jpg"] = "image.ico",
        [".jpeg"] = "image.ico",
        [".gif"] = "image.ico",
        [".bmp"] = "image.ico",
        [".webp"] = "image.ico",
        [".svg"] = "image.ico",
        [".ico"] = "icon.ico",
        [".mp3"] = "music.ico",
        [".wav"] = "music.ico",
        [".flac"] = "music.ico",
        [".ogg"] = "music.ico",
        [".m4a"] = "music.ico",
        [".mp4"] = "video.ico",
        [".mkv"] = "video.ico",
        [".avi"] = "video.ico",
        [".mov"] = "video.ico",
        [".webm"] = "video.ico",
        [".cs"] = "coding.ico",
        [".js"] = "coding.ico",
        [".ts"] = "coding.ico",
        [".py"] = "coding.ico",
        [".cpp"] = "coding.ico",
        [".c"] = "coding.ico",
        [".h"] = "coding.ico",
        [".java"] = "coding.ico",
        [".rs"] = "coding.ico",
        [".go"] = "coding.ico",
        [".php"] = "coding.ico",
        [".sh"] = "terminal.ico",
        [".ps1"] = "terminal.ico",
        [".bat"] = "terminal.ico",
        [".cmd"] = "terminal.ico",
        [".msi"] = "installer.ico",
        [".iso"] = "iso.ico",
        [".img"] = "iso.ico",
        [".dll"] = "dll.ico",
        [".sql"] = "database.ico",
        [".db"] = "database.ico",
        [".sqlite"] = "database.ico",
        [".ttf"] = "font.ico",
        [".otf"] = "font.ico",
        [".woff"] = "font.ico",
        [".woff2"] = "font.ico",
        [".reg"] = "registry.ico",
        [".cer"] = "certificate.ico",
        [".crt"] = "certificate.ico",
        [".pem"] = "certificate.ico",
        [".pfx"] = "certificate.ico",
        [".bak"] = "backup.ico",
        [".tmp"] = "tmp.ico",
        [".torrent"] = "torrent.ico",
        [".bin"] = "bin.ico",
        [".dat"] = "dat.ico",
        [".exe"] = "exe.ico",
        [".lnk"] = "shortcut.ico",
        [".url"] = "shortcut.ico"
    };

    private readonly object _syncLock = new();
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly ConcurrentDictionary<string, string> _iconDataUrlCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DesktopGridCoord> _persistedLayout = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DesktopGridCoord> _incognitoLayout = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _layoutFilePath;
    private readonly string _assetIconsFolder;
    private readonly Timer _debounceTimer;

    private IncognitoDesktopService? _incognitoService;
    private bool _disposed;

    public event Action<IReadOnlyList<DesktopIconItem>>? IconsChanged;

    public bool IsIncognitoMode => _incognitoService?.IsIncognitoActive == true;

    public DesktopIconsService(IncognitoDesktopService? incognitoService = null)
    {
        _layoutFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZSA_OS",
            "desktop_layout.json");
        _assetIconsFolder = Path.Combine(AppContext.BaseDirectory, "assets", "icons");

        _debounceTimer = new Timer(_ => NotifyIconsChanged(), null, Timeout.Infinite, Timeout.Infinite);

        LoadLayoutFromDisk();
        AttachIncognitoService(incognitoService);
        RestartWatchers();
    }

    public void AttachIncognitoService(IncognitoDesktopService? incognitoService)
    {
        if (ReferenceEquals(_incognitoService, incognitoService)) return;

        if (_incognitoService is not null)
        {
            _incognitoService.IncognitoStateChanged -= OnIncognitoStateChanged;
        }

        _incognitoService = incognitoService;

        if (_incognitoService is not null)
        {
            _incognitoService.IncognitoStateChanged += OnIncognitoStateChanged;
        }

        RestartWatchers();
        ScheduleRefresh();
    }

    public IReadOnlyList<DesktopIconItem> GetIcons(int maxRowsPerColumn = DefaultMaxRowsPerColumn)
    {
        if (maxRowsPerColumn < 3) maxRowsPerColumn = DefaultMaxRowsPerColumn;

        lock (_syncLock)
        {
            bool incognito = IsIncognitoMode;
            var layoutMap = incognito ? _incognitoLayout : _persistedLayout;
            var entries = new List<(string FullPath, bool IsDirectory, bool IsPublic)>();

            if (incognito)
            {
                string incDesktop = _incognitoService?.IncognitoDesktopPath ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(incDesktop) && Directory.Exists(incDesktop))
                {
                    CollectDirectoryEntries(incDesktop, isPublic: false, entries);
                }
            }
            else
            {
                string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

                if (!string.IsNullOrWhiteSpace(userDesktop) && Directory.Exists(userDesktop))
                {
                    CollectDirectoryEntries(userDesktop, isPublic: false, entries);
                }

                if (!string.IsNullOrWhiteSpace(publicDesktop) &&
                    Directory.Exists(publicDesktop) &&
                    !string.Equals(userDesktop, publicDesktop, StringComparison.OrdinalIgnoreCase))
                {
                    CollectDirectoryEntries(publicDesktop, isPublic: true, entries);
                }
            }

            // Sort directories first, then alphabetical for deterministic initial placement
            entries.Sort((a, b) =>
            {
                int dirCmp = b.IsDirectory.CompareTo(a.IsDirectory);
                if (dirCmp != 0) return dirCmp;
                return StringComparer.CurrentCultureIgnoreCase.Compare(
                    Path.GetFileName(a.FullPath),
                    Path.GetFileName(b.FullPath));
            });

            var occupied = new HashSet<(int Col, int Row)>();
            var items = new List<DesktopIconItem>(entries.Count);
            var needsPlacement = new List<DesktopIconItem>();
            bool layoutDirty = false;

            foreach (var entry in entries)
            {
                string fileName = Path.GetFileName(entry.FullPath);
                string ext = entry.IsDirectory ? string.Empty : Path.GetExtension(entry.FullPath);
                string displayName = (!entry.IsDirectory && (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".url", StringComparison.OrdinalIgnoreCase)))
                    ? Path.GetFileNameWithoutExtension(fileName)
                    : fileName;

                var item = new DesktopIconItem
                {
                    Id = entry.FullPath.ToLowerInvariant(),
                    Name = displayName,
                    FileName = fileName,
                    FullPath = entry.FullPath,
                    IsDirectory = entry.IsDirectory,
                    IsPublic = entry.IsPublic,
                    Extension = ext.ToLowerInvariant(),
                    IconUrl = ResolveIconDataUrl(entry.FullPath, entry.IsDirectory, ext)
                };

                if (layoutMap.TryGetValue(entry.FullPath, out var saved) &&
                    saved.Col >= 0 && saved.Row >= 0 &&
                    occupied.Add((saved.Col, saved.Row)))
                {
                    item.Col = saved.Col;
                    item.Row = saved.Row;
                }
                else
                {
                    needsPlacement.Add(item);
                }

                items.Add(item);
            }

            // Auto-assign unoccupied cells top-to-bottom column-major
            int nextCol = 0;
            int nextRow = 0;
            foreach (var item in needsPlacement)
            {
                while (occupied.Contains((nextCol, nextRow)))
                {
                    nextRow++;
                    if (nextRow >= maxRowsPerColumn)
                    {
                        nextRow = 0;
                        nextCol++;
                    }
                }

                item.Col = nextCol;
                item.Row = nextRow;
                occupied.Add((nextCol, nextRow));
                layoutMap[item.FullPath] = new DesktopGridCoord { Col = nextCol, Row = nextRow };
                layoutDirty = true;
            }

            if (layoutDirty && !incognito)
            {
                SaveLayoutToDiskUnsafe();
            }

            return items;
        }
    }

    public void Refresh()
    {
        NotifyIconsChanged();
    }

    public bool OpenItem(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return false;
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath)) return false;

        try
        {
            var psi = new ProcessStartInfo(fullPath)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(fullPath) ?? string.Empty
            };

            var proc = Process.Start(psi);
            if (proc is not null && IsIncognitoMode)
            {
                try
                {
                    _incognitoService?.TrackLaunchedProcess(proc.Id);
                }
                catch
                {
                    // Process may have delegated to an existing host immediately
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", $"Nie udało się otworzyć elementu pulpitu '{fullPath}'.", ex);
            return false;
        }
    }

    public bool RenameItem(string fullPath, string newName)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || string.IsNullOrWhiteSpace(newName)) return false;

        string cleaned = newName.Trim();
        if (cleaned.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;

        try
        {
            string? dir = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(dir)) return false;

            bool isDir = Directory.Exists(fullPath);
            bool isFile = !isDir && File.Exists(fullPath);
            if (!isDir && !isFile) return false;

            // Preserve .lnk/.url extension if user renamed shortcut display name without extension
            if (isFile)
            {
                string oldExt = Path.GetExtension(fullPath);
                if ((oldExt.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || oldExt.Equals(".url", StringComparison.OrdinalIgnoreCase)) &&
                    !cleaned.EndsWith(oldExt, StringComparison.OrdinalIgnoreCase))
                {
                    cleaned += oldExt;
                }
            }

            string targetPath = Path.Combine(dir, cleaned);
            if (string.Equals(fullPath, targetPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (File.Exists(targetPath) || Directory.Exists(targetPath))
            {
                return false;
            }

            if (isDir)
            {
                Directory.Move(fullPath, targetPath);
            }
            else
            {
                File.Move(fullPath, targetPath);
            }

            lock (_syncLock)
            {
                var map = IsIncognitoMode ? _incognitoLayout : _persistedLayout;
                if (map.TryGetValue(fullPath, out var coord))
                {
                    map.Remove(fullPath);
                    map[targetPath] = coord;
                    if (!IsIncognitoMode) SaveLayoutToDiskUnsafe();
                }
            }

            ScheduleRefresh();
            return true;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", $"Nie udało się zmienić nazwy '{fullPath}' na '{newName}'.", ex);
            return false;
        }
    }

    public string? CreateNewFolder(int? preferredCol = null, int? preferredRow = null)
    {
        try
        {
            string targetDir = IsIncognitoMode
                ? (_incognitoService?.IncognitoDesktopPath ?? string.Empty)
                : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            if (string.IsNullOrWhiteSpace(targetDir)) return null;
            Directory.CreateDirectory(targetDir);

            string baseName = "Nowy folder";
            string folderPath = Path.Combine(targetDir, baseName);
            int counter = 2;
            while (Directory.Exists(folderPath) || File.Exists(folderPath))
            {
                folderPath = Path.Combine(targetDir, $"{baseName} ({counter})");
                counter++;
            }

            Directory.CreateDirectory(folderPath);

            if (preferredCol.HasValue && preferredRow.HasValue && preferredCol.Value >= 0 && preferredRow.Value >= 0)
            {
                lock (_syncLock)
                {
                    var map = IsIncognitoMode ? _incognitoLayout : _persistedLayout;
                    map[folderPath] = new DesktopGridCoord { Col = preferredCol.Value, Row = preferredRow.Value };
                    if (!IsIncognitoMode) SaveLayoutToDiskUnsafe();
                }
            }

            ScheduleRefresh();
            return folderPath;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", "Nie udało się utworzyć nowego folderu na pulpicie.", ex);
            return null;
        }
    }

    public bool DeleteItem(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return false;

        try
        {
            bool isDir = Directory.Exists(fullPath);
            bool isFile = !isDir && File.Exists(fullPath);
            if (!isDir && !isFile) return false;

            bool deleted;
            if (IsIncognitoMode)
            {
                // Zero-fill delete in Incognito!
                if (isDir)
                {
                    IncognitoDesktopService.ZeroFillAndDeleteDirectory(fullPath);
                    deleted = !Directory.Exists(fullPath);
                }
                else
                {
                    deleted = IncognitoDesktopService.ZeroFillAndDeleteFile(fullPath);
                }
            }
            else
            {
                // Send to Windows Recycle Bin normally
                deleted = SendToRecycleBin(fullPath);
            }

            if (deleted)
            {
                lock (_syncLock)
                {
                    var map = IsIncognitoMode ? _incognitoLayout : _persistedLayout;
                    map.Remove(fullPath);
                    if (!IsIncognitoMode) SaveLayoutToDiskUnsafe();
                }
                ScheduleRefresh();
            }

            return deleted;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", $"Nie udało się usunąć elementu pulpitu '{fullPath}'.", ex);
            return false;
        }
    }

    public int DeleteItems(IEnumerable<string> paths)
    {
        int count = 0;
        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (DeleteItem(path)) count++;
        }
        return count;
    }

    public void UpdateItemPosition(string fullPath, int col, int row)
    {
        UpdateItemPositions(new[] { (fullPath, col, row) });
    }

    public void UpdateItemPositions(IEnumerable<(string FullPath, int Col, int Row)> moves)
    {
        bool changed = false;
        lock (_syncLock)
        {
            var map = IsIncognitoMode ? _incognitoLayout : _persistedLayout;
            foreach (var (fullPath, col, row) in moves)
            {
                if (string.IsNullOrWhiteSpace(fullPath)) continue;
                int clampedCol = Math.Max(0, col);
                int clampedRow = Math.Max(0, row);
                map[fullPath] = new DesktopGridCoord { Col = clampedCol, Row = clampedRow };
                changed = true;
            }

            if (changed && !IsIncognitoMode)
            {
                SaveLayoutToDiskUnsafe();
            }
        }

        if (changed)
        {
            ScheduleRefresh();
        }
    }

    private static bool SendToRecycleBin(string fullPath)
    {
        var op = new SHFILEOPSTRUCT
        {
            hwnd = IntPtr.Zero,
            wFunc = FO_DELETE,
            pFrom = fullPath + "\0\0",
            pTo = null,
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT
        };

        int result = SHFileOperation(ref op);
        return result == 0 && !op.fAnyOperationsAborted;
    }

    private static void CollectDirectoryEntries(
        string directory,
        bool isPublic,
        List<(string FullPath, bool IsDirectory, bool IsPublic)> target)
    {
        try
        {
            foreach (var subDir in Directory.EnumerateDirectories(directory))
            {
                try
                {
                    var attrs = File.GetAttributes(subDir);
                    if ((attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    target.Add((subDir, true, isPublic));
                }
                catch
                {
                    // Skip inaccessible directories
                }
            }

            foreach (var file in Directory.EnumerateFiles(directory))
            {
                try
                {
                    string name = Path.GetFileName(file);
                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    var attrs = File.GetAttributes(file);
                    if ((attrs & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    target.Add((file, false, isPublic));
                }
                catch
                {
                    // Skip inaccessible files
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", $"Błąd podczas odczytu zawartości pulpitu '{directory}'.", ex);
        }
    }

    private string ResolveIconDataUrl(string fullPath, bool isDirectory, string ext)
    {
        if (isDirectory)
        {
            bool isEmpty = true;
            try { isEmpty = !Directory.EnumerateFileSystemEntries(fullPath).Any(); } catch { }
            string assetName = isEmpty ? "folder_empty.ico" : "folder_full.ico";
            return LoadAssetIconDataUrl(assetName) ?? LoadAssetIconDataUrl("folder.ico") ?? string.Empty;
        }

        // For executables and shortcuts (.exe, .lnk, .url), try real associated icon first for crisp app icons
        if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            string? extracted = ExtractAssociatedIconDataUrl(fullPath);
            if (!string.IsNullOrEmpty(extracted)) return extracted;
        }

        // Mapped crisp ZSA assets/icons/*.ico
        if (!string.IsNullOrWhiteSpace(ext) && ExtensionToAssetIcon.TryGetValue(ext, out var mappedIcon))
        {
            string? assetUrl = LoadAssetIconDataUrl(mappedIcon);
            if (!string.IsNullOrEmpty(assetUrl)) return assetUrl;
        }

        // Fallback to System.Drawing.Icon.ExtractAssociatedIcon
        string? associated = ExtractAssociatedIconDataUrl(fullPath);
        if (!string.IsNullOrEmpty(associated)) return associated;

        return LoadAssetIconDataUrl("file.ico") ?? LoadAssetIconDataUrl("unknown.ico") ?? string.Empty;
    }

    private string? LoadAssetIconDataUrl(string iconFileName)
    {
        string cacheKey = $"asset:{iconFileName}";
        if (_iconDataUrlCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        try
        {
            string path = Path.Combine(_assetIconsFolder, iconFileName);
            if (!File.Exists(path)) return null;

            string? pngDataUrl = ConvertIcoFileToPngDataUrl(path);
            if (!string.IsNullOrEmpty(pngDataUrl))
            {
                _iconDataUrlCache[cacheKey] = pngDataUrl;
                return pngDataUrl;
            }

            // Fallback to raw ICO data URL
            byte[] raw = File.ReadAllBytes(path);
            string icoDataUrl = $"data:image/x-icon;base64,{Convert.ToBase64String(raw)}";
            _iconDataUrlCache[cacheKey] = icoDataUrl;
            return icoDataUrl;
        }
        catch
        {
            return null;
        }
    }

    private string? ExtractAssociatedIconDataUrl(string fullPath)
    {
        string cacheKey = $"file:{fullPath}";
        if (_iconDataUrlCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        try
        {
            using var icon = Icon.ExtractAssociatedIcon(fullPath);
            if (icon is null) return null;

            using var bmp = icon.ToBitmap();
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            string dataUrl = $"data:image/png;base64,{Convert.ToBase64String(ms.ToArray())}";
            _iconDataUrlCache[cacheKey] = dataUrl;
            return dataUrl;
        }
        catch
        {
            return null;
        }
    }

    private static string? ConvertIcoFileToPngDataUrl(string icoPath)
    {
        try
        {
            using var icon = new Icon(icoPath, 48, 48);
            using var bmp = icon.ToBitmap();
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            return $"data:image/png;base64,{Convert.ToBase64String(ms.ToArray())}";
        }
        catch
        {
            return null;
        }
    }

    private void OnIncognitoStateChanged(bool active)
    {
        lock (_syncLock)
        {
            _incognitoLayout.Clear();
        }
        RestartWatchers();
        ScheduleRefresh();
    }

    private void RestartWatchers()
    {
        lock (_syncLock)
        {
            StopWatchersUnsafe();
            if (_disposed) return;

            var dirs = new List<string>();
            if (IsIncognitoMode)
            {
                string incDesktop = _incognitoService?.IncognitoDesktopPath ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(incDesktop) && Directory.Exists(incDesktop))
                {
                    dirs.Add(incDesktop);
                }
            }
            else
            {
                string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                if (!string.IsNullOrWhiteSpace(userDesktop) && Directory.Exists(userDesktop)) dirs.Add(userDesktop);
                if (!string.IsNullOrWhiteSpace(publicDesktop) && Directory.Exists(publicDesktop) &&
                    !string.Equals(userDesktop, publicDesktop, StringComparison.OrdinalIgnoreCase))
                {
                    dirs.Add(publicDesktop);
                }
            }

            foreach (var dir in dirs)
            {
                try
                {
                    var w = new FileSystemWatcher(dir)
                    {
                        IncludeSubdirectories = false,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
                    };
                    w.Created += OnDesktopFsEvent;
                    w.Deleted += OnDesktopFsEvent;
                    w.Renamed += OnDesktopFsEvent;
                    w.EnableRaisingEvents = true;
                    _watchers.Add(w);
                }
                catch (Exception ex)
                {
                    ZsaLogger.LogWarn("DesktopIcons", $"Nie udało się uruchomić FileSystemWatcher dla pulpitu '{dir}'.", ex);
                }
            }
        }
    }

    private void OnDesktopFsEvent(object sender, FileSystemEventArgs e)
    {
        ScheduleRefresh();
    }

    private void ScheduleRefresh()
    {
        if (_disposed) return;
        try
        {
            _debounceTimer.Change(180, Timeout.Infinite);
        }
        catch
        {
            // Ignore timer race on dispose
        }
    }

    private void NotifyIconsChanged()
    {
        if (_disposed) return;
        try
        {
            var icons = GetIcons();
            IconsChanged?.Invoke(icons);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", "Błąd podczas odświeżania ikon pulpitu.", ex);
        }
    }

    private void LoadLayoutFromDisk()
    {
        try
        {
            if (!File.Exists(_layoutFilePath)) return;
            string json = File.ReadAllText(_layoutFilePath);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, DesktopGridCoord>>(json, ZsaJsonOptions.Default);
            if (parsed is null) return;

            lock (_syncLock)
            {
                _persistedLayout.Clear();
                foreach (var kv in parsed)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value is not null)
                    {
                        _persistedLayout[kv.Key] = kv.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", "Nie udało się wczytać układu ikon pulpitu (desktop_layout.json).", ex);
        }
    }

    private void SaveLayoutToDiskUnsafe()
    {
        try
        {
            string? dir = Path.GetDirectoryName(_layoutFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(_persistedLayout, ZsaJsonOptions.Default);
            File.WriteAllText(_layoutFilePath, json);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopIcons", "Nie udało się zapisać układu ikon pulpitu (desktop_layout.json).", ex);
        }
    }

    private void StopWatchersUnsafe()
    {
        foreach (var w in _watchers)
        {
            try
            {
                w.EnableRaisingEvents = false;
                w.Created -= OnDesktopFsEvent;
                w.Deleted -= OnDesktopFsEvent;
                w.Renamed -= OnDesktopFsEvent;
                w.Dispose();
            }
            catch
            {
                // Ignore dispose errors
            }
        }
        _watchers.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_incognitoService is not null)
        {
            _incognitoService.IncognitoStateChanged -= OnIncognitoStateChanged;
        }

        _debounceTimer.Dispose();
        lock (_syncLock)
        {
            StopWatchersUnsafe();
        }
    }
}
