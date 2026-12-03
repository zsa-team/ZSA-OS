using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Windows;

namespace ZsaOs.Shell.Services;

public sealed record TrollDispatchResult(bool Success, string Message);

/// <summary>
/// Orchestrates all 12 ZSA OS 9.2.0 troll modes locally ("self") or over the network via BillingServerUrl
/// (/api/troll/send and 30s /api/troll/poll when MultiplayerTrollsOptIn == true and !IsMaxOrUltra).
/// Always respects Ctrl+Shift+Alt+W owner emergency safety on overlays &amp; ad barrages.
/// </summary>
public sealed class TrollDirectorService : IDisposable
{
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private static readonly string[] BreakingNewsStormHeadlines =
    {
        "PILNE ZSA 24: Ktoś uruchomił Tryb Sztormu Newsów! Redakcja ZSA 24 nadaje co 20 sekund!",
        "ALARM W BUFECIE AT MANS: Cena pączka z różą przebiła historyczny szczyt 18,50 zł!",
        "SALA 603 RAPORT: Wszystkie komputery przełączone na tryb maksymalnej dyscypliny INF.03!",
        "BREAKING: Mister E. ogłasza niezapowiedzianą kartkówkę z SQL JOIN dla całej pracowni!",
        "ZSA PAY RAPORT: Posiadacze ZSA ULTRA śmieją się z 100% immunitetu na Centrum Trollingu!",
        "ALERT SIECIOWY: Pakiet 56 kbps na planie Free osiągnął 99.4% obciążenia!",
        "PILNE: ZSA Guardian przechwycił 42 próby uruchomienia gier w ciągu jednej przerwy!",
        "ZSA 24 LIVE: Wprowadzono nowy podatek szkolny od kliknięcia myszką bez ZSA Premium!"
    };

    private readonly EconomyService _economy;
    private readonly AudioService _audio;
    private readonly AdSchedulerService _adScheduler;
    private readonly Action<string, string, List<ExamQuestion>> _onLaunchTrollExam;
    private readonly Action _onForceContract;
    private readonly Action<bool> _onLaunchCoinFlip;
    private readonly Action<NewsItem> _onPushBreakingNews;
    private readonly Action<string> _onOpenApp;
    private readonly Action _onStateChanged;
    private readonly Action<string, string> _onMascotSay;
    private readonly Action _onEmergencyExit;

    private readonly DispatcherTimer _pollTimer;
    private readonly HashSet<string> _seenRemoteEventIds = new(StringComparer.OrdinalIgnoreCase);

    private TrollOverlayWindow? _activeOverlay;
    private DispatcherTimer? _fpsCaptureTimer;
    private DispatcherTimer? _newsStormTimer;
    private CancellationTokenSource? _adsBarrageCts;
    private int _newsStormRemainingTicks;
    private bool _pollInFlight;
    private bool _disposed;

    public bool IsOverlayActive => _activeOverlay is not null;

    public TrollDirectorService(
        EconomyService economy,
        AudioService audio,
        AdSchedulerService adScheduler,
        Action<string, string, List<ExamQuestion>> onLaunchTrollExam,
        Action onForceContract,
        Action<bool> onLaunchCoinFlip,
        Action<NewsItem> onPushBreakingNews,
        Action<string> onOpenApp,
        Action onStateChanged,
        Action<string, string> onMascotSay,
        Action onEmergencyExit)
    {
        _economy = economy;
        _audio = audio;
        _adScheduler = adScheduler;
        _onLaunchTrollExam = onLaunchTrollExam;
        _onForceContract = onForceContract;
        _onLaunchCoinFlip = onLaunchCoinFlip;
        _onPushBreakingNews = onPushBreakingNews;
        _onOpenApp = onOpenApp;
        _onStateChanged = onStateChanged;
        _onMascotSay = onMascotSay;
        _onEmergencyExit = onEmergencyExit;

        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _pollTimer.Tick += async (_, _) => await PollRemoteTrollsAsync();
    }

    public void Start()
    {
        if (_disposed) return;
        SyncFromSettings();
    }

    public void Stop()
    {
        _pollTimer.Stop();
        StopAllActiveTrolls();
    }

    public void SyncFromSettings()
    {
        if (_disposed) return;
        var snap = _economy.GetSnapshot();
        bool shouldPoll = snap.Settings.MultiplayerTrollsOptIn &&
                          !snap.IsMaxOrUltra &&
                          !string.IsNullOrWhiteSpace(snap.Settings.BillingServerUrl);

        if (shouldPoll)
        {
            if (!_pollTimer.IsEnabled)
            {
                _pollTimer.Start();
            }
        }
        else
        {
            _pollTimer.Stop();
        }
    }

