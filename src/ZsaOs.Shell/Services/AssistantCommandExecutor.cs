using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record CommandExecutionSummary(
    string SummaryText,
    string SuggestedMood,
    bool AnyBlocked);

public sealed class AssistantCommandExecutor : IDisposable
{
    private static readonly HashSet<string> ZsaTabs = new(StringComparer.OrdinalIgnoreCase)
    {
        "market", "trolling", "explorer", "taskmgr", "browser",
        "games", "legitymacja", "plan", "terminarz", "librus", "dziennik",
        "quest", "wymowki", "fiszki", "kalkulator", "codepad", "ruletka", "radio", "terminal",
        "ustawienia", "exam", "contract_preview", "tv"
    };

    private readonly EconomyService _economy;
    private readonly Action<string> _openApp;
    private readonly Action _toggleSound;
    private readonly Action<string> _playSound;
    private readonly Action<string, string, string> _recordNotification;
    private readonly Action<string, string> _mascotSay;
    private readonly Action<string?> _onTimerBadgeChanged;

    private DispatcherTimer? _activeTimer;
    private DateTimeOffset _timerEndsAt;
    private string _timerLabel = string.Empty;
    private bool _disposed;

    public AssistantCommandExecutor(
        EconomyService economy,
        Action<string> openApp,
        Action toggleSound,
        Action<string> playSound,
        Action<string, string, string> recordNotification,
        Action<string, string> mascotSay,
        Action<string?> onTimerBadgeChanged)
    {
        _economy = economy;
        _openApp = openApp;
        _toggleSound = toggleSound;
        _playSound = playSound;
        _recordNotification = recordNotification;
        _mascotSay = mascotSay;
        _onTimerBadgeChanged = onTimerBadgeChanged;
    }

    public async Task<CommandExecutionSummary> ExecuteActionsAsync(
        IReadOnlyList<AiAction> actions,
        Action<string, bool> reportStep,
        CancellationToken ct = default)
    {
        if (actions is null || actions.Count == 0)
        {
            return new CommandExecutionSummary(string.Empty, "happy", AnyBlocked: false);
        }

        var notes = new List<string>();
        bool anyBlocked = false;
        string mood = "happy";

        foreach (var action in actions)
        {
            ct.ThrowIfCancellationRequested();
            var type = (action.Type ?? string.Empty).Trim().ToLowerInvariant();
            var arg = (action.Arg ?? string.Empty).Trim();

            switch (type)
            {
                case "open_app":
                {
                    var (ok, msg, blocked) = await ExecuteOpenAppAsync(arg, reportStep).ConfigureAwait(false);
                    if (blocked)
                    {
                        anyBlocked = true;
                        mood = "shocked";
                    }
                    else if (!ok)
                    {
                        mood = "normal";
                    }
                    if (!string.IsNullOrWhiteSpace(msg)) notes.Add(msg);
                    break;
                }

                case "create_folder":
                {
                    var msg = await ExecuteCreateFolderAsync(arg, reportStep).ConfigureAwait(false);
                    notes.Add(msg);
                    break;
                }

                case "create_note":
                {
                    var msg = await ExecuteCreateNoteAsync(arg, reportStep).ConfigureAwait(false);
                    notes.Add(msg);
                    break;
                }

                case "open_folder":
                {
                    var msg = await ExecuteOpenFolderAsync(arg, reportStep).ConfigureAwait(false);
                    notes.Add(msg);
                    break;
                }

                case "web_search":
                {
                    var (msg, blocked) = await ExecuteWebSearchAsync(arg, reportStep).ConfigureAwait(false);
                    if (blocked)
                    {
                        anyBlocked = true;
                        mood = "shocked";
                    }
                    notes.Add(msg);
                    break;
                }

                case "open_url":
                {
                    var (msg, blocked) = await ExecuteOpenUrlAsync(arg, reportStep).ConfigureAwait(false);
                    if (blocked)
                    {
                        anyBlocked = true;
                        mood = "shocked";
                    }
                    notes.Add(msg);
                    break;
                }

                case "screenshot":
                {
                    var msg = await ExecuteScreenshotAsync(reportStep).ConfigureAwait(false);
                    notes.Add(msg);
                    break;
                }

                case "system_info":
                {
                    var msg = await ExecuteSystemInfoAsync(reportStep).ConfigureAwait(false);
                    notes.Add(msg);
                    break;
                }

                case "set_timer":
                {
                    var msg = ExecuteSetTimer(arg, reportStep);
                    notes.Add(msg);
                    break;
                }

                case "lesson_now":
                {
                    var (msg, isRoom603) = ExecuteLessonNow(reportStep);
                    if (isRoom603) mood = "shocked";
                    notes.Add(msg);
                    break;
                }

                case "toggle_sound":
                {
                    reportStep("Przełączam dźwięki systemowe ZSA OS...", false);
                    await RunOnUiAsync(_toggleSound).ConfigureAwait(false);
                    bool enabledNow = _economy.GetSnapshot().Settings.SoundEnabled;
                    var text = enabledNow ? "Dźwięki ZSA OS zostały włączone." : "Dźwięki ZSA OS zostały wyciszone.";
                    reportStep(text, true);
                    notes.Add(text);
                    break;
                }

                case "minimize_all":
                {
                    var msg = await ExecuteMinimizeAllAsync(reportStep).ConfigureAwait(false);
                    notes.Add(msg);
                    break;
                }

                case "lock_exam":
                {
                    reportStep("Uruchamiam bramkę egzaminacyjną INF.03...", false);
                    await RunOnUiAsync(() => _openApp("lock_exam")).ConfigureAwait(false);
                    reportStep("Bramka INF.03 uruchomiona.", true);
                    notes.Add("Otwarto ekran blokady egzaminacyjnej INF.03.");
                    mood = "shocked";
                    break;
                }
            }
        }

        return new CommandExecutionSummary(string.Join("\n", notes.Where(n => !string.IsNullOrWhiteSpace(n))), mood, anyBlocked);
    }

