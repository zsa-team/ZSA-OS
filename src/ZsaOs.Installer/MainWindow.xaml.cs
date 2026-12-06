using ZsaOs.Indeks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using ZsaOs.Core.Models;
using ZsaOs.Installer.Services;

namespace ZsaOs.Installer;

public partial class MainWindow : Window
{
    private readonly InstallerEngine _engine = new();
    private int _currentStep = 1;
    private bool _isInstalling;

    public MainWindow()
    {
        InitializeComponent();

        WindowMotion.Attach(this, animateOpening: false);
        Loaded += (_, _) => PlayIntroSplash();
        Closing += (_, e) => { if (_isInstalling) e.Cancel = true; };
        InitializeContent();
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

    private void InitializeContent()
    {
        InstallPathText.Text = _engine.InstallDirectory;
        StudentNameTextBox.Text = Environment.UserName;
        GitHubRepoTextBox.Text = InstallerEngine.DefaultGitHubRepo;
        RoomNumberTextBox.Text = "600";
        ComputerIdTextBox.Text = "1";
        UpdateStationIdentityPreview();
        DetectedWindowsText.Text =
            Environment.OSVersion.VersionString;

        var isDemo = ZsaEdition.IsDemoPresentation;
        if (isDemo)
        {
            const string demoTitle = "ZSA OS 9.4.0 Demo — Wersja Prezentacyjna";
            Title = $"Instalator {demoTitle}";
            SplashTitleText.Text = demoTitle;
            SplashSubtitleText.Text = "AT MANS Łomża Edition • Build 9400 (Prezentacja)";
            WelcomeHeadingText.Text = demoTitle;
        }

        EulaTextBlock.Text = isDemo
            ? "UMOWA LICENCYJNA UŻYTKOWNIKA KOŃCOWEGO (EULA) — ZSA OS 9.4.0 DEMO (WERSJA PREZENTACYJNA)\n" +
              "AT MANS Łomża Edition • Wersja dokumentu: 9.4.0-demo (Build 9400 — wydanie szkolne prezentacyjne)\n\n" +
              "UWAGA — PRZECZYTAJ UWAŻNIE PRZED INSTALACJĄ:\n" +
              "Kliknięcie pola „Akceptuję warunki umowy licencyjnej” oraz przycisku „Dalej” oznacza dobrowolną akceptację niniejszych zasad korzystania z edukacyjnego środowiska pracowni komputerowej ZSA OS 9.4.0 Demo.\n\n" +
              "§1. CHARAKTER OPROGRAMOWANIA I MODYFIKACJA ŚRODOWISKA WINDOWS\n" +
              "1. ZSA OS 9.4.0 Demo — Wersja Prezentacyjna jest edukacyjnym środowiskiem pracowni komputerowej (powłoką szkolną) dla systemu Microsoft Windows.\n" +
              "2. Użytkownik wyraża zgodę na to, aby instalator oraz oprogramowanie ZSA OS 9.4.0 dokonywały odwracalnych zmian w bieżącym profilu użytkownika Windows: ustawienia tapety, ikon, kursorów, dźwięków, paska zadań podczas pracy powłoki, instalacji wymaganych składników Microsoft (WebView2 Runtime / .NET Desktop Runtime) oraz opcjonalnego autostartu po zalogowaniu.\n\n" +
              "§2. BEZPIECZEŃSTWO PRACOWNI (ZSA GUARDIAN 9.4.0) I SKANOWANIE POBRAŃ\n" +
              "1. Moduł ZSA Guardian 9.4.0 wspiera bezpieczeństwo pracowni komputerowej poprzez kontrolę uruchamianych aplikacji, 3-etapową weryfikację pobieranych plików (lista zatwierdzonych sum SHA-256, analiza zagrożeń oraz Windows Defender) i izolację nieautoryzowanych plików w Kwarantannie.\n" +
              "2. W wersji prezentacyjnej wyłączone są elementy rozrywkowe, reklamy oraz komunikaty promocyjne — środowisko działa w czystym trybie szkolnym i pokazowym.\n\n" +
              "§3. PRYWATNOŚĆ, KONTO SZKOLNE I OCHRONA DANYCH (RODO)\n" +
              "1. Podstawowe informacje techniczne stanowiska (numer sali, identyfikator stanowiska, status ochrony pracowni) służą wyłącznie do zarządzania pracownią przez nauczyciela i synchronizacji profilu ucznia.\n" +
              "2. Oprogramowanie NIE rejestruje haseł, NIE zawiera keyloggera, NIE nagrywa obrazu z kamery ani dźwięku z mikrofonu.\n" +
              "3. Sesja konta szkolnego wylogowuje się automatycznie po 40 minutach bezczynności oraz przy blokadzie ekranu (Win+L).\n\n" +
              "§4. GWARANCJA BEZPIECZEŃSTWA I 100% ODWRACALNOŚCI\n" +
              "1. Instalator NIE formatuje dysku i NIE usuwa plików osobistych użytkownika. Przed instalacją zapisywana jest pełna kopia zapasowa ustawień Windows w %LOCALAPPDATA%\\ZSA_OS\\backup\\.\n" +
              "2. Pełne odinstalowanie ZSA OS 9.4.0 i przywrócenie standardowych ustawień Windows jest możliwe w dowolnym momencie poprzez Ustawienia Windows → Zainstalowane aplikacje (ZSA_OS_Uninstaller.exe) lub Panel Administratora.\n\n" +
              "§5. POSTANOWIENIA KOŃCOWE\n" +
              "1. Oprogramowanie jest dostarczane w stanie „AS IS” do celów edukacyjnych i prezentacyjnych.\n" +
              "2. Instalując ZSA OS 9.4.0 Demo, Użytkownik potwierdza zapoznanie się z powyższymi zasadami i wyraża na nie zgodę."
            : "UMOWA LICENCYJNA UŻYTKOWNIKA KOŃCOWEGO (EULA) I REGULAMIN KORZYSTANIA Z ZSA OS 9.4.0\n" +
              "AT MANS Łomża Edition • Wersja dokumentu: 9.4.0 (Build 9400 — obowiązuje od chwili instalacji)\n\n" +
              "UWAGA — PRZECZYTAJ UWAŻNIE PRZED INSTALACJĄ:\n" +
              "Kliknięcie pola „Akceptuję warunki umowy licencyjnej” oraz przycisku „Dalej” oznacza pełną, dobrowolną i bezwarunkową akceptację wszystkich poniższych postanowień. Jeżeli nie wyrażasz zgody na którykolwiek punkt niniejszej Umowy, przerwij instalację i nie korzystaj z oprogramowania ZSA OS.\n\n" +
              "§1. CHARAKTER OPROGRAMOWANIA I ZGODA NA MODYFIKACJĘ ŚRODOWISKA WINDOWS\n" +
              "1. ZSA OS 9.4.0 jest nakładką edukacyjno-rozrywkową (powłoką pracowni komputerowej) przeznaczoną dla systemu Microsoft Windows.\n" +
              "2. Użytkownik wyraża wyraźną i nieodwołalną zgodę na to, aby instalator oraz oprogramowanie ZSA OS 9.4.0 dokonywały zmian w bieżącym profilu systemu Windows, w szczególności: zmiany tapety pulpitu, ikon, kursorów, schematu dźwięków, ukrycia standardowego paska zadań podczas działania powłoki, instalacji wymaganych składników Microsoft (WebView2 Runtime / .NET Desktop Runtime) oraz dodania automatycznego uruchamiania (Harmonogram Zadań Windows ONLOGON oraz rejestr HKCU\\Run) w celu startu systemu natychmiast po zalogowaniu.\n\n" +
              "§2. OCHRONA PRACOWNI (ZSA GUARDIAN 9.4.0), KWARANTANNA I TRYB KIOSK\n" +
              "1. Użytkownik przyjmuje do wiadomości i wyraża zgodę, że w trakcie działania ZSA OS 9.4.0 (poza aktywną subskrypcją ZSA ULTRA oraz sesją Administratora) moduł ZSA Guardian 9.4.0 oraz Kiosk Guard mogą:\n" +
              "   a) zamykać karty przeglądarek, gry, narzędzia AI, klientów Torrent oraz programy służące do obchodzenia, modyfikacji lub usuwania zabezpieczeń systemu (w tym przekierowywać skrót Ctrl+Shift+Esc do wbudowanego Menedżera Zadań ZSA oraz blokować wybrane skróty klawiszowe takie jak Win, Alt+Tab, Alt+F4),\n" +
              "   b) skanować pobierane pliki i przenosić podejrzane lub nieautoryzowane instalatory do izolowanej Kwarantanny ZSA,\n" +
              "   c) naliczać punkty, ostrzeżenia, wyświetlać obowiązkowe egzaminy, komunikaty dyscyplinarne, Kontrakt Lojalnościowy ZSA oraz okresowe bloki reklamowe i zdarzenia losowe (w tym losowanie restartu co 10 minut w wersji Free).\n\n" +
              "§3. MONITOROWANIE PRACOWNI, KONTO ZSA OS (CLOUD) I PRYWATNOŚĆ\n" +
              "1. Użytkownik wyraża zgodę na przekazywanie do chmurowego serwera ZSA OS podstawowych danych technicznych stanowiska (nazwa komputera, numer sali i identyfikator stanowiska, nazwa wyświetlana użytkownika, tytuł aktywnego okna/aplikacji, status planu Free/Premium/ULTRA, punkty i ostrzeżenia) w celu działania Panelu Nauczyciela (w tym współpracy z Veyon — bez powiadamiania przy aktywnej subskrypcji ULTRA), synchronizacji Konta ZSA OS (Librus, awatar, zakupy, urządzenia, 2FA) oraz zdalnego zarządzania pracownią przez Administratora.\n" +
              "2. Oprogramowanie NIE rejestruje haseł (w tym haseł Librus), NIE zawiera keyloggera, NIE nagrywa obrazu z kamery ani dźwięku z mikrofonu.\n" +
              "3. Dla ochrony konta na współdzielonych komputerach szkolnych sesja Konta ZSA OS wylogowuje się automatycznie po 40 minutach oraz natychmiast przy blokadzie ekranu (Win+L), wylogowaniu lub wyłączeniu komputera.\n\n" +
              "§4. PŁATNOŚCI, SUBSKRYPCJE I TREŚCI CYFROWE\n" +
              "1. Zakup subskrypcji (ZSA Premium, ZSA ULTRA) oraz pakietów cyfrowych (ZSA Coins, kredyty trollingu) odbywa się za pośrednictwem zewnętrznego operatora płatności Stripe (karta płatnicza, Przelewy24). Oprogramowanie nie przetwarza ani nie przechowuje danych kart płatniczych.\n" +
              "2. Aktywacja usług cyfrowych oraz zdarzeń interaktywnych (trollingów, komunikatów, reklam) następuje natychmiast po realizacji zakupu lub polecenia uprawnionego Administratora.\n\n" +
              "§5. AUTOMATYCZNE AKTUALIZACJE OTA (GITHUB) I RESTARTY SYSTEMU\n" +
              "1. Użytkownik wyraża zgodę na automatyczne sprawdzanie, pobieranie (z weryfikacją sumy kontrolnej SHA-256) i instalowanie nowych wersji ZSA OS z repozytorium GitHub.\n" +
              "2. Po wykryciu aktualizacji system uruchamia 30-sekundowe odliczanie w celu zapisania otwartych plików, po czym aktualizuje pliki programu i wykonuje automatyczne ponowne uruchomienie komputera.\n\n" +
              "§6. WYŁĄCZENIE ODPOWIEDZIALNOŚCI („AS IS”) I ZRZECZENIE SIĘ ROSZCZEŃ\n" +
              "1. Oprogramowanie ZSA OS 9.4.0 jest dostarczane w stanie „TAKIM, W JAKIM JEST” („AS IS”), bez jakichkolwiek gwarancji wyraźnych lub dorozumianych.\n" +
              "2. Autorzy i administratorzy ZSA OS nie ponoszą odpowiedzialności za ewentualną utratę niezapisanych danych, przerwy w pracy, zamknięcie zablokowanych aplikacji lub restarty komputera wynikające z działania funkcji systemu, na które Użytkownik wyraził niniejszym świadomą zgodę.\n" +
              "3. Wszelkie roszczenia związane z celowym działaniem opisanych powyżej funkcji edukacyjnych, zabezpieczających, aktualizacyjnych i rozrywkowych zostają wyłączone w najszerszym zakresie dopuszczalnym przez prawo polskie.\n\n" +
              "§7. GWARANCJA BEZPIECZEŃSTWA I 100% ODWRACALNOŚCI\n" +
              "1. Instalator NIE formatuje dysku i NIE usuwa plików osobistych użytkownika. Przed wprowadzeniem zmian tworzona jest pełna kopia zapasowa ustawień Windows w %LOCALAPPDATA%\\ZSA_OS\\backup\\.\n" +
              "2. Całkowite odinstalowanie ZSA OS 9.4.0 i przywrócenie pierwotnego wyglądu oraz ustawień Windows jest możliwe w dowolnym momencie przez Panel Administratora (skrót Ctrl+Shift+Alt+W + 6-7-6-7 + weryfikacja 2FA Google Authenticator) lub przez Ustawienia Windows → Zainstalowane aplikacje (ZSA_OS_Uninstaller.exe).\n\n" +
              "§8. OCHRONA DANYCH (RODO) I POSTANOWIENIA KOŃCOWE\n" +
              "1. Przetwarzanie danych technicznych ogranicza się wyłącznie do niezbędnego minimum potrzebnego do synchronizacji profilu, licencji i bezpieczeństwa pracowni (zgodnie z zasadą minimalizacji danych RODO). Użytkownik może w każdej chwili wylogować konto, odłączyć urządzenia lub usunąć aplikację.\n" +
              "2. Instalując i uruchamiając ZSA OS 9.4.0, Użytkownik oświadcza, że zapoznał się z powyższą Umową, zrozumiał wszystkie opisane funkcje oraz wyraża na nie pełną i dobrowolną zgodę.";
    }

    private void StationIdentity_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateStationIdentityPreview();
    }

