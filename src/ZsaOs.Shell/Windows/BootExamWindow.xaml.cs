using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public sealed record ExamCompletionPayload(
    string Subject,
    int Score,
    int Total,
    bool Passed,
    bool IsBootGate,
    bool IsRedemption,
    string ExamId = "",
    string ExamKind = "boot_exam",
    int DurationSec = 0,
    int AttemptNumber = 1);

public sealed record ExamProgressPayload(
    string ExamId,
    string Subject,
    int CurrentQuestion,
    int TotalQuestions,
    int CurrentScore,
    string Status);

public partial class BootExamWindow : Window
{
    private static readonly System.Drawing.Color IndeksPaperColor = System.Drawing.Color.FromArgb(255, 245, 242, 232);
    private const string UiVersion = "9.4.3";

    private readonly int _questionCount;
    private readonly string? _forcedSubject;
    private readonly bool _isBootGate;
    private readonly bool _isRedemption;
    private readonly bool _skipSplash;
    private readonly string _examReason;
    private readonly string _examId;
    private readonly string _examKind;
    private readonly bool _timerEnabled;
    private readonly int _timerSecondsPerQuestion;
    private readonly bool _allowSkipToDesktop;
    private readonly Action<ExamCompletionPayload> _onExamCompleted;
    private readonly Action<Action> _onRequestHintAd;
    private readonly Action<Action>? _onRequestSkipAd;
    private readonly Action<string> _onPlaySound;
    private readonly Action _onEmergencyExit;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string>? _onOpenApp;
    private readonly Action<ExamProgressPayload>? _onExamProgress;
    private readonly Action? _onEnterOsRequested;
    private readonly Action? _onPrepareDesktopBehind;

    private List<ExamQuestion>? _preselectedQuestions;
    private DispatcherTimer? _closeFallbackTimer;
    private DispatcherTimer? _preloaderFallbackTimer;
    private bool _allowClose;
    private bool _webViewReady;
    private bool _bootSplashActive;
    private bool _closed;
    private bool _enterOsDispatched;
    private bool _desktopPreparedBehind;
    private bool _preloaderDismissed;
    private (string Stage, string Message, int Percent)? _pendingBootOtaStatus;

    public bool IsBootSplashActive => _bootSplashActive;

    public BootExamWindow(
        int questionCount,
        string? forcedSubject,
        bool isBootGate,
        bool isRedemption,
        Action<ExamCompletionPayload> onExamCompleted,
        Action<Action> onRequestHintAd,
        Action<string> onPlaySound,
        Action onEmergencyExit,
        Func<ZsaStateSnapshot> getSnapshot,
        bool skipSplash = false,
        string examReason = "",
        List<ExamQuestion>? preselectedQuestions = null,
        Action<Action>? onRequestSkipAd = null,
        Action<string>? onOpenApp = null,
        string? examId = null,
        string examKind = "boot_exam",
        bool timerEnabled = false,
        int timerSecondsPerQuestion = 0,
        bool allowSkipToDesktop = false,
        Action<ExamProgressPayload>? onExamProgress = null,
        Action? onEnterOsRequested = null,
        Action? onPrepareDesktopBehind = null)
    {
        InitializeComponent();
        _questionCount = Math.Clamp(questionCount, 1, 30);
        _forcedSubject = forcedSubject;
        _isBootGate = isBootGate;
        _isRedemption = isRedemption;
        _skipSplash = skipSplash;
        _bootSplashActive = !skipSplash && (isBootGate || allowSkipToDesktop);
        _examReason = examReason?.Trim() ?? string.Empty;
        _examId = string.IsNullOrWhiteSpace(examId) ? Guid.NewGuid().ToString("N")[..12] : examId.Trim();
        _examKind = string.IsNullOrWhiteSpace(examKind) ? "boot_exam" : examKind.Trim();
        _timerEnabled = timerEnabled && timerSecondsPerQuestion > 0;
        _timerSecondsPerQuestion = _timerEnabled ? Math.Clamp(timerSecondsPerQuestion, 5, 300) : 0;
        _allowSkipToDesktop = allowSkipToDesktop;
        _preselectedQuestions = preselectedQuestions is { Count: > 0 } ? preselectedQuestions.ToList() : null;
        _onExamCompleted = onExamCompleted;
        _onRequestHintAd = onRequestHintAd;
        _onRequestSkipAd = onRequestSkipAd;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;
        _getSnapshot = getSnapshot;
        _onOpenApp = onOpenApp;
        _onExamProgress = onExamProgress;
        _onEnterOsRequested = onEnterOsRequested;
        _onPrepareDesktopBehind = onPrepareDesktopBehind;

        WebView.DefaultBackgroundColor = IndeksPaperColor;
        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);

        Loaded += async (_, _) => await InitWebViewAsync();
        Closing += OnWindowClosing;
        Closed += (_, _) =>
        {
            _closed = true;
            _closeFallbackTimer?.Stop();
            _closeFallbackTimer = null;
            _preloaderFallbackTimer?.Stop();
            _preloaderFallbackTimer = null;
        };
        PreviewKeyDown += (_, e) =>
        {
            if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
            {
                e.Handled = true;
                _onEmergencyExit();
            }
        };
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            WebView.DefaultBackgroundColor = IndeksPaperColor;

