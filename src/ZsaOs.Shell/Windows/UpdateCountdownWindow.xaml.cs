using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class UpdateCountdownWindow : Window
{
    private const int CountdownTotalSeconds = 15;

    private readonly Action _onCountdownCompleted;
    private readonly Action<string> _onPlaySound;
    private readonly Action? _onEmergencyExit;
    private readonly DispatcherTimer _timer;
    private readonly bool _realWindowsReboot;
    private readonly string _cleanVersion;

    private int _remainingSeconds = CountdownTotalSeconds;
    private bool _allowClose;
    private bool _completedInvoked;

    public UpdateCountdownWindow(
        PendingUpdateChangelog changelog,
        bool realWindowsReboot,
        Action onCountdownCompleted,
        Action<string> onPlaySound,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();
        _onCountdownCompleted = onCountdownCompleted;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;
        _realWindowsReboot = realWindowsReboot;

        _cleanVersion = string.IsNullOrWhiteSpace(changelog.Version)
            ? ZsaVersionInfo.AppVersion
            : changelog.Version.Trim().TrimStart('v', 'V');

        TxtUpdateHeading.Text = $"AKTUALIZACJA SYSTEMU ZSA OS {_cleanVersion}";
        TxtUpdateSubtitle.Text = realWindowsReboot
            ? $"Pakiet „{changelog.Title}” wymaga prawdziwego ponownego uruchomienia systemu Windows. Zapisz wszystkie otwarte pliki!"
            : $"Pakiet „{changelog.Title}” jest gotowy do instalacji. Powłoka ZSA OS {_cleanVersion} uruchomi się ponownie automatycznie bez restartu systemu Windows i bez utraty otwartych plików.";

        if (realWindowsReboot)
        {
            ModeBadge.Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x11, 0x15));
            ModeBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
            TxtModeBadge.Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5));
            TxtModeBadge.Text = "UWAGA: PRAWDZIWY RESTART WINDOWS";
        }
        else
        {
            TxtModeBadge.Text = "RESTART POWŁOKI ZSA OS (BEZ RESTARTU WINDOWS)";
        }

        CountdownProgress.Maximum = CountdownTotalSeconds;
        UpdateCountdownVisuals();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += OnSecondTick;

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);

        Loaded += (_, _) =>
        {
            _onPlaySound("bell");
            _timer.Start();
        };
        Closing += OnWindowClosing;
        Closed += (_, _) => _timer.Stop();
        PreviewKeyDown += (_, e) =>
        {
            if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
            {
                e.Handled = true;
                _onEmergencyExit?.Invoke();
            }
        };
    }

    private void OnSecondTick(object? sender, EventArgs e)
    {
        _remainingSeconds--;
        UpdateCountdownVisuals();

        if (_remainingSeconds == 5)
        {
            _onPlaySound("alarm");
        }

        if (_remainingSeconds <= 0)
        {
            _timer.Stop();
            if (!_completedInvoked)
            {
                _completedInvoked = true;
                _allowClose = true;
                Close();
                _onCountdownCompleted();
            }
        }
    }

    private void UpdateCountdownVisuals()
    {
        int clamped = Math.Clamp(_remainingSeconds, 0, CountdownTotalSeconds);
        TxtCountdown.Text = $"00:{clamped:D2}";
        CountdownProgress.Value = CountdownTotalSeconds - clamped;

        TxtStageHint.Text = clamped switch
        {
            > 10 => $"Weryfikacja podpisu cyfrowego i sumy SHA-256 pakietu ZSA OS {_cleanVersion}...",
            > 5 => "Przygotowanie bezpiecznej aktualizacji powłoki ZSA OS (bez restartu systemu Windows)...",
            > 2 => "Zamykanie aktywnych okien ZSA OS i zabezpieczanie stanu użytkownika...",
            _ => _realWindowsReboot
                ? "UWAGA: Inicjowanie ponownego uruchomienia systemu Windows!"
                : $"Inicjowanie czystego ponownego uruchomienia powłoki ZSA OS {_cleanVersion}!"
        };
    }

    public void ForceClose()
    {
        _allowClose = true;
        _timer.Stop();
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
        }
    }
}
