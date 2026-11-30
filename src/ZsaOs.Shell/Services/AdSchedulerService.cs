using System.Windows;
using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Windows;

namespace ZsaOs.Shell.Services;

public sealed class AdSchedulerService : IDisposable
{
    public const int MaxConcurrentAds = 2;
    public const int ChaosMaxConcurrentAds = 3;

    private readonly EconomyService _economy;
    private readonly AudioService _audio;
    private readonly Func<bool> _isBlockedByModalGate;
    private readonly Action<string> _openAppCallback;
    private readonly Action _stateChangedCallback;
    private readonly Action<string, string> _mascotSayCallback;
    private readonly Action? _onEmergencyExit;
    private readonly List<AdPopupWindow> _activeAds = new();
    private readonly DispatcherTimer _timer;

    private int _sessionAdsSpawned;
    private bool _sessionHackerAdShown;
    private bool _disposed;

    public int ActiveAdCount => _activeAds.Count;

    public AdSchedulerService(
        EconomyService economy,
        AudioService audio,
        Func<bool> isBlockedByModalGate,
        Action<string> openAppCallback,
        Action stateChangedCallback,
        Action<string, string> mascotSayCallback,
        Action? onEmergencyExit = null)
    {
        _economy = economy;
        _audio = audio;
        _isBlockedByModalGate = isBlockedByModalGate;
        _openAppCallback = openAppCallback;
        _stateChangedCallback = stateChangedCallback;
        _mascotSayCallback = mascotSayCallback;
        _onEmergencyExit = onEmergencyExit;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(55)
        };
        _timer.Tick += (_, _) => OnScheduledTick();
    }

    public void Start()
    {
        SyncIntervalFromSettings();
        _timer.Start();
    }

    public void SyncIntervalFromSettings()
    {
        var snapshot = _economy.GetSnapshot();
        var sec = Math.Clamp(snapshot.Settings.AdIntervalSeconds, 20, 300);
        if (snapshot.Settings.AdChaosMode)
        {
            sec = Math.Max(15, sec / 2);
        }
        _timer.Interval = TimeSpan.FromSeconds(sec);

        if (snapshot.IsPremium || !snapshot.Settings.AdsEnabled)
        {
            CloseAllAds(force: true);
        }
    }

    private void OnScheduledTick()
    {
        if (_disposed || _isBlockedByModalGate()) return;

        var snapshot = _economy.GetSnapshot();
        if (snapshot.IsPremium || !snapshot.Settings.AdsEnabled) return;

        SpawnAd(ignorePremiumAndToggle: false);
    }

    public bool SpawnHackerAdNow()
    {
        return SpawnAd(ignorePremiumAndToggle: true, forceHackerM: true);
    }

    public bool SpawnAd(
        bool ignorePremiumAndToggle = false,
        Action? onSkippedCallback = null,
        bool forceHackerM = false,
        Window? ownerWindow = null,
        bool nonSkippable = false,
        bool isLongExamAd = false,
        int? customSkipSeconds = null,
        bool bypassConcurrencyLimit = false)
    {
        return SpawnAdWindow(
            ignorePremiumAndToggle: ignorePremiumAndToggle,
            onSkippedCallback: onSkippedCallback,
            forceHackerM: forceHackerM,
            ownerWindow: ownerWindow,
            nonSkippable: nonSkippable,
            isLongExamAd: isLongExamAd,
            customSkipSeconds: customSkipSeconds,
            bypassConcurrencyLimit: bypassConcurrencyLimit) is not null;
    }

    public AdPopupWindow? SpawnAdWindow(
        bool ignorePremiumAndToggle = false,
        Action? onSkippedCallback = null,
        bool forceHackerM = false,
        Window? ownerWindow = null,
        bool nonSkippable = false,
        bool isLongExamAd = false,
        int? customSkipSeconds = null,
        bool bypassConcurrencyLimit = false)
    {
        if (_disposed) return null;

        var snapshot = _economy.GetSnapshot();
        if (!ignorePremiumAndToggle && (snapshot.IsPremium || !snapshot.Settings.AdsEnabled))
        {
            return null;
        }

        bool isChaos = snapshot.Settings.AdChaosMode;
        int concurrencyLimit = isChaos ? ChaosMaxConcurrentAds : MaxConcurrentAds;
        if (!bypassConcurrencyLimit && _activeAds.Count >= concurrencyLimit)
        {
            return null;
        }

        // Guarantee at least one Haker M. hijacked ad within the first 3 ads of a session
        bool shouldForceHacker = forceHackerM || (!nonSkippable && !isLongExamAd && !_sessionHackerAdShown && _sessionAdsSpawned >= 2);
        var adCopy = CatalogData.GetRandomAd(forceHackerM: shouldForceHacker);
        _sessionAdsSpawned++;

        bool isHackerAd = string.Equals(adCopy.Template, "hacker_m", StringComparison.OrdinalIgnoreCase);
        if (isHackerAd)
        {
            _sessionHackerAdShown = true;
        }

        int skipSeconds = customSkipSeconds.HasValue
            ? Math.Max(5, customSkipSeconds.Value)
            : (isLongExamAd ? 25 : (isHackerAd ? 10 : 15));

        var popup = new AdPopupWindow(
            adCopy: adCopy,
            skipSeconds: skipSeconds,
            chaosMode: isChaos,
            onSkipped: (id, watchedSec) =>
            {
                var completion = _economy.RecordAdSkipped(id, watchedSec);
                _audio.Play("coin");
                if (completion.Completed)
                {
                    _audio.Play("pass");
                    _mascotSayCallback("Brawo! Ukończono Quest Odkupienia — masz 60 minut przepustki AI i Gier!", "happy");
                }
                _stateChangedCallback();
                onSkippedCallback?.Invoke();
            },
            onEarlyCloseAttempt: (id, remainingSec) =>
            {
                _economy.RecordAdEarlyClose(id, remainingSec);
                _audio.Play("fail");
                _mascotSayCallback($"ALT+F4 zablokowane! Nie uciekaj z reklamy ({remainingSec}s do końca)! Odblokuj w ZSA Premium (-40% rocznie).", "angry");
                _stateChangedCallback();

                var latest = _economy.GetSnapshot();
                if (!nonSkippable && !isLongExamAd && latest.Settings.AdChaosMode && !latest.IsPremium && _activeAds.Count < ChaosMaxConcurrentAds)
                {
                    SpawnAd(ignorePremiumAndToggle: false);
                }
            },
            onOpenApp: app => _openAppCallback(app),
            onPlaySound: sound => _audio.Play(sound),
            ownerWindow: ownerWindow,
            nonSkippable: nonSkippable,
            isLongExamAd: isLongExamAd,
            onEmergencyExit: _onEmergencyExit);

        popup.Closed += (_, _) => _activeAds.Remove(popup);
        _activeAds.Add(popup);
        popup.Show();
        return popup;
    }

    public void CloseAllAds(bool force = true)
    {
        foreach (var ad in _activeAds.ToList())
        {
            if (force)
            {
                ad.ForceClose();
            }
            else
            {
                ad.Close();
            }
        }
        _activeAds.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        CloseAllAds(force: true);
    }
}
