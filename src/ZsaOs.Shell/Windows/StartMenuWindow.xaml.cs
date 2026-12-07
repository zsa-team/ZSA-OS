using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZsaOs.Core.Models;

namespace ZsaOs.Shell.Windows;

public sealed record StartMenuTileItem(
    string Id,
    string Title,
    string Subtitle,
    string Keywords,
    string IconKey,
    Geometry? IconGeometry = null,
    bool IsWindowsApp = false)
{
    public bool HasProductMark => Id is "zet" or "ztv" or "zas" or "zcord";
}

public partial class StartMenuWindow : Window
{
    private static readonly List<StartMenuTileItem> BaseZsaApps = new()
    {
        new("browser", "Przeglądarka ZSA Net", "Szybka sieć + blokada Guardian", "przegladarka przeglądarka zsa net internet www browser", "IconGlobe"),
        new("explorer", "Pliki", "Pliki, Pobrane i Kwarantanna", "eksplorator pliki foldery pobrane kwarantanna skaner", "IconFolder"),
        new("taskmgr", "ZSA Menedżer Zadań", "CPU, RAM i Guardian Monitor", "menedzer menedżer zadan zadań procesy cpu ram wydajność", "IconActivity"),
        new("trolling", "Centrum Trollingu", "12 trybów + 20 memów ZSA", "trolling troll memy 1fps waz wąż plan lekcji", "IconFlame"),
        new("market", "ZSA Market", "Premium -40%, MAX, ULTRA, Coins", "market sklep merch vip max ultra coins zakupy stripe", "IconMarket"),
        new("store", "ZSA Store", "Sklep aplikacji (ZET, ZTV, ZAS, ZCord)", "store sklep aplikacje github zsendanywhere zet ztv zas zcord pobierz", "IconMarket"),
        new("games", "Gry ZSA", "5 legalnych gier HTML5", "gry games runner flappy snake clicker bugblaster", "IconGames"),
        new("legitymacja", "mZSA Legitymacja", "Cyfrowa legitymacja 3D", "mzsa legitymacja karta uczen hologram", "IconIdCard"),
        new("plan", "Plan lekcji", "Twój plan zajęć • ZSA OS", "plan lekcji dzwonki 603 mister e librus", "IconCalendar"),
        new("terminarz", "Terminarz ZSA", "Sprawdziany i kartkówki", "terminarz sprawdzian kartkowka zadanie librus", "IconClock"),
        new("librus", "Oficjalny Librus", "Bezpieczna synchronizacja Synergia", "librus synergia portal oceny dziennik oficjalny", "IconExternalLink"),
        new("dziennik", "Dziennik", "Ranga, Uwagi, Zakończenia", "dziennik punkty ranga uwagi kontrakty odznaki event", "IconJournal"),
        new("quest", "Kwest Odblokowania", "Przepustka 60 min AI/Gry", "kwest quest przepustka ai odblokowanie", "IconUnlock"),
        new("wymowki", "Generator Wymówek", "48+ wymówek na każdą lekcję", "wymowki wymówki generator nauczyciel tv chaos", "IconMessage"),
        new("fiszki", "Fiszkownik INF.03", "40 fiszek 3D (+1 Coin)", "fiszki fiszkownik nauka html css js php sql sieci", "IconBook"),
        new("kalkulator", "Kalkulator ZSA", "Matematyka z humorem INF.03", "kalkulator liczenie matematyka calc", "IconCalculator"),
        new("codepad", "ZSA CodePad", "Notatnik INF.03 + Linter", "codepad kod html css sql php notatnik edytor linter", "IconCode"),
        new("ruletka", "Koło Fortuny", "Ruletka przerw i nagród", "ruletka kolo koło fortuny losowanie nagrody spin", "IconWheel"),
        new("radio", "ZSA Radio", "Synth Lo-Fi i Soundboard", "radio muzyka soundboard dzwonki lofi audio", "IconRadio"),
        new("terminal", "ZSA Terminal", "Konsola retro zsa-sh", "terminal konsola cmd shell zsa-sh haker", "IconTerminal"),
        new("ustawienia", "Ustawienia", "Tapeta, Guardian 9.4.2, Skany", "ustawienia opcje guardian reklamy tapeta usb demo kwarantanna", "IconSettings"),
        new("ztv", "ZTV", "Telewizja szkolna", "tv telewizja wiadomosci news zsa24 ztv", "ZtvMark"),
        new("zet", "ZET", "Prześlij lub odbierz pliki", "transfer przesyłanie plików qr zsendanywhere zet", "ZetMark"),
        new("zas", "ZAS", "Asystent ZSA — Offline i AI", "zas asystent ai pomoc czat", "ZasMark"),
        new("zcord", "ZCord", "Szkolny komunikator E2EE", "zcord komunikator chat czat discord wiadomosci", "ZcordMark"),
        new("exam", "Egzamin INF.03", "Szybki test kwalifikacyjny", "egzamin inf03 inf.03 test quiz kartkowka", "IconGraduation")
    };