    public async Task<TrollDispatchResult> LaunchTrollAsync(
        string targetMode,
        string trollId,
        string? subject = null,
        string? level = null,
        string? memeId = null,
        bool usePaidCredit = false)
    {
        var normTarget = (targetMode ?? "self").Trim().ToLowerInvariant();
        var normTroll = NormalizeTrollId(trollId);
        var snap = _economy.GetSnapshot();
        string senderLabel = string.IsNullOrWhiteSpace(snap.UserName) ? Environment.MachineName : snap.UserName;

        // Local preview / self test — free, instant execution!
        if (normTarget == "self")
        {
            ExecuteTrollLocally(normTroll, $"TEST LOKALNY ({senderLabel})", subject, level, memeId);
            return new TrollDispatchResult(true, $"Uruchomiono lokalnie tryb trollingu: {GetPolishTrollName(normTroll)}!");
        }

        // Multiplayer dispatch ("one_random" -> "one", "all_pcs" -> "all")
        string quotaTarget = normTarget is "all_pcs" or "all" ? "all" : "one";
        var consume = _economy.TryConsumeTrollQuota(quotaTarget, usePaidCredit);
        _onStateChanged();

        if (!consume.Success)
        {
            return new TrollDispatchResult(false, consume.Message);
        }

        var serverUrl = (snap.Settings.BillingServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(serverUrl))
        {
            return new TrollDispatchResult(
                true,
                $"{consume.Message} (Tryb offline: ustaw adres BillingServerUrl w Ustawieniach, aby wysyłać trolling na inne komputery w sieci).");
        }

        try
        {
            string senderHash = !string.IsNullOrWhiteSpace(snap.LibrusAccountHash)
                ? snap.LibrusAccountHash
                : Environment.MachineName.ToLowerInvariant();

            var bodyObj = new
            {
                senderHash,
                targetMode = quotaTarget,
                trollType = normTroll,
                senderLabel,
                payload = new
                {
                    subject = subject ?? string.Empty,
                    level = level ?? "rozszerzony",
                    memeId = memeId ?? string.Empty
                }
            };

            var json = JsonSerializer.Serialize(bodyObj, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await SharedHttp.PostAsync($"{serverUrl}/api/troll/send", content).ConfigureAwait(false);
            var responseText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("TrollDirector", $"Serwer trollingu zwrócił błąd HTTP {(int)response.StatusCode}: {responseText}");
                return new TrollDispatchResult(false, $"Serwer ZSA odrzucił trolling (HTTP {(int)response.StatusCode}).");
            }

            return new TrollDispatchResult(true, $"{consume.Message} Wysłano {GetPolishTrollName(normTroll)} przez serwer ZSA!");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("TrollDirector", "Błąd sieci przy wysyłaniu trollingu multiplayer.", ex);
            return new TrollDispatchResult(false, $"Nie udało się połączyć z serwerem trollingu: {ex.Message}");
        }
    }

