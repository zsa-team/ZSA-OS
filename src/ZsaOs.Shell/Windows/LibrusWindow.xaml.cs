using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class LibrusWindow : Window
{
    private const string OfficialLibrusLoginUrl = "https://portal.librus.pl/rodzina/synergia/loguj";
    private const string SynergiaPlanUrl = "https://synergia.librus.pl/przegladaj_plan_lekcji";
    private const string SynergiaTerminarzUrl = "https://synergia.librus.pl/terminarz";

    private static readonly SolidColorBrush IdlePillBg = Freeze(new SolidColorBrush(Color.FromRgb(0x14, 0x1B, 0x2D)));
    private static readonly SolidColorBrush IdlePillBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x29, 0x35, 0x4F)));
    private static readonly SolidColorBrush IdlePillDot = Freeze(new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)));
    private static readonly SolidColorBrush IdlePillText = Freeze(new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)));

    private static readonly SolidColorBrush AuthPillBg = Freeze(new SolidColorBrush(Color.FromRgb(0x0C, 0x1F, 0x17)));
    private static readonly SolidColorBrush AuthPillBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x1E, 0x52, 0x3B)));
    private static readonly SolidColorBrush AuthPillDot = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)));
    private static readonly SolidColorBrush AuthPillText = Freeze(new SolidColorBrush(Color.FromRgb(0xA7, 0xF3, 0xD0)));

    private static readonly SolidColorBrush ToastSuccessBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)));
    private static readonly SolidColorBrush ToastWarnBorder = Freeze(new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)));
    private static readonly SolidColorBrush ToastErrorBorder = Freeze(new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)));

    private readonly Action<string, string, List<ScheduleDayDto>, List<TerminarzItem>>? _onLibrusSynced;
    private readonly Action<string>? _onPlaySound;
    private readonly DispatcherTimer _toastTimer;

    private TaskCompletionSource<string>? _pendingSyncTcs;
    private string? _pendingSyncRequestId;
    private bool _initializing;
    private bool _initialized;
    private bool _isSyncing;
    private bool _isOnAuthenticatedSynergia;

    public LibrusWindow(
        Action<string, string, List<ScheduleDayDto>, List<TerminarzItem>>? onLibrusSynced = null,
        Action<string>? onPlaySound = null)
    {
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);
        _onLibrusSynced = onLibrusSynced;
        _onPlaySound = onPlaySound;

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            SyncToastBanner.Visibility = Visibility.Collapsed;
        };

        StateChanged += (_, _) => SyncMaximizeVisuals();
        Loaded += async (_, _) => await InitLibrusWebViewAsync();
        Closed += (_, _) =>
        {
            _toastTimer.Stop();
            _pendingSyncTcs?.TrySetCanceled();
        };
    }

    private async Task InitLibrusWebViewAsync()
    {
        if (_initializing || _initialized) return;
        _initializing = true;

        LoadingOverlay.Visibility = Visibility.Visible;
        ErrorOverlay.Visibility = Visibility.Collapsed;

        try
        {
            WebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 10, 13, 20);
            var env = await WebViewHostHelper.GetSharedEnvironmentAsync();
            await WebView.EnsureCoreWebView2Async(env);

            var core = WebView.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;

            core.NavigationStarting += (_, _) => UpdateNavAndSyncToolbar();
            core.SourceChanged += (_, _) => UpdateNavAndSyncToolbar();
            core.HistoryChanged += (_, _) => UpdateNavAndSyncToolbar();
            core.NavigationCompleted += (_, e) =>
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                UpdateNavAndSyncToolbar();
                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    ZsaLogger.LogWarn("LibrusWindow", $"Błąd ładowania Librusa: {e.WebErrorStatus}.");
                }
            };
            core.NewWindowRequested += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Uri))
                {
                    e.Handled = true;
                    core.Navigate(e.Uri);
                }
            };
            core.WebMessageReceived += OnLibrusWebMessageReceived;

            _initialized = true;
            WebView.Source = new Uri(OfficialLibrusLoginUrl);
            ZsaLogger.LogInfo("LibrusWindow", $"Otwarto oficjalny portal Librus ({OfficialLibrusLoginUrl}).");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("LibrusWindow", "Nie udało się zainicjalizować WebView2 dla Librusa.", ex);
            LoadingOverlay.Visibility = Visibility.Collapsed;
            ErrorOverlay.Visibility = Visibility.Visible;
            TxtErrorDetails.Text = $"Błąd inicjalizacji przeglądarki WebView2: {ex.Message}";
        }
        finally
        {
            _initializing = false;
        }
    }

    private void OnLibrusWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            // Accept sync responses strictly from authenticated synergia.librus.pl origin
            if (!IsAuthenticatedSynergiaUrl(e.Source)) return;

            string rawJson = e.WebMessageAsJson;
            if (string.IsNullOrWhiteSpace(rawJson)) return;

            using var outer = JsonDocument.Parse(rawJson);
            string innerJson = outer.RootElement.ValueKind == JsonValueKind.String
                ? (outer.RootElement.GetString() ?? string.Empty)
                : rawJson;

            if (string.IsNullOrWhiteSpace(innerJson)) return;
            using var doc = JsonDocument.Parse(innerJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return;
            if (!root.TryGetProperty("__zsaLibrusSync", out var marker) || marker.ValueKind != JsonValueKind.True) return;
            if (!root.TryGetProperty("requestId", out var reqProp) ||
                !string.Equals(reqProp.GetString(), _pendingSyncRequestId, StringComparison.Ordinal))
            {
                return;
            }

            _pendingSyncTcs?.TrySetResult(innerJson);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("LibrusWindow", "Błąd odbierania komunikatu synchronizacji z Librus.", ex);
        }
    }

    private static bool IsAuthenticatedSynergiaUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)) return false;
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri)) return false;
        if (!uri.Host.Contains("synergia.librus.pl", StringComparison.OrdinalIgnoreCase)) return false;

        var path = uri.AbsolutePath.ToLowerInvariant();
        if (path.Contains("/loguj") || path.Contains("/oauth") || path.Contains("/wyloguj"))
        {
            return false;
        }

        return true;
    }

    private void UpdateNavAndSyncToolbar()
    {
        var core = WebView.CoreWebView2;
        if (core is null) return;

        BtnBack.IsEnabled = core.CanGoBack;
        BtnForward.IsEnabled = core.CanGoForward;

        bool authenticated = IsAuthenticatedSynergiaUrl(core.Source);
        _isOnAuthenticatedSynergia = authenticated;

        BtnOpenPlan.IsEnabled = authenticated && !_isSyncing;
        BtnOpenTerminarz.IsEnabled = authenticated && !_isSyncing;
        BtnSyncNow.IsEnabled = authenticated && !_isSyncing;

        if (authenticated)
        {
            SyncStatusPill.Background = AuthPillBg;
            SyncStatusPill.BorderBrush = AuthPillBorder;
            SyncStatusDot.Fill = AuthPillDot;
            TxtSyncStatus.Foreground = AuthPillText;
            TxtSyncStatus.Text = _isSyncing
                ? "Trwa bezpieczny odczyt planu lekcji i Terminarza..."
                : "Zalogowano w Librus Synergia!";
        }
        else
        {
            SyncStatusPill.Background = IdlePillBg;
            SyncStatusPill.BorderBrush = IdlePillBorder;
            SyncStatusDot.Fill = IdlePillDot;
            TxtSyncStatus.Foreground = IdlePillText;
            TxtSyncStatus.Text = "Zaloguj się na swoje konto Librus Synergia, a następnie kliknij Synchronizuj";
        }
    }

    private async void OnSyncNowClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing || !_isOnAuthenticatedSynergia || WebView.CoreWebView2 is null) return;
        await RunReadOnlySynergiaSyncAsync();
    }

    /// <summary>
    /// Strictly read-only DOM/same-origin extraction of visible class badge, timetable rows, and Terminarz items.
    /// NEVER queries, reads, logs, or stores any password, login input, form field, cookie, or teacher surname.
    /// </summary>
    private async Task RunReadOnlySynergiaSyncAsync()
    {
        var core = WebView.CoreWebView2;
        if (core is null || !IsAuthenticatedSynergiaUrl(core.Source))
        {
            ShowToast("Najpierw zaloguj się na swoje konto w Librus Synergia.", isWarn: true);
            return;
        }

        _isSyncing = true;
        TxtSyncBtnLabel.Text = "Synchronizowanie...";
        UpdateNavAndSyncToolbar();

        try
        {
            string reqId = Guid.NewGuid().ToString("N");
            _pendingSyncRequestId = reqId;
            _pendingSyncTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

            string script = BuildSafeReadOnlySyncScript(reqId);
            await core.ExecuteScriptAsync(script);

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var reg = timeoutCts.Token.Register(() => _pendingSyncTcs.TrySetCanceled());

            string resultJson = await _pendingSyncTcs.Task;
            ProcessSyncPayload(resultJson);
        }
        catch (OperationCanceledException)
        {
            ShowToast("Przekroczono czas synchronizacji. Otwórz „Otwórz Plan” lub „Otwórz Terminarz” i spróbuj ponownie.", isWarn: true);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("LibrusWindow", "Błąd podczas read-only synchronizacji Librus.", ex);
            ShowToast("Nie udało się odczytać danych ze strony. Otwórz Plan lekcji i spróbuj ponownie.", isError: true);
        }
        finally
        {
            _pendingSyncRequestId = null;
            _pendingSyncTcs = null;
            _isSyncing = false;
            TxtSyncBtnLabel.Text = "Synchronizuj klasę, Plan i Terminarz";
            UpdateNavAndSyncToolbar();
        }
    }

    private void ProcessSyncPayload(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;

        string className = root.TryGetProperty("className", out var clsProp) ? (clsProp.GetString() ?? string.Empty).Trim() : string.Empty;
        string studentDisplayName = root.TryGetProperty("studentDisplayName", out var nameProp) ? (nameProp.GetString() ?? string.Empty).Trim() : string.Empty;
        if (!IsValidStudentDisplayName(studentDisplayName))
        {
            studentDisplayName = string.Empty;
        }

        var schedule = ParseScheduleFromJson(root);
        var terminarz = ParseTerminarzFromJson(root);

        int lessonCount = schedule.Sum(d => d.Lessons.Count);

        if (string.IsNullOrWhiteSpace(className) && lessonCount == 0 && terminarz.Count == 0)
        {
            _onPlaySound?.Invoke("fail");
            ShowToast(
                "Nie wykryto jeszcze klasy ani tabeli planu. Kliknij „Otwórz Plan” lub „Otwórz Terminarz” na pasku powyżej, poczekaj aż się załadują i kliknij Synchronizuj ponownie.",
                isWarn: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(className))
        {
            className = "Klasa Librus";
        }

        _onLibrusSynced?.Invoke(className, studentDisplayName, schedule, terminarz);
        _onPlaySound?.Invoke("pass");

        if (lessonCount == 0 || terminarz.Count == 0)
        {
            var missing = new List<string>();
            if (lessonCount == 0) missing.Add("Plan lekcji (kliknij „Otwórz Plan”)");
            if (terminarz.Count == 0) missing.Add("Terminarz (kliknij „Otwórz Terminarz”)");

            ShowToast(
                $"Zsynchronizowano klasę {className} ({lessonCount} lekcji, {terminarz.Count} wpisów Terminarza). Jeśli brakuje części danych: {string.Join(", ", missing)} i kliknij Synchronizuj ponownie.",
                isWarn: lessonCount == 0);
        }
        else
        {
            ShowToast(
                $"Zsynchronizowano pomyślnie! Klasa: {className} • {lessonCount} lekcji w planie • {terminarz.Count} wpisów w Terminarzu. Dane trafiły do ZSA Hub!",
                isWarn: false);
        }
    }

    private static List<ScheduleDayDto> ParseScheduleFromJson(JsonElement root)
    {
        var result = new List<ScheduleDayDto>();
        if (!root.TryGetProperty("schedule", out var schedProp) || schedProp.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        var dayMeta = new (DayOfWeek Dow, string Key, string NamePl)[]
        {
            (DayOfWeek.Monday, "monday", "Poniedziałek"),
            (DayOfWeek.Tuesday, "tuesday", "Wtorek"),
            (DayOfWeek.Wednesday, "wednesday", "Środa"),
            (DayOfWeek.Thursday, "thursday", "Czwartek"),
            (DayOfWeek.Friday, "friday", "Piątek")
        };

        var bellByNo = SchoolScheduleData.GetBellSlots().ToDictionary(b => b.Number);

        foreach (var dayEl in schedProp.EnumerateArray())
        {
            if (dayEl.ValueKind != JsonValueKind.Object) continue;
            int dayIndex = dayEl.TryGetProperty("dayIndex", out var idxProp) && idxProp.TryGetInt32(out var di) ? di : -1;
            if (dayIndex < 0 || dayIndex >= dayMeta.Length) continue;

            var meta = dayMeta[dayIndex];
            var lessons = new List<ScheduleLessonEntry>();

            if (dayEl.TryGetProperty("lessons", out var lessonsProp) && lessonsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var lEl in lessonsProp.EnumerateArray())
                {
                    if (lEl.ValueKind != JsonValueKind.Object) continue;
                    string subject = lEl.TryGetProperty("subject", out var sp) ? (sp.GetString() ?? string.Empty).Trim() : string.Empty;
                    if (string.IsNullOrWhiteSpace(subject)) continue;

                    int num = lEl.TryGetProperty("lessonNumber", out var np) && np.TryGetInt32(out var ln) ? ln : (lessons.Count + 1);
                    string startTime = lEl.TryGetProperty("startTime", out var stp) ? (stp.GetString() ?? string.Empty).Trim() : string.Empty;
                    string endTime = lEl.TryGetProperty("endTime", out var etp) ? (etp.GetString() ?? string.Empty).Trim() : string.Empty;
                    string room = lEl.TryGetProperty("room", out var rp) ? (rp.GetString() ?? string.Empty).Trim() : string.Empty;
                    bool isSub = lEl.TryGetProperty("isSubstitution", out var subp) && subp.ValueKind == JsonValueKind.True;
                    string note = lEl.TryGetProperty("note", out var notep) ? (notep.GetString() ?? string.Empty).Trim() : string.Empty;

                    if ((string.IsNullOrWhiteSpace(startTime) || string.IsNullOrWhiteSpace(endTime)) &&
                        bellByNo.TryGetValue(num, out var slot))
                    {
                        startTime = slot.StartTime;
                        endTime = slot.EndTime;
                    }

                    lessons.Add(new ScheduleLessonEntry
                    {
                        LessonNumber = num,
                        StartTime = startTime,
                        EndTime = endTime,
                        Subject = subject,
                        Room = room,
                        IsSubstitution = isSub,
                        Note = note
                    });
                }
            }

            if (lessons.Count > 0)
            {
                result.Add(new ScheduleDayDto
                {
                    DayOfWeek = meta.Dow,
                    DayKey = meta.Key,
                    DayNamePl = meta.NamePl,
                    Lessons = lessons.OrderBy(l => l.LessonNumber).ToList()
                });
            }
        }

        return result;
    }

    private static List<TerminarzItem> ParseTerminarzFromJson(JsonElement root)
    {
        var list = new List<TerminarzItem>();
        if (!root.TryGetProperty("terminarz", out var termProp) || termProp.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int idx = 1;

        foreach (var el in termProp.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object) continue;

            string subject = el.TryGetProperty("subject", out var sp) ? (sp.GetString() ?? string.Empty).Trim() : string.Empty;
            string topic = el.TryGetProperty("topic", out var tp) ? (tp.GetString() ?? string.Empty).Trim() : string.Empty;
            string type = el.TryGetProperty("type", out var typ) ? (typ.GetString() ?? "Sprawdzian").Trim() : "Sprawdzian";
            string dateIso = el.TryGetProperty("dateIso", out var dp) ? (dp.GetString() ?? string.Empty).Trim() : string.Empty;
            string room = el.TryGetProperty("room", out var rp) ? (rp.GetString() ?? string.Empty).Trim() : string.Empty;

            if (string.IsNullOrWhiteSpace(subject) && string.IsNullOrWhiteSpace(topic)) continue;
            if (string.IsNullOrWhiteSpace(subject)) subject = "Zajęcia szkolne";

            string dayKey = SchoolScheduleData.GetDayKey(DateTime.Today.DayOfWeek);
            if (DateTime.TryParseExact(dateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                dayKey = SchoolScheduleData.GetDayKey(parsedDate.DayOfWeek);
            }
            else
            {
                dateIso = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            string dedupKey = $"{dateIso}|{type}|{subject}|{topic}";
            if (!seen.Add(dedupKey)) continue;

            list.Add(new TerminarzItem
            {
                Id = $"librus_{dateIso.Replace("-", "")}_{idx++}",
                DateIso = dateIso,
                DayKey = dayKey,
                Type = NormalizeTerminarzType(type),
                Subject = subject,
                Topic = topic,
                Room = room,
                FromLibrus = true,
                IsDone = false
            });
        }

        return list.OrderBy(t => t.DateIso, StringComparer.Ordinal).Take(40).ToList();
    }

    private static bool IsValidStudentDisplayName(string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return false;
        if (candidate.Contains('@')) return false;
        if (candidate.All(char.IsDigit)) return false;
        int letterCount = candidate.Count(char.IsLetter);
        return letterCount >= 2;
    }

    private static string NormalizeTerminarzType(string raw)
    {
        var lower = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (lower.Contains("kartk")) return "Kartkówka";
        if (lower.Contains("zadani") || lower.Contains("praca dom")) return "Zadanie";
        if (lower.Contains("odpowied")) return "Odpowiedź";
        if (lower.Contains("projekt")) return "Projekt";
        return "Sprawdzian";
    }

    /// <summary>
    /// Safe read-only script: reads ONLY visible class badge, timetable cells, and Terminarz calendar entries.
    /// Zero access to inputs, forms, passwords, cookies, or storage.
    /// </summary>
    private static string BuildSafeReadOnlySyncScript(string requestId)
    {
        return $$"""
        (async function() {
          const reqId = '{{requestId}}';
          const result = {
            __zsaLibrusSync: true,
            requestId: reqId,
            className: '',
            studentDisplayName: '',
            schedule: [],
            terminarz: []
          };

          function cleanText(str) {
            return String(str || '').replace(/\s+/g, ' ').trim();
          }

          function cleanClassCandidate(raw) {
            const firstLine = String(raw || '').split(/[\r\n|]/)[0];
            return cleanText(firstLine)
              .replace(/\b(?:wychowawca|rok|semestr|szkoła|uczeń|numer)\b.*$/i, '')
              .trim();
          }

          function extractClassFromDoc(doc) {
            const selectors = ['#user-section', '.user-section', '#header', 'header', '.container-background h2', '.container-background .subtitle'];
            const patterns = [
              /\b([1-5][A-Za-z]{1,3}\s+(?:AT|ALO|LO|T)(?:\s+[A-Za-z0-9ĄĆĘŁŃÓŚŹŻąćęłńóśźż]{1,10})?)\b/i,
              /Klasa:\s*([1-5][A-Za-z0-9\s\-]{1,18})/i,
              /klasa[:\s]+([1-5][A-Za-z0-9\s\-]{1,18})/i,
              /\b([1-5][A-Z]{1,2}\s*(?:AT|ALO))\b/i,
              /\b([1-5][a-zA-Z]{1,2})\b/
            ];

            for (const sel of selectors) {
              const el = doc.querySelector(sel);
              if (!el) continue;
              const txt = cleanText(el.textContent);
              if (!txt) continue;

              for (const rx of patterns) {
                const m = txt.match(rx);
                if (m && m[1]) {
                  const candidate = cleanClassCandidate(m[1]);
                  if (candidate.length >= 2 && candidate.length <= 24) {
                    return candidate;
                  }
                }
              }
            }

            // Broader search in .container-background, tables, and body text for explicit "Klasa: 3B AT"
            const explicitClassRx = /Klasa:\s*([1-5][A-Za-z0-9\s\-]{1,18})/i;
            const broadNodes = [
              ...Array.from(doc.querySelectorAll('.container-background')),
              ...Array.from(doc.querySelectorAll('table')),
              doc.body
            ];
            for (const node of broadNodes) {
              if (!node) continue;
              const rawTxt = String(node.innerText || node.textContent || '');
              if (!rawTxt) continue;
              const m = rawTxt.match(explicitClassRx);
              if (m && m[1]) {
                const candidate = cleanClassCandidate(m[1]);
                if (candidate.length >= 2 && candidate.length <= 24) {
                  return candidate;
                }
              }
            }

            return '';
          }

          function normalizeStudentCandidate(raw) {
            return cleanText(String(raw || '').split(/[\r\n|<]/)[0])
              .replace(/\s*\([^)]*\)\s*$/g, '')
              .trim();
          }

          function isValidStudentCandidate(raw) {
            const candidate = normalizeStudentCandidate(raw);
            if (!candidate || candidate.includes('@')) return false;
            if (/^\d+$/.test(candidate)) return false;
            const letters = candidate.match(/[A-Za-zĄĆĘŁŃÓŚŹŻąćęłńóśźż]/g);
            if (!letters || letters.length < 2) return false;
            return candidate.length <= 64;
          }

          function extractStudentIdentity(doc) {
            // 1. Primary: #user-section "Jesteś zalogowany jako: <Full Name>"
            const userSec = doc.querySelector('#user-section, .user-section');
            if (userSec) {
              const userTxt = String(userSec.innerText || userSec.textContent || '');
              const loggedMatch = userTxt.match(/Jesteś zalogowany jako:\s*([^|(<\n]+)/i);
              if (loggedMatch && loggedMatch[1]) {
                const candidate = normalizeStudentCandidate(loggedMatch[1]);
                if (isValidStudentCandidate(candidate)) {
                  return candidate;
                }
              }
            }

            // 2. Fallback: "Uczeń: <Full Name>" in .container-background or body
            const containers = [doc.querySelector('.container-background'), doc.body];
            for (const container of containers) {
              if (!container) continue;
              const txt = String(container.innerText || container.textContent || '');
              const studentMatch = txt.match(/Uczeń:\s*([^\n<]+)/i);
              if (studentMatch && studentMatch[1]) {
                const candidate = normalizeStudentCandidate(studentMatch[1]);
                if (isValidStudentCandidate(candidate)) {
                  return candidate;
                }
              }
            }

            // 3. Fallback: iterate #user-section b, #user-section strong skipping pure digits (e.g. szczęśliwy numerek "22")
            const boldNodes = Array.from(doc.querySelectorAll('#user-section b, #user-section strong, .user-section b, .user-section strong'));
            for (const node of boldNodes) {
              const candidate = normalizeStudentCandidate(node.textContent);
              if (isValidStudentCandidate(candidate)) {
                return candidate;
              }
            }

            return '';
          }

          function extractRoomToken(rawLine) {
            const txt = cleanText(rawLine);
            if (!txt) return '';
            const explicitRoom = txt.match(/\b(?:s\.|sala)\s*([A-Za-z0-9\-]{1,8})\b/i);
            if (explicitRoom && explicitRoom[1]) return 's. ' + explicitRoom[1];
            const parenMatches = txt.match(/\(([^()]{1,12})\)/g);
            if (parenMatches && parenMatches.length > 0) {
              const last = parenMatches[parenMatches.length - 1].replace(/[()]/g, '').trim();
              if (/^[A-Za-z0-9]{1,8}$/.test(last)) {
                return 's. ' + last;
              }
            }
            return '';
          }

          function parseTimetableDoc(doc) {
            const days = [0, 1, 2, 3, 4].map((i) => ({ dayIndex: i, lessons: [] }));
            const tables = Array.from(doc.querySelectorAll('table.decorated.plan-lekcji, table.plan-lekcji, table.decorated'));
            let targetTable = null;
            for (const t of tables) {
              const headerTxt = cleanText(t.textContent).toLowerCase();
              if (headerTxt.includes('poniedziałek') || headerTxt.includes('wtorek') || t.classList.contains('plan-lekcji')) {
                targetTable = t;
                break;
              }
            }
            if (!targetTable) return [];

            const rows = Array.from(targetTable.querySelectorAll('tbody tr, tr'));
            for (const tr of rows) {
              const cells = Array.from(tr.children).filter((c) => c.tagName === 'TD' || c.tagName === 'TH');
              if (cells.length < 7) continue;

              const numText = cleanText(cells[0].textContent);
              const lessonNumber = parseInt(numText, 10);
              if (isNaN(lessonNumber) || lessonNumber < 0 || lessonNumber > 14) continue;

              const timeText = cleanText(cells[1].textContent);
              const timeMatch = timeText.match(/(\d{1,2}:\d{2})\s*[-–]\s*(\d{1,2}:\d{2})/);
              const startTime = timeMatch ? timeMatch[1].padStart(5, '0') : '';
              const endTime = timeMatch ? timeMatch[2].padStart(5, '0') : '';

              for (let d = 0; d < 5; d++) {
                const td = cells[2 + d];
                if (!td) continue;

                const box = td.querySelector('.text') || td;
                const fullTxt = cleanText(box.textContent);
                if (!fullTxt || fullTxt === '-' || fullTxt === '—') continue;

                const boldEl = box.querySelector('b, strong');
                let subject = boldEl ? cleanText(boldEl.textContent) : '';
                if (!subject) {
                  const firstLine = String(box.innerText || box.textContent || '').split('\n').map(cleanText).find(Boolean) || '';
                  subject = firstLine.split(' - ')[0].trim();
                }
                if (!subject || subject.length < 2) continue;

                const remainder = fullTxt.replace(subject, '').trim();
                const room = extractRoomToken(remainder);
                const lowerAll = cleanText(td.textContent).toLowerCase();
                const isSubstitution = lowerAll.includes('zastępstwo') || lowerAll.includes('zastepstwo') || Boolean(td.querySelector('.plan-lekcji-info'));
                const note = isSubstitution ? 'Zastępstwo (Librus)' : '';

                days[d].lessons.push({
                  lessonNumber,
                  startTime,
                  endTime,
                  subject: subject.slice(0, 90),
                  room,
                  isSubstitution,
                  note
                });
              }
            }

            return days.filter((d) => d.lessons.length > 0);
          }

          function detectTerminarzType(text) {
            const low = String(text || '').toLowerCase();
            if (low.includes('kartkówk') || low.includes('kartkowk')) return 'Kartkówka';
            if (low.includes('sprawdzian') || low.includes('praca klasowa') || low.includes('test')) return 'Sprawdzian';
            if (low.includes('zadanie') || low.includes('praca domowa')) return 'Zadanie';
            if (low.includes('odpowied')) return 'Odpowiedź';
            if (low.includes('projekt')) return 'Projekt';
            return '';
          }

          function parseTerminarzDoc(doc) {
            const out = [];
            const now = new Date();
            let year = now.getFullYear();
            let month = now.getMonth() + 1;

            const monthSelect = doc.querySelector('select[name="miesiac"] option[selected], select#miesiac option[selected]');
            const yearSelect = doc.querySelector('select[name="rok"] option[selected], select#rok option[selected]');
            if (monthSelect && !isNaN(parseInt(monthSelect.value, 10))) month = parseInt(monthSelect.value, 10);
            if (yearSelect && !isNaN(parseInt(yearSelect.value, 10))) year = parseInt(yearSelect.value, 10);

            const dayCells = Array.from(doc.querySelectorAll('div.kalendarz-dzien, td.kalendarz-dzien, table.kalendarz td'));
            for (const cell of dayCells) {
              const dayNumEl = cell.querySelector('.kalendarz-numer-dnia, .dzien-numer');
              const dayNum = dayNumEl ? parseInt(cleanText(dayNumEl.textContent), 10) : NaN;
              if (isNaN(dayNum) || dayNum < 1 || dayNum > 31) continue;

              const dateIso = year + '-' + String(month).padStart(2, '0') + '-' + String(dayNum).padStart(2, '0');
              const eventNodes = Array.from(cell.querySelectorAll('td[title], a[title], span[title], div[title], table.kalendarz-wpis td'));
              for (const node of eventNodes) {
                const titleAttr = cleanText(node.getAttribute('title') || '');
                const visibleText = cleanText(node.textContent || '');
                const combined = (titleAttr + ' ' + visibleText).trim();
                if (!combined || combined.length < 4) continue;

                const type = detectTerminarzType(combined);
                if (!type) continue;

                let subject = '';
                const subjMatch = titleAttr.match(/Przedmiot:\s*([^<\n|]+?)(?:\s+(?:Opis|Data|Rodzaj|Nauczyciel|Sala):|$)/i);
                if (subjMatch && subjMatch[1]) {
                  subject = cleanText(subjMatch[1]);
                } else {
                  subject = cleanText(visibleText.split(',')[0].split(':')[0]).slice(0, 60);
                }

                let topic = '';
                const descMatch = titleAttr.match(/Opis:\s*([^<\n]+?)(?:\s+(?:Data|Nauczyciel|Sala):|$)/i);
                if (descMatch && descMatch[1]) {
                  topic = cleanText(descMatch[1]).slice(0, 120);
                } else {
                  topic = visibleText.slice(0, 120);
                }

                const room = extractRoomToken(titleAttr || visibleText);
                out.push({ dateIso, type, subject, topic, room });
              }
            }
            return out;
          }

          async function fetchDocSafe(path) {
            try {
              const resp = await fetch(path, { credentials: 'same-origin' });
              if (!resp.ok) return null;
              const html = await resp.text();
              return new DOMParser().parseFromString(html, 'text/html');
            } catch (e) {
              return null;
            }
          }

          try {
            result.className = extractClassFromDoc(document);
            result.studentDisplayName = extractStudentIdentity(document);

            const pathNow = String(location.pathname || '').toLowerCase();
            if (pathNow.includes('plan_lekcji')) {
              result.schedule = parseTimetableDoc(document);
            }
            if (pathNow.includes('terminarz')) {
              result.terminarz = parseTerminarzDoc(document);
            }

            if (result.schedule.length === 0) {
              const planDoc = await fetchDocSafe('/przegladaj_plan_lekcji');
              if (planDoc) {
                if (!result.className) result.className = extractClassFromDoc(planDoc);
                if (!result.studentDisplayName) result.studentDisplayName = extractStudentIdentity(planDoc);
                result.schedule = parseTimetableDoc(planDoc);
              }
            }

            if (result.terminarz.length === 0) {
              const termDoc = await fetchDocSafe('/terminarz');
              if (termDoc) {
                if (!result.className) result.className = extractClassFromDoc(termDoc);
                if (!result.studentDisplayName) result.studentDisplayName = extractStudentIdentity(termDoc);
                result.terminarz = parseTerminarzDoc(termDoc);
              }
            }
          } catch (err) {
            // Keep partial read-only results gracefully
          }

          if (window.chrome && window.chrome.webview) {
            window.chrome.webview.postMessage(JSON.stringify(result));
          }
        })();
        """;
    }

    private void ShowToast(string message, bool isWarn = false, bool isError = false)
    {
        TxtSyncToast.Text = message;
        SyncToastBanner.BorderBrush = isError ? ToastErrorBorder : (isWarn ? ToastWarnBorder : ToastSuccessBorder);
        ToastIcon.Stroke = isError ? ToastErrorBorder : (isWarn ? ToastWarnBorder : ToastSuccessBorder);
        ToastIcon.Data = (Geometry)FindResource(isError || isWarn ? "IconAlert" : "IconCheck");
        SyncToastBanner.Visibility = Visibility.Visible;

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void SyncMaximizeVisuals()
    {
        if (WindowState == WindowState.Maximized)
        {
            OuterFrame.Padding = new Thickness(7);


        }
        else
        {
            OuterFrame.Padding = new Thickness(0);


        }
    }

    private void OnOpenPlanClick(object sender, RoutedEventArgs e)
    {
        WebView.CoreWebView2?.Navigate(SynergiaPlanUrl);
    }

    private void OnOpenTerminarzClick(object sender, RoutedEventArgs e)
    {
        WebView.CoreWebView2?.Navigate(SynergiaTerminarzUrl);
    }

    private void OnCloseToastClick(object sender, RoutedEventArgs e)
    {
        _toastTimer.Stop();
        SyncToastBanner.Visibility = Visibility.Collapsed;
    }

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (WebView.CoreWebView2?.CanGoBack == true)
        {
            WebView.CoreWebView2.GoBack();
        }
    }

    private void OnForwardClick(object sender, RoutedEventArgs e)
    {
        if (WebView.CoreWebView2?.CanGoForward == true)
        {
            WebView.CoreWebView2.GoForward();
        }
    }

    private void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (WebView.CoreWebView2 is not null)
        {
            WebView.CoreWebView2.Reload();
        }
        else
        {
            _ = InitLibrusWebViewAsync();
        }
    }

    private async void OnRetryClick(object sender, RoutedEventArgs e)
    {
        _initialized = false;
        await InitLibrusWebViewAsync();
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}
