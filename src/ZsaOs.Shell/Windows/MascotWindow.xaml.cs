using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public sealed class ChatBubbleItem
{
    public string Text { get; init; } = string.Empty;
    public string Meta { get; init; } = string.Empty;
    public bool IsUser { get; init; }
    public HorizontalAlignment Alignment => IsUser ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    public Brush BubbleBackground => IsUser ? UserBg : BotBg;
    public Brush BubbleBorder => IsUser ? UserBorder : BotBorder;
    public CornerRadius BubbleCorner => IsUser
        ? new CornerRadius(11, 11, 3, 11)
        : new CornerRadius(11, 11, 11, 3);

    private static readonly SolidColorBrush UserBg = Freeze(new SolidColorBrush(Color.FromRgb(0x2A, 0x1A, 0x10)));
    private static readonly SolidColorBrush UserBorder = Freeze(new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)));
    private static readonly SolidColorBrush BotBg = Freeze(new SolidColorBrush(Color.FromRgb(0x13, 0x1B, 0x2D)));
    private static readonly SolidColorBrush BotBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x27, 0x35, 0x52)));

    private static SolidColorBrush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}

public sealed class LiveActionStepItem
{
    private static readonly SolidColorBrush RunningBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFD, 0xBA, 0x74)));
    private static readonly SolidColorBrush DoneBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)));

    public string Label { get; init; } = string.Empty;
    public bool IsDone { get; init; }
    public bool IsRunning => !IsDone;
    public Brush TextBrush => IsDone ? DoneBrush : RunningBrush;

    private static SolidColorBrush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}

public partial class MascotWindow : Window
{
    private const double DragThresholdPx = 6.0;
    private const double TaskbarHeightPx = 48.0;
    private const double TaskbarMarginPx = 12.0;

