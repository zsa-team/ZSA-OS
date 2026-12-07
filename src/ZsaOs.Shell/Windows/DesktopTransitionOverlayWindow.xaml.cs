using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

/// <summary>
/// GPU-accelerated Indeks transition overlay for virtual desktop / Incognito switches
/// (~310ms QuarticEase) and the warm Indeks paper Desktop Entry Reveal.
/// </summary>
public partial class DesktopTransitionOverlayWindow : Window
{
    private static readonly SolidColorBrush PaperScrimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0xDC, 0xF5, 0xF2, 0xE8)));
    private static readonly SolidColorBrush PaperCardBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xFA, 0xF3)));
    private static readonly SolidColorBrush PaperCardBorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x21)));
    private static readonly SolidColorBrush PaperInkBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x21)));
    private static readonly SolidColorBrush CobaltTintBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xEA, 0xF7)));
    private static readonly SolidColorBrush CobaltBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x26, 0x48, 0xC7)));

    private static readonly SolidColorBrush IncognitoScrimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0xE6, 0x12, 0x14, 0x16)));
    private static readonly SolidColorBrush IncognitoCardBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1A, 0x1C, 0x20)));
    private static readonly SolidColorBrush IncognitoTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xFA, 0xF3)));
    private static readonly SolidColorBrush IncognitoEmblemBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x1C)));

    private int _animGeneration;
    private Action? _pendingMidpoint;
    private bool _allowClose;

    public DesktopTransitionOverlayWindow()
    {
        InitializeComponent();

        SourceInitialized += (_, _) => ApplyOverlayStyles();
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    public void ForceClose()
    {
        _allowClose = true;
        _animGeneration++;
        CancelAllAnimations();
        InvokePendingMidpointSafe();
        Close();
    }

    /// <summary>
    /// Plays a silky ~310ms GPU-accelerated QuarticEase directional slide/fade transition card,
    /// invoking onMidpoint halfway through (~145ms) so the desktop switch occurs cleanly behind the card.
    /// </summary>
    public void PlayTransition(string desktopName, bool isIncognito, int direction, Action? onMidpoint = null)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => PlayTransition(desktopName, isIncognito, direction, onMidpoint));
            return;
        }

        // Flush any interrupted prior transition's midpoint immediately so desktop state never gets stuck
        InvokePendingMidpointSafe();
        _pendingMidpoint = onMidpoint;

        int gen = ++_animGeneration;

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        CancelAllAnimations();

        EntryRevealLayer.Visibility = Visibility.Collapsed;
        DesktopSwitchLayer.Visibility = Visibility.Visible;

        ApplyVisualTheme(desktopName, isIncognito, direction);

        double dirSign = direction >= 0 ? 1.0 : -1.0;
        double scrimSlideIn = dirSign * 56.0;
        double cardSlideIn = dirSign * 96.0;
        double cardSlideOut = -dirSign * 68.0;

        ScrimBackdrop.Opacity = 0;
        ScrimTranslate.X = scrimSlideIn;
        TransitionCard.Opacity = 0;
        CardTranslate.X = cardSlideIn;

        if (!IsVisible)
        {
            Show();
        }
        Topmost = true;

        var easeOut = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var phase1Dur = TimeSpan.FromMilliseconds(145);

        var scrimFadeIn = new DoubleAnimation(0, 1, phase1Dur) { EasingFunction = easeOut };
        var scrimMoveIn = new DoubleAnimation(scrimSlideIn, 0, phase1Dur) { EasingFunction = easeOut };
        var cardFadeIn = new DoubleAnimation(0, 1, phase1Dur) { EasingFunction = easeOut };
        var cardMoveIn = new DoubleAnimation(cardSlideIn, 0, phase1Dur) { EasingFunction = easeOut };

        cardMoveIn.Completed += (_, _) =>
        {
            if (_allowClose || gen != _animGeneration) return;

            InvokePendingMidpointSafe();

            var easeIn = new QuarticEase { EasingMode = EasingMode.EaseIn };
            var phase2Dur = TimeSpan.FromMilliseconds(165);

            var scrimFadeOut = new DoubleAnimation(1, 0, phase2Dur) { EasingFunction = easeIn };
            var cardFadeOut = new DoubleAnimation(1, 0, phase2Dur) { EasingFunction = easeIn };
            var cardMoveOut = new DoubleAnimation(0, cardSlideOut, phase2Dur) { EasingFunction = easeIn };

            cardFadeOut.Completed += (_, _) =>
            {
                if (_allowClose || gen != _animGeneration) return;
                DesktopSwitchLayer.Visibility = Visibility.Collapsed;
                Hide();
            };

            ScrimBackdrop.BeginAnimation(OpacityProperty, scrimFadeOut);
            TransitionCard.BeginAnimation(OpacityProperty, cardFadeOut);
            CardTranslate.BeginAnimation(TranslateTransform.XProperty, cardMoveOut);
        };

        ScrimBackdrop.BeginAnimation(OpacityProperty, scrimFadeIn);
        ScrimTranslate.BeginAnimation(TranslateTransform.XProperty, scrimMoveIn);
        TransitionCard.BeginAnimation(OpacityProperty, cardFadeIn);
        CardTranslate.BeginAnimation(TranslateTransform.XProperty, cardMoveIn);
    }

    /// <summary>
    /// Seamless native WPF Indeks paper reveal after BootExamWindow finishes its entry sequence.
    /// Instantly presents warm #F5F2E8 Indeks paper with the signature cobalt ZSA OS mark, invokes
    /// onRevealStarted so the live desktop/taskbar can paint cleanly underneath, holds 120ms, then
    /// smoothly dissolves (Opacity 1 -> 0 + Scale 1.0 -> 1.03, 420ms QuarticEase Out).
    /// </summary>
    public void PlayDesktopEntryReveal(string userName, bool isDemo, Action? onRevealStarted = null)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => PlayDesktopEntryReveal(userName, isDemo, onRevealStarted));
            return;
        }

        InvokePendingMidpointSafe();
        int gen = ++_animGeneration;

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        CancelAllAnimations();

        DesktopSwitchLayer.Visibility = Visibility.Collapsed;
        EntryRevealLayer.Visibility = Visibility.Visible;

        string cleanUser = string.IsNullOrWhiteSpace(userName)
            ? string.Empty
            : userName.Trim();
        TxtEntryWelcome.Text = string.IsNullOrEmpty(cleanUser)
            ? "Witaj"
            : $"Witaj, {cleanUser}";
        TxtEntryVersionBadge.Text = isDemo ? "ZSA OS 9.4.3 Demo" : "ZSA OS 9.4.3";

        EntryRevealLayer.Opacity = 1.0;
        EntryRevealScale.ScaleX = 1.0;
        EntryRevealScale.ScaleY = 1.0;

        if (!IsVisible)
        {
            Show();
        }
        Topmost = true;

        if (onRevealStarted is not null)
        {
            try
            {
                onRevealStarted();
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("DesktopTransition", "Błąd callbacku onRevealStarted podczas odsłaniania pulpitu.", ex);
            }
        }

        var holdDelay = TimeSpan.FromMilliseconds(120);
        var revealDur = TimeSpan.FromMilliseconds(420);
        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };

        var layerFadeOut = new DoubleAnimation(1.0, 0.0, revealDur)
        {
            BeginTime = holdDelay,
            EasingFunction = ease
        };
        var scaleXAnim = new DoubleAnimation(1.0, 1.03, revealDur)
        {
            BeginTime = holdDelay,
            EasingFunction = ease
        };
        var scaleYAnim = new DoubleAnimation(1.0, 1.03, revealDur)
        {
            BeginTime = holdDelay,
            EasingFunction = ease
        };

        layerFadeOut.Completed += (_, _) =>
        {
            if (_allowClose || gen != _animGeneration) return;
            EntryRevealLayer.Visibility = Visibility.Collapsed;
            Hide();
        };

        EntryRevealLayer.BeginAnimation(OpacityProperty, layerFadeOut);
        EntryRevealScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
        EntryRevealScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
    }

    private void CancelAllAnimations()
    {
        ScrimBackdrop.BeginAnimation(OpacityProperty, null);
        ScrimTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        TransitionCard.BeginAnimation(OpacityProperty, null);
        CardTranslate.BeginAnimation(TranslateTransform.XProperty, null);

        EntryRevealLayer.BeginAnimation(OpacityProperty, null);
        EntryRevealScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        EntryRevealScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
    }

    private void ApplyVisualTheme(string desktopName, bool isIncognito, int direction)
    {
        string normalizedName = string.IsNullOrWhiteSpace(desktopName)
            ? (isIncognito ? "PULPIT INCOGNITO" : "PULPIT 1")
            : desktopName.Trim().ToUpperInvariant();

        WipeLeadingAccent.Visibility = direction >= 0 ? Visibility.Visible : Visibility.Collapsed;
        WipeTrailingAccent.Visibility = direction < 0 ? Visibility.Visible : Visibility.Collapsed;

        if (isIncognito)
        {
            ScrimBackdrop.Background = IncognitoScrimBrush;
            TransitionCard.Background = IncognitoCardBgBrush;
            TransitionCard.BorderBrush = CobaltBrush;
            CardTopAccent.Background = CobaltBrush;
            EmblemBox.Background = IncognitoEmblemBgBrush;
            EmblemBox.BorderBrush = CobaltBrush;

            DesktopGlyph.Visibility = Visibility.Collapsed;
            IncognitoShieldGlyph.Visibility = Visibility.Visible;

            TxtEyebrow.Text = "INCOGNITO";
            TxtEyebrow.Foreground = CobaltBrush;
            TxtDesktopTitle.Text = "PULPIT INCOGNITO";
            TxtDesktopTitle.Foreground = IncognitoTextBrush;
        }
        else
        {
            ScrimBackdrop.Background = PaperScrimBrush;
            TransitionCard.Background = PaperCardBgBrush;
            TransitionCard.BorderBrush = PaperCardBorderBrush;
            CardTopAccent.Background = CobaltBrush;
            EmblemBox.Background = CobaltTintBrush;
            EmblemBox.BorderBrush = CobaltBrush;

            DesktopGlyph.Visibility = Visibility.Visible;
            IncognitoShieldGlyph.Visibility = Visibility.Collapsed;

            TxtEyebrow.Text = "PULPIT WIRTUALNY";
            TxtEyebrow.Foreground = CobaltBrush;
            TxtDesktopTitle.Text = normalizedName;
            TxtDesktopTitle.Foreground = PaperInkBrush;
        }
    }

    private void InvokePendingMidpointSafe()
    {
        var cb = _pendingMidpoint;
        _pendingMidpoint = null;
        if (cb is null) return;
        try
        {
            cb();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("DesktopTransition", "Błąd podczas wykonywania przełączenia pulpitu w połowie animacji.", ex);
        }
    }

    private void ApplyOverlayStyles()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
            ShellWin32.SetWindowLong(
                hwnd,
                ShellWin32.GWL_EXSTYLE,
                exStyle | ShellWin32.WS_EX_TOOLWINDOW | ShellWin32.WS_EX_NOACTIVATE | ShellWin32.WS_EX_TRANSPARENT);
        }
        catch
        {
            // Non-fatal
        }
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}
