using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using ZsaOs.Core.Models;
using ZsaOs.Zet.Services;

namespace ZsaOs.Zet;

public partial class MainWindow : Window
{
    private const string VirtualHostName = "zsend.local";

    private readonly ZSendSubscriptionService _subscription = new();
    private readonly ZSendTransferService _transfer = new();
    private readonly LanTurboServer _lanTurbo = new();
    private CancellationTokenSource? _activeTransferCts;
    private bool _webViewReady;

    public MainWindow()
    {
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);
        _lanTurbo.StatusChanged += status => PushToWeb("lan_status", status);
        Loaded += async (_, _) => await InitWebViewAsync();
        Closing += OnWindowClosing;
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            var userDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZET",
                "WebView2");
            Directory.CreateDirectory(userDataDir);

            var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
            await WebView.EnsureCoreWebView2Async(env);

            var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (!Directory.Exists(wwwroot))
            {
                throw new DirectoryNotFoundException($"Brak katalogu interfejsu: {wwwroot}");
            }

            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                wwwroot,
                CoreWebView2HostResourceAccessKind.Deny);

            WebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.IsZoomControlEnabled = false;

            WebView.CoreWebView2.NavigationStarting += (_, navigation) =>
                navigation.Cancel = !IsAppPage(navigation.Uri);
            WebView.CoreWebView2.NewWindowRequested += (_, window) => window.Handled = true;
            WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
            WebView.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess)
                {
                    _webViewReady = true;
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Collapsed;
                    PushInitState();
                }
            };

            WebView.CoreWebView2.Navigate($"https://{VirtualHostName}/index.html");
        }
        catch (Exception ex)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            ErrorOverlay.Visibility = Visibility.Visible;
            TxtErrorDetails.Text = $"Zainstaluj Microsoft Edge WebView2 Runtime.\nSzczegóły: {ex.Message}";
        }
    }

    private static bool IsAppPage(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.Host == VirtualHostName && uri.IsDefaultPort && uri.AbsolutePath == "/index.html";

    private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            if (!IsAppPage(e.Source)) return;
            var raw = e.WebMessageAsJson;
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp) || typeProp.ValueKind != JsonValueKind.String)
            {
                return;
            }

            var type = typeProp.GetString() ?? string.Empty;
            if (type == "files_dropped")
            {
                if (e.AdditionalObjects is { } dropped)
                    PushSelectedFiles(dropped.OfType<CoreWebView2File>().Select(file => file.Path));
                return;
            }

            var payload = root.TryGetProperty("payload", out var p) ? p.Clone() : default;

            _ = HandleWebMessageAsync(type, payload);
        }
        catch
        {
            // Ignore malformed bridge messages
        }
    }

    private async Task HandleWebMessageAsync(string type, JsonElement payload)
    {
        try
        {
            switch (type)
            {
                case "get_init_state":
                    PushInitState();
                    break;

                case "pick_files":
                    PickFilesAndPush();
                    break;

                case "send_files":
                    await HandleSendFilesAsync(payload);
                    break;

                case "start_lan_turbo":
                    await HandleStartLanTurboAsync(payload);
                    break;

                case "stop_lan_turbo":
                    _lanTurbo.Stop();
                    break;

                case "fetch_code_info":
                    await HandleFetchCodeInfoAsync(payload);
                    break;

                case "download_code":
                    await HandleDownloadCodeAsync(payload);
                    break;

                case "decrypt_and_save":
                    await HandleDecryptAndSaveAsync(payload);
                    break;

                case "cancel_transfer":
                    _activeTransferCts?.Cancel();
                    break;

                case "pick_download_folder":
                    PickDownloadFolder();
                    break;

                case "open_folder":
                    var folderItem = GetString(payload, "path");
                    if (IsReceivedFile(folderItem)) OpenFolderInExplorer(folderItem);
                    break;

                case "open_file":
                    var downloadedFile = GetString(payload, "path");
                    if (IsReceivedFile(downloadedFile))
                    {
                        if (Path.GetExtension(downloadedFile).ToLowerInvariant() is ".txt" or ".pdf" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".wav" or ".mp3" or ".mp4")
                            OpenPathWithShell(downloadedFile);
                        else
                            OpenFolderInExplorer(downloadedFile);
                    }
                    break;

                case "open_url":
                    if (Uri.TryCreate(GetString(payload, "url"), UriKind.Absolute, out var checkout) &&
                        checkout.Scheme == Uri.UriSchemeHttps && checkout.Host == "buy.stripe.com")
                        OpenStripeCheckoutWindow(checkout.AbsoluteUri);
                    break;

                case "copy_text":
                    var text = GetString(payload, "text");
                    if (!string.IsNullOrEmpty(text))
                    {
                        Dispatcher.Invoke(() => Clipboard.SetText(text));
                    }
                    break;

                case "activate_license":
                    var key = GetString(payload, "key");
                    var res = _subscription.ActivateKey(key);
                    PushToWeb("license_result", res);
                    PushInitState();
                    break;

                case "delete_history":
                    _subscription.DeleteHistoryItem(GetString(payload, "id"));
                    PushToWeb("history_updated", _subscription.GetHistory());
                    break;

                case "clear_history":
                    _subscription.ClearHistory();
                    PushToWeb("history_updated", _subscription.GetHistory());
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            PushToWeb("transfer_error", new { message = "Transfer został anulowany." });
        }
        catch (Exception ex)
        {
            PushToWeb("transfer_error", new { message = ex.Message });
        }
    }

    private void PickFilesAndPush()
    {
        Dispatcher.Invoke(() =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "Wybierz pliki do wysłania — ZET",
                Multiselect = true,
                Filter = "Wszystkie pliki (*.*)|*.*"
            };

            if (dlg.ShowDialog(this) == true && dlg.FileNames.Length > 0)
            {
                PushSelectedFiles(dlg.FileNames);
            }
        });
    }

    private void PickDownloadFolder()
    {
        Dispatcher.Invoke(() =>
        {
            var dlg = new OpenFolderDialog
            {
                Title = "Wybierz folder docelowy dla pobieranych plików"
            };
            var current = _subscription.GetStatus().DownloadFolder;
            if (Directory.Exists(current))
            {
                dlg.InitialDirectory = current;
            }

            if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
            {
                _subscription.SetDownloadFolder(dlg.FolderName);
                PushInitState();
            }
        });
    }

    private async Task HandleSendFilesAsync(JsonElement payload)
    {
        var paths = GetStringArray(payload, "paths");
        var password = GetString(payload, "password");
        var sub = _subscription.GetStatus();

        _activeTransferCts?.Cancel();
        _activeTransferCts = new CancellationTokenSource();
        var ct = _activeTransferCts.Token;

        var result = await _transfer.SendFilesAsync(
            paths,
            sub,
            string.IsNullOrWhiteSpace(password) ? null : password,
            progress => PushToWeb("transfer_progress", progress),
            ct);

        if (result.Ok)
        {
            _subscription.AddHistory(new TransferHistoryItem
            {
                Direction = "send",
                Code = result.Code,
                FileName = result.FileName,
                SizeBytes = result.SizeBytes,
                Encrypted = result.Encrypted,
                IsProTransfer = sub.HasPro,
                ShareUrl = result.ShareUrl,
                SourcePaths = paths.Where(File.Exists).ToList(),
                CreatedAtUtc = DateTimeOffset.UtcNow,
                ExpiresAtUtc = DateTimeOffset.TryParse(result.ExpiresAtUtc, out var exp) ? exp : null
            });
            PushToWeb("history_updated", _subscription.GetHistory());
        }

        PushToWeb("send_result", result);
    }

    private async Task HandleStartLanTurboAsync(JsonElement payload)
    {
        var sub = _subscription.GetStatus();
        if (!sub.HasPro)
        {
            PushToWeb("transfer_error", new { message = "Tryb LAN Turbo Direct wymaga ZET PRO lub ZSA ULTRA All-in-One!" });
            return;
        }

        var paths = GetStringArray(payload, "paths");
        var password = GetString(payload, "password");
        if (paths.Count == 0)
        {
            PushToWeb("transfer_error", new { message = "Najpierw wybierz co najmniej jeden plik dla LAN Turbo." });
            return;
        }

        var (filePath, displayName, isTemp) = await _transfer.PrepareLanTurboPayloadAsync(
            paths,
            string.IsNullOrWhiteSpace(password) ? null : password,
            CancellationToken.None);

        var status = _lanTurbo.Start(filePath, displayName, !string.IsNullOrWhiteSpace(password), deleteFileOnStop: isTemp);

        _subscription.AddHistory(new TransferHistoryItem
        {
            Direction = "lan",
            Code = "LAN",
            FileName = displayName,
            SizeBytes = status.SizeBytes,
            Encrypted = status.IsEncrypted,
            IsProTransfer = true,
            ShareUrl = status.Url,
            SourcePaths = paths.Where(File.Exists).ToList(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        PushToWeb("lan_status", status);
        PushToWeb("history_updated", _subscription.GetHistory());
    }

    private async Task HandleFetchCodeInfoAsync(JsonElement payload)
    {
        var code = GetString(payload, "code");
        var sub = _subscription.GetStatus();
        var info = await _transfer.FetchInfoAsync(sub.ServerUrl, code, CancellationToken.None);
        PushToWeb("code_info", info);
    }

    private async Task HandleDownloadCodeAsync(JsonElement payload)
    {
        var code = GetString(payload, "code");
        var sub = _subscription.GetStatus();
        var info = await _transfer.FetchInfoAsync(sub.ServerUrl, code, CancellationToken.None);
        if (!info.Ok)
        {
            PushToWeb("download_result", new DownloadResult(false, false, null, "", "", 0, info.Error ?? "Nieprawidłowy kod."));
            return;
        }

        _activeTransferCts?.Cancel();
        _activeTransferCts = new CancellationTokenSource();
        var ct = _activeTransferCts.Token;

        var result = await _transfer.DownloadAsync(
            sub.ServerUrl,
            info,
            sub.DownloadFolder,
            sub.HasPro,
            progress => PushToWeb("transfer_progress", progress),
            ct);

        if (result.Ok && !result.RequiresDecryption)
        {
            _subscription.AddHistory(new TransferHistoryItem
            {
                Direction = "receive",
                Code = info.Code,
                FileName = result.FileName,
                SizeBytes = result.SizeBytes,
                Encrypted = false,
                IsProTransfer = sub.HasPro,
                SavedPath = result.SavedPath,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            PushToWeb("history_updated", _subscription.GetHistory());
        }

        PushToWeb("download_result", result);
    }

    private async Task HandleDecryptAndSaveAsync(JsonElement payload)
    {
        var pendingId = GetString(payload, "pendingId");
        var password = GetString(payload, "password");
        var code = GetString(payload, "code");
        var sub = _subscription.GetStatus();

        var result = await _transfer.DecryptAndSavePendingAsync(pendingId, password, CancellationToken.None);
        if (result.Ok)
        {
            _subscription.AddHistory(new TransferHistoryItem
            {
                Direction = "receive",
                Code = code,
                FileName = result.FileName,
                SizeBytes = result.SizeBytes,
                Encrypted = true,
                IsProTransfer = sub.HasPro,
                SavedPath = result.SavedPath,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            PushToWeb("history_updated", _subscription.GetHistory());
        }

        PushToWeb("decrypt_result", result);
    }

    private void PushInitState()
    {
        var status = _subscription.GetStatus();
        PushToWeb("init_state", new
        {
            subscription = status,
            history = _subscription.GetHistory(),
            lanStatus = _lanTurbo.GetStatus()
        });
    }

    private void PushSelectedFiles(IEnumerable<string> paths)
    {
        var files = new List<object>();
        foreach (var path in paths)
        {
            if (File.Exists(path))
            {
                var fi = new FileInfo(path);
                files.Add(new
                {
                    path = fi.FullName,
                    name = fi.Name,
                    sizeBytes = fi.Length
                });
            }
        }

        if (files.Count > 0)
        {
            PushToWeb("files_picked", new { files });
        }
    }

    private void PushToWeb(string type, object payload)
    {
        if (!_webViewReady)
        {
            return;
        }

        var json = JsonSerializer.Serialize(new { type, payload }, ZsaJsonOptions.Default);
        Dispatcher.InvokeAsync(() =>
        {
            try
            {
                WebView.CoreWebView2?.PostWebMessageAsJson(json);
            }
            catch
            {
                // Ignore if window is closing
            }
        });
    }


    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] dropped &&
            dropped.Length > 0)
        {
            PushSelectedFiles(dropped);
            e.Handled = true;
        }
    }

    private bool IsReceivedFile(string path) => File.Exists(path) && _subscription.GetHistory().Any(
        item => item.Direction == "receive" && string.Equals(item.SavedPath, path, StringComparison.OrdinalIgnoreCase));

    private static void OpenFolderInExplorer(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        try
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            else if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }
        }
        catch { }
    }

    private void OpenStripeCheckoutWindow(string checkoutUrl)
    {
        Dispatcher.InvokeAsync(() =>
        {
            var checkoutWindow = new StripeCheckoutWindow(checkoutUrl)
            {
                Owner = this
            };
            checkoutWindow.ShowDialog();
            PushInitState();
        });
    }

    private static void OpenPathWithShell(string pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl))
        {
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(pathOrUrl) { UseShellExecute = true });
        }
        catch { }
    }

    private static string GetString(JsonElement el, string prop)
    {
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(prop, out var v) &&
            v.ValueKind == JsonValueKind.String)
        {
            return v.GetString() ?? string.Empty;
        }
        return string.Empty;
    }

    private static List<string> GetStringArray(JsonElement el, string prop)
    {
        var list = new List<string>();
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(prop, out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                {
                    list.Add(item.GetString()!);
                }
            }
        }
        return list;
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _activeTransferCts?.Cancel();
        _lanTurbo.Dispose();
        _transfer.Dispose();
    }
}
