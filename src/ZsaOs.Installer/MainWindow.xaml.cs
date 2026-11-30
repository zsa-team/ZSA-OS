using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using ZsaOs.Core.Models;
using ZsaOs.Installer.Services;

namespace ZsaOs.Installer;

public partial class MainWindow : Window
{
    private readonly InstallerEngine _engine = new();
    private readonly DispatcherTimer _carouselTimer;
    private int _currentStep = 1;
    private int _carouselIndex;
    private bool _isInstalling;
    private bool _isLogExpanded;

    private static readonly (string Eyebrow, string Title, string Body)[] CarouselSlides =
    [
        (
            "FUNKCJA SYSTEMU • 1 / 4",
            "ZSA 24 — 12 żywych scen telewizyjnych (Sala 603, Plan i Aktualizacje)",
            "Studio informacyjne na żywo na pulpicie: 12 dynamicznych scen telewizyjnych, podgląd Sali 603, synchronizowany Plan Lekcji i komunikaty szkolne AT MANS."
        ),
        (
            "FUNKCJA SYSTEMU • 2 / 4",
            "Pan ZSA 2.0 AI — Interaktywny asystent z obsługą poleceń na PC i darmowym AI",
            "Rozmawiaj z Panem ZSA 2.0 AI, wydawaj polecenia bezpośrednio na komputerze i korzystaj z wbudowanego darmowego asystenta AI na pulpicie."
        ),
        (
            "FUNKCJA SYSTEMU • 3 / 4",
            "ZSA Guardian 9.0 — Akt Oskarżenia, blokada AI, stron z grami i 60+ gier",
            "Nowa generacja strażnika lekcji programowania błyskawicznie wykrywa zakazane narzędzia AI, strony z grami oraz ponad 60 popularnych gier."
        ),
        (
            "FUNKCJA SYSTEMU • 4 / 4",
            "Synchronizacja Librus, Terminarz, Fiszkownik i 100% odwracalny Windows",
            "Bezpieczny odczyt planu i Terminarza z Librusa (bez haseł!), mZSA Legitymacja, 40 fiszek INF.03 oraz pełna kopia zapasowa przywracająca Windows."
        )
    ];