    private async Task PollRemoteTrollsAsync()
    {
        if (_disposed || _pollInFlight) return;

        var snap = _economy.GetSnapshot();
        if (!snap.Settings.MultiplayerTrollsOptIn || snap.IsMaxOrUltra) return;

        var serverUrl = (snap.Settings.BillingServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(serverUrl)) return;

        _pollInFlight = true;
        try
        {
            string accountHash = !string.IsNullOrWhiteSpace(snap.LibrusAccountHash)
                ? snap.LibrusAccountHash
                : Environment.MachineName.ToLowerInvariant();

            var url = $"{serverUrl}/api/troll/poll?accountHash={Uri.EscapeDataString(accountHash)}";
            using var res = await SharedHttp.GetAsync(url).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return;

            var json = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("events", out var eventsEl) || eventsEl.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var ev in eventsEl.EnumerateArray())
            {
                var id = ev.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
                if (!string.IsNullOrWhiteSpace(id) && !_seenRemoteEventIds.Add(id))
                {
                    continue;
                }

                var trollType = ev.TryGetProperty("trollType", out var ttProp) ? ttProp.GetString() ?? "fps_1" : "fps_1";
                var senderLabel = ev.TryGetProperty("senderLabel", out var slProp) ? slProp.GetString() ?? "KOLEGA Z ZSA" : "KOLEGA Z ZSA";

                string? subject = null;
                string? level = null;
                string? memeId = null;

                if (ev.TryGetProperty("payload", out var payloadProp) && payloadProp.ValueKind == JsonValueKind.Object)
                {
                    subject = WebViewHostHelper.GetString(payloadProp, "subject");
                    level = WebViewHostHelper.GetString(payloadProp, "level", "rozszerzony");
                    memeId = WebViewHostHelper.GetString(payloadProp, "memeId");
                }

                Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    if (!_disposed && !_economy.IsMaxOrUltra())
                    {
                        ExecuteTrollLocally(NormalizeTrollId(trollType), senderLabel, subject, level, memeId);
                    }
                });
                break; // Execute one remote troll per poll cycle to avoid stacking fullscreen overlays
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("TrollDirector", "Błąd pobierania zdarzeń trollingu z serwera.", ex);
        }
        finally
        {
            _pollInFlight = false;
        }
    }

    public void ExecuteTrollLocally(
        string trollId,
        string senderLabel,
        string? subject = null,
        string? level = null,
        string? memeId = null)
    {
        if (_disposed) return;

        var mode = NormalizeTrollId(trollId);
        var safeSender = string.IsNullOrWhiteSpace(senderLabel) ? "ZSA TROLLING ENGINE" : senderLabel.Trim();
        ZsaLogger.LogInfo("TrollDirector", $"Uruchamiam tryb trollingu '{mode}' od '{safeSender}'.");
        _audio.Play("alarm");

        switch (mode)
        {
            case "exam_30":
                {
                    var (resolvedSubject, resolvedLevel, questions) = ExamBank.GetExamForTroll(30, subject, level);
                    if (questions is null || questions.Count == 0)
                    {
                        ZsaLogger.LogWarn("TrollDirector", "ExamBank.GetExamForTroll zwrócił pustą listę pytań.");
                        _onMascotSay($"CENTRUM TROLLINGU ({safeSender}): Brak pytań w banku dla przedmiotu {resolvedSubject}.", "neutral");
                        break;
                    }
                    _onMascotSay($"CENTRUM TROLLINGU ({safeSender}): 30 pytań z przedmiotu {resolvedSubject} ({resolvedLevel})!", "angry");
                    _onLaunchTrollExam?.Invoke(resolvedSubject, resolvedLevel, questions);
                    break;
                }

            case "ads_10":
                StartTenMinuteAdBarrage(safeSender);
                break;

            case "force_contract":
                _onMascotSay($"CENTRUM TROLLINGU ({safeSender}): Wymuszono natychmiastowe podpisanie Kontraktu Lojalnościowego ZSA!", "angry");
                _onForceContract?.Invoke();
                break;

            case "news_5m":
                StartFiveMinuteNewsStorm(safeSender);
                break;

            case "double_coinflip":
                _onMascotSay($"CENTRUM TROLLINGU ({safeSender}): Podwójny rzut monetą restartu (2 x 33.3%)!", "angry");
                _onLaunchCoinFlip?.Invoke(true);
                break;

            case "fps_1":
                LaunchDesktopEffectOverlay("fps_1", 30, safeSender);
                break;

            case "upside_down":
                LaunchDesktopEffectOverlay("upside_down", 30, safeSender);
                break;

            case "black_mono":
                LaunchDesktopEffectOverlay("black_mono", 40, safeSender);
                break;

            case "meme_5m":
                LaunchMemeOverlay(safeSender, memeId);
                break;

            case "mega_snake":
                LaunchOverlay(
                    trollId: "mega_snake",
                    durationSeconds: 120,
                    senderLabel: safeSender,
                    screenshotDataUrl: null,
                    memeUrl: null,
                    memeTitle: null,
                    memeCaption: null,
                    targetScore: 10);
                break;

            case "hell_schedule":
                LaunchOverlay(
                    trollId: "hell_schedule",
                    durationSeconds: 120,
                    senderLabel: safeSender,
                    screenshotDataUrl: null,
                    memeUrl: null,
                    memeTitle: null,
                    memeCaption: null,
                    targetScore: 10);
                break;

            case "click_monetize":
                LaunchOverlay(
                    trollId: "click_monetize",
                    durationSeconds: 45,
                    senderLabel: safeSender,
                    screenshotDataUrl: null,
                    memeUrl: null,
                    memeTitle: null,
                    memeCaption: null,
                    targetScore: 10);
                break;

            default:
                LaunchDesktopEffectOverlay("fps_1", 30, safeSender);
                break;
        }
    }

    private void LaunchDesktopEffectOverlay(string mode, int durationSeconds, string senderLabel)
    {
        StopFpsCaptureTimer();
        _onMascotSay($"CENTRUM TROLLINGU ({senderLabel}): {GetPolishTrollName(mode)} — tryb click-through aktywny!", "angry");
        LaunchOverlay(
            trollId: mode,
            durationSeconds: durationSeconds,
            senderLabel: senderLabel,
            screenshotDataUrl: null,
            memeUrl: null,
            memeTitle: null,
            memeCaption: null,
            targetScore: 10);
    }

    private void LaunchMemeOverlay(string senderLabel, string? memeId)
    {
        var catalog = CatalogData.MemeCatalog;
        if (catalog is null || catalog.Count == 0)
        {
            ZsaLogger.LogWarn("TrollDirector", "Katalog memów jest pusty — pomijam nakładkę meme_5m.");
            _onMascotSay($"CENTRUM TROLLINGU ({senderLabel}): Brak memów w katalogu ZSA.", "neutral");
            return;
        }

        MemeItem meme;
        if (!string.IsNullOrWhiteSpace(memeId))
        {
            meme = catalog.FirstOrDefault(m => string.Equals(m.Id, memeId.Trim(), StringComparison.OrdinalIgnoreCase))
                   ?? catalog[Random.Shared.Next(catalog.Count)];
        }
        else
        {
            meme = catalog[Random.Shared.Next(catalog.Count)];
        }

        var memeUrl = $"https://{WebViewHostHelper.AssetsHost}/memes/{meme.FileName}";
        LaunchOverlay(
            trollId: "meme_5m",
            durationSeconds: 300,
            senderLabel: senderLabel,
            screenshotDataUrl: null,
            memeUrl: memeUrl,
            memeTitle: meme.Title,
            memeCaption: meme.Caption,
            targetScore: 10);
    }

    private void LaunchOverlay(
        string trollId,
        int durationSeconds,
        string senderLabel,
        string? screenshotDataUrl,
        string? memeUrl,
        string? memeTitle,
        string? memeCaption,
        int targetScore)
    {
        CloseActiveOverlay();

        var overlay = new TrollOverlayWindow(
            trollId: trollId,
            durationSeconds: durationSeconds,
            senderLabel: senderLabel,
            screenshotDataUrl: screenshotDataUrl,
            memeUrl: memeUrl,
            memeTitle: memeTitle,
            memeCaption: memeCaption,
            targetScore: targetScore,
            onCompleted: completedId =>
            {
                StopFpsCaptureTimer();
                _activeOverlay = null;
                _onMascotSay($"Zakończono tryb trollingu ({GetPolishTrollName(completedId)}). ZSA ULTRA daje 100% immunitetu!", "neutral");
                _onStateChanged();
            },
            onHellScheduleSubmit: (subject, reason) =>
            {
                var safeSubject = string.IsNullOrWhiteSpace(subject) ? "Matematyka" : subject.Trim();
                _economy.ActivateHellSchedule(safeSubject, reason ?? string.Empty, minutes: 5);
                _onStateChanged();
                _onMascotSay($"Piekielny Plan Lekcji aktywny przez 5 minut: 20 godzin dziennie przedmiotu {safeSubject}!", "angry");
            },
            onOpenApp: app => _onOpenApp(app),
            onPlaySound: sound => _audio.Play(sound),
            onEmergencyExit: () =>
            {
                StopAllActiveTrolls();
                _onEmergencyExit();
            });

        overlay.Closed += (_, _) =>
        {
            StopFpsCaptureTimer();
            if (ReferenceEquals(_activeOverlay, overlay))
            {
                _activeOverlay = null;
            }
        };

        _activeOverlay = overlay;
        overlay.Show();
        if (!TrollOverlayWindow.IsDesktopVisualTroll(trollId))
        {
            WebViewHostHelper.ForceBringToFront(overlay);
        }
    }

    private void StartTenMinuteAdBarrage(string senderLabel)
    {
        StopAdsBarrage();
        _adsBarrageCts = new CancellationTokenSource();
        var token = _adsBarrageCts.Token;

        _onMascotSay($"CENTRUM TROLLINGU ({senderLabel}): 10 minut reklam bez pomijania!", "angry");

        // 10 sequential non-skippable 60-second ads = 600s (10 minutes total)
        void SpawnNextAd(int index)
        {
            if (_disposed || token.IsCancellationRequested || index >= 10)
            {
                return;
            }

            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (_disposed || token.IsCancellationRequested) return;

                _adScheduler.SpawnAd(
                    ignorePremiumAndToggle: true,
                    onSkippedCallback: () => SpawnNextAd(index + 1),
                    forceHackerM: index == 0,
                    ownerWindow: null,
                    nonSkippable: true,
                    isLongExamAd: false,
                    customSkipSeconds: 60,
                    bypassConcurrencyLimit: true);
            });
        }

        SpawnNextAd(0);
    }

    private void StartFiveMinuteNewsStorm(string senderLabel)
    {
        StopNewsStorm();
        _newsStormRemainingTicks = 15; // 15 x 20s = 5 minutes (300s)
        _onMascotSay($"SZTORM NEWSÓW ZSA 24 ({senderLabel}): Pilne wydania co 20 sekund przez 5 minut!", "angry");

        void EmitBreakingNews()
        {
            var headline = BreakingNewsStormHeadlines[Random.Shared.Next(BreakingNewsStormHeadlines.Length)];
            var item = NewsBank.CreateLiveEventNews(
                "ZSA 24 PILNE",
                $"[TROLL: {senderLabel}] {headline}",
                "studio",
                "ŁOMŻA • WYDANIE SPECJALNE ZSA 24");
            _onPushBreakingNews(item);
            _audio.Play("bell");
        }

        EmitBreakingNews();
        _newsStormRemainingTicks--;

        _newsStormTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(20)
        };
        _newsStormTimer.Tick += (_, _) =>
        {
            if (_disposed || _newsStormRemainingTicks <= 0)
            {
                StopNewsStorm();
                return;
            }

            _newsStormRemainingTicks--;
            EmitBreakingNews();
        };
        _newsStormTimer.Start();
    }

    public void StopAllActiveTrolls()
    {
        StopFpsCaptureTimer();
        StopNewsStorm();
        StopAdsBarrage();
        CloseActiveOverlay();
    }

    private void CloseActiveOverlay()
    {
        if (_activeOverlay is not null)
        {
            var ov = _activeOverlay;
            _activeOverlay = null;
            try { ov.ForceClose(); } catch { }
        }
    }

    private void StopFpsCaptureTimer()
    {
        if (_fpsCaptureTimer is not null)
        {
            _fpsCaptureTimer.Stop();
            _fpsCaptureTimer = null;
        }
    }

    private void StopNewsStorm()
    {
        if (_newsStormTimer is not null)
        {
            _newsStormTimer.Stop();
            _newsStormTimer = null;
        }
        _newsStormRemainingTicks = 0;
    }

    private void StopAdsBarrage()
    {
        if (_adsBarrageCts is not null)
        {
            try { _adsBarrageCts.Cancel(); _adsBarrageCts.Dispose(); } catch { }
            _adsBarrageCts = null;
        }
    }

    public static string NormalizeTrollId(string? raw)
    {
        var key = (raw ?? "fps_1").Trim().ToLowerInvariant();
        return key switch
        {
            "1fps" or "fps1" or "fps_1" => "fps_1",
            "exam30" or "exam_30" => "exam_30",
            "ads10" or "ads_10" => "ads_10",
            "meme" or "meme5m" or "meme_5m" => "meme_5m",
            "contract" or "force_contract" => "force_contract",
            "news" or "news5m" or "news_5m" => "news_5m",
            "snake" or "megasnake" or "mega_snake" => "mega_snake",
            "schedule" or "hellschedule" or "hell_schedule" => "hell_schedule",
            "click" or "monetize" or "click_monetize" => "click_monetize",
            "upside" or "flip" or "upside_down" => "upside_down",
            "mono" or "bw" or "black_mono" => "black_mono",
            "coinflip" or "double_coinflip" => "double_coinflip",
            _ => "fps_1"
        };
    }

    public static string GetPolishTrollName(string trollId)
    {
        return NormalizeTrollId(trollId) switch
        {
            "fps_1" => "Tryb 1 FPS (30s)",
            "exam_30" => "Egzamin 30 Pytań",
            "ads_10" => "10 Minut Reklam Bez Pomijania",
            "meme_5m" => "Pełnoekranowy Mem ZSA (5 min)",
            "force_contract" => "Wymuszony Kontrakt Lojalnościowy",
            "news_5m" => "Sztorm Newsów ZSA 24 (5 min)",
            "mega_snake" => "Mega-Wąż (18 segmentów + chaos)",
            "hell_schedule" => "Piekielny Plan Lekcji (20 lekcji/dzień)",
            "click_monetize" => "Monetyzacja Kliknięć BLIK",
            "upside_down" => "Ekran Do Góry Nogami 180°",
            "black_mono" => "Tryb Czarno-Biały Noir",
            "double_coinflip" => "Podwójny Rzut Monetą Restartu",
            _ => trollId
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pollTimer.Stop();
        StopAllActiveTrolls();
    }
}