    private async Task<(bool Ok, string Message, bool Blocked)> ExecuteOpenAppAsync(string rawArg, Action<string, bool> reportStep)
    {
        var key = (rawArg ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(key))
        {
            return (false, "Nie wskazano nazwy aplikacji do uruchomienia.", false);
        }

        if (ZsaTabs.Contains(key))
        {
            reportStep($"Otwieram moduł ZSA OS: {key}...", false);
            await RunOnUiAsync(() => _openApp(key)).ConfigureAwait(false);
            _playSound("coin");
            reportStep($"Otwarto moduł ZSA OS ({key}).", true);
            return (true, string.Empty, false);
        }

        string? exe = key switch
        {
            "notepad" or "notatnik" => "notepad.exe",
            "calc" or "kalkulator_win" => "calc.exe",
            "explorer" or "eksplorator" => "explorer.exe",
            "cmd" or "wiersz" => "cmd.exe",
            "mspaint" or "paint" => "mspaint.exe",
            "taskmgr" or "menedzer" => "taskmgr.exe",
            "browser" or "przegladarka" => "https://www.google.pl",
            _ => null
        };

        if (exe is null)
        {
            var safeArg = rawArg ?? string.Empty;
            var blocked = CheckGuardianBlock(safeArg);
            if (blocked is not null)
            {
                _playSound("fail");
                reportStep($"Zablokowano przez ZSA Guardian ({blocked.TargetName}).", true);
                return (false, "Ej! W sali 603 Mister E. patrzy! Najpierw zdobądź Przepustkę w Kweście Odkupienia, zanim spróbujesz to otworzyć!", true);
            }

            reportStep($"Nieznana aplikacja: {safeArg}", true);
            return (false, $"Nie rozpoznaję bezpiecznej aplikacji „{safeArg}”. Obsługuję m.in. Notatnik, Kalkulator, Paint, Eksplorator, CMD, Menedżer zadań oraz wszystkie aplikacje ZSA OS.", false);
        }

        reportStep($"Uruchamiam {exe}...", false);
        try
        {
            await Task.Run(() =>
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }).ConfigureAwait(false);
            _playSound("coin");
            reportStep($"Uruchomiono {exe}.", true);
            return (true, string.Empty, false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AssistantExecutor", $"Nie udało się uruchomić '{exe}'.", ex);
            reportStep($"Błąd uruchamiania {exe}.", true);
            return (false, $"Nie udało się uruchomić {exe}: {ex.Message}", false);
        }
    }

