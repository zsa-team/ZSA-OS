using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using ZsaOs.Uninstaller.Services;

namespace ZsaOs.Uninstaller;

public partial class MainWindow : Window
{
    private readonly UninstallerEngine _engine = new();
    private int _currentStep = 1;
    private bool _isRestoring;
    private bool _restoreCompleted;
    private bool _preserveProfile;
    private bool _isLogExpanded;

    public MainWindow()
    {
        InitializeComponent();
        LoadProfileStats();
        UpdateStepUi(animate: false);
    }

    private void LoadProfileStats()
    {
        var stats = _engine.LoadUserStats();
        PointsValueText.Text = $"{stats.Points} pkt";
        CoinsValueText.Text = $"{stats.Coins} ZSA";
        ContractsValueText.Text = stats.SignedContractsCount.ToString();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        TryCloseWindow();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        TryCloseWindow();
    }

    private void ToggleLogButton_Click(object sender, RoutedEventArgs e)
    {
        _isLogExpanded = !_isLogExpanded;
        RestoreLogPanel.Visibility = _isLogExpanded ? Visibility.Visible : Visibility.Collapsed;
        SubsystemsCard.Visibility = _isLogExpanded ? Visibility.Collapsed : Visibility.Visible;
        ToggleLogButtonText.Text = _isLogExpanded ? "Ukryj szczegóły techniczne" : "Pokaż szczegóły techniczne";
        LogChevronPath.Data = Geometry.Parse(_isLogExpanded ? "M 4,10 L 8,6 L 12,10" : "M 4,6 L 8,10 L 12,6");
    }

    private void TryCloseWindow()
    {
        if (_isRestoring)
        {
            return;
        }

        if (_restoreCompleted)
        {
            _engine.ScheduleSelfCleanupIfNeeded(_preserveProfile);
        }

        Close();
    }