    private void UpdateStationIdentityPreview()
    {
        if (RoomNumberTextBox == null || ComputerIdTextBox == null || ComputerIdLabel == null || StationPreviewText == null) return;
        var room = RoomNumberTextBox.Text.Trim();
        var station = ComputerIdTextBox.Text.Trim();
        ComputerIdLabel.Content = room == "603" ? "Nazwa komputera" : "Stanowisko";
        StationPreviewText.Text = StationIdentityHelper.FormatStationName(room, station);
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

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
                "Trwa instalacja ZSA OS 9.4.0. Poczekaj chwilę na zakończenie kopiowania i zapisania kopii zapasowej.",
                "Instalacja w toku",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (_currentStep < 5)
        {
            var confirm = MessageBox.Show(
                "Czy na pewno chcesz przerwać instalację ZSA OS 9.4.0 i pozostać przy standardowym Windowsie?",
                "Przerwać instalację?",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }
        }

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

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isInstalling || _currentStep <= 1 || _currentStep > 4)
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
            var room = RoomNumberTextBox.Text.Trim();
            var pc = ComputerIdTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(room))
            {
                MessageBox.Show(
                    "Podaj numer sali / gabinetu (np. 600 lub 603).",
                    "Brak numeru sali",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RoomNumberTextBox.Focus();
                return;
            }

            if (string.Equals(room, "603", StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(pc) || pc.Length < 2)
                {
                    MessageBox.Show(
                        "Dla Sali 603 wymyśl własną nazwę komputera (minimum 2 znaki).",
                        "Wymagana nazwa komputera (Sala 603)",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    ComputerIdTextBox.Focus();
                    return;
                }
            }
            else if (string.IsNullOrWhiteSpace(pc))
            {
                MessageBox.Show(
                    "Podaj numer komputera w sali (np. 3).",
                    "Brak numeru komputera",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                ComputerIdTextBox.Focus();
                return;
            }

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
                    MessageBox.Show(error, "ZSA OS 9.4.0", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }

            Close();
        }
    }

    private async Task RunInstallationAsync()
    {
        _isInstalling = true;
        InstallLogList.Items.Clear();
        InstallProgressBar.Value = 0;
        InstallPercentText.Text = "0%";
        CancelButton.IsEnabled = false;
        BackButton.IsEnabled = false;
        NextButton.IsEnabled = false;
        CloseTitleButton.IsEnabled = false;

        var studentName = string.IsNullOrWhiteSpace(StudentNameTextBox.Text)
            ? Environment.UserName
            : StudentNameTextBox.Text.Trim();
        var roomNumber = RoomNumberTextBox.Text.Trim();
        var computerNumberOrName = ComputerIdTextBox.Text.Trim();
        var stationDisplayName = StationIdentityHelper.FormatStationName(roomNumber, computerNumberOrName);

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
            UserName = studentName,
            RoomNumber = roomNumber,
            ComputerNumberOrName = computerNumberOrName,
            StationDisplayName = stationDisplayName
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
                githubRepo: githubRepo,
                roomNumber: roomNumber,
                computerNumberOrName: computerNumberOrName);

            _isInstalling = false;
            CloseTitleButton.IsEnabled = true;

            BuildInstalledSummary(studentName, stationDisplayName);

            _currentStep = 5;
            UpdateStepUi(animate: true);

        }
        catch (Exception ex)
        {

            _isInstalling = false;
            CloseTitleButton.IsEnabled = true;
            BackButton.Visibility = Visibility.Visible;
            BackButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            InstallHeadlineText.Text = "Instalacja przerwana";
            InstallLogList.Items.Add($"[BŁĄD] {ex.Message}");
            MessageBox.Show(
                $"Wystąpił błąd podczas instalacji ZSA OS 9.4.0:\n{ex.Message}",
                "Błąd instalacji",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void BuildInstalledSummary(string studentName, string stationDisplayName)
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
            : "Podstawowa konfiguracja ZSA OS 9.4.0";

        InstalledSummaryText.Text =
            $"Profil ucznia „{studentName}” ({stationDisplayName}) jest gotowy. Zainstalowane komponenty ({enabledModules.Count}): {modulesList}.";
    }

    private void UpdateStepUi(bool animate)
    {
        Step1Panel.Visibility = _currentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2Panel.Visibility = _currentStep == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3Panel.Visibility = _currentStep == 3 ? Visibility.Visible : Visibility.Collapsed;
        Step4Panel.Visibility = _currentStep == 4 ? Visibility.Visible : Visibility.Collapsed;
        Step5Panel.Visibility = _currentStep == 5 ? Visibility.Visible : Visibility.Collapsed;

        WizardPresentation.ShowStep(StepTrack, StepCounter, StageContainer, _currentStep, 5, animate);
        StageScroll.ScrollToTop();

        switch (_currentStep)
        {
            case 1:
                BackButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                NextButtonLabel.Text = "Dalej";

                NextButton.IsEnabled = true;
                break;

            case 2:
                BackButton.Visibility = Visibility.Visible;
                BackButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                NextButtonLabel.Text = "Dalej";

                NextButton.IsEnabled = AcceptEulaCheckBox.IsChecked == true;
                break;

            case 3:
                BackButton.Visibility = Visibility.Visible;
                BackButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = true;
                NextButtonLabel.Text = "Zainstaluj";

                NextButton.IsEnabled = true;
                break;

            case 4:
                BackButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Visible;
                CancelButton.IsEnabled = false;
                NextButtonLabel.Text = "Instalowanie...";

                NextButton.IsEnabled = false;
                break;

            case 5:
                BackButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Collapsed;
                NextButtonLabel.Text = LaunchNowCheckBox.IsChecked == true ? "Zakończ i uruchom" : "Zakończ";

                NextButton.IsEnabled = true;
                break;
        }

    }
}