    private static readonly List<StartMenuTileItem> BaseWinApps = new()
    {
        new("explorer", "Eksplorator Windows", "Menedżer plików Windows", "eksplorator pliki foldery dyski explorer", "IconFolder", IsWindowsApp: true),
        new("browser", "Przeglądarka Windows", "Domyślna przeglądarka WWW", "przegladarka przeglądarka internet browser chrome edge", "IconGlobe", IsWindowsApp: true),
        new("notepad", "Notatnik", "Systemowy Notatnik Windows", "notatnik tekst notepad", "IconDocument", IsWindowsApp: true),
        new("taskmgr", "Menedżer zadań Win", "Procesy i wydajność Windows", "menedzer menedżer zadan zadań taskmgr procesy", "IconActivity", IsWindowsApp: true)
    };

    private readonly List<StartMenuTileItem> _allZsaApps;
    private readonly List<StartMenuTileItem> _allWinApps;
    private readonly Action<string> _onOpenZsaApp;
    private readonly Action<string> _onLaunchWindowsApp;
    private readonly Action _onRestartZsa;
    private readonly Action _onExitZsaUltra;
    private readonly Action<bool>? _onSystemPowerAction;

    private bool _showAll;
    private bool _isHiding;
    private int _animGen;
    private string? _pendingPowerAction;
    private static readonly string[] Pinned = ["plan", "dziennik", "explorer", "ustawienia"];
    private List<StartMenuTileItem> _filteredZsa = new();
    private List<StartMenuTileItem> _filteredWin = new();

    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;
    public bool IsHiding => _isHiding;

