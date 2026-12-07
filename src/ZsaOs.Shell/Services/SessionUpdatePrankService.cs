using System.Windows.Threading;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// ZSA OS 9.4.3 Recurring 10-Minute 33.3% Reboot Coin-Flip &amp; Very Important Update Scheduler.
/// Triggers CoinFlipRebootWindow every Settings.CoinFlipIntervalMinutes (default 10 min)
/// ONLY on the Free plan (disabled automatically on Monthly / Annual / ULTRA Premium).
/// </summary>
public sealed class SessionUpdatePrankService : IDisposable
{
    private readonly EconomyService _economy;
    private readonly Func<bool> _isBusy;
    private readonly Action<bool> _onTriggerCoinFlip;
    private readonly Action _onTriggerUpdatePrank;
    private readonly DispatcherTimer _timer;

    private DateTimeOffset _lastCoinFlipAt;
    private bool _disposed;

    public SessionUpdatePrankService(
        EconomyService economy,
        Func<bool> isBusy,
        Action<bool> onTriggerCoinFlip,
        Action onTriggerUpdatePrank)
    {
        _economy = economy;
        _isBusy = isBusy;
        _onTriggerCoinFlip = onTriggerCoinFlip;
        _onTriggerUpdatePrank = onTriggerUpdatePrank;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _timer.Tick += (_, _) => OnPollTick();
    }

    public void Start()
    {
        if (_disposed) return;
        _lastCoinFlipAt = DateTimeOffset.Now;
        SyncFromSettings();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    public void SyncFromSettings()
    {
        if (_disposed) return;
        var snapshot = _economy.GetSnapshot();
        var settings = snapshot.Settings;

        if (!snapshot.IsPremium && settings.CoinFlipRebootEnabled)
        {
            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }
        else
        {
            _timer.Stop();
        }
    }

    public bool TriggerCoinFlipNow(bool doubleFlip = false)
    {
        if (_disposed || _isBusy()) return false;
        _lastCoinFlipAt = DateTimeOffset.Now;
        ZsaLogger.LogInfo("CoinFlipReboot", $"Uruchamiam losowanie restartu ZSA OS 9.4.3 (doubleFlip={doubleFlip}).");
        _onTriggerCoinFlip(doubleFlip);
        return true;
    }

    public bool TriggerNow()
    {
        if (_disposed || _isBusy()) return false;
        _lastCoinFlipAt = DateTimeOffset.Now;
        ZsaLogger.LogInfo("UpdatePrank", "Ręczne wywołanie Bardzo Ważnej Aktualizacji ZSA OS 9.4.3.");
        _onTriggerUpdatePrank();
        return true;
    }

    private void OnPollTick()
    {
        if (_disposed || _isBusy()) return;

        var snapshot = _economy.GetSnapshot();
        var settings = snapshot.Settings;
        if (snapshot.IsPremium || !settings.CoinFlipRebootEnabled)
        {
            _timer.Stop();
            return;
        }

        int intervalMinutes = Math.Clamp(settings.CoinFlipIntervalMinutes, 1, 60);
        if (DateTimeOffset.Now - _lastCoinFlipAt >= TimeSpan.FromMinutes(intervalMinutes))
        {
            _lastCoinFlipAt = DateTimeOffset.Now;
            ZsaLogger.LogInfo("CoinFlipReboot", $"Upłynęło {intervalMinutes} min na planie Free — uruchamiam losowanie monety 33.3% RESTART PC!");
            _onTriggerCoinFlip(false);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
