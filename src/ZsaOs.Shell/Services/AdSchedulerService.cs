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

    public void Stop()
    {
        _timer.Stop();
        CloseAllAds(force: true);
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

        PositionNonOverlapping(popup);
        popup.ResolveCollisionsCallback = ResolveAdCollisions;
        popup.Closed += (_, _) => _activeAds.Remove(popup);
        _activeAds.Add(popup);
        popup.Show();
        return popup;
    }

    private void PositionNonOverlapping(AdPopupWindow popup)
    {
        if (_activeAds.Count == 0) return;

        double fullW = SystemParameters.PrimaryScreenWidth;
        double fullH = SystemParameters.PrimaryScreenHeight;
        double w = popup.Width;
        double h = popup.Height;
        double maxX = Math.Max(10.0, fullW - w - 10.0);
        double maxY = Math.Max(10.0, fullH - h - 10.0);

        var existingRects = _activeAds.Select(ad => ad.GetDipBounds()).ToList();
        const double pad = 16.0;

        double bestX = popup.Left;
        double bestY = popup.Top;
        double bestOverlapArea = double.MaxValue;

        // Deterministic screen corners + 36 random candidates
        var candidates = new List<(double X, double Y)>(40)
        {
            (10.0, 10.0),
            (maxX, 10.0),
            (10.0, maxY),
            (maxX, maxY)
        };
        for (int i = 0; i < 36; i++)
        {
            double cx = 10.0 + Random.Shared.NextDouble() * Math.Max(1.0, maxX - 10.0);
            double cy = 10.0 + Random.Shared.NextDouble() * Math.Max(1.0, maxY - 10.0);
            candidates.Add((cx, cy));
        }

        foreach (var (cx, cy) in candidates)
        {
            double overlapArea = 0.0;
            foreach (var r in existingRects)
            {
                double ox = Math.Min(cx + w + pad, r.Right) - Math.Max(cx - pad, r.Left);
                double oy = Math.Min(cy + h + pad, r.Bottom) - Math.Max(cy - pad, r.Top);
                if (ox > 0.0 && oy > 0.0)
                {
                    overlapArea += ox * oy;
                }
            }

            if (overlapArea <= 0.0)
            {
                popup.Left = cx;
                popup.Top = cy;
                return;
            }

            if (overlapArea < bestOverlapArea)
            {
                bestOverlapArea = overlapArea;
                bestX = cx;
                bestY = cy;
            }
        }

        popup.Left = bestX;
        popup.Top = bestY;
    }

    private void ResolveAdCollisions(AdPopupWindow mover, double maxX, double maxY)
    {
        if (_activeAds.Count < 2) return;

        const double pad = 8.0;

        for (int i = 0; i < _activeAds.Count; i++)
        {
            var other = _activeAds[i];
            if (ReferenceEquals(other, mover) || !other.IsVisible) continue;

            double aLeft = mover.PixelX;
            double aTop = mover.PixelY;
            double aW = mover.PixelWidth;
            double aH = mover.PixelHeight;

            double bLeft = other.PixelX;
            double bTop = other.PixelY;
            double bW = other.PixelWidth;
            double bH = other.PixelHeight;

            double overlapX = Math.Min(aLeft + aW, bLeft + bW) - Math.Max(aLeft, bLeft) + pad;
            double overlapY = Math.Min(aTop + aH, bTop + bH) - Math.Max(aTop, bTop) + pad;

            if (overlapX <= 0.0 || overlapY <= 0.0) continue;

            if (overlapX < overlapY)
            {
                double dir = (aLeft + aW * 0.5) < (bLeft + bW * 0.5) ? -1.0 : 1.0;
                if (other.IsHoverPaused)
                {
                    mover.SetPixelPositionClamped(aLeft + overlapX * dir, aTop, maxX, maxY);
                    mover.VelocityX = Math.Max(60.0, Math.Abs(mover.VelocityX)) * dir;
                }
                else
                {
                    double push = overlapX * 0.52;
                    mover.SetPixelPositionClamped(aLeft + push * dir, aTop, maxX, maxY);
                    other.SetPixelPositionClamped(bLeft - push * dir, bTop, maxX, maxY);

                    if ((mover.VelocityX - other.VelocityX) * dir < 0.0)
                    {
                        (mover.VelocityX, other.VelocityX) = (other.VelocityX, mover.VelocityX);
                    }
                    if (mover.VelocityX * dir < 0.0)
                    {
                        mover.VelocityX = Math.Abs(mover.VelocityX) * dir;
                    }
                    if (other.VelocityX * (-dir) < 0.0)
                    {
                        other.VelocityX = Math.Abs(other.VelocityX) * (-dir);
                    }
                }
            }
            else
            {
                double dir = (aTop + aH * 0.5) < (bTop + bH * 0.5) ? -1.0 : 1.0;
                if (other.IsHoverPaused)
                {
                    mover.SetPixelPositionClamped(aLeft, aTop + overlapY * dir, maxX, maxY);
                    mover.VelocityY = Math.Max(60.0, Math.Abs(mover.VelocityY)) * dir;
                }
                else
                {
                    double push = overlapY * 0.52;
                    mover.SetPixelPositionClamped(aLeft, aTop + push * dir, maxX, maxY);
                    other.SetPixelPositionClamped(bLeft, bTop - push * dir, maxX, maxY);

                    if ((mover.VelocityY - other.VelocityY) * dir < 0.0)
                    {
                        (mover.VelocityY, other.VelocityY) = (other.VelocityY, mover.VelocityY);
                    }
                    if (mover.VelocityY * dir < 0.0)
                    {
                        mover.VelocityY = Math.Abs(mover.VelocityY) * dir;
                    }
                    if (other.VelocityY * (-dir) < 0.0)
                    {
                        other.VelocityY = Math.Abs(other.VelocityY) * (-dir);
                    }
                }
            }
        }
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
