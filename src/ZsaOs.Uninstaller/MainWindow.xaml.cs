using ZsaOs.Indeks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using ZsaOs.Uninstaller.Services;

namespace ZsaOs.Uninstaller;

public partial class MainWindow : Window
{
    private readonly UninstallerEngine _engine = new();
    private int _currentStep = 1;
    private bool _isRestoring;
    private bool _restoreCompleted;
    private bool _preserveProfile;

    public MainWindow()
    {
        InitializeComponent();
        WindowMotion.Attach(this, animateOpening: false);
        Loaded += (_, _) => PlayIntroSplash();
        Closing += (_, e) => { if (_isRestoring) e.Cancel = true; };
        UpdateStepUi(animate: false);
    }

    private void PlayIntroSplash()
    {
        if (!WindowMotion.Enabled || Resources["IntroSplashStoryboard"] is not Storyboard splash)
        {
            IntroSplashOverlay.IsHitTestVisible = false;
            IntroSplashOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        splash.Begin(this);
    }

    private void IntroSplashStoryboard_Completed(object? sender, EventArgs e)
    {
        IntroSplashOverlay.IsHitTestVisible = false;
        IntroSplashOverlay.Visibility = Visibility.Collapsed;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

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
        RestoreLogList.Items.Clear();
        RestoreProgressBar.Value = 0;
        RestorePercentText.Text = "0%";


        CancelButton.IsEnabled = false;
        ActionButton.IsEnabled = false;
        CloseTitleButton.IsEnabled = false;

        var progress = new Progress<UninstallProgressReport>(report =>
        {
            RestoreProgressBar.Value = report.Percent;
            RestorePercentText.Text = $"{report.Percent}%";
            RestoreHeadlineText.Text = report.Headline;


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
                ? "Profil Dziennika i podpisy pozostają na tym komputerze."
                : "ZSA OS i lokalny profil Dziennika zostały usunięte.";

            _currentStep = 3;
            UpdateStepUi(animate: true);

        }
        catch (Exception ex)
        {
            _isRestoring = false;
            CloseTitleButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            RestoreHeadlineText.Text = "Przywracanie przerwane";
            RestoreLogList.Items.Add($"[BŁĄD] {ex.Message}");
            MessageBox.Show(
                $"Wystąpił błąd podczas przywracania Windows:\n{ex.Message}",
                "Błąd przywracania",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void UpdateStepUi(bool animate)
    {
        Step1Panel.Visibility = _currentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2Panel.Visibility = _currentStep == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3Panel.Visibility = _currentStep == 3 ? Visibility.Visible : Visibility.Collapsed;

        WizardPresentation.ShowStep(StepTrack, StepCounter, StageContainer, _currentStep, 3, animate);
        StageScroll.ScrollToTop();

        switch (_currentStep)
        {
            case 1:
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                ActionButton.Content = "Odinstaluj";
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

    }
}