    private static readonly SolidColorBrush OrangeBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)));
    private static readonly SolidColorBrush GreenBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)));
    private static readonly SolidColorBrush RedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71)));
    private static readonly SolidColorBrush CyanBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)));
    private static readonly SolidColorBrush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)));

    private readonly EconomyService _economy;
    private readonly FreeAiClient _aiClient;
    private readonly AssistantCommandExecutor _executor;
    private readonly Action<string> _onPlaySound;
    private readonly Action _onHideMascot;

    private readonly ObservableCollection<ChatBubbleItem> _chatBubbles = new();
    private readonly ObservableCollection<LiveActionStepItem> _liveSteps = new();
    private readonly List<AiChatMessage> _history = new();

    private readonly DispatcherTimer _blinkTimer;
    private readonly DispatcherTimer _speechHideTimer;
    private readonly DispatcherTimer _idleSleepTimer;
    private readonly DispatcherTimer _liveCardHideTimer;
    private readonly Random _rng = new();

    private Storyboard? _workingStoryboard;
    private bool _isCollapsed;
    private bool _isDrawerOpen;
    private bool _isExecuting;
    private bool _hasActiveTimer;
    private bool _suppressProviderChange;
    private string _currentMood = "normal";

    // Click vs Drag tracking
    private bool _mousePressedOnDragTarget;
    private bool _isDragging;
    private Point _dragStartPoint;

    public MascotWindow(
        EconomyService economy,
        Action<string> onPlaySound,
        Action<string> onOpenApp,
        Action onToggleSound,
        Action<string, string, string> onRecordNotification,
        Action onHideMascot)
    {
        InitializeComponent();

        _economy = economy;
        _onPlaySound = onPlaySound;
        _onHideMascot = onHideMascot;
        _aiClient = new FreeAiClient();
        _executor = new AssistantCommandExecutor(
            economy: economy,
            openApp: onOpenApp,
            toggleSound: onToggleSound,
            playSound: onPlaySound,
            recordNotification: onRecordNotification,
            mascotSay: Say,
            onTimerBadgeChanged: OnTimerBadgeChanged);

        ChatMessagesList.ItemsSource = _chatBubbles;
        LiveStepsList.ItemsSource = _liveSteps;

        AddBotBubble("Cześć! Jestem Pan ZSA (ZSA OS 9.1.0). Kliknij szybki skrót albo napisz polecenie — pomogę z komputerem, planem lekcji z Librusa i nauką INF.03!", "Offline");

        _blinkTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.6) };
        _blinkTimer.Tick += (_, _) => RunNaturalBlink();

        _speechHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7.5) };
        _speechHideTimer.Tick += (_, _) =>
        {
            _speechHideTimer.Stop();
            if (!_isExecuting)
            {
                HideSpeechPillAnchored();
            }
        };

        _idleSleepTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
        _idleSleepTimer.Tick += (_, _) =>
        {
            if (!_isExecuting && !_isDrawerOpen && _currentMood == "normal")
            {
                SetMood("sleepy");
            }
        };

        _liveCardHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        _liveCardHideTimer.Tick += (_, _) =>
        {
            _liveCardHideTimer.Stop();
            if (!_isExecuting)
            {
                LiveActionCard.Visibility = Visibility.Collapsed;
            }
        };

        Loaded += OnWindowLoaded;
        Closed += (_, _) =>
        {
            _blinkTimer.Stop();
            _speechHideTimer.Stop();
            _idleSleepTimer.Stop();
            _liveCardHideTimer.Stop();
            _workingStoryboard?.Stop();
            _executor.Dispose();
        };
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        LoadConfigIntoUi();
        StartLevitationAnimation();
        _blinkTimer.Start();
        _idleSleepTimer.Start();
        RestoreSavedPosition();
    }

    public void RestoreSavedPosition()
    {
        var cfg = _economy.GetSnapshot().AssistantConfig;
        ApplyCollapsedState(cfg.MascotCollapsed, persist: false);
        UpdateLayout();

        if (cfg.MascotX >= 0 && cfg.MascotY >= 0)
        {
            Left = cfg.MascotX;
            Top = cfg.MascotY;
            ClampToWorkArea();
        }
        else
        {
            PositionBottomRight();
        }

        UpdateDrawerOrientation();
    }

    public void PositionBottomRight()
    {
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        double safeBottom = Math.Min(wa.Bottom, SystemParameters.PrimaryScreenHeight - TaskbarHeightPx);
        double w = ActualWidth > 10 ? ActualWidth : (_isCollapsed ? 76 : 140);
        double h = ActualHeight > 10 ? ActualHeight : (_isCollapsed ? 76 : 152);

        Left = Math.Max(wa.Left + 8, wa.Right - w - 14);
        Top = Math.Max(wa.Top + 8, safeBottom - h - TaskbarMarginPx);
        Topmost = true;
        UpdateDrawerOrientation();
    }

    public void ToggleChatDrawer()
    {
        if (_isCollapsed)
        {
            ApplyCollapsedState(false, persist: true);
        }

        SetDrawerOpen(!_isDrawerOpen);
    }

    public void Say(string text, string mood = "normal")
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Say(text, mood));
            return;
        }

        var clean = FreeAiClient.StripEmojis(text);
        if (string.IsNullOrWhiteSpace(clean)) return;

        ResetIdleTimer();
        SetMood(mood);
        PlayExcitedBounce();

        // Update floating pill above head (visible when not collapsed)
        if (!_isCollapsed)
        {
            ShowSpeechPill(clean, mood, autoHide: !_isExecuting);
        }

        // Also record into chat stream if drawer is open
        if (_isDrawerOpen && !_isExecuting)
        {
            AddBotBubble(clean, "System ZSA");
        }
    }

    private void ShowSpeechPill(string text, string mood, bool autoHide)
    {
        double prevRight = Left + ActualWidth;
        double prevBottom = Top + ActualHeight;
        bool onLeft = IsOnLeftHalfOfScreen();

        TxtSpeechPill.Text = text;
        var accent = mood switch
        {
            "happy" => GreenBrush,
            "angry" or "shocked" => RedBrush,
            "working" => CyanBrush,
            _ => OrangeBrush
        };
        FloatingSpeechPill.BorderBrush = accent;
        SpeechPillDot.Fill = accent;
        FloatingSpeechPill.Visibility = Visibility.Visible;

        _speechHideTimer.Stop();
        if (autoHide)
        {
            _speechHideTimer.Start();
        }

        UpdateLayout();
        if (ActualWidth > 10 && prevRight > 10)
        {
            Left = onLeft ? Left : prevRight - ActualWidth;
            Top = prevBottom - ActualHeight;
        }
        Topmost = true;
        ClampToWorkArea();
    }

    private void HideSpeechPillAnchored()
    {
        if (FloatingSpeechPill.Visibility != Visibility.Visible) return;

        double prevRight = Left + ActualWidth;
        double prevBottom = Top + ActualHeight;
        bool onLeft = IsOnLeftHalfOfScreen();

        FloatingSpeechPill.Visibility = Visibility.Collapsed;
        UpdateLayout();

        if (ActualWidth > 10 && prevRight > 10)
        {
            Left = onLeft ? Left : prevRight - ActualWidth;
            Top = prevBottom - ActualHeight;
        }
        ClampToWorkArea();
    }

    private void LoadConfigIntoUi()
    {
        var cfg = _economy.GetSnapshot().AssistantConfig;
        var provider = FreeAiClient.NormalizeProvider(cfg.Provider);

        _suppressProviderChange = true;
        foreach (ComboBoxItem item in CmbAiProvider.Items)
        {
            if (string.Equals(item.Tag as string, provider, StringComparison.OrdinalIgnoreCase))
            {
                CmbAiProvider.SelectedItem = item;
                break;
            }
        }
        _suppressProviderChange = false;

        TxtAiModel.Text = string.IsNullOrWhiteSpace(cfg.Model) ? FreeAiClient.GetDefaultModel(provider) : cfg.Model;
        PwdApiKey.Password = cfg.ApiKey ?? string.Empty;
        TxtCustomEndpoint.Text = string.IsNullOrWhiteSpace(cfg.CustomEndpoint) ? "http://localhost:11434" : cfg.CustomEndpoint;
        TxtProviderMode.Text = FreeAiClient.GetProviderLabel(provider);

        UpdateSettingsFieldVisibility(provider);
    }

    private void UpdateSettingsFieldVisibility(string provider)
    {
        bool isOffline = provider == "offline";
        bool isOllama = provider == "ollama";
        ModelFieldGroup.Visibility = isOffline ? Visibility.Collapsed : Visibility.Visible;
        ApiKeyFieldGroup.Visibility = (!isOffline && !isOllama) ? Visibility.Visible : Visibility.Collapsed;
        EndpointFieldGroup.Visibility = isOllama ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetMood(string mood)
    {
        var normalized = (mood ?? "normal").Trim().ToLowerInvariant();
        _currentMood = normalized;

        EyesNormal.Visibility = Visibility.Collapsed;
        EyesHappy.Visibility = Visibility.Collapsed;
        EyesWorking.Visibility = Visibility.Collapsed;
        EyesShocked.Visibility = Visibility.Collapsed;
        EyesAngry.Visibility = Visibility.Collapsed;
        EyesSleepy.Visibility = Visibility.Collapsed;

        MouthNormal.Visibility = Visibility.Collapsed;
        MouthHappy.Visibility = Visibility.Collapsed;
        MouthWorking.Visibility = Visibility.Collapsed;
        MouthShocked.Visibility = Visibility.Collapsed;
        MouthAngry.Visibility = Visibility.Collapsed;
        MouthSleepy.Visibility = Visibility.Collapsed;

        StopWorkingAnimation();

        switch (normalized)
        {
            case "happy":
                EyesHappy.Visibility = Visibility.Visible;
                MouthHappy.Visibility = Visibility.Visible;
                CheekLeft.Opacity = 0.85;
                CheekRight.Opacity = 0.85;
                break;

            case "working":
                EyesWorking.Visibility = Visibility.Visible;
                MouthWorking.Visibility = Visibility.Visible;
                CheekLeft.Opacity = 0.65;
                CheekRight.Opacity = 0.65;
                StartWorkingAnimation();
                break;

            case "shocked":
                EyesShocked.Visibility = Visibility.Visible;
                MouthShocked.Visibility = Visibility.Visible;
                CheekLeft.Opacity = 0.35;
                CheekRight.Opacity = 0.35;
                break;

            case "angry":
                EyesAngry.Visibility = Visibility.Visible;
                MouthAngry.Visibility = Visibility.Visible;
                CheekLeft.Opacity = 0.2;
                CheekRight.Opacity = 0.2;
                break;

            case "sleepy":
                EyesSleepy.Visibility = Visibility.Visible;
                MouthSleepy.Visibility = Visibility.Visible;
                CheekLeft.Opacity = 0.45;
                CheekRight.Opacity = 0.45;
                break;

            default:
                EyesNormal.Visibility = Visibility.Visible;
                MouthNormal.Visibility = Visibility.Visible;
                CheekLeft.Opacity = 0.55;
                CheekRight.Opacity = 0.55;
                break;
        }
    }

    private void StartLevitationAnimation()
    {
        var ease = new SineEase { EasingMode = EasingMode.EaseInOut };

        var floatAnim = new DoubleAnimation(0, -6, TimeSpan.FromSeconds(1.8))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = ease
        };
        BotFloatTransform.BeginAnimation(TranslateTransform.YProperty, floatAnim);

        var shadowScaleX = new DoubleAnimation(1.0, 0.86, TimeSpan.FromSeconds(1.8))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = ease
        };
        ShadowScaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, shadowScaleX);

        var antennaSway = new DoubleAnimation(-5, 5, TimeSpan.FromSeconds(2.3))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = ease
        };
        AntennaRotate.BeginAnimation(RotateTransform.AngleProperty, antennaSway);

        var haloPulse = new DoubleAnimation(0.28, 0.72, TimeSpan.FromSeconds(1.5))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = ease
        };
        AntennaHalo.BeginAnimation(OpacityProperty, haloPulse);

        var handBobL = new DoubleAnimation(0, -3.5, TimeSpan.FromSeconds(1.6))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = ease
        };
        var handBobR = new DoubleAnimation(-3.5, 0, TimeSpan.FromSeconds(1.6))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = ease
        };
        LeftHandTranslate.BeginAnimation(TranslateTransform.YProperty, handBobL);
        RightHandTranslate.BeginAnimation(TranslateTransform.YProperty, handBobR);
    }

    private void StartWorkingAnimation()
    {
        StopWorkingAnimation();

        var spinL = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        var spinR = new DoubleAnimation(45, -315, TimeSpan.FromSeconds(1.1))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        WorkSparkleLeft.BeginAnimation(RotateTransform.AngleProperty, spinL);
        WorkSparkleRight.BeginAnimation(RotateTransform.AngleProperty, spinR);

        var waveL = new DoubleAnimation(10, 48, TimeSpan.FromMilliseconds(260))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        var waveR = new DoubleAnimation(-10, -48, TimeSpan.FromMilliseconds(260))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        LeftHandRotate.BeginAnimation(RotateTransform.AngleProperty, waveL);
        RightHandRotate.BeginAnimation(RotateTransform.AngleProperty, waveR);

        _workingStoryboard = new Storyboard();
    }

    private void StopWorkingAnimation()
    {
        WorkSparkleLeft.BeginAnimation(RotateTransform.AngleProperty, null);
        WorkSparkleRight.BeginAnimation(RotateTransform.AngleProperty, null);
        LeftHandRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        RightHandRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        LeftHandRotate.Angle = 16;
        RightHandRotate.Angle = -16;
        _workingStoryboard = null;
    }

    private void RunNaturalBlink()
    {
        _blinkTimer.Interval = TimeSpan.FromSeconds(3.0 + _rng.NextDouble() * 2.2);
        if (_currentMood != "normal" || _isCollapsed) return;

        var blink = new DoubleAnimation(1.0, 0.08, TimeSpan.FromMilliseconds(80))
        {
            AutoReverse = true,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        LeftEyeBlinkScale.BeginAnimation(ScaleTransform.ScaleYProperty, blink);
        RightEyeBlinkScale.BeginAnimation(ScaleTransform.ScaleYProperty, blink);
    }

    private void PlayExcitedBounce()
    {
        if (_isCollapsed) return;

        var bounceY = new DoubleAnimation(1.0, 1.1, TimeSpan.FromMilliseconds(130))
        {
            AutoReverse = true,
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 }
        };
        var bounceX = new DoubleAnimation(1.0, 0.94, TimeSpan.FromMilliseconds(130))
        {
            AutoReverse = true
        };
        BotBounceTransform.BeginAnimation(ScaleTransform.ScaleYProperty, bounceY);
        BotBounceTransform.BeginAnimation(ScaleTransform.ScaleXProperty, bounceX);
    }

    private void ResetIdleTimer()
    {
        _idleSleepTimer.Stop();
        _idleSleepTimer.Start();
        if (_currentMood == "sleepy")
        {
            SetMood("normal");
        }
    }

    private void ApplyCollapsedState(bool collapsed, bool persist)
    {
        double prevAnchorRight = Left + ActualWidth;
        double prevAnchorBottom = Top + ActualHeight;

        _isCollapsed = collapsed;
        if (collapsed)
        {
            _isDrawerOpen = false;
            ChatDrawerCard.Visibility = Visibility.Collapsed;
            ExpandedRoot.Visibility = Visibility.Collapsed;
            CollapsedOrbRoot.Visibility = Visibility.Visible;
            UpdateOrbLiveIndicator();
        }
        else
        {
            CollapsedOrbRoot.Visibility = Visibility.Collapsed;
            ExpandedRoot.Visibility = Visibility.Visible;
            ChatDrawerCard.Visibility = _isDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateLayout();
        if (ActualWidth > 10 && prevAnchorRight > 10)
        {
            Left = prevAnchorRight - ActualWidth;
            Top = prevAnchorBottom - ActualHeight;
        }

        ClampToWorkArea();
        UpdateDrawerOrientation();

        if (persist)
        {
            _economy.SaveMascotPosition(Left, Top, _isCollapsed);
        }
    }

    private void SetDrawerOpen(bool open)
    {
        ResetIdleTimer();
        double prevRight = Left + ActualWidth;
        double prevBottom = Top + ActualHeight;
        bool onLeftSide = IsOnLeftHalfOfScreen();

        _isDrawerOpen = open;
        if (open)
        {
            UpdateDrawerOrientation(checkFlipVertical: true);
        }

        ChatDrawerCard.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open)
        {
            FloatingSpeechPill.Visibility = Visibility.Collapsed;
            _speechHideTimer.Stop();
        }
        else
        {
            UpdateDrawerOrientation(checkFlipVertical: false);
        }

        UpdateLayout();

        if (ActualWidth > 10 && prevRight > 10)
        {
            Left = onLeftSide ? Left : prevRight - ActualWidth;
            if (Grid.GetRow(ChatDrawerCard) == 0)
            {
                Top = prevBottom - ActualHeight;
            }
        }

        ClampToWorkArea();

        if (open)
        {
            Activate();
            Dispatcher.BeginInvoke(() =>
            {
                TxtChatInput.Focus();
                ChatScrollViewer.ScrollToEnd();
            });
        }
    }

    private bool IsOnLeftHalfOfScreen()
    {
        var wa = SystemParameters.WorkArea;
        double centerX = Left + (ActualWidth > 10 ? ActualWidth / 2.0 : 64);
        return centerX < wa.Left + (wa.Width / 2.0);
    }

    private void UpdateDrawerOrientation(bool checkFlipVertical = true)
    {
        if (_isCollapsed) return;

        var wa = SystemParameters.WorkArea;
        bool leftHalf = IsOnLeftHalfOfScreen();
        CharacterAnchorArea.HorizontalAlignment = leftHalf ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        CharacterStage.HorizontalAlignment = leftHalf ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        FloatingSpeechPill.HorizontalAlignment = leftHalf ? HorizontalAlignment.Left : HorizontalAlignment.Right;

        // Flip drawer below Pan ZSA if Pan ZSA is near the top edge of the screen
        if (checkFlipVertical)
        {
            bool nearTop = Top < wa.Top + 420;
            if (nearTop)
            {
                Grid.SetRow(ChatDrawerCard, 2);
                ChatDrawerCard.Margin = new Thickness(0, 8, 0, 0);
            }
            else
            {
                Grid.SetRow(ChatDrawerCard, 0);
                ChatDrawerCard.Margin = new Thickness(0, 0, 0, 8);
            }
        }
    }

    private void ClampToWorkArea()
    {
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        double maxBottom = Math.Min(wa.Bottom, SystemParameters.PrimaryScreenHeight - TaskbarHeightPx) - TaskbarMarginPx;
        double w = ActualWidth > 10 ? ActualWidth : 128;
        double h = ActualHeight > 10 ? ActualHeight : 138;

        if (Left < wa.Left + 4) Left = wa.Left + 4;
        if (Left + w > wa.Right - 4) Left = Math.Max(wa.Left + 4, wa.Right - w - 4);
        if (Top < wa.Top + 4) Top = wa.Top + 4;
        if (Top + h > maxBottom) Top = Math.Max(wa.Top + 4, maxBottom - h);
    }

    // ------------------------------------------------------------------------
    // Drag vs Click Logic (>= 6px threshold + DragMove + Clamp + Persist)
    // ------------------------------------------------------------------------
    private void OnDragTargetMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        // Do not hijack click on the quick collapse button
        if (e.OriginalSource is DependencyObject dep && IsInsideButton(dep))
        {
            return;
        }

        _mousePressedOnDragTarget = true;
        _isDragging = false;
        _dragStartPoint = e.GetPosition(this);
        ResetIdleTimer();
    }

    private void OnDragTargetMouseMove(object sender, MouseEventArgs e)
    {
        if (!_mousePressedOnDragTarget || _isDragging) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _mousePressedOnDragTarget = false;
            return;
        }

        var current = e.GetPosition(this);
        double dx = current.X - _dragStartPoint.X;
        double dy = current.Y - _dragStartPoint.Y;
        if (Math.Sqrt(dx * dx + dy * dy) >= DragThresholdPx)
        {
            _isDragging = true;
            _mousePressedOnDragTarget = false;

            try
            {
                DragMove();
            }
            catch
            {
                // Ignore if mouse button released right before DragMove
            }

            ClampToWorkArea();
            UpdateDrawerOrientation();
            _economy.SaveMascotPosition(Left, Top, _isCollapsed);
            _isDragging = false;
        }
    }

    private void OnDragTargetMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_mousePressedOnDragTarget) return;
        _mousePressedOnDragTarget = false;

        if (_isDragging)
        {
            _isDragging = false;
            return;
        }

        // Pure click (< 6px drag) -> expand orb or toggle chat drawer!
        if (_isCollapsed)
        {
            ApplyCollapsedState(false, persist: true);
            SetDrawerOpen(true);
            _onPlaySound("coin");
        }
        else
        {
            SetDrawerOpen(!_isDrawerOpen);
            _onPlaySound("coin");
        }
    }

    private static bool IsInsideButton(DependencyObject source)
    {
        DependencyObject? cur = source;
        while (cur is not null)
        {
            if (cur is Button) return true;
            cur = VisualTreeHelper.GetParent(cur);
        }
        return false;
    }

    // ------------------------------------------------------------------------
    // AI Chat Execution & Live Action Step Visualization
    // ------------------------------------------------------------------------
    private async Task ProcessUserPromptAsync(string prompt)
    {
        var text = (prompt ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(text) || _isExecuting) return;

        ResetIdleTimer();
        _isExecuting = true;
        BtnSendChat.IsEnabled = false;
        UpdateOrbLiveIndicator();

        AddUserBubble(text);
        var priorHistory = _history.ToList();
        _history.Add(new AiChatMessage("user", text));
        if (_history.Count > 16) _history.RemoveAt(0);

        _liveCardHideTimer.Stop();
        _liveSteps.Clear();
        LiveActionCard.Visibility = Visibility.Visible;
        LiveCardDot.Fill = OrangeBrush;
        TxtLiveCardHeader.Text = "DZIAŁANIA NA PC • W TOKU";
        PushLiveStep("Analizuję polecenie...", isDone: false);
        SetMood("working");

        if (!_isDrawerOpen && !_isCollapsed)
        {
            ShowSpeechPill("Analizuję polecenie...", "working", autoHide: false);
        }

        try
        {
            var cfg = _economy.GetSnapshot().AssistantConfig;
            var response = await _aiClient.SendMessageAsync(text, cfg, priorHistory).ConfigureAwait(true);

            MarkLastStepDone($"Zrozumiano ({response.ProviderLabel}).");

            string finalReply = response.Reply;
            string finalMood = response.Mood;

            if (response.Actions.Count > 0)
            {
                var execSummary = await _executor.ExecuteActionsAsync(
                    response.Actions,
                    (stepMsg, done) => Dispatcher.BeginInvoke(() =>
                    {
                        if (done)
                        {
                            MarkLastStepDone(stepMsg);
                        }
                        else
                        {
                            PushLiveStep(stepMsg, isDone: false);
                        }

                        if (!_isDrawerOpen && !_isCollapsed)
                        {
                            ShowSpeechPill(stepMsg, "working", autoHide: false);
                        }
                    })).ConfigureAwait(true);

                if (execSummary.AnyBlocked)
                {
                    finalReply = execSummary.SummaryText;
                    finalMood = "shocked";
                }
                else if (!string.IsNullOrWhiteSpace(execSummary.SummaryText))
                {
                    finalReply = string.IsNullOrWhiteSpace(finalReply)
                        ? execSummary.SummaryText
                        : $"{finalReply}\n\n{execSummary.SummaryText}";
                    if (finalMood == "working") finalMood = execSummary.SuggestedMood;
                }
                else if (finalMood == "working")
                {
                    finalMood = "happy";
                }

                PushLiveStep("Gotowe!", isDone: true);
                LiveCardDot.Fill = execSummary.AnyBlocked ? RedBrush : GreenBrush;
                TxtLiveCardHeader.Text = execSummary.AnyBlocked ? "GUARDIAN • ZABLOKOWANO" : "DZIAŁANIA NA PC • GOTOWE";
                _liveCardHideTimer.Start();
            }
            else
            {
                LiveActionCard.Visibility = Visibility.Collapsed;
            }

            AddBotBubble(finalReply, response.ProviderLabel);
            _history.Add(new AiChatMessage("assistant", finalReply));
            if (_history.Count > 16) _history.RemoveAt(0);

            SetMood(finalMood);
            PlayExcitedBounce();

            if (!_isDrawerOpen && !_isCollapsed)
            {
                ShowSpeechPill(finalReply, finalMood, autoHide: true);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("MascotWindow", "Błąd przetwarzania zapytania w Pan ZSA.", ex);
            MarkLastStepDone("Wystąpił błąd wykonania.");
            LiveCardDot.Fill = RedBrush;
            TxtLiveCardHeader.Text = "BŁĄD WYKONANIA";
            AddBotBubble("Ups! Coś przerwało moje obliczenia. Spróbuj ponownie albo sprawdź ustawienia AI.", "Pan ZSA");
            SetMood("shocked");
            _liveCardHideTimer.Start();
        }
        finally
        {
            _isExecuting = false;
            BtnSendChat.IsEnabled = true;
            UpdateOrbLiveIndicator();
        }
    }

    private void PushLiveStep(string label, bool isDone)
    {
        if (_liveSteps.Count > 0 && _liveSteps[^1].IsRunning && !isDone)
        {
            _liveSteps[^1] = new LiveActionStepItem { Label = _liveSteps[^1].Label, IsDone = true };
        }
        _liveSteps.Add(new LiveActionStepItem { Label = label, IsDone = isDone });
    }

    private void MarkLastStepDone(string updatedLabel)
    {
        if (_liveSteps.Count > 0 && _liveSteps[^1].IsRunning)
        {
            _liveSteps[^1] = new LiveActionStepItem { Label = updatedLabel, IsDone = true };
        }
        else
        {
            _liveSteps.Add(new LiveActionStepItem { Label = updatedLabel, IsDone = true });
        }
    }

    private void AddUserBubble(string text)
    {
        _chatBubbles.Add(new ChatBubbleItem
        {
            Text = text,
            Meta = $"Ty • {DateTime.Now:HH:mm}",
            IsUser = true
        });
        TrimAndScrollChat();
    }

    private void AddBotBubble(string text, string source)
    {
        _chatBubbles.Add(new ChatBubbleItem
        {
            Text = FreeAiClient.StripEmojis(text),
            Meta = $"Pan ZSA ({source}) • {DateTime.Now:HH:mm}",
            IsUser = false
        });
        TrimAndScrollChat();
    }

    private void TrimAndScrollChat()
    {
        while (_chatBubbles.Count > 36)
        {
            _chatBubbles.RemoveAt(0);
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => ChatScrollViewer.ScrollToEnd());
    }

    private void OnTimerBadgeChanged(string? countdown)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnTimerBadgeChanged(countdown));
            return;
        }

        _hasActiveTimer = !string.IsNullOrWhiteSpace(countdown);
        if (_hasActiveTimer)
        {
            TxtActiveTimer.Text = countdown!;
            TxtOrbTimer.Text = countdown!;
            ActiveTimerPill.Visibility = Visibility.Visible;
            OrbTimerBadge.Visibility = Visibility.Visible;
        }
        else
        {
            ActiveTimerPill.Visibility = Visibility.Collapsed;
            OrbTimerBadge.Visibility = Visibility.Collapsed;
        }

        UpdateOrbLiveIndicator();
    }

    private void UpdateOrbLiveIndicator()
    {
        bool active = _isExecuting || _hasActiveTimer;
        OrbLiveDot.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        OrbLiveDot.Fill = _isExecuting ? OrangeBrush : GreenBrush;
    }

    // ------------------------------------------------------------------------
    // UI Event Handlers
    // ------------------------------------------------------------------------
    private void OnCharacterMouseEnter(object sender, MouseEventArgs e)
    {
        BtnQuickCollapse.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(140)));
    }

    private void OnCharacterMouseLeave(object sender, MouseEventArgs e)
    {
        BtnQuickCollapse.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180)));
    }

    private void OnDismissSpeechPillClick(object sender, RoutedEventArgs e)
    {
        _speechHideTimer.Stop();
        HideSpeechPillAnchored();
    }

    private void OnCollapseToOrbClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        ApplyCollapsedState(true, persist: true);
        _onPlaySound("coin");
    }

    private void OnHideMascotClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        SetDrawerOpen(false);
        _onHideMascot();
    }

    private void OnToggleAiSettingsClick(object sender, RoutedEventArgs e)
    {
        bool show = SettingsDrawerPanel.Visibility != Visibility.Visible;
        if (show)
        {
            LoadConfigIntoUi();
            TxtSettingsStatus.Text = "Wybierz darmowego dostawcę i zapisz.";
            TxtSettingsStatus.Foreground = MutedBrush;
        }
        SettingsDrawerPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ClampToWorkArea);
    }

    private void OnProviderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProviderChange) return;
        if (CmbAiProvider.SelectedItem is ComboBoxItem item && item.Tag is string provider)
        {
            TxtAiModel.Text = FreeAiClient.GetDefaultModel(provider);
            UpdateSettingsFieldVisibility(provider);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, ClampToWorkArea);
        }
    }

    private async void OnSaveAndTestAiClick(object sender, RoutedEventArgs e)
    {
        string provider = (CmbAiProvider.SelectedItem as ComboBoxItem)?.Tag as string ?? "offline";
        string model = string.IsNullOrWhiteSpace(TxtAiModel.Text)
            ? FreeAiClient.GetDefaultModel(provider)
            : TxtAiModel.Text.Trim();

        var current = _economy.GetSnapshot().AssistantConfig;
        var updated = new AssistantConfig
        {
            Provider = provider,
            Model = model,
            ApiKey = PwdApiKey.Password?.Trim() ?? string.Empty,
            CustomEndpoint = TxtCustomEndpoint.Text?.Trim() ?? string.Empty,
            MascotX = current.MascotX,
            MascotY = current.MascotY,
            MascotCollapsed = _isCollapsed
        };

        _economy.UpdateAssistantConfig(updated);
        TxtProviderMode.Text = FreeAiClient.GetProviderLabel(provider);

        BtnSaveAndTestAi.IsEnabled = false;
        TxtSettingsStatus.Text = "Testuję połączenie...";
        TxtSettingsStatus.Foreground = OrangeBrush;

        try
        {
            var (ok, msg) = await _aiClient.TestConnectionAsync(updated).ConfigureAwait(true);
            TxtSettingsStatus.Text = msg;
            TxtSettingsStatus.Foreground = ok ? GreenBrush : RedBrush;
            _onPlaySound(ok ? "pass" : "fail");
            if (ok)
            {
                SetMood("happy");
                PlayExcitedBounce();
            }
        }
        finally
        {
            BtnSaveAndTestAi.IsEnabled = true;
        }
    }

    private async void OnQuickChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string prompt)
        {
            await ProcessUserPromptAsync(prompt);
        }
    }

    private void OnChatInputTextChanged(object sender, TextChangedEventArgs e)
    {
        TxtInputPlaceholder.Visibility = string.IsNullOrEmpty(TxtChatInput.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private async void OnChatInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            var text = TxtChatInput.Text;
            TxtChatInput.Text = string.Empty;
            await ProcessUserPromptAsync(text);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            SetDrawerOpen(false);
        }
    }

    private async void OnSendChatClick(object sender, RoutedEventArgs e)
    {
        var text = TxtChatInput.Text;
        TxtChatInput.Text = string.Empty;
        await ProcessUserPromptAsync(text);
    }

    private static SolidColorBrush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}
