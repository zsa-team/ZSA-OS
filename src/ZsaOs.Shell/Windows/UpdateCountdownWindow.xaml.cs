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
    private const int CountdownTotalSeconds = 30;

    private readonly Action _onCountdownCompleted;
    private readonly Action<string> _onPlaySound;
    private readonly Action? _onEmergencyExit;
    private readonly DispatcherTimer _timer;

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

        string cleanVersion = string.IsNullOrWhiteSpace(changelog.Version)
            ? "9.0.1"
            : changelog.Version.Trim().TrimStart('v', 'V');

        TxtUpdateHeading.Text = $"BARDZO WAŻNA AKTUALIZACJA SYSTEMU ZSA OS {cleanVersion}";
        TxtUpdateSubtitle.Text = realWindowsReboot
            ? $"Pakiet „{changelog.Title}” wymaga prawdziwego ponownego uruchomienia systemu Windows. Zapisz wszystkie otwarte pliki!"
            : $"Pakiet „{changelog.Title}” jest gotowy do wdrożenia. Nastąpi bezpieczne ponowne uruchomienie powłoki ZSA OS 9.0.1 (bez utraty plików).";

        if (realWindowsReboot)
        {
            ModeBadge.Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x11, 0x15));
            ModeBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
            TxtModeBadge.Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5));
            TxtModeBadge.Text = "UWAGA: PRAWDZIWY RESTART WINDOWS";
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
            var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
            if (actualKey == Key.W &&
                (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt)) ==
                (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt))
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
            > 20 => "Weryfikacja podpisu cyfrowego jądra ZSA-NT 9.0.1 oraz rejestru Sali 603...",
            > 10 => "Ładowanie sterownika mister_e_603_rigor.sys i przygotowanie raportu dla ZSA 24 TV...",
            > 5 => "Zamykanie nieautoryzowanych zakładek i pakowanie dziennika zmian...",
            _ => "UWAGA: Inicjowanie procedury ponownego uruchomienia systemu!"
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