    private async void ActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRestoring)
        {
            return;
        }

        if (_currentStep == 1)
        {
            _preserveProfile = KeepProfileCheckBox.IsChecked == true;
            _currentStep = 2;
            UpdateStepUi(animate: true);
            await RunRestoreAsync();
            return;
        }

        if (_currentStep == 3)
        {
            _engine.ScheduleSelfCleanupIfNeeded(_preserveProfile);
            Close();
        }
    }

    private async Task RunRestoreAsync()
    {
        _isRestoring = true;
        _isLogExpanded = false;
        RestoreLogPanel.Visibility = Visibility.Collapsed;
        SubsystemsCard.Visibility = Visibility.Visible;
        ToggleLogButtonText.Text = "Pokaż szczegóły techniczne";
        LogChevronPath.Data = Geometry.Parse("M 4,6 L 8,10 L 12,6");

        RestoreLogList.Items.Clear();
        RestoreProgressBar.Value = 0;
        RestorePercentText.Text = "0%";
        UpdateSubsystemChecklist(0);

        CancelButton.IsEnabled = false;
        ActionButton.IsEnabled = false;
        CloseTitleButton.IsEnabled = false;

        var progress = new Progress<UninstallProgressReport>(report =>
        {
            RestoreProgressBar.Value = report.Percent;
            RestorePercentText.Text = $"{report.Percent}%";
            RestoreHeadlineText.Text = report.Headline;
            UpdateSubsystemChecklist(report.CompletedSubsystems);

            var line = $"[{DateTime.Now:HH:mm:ss}] {report.LogLine}";
            RestoreLogList.Items.Add(line);
            RestoreLogList.ScrollIntoView(line);
        });

        try
        {
            await _engine.RestoreAsync(_preserveProfile, progress);
            _restoreCompleted = true;
            _isRestoring = false;
            CloseTitleButton.IsEnabled = true;

            FarewellNoteText.Text = _preserveProfile
                ? "Twój profil Dziennika ZSA (state.json oraz podpisy) został bezpiecznie zachowany, a oryginalny wygląd Windows w pełni odtworzony."
                : "Wszystkie pliki ZSA OS, skróty oraz wpisy rejestru zostały usunięte, a oryginalny wygląd Windows w pełni przywrócony.";

            _currentStep = 3;
            UpdateStepUi(animate: true);
            AnimateSuccessRing();
        }
        catch (Exception ex)
        {
            _isRestoring = false;
            CloseTitleButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            RestoreLogList.Items.Add($"[BŁĄD] {ex.Message}");
            MessageBox.Show(
                $"Wystąpił błąd podczas przywracania Windows:\n{ex.Message}",
                "Błąd przywracania",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void UpdateSubsystemChecklist(int completedCount)
    {
        var dots = new[] { SubDot0, SubDot1, SubDot2, SubDot3, SubDot4, SubDot5 };
        var checks = new[] { SubCheck0, SubCheck1, SubCheck2, SubCheck3, SubCheck4, SubCheck5 };
        var labels = new[] { SubLabel0, SubLabel1, SubLabel2, SubLabel3, SubLabel4, SubLabel5 };

        var successBrush = (Brush)FindResource("SuccessBrush");
        var accentBrush = (Brush)FindResource("AccentOrangeBrush");
        var dividerBrush = (Brush)FindResource("DividerBrush");
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");
        var textSecondary = (Brush)FindResource("TextSecondaryBrush");

        for (int i = 0; i < dots.Length; i++)
        {
            if (i < completedCount)
            {
                dots[i].Background = successBrush;
                dots[i].BorderBrush = successBrush;
                checks[i].Visibility = Visibility.Visible;
                labels[i].Foreground = textPrimary;
                labels[i].FontWeight = FontWeights.Medium;
            }
            else if (i == completedCount && _isRestoring)
            {
                dots[i].Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E1410"));
                dots[i].BorderBrush = accentBrush;
                checks[i].Visibility = Visibility.Collapsed;
                labels[i].Foreground = textPrimary;
                labels[i].FontWeight = FontWeights.SemiBold;
            }
            else
            {
                dots[i].Background = Brushes.Transparent;
                dots[i].BorderBrush = dividerBrush;
                checks[i].Visibility = Visibility.Collapsed;
                labels[i].Foreground = textSecondary;
                labels[i].FontWeight = FontWeights.Normal;
            }
        }
    }

    private void AnimateStageTransition()
    {
        var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(210))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var slide = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(210))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        StageContainer.BeginAnimation(OpacityProperty, fade);
        StageTranslate.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    private void AnimateSuccessRing()
    {
        var scaleX = new DoubleAnimation(0.7, 1.0, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 }
        };
        var scaleY = new DoubleAnimation(0.7, 1.0, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 }
        };
        SuccessRingScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        SuccessRingScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
    }

    private void UpdateStepUi(bool animate)
    {
        Step1Panel.Visibility = _currentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2Panel.Visibility = _currentStep == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3Panel.Visibility = _currentStep == 3 ? Visibility.Visible : Visibility.Collapsed;

        UpdateTimelineStep(1, StepDot1, StepNum1, StepCheck1, StepTitle1, StepLine1);
        UpdateTimelineStep(2, StepDot2, StepNum2, StepCheck2, StepTitle2, StepLine2);
        UpdateTimelineStep(3, StepDot3, StepNum3, StepCheck3, StepTitle3, null);

        switch (_currentStep)
        {
            case 1:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                ActionButton.Content = "Przywróć system Windows";
                ActionButton.IsEnabled = true;
                break;

            case 2:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = false;
                ActionButton.Content = "Przywracanie...";
                ActionButton.IsEnabled = false;
                break;

            case 3:
                CancelButton.Visibility = Visibility.Collapsed;
                ActionButton.Content = "Zamknij";
                ActionButton.IsEnabled = true;
                break;
        }

        if (animate)
        {
            AnimateStageTransition();
        }
    }

    private void UpdateTimelineStep(
        int stepIndex,
        Border dot,
        TextBlock num,
        Path checkPath,
        TextBlock title,
        Border? connectorLine)
    {
        var accentBrush = (Brush)FindResource("AccentOrangeBrush");
        var successBrush = (Brush)FindResource("SuccessBrush");
        var dividerBrush = (Brush)FindResource("DividerBrush");
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");
        var textSecondary = (Brush)FindResource("TextSecondaryBrush");
        var textMuted = (Brush)FindResource("TextMutedBrush");

        if (stepIndex < _currentStep)
        {
            dot.Background = successBrush;
            dot.BorderBrush = successBrush;
            num.Visibility = Visibility.Collapsed;
            checkPath.Visibility = Visibility.Visible;
            title.Foreground = textPrimary;
            title.FontWeight = FontWeights.Medium;
            if (connectorLine is not null)
            {
                connectorLine.Background = successBrush;
            }
        }
        else if (stepIndex == _currentStep)
        {
            dot.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E1410"));
            dot.BorderBrush = accentBrush;
            num.Visibility = Visibility.Visible;
            num.Foreground = accentBrush;
            checkPath.Visibility = Visibility.Collapsed;
            title.Foreground = textPrimary;
            title.FontWeight = FontWeights.SemiBold;
            if (connectorLine is not null)
            {
                connectorLine.Background = dividerBrush;
            }
        }
        else
        {
            dot.Background = Brushes.Transparent;
            dot.BorderBrush = dividerBrush;
            num.Visibility = Visibility.Visible;
            num.Foreground = textMuted;
            checkPath.Visibility = Visibility.Collapsed;
            title.Foreground = textSecondary;
            title.FontWeight = FontWeights.Normal;
            if (connectorLine is not null)
            {
                connectorLine.Background = dividerBrush;
            }
        }
    }
}