    public StartMenuWindow(
        Action<string> onOpenZsaApp,
        Action<string> onLaunchWindowsApp,
        Action onRestartZsa,
        Action onExitZsaUltra,
        Action<bool>? onSystemPowerAction = null)
    {
        InitializeComponent();
        _onOpenZsaApp = onOpenZsaApp;
        _onLaunchWindowsApp = onLaunchWindowsApp;
        _onRestartZsa = onRestartZsa;
        _onExitZsaUltra = onExitZsaUltra;
        _onSystemPowerAction = onSystemPowerAction;

        _allZsaApps = BaseZsaApps
            .Where(item => !ZsaEdition.IsDemoPresentation || (item.Id != "trolling" && item.Id != "ztv"))
            .Select(ResolveIcon)
            .ToList();
        _allWinApps = BaseWinApps.Select(ResolveIcon).ToList();

        if (ZsaEdition.IsDemoPresentation)
        {
            Title = "Menu Start — ZSA OS 9.4.2 Demo";
            TxtDemoBadge.Visibility = Visibility.Visible;
        }

        ApplyFilter(string.Empty);

        Deactivated += (_, _) =>
        {
            HideAnimated();
        };

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                _isHiding = false;
                _showAll = false;
                ClearPowerConfirm();
                TxtSearch.Text = string.Empty;
                ApplyFilter(string.Empty);
                PlayOpenAnimation();
                Dispatcher.BeginInvoke(() => TxtSearch.Focus());
            }
        };
    }

    private StartMenuTileItem ResolveIcon(StartMenuTileItem item)
    {
        var geometry = TryFindResource(item.IconKey) as Geometry;
        return item with { IconGeometry = geometry };
    }

    public void PositionAboveStartButton()
    {
        var wa = SystemParameters.WorkArea;
        double safeBottom = Math.Min(wa.Bottom, SystemParameters.PrimaryScreenHeight - 48.0);
        Left = Math.Max(wa.Left + 10, 10);
        Top = Math.Max(wa.Top + 8, safeBottom - Height - 12);
        Topmost = true;
    }

    public void UpdateState(ZsaStateSnapshot snapshot)
    {
        TxtUserName.Text = snapshot.UserName;
        BtnWindowsUltraMode.Visibility = (snapshot.IsMaxOrUltra || snapshot.Subscription.HasWindowsAccess) ? Visibility.Visible : Visibility.Collapsed;
        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
    }

    private void OnAllAppsClick(object sender, RoutedEventArgs e)
    {
        _showAll = !_showAll;
        ApplyFilter(TxtSearch.Text);
    }

    private void OnSessionLockClick(object sender, RoutedEventArgs e)
    {
        HideAnimated();
        _onOpenZsaApp("lock_exam");
    }

    public void ShowAnimated()
    {
        PositionAboveStartButton();
        bool wasHiding = _isHiding;
        _isHiding = false;
        _animGen++;

        if (!IsVisible)
        {
            Show();
        }
        else if (wasHiding)
        {
            PlayOpenAnimation();
        }

        Activate();
    }

    public void HideAnimated()
    {
        if (!IsVisible || _isHiding) return;
        LastHiddenUtc = DateTime.UtcNow;

        int gen = ++_animGen;
        if (!ZsaOs.Indeks.WindowMotion.Enabled)
        {
            BeginAnimation(OpacityProperty, null);
            MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            MenuSlideTransform.Y = 0;
            Hide();
            return;
        }

        _isHiding = true;
        BeginAnimation(OpacityProperty, null);
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);

        var ease = new QuarticEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(130);

        var fadeOut = new DoubleAnimation(Opacity, 0, duration) { EasingFunction = ease };
        var slideDown = new DoubleAnimation(MenuSlideTransform.Y, 12, duration) { EasingFunction = ease };

        fadeOut.Completed += (_, _) =>
        {
            if (gen != _animGen) return;
            _isHiding = false;
            BeginAnimation(OpacityProperty, null);
            MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            MenuSlideTransform.Y = 0;
            Hide();
        };

        BeginAnimation(OpacityProperty, fadeOut);
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, slideDown);
    }

    private void PlayOpenAnimation()
    {
        _isHiding = false;
        _animGen++;
        BeginAnimation(OpacityProperty, null);
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 1;
        MenuSlideTransform.Y = 0;
        if (!ZsaOs.Indeks.WindowMotion.Enabled) return;

        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(180);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, duration) { EasingFunction = ease });
    }

    private void ApplyFilter(string rawQuery)
    {
        string q = (rawQuery ?? string.Empty).Trim();
        TxtSearchPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
        BtnClearSearch.Visibility = string.IsNullOrEmpty(q) ? Visibility.Collapsed : Visibility.Visible;

        if (string.IsNullOrEmpty(q))
        {
            _filteredZsa = _showAll ? _allZsaApps.ToList() : Pinned.Select(id => _allZsaApps.First(item => item.Id == id)).ToList();
            _filteredWin = _showAll ? _allWinApps.ToList() : [];
        }
        else
        {
            _filteredZsa = _allZsaApps.Where(t => MatchesQuery(t, q)).ToList();
            _filteredWin = _allWinApps.Where(t => MatchesQuery(t, q)).ToList();
        }

        ZsaAppsItems.ItemsSource = _filteredZsa;
        WinAppsItems.ItemsSource = _filteredWin;

        BtnAllApps.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnAllApps.Content = _showAll ? "‹  Przypięte" : "Wszystkie aplikacje  ›";
        WinBridgeSection.Visibility = _filteredWin.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        TxtNoResults.Visibility = _filteredZsa.Count == 0 && _filteredWin.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static bool MatchesQuery(StartMenuTileItem item, string query)
    {
        return item.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Keywords.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Id.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(TxtSearch.Text);
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(TxtSearch.Text))
            {
                TxtSearch.Text = string.Empty;
            }
            else
            {
                HideAnimated();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (_filteredZsa.Count > 0)
            {
                ZsaOs.Indeks.WindowMotion.RememberLauncher(TxtSearch);
                HideAnimated();
                _onOpenZsaApp(_filteredZsa[0].Id);
                e.Handled = true;
            }
            else if (_filteredWin.Count > 0)
            {
                HideAnimated();
                _onLaunchWindowsApp(_filteredWin[0].Id);
                e.Handled = true;
            }
        }
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        TxtSearch.Text = string.Empty;
        TxtSearch.Focus();
    }

    private void OnZsaAppClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string app)
        {
            ZsaOs.Indeks.WindowMotion.RememberLauncher(btn);
            HideAnimated();
            _onOpenZsaApp(app);
        }
    }

    private void OnWindowsAppClick(object sender, RoutedEventArgs e)
    {
        HideAnimated();
        if (sender is Button btn && btn.Tag is string kind)
        {
            _onLaunchWindowsApp(kind);
        }
    }

    private void OnRestartZsaClick(object sender, RoutedEventArgs e)
    {
        HideAnimated();
        _onRestartZsa();
    }

    private void OnExitZsaUltraClick(object sender, RoutedEventArgs e)
    {
        HideAnimated();
        _onExitZsaUltra();
    }

    private void OnPowerRestartClick(object sender, RoutedEventArgs e)
    {
        _pendingPowerAction = "restart";
        TxtPowerConfirmPrompt.Text = "Czy na pewno uruchomić ponownie komputer?";
        PowerConfirmBar.Visibility = Visibility.Visible;
    }

    private void OnPowerShutdownClick(object sender, RoutedEventArgs e)
    {
        _pendingPowerAction = "shutdown";
        TxtPowerConfirmPrompt.Text = "Czy na pewno wyłączyć komputer?";
        PowerConfirmBar.Visibility = Visibility.Visible;
    }

    private void OnPowerConfirmCancelClick(object sender, RoutedEventArgs e)
    {
        ClearPowerConfirm();
    }

    private void OnPowerConfirmYesClick(object sender, RoutedEventArgs e)
    {
        string? action = _pendingPowerAction;
        ClearPowerConfirm();
        if (string.IsNullOrEmpty(action)) return;

        bool isRestart = string.Equals(action, "restart", StringComparison.OrdinalIgnoreCase);
        HideAnimated();

        if (_onSystemPowerAction is not null)
        {
            _onSystemPowerAction(isRestart);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("shutdown.exe", isRestart ? "/r /t 0" : "/s /t 0")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
            // Ignore shutdown invocation failure
        }
    }

    private void ClearPowerConfirm()
    {
        _pendingPowerAction = null;
        if (PowerConfirmBar is not null)
        {
            PowerConfirmBar.Visibility = Visibility.Collapsed;
        }
    }
}