    private async Task<string> ExecuteCreateFolderAsync(string rawName, Action<string, bool> reportStep)
    {
        reportStep("Weryfikuję nazwę nowego folderu...", false);
        var sanitized = SanitizeFileName(rawName, fallback: $"ZSA_Folder_{DateTime.Now:HHmmss}");

        try
        {
            var desktop = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            var target = Path.GetFullPath(Path.Combine(desktop, sanitized));

            if (!target.StartsWith(desktop, StringComparison.OrdinalIgnoreCase))
            {
                reportStep("Odrzucono niebezpieczną ścieżkę folderu.", true);
                return "Nie mogę tworzyć folderów poza Pulpitem (ochrona ścieżki ZSA OS).";
            }

            await Task.Run(() => Directory.CreateDirectory(target)).ConfigureAwait(false);
            _playSound("pass");
            reportStep($"Utworzono folder Pulpit\\{sanitized}.", true);
            return $"Gotowe! Folder „{sanitized}” czeka na Pulpicie.";
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AssistantExecutor", "Błąd tworzenia folderu.", ex);
            reportStep("Nie udało się utworzyć folderu.", true);
            return $"Nie udało się utworzyć folderu: {ex.Message}";
        }
    }

    private async Task<string> ExecuteCreateNoteAsync(string content, Action<string, bool> reportStep)
    {
        reportStep("Tworzę notatkę tekstową na Pulpicie...", false);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var fileName = $"ZSA_Notatka_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
        var fullPath = Path.Combine(desktop, fileName);

        var classLabel = _economy.GetSnapshot().Librus.ClassName;
        var classLine = string.IsNullOrWhiteSpace(classLabel) ? "AT MANS w Łomży" : $"Klasa: {classLabel} • AT MANS w Łomży";

        var body = string.IsNullOrWhiteSpace(content)
            ? "Notatka utworzona przez Pana ZSA (ZSA OS 9.0.1 — AT MANS Łomża)."
            : content.Trim();

        var fileContent = $"ZSA OS 9.0.1 • Notatka Pana ZSA ({DateTime.Now:dd.MM.yyyy HH:mm:ss}){Environment.NewLine}" +
                          $"{classLine}{Environment.NewLine}" +
                          $"--------------------------------------------------{Environment.NewLine}" +
                          body + Environment.NewLine;

        try
        {
            await File.WriteAllTextAsync(fullPath, fileContent, Encoding.UTF8).ConfigureAwait(false);
            reportStep($"Zapisano {fileName}, otwieram Notatnik...", false);

            await Task.Run(() =>
            {
                Process.Start(new ProcessStartInfo("notepad.exe", $"\"{fullPath}\"") { UseShellExecute = true });
            }).ConfigureAwait(false);

            _playSound("pass");
            reportStep($"Otwarto {fileName} w Notatniku.", true);
            return $"Zapisano notatkę na Pulpicie jako „{fileName}” i otwarto ją w Notatniku!";
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AssistantExecutor", "Błąd tworzenia notatki.", ex);
            reportStep("Błąd zapisu notatki.", true);
            return $"Nie udało się zapisać notatki: {ex.Message}";
        }
    }