    public MainWindow()
    {
        InitializeComponent();

        _carouselTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.8)
        };
        _carouselTimer.Tick += CarouselTimer_Tick;

        InitializeContent();
        UpdateStepUi(animate: false);
    }

    private void InitializeContent()
    {
        InstallPathText.Text = _engine.InstallDirectory;
        StudentNameTextBox.Text = Environment.UserName;
        GitHubRepoTextBox.Text = InstallerEngine.DefaultGitHubRepo;
        DetectedWindowsText.Text =
            $"{Environment.OSVersion.VersionString} — gotowy do migracji na ZSA OS 9.0";

        EulaTextBlock.Text =
            "UMOWA LICENCYJNA UŻYTKOWNIKA KOŃCOWEGO (EULA) I REGULAMIN KORZYSTANIA Z ZSA OS 9.0\n" +
            "AT MANS Łomża Edition • Wersja dokumentu: 9.0 (obowiązuje od chwili instalacji)\n\n" +
            "UWAGA — PRZECZYTAJ UWAŻNIE PRZED INSTALACJĄ:\n" +
            "Kliknięcie pola „Akceptuję warunki umowy licencyjnej” oraz przycisku „Dalej” oznacza pełną, dobrowolną i bezwarunkową akceptację wszystkich poniższych postanowień. Jeżeli nie wyrażasz zgody na którykolwiek punkt niniejszej Umowy, przerwij instalację i nie korzystaj z oprogramowania ZSA OS.\n\n" +
            "§1. CHARAKTER OPROGRAMOWANIA I ZGODA NA MODYFIKACJĘ ŚRODOWISKA WINDOWS\n" +
            "1. ZSA OS 9.0 jest nakładką edukacyjno-rozrywkową (powłoką pracowni komputerowej) przeznaczoną dla systemu Microsoft Windows.\n" +
            "2. Użytkownik wyraża wyraźną i nieodwołalną zgodę na to, aby instalator oraz oprogramowanie ZSA OS 9.0 dokonywały zmian w bieżącym profilu systemu Windows, w szczególności: zmiany tapety pulpitu, ikon, kursorów, schematu dźwięków, ukrycia standardowego paska zadań podczas działania powłoki, instalacji wymaganych składników Microsoft (WebView2 Runtime / .NET Desktop Runtime) oraz dodania automatycznego uruchamiania (Harmonogram Zadań Windows ONLOGON oraz rejestr HKCU\\Run) w celu startu systemu natychmiast po zalogowaniu.\n\n" +
            "§2. OCHRONA PRACOWNI (ZSA GUARDIAN 9.0), KWARANTANNA I TRYB KIOSK\n" +
            "1. Użytkownik przyjmuje do wiadomości i wyraża zgodę, że w trakcie działania ZSA OS 9.0 (poza aktywną subskrypcją ZSA ULTRA oraz sesją Administratora) moduł ZSA Guardian 9.0 oraz Kiosk Guard mogą:\n" +
            "   a) zamykać karty przeglądarek, gry, narzędzia AI, klientów Torrent oraz programy służące do obchodzenia, modyfikacji lub usuwania zabezpieczeń systemu (w tym przekierowywać skrót Ctrl+Shift+Esc do wbudowanego Menedżera Zadań ZSA oraz blokować wybrane skróty klawiszowe takie jak Win, Alt+Tab, Alt+F4),\n" +
            "   b) skanować pobierane pliki i przenosić podejrzane lub nieautoryzowane instalatory do izolowanej Kwarantanny ZSA,\n" +
            "   c) naliczać punkty, ostrzeżenia, wyświetlać obowiązkowe egzaminy, komunikaty dyscyplinarne, Kontrakt Lojalnościowy ZSA oraz okresowe bloki reklamowe i zdarzenia losowe (w tym losowanie restartu co 10 minut w wersji Free).\n\n" +
            "§3. MONITOROWANIE PRACOWNI, KONTO ZSA OS (CLOUD) I PRYWATNOŚĆ\n" +
            "1. Użytkownik wyraża zgodę na przekazywanie do chmurowego serwera ZSA OS podstawowych danych technicznych stanowiska (nazwa komputera, nazwa wyświetlana użytkownika, tytuł aktywnego okna/aplikacji, status planu Free/Premium/ULTRA, punkty i ostrzeżenia) w celu działania Panelu Nauczyciela (w tym współpracy z Veyon — bez powiadamiania przy aktywnej subskrypcji ULTRA), synchronizacji Konta ZSA OS (Librus, awatar, zakupy, urządzenia, 2FA) oraz zdalnego zarządzania pracownią przez Administratora.\n" +
            "2. Oprogramowanie NIE rejestruje haseł (w tym haseł Librus), NIE zawiera keyloggera, NIE nagrywa obrazu z kamery ani dźwięku z mikrofonu.\n" +
            "3. Dla ochrony konta na współdzielonych komputerach szkolnych sesja Konta ZSA OS wylogowuje się automatycznie po 40 minutach oraz natychmiast przy blokadzie ekranu (Win+L), wylogowaniu lub wyłączeniu komputera.\n\n" +
            "§4. PŁATNOŚCI, SUBSKRYPCJE I TREŚCI CYFROWE\n" +
            "1. Zakup subskrypcji (ZSA Premium, ZSA ULTRA) oraz pakietów cyfrowych (ZSA Coins, kredyty trollingu) odbywa się za pośrednictwem zewnętrznego operatora płatności Stripe (karta, BLIK, Przelewy24). Oprogramowanie nie przetwarza ani nie przechowuje danych kart płatniczych.\n" +
            "2. Aktywacja usług cyfrowych oraz zdarzeń interaktywnych (trollingów, komunikatów, reklam) następuje natychmiast po realizacji zakupu lub polecenia uprawnionego Administratora.\n\n" +
            "§5. AUTOMATYCZNE AKTUALIZACJE OTA (GITHUB) I RESTARTY SYSTEMU\n" +
            "1. Użytkownik wyraża zgodę na automatyczne sprawdzanie, pobieranie (z weryfikacją sumy kontrolnej SHA-256) i instalowanie nowych wersji ZSA OS z repozytorium GitHub.\n" +
            "2. Po wykryciu aktualizacji system uruchamia 30-sekundowe odliczanie w celu zapisania otwartych plików, po czym aktualizuje pliki programu i wykonuje automatyczne ponowne uruchomienie komputera.\n\n" +
            "§6. WYŁĄCZENIE ODPOWIEDZIALNOŚCI („AS IS”) I ZRZECZENIE SIĘ ROSZCZEŃ\n" +
            "1. Oprogramowanie ZSA OS 9.0 jest dostarczane w stanie „TAKIM, W JAKIM JEST” („AS IS”), bez jakichkolwiek gwarancji wyraźnych lub dorozumianych.\n" +
            "2. Autorzy i administratorzy ZSA OS nie ponoszą odpowiedzialności za ewentualną utratę niezapisanych danych, przerwy w pracy, zamknięcie zablokowanych aplikacji lub restarty komputera wynikające z działania funkcji systemu, na które Użytkownik wyraził niniejszym świadomą zgodę.\n" +
            "3. Wszelkie roszczenia związane z celowym działaniem opisanych powyżej funkcji edukacyjnych, zabezpieczających, aktualizacyjnych i rozrywkowych zostają wyłączone w najszerszym zakresie dopuszczalnym przez prawo polskie.\n\n" +
            "§7. GWARANCJA BEZPIECZEŃSTWA I 100% ODWRACALNOŚCI\n" +
            "1. Instalator NIE formatuje dysku i NIE usuwa plików osobistych użytkownika. Przed wprowadzeniem zmian tworzona jest pełna kopia zapasowa ustawień Windows w %LOCALAPPDATA%\\ZSA_OS\\backup\\.\n" +
            "2. Całkowite odinstalowanie ZSA OS 9.0 i przywrócenie pierwotnego wyglądu oraz ustawień Windows jest możliwe w dowolnym momencie przez Panel Administratora (skrót Ctrl+Shift+Alt+W + sekwencja 6767 + weryfikacja 2FA Google Authenticator) lub przez Ustawienia Windows → Zainstalowane aplikacje (ZSA_OS_Uninstaller.exe).\n\n" +
            "§8. OCHRONA DANYCH (RODO) I POSTANOWIENIA KOŃCOWE\n" +
            "1. Przetwarzanie danych technicznych ogranicza się wyłącznie do niezbędnego minimum potrzebnego do synchronizacji profilu, licencji i bezpieczeństwa pracowni (zgodnie z zasadą minimalizacji danych RODO). Użytkownik może w każdej chwili wylogować konto, odłączyć urządzenia lub usunąć aplikację.\n" +
            "2. Instalując i uruchamiając ZSA OS 9.0, Użytkownik oświadcza, że zapoznał się z powyższą Umową, zrozumiał wszystkie opisane funkcje oraz wyraża na nie pełną i dobrowolną zgodę.";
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
        TryCancelAndClose();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        TryCancelAndClose();
    }

    private void TryCancelAndClose()
    {
        if (_isInstalling)
        {
            MessageBox.Show(
                "Trwa instalacja ZSA OS 9.0. Poczekaj chwilę na zakończenie kopiowania i zapisania kopii zapasowej.",
                "Instalacja w toku",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (_currentStep < 5)
        {
            var confirm = MessageBox.Show(
                "Czy na pewno chcesz przerwać instalację ZSA OS 9.0 i pozostać przy standardowym Windowsie?",
                "Przerwać instalację?",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }
        }

        _carouselTimer.Stop();
        Close();
    }

    private void AcceptEulaCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_currentStep == 2)
        {
            NextButton.IsEnabled = AcceptEulaCheckBox.IsChecked == true;
        }
    }

    private void LaunchNowCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_currentStep == 5)
        {
            NextButtonLabel.Text = LaunchNowCheckBox.IsChecked == true ? "Zakończ i uruchom" : "Zakończ";
        }
    }

    private void ToggleLogButton_Click(object sender, RoutedEventArgs e)
    {
        _isLogExpanded = !_isLogExpanded;
        TechnicalLogPanel.Visibility = _isLogExpanded ? Visibility.Visible : Visibility.Collapsed;
        CarouselCard.Visibility = _isLogExpanded ? Visibility.Collapsed : Visibility.Visible;
        ToggleLogButtonText.Text = _isLogExpanded ? "Ukryj szczegóły techniczne" : "Pokaż szczegóły techniczne";
        LogChevronPath.Data = Geometry.Parse(_isLogExpanded ? "M 4,10 L 8,6 L 12,10" : "M 4,6 L 8,10 L 12,6");
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isInstalling || _currentStep <= 1 || _currentStep >= 4)
        {
            return;
        }

        _currentStep--;
        UpdateStepUi(animate: true);
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isInstalling)
        {
            return;
        }

        if (_currentStep == 1)
        {
            _currentStep = 2;
            UpdateStepUi(animate: true);
            return;
        }

        if (_currentStep == 2)
        {
            if (AcceptEulaCheckBox.IsChecked != true)
            {
                return;
            }

            _currentStep = 3;
            UpdateStepUi(animate: true);
            return;
        }

        if (_currentStep == 3)
        {
            _currentStep = 4;
            UpdateStepUi(animate: true);
            await RunInstallationAsync();
            return;
        }

        if (_currentStep == 5)
        {
            if (LaunchNowCheckBox.IsChecked == true)
            {
                if (!_engine.TryLaunchZsaOs(out var error) && !string.IsNullOrWhiteSpace(error))
                {
                    MessageBox.Show(error, "ZSA OS 9.0", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }

            Close();
        }
    }

    private async Task RunInstallationAsync()
    {
        _isInstalling = true;
        _isLogExpanded = false;
        TechnicalLogPanel.Visibility = Visibility.Collapsed;
        CarouselCard.Visibility = Visibility.Visible;
        ToggleLogButtonText.Text = "Pokaż szczegóły techniczne";
        LogChevronPath.Data = Geometry.Parse("M 4,6 L 8,10 L 12,6");

        InstallLogList.Items.Clear();
        InstallProgressBar.Value = 0;
        InstallPercentText.Text = "0%";
        CancelButton.IsEnabled = false;
        BackButton.IsEnabled = false;
        NextButton.IsEnabled = false;
        CloseTitleButton.IsEnabled = false;

        _carouselIndex = 0;
        RenderCarouselSlide(_carouselIndex, animate: false);
        _carouselTimer.Start();

        var studentName = string.IsNullOrWhiteSpace(StudentNameTextBox.Text)
            ? Environment.UserName
            : StudentNameTextBox.Text.Trim();

        bool assetsChecked = ChkAssets.IsChecked == true;
        var options = new InstallOptions
        {
            ApplyWallpaper = ChkNewsTv.IsChecked == true,
            ApplyIcons = assetsChecked,
            ApplyCursors = assetsChecked,
            ApplySounds = assetsChecked,
            EnableBootExam = ChkBootExam.IsChecked == true,
            EnableGuardian = ChkGuardian.IsChecked == true,
            EnableAutostart = ChkAutostart.IsChecked == true,
            ApplyOemBranding = ChkOemBranding.IsChecked == true,
            UserName = studentName
        };

        var progress = new Progress<InstallProgressReport>(report =>
        {
            InstallProgressBar.Value = report.Percent;
            InstallPercentText.Text = $"{report.Percent}%";
            InstallHeadlineText.Text = report.Headline;

            var line = $"[{DateTime.Now:HH:mm:ss}] {report.LogLine}";
            InstallLogList.Items.Add(line);
            InstallLogList.ScrollIntoView(line);
        });

        var githubRepo = string.IsNullOrWhiteSpace(GitHubRepoTextBox.Text)
            ? InstallerEngine.DefaultGitHubRepo
            : GitHubRepoTextBox.Text.Trim();

        try
        {
            await _engine.InstallAsync(
                options,
                installShell: ChkShell.IsChecked == true,
                installNewsTv: ChkNewsTv.IsChecked == true,
                installMarketAndGames: ChkMarket.IsChecked == true,
                progress: progress,
                githubRepo: githubRepo);

            _carouselTimer.Stop();
            _isInstalling = false;
            CloseTitleButton.IsEnabled = true;

            BuildInstalledSummary(studentName);

            _currentStep = 5;
            UpdateStepUi(animate: true);
            AnimateSuccessRing();
        }
        catch (Exception ex)
        {
            _carouselTimer.Stop();
            _isInstalling = false;
            CloseTitleButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            InstallLogList.Items.Add($"[BŁĄD] {ex.Message}");
            MessageBox.Show(
                $"Wystąpił błąd podczas instalacji ZSA OS 9.0:\n{ex.Message}",
                "Błąd instalacji",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void BuildInstalledSummary(string studentName)
    {
        var enabledModules = new List<string>();
        if (ChkShell.IsChecked == true) enabledModules.Add("Powłoka ZSA OS");
        if (ChkNewsTv.IsChecked == true) enabledModules.Add("ZSA24 TV");
        if (ChkAssets.IsChecked == true) enabledModules.Add("Pakiet 19 ikon i dźwięków");
        if (ChkBootExam.IsChecked == true) enabledModules.Add("Egzamin INF.03");
        if (ChkGuardian.IsChecked == true) enabledModules.Add("ZSA Guardian");
        if (ChkMarket.IsChecked == true) enabledModules.Add("ZSA Market & Gry");
        if (ChkAutostart.IsChecked == true) enabledModules.Add("Autostart");
        if (ChkOemBranding.IsChecked == true) enabledModules.Add("OEM Branding");

        var modulesList = enabledModules.Count > 0
            ? string.Join(", ", enabledModules)
            : "Podstawowa konfiguracja ZSA OS 9.0";

        InstalledSummaryText.Text =
            $"Profil ucznia „{studentName}” jest gotowy. Zainstalowane komponenty ({enabledModules.Count}): {modulesList}.";
    }

    private void CarouselTimer_Tick(object? sender, EventArgs e)
    {
        _carouselIndex = (_carouselIndex + 1) % CarouselSlides.Length;
        RenderCarouselSlide(_carouselIndex, animate: true);
    }

    private void RenderCarouselSlide(int index, bool animate)
    {
        var slide = CarouselSlides[index];
        CarouselEyebrow.Text = slide.Eyebrow;
        CarouselTitle.Text = slide.Title;
        CarouselBody.Text = slide.Body;

        CarouselArt0.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        CarouselArt1.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        CarouselArt2.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        CarouselArt3.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;

        var dots = new[] { CarouselDot0, CarouselDot1, CarouselDot2, CarouselDot3 };
        var accentBrush = (Brush)FindResource("AccentOrangeBrush");
        var inactiveBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2B3752"));

        for (int i = 0; i < dots.Length; i++)
        {
            dots[i].Width = i == index ? 18 : 6;
            dots[i].Background = i == index ? accentBrush : inactiveBrush;
        }

        if (animate)
        {
            var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var slideAnim = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            CarouselSlideHost.BeginAnimation(OpacityProperty, fade);
            CarouselSlideTranslate.BeginAnimation(TranslateTransform.XProperty, slideAnim);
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
        Step4Panel.Visibility = _currentStep == 4 ? Visibility.Visible : Visibility.Collapsed;
        Step5Panel.Visibility = _currentStep == 5 ? Visibility.Visible : Visibility.Collapsed;

        UpdateTimelineStep(1, StepDot1, StepNum1, StepCheck1, StepTitle1, StepLine1);
        UpdateTimelineStep(2, StepDot2, StepNum2, StepCheck2, StepTitle2, StepLine2);
        UpdateTimelineStep(3, StepDot3, StepNum3, StepCheck3, StepTitle3, StepLine3);
        UpdateTimelineStep(4, StepDot4, StepNum4, StepCheck4, StepTitle4, StepLine4);
        UpdateTimelineStep(5, StepDot5, StepNum5, StepCheck5, StepTitle5, null);

        switch (_currentStep)
        {
            case 1:
                BackButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                NextButtonLabel.Text = "Dalej";
                NextButtonArrow.Visibility = Visibility.Visible;
                NextButton.IsEnabled = true;
                break;

            case 2:
                BackButton.Visibility = Visibility.Visible;
                BackButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                NextButtonLabel.Text = "Dalej";
                NextButtonArrow.Visibility = Visibility.Visible;
                NextButton.IsEnabled = AcceptEulaCheckBox.IsChecked == true;
                break;

            case 3:
                BackButton.Visibility = Visibility.Visible;
                BackButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                NextButtonLabel.Text = "Zainstaluj ZSA OS 9.0";
                NextButtonArrow.Visibility = Visibility.Visible;
                NextButton.IsEnabled = true;
                break;

            case 4:
                BackButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = false;
                NextButtonLabel.Text = "Instalowanie...";
                NextButtonArrow.Visibility = Visibility.Collapsed;
                NextButton.IsEnabled = false;
                break;

            case 5:
                BackButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Collapsed;
                NextButtonLabel.Text = LaunchNowCheckBox.IsChecked == true ? "Zakończ i uruchom" : "Zakończ";
                NextButtonArrow.Visibility = Visibility.Collapsed;
                NextButton.IsEnabled = true;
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
