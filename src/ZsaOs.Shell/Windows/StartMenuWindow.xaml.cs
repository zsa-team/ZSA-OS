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
    bool IsWindowsApp = false);

public partial class StartMenuWindow : Window
{
    private static readonly List<StartMenuTileItem> BaseZsaApps = new()
    {
        new("browser", "Przeglądarka ZSA Net", "Szybka sieć + blokada Guardian", "przegladarka przeglądarka zsa net internet www browser", "IconGlobe"),
        new("explorer", "ZSA Eksplorator", "Pliki, Pobrane i Kwarantanna", "eksplorator pliki foldery pobrane kwarantanna skaner", "IconFolder"),
        new("taskmgr", "ZSA Menedżer Zadań", "CPU, RAM i Guardian Monitor", "menedzer menedżer zadan zadań procesy cpu ram wydajność", "IconActivity"),
        new("trolling", "Centrum Trollingu", "12 trybów + 20 memów ZSA", "trolling troll memy 1fps waz wąż plan lekcji", "IconFlame"),
        new("market", "ZSA Market", "Premium -40%, ULTRA, Coins", "market sklep merch vip ultra coins zakupy stripe", "IconMarket"),
        new("games", "Gry ZSA", "5 legalnych gier HTML5", "gry games runner flappy snake clicker bugblaster", "IconGames"),
        new("legitymacja", "mZSA Legitymacja", "Cyfrowa legitymacja 3D", "mzsa legitymacja karta uczen hologram", "IconIdCard"),
        new("plan", "Plan Lekcji / Librus", "Twój plan zajęć • AT MANS", "plan lekcji dzwonki 603 mister e librus", "IconCalendar"),
        new("terminarz", "Terminarz ZSA", "Sprawdziany i kartkówki", "terminarz sprawdzian kartkowka zadanie librus", "IconClock"),
        new("librus", "Oficjalny Librus", "Bezpieczna synchronizacja Synergia", "librus synergia portal oceny dziennik oficjalny", "IconExternalLink"),
        new("dziennik", "Dziennik ZSA", "Ranga, Uwagi, Zakończenia", "dziennik punkty ranga uwagi kontrakty odznaki event", "IconJournal"),
        new("quest", "Kwest Odblokowania", "Przepustka 60 min AI/Gry", "kwest quest przepustka ai odblokowanie", "IconUnlock"),
        new("wymowki", "Generator Wymówek", "48+ wymówek na każdą lekcję", "wymowki wymówki generator nauczyciel tv chaos", "IconMessage"),
        new("fiszki", "Fiszkownik INF.03", "40 fiszek 3D (+3 Coins)", "fiszki fiszkownik nauka html css js php sql sieci", "IconBook"),
        new("kalkulator", "Kalkulator ZSA", "Matematyka z humorem INF.03", "kalkulator liczenie matematyka calc", "IconCalculator"),
        new("codepad", "ZSA CodePad", "Notatnik INF.03 + Linter", "codepad kod html css sql php notatnik edytor linter", "IconCode"),
        new("ruletka", "Koło Fortuny", "Ruletka przerw i nagród", "ruletka kolo koło fortuny losowanie nagrody spin", "IconWheel"),
        new("radio", "ZSA Radio", "Synth Lo-Fi i Soundboard", "radio muzyka soundboard dzwonki lofi audio", "IconRadio"),
        new("terminal", "ZSA Terminal", "Konsola retro zsa-sh", "terminal konsola cmd shell zsa-sh haker", "IconTerminal"),
        new("ustawienia", "Ustawienia ZSA OS 8.0", "Tapeta TV, Guardian 8.0, Skany", "ustawienia opcje guardian reklamy tapeta usb demo kwarantanna", "IconSettings"),
        new("tv", "ZSA 24 TV", "Studio na żywo na pulpicie", "tv telewizja wiadomosci news tapeta zsa24", "IconTv"),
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

    private List<StartMenuTileItem> _filteredZsa = new();
    private List<StartMenuTileItem> _filteredWin = new();

    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;

    public StartMenuWindow(
        Action<string> onOpenZsaApp,
        Action<string> onLaunchWindowsApp,
        Action onRestartZsa,
        Action onExitZsaUltra)
    {
        InitializeComponent();
        _onOpenZsaApp = onOpenZsaApp;
        _onLaunchWindowsApp = onLaunchWindowsApp;
        _onRestartZsa = onRestartZsa;
        _onExitZsaUltra = onExitZsaUltra;

        _allZsaApps = BaseZsaApps.Select(ResolveIcon).ToList();
        _allWinApps = BaseWinApps.Select(ResolveIcon).ToList();

        ApplyFilter(string.Empty);

        Deactivated += (_, _) =>
        {
            LastHiddenUtc = DateTime.UtcNow;
            Hide();
        };

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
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
        Left = 10;
        Top = Math.Max(8, SystemParameters.PrimaryScreenHeight - 48 - Height - 8);
    }

    public void UpdateState(ZsaStateSnapshot snapshot)
    {
        TxtUserName.Text = snapshot.UserName;
        TxtRank.Text = $"{snapshot.RankTitle} \u2022 Poziom {snapshot.RankLevel}";
        TxtHeaderPoints.Text = $"{snapshot.Points} pkt";
        TxtHeaderCoins.Text = $"{snapshot.Coins} Coins";

        BadgePremium.Visibility = snapshot.IsPremium ? Visibility.Visible : Visibility.Collapsed;
        TxtPremiumBadgeLabel.Text = snapshot.IsUltra ? "ULTRA" : "VIP";

        // ONLY show "Tryb Windows (ULTRA)" when snapshot.IsUltra == true!
        bool canExitToWindows = snapshot.IsUltra;
        BtnWindowsUltraMode.Visibility = canExitToWindows ? Visibility.Visible : Visibility.Collapsed;
        ColUltraExit.Width = canExitToWindows ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        var initials = string.Concat(snapshot.UserName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(s => char.ToUpperInvariant(s[0])));
        TxtAvatarInitials.Text = string.IsNullOrWhiteSpace(initials) ? "ZS" : initials;

        if (string.Equals(snapshot.ActiveTheme, "gold", StringComparison.OrdinalIgnoreCase) && snapshot.IsPremium)
        {
            MenuRoot.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6B, 0x53, 0x1A));
        }
        else if (string.Equals(snapshot.ActiveTheme, "matrix", StringComparison.OrdinalIgnoreCase))
        {
            MenuRoot.BorderBrush = new SolidColorBrush(Color.FromRgb(0x16, 0x4E, 0x2B));
        }
        else
        {
            MenuRoot.BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x2D, 0x42));
        }
    }

    private void PlayOpenAnimation()
    {
        Opacity = 0;
        MenuSlideTransform.Y = 10;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
    }

    private void ApplyFilter(string rawQuery)
    {
        string q = (rawQuery ?? string.Empty).Trim();
        TxtSearchPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
        BtnClearSearch.Visibility = string.IsNullOrEmpty(q) ? Visibility.Collapsed : Visibility.Visible;

        if (string.IsNullOrEmpty(q))
        {
            _filteredZsa = _allZsaApps.ToList();
            _filteredWin = _allWinApps.ToList();
        }
        else
        {
            _filteredZsa = _allZsaApps.Where(t => MatchesQuery(t, q)).ToList();
            _filteredWin = _allWinApps.Where(t => MatchesQuery(t, q)).ToList();
        }

        ZsaAppsItems.ItemsSource = _filteredZsa;
        WinAppsItems.ItemsSource = _filteredWin;

        LblZsaSection.Visibility = _filteredZsa.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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
                Hide();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (_filteredZsa.Count > 0)
            {
                Hide();
                _onOpenZsaApp(_filteredZsa[0].Id);
                e.Handled = true;
            }
            else if (_filteredWin.Count > 0)
            {
                Hide();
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
        Hide();
        if (sender is Button btn && btn.Tag is string app)
        {
            _onOpenZsaApp(app);
        }
    }

    private void OnWindowsAppClick(object sender, RoutedEventArgs e)
    {
        Hide();
        if (sender is Button btn && btn.Tag is string kind)
        {
            _onLaunchWindowsApp(kind);
        }
    }

    private void OnRestartZsaClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _onRestartZsa();
    }

    private void OnExitZsaUltraClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _onExitZsaUltra();
    }
}