    private async Task<string> ExecuteOpenFolderAsync(string rawFolder, Action<string, bool> reportStep)
    {
        var key = (rawFolder ?? "desktop").Trim().ToLowerInvariant();
        string path = key switch
        {
            "downloads" or "pobrane" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            "documents" or "dokumenty" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "pictures" or "obrazy" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            _ => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        reportStep($"Otwieram folder {Path.GetFileName(path)}...", false);
        try
        {
            if (!Directory.Exists(path))
            {
                path = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }

            await Task.Run(() =>
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }).ConfigureAwait(false);

            _playSound("coin");
            reportStep($"Otwarto folder: {path}", true);
            return $"Otworzono folder: {path}";
        }
        catch (Exception ex)
        {
            reportStep("Błąd otwierania folderu.", true);
            return $"Nie udało się otworzyć folderu: {ex.Message}";
        }
    }

    private async Task<(string Message, bool Blocked)> ExecuteWebSearchAsync(string rawQuery, Action<string, bool> reportStep)
    {
        var query = (rawQuery ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(query))
        {
            return ("Podaj hasło do wyszukania w sieci.", false);
        }

        reportStep("Weryfikuję zapytanie w ZSA Guardian 9.0.1...", false);
        var blocked = CheckGuardianBlock(query);
        if (blocked is not null)
        {
            _playSound("fail");
            reportStep($"Zablokowano przez Guardian ({blocked.ViolationType}: {blocked.TargetName}).", true);
            return ($"Ej! W sali 603 Mister E. patrzy! Hasło „{blocked.TargetName}” jest objęte blokadą ZSA Guardian. Najpierw zdobądź Przepustkę w Kweście!", true);
        }

        string url;
        if (query.StartsWith("youtube:", StringComparison.OrdinalIgnoreCase))
        {
            var ytQuery = query["youtube:".Length..].Trim();
            url = $"https://www.youtube.com/results?search_query={Uri.EscapeDataString(ytQuery)}";
        }
        else
        {
            url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
        }

        reportStep("Otwieram wyniki w bezpiecznej przeglądarce...", false);
        try
        {
            await Task.Run(() => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })).ConfigureAwait(false);
            _playSound("coin");
            reportStep("Otwarto wyszukiwanie w przeglądarce.", true);
            return ($"Otwarto wyszukiwanie dla: „{query}”.", false);
        }
        catch (Exception ex)
        {
            reportStep("Błąd otwierania przeglądarki.", true);
            return ($"Nie udało się uruchomić przeglądarki: {ex.Message}", false);
        }
    }

    private async Task<(string Message, bool Blocked)> ExecuteOpenUrlAsync(string rawUrl, Action<string, bool> reportStep)
    {
        var text = (rawUrl ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(text))
        {
            return ("Nie podano adresu strony.", false);
        }

        reportStep("Sprawdzam adres w ZSA Guardian 9.0.1...", false);
        var blocked = CheckGuardianBlock(text);
        if (blocked is not null)
        {
            _playSound("fail");
            reportStep($"Odmowa Guardian ({blocked.ViolationType}: {blocked.TargetName}).", true);
            return ($"Ej! W sali 603 Mister E. patrzy! Strona pasuje do blokady „{blocked.TargetName}”. Najpierw zdobądź Przepustkę w Kweście!", true);
        }

        if (!text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !text.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            reportStep("Nieprawidłowy protokół adresu URL.", true);
            return ("Ze względów bezpieczeństwa otwieram wyłącznie adresy HTTP/HTTPS.", false);
        }

        reportStep($"Otwieram {uri.Host}...", false);
        try
        {
            await Task.Run(() => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })).ConfigureAwait(false);
            _playSound("coin");
            reportStep($"Otwarto {uri.Host}.", true);
            return ($"Otwarto bezpieczny adres: {uri.AbsoluteUri}", false);
        }
        catch (Exception ex)
        {
            reportStep("Nie udało się otworzyć adresu.", true);
            return ($"Nie udało się otworzyć strony: {ex.Message}", false);
        }
    }

    private async Task<string> ExecuteScreenshotAsync(Action<string, bool> reportStep)
    {
        reportStep("Przechwytuję obraz ekranu (Win32 GDI BitBlt)...", false);

        var fileName = $"ZSA_Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        var fullPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), fileName);

        try
        {
            await Task.Run(() =>
            {
                int width = ShellWin32.GetSystemMetrics(ShellWin32.SM_CXSCREEN);
                int height = ShellWin32.GetSystemMetrics(ShellWin32.SM_CYSCREEN);
                if (width <= 0 || height <= 0)
                {
                    throw new InvalidOperationException("Nieprawidłowa rozdzielczość ekranu.");
                }

                IntPtr screenDc = IntPtr.Zero;
                IntPtr memDc = IntPtr.Zero;
                IntPtr hBitmap = IntPtr.Zero;
                IntPtr oldObj = IntPtr.Zero;

                try
                {
                    screenDc = ShellWin32.GetDC(IntPtr.Zero);
                    memDc = ShellWin32.CreateCompatibleDC(screenDc);
                    hBitmap = ShellWin32.CreateCompatibleBitmap(screenDc, width, height);
                    oldObj = ShellWin32.SelectObject(memDc, hBitmap);

                    if (!ShellWin32.BitBlt(memDc, 0, 0, width, height, screenDc, 0, 0, ShellWin32.SRCCOPY))
                    {
                        throw new InvalidOperationException("Operacja BitBlt nie powiodła się.");
                    }

                    var bmpSource = Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bmpSource.Freeze();

                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bmpSource));

                    using var fs = File.Create(fullPath);
                    encoder.Save(fs);
                }
                finally
                {
                    if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero) ShellWin32.SelectObject(memDc, oldObj);
                    if (hBitmap != IntPtr.Zero) ShellWin32.DeleteObject(hBitmap);
                    if (memDc != IntPtr.Zero) ShellWin32.DeleteDC(memDc);
                    if (screenDc != IntPtr.Zero) ShellWin32.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }).ConfigureAwait(false);

            _playSound("pass");
            reportStep($"Zapisano zrzut: {fileName}", true);
            _recordNotification("PAN ZSA", "Zapisano zrzut ekranu", $"Plik {fileName} został zapisany na Pulpicie.");
            return $"Zrzut ekranu zapisany na Pulpicie jako „{fileName}”!";
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AssistantExecutor", "Błąd zrzutu ekranu.", ex);
            reportStep("Nie udało się wykonać zrzutu ekranu.", true);
            return $"Nie udało się wykonać zrzutu ekranu: {ex.Message}";
        }
    }

    private async Task<string> ExecuteSystemInfoAsync(Action<string, bool> reportStep)
    {
        reportStep("Odczytuję pamięć RAM, CPU, dysk C: i baterię...", false);

        var info = await Task.Run(() =>
        {
            var sb = new StringBuilder();
            sb.AppendLine("Raport diagnostyczny stanowiska:");

            var mem = new ShellWin32.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<ShellWin32.MEMORYSTATUSEX>() };
            if (ShellWin32.GlobalMemoryStatusEx(ref mem))
            {
                double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                sb.AppendLine($"- RAM: {usedGb:F1} / {totalGb:F1} GB ({mem.dwMemoryLoad}% użycia)");
            }

            sb.AppendLine($"- Procesor: {Environment.ProcessorCount} wątków logicznych");

            try
            {
                var drive = new DriveInfo("C");
                if (drive.IsReady)
                {
                    double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    double totalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    sb.AppendLine($"- Dysk C:\\: {freeGb:F1} GB wolne z {totalGb:F1} GB");
                }
            }
            catch
            {
                // Ignore inaccessible drive
            }

            if (ShellWin32.GetSystemPowerStatus(out var pwr))
            {
                if (pwr.BatteryFlag == 128 || pwr.BatteryLifePercent == 255)
                {
                    sb.Append("- Zasilanie: Komputer stacjonarny (sieciowe AC)");
                }
                else
                {
                    string acState = pwr.ACLineStatus == 1 ? "ładowanie / zasilacz AC" : "praca na baterii";
                    sb.Append($"- Bateria: {pwr.BatteryLifePercent}% ({acState})");
                }
            }

            return sb.ToString();
        }).ConfigureAwait(false);

        _playSound("coin");
        reportStep("Diagnostyka PC zakończona.", true);
        return info;
    }

    private string ExecuteSetTimer(string rawArg, Action<string, bool> reportStep)
    {
        reportStep("Konfiguruję minutnik Pana ZSA...", false);
        int seconds = ParseDurationSeconds(rawArg);
        seconds = Math.Clamp(seconds, 5, 180 * 60);

        string friendly = seconds >= 60 && seconds % 60 == 0
            ? $"{seconds / 60} min"
            : seconds >= 60
                ? $"{seconds / 60}m {seconds % 60}s"
                : $"{seconds} s";

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (_disposed) return;

            _activeTimer?.Stop();
            _timerEndsAt = DateTimeOffset.Now.AddSeconds(seconds);
            _timerLabel = friendly;

            _activeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _activeTimer.Tick += (_, _) =>
            {
                if (_disposed)
                {
                    _activeTimer?.Stop();
                    return;
                }

                var left = _timerEndsAt - DateTimeOffset.Now;
                if (left <= TimeSpan.Zero)
                {
                    _activeTimer?.Stop();
                    _activeTimer = null;
                    _onTimerBadgeChanged(null);
                    _playSound("bell");
                    _recordNotification("MINUTNIK", "Czas minął!", $"Minutnik Pana ZSA ({_timerLabel}) zakończył odliczanie.");
                    _mascotSay($"Dzyń! Minutnik ({_timerLabel}) właśnie się zakończył!", "happy");
                    return;
                }

                int totalLeft = (int)Math.Ceiling(left.TotalSeconds);
                int m = totalLeft / 60;
                int s = totalLeft % 60;
                _onTimerBadgeChanged($"{m:D2}:{s:D2}");
            };
            _activeTimer.Start();

            int initM = seconds / 60;
            int initS = seconds % 60;
            _onTimerBadgeChanged($"{initM:D2}:{initS:D2}");
        });

        _playSound("coin");
        reportStep($"Uruchomiono minutnik: {friendly}.", true);
        return $"Minutnik ustawiony na {friendly}. Widzisz odliczanie na mojej odznace!";
    }

    private (string Message, bool IsRoom603) ExecuteLessonNow(Action<string, bool> reportStep)
    {
        reportStep("Odczytuję podpięty plan lekcji...", false);
        var snapshot = _economy.GetSnapshot();
        var status = snapshot.LiveSchedule;
        var sb = new StringBuilder();

        if (status.State == "unlinked")
        {
            sb.Append("Klasa nie jest jeszcze przypisana — otwórz Librus Synergia lub Plan Lekcji w ZSA Hub, aby podpiąć swój plan i Terminarz!");
        }
        else if (status.State == "lesson" && status.CurrentLesson is not null)
        {
            int mins = Math.Max(1, (int)Math.Ceiling(status.RemainingSeconds / 60.0));
            sb.Append($"Teraz trwa {status.CurrentLesson.LessonNumber}. lekcja: {status.CurrentLesson.Subject} ({status.CurrentLesson.Room}, {status.CurrentLesson.StartTime}-{status.CurrentLesson.EndTime}). Do dzwonka pozostało {mins} min.");
            if (status.NextLesson is not null)
            {
                sb.Append($" Następna: {status.NextLesson.Subject} ({status.NextLesson.Room}) o {status.NextLesson.StartTime}.");
            }
            if (status.IsRoom603Alert)
            {
                sb.Append(" UWAGA: Aktywny alert sali 603 (Mister E.) — zachowaj absolutną ciszę!");
            }
        }
        else if (status.State == "break" && status.NextLesson is not null)
        {
            int mins = Math.Max(1, (int)Math.Ceiling(status.RemainingSeconds / 60.0));
            sb.Append($"Trwa przerwa! Za {mins} min zaczyna się {status.NextLesson.LessonNumber}. lekcja: {status.NextLesson.Subject} ({status.NextLesson.Room}, start {status.NextLesson.StartTime}).");
            if (status.IsRoom603Alert)
            {
                sb.Append(" UWAGA NA SALĘ 603! Zastępstwo z Mister E. — schowaj telefon!");
            }
        }
        else if (status.State == "before" && status.NextLesson is not null)
        {
            int mins = Math.Max(1, (int)Math.Ceiling(status.RemainingSeconds / 60.0));
            sb.Append($"Przed lekcjami ({status.DayNamePl}). Pierwsza lekcja o {status.NextLesson.StartTime}: {status.NextLesson.Subject} ({status.NextLesson.Room}) za {mins} min.");
        }
        else
        {
            sb.Append(FreeAiClient.StripEmojis(status.BannerText));
        }

        _playSound("coin");
        reportStep("Sprawdzono aktualny plan lekcji.", true);
        return (sb.ToString(), status.IsRoom603Alert);
    }

    private async Task<string> ExecuteMinimizeAllAsync(Action<string, bool> reportStep)
    {
        reportStep("Minimalizuję okna aplikacji zewnętrznych...", false);
        int minimized = await Task.Run(() =>
        {
            int count = 0;
            uint ownPid = (uint)Environment.ProcessId;
            Win32Native.EnumWindows((hwnd, _) =>
            {
                if (!Win32Native.IsWindowVisible(hwnd) || Win32Native.IsIconic(hwnd)) return true;

                Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0 || pid == ownPid) return true;

                var cls = Win32Native.GetWindowClassName(hwnd);
                if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                {
                    return true;
                }

                var title = Win32Native.SafeGetWindowTitle(hwnd, 30);
                if (string.IsNullOrWhiteSpace(title)) return true;

                Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                count++;
                return true;
            }, IntPtr.Zero);
            return count;
        }).ConfigureAwait(false);

        _playSound("coin");
        reportStep($"Zminimalizowano okna ({minimized}).", true);
        return minimized > 0
            ? $"Zminimalizowano {minimized} okien na pulpicie!"
            : "Pulpit jest już czysty — brak okien do zminimalizowania.";
    }

    private ZsaOs.Core.Models.GuardianMatch? CheckGuardianBlock(string text)
    {
        var snapshot = _economy.GetSnapshot();
        return GuardianRules.IsUrlOrTextBlocked(
            text,
            snapshot.Settings,
            snapshot.IsPremium,
            _economy.HasActiveAiPass(),
            _economy.HasActiveGamesPass(),
            snapshot.IsUltra,
            snapshot.IsMax);
    }

    private static string SanitizeFileName(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (char c in raw.Trim())
        {
            if (c == '/' || c == '\\' || invalid.Contains(c)) continue;
            sb.Append(c);
        }
        var clean = sb.ToString().Replace("..", string.Empty).Trim(' ', '.');
        if (string.IsNullOrWhiteSpace(clean)) return fallback;
        return clean.Length > 48 ? clean[..48].Trim() : clean;
    }

    private static int ParseDurationSeconds(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 300;
        var clean = raw.Trim().ToLowerInvariant();
        bool isSec = clean.EndsWith("s") || clean.Contains("sek") || clean.Contains("sec");
        var digits = new string(clean.Where(char.IsDigit).ToArray());
        if (int.TryParse(digits, out int val) && val > 0)
        {
            return isSec ? val : val * 60;
        }
        return 300;
    }

    private static async Task RunOnUiAsync(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;
        if (dispatcher.CheckAccess())
        {
            action();
            return;
        }
        await dispatcher.InvokeAsync(action);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _activeTimer?.Stop();
        _activeTimer = null;
    }
}