            // Keep WebView2 locked to warm Indeks paper (#F5F2E8) for zero dark/white flash.
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "exam/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    if (_closed) return;
                    WebView.DefaultBackgroundColor = IndeksPaperColor;
                    _webViewReady = true;
                    PushState(_getSnapshot());
                    SendFreshExam();
                    if (_pendingBootOtaStatus is { } pending)
                    {
                        WebViewHostHelper.PostMessage(WebView, "boot_ota_status", new
                        {
                            stage = pending.Stage,
                            message = pending.Message,
                            percent = pending.Percent
                        });
                    }

                    StartPreloaderFallbackTimer();
                });

            if (!_closed)
            {
                WebView.DefaultBackgroundColor = IndeksPaperColor;
            }
        }
        catch
        {
            // Never trap user if WebView2 fails to initialize
            ForceClose();
        }
    }

    private void StartPreloaderFallbackTimer()
    {
        if (_preloaderDismissed || _closed) return;
        _preloaderFallbackTimer?.Stop();
        _preloaderFallbackTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _preloaderFallbackTimer.Tick += (_, _) =>
        {
            _preloaderFallbackTimer?.Stop();
            _preloaderFallbackTimer = null;
            DismissNativePreloader();
        };
        _preloaderFallbackTimer.Start();
    }

    private void DismissNativePreloader()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(DismissNativePreloader);
            return;
        }

        if (_preloaderDismissed || _closed) return;
        _preloaderDismissed = true;
        _preloaderFallbackTimer?.Stop();
        _preloaderFallbackTimer = null;

        if (NativePreloader is null || NativePreloader.Visibility == Visibility.Collapsed)
        {
            return;
        }

        NativePreloader.IsHitTestVisible = false;
        var fadeOut = new DoubleAnimation(NativePreloader.Opacity, 0.0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (NativePreloader is not null)
            {
                PreloaderPulseStoryboard?.Storyboard?.Stop(NativePreloader);
                NativePreloader.Visibility = Visibility.Collapsed;
                NativePreloader.BeginAnimation(OpacityProperty, null);
                NativePreloader.Opacity = 0.0;
            }
        };
        NativePreloader.BeginAnimation(OpacityProperty, fadeOut);
    }

    public void SendFreshExam()
    {
        string subject;
        List<ExamQuestion> questions;

        if (_preselectedQuestions is { Count: > 0 })
        {
            questions = _preselectedQuestions;
            subject = !string.IsNullOrWhiteSpace(_forcedSubject)
                ? _forcedSubject!
                : questions[0].Subject;
            _preselectedQuestions = null;
        }
        else
        {
            (subject, questions) = ExamBank.GetRandomExam(_questionCount, _forcedSubject);
        }

        string title;
        if (_isRedemption)
        {
            title = "EGZAMIN ODKUPIENIA • PRZEPUSTKA 60 MIN";
        }
        else if (_isBootGate)
        {
            title = $"BRAMKA STARTOWA ZSA OS {UiVersion}";
        }
        else if (!string.IsNullOrWhiteSpace(_examReason))
        {
            title = $"TEST OKRESOWY ZSA OS {UiVersion} • {subject}";
        }
        else
        {
            title = $"EGZAMIN KWALIFIKACYJNY ZSA OS {UiVersion} • {subject}";
        }

        var snapshot = _getSnapshot();
        bool isTeacherExam = string.Equals(_examKind, "teacher_exam", StringComparison.OrdinalIgnoreCase);
        bool isAdminTest = string.Equals(_examKind, "admin_test", StringComparison.OrdinalIgnoreCase);
        bool playBootCutscene = !_skipSplash && (_isBootGate || _allowSkipToDesktop);

        WebViewHostHelper.PostMessage(WebView, "exam_init", new
        {
            version = UiVersion,
            playBootCutscene,
            examId = _examId,
            examKind = _examKind,
            subject,
            title,
            passThreshold = _isRedemption ? 0.5 : 0.6,
            isBootGate = _isBootGate,
            isRedemption = _isRedemption,
            skipSplash = _skipSplash,
            examReason = _examReason,
            timerEnabled = _timerEnabled,
            timerSecondsPerQuestion = _timerSecondsPerQuestion,
            allowSkipToDesktop = _allowSkipToDesktop,
            studentName = snapshot.UserName,
            isDemoPresentation = ZsaEdition.IsDemoPresentation,
            isTeacherExam,
            isAdminTest,
            isPremium = snapshot.IsPremium,
            isMax = snapshot.IsMax,
            isMaxOrUltra = snapshot.IsMaxOrUltra,
            isUltra = snapshot.IsUltra,
            dailyExamCoinsEarned = snapshot.DailyExamCoinsEarned,
            maxDailyExamCoins = snapshot.MaxDailyExamCoins,
            questions
        });
    }

    public void PushExamResultConfirmed(int coinsDelta, int pointsDelta, bool passed)
    {
        void Send()
        {
            if (!_webViewReady || _closed) return;
            WebViewHostHelper.PostMessage(WebView, "exam_result_confirmed", new
            {
                coinsDelta,
                pointsDelta,
                passed
            });
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(Send);
        }
        else
        {
            Send();
        }
    }

    public void PushState(ZsaStateSnapshot snapshot)
    {
        if (_closed || !_webViewReady) return;
        WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
    }

    public void PushBootOtaStatus(string stage, string message, int percent = -1)
    {
        void Send()
        {
            _pendingBootOtaStatus = (stage, message, percent);
            if (_closed || !_webViewReady) return;
            WebViewHostHelper.PostMessage(WebView, "boot_ota_status", new
            {
                stage,
                message,
                percent
            });
        }

        if (_closed || Dispatcher.HasShutdownStarted) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(Send);
        }
        else
        {
            Send();
        }
    }

    public void GrantHint()
    {
        if (_closed || !_webViewReady) return;
        WebViewHostHelper.PostMessage(WebView, "exam_hint_granted", new { });
    }

    public void GrantSkip()
    {
        if (_closed || !_webViewReady) return;
        WebViewHostHelper.PostMessage(WebView, "exam_skip_granted", new { });
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose && _isBootGate)
        {
            e.Cancel = true;
        }
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "boot_ready":
                DismissNativePreloader();
                break;

            case "prepare_desktop_behind":
                if (!_desktopPreparedBehind)
                {
                    _desktopPreparedBehind = true;
                    _onPrepareDesktopBehind?.Invoke();
                }
                break;

            case "get_state":
                PushState(_getSnapshot());
                break;

            case "boot_cutscene_done":
            case "boot_splash_finished":
                _bootSplashActive = false;
                break;

            case "exam_progress":
            {
                var progress = new ExamProgressPayload(
                    ExamId: WebViewHostHelper.GetString(msg.Payload, "examId", _examId),
                    Subject: WebViewHostHelper.GetString(msg.Payload, "subject", _forcedSubject ?? "INF.03"),
                    CurrentQuestion: WebViewHostHelper.GetInt(msg.Payload, "currentQuestion"),
                    TotalQuestions: WebViewHostHelper.GetInt(msg.Payload, "totalQuestions", _questionCount),
                    CurrentScore: WebViewHostHelper.GetInt(msg.Payload, "currentScore"),
                    Status: WebViewHostHelper.GetString(msg.Payload, "status", "in_progress"));
                _onExamProgress?.Invoke(progress);
                break;
            }

            case "exam_request_retry":
                SendFreshExam();
                break;

            case "enter_os_confirmed":
                if (!_enterOsDispatched)
                {
                    _enterOsDispatched = true;
                    _allowClose = true;
                    _onEnterOsRequested?.Invoke();
                    ForceClose();
                }
                break;

            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "exam_request_hint_ad":
                _onRequestHintAd(() =>
                {
                    if (!_closed && !Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke(GrantHint);
                    }
                });
                break;

            case "exam_request_skip_ad":
                Action grantSkipSafe = () =>
                {
                    if (!_closed && !Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke(GrantSkip);
                    }
                };
                if (_onRequestSkipAd is not null)
                {
                    _onRequestSkipAd(grantSkipSafe);
                }
                else
                {
                    _onRequestHintAd(grantSkipSafe);
                }
                break;

            case "exam_completed":
                var payload = new ExamCompletionPayload(
                    Subject: WebViewHostHelper.GetString(msg.Payload, "subject", "INF.03"),
                    Score: WebViewHostHelper.GetInt(msg.Payload, "score"),
                    Total: WebViewHostHelper.GetInt(msg.Payload, "total", _questionCount),
                    Passed: WebViewHostHelper.GetBool(msg.Payload, "passed"),
                    IsBootGate: WebViewHostHelper.GetBool(msg.Payload, "isBootGate", _isBootGate),
                    IsRedemption: WebViewHostHelper.GetBool(msg.Payload, "isRedemption", _isRedemption),
                    ExamId: WebViewHostHelper.GetString(msg.Payload, "examId", _examId),
                    ExamKind: WebViewHostHelper.GetString(msg.Payload, "kind", _examKind),
                    DurationSec: WebViewHostHelper.GetInt(msg.Payload, "durationSec", 0),
                    AttemptNumber: Math.Max(1, WebViewHostHelper.GetInt(msg.Payload, "attemptNumber", 1)));

                _onExamCompleted(payload);

                if (payload.Passed || !_isBootGate || _allowSkipToDesktop)
                {
                    _allowClose = true;
                }
                break;

            case "open_app":
                var app = WebViewHostHelper.GetString(msg.Payload, "app");
                if (string.Equals(app, "emergency_exit", StringComparison.OrdinalIgnoreCase))
                {
                    _onEmergencyExit();
                }
                else if (!string.IsNullOrWhiteSpace(app))
                {
                    _onOpenApp?.Invoke(app);
                }
                break;

            case "close_window":
                if (!_isBootGate || _allowClose)
                {
                    ForceClose();
                }
                break;
        }
    }
}
