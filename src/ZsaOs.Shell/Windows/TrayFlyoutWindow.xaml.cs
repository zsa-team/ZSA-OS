using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public sealed record NotificationViewItem(
    string Id,
    string Category,
    string Title,
    string Body,
    string FormattedTime);

public partial class TrayFlyoutWindow : Window
{
    private static readonly CultureInfo PolishCulture = new("pl-PL");

    private static readonly SolidColorBrush AccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)));
    private static readonly SolidColorBrush ActiveSurfaceBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x16, 0x1E, 0x2E)));
    private static readonly SolidColorBrush Room603BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x28, 0x10, 0x15)));
    private static readonly SolidColorBrush Room603BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)));
    private static readonly SolidColorBrush Room603TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)));
    private static readonly SolidColorBrush BaseSurfaceBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x0A, 0x0D, 0x14)));
    private static readonly SolidColorBrush HairlineBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x23, 0x2D, 0x42)));
    private static readonly SolidColorBrush ToggleOffBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)));
    private static readonly SolidColorBrush TextPrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)));
    private static readonly SolidColorBrush TextSecondaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)));
    private static readonly SolidColorBrush TextMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69)));
    private static readonly SolidColorBrush RoomBadgeBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1A, 0x24, 0x38)));

    private static readonly SolidColorBrush SprawdzianBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x3B, 0x11, 0x15)));
    private static readonly SolidColorBrush SprawdzianFgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)));
    private static readonly SolidColorBrush KartkowkaBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x36, 0x22, 0x09)));
    private static readonly SolidColorBrush KartkowkaFgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFD, 0xBA, 0x74)));
    private static readonly SolidColorBrush ZadanieBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x0E, 0x24, 0x3A)));
    private static readonly SolidColorBrush ZadanieFgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)));

    private readonly Action _onToggleSound;
    private readonly Action<string> _onChangeWallpaperMode;
    private readonly Action _onToggleTvVisibility;
    private readonly Action _onToggleMascot;
    private readonly Action _onToggleGuardian;
    private readonly Action _onOpenAllSettings;
    private readonly Action _onClearNotifications;
    private readonly Action _onNotificationsViewed;
    private readonly DispatcherTimer _liveTimer;

    private ZsaStateSnapshot? _latestSnapshot;
    private string _activeMode = "calendar";
    private int _renderedCalendarDay = -1;
    private int _renderedCalendarMonth = -1;
    private int _lastActiveLessonNumber = -2;
    private DayOfWeek _lastRenderedDayOfWeek = (DayOfWeek)(-1);
    private string _lastScheduleSignature = string.Empty;

    public string ActiveMode => _activeMode;
    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;

    public TrayFlyoutWindow(
        Action onToggleSound,
        Action<string> onChangeWallpaperMode,
        Action onToggleTvVisibility,
        Action onToggleMascot,
        Action onToggleGuardian,
        Action onOpenAllSettings,
        Action onClearNotifications,
        Action onNotificationsViewed)
    {
        InitializeComponent();

        _onToggleSound = onToggleSound;
        _onChangeWallpaperMode = onChangeWallpaperMode;
        _onToggleTvVisibility = onToggleTvVisibility;
        _onToggleMascot = onToggleMascot;
        _onToggleGuardian = onToggleGuardian;
        _onOpenAllSettings = onOpenAllSettings;
        _onClearNotifications = onClearNotifications;
        _onNotificationsViewed = onNotificationsViewed;

        _liveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _liveTimer.Tick += (_, _) =>
        {
            if (IsVisible && string.Equals(_activeMode, "calendar", StringComparison.OrdinalIgnoreCase))
            {
                RefreshCalendarAndBells();
            }
        };

        Deactivated += (_, _) =>
        {
            LastHiddenUtc = DateTime.UtcNow;
            _liveTimer.Stop();
            Hide();
        };

        Closed += (_, _) => _liveTimer.Stop();

        var now = DateTime.Now;
        BuildCalendarGrid(now);
        BuildBellScheduleList(now.DayOfWeek, -1);
        BuildTerminarzList();
    }

    public void ShowMode(
        string mode,
        ZsaStateSnapshot snapshot,
        IReadOnlyList<NotificationEntry> notifications,
        bool isTvVisible)
    {
        _latestSnapshot = snapshot;
        SetActiveMode(mode);
        UpdateState(snapshot, isTvVisible);
        UpdateNotifications(notifications);

        if (string.Equals(_activeMode, "calendar", StringComparison.OrdinalIgnoreCase))
        {
            RefreshCalendarAndBells(forceRebuild: true);
            _liveTimer.Start();
        }
        else
        {
            _liveTimer.Stop();
        }

        if (string.Equals(_activeMode, "notifications", StringComparison.OrdinalIgnoreCase))
        {
            _onNotificationsViewed();
        }

        UpdateLayout();
        PositionBottomRight();

        if (!IsVisible)
        {
            Opacity = 0;
            FlyoutSlideTransform.Y = 12;
            Show();
            PlayShowAnimation();
        }
        else
        {
            PositionBottomRight();
        }

        Activate();
    }

    public void UpdateState(ZsaStateSnapshot snapshot, bool isTvVisible)
    {
        _latestSnapshot = snapshot;
        var settings = snapshot.Settings;

        // Sound toggle visuals
        ApplyToggleVisual(PillQuickSound, KnobQuickSound, settings.SoundEnabled);
        TxtQuickSoundSub.Text = settings.SoundEnabled
            ? "Efekty dźwiękowe systemu włączone"
            : "Dźwięki ZSA OS są wyciszone";
        QuickSoundIcon.Data = (Geometry)FindResource(settings.SoundEnabled ? "IconVolumeOn" : "IconVolumeOff");

        // TV mode visuals
        string mode = (settings.WallpaperMode ?? "borderless").Trim().ToLowerInvariant();
        ApplySegmentButtonVisual(BtnModeBorderless, mode == "borderless");
        ApplySegmentButtonVisual(BtnModeWorkerW, mode == "workerw");
        ApplySegmentButtonVisual(BtnModeWindow, mode == "window");

        TxtQuickTvSub.Text = !isTvVisible
            ? "Transmisja ZSA 24 TV jest wstrzymana"
            : mode switch
            {
                "workerw" => "Tryb WorkerW (osadzony za ikonami)",
                "window" => "Tryb pływającego okna TV",
                _ => "Bezpieczny tryb Borderless (domyślny)"
            };
        BtnToggleTvVisible.Content = isTvVisible ? "Ukryj TV" : "Pokaż TV";

        // Mascot & Guardian toggles
        ApplyToggleVisual(PillQuickMascot, KnobQuickMascot, settings.MascotEnabled);
        TxtQuickMascotSub.Text = settings.MascotEnabled
            ? "Asystent Pan ZSA widoczny na pulpicie"
            : "Asystent Pan ZSA ukryty";

        ApplyToggleVisual(PillQuickGuardian, KnobQuickGuardian, settings.GuardianEnabled);
        TxtQuickGuardianSub.Text = settings.GuardianEnabled
            ? "Aktywna ochrona Guardian 8.0 (AI, gry, strony)"
            : "Ochrona ZSA Guardian wstrzymana";

        if (string.Equals(_activeMode, "calendar", StringComparison.OrdinalIgnoreCase))
        {
            UpdateCalendarTitleFromSnapshot();
            if (IsVisible)
            {
                RefreshCalendarAndBells(forceRebuild: true);
            }
        }
    }

    public void UpdateNotifications(IReadOnlyList<NotificationEntry> notifications)
    {
        var list = notifications
            .Select(n => new NotificationViewItem(
                n.Id,
                string.IsNullOrWhiteSpace(n.Category) ? "SYSTEM" : n.Category.ToUpperInvariant(),
                n.Title,
                n.Body,
                n.Timestamp.ToLocalTime().ToString("HH:mm")))
            .ToList();

        NotificationsItems.ItemsSource = list;
        bool isEmpty = list.Count == 0;
        EmptyNotificationsState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        BtnClearNotifications.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        TxtNotificationsCount.Text = isEmpty
            ? "Brak aktywnych powiadomień"
            : list.Count == 1
                ? "1 zapisane zdarzenie"
                : $"{list.Count} zapisanych zdarzeń";
    }

    private void UpdateCalendarTitleFromSnapshot()
    {
        bool linked = _latestSnapshot?.Librus?.IsConnected == true &&
                      !string.IsNullOrWhiteSpace(_latestSnapshot.Librus.ClassName);
        TxtFlyoutTitle.Text = linked
            ? $"Kalendarz i Plan {_latestSnapshot!.Librus.ClassName}"
            : "Kalendarz i Plan Lekcji ZSA";
    }

    private void SetActiveMode(string rawMode)
    {
        _activeMode = (rawMode ?? "calendar").Trim().ToLowerInvariant() switch
        {
            "notifications" => "notifications",
            "quick" => "quick",
            _ => "calendar"
        };

        CalendarPanel.Visibility = _activeMode == "calendar" ? Visibility.Visible : Visibility.Collapsed;
        NotificationsPanel.Visibility = _activeMode == "notifications" ? Visibility.Visible : Visibility.Collapsed;
        QuickSettingsPanel.Visibility = _activeMode == "quick" ? Visibility.Visible : Visibility.Collapsed;

        ApplyModeTabHighlight(BtnTabCalendar, _activeMode == "calendar");
        ApplyModeTabHighlight(BtnTabNotifications, _activeMode == "notifications");
        ApplyModeTabHighlight(BtnTabQuick, _activeMode == "quick");

        switch (_activeMode)
        {
            case "notifications":
                TxtFlyoutTitle.Text = "Centrum Powiadomień ZSA";
                HeaderIcon.Data = (Geometry)FindResource("IconBell");
                break;
            case "quick":
                TxtFlyoutTitle.Text = "Szybkie Ustawienia ZSA OS 8.0";
                HeaderIcon.Data = (Geometry)FindResource("IconSliders");
                break;
            default:
                UpdateCalendarTitleFromSnapshot();
                HeaderIcon.Data = (Geometry)FindResource("IconCalendar");
                break;
        }
    }

    private void PositionBottomRight()
    {
        UpdateLayout();
        double actualH = ActualHeight > 20 ? ActualHeight : 480;
        Left = Math.Max(8, SystemParameters.PrimaryScreenWidth - Width - 10);
        Top = Math.Max(8, SystemParameters.PrimaryScreenHeight - 48 - actualH - 8);
    }

    private void PlayShowAnimation()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = ease
        };
        var slide = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = ease
        };

        BeginAnimation(OpacityProperty, fade);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    private void RefreshCalendarAndBells(bool forceRebuild = false)
    {
        var now = DateTime.Now;
        if (now.Day != _renderedCalendarDay || now.Month != _renderedCalendarMonth)
        {
            BuildCalendarGrid(now);
        }

        string monthTitle = now.ToString("MMMM yyyy", PolishCulture);
        TxtMonthYear.Text = char.ToUpper(monthTitle[0], PolishCulture) + monthTitle[1..];
        string dayHeader = now.ToString("dddd, dd.MM", PolishCulture);
        TxtTodayFull.Text = char.ToUpper(dayHeader[0], PolishCulture) + dayHeader[1..];

        bool isLinked = _latestSnapshot?.Librus?.IsConnected == true &&
                        _latestSnapshot.WeeklySchedule is { Count: > 0 };

        int activeLessonNumber = -1;
        if (!isLinked)
        {
            TxtBellCountdown.Text = "Klasa nieprzypisana — zaloguj się przez Librus";
        }
        else
        {
            var status = SchoolScheduleData.GetCurrentStatus(
                now,
                _latestSnapshot!.WeeklySchedule,
                _latestSnapshot.Librus.ClassName);
            TxtBellCountdown.Text = FreeAiClient.StripEmojis(status.BannerText);
            activeLessonNumber = status.CurrentLesson?.LessonNumber ?? -1;
        }

        string sig = $"{isLinked}|{_latestSnapshot?.Librus?.ClassName}|{_latestSnapshot?.Terminarz?.Count ?? 0}";
        if (forceRebuild ||
            activeLessonNumber != _lastActiveLessonNumber ||
            now.DayOfWeek != _lastRenderedDayOfWeek ||
            !string.Equals(sig, _lastScheduleSignature, StringComparison.Ordinal))
        {
            _lastScheduleSignature = sig;
            BuildBellScheduleList(now.DayOfWeek, activeLessonNumber);
            BuildTerminarzList();
        }
    }

    private void BuildCalendarGrid(DateTime now)
    {
        _renderedCalendarDay = now.Day;
        _renderedCalendarMonth = now.Month;

        CalendarDaysGrid.Children.Clear();

        var firstDayOfMonth = new DateTime(now.Year, now.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
        int startOffset = ((int)firstDayOfMonth.DayOfWeek + 6) % 7;

        var prevMonth = firstDayOfMonth.AddMonths(-1);
        int daysInPrevMonth = DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month);

        for (int i = 0; i < startOffset; i++)
        {
            int dayNum = daysInPrevMonth - startOffset + 1 + i;
            CalendarDaysGrid.Children.Add(CreateDayCell(dayNum, isCurrentMonth: false, isToday: false));
        }

        for (int d = 1; d <= daysInMonth; d++)
        {
            CalendarDaysGrid.Children.Add(CreateDayCell(d, isCurrentMonth: true, isToday: d == now.Day));
        }

        int totalCells = startOffset + daysInMonth;
        int trailing = (7 - (totalCells % 7)) % 7;
        for (int d = 1; d <= trailing; d++)
        {
            CalendarDaysGrid.Children.Add(CreateDayCell(d, isCurrentMonth: false, isToday: false));
        }
    }

    private static Border CreateDayCell(int dayNumber, bool isCurrentMonth, bool isToday)
    {
        var border = new Border
        {
            Height = 24,
            Margin = new Thickness(1.5),
            CornerRadius = new CornerRadius(6),
            Background = isToday ? AccentBrush : Brushes.Transparent
        };

        border.Child = new TextBlock
        {
            Text = dayNumber.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11,
            FontWeight = isToday ? FontWeights.Bold : FontWeights.Medium,
            Foreground = isToday
                ? Brushes.White
                : isCurrentMonth
                    ? TextPrimaryBrush
                    : TextMutedBrush
        };

        return border;
    }

    private void BuildBellScheduleList(DayOfWeek dayOfWeek, int activeLessonNumber)
    {
        _lastActiveLessonNumber = activeLessonNumber;
        _lastRenderedDayOfWeek = dayOfWeek;
        BellSchedulePanel.Children.Clear();

        bool isLinked = _latestSnapshot?.Librus?.IsConnected == true &&
                        _latestSnapshot.WeeklySchedule is { Count: > 0 };

        if (!isLinked)
        {
            TxtScheduleHeader.Text = "PLAN LEKCJI • NIEPRZYPISANA KLASA";
            var infoBorder = new Border
            {
                Background = ActiveSurfaceBrush,
                BorderBrush = HairlineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 9, 10, 9),
                Margin = new Thickness(2),
                Child = new TextBlock
                {
                    Text = "Klasa nieprzypisana — otwórz Librus Synergia lub Plan Lekcji w ZSA Hub, aby podpiąć swój plan zajęć.",
                    Foreground = TextSecondaryBrush,
                    FontSize = 10.8,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            BellSchedulePanel.Children.Add(infoBorder);
            return;
        }

        var bellSlots = SchoolScheduleData.GetBellSlots();
        var dayKey = SchoolScheduleData.GetDayKey(dayOfWeek);
        var dayDto = _latestSnapshot!.WeeklySchedule.FirstOrDefault(d =>
            d.DayOfWeek == dayOfWeek || string.Equals(d.DayKey, dayKey, StringComparison.OrdinalIgnoreCase));

        var dayLessons = (dayDto?.Lessons ?? new List<ScheduleLessonEntry>())
            .GroupBy(l => l.LessonNumber)
            .ToDictionary(g => g.Key, g => g.First());

        string classUpper = string.IsNullOrWhiteSpace(_latestSnapshot.Librus.ClassName)
            ? "TWOJA KLASA"
            : _latestSnapshot.Librus.ClassName.Trim().ToUpperInvariant();

        bool isWeekend = dayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        TxtScheduleHeader.Text = isWeekend
            ? $"DZWONKI AT MANS ({classUpper} • WEEKEND)"
            : $"PLAN {classUpper} • DZIŚ ({dayLessons.Count} LEKCJI)";

        foreach (var slot in bellSlots)
        {
            dayLessons.TryGetValue(slot.Number, out var lesson);
            bool isActive = slot.Number == activeLessonNumber;
            bool isRoom603 = lesson is not null && (lesson.IsSubstitution || lesson.Room.Contains("603", StringComparison.OrdinalIgnoreCase));

            var rowBorder = new Border
            {
                Background = isRoom603
                    ? Room603BgBrush
                    : isActive
                        ? ActiveSurfaceBrush
                        : Brushes.Transparent,
                BorderBrush = isRoom603
                    ? Room603BorderBrush
                    : isActive
                        ? AccentBrush
                        : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(1, 1.5, 1, 1.5)
            };

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var timeText = new TextBlock
            {
                Text = $"{slot.Number}. {slot.StartTime}-{slot.EndTime}",
                Foreground = isActive ? AccentBrush : (isRoom603 ? Room603TextBrush : TextSecondaryBrush),
                FontSize = 9.8,
                FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(timeText, 0);

            string subjectLabel = lesson is not null
                ? (lesson.IsSubstitution ? $"{lesson.Subject} (Zastępstwo)" : lesson.Subject)
                : (isWeekend ? "Dzień wolny (Weekend)" : "Okienko / Wolne");

            var subjectText = new TextBlock
            {
                Text = subjectLabel,
                Foreground = lesson is not null
                    ? (isRoom603 ? Room603TextBrush : TextPrimaryBrush)
                    : TextMutedBrush,
                FontSize = 10.4,
                FontWeight = isActive || isRoom603 ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = lesson is not null
                    ? $"{slot.Number}. {lesson.Subject} ({lesson.Room}, {slot.StartTime}-{slot.EndTime})"
                    : $"{slot.Number}. {slot.StartTime}-{slot.EndTime}",
                Margin = new Thickness(4, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(subjectText, 1);

            rowGrid.Children.Add(timeText);
            rowGrid.Children.Add(subjectText);

            if (lesson is not null && !string.IsNullOrWhiteSpace(lesson.Room))
            {
                var roomPill = new Border
                {
                    Background = isRoom603 ? Room603BorderBrush : RoomBadgeBgBrush,
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(5, 1, 5, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = lesson.Room,
                        Foreground = isRoom603 ? Brushes.White : (isActive ? AccentBrush : TextSecondaryBrush),
                        FontSize = 9.6,
                        FontWeight = FontWeights.Bold
                    }
                };
                Grid.SetColumn(roomPill, 2);
                rowGrid.Children.Add(roomPill);
            }

            rowBorder.Child = rowGrid;
            BellSchedulePanel.Children.Add(rowBorder);
        }
    }

    private void BuildTerminarzList()
    {
        TerminarzSchedulePanel.Children.Clear();

        var today = DateTime.Today;
        var upcoming = (_latestSnapshot?.Terminarz ?? new List<TerminarzItem>())
            .Where(t => !t.IsDone)
            .Select(t =>
            {
                bool ok = DateTime.TryParseExact(t.DateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                          || DateTime.TryParse(t.DateIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
                int days = ok ? (dt.Date - today).Days : 999;
                return (Item: t, Parsed: ok, Date: dt, Days: days);
            })
            .Where(x => !x.Parsed || x.Days >= -1)
            .OrderBy(x => x.Days)
            .Take(4)
            .ToList();

        TxtTerminarzCount.Text = upcoming.Count == 1
            ? "1 nadchodzący"
            : $"{upcoming.Count} nadchodzące";

        if (upcoming.Count == 0)
        {
            TerminarzSchedulePanel.Children.Add(new TextBlock
            {
                Text = "Brak nadchodzących sprawdzianów i kartkówek w Terminarzu.",
                Foreground = TextMutedBrush,
                FontSize = 10.4,
                Padding = new Thickness(7, 6, 7, 6),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var entry in upcoming)
        {
            var item = entry.Item;
            string typeUpper = (item.Type ?? "SPRAWDZIAN").Trim().ToUpperInvariant();
            bool isSprawdzian = typeUpper.Contains("SPRAWDZIAN");
            bool isKartkowka = typeUpper.Contains("KARTK");

            var badgeBg = isSprawdzian ? SprawdzianBgBrush : (isKartkowka ? KartkowkaBgBrush : ZadanieBgBrush);
            var badgeFg = isSprawdzian ? SprawdzianFgBrush : (isKartkowka ? KartkowkaFgBrush : ZadanieFgBrush);

            string whenLabel = entry.Parsed
                ? entry.Days switch
                {
                    < 0 => "Wczoraj",
                    0 => "DZIŚ!",
                    1 => "Jutro",
                    <= 7 => $"Za {entry.Days} dni",
                    _ => entry.Date.ToString("dd.MM", CultureInfo.InvariantCulture)
                }
                : item.DateIso;

            var row = new Border
            {
                Background = BaseSurfaceBrush,
                BorderBrush = HairlineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(1, 2, 1, 2),
                ToolTip = string.IsNullOrWhiteSpace(item.Topic)
                    ? $"{item.Type}: {item.Subject} ({item.DateIso})"
                    : $"{item.Type}: {item.Subject} — {item.Topic} ({item.DateIso})"
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var typePill = new Border
            {
                Background = badgeBg,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1.5, 5, 1.5),
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = isSprawdzian ? "SPR" : (isKartkowka ? "KART" : typeUpper[..Math.Min(4, typeUpper.Length)]),
                    Foreground = badgeFg,
                    FontSize = 8.8,
                    FontWeight = FontWeights.Bold
                }
            };
            Grid.SetColumn(typePill, 0);

            var titleBlock = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.Topic)
                    ? item.Subject
                    : $"{item.Subject} • {item.Topic}",
                Foreground = TextPrimaryBrush,
                FontSize = 10.4,
                FontWeight = FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetColumn(titleBlock, 1);

            var whenBlock = new TextBlock
            {
                Text = whenLabel,
                Foreground = entry.Days == 0 ? Room603TextBrush : TextSecondaryBrush,
                FontSize = 9.8,
                FontWeight = entry.Days <= 1 ? FontWeights.Bold : FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(whenBlock, 2);

            grid.Children.Add(typePill);
            grid.Children.Add(titleBlock);
            grid.Children.Add(whenBlock);

            row.Child = grid;
            TerminarzSchedulePanel.Children.Add(row);
        }
    }

    private static void ApplyModeTabHighlight(Button button, bool isActive)
    {
        button.Background = isActive ? ActiveSurfaceBrush : Brushes.Transparent;
        button.Foreground = isActive ? AccentBrush : TextSecondaryBrush;
    }

    private static void ApplyToggleVisual(Border pill, FrameworkElement knob, bool enabled)
    {
        pill.Background = enabled ? AccentBrush : ToggleOffBrush;
        knob.HorizontalAlignment = enabled ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    private static void ApplySegmentButtonVisual(Button button, bool isActive)
    {
        button.Background = isActive ? ActiveSurfaceBrush : BaseSurfaceBrush;
        button.BorderBrush = isActive ? AccentBrush : HairlineBrush;
        button.Foreground = isActive ? Brushes.White : TextSecondaryBrush;
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private void OnTabCalendarClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("calendar");
        RefreshCalendarAndBells(forceRebuild: true);
        _liveTimer.Start();
        PositionBottomRight();
    }

    private void OnTabNotificationsClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("notifications");
        _liveTimer.Stop();
        _onNotificationsViewed();
        PositionBottomRight();
    }

    private void OnTabQuickClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("quick");
        _liveTimer.Stop();
        PositionBottomRight();
    }

    private void OnClearNotificationsClick(object sender, RoutedEventArgs e) => _onClearNotifications();

    private void OnToggleSoundClick(object sender, RoutedEventArgs e) => _onToggleSound();

    private void OnToggleTvVisibilityClick(object sender, RoutedEventArgs e) => _onToggleTvVisibility();

    private void OnWallpaperModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string mode)
        {
            _onChangeWallpaperMode(mode);
        }
    }

    private void OnToggleMascotClick(object sender, RoutedEventArgs e) => _onToggleMascot();

    private void OnToggleGuardianClick(object sender, RoutedEventArgs e) => _onToggleGuardian();

    private void OnOpenAllSettingsClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _onOpenAllSettings();
    }
}
