using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

/// <summary>
/// Lightweight GPU-animated (~320ms CubicEase) directional slide/wipe transition card
/// in strict Indeks style for virtual desktop and Incognito Desktop switches in ZSA OS 9.4.0.
/// </summary>
public partial class DesktopTransitionOverlayWindow : Window
{
    private static readonly SolidColorBrush PaperScrimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0xDC, 0xF5, 0xF2, 0xE8)));
    private static readonly SolidColorBrush PaperCardBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xFA, 0xF3)));
    private static readonly SolidColorBrush PaperCardBorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x21)));
    private static readonly SolidColorBrush PaperInkBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x21)));
    private static readonly SolidColorBrush PaperMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x59, 0x5C, 0x55)));
    private static readonly SolidColorBrush CobaltTintBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xEA, 0xF7)));
    private static readonly SolidColorBrush CobaltBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x26, 0x48, 0xC7)));

    private static readonly SolidColorBrush IncognitoScrimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0xE6, 0x16, 0x18, 0x16)));
    private static readonly SolidColorBrush IncognitoCardBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x21)));
    private static readonly SolidColorBrush IncognitoTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xFA, 0xF3)));
    private static readonly SolidColorBrush IncognitoSubBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xEA, 0xF7)));
    private static readonly SolidColorBrush IncognitoEmblemBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x16, 0x18, 0x16)));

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
        InvokePendingMidpointSafe();
        Close();
    }

    /// <summary>
    /// Plays a ~320ms GPU-accelerated directional slide/wipe transition card,
    /// invoking onMidpoint halfway through (~150ms) so the desktop switch occurs cleanly behind the card.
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

        ApplyVisualTheme(desktopName, isIncognito, direction);

        // Cancel running animations cleanly
        ScrimBackdrop.BeginAnimation(OpacityProperty, null);
        ScrimTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        TransitionCard.BeginAnimation(OpacityProperty, null);
        CardTranslate.BeginAnimation(TranslateTransform.XProperty, null);

        double dirSign = direction >= 0 ? 1.0 : -1.0;
        double scrimSlideIn = dirSign * 64.0;
        double cardSlideIn = dirSign * 110.0;
        double cardSlideOut = -dirSign * 72.0;

        ScrimBackdrop.Opacity = 0;
        ScrimTranslate.X = scrimSlideIn;
        TransitionCard.Opacity = 0;
        CardTranslate.X = cardSlideIn;

        if (!IsVisible)
        {
            Show();
        }
        Topmost = true;

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var phase1Dur = TimeSpan.FromMilliseconds(150);

        var scrimFadeIn = new DoubleAnimation(0, 1, phase1Dur) { EasingFunction = easeOut };
        var scrimMoveIn = new DoubleAnimation(scrimSlideIn, 0, phase1Dur) { EasingFunction = easeOut };
        var cardFadeIn = new DoubleAnimation(0, 1, phase1Dur) { EasingFunction = easeOut };
        var cardMoveIn = new DoubleAnimation(cardSlideIn, 0, phase1Dur) { EasingFunction = easeOut };

        cardMoveIn.Completed += (_, _) =>
        {
            if (gen != _animGeneration) return;

            InvokePendingMidpointSafe();

            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var phase2Dur = TimeSpan.FromMilliseconds(170);

            var scrimFadeOut = new DoubleAnimation(1, 0, phase2Dur) { EasingFunction = easeIn };
            var cardFadeOut = new DoubleAnimation(1, 0, phase2Dur) { EasingFunction = easeIn };
            var cardMoveOut = new DoubleAnimation(0, cardSlideOut, phase2Dur) { EasingFunction = easeIn };

            cardFadeOut.Completed += (_, _) =>
            {
                if (gen != _animGeneration) return;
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

            TxtEyebrow.Text = "INCOGNITO 2.0 • IZOLOWANA PIASKOWNICA";
            TxtEyebrow.Foreground = CobaltBrush;
            TxtDesktopTitle.Text = "PULPIT INCOGNITO • ZERO ŚLADÓW";
            TxtDesktopTitle.Foreground = IncognitoTextBrush;
            TxtDesktopSubtitle.Text = "JOB OBJECT + 2-PASS WIPE + CZYSTY SCHOWEK";
            TxtDesktopSubtitle.Foreground = IncognitoSubBrush;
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

            TxtEyebrow.Text = "ZSA OS 9.4.0 • PULPIT WIRTUALNY";
            TxtEyebrow.Foreground = CobaltBrush;
            TxtDesktopTitle.Text = normalizedName;
            TxtDesktopTitle.Foreground = PaperInkBrush;
            TxtDesktopSubtitle.Text = "PRZEŁĄCZANIE PRZESTRZENI ROBOCZEJ INDEKS";
            TxtDesktopSubtitle.Foreground = PaperMutedBrush;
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
