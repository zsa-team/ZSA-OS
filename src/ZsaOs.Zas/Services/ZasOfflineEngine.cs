using System.Globalization;
using System.Text;

namespace ZsaOs.Zas.Services;

public sealed record ZasReply(
    bool Ok,
    string Reply,
    string Source, // "offline" | "ai" | "system"
    bool NotConfigured = false,
    string? ActionExecuted = null);

public sealed class ZasOfflineEngine
{
    private readonly SystemStatsService _stats;

    public ZasOfflineEngine(SystemStatsService stats)
    {
        _stats = stats;
    }

    public async Task<ZasReply> AnswerAsync(string message, ZasContextSnapshot ctx, Func<string, string?> executeSystemAction, CancellationToken ct = default)
    {
        var raw = (message ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new ZasReply(true, "Wpisz pytanie lub wybierz jedną z szybkich akcji powyżej.", "offline");
        }

        var norm = NormalizePl(raw);

        // 1. System quick actions via chat
        if (ContainsAny(norm, "otworz notatnik", "uruchom notatnik", "notepad"))
        {
            var err = executeSystemAction("open_notepad");
            return err is null
                ? new ZasReply(true, "Otwarto Notatnik (`notepad.exe`). Możesz zanotować materiał z lekcji.", "offline", ActionExecuted: "open_notepad")
                : new ZasReply(false, $"Nie udało się uruchomić Notatnika: {err}", "offline");
        }

        if (ContainsAny(norm, "zrzut ekranu", "screenshot", "wycinek", "snipping"))
        {
            var err = executeSystemAction("screenshot");
            return err is null
                ? new ZasReply(true, "Uruchomiono narzędzie Wycinanie ekranu (Win+Shift+S). Zaznacz obszar do skopiowania do schowka.", "offline", ActionExecuted: "screenshot")
                : new ZasReply(false, $"Nie udało się uruchomić narzędzia zrzutu ekranu: {err}", "offline");
        }

        // 2. PC Stats
        if (ContainsAny(norm, "stan pc", "statystyki pc", "zuzycie cpu", "zuzycie ram", "procesor", "pamiec ram", "dysk", "wydajnosc"))
        {
            var st = await _stats.CaptureAsync(ct);
            var sb = new StringBuilder();
            sb.AppendLine($"**Stan stanowiska: {ctx.StationName}** (`{st.MachineName}`)");
            sb.AppendLine($"• **CPU:** {st.CpuPercent}% ({st.LogicalProcessors} wątków logicznych)");
            sb.AppendLine($"• **RAM:** {st.RamUsedGb:0.0} / {st.RamTotalGb:0.0} GB ({st.RamPercent}%)");
            sb.AppendLine($"• **Dysk systemowy:** {st.DiskFreeGb:0.0} GB wolne z {st.DiskTotalGb:0.0} GB");
            sb.Append($"• **Czas pracy systemu:** {st.UptimeText}");
            return new ZasReply(true, sb.ToString(), "offline");
        }

        // 3. Current / next lesson
        if (ContainsAny(norm, "jaka lekcja", "co teraz mam", "nastepna lekcja", "kiedy dzwonek", "kiedy przerwa", "teraz lekcja"))
        {
            return new ZasReply(true, BuildCurrentLessonReply(ctx), "offline");
        }

        // 4. Full schedule
        if (ContainsAny(norm, "plan lekcji", "moj plan", "plan na dzis", "plan zajec", "rozklad"))
        {
            return new ZasReply(true, BuildTodayScheduleReply(ctx), "offline");
        }

        // 5. Terminarz / sprawdziany
        if (ContainsAny(norm, "terminarz", "sprawdzian", "kartkowk", "zadanie domowe", "egzamin w szkole"))
        {
            return new ZasReply(true, BuildTerminarzReply(ctx), "offline");
        }

        // 6. Time & date
        if (ContainsAny(norm, "ktora godzina", "jaka godzina", "jaka data", "ktory dzisiaj", "dzisiejsza data"))
        {
            var now = DateTime.Now;
            var culture = new CultureInfo("pl-PL");
            return new ZasReply(true, $"Dziś jest **{now.ToString("dddd, d MMMM yyyy", culture)}**, godzina **{now:HH:mm}**.", "offline");
        }

        // 7. INF.03 / INF.04 / School Knowledge Base
        var kb = TryMatchKnowledgeBase(norm);
        if (kb is not null)
        {
            return new ZasReply(true, kb, "offline");
        }

        // 8. Greetings & help
        if (ContainsAny(norm, "czesc", "hej", "siema", "dzien dobry", "witaj", "pomoc", "co potrafisz", "kim jestes"))
        {
            var greeting = string.IsNullOrWhiteSpace(ctx.StudentName) ? "Cześć!" : $"Cześć, **{ctx.StudentName}**!";
            return new ZasReply(
                true,
                $"{greeting} Jestem **ZAS** — asystent ZSA OS w trybie **Offline**.\n\n" +
                "Mogę pomóc Ci bez dostępu do internetu:\n" +
                "• **Plan lekcji i dzwonki** — zapytaj *„Jaka lekcja?”* lub *„Plan lekcji”*\n" +
                "• **Stan komputera** — zapytaj *„Stan PC”* (CPU, RAM, dysk)\n" +
                "• **INF.03 i INF.04** — pytaj o SQL, PHP, HTML/CSS/JS, C#, OOP, sieci, algorytmy\n" +
                "• **Szybkie akcje** — *Otwórz Notatnik* lub *Zrzut ekranu*\n\n" +
                "Jeśli potrzebujesz rozbudowanych wyjaśnień, przełącz tryb w nagłówku na **AI**.",
                "offline");
        }

        // 9. Graceful fallback in Offline mode
        return new ZasReply(
            true,
            $"W trybie **Offline** nie mam gotowej odpowiedzi na pytanie: *„{raw}”*.\n\n" +
            "Spróbuj zapytać o konkretne zagadnienie z **INF.03 / INF.04** (np. *SQL JOIN*, *PHP PDO*, *Flexbox*, *OOP w C#*, *maska podsieci*, *delta*), " +
            "sprawdź **Plan lekcji** / **Stan PC**, albo przełącz w nagłówku na tryb **AI**, aby skorzystać z chmurowego modelu ZSA OS.",
            "offline");
    }

    private static string BuildCurrentLessonReply(ZasContextSnapshot ctx)
    {
        if (!ctx.LibrusConnected || ctx.WeeklySchedule.Count == 0)
        {
            return "**Librus nie jest jeszcze połączony.**\n\n" +
                   "Aby ZAS mógł sprawdzać bieżącą i następną lekcję, otwórz główną aplikację **ZSA OS** i zaloguj się do **Librusa** w zakładce Plan lekcji.";
        }

        var now = DateTime.Now;
        var today = ctx.WeeklySchedule.FirstOrDefault(d => d.DayOfWeek == now.DayOfWeek);
        if (today is null || today.Lessons.Count == 0)
        {
            return $"Dzisiaj (**{now.ToString("dddd", new CultureInfo("pl-PL"))}**) nie masz zaplanowanych lekcji w Librusie ({ctx.ActiveClass}).";
        }

        var ordered = today.Lessons.OrderBy(l => l.LessonNumber).ToList();
        var t = now.TimeOfDay;
        var current = ordered.FirstOrDefault(l =>
            ZasStateReader.TryParseTime(l.StartTime, out var s) &&
            ZasStateReader.TryParseTime(l.EndTime, out var e) &&
            t >= s && t <= e);

        var next = ordered.FirstOrDefault(l =>
            ZasStateReader.TryParseTime(l.StartTime, out var s) && t < s);

        var sb = new StringBuilder();
        sb.AppendLine($"**Status lekcji — {today.DayNamePl}** (godz. {now:HH:mm})");
        if (current is not null)
        {
            var room = string.IsNullOrWhiteSpace(current.Room) ? "" : $", sala **{current.Room}**";
            var sub = current.IsSubstitution ? " [ZASTĘPSTWO]" : "";
            sb.AppendLine($"• **Teraz ({current.LessonNumber}. lekcja):** **{current.Subject}**{sub} ({current.StartTime}–{current.EndTime}{room})");
        }
        else
        {
            sb.AppendLine("• **Teraz:** Przerwa lub czas poza lekcjami.");
        }

        if (next is not null)
        {
            var room = string.IsNullOrWhiteSpace(next.Room) ? "" : $", sala **{next.Room}**";
            sb.Append($"• **Następna ({next.LessonNumber}. lekcja):** **{next.Subject}** o {next.StartTime}{room}");
        }
        else
        {
            sb.Append("• **Następna:** Brak kolejnych lekcji dzisiaj.");
        }

        return sb.ToString();
    }

    private static string BuildTodayScheduleReply(ZasContextSnapshot ctx)
    {
        if (!ctx.LibrusConnected || ctx.WeeklySchedule.Count == 0)
        {
            return "**Brak zsynchronizowanego planu lekcji.**\n\n" +
                   "Połącz konto **Librus** w głównej aplikacji **ZSA OS**, a ZAS automatycznie odczyta Twój plan z `%LOCALAPPDATA%\\ZSA_OS\\state.json`.";
        }

        var now = DateTime.Now;
        var today = ctx.WeeklySchedule.FirstOrDefault(d => d.DayOfWeek == now.DayOfWeek);
        var sb = new StringBuilder();

        if (today is not null && today.Lessons.Count > 0)
        {
            var clsLabel = string.IsNullOrWhiteSpace(ctx.ActiveClass) ? "" : $" ({ctx.ActiveClass})";
            sb.AppendLine($"**Plan lekcji na dziś — {today.DayNamePl}{clsLabel}:**");
            foreach (var l in today.Lessons.OrderBy(x => x.LessonNumber))
            {
                var room = string.IsNullOrWhiteSpace(l.Room) ? "" : $" · s. {l.Room}";
                var tag = l.IsSubstitution ? " [zastępstwo]" : "";
                sb.AppendLine($"{l.LessonNumber}. `{l.StartTime}–{l.EndTime}` **{l.Subject}**{room}{tag}");
            }
            return sb.ToString().TrimEnd();
        }

        sb.AppendLine("**Dzisiaj brak lekcji.** Podsumowanie dni w planie:");
        foreach (var day in ctx.WeeklySchedule.Where(d => d.Lessons.Count > 0))
        {
            sb.AppendLine($"• **{day.DayNamePl}:** {day.Lessons.Count} lekcji ({day.Lessons.First().StartTime}–{day.Lessons.Last().EndTime})");
        }
        return sb.ToString().TrimEnd();
    }

    private static string BuildTerminarzReply(ZasContextSnapshot ctx)
    {
        if (ctx.UpcomingTerminarz.Count == 0)
        {
            return ctx.LibrusConnected
                ? "W terminarzu ZSA OS nie ma obecnie nadchodzących sprawdzianów ani zadań."
                : "Brak wpisów w terminarzu. Połącz Librusa w ZSA OS, aby zsynchronizować sprawdziany.";
        }

        var sb = new StringBuilder();
        sb.AppendLine("**Nadchodzące wydarzenia w Terminarzu:**");
        foreach (var item in ctx.UpcomingTerminarz.Take(6))
        {
            var topic = string.IsNullOrWhiteSpace(item.Topic) ? "" : $" — {item.Topic}";
            sb.AppendLine($"• `{item.DateIso}` **{item.Type}** ({item.Subject}){topic}");
        }
        return sb.ToString().TrimEnd();
    }

    private static string? TryMatchKnowledgeBase(string norm)
    {
        if (ContainsAny(norm, "inf.03", "inf03"))
        {
            return "**Egzamin INF.03 (Tworzenie i administrowanie stronami i aplikacjami internetowymi oraz bazami danych):**\n" +
                   "• **Część pisemna:** 40 pytań zamkniętych (min. 50% = 20 pkt), 60 minut.\n" +
                   "• **Część praktyczna:** 150 minut — zazwyczaj baza MySQL/MariaDB (kwerendy SQL w `kwerendy.txt`), strona HTML5 + CSS3 oraz skrypt PHP (mysqli/PDO) lub JavaScript (DOM).\n" +
                   "• **Najczęstsze błędy:** brak `mysqli_close()`, złe kodowanie UTF-8, niepoprawne ścieżki do obrazów, brak `alt` lub semantycznych znaczników HTML5.";
        }

        if (ContainsAny(norm, "inf.04", "inf04"))
        {
            return "**Egzamin INF.04 (Projektowanie, programowanie i testowanie aplikacji):**\n" +
                   "• **Część pisemna:** 40 pytań zamkniętych (min. 50%), 60 minut.\n" +
                   "• **Część praktyczna:** 180 minut — zazwyczaj 2 aplikacje: konsolowa (algorytm + OOP + testy jednostkowe w C#/C++/Python/Java) oraz desktopowa (WPF/WinForms) lub mobilna (Android/MAUI) / webowa (React/Angular).\n" +
                   "• **Wskazówka:** Zawsze pisz czytelne komentarze dokumentujące klasę, pola i metody oraz pamiętaj o zrzutach ekranu z uruchomienia i testów!";
        }

        if (ContainsAny(norm, "sql", "join", "select", "mysql", "kwerend", "normalizacj", "klucz obcy"))
        {
            return "**SQL / MySQL (INF.03):**\n" +
                   "• `SELECT kolumny FROM tabela WHERE warunek ORDER BY kol ASC/DESC LIMIT 5;`\n" +
                   "• **Złączenia:** `INNER JOIN` (część wspólna), `LEFT JOIN` (wszystko z lewej + dopasowania z prawej).\n" +
                   "• **Agregacja:** `COUNT(*)`, `AVG()`, `SUM()`, `MIN()`, `MAX()` + `GROUP BY` (i `HAVING` do filtrowania grup).\n" +
                   "• **Normalizacja:** 1NF (wartości atomowe), 2NF (brak zależności częściowych od klucza), 3NF (brak zależności przechodnich).";
        }

        if (ContainsAny(norm, "php", "mysqli", "pdo", "sql injection", "formularz"))
        {
            return "**PHP & Bazy danych (INF.03):**\n" +
                   "• Połączenie `mysqli`: `$conn = mysqli_connect('localhost', 'root', '', 'baza');`\n" +
                   "• Zapytanie: `$res = mysqli_query($conn, $sql); while ($row = mysqli_fetch_assoc($res)) { ... }`\n" +
                   "• Zamknięcie: `mysqli_close($conn);`\n" +
                   "• **Ochrona przed SQL Injection:** używaj zapytań przygotowanych (`mysqli_prepare` / `PDO::prepare`) oraz `htmlspecialchars()` przeciwko XSS.";
        }

        if (ContainsAny(norm, "flexbox", "css grid", "css", "html5", "semantyczn"))
        {
            return "**HTML5 & CSS3 (INF.03):**\n" +
                   "• **Semantyka HTML5:** `<header>`, `<nav>`, `<main>`, `<section>`, `<article>`, `<aside>`, `<footer>`.\n" +
                   "• **Flexbox:** `display: flex; justify-content: space-between; align-items: center; gap: 16px;`.\n" +
                   "• **CSS Grid:** `display: grid; grid-template-columns: repeat(3, 1fr); gap: 16px;`.\n" +
                   "• **Box model:** zawsze stosuj `box-sizing: border-box;` żeby `padding` i `border` wliczały się w `width`.";
        }

        if (ContainsAny(norm, "javascript", "dom", "addeventlistener", "async", "fetch"))
        {
            return "**JavaScript & DOM (INF.03):**\n" +
                   "• Pobieranie elementu: `document.getElementById('id')` lub `document.querySelector('.klasa')`.\n" +
                   "• Zdarzenia: `btn.addEventListener('click', () => { ... });`\n" +
                   "• Zmienne: preferuj `const` i `let` zamiast `var`. Porównuj przez `===`.\n" +
                   "• `fetch(url).then(r => r.json())` lub `const data = await (await fetch(url)).json();`.";
        }

        if (ContainsAny(norm, "oop", "obiektow", "polimorfizm", "dziedziczenie", "hermetyzacja", "enkapsulacja", "c#", "wpf", "linq"))
        {
            return "**Programowanie obiektowe (OOP) i C# (INF.04):**\n" +
                   "• **4 filary OOP:** Hermetyzacja (`private`/`protected` + właściwości), Dziedziczenie (`class B : A`), Polimorfizm (`virtual`/`override`, interfejsy), Abstrakcja (`abstract class`, `interface`).\n" +
                   "• **LINQ (C#):** `lista.Where(x => x.Ocena >= 4).OrderByDescending(x => x.Ocena).ToList()`.\n" +
                   "• **WPF:** binding danych (`{Binding Nazwa}`), `INotifyPropertyChanged`, `ObservableCollection<T>`.";
        }

        if (ContainsAny(norm, "sortowanie", "algorytm", "zlozonosc", "rekurencja", "binarne", "euklides", "sito"))
        {
            return "**Algorytmy i złożoność (INF.04):**\n" +
                   "• **Sortowanie bąbelkowe / przez wstawianie / przez wybór:** O(n²).\n" +
                   "• **QuickSort / MergeSort:** średnio O(n log n).\n" +
                   "• **Wyszukiwanie binarne:** O(log n) — wymaga posortowanej tablicy!\n" +
                   "• **NWD (Euklides):** `while (b != 0) { int t = a % b; a = b; b = t; } return a;`.\n" +
                   "• **Sito Eratostenesa:** wyznaczanie liczb pierwszych w przedziale [2..n].";
        }

        if (ContainsAny(norm, "siec", "osi", "tcp", "udp", "maska", "podsieci", "dns", "dhcp", "ip", "port"))
        {
            return "**Sieci komputerowe:**\n" +
                   "• **Model OSI (7 warstw):** Fizyczna → Łącza danych → Sieciowa (IP) → Transportowa (TCP/UDP) → Sesji → Prezentacji → Aplikacji (HTTP/DNS).\n" +
                   "• **TCP vs UDP:** TCP jest połączeniowy i niezawodny (HTTP, SSH), UDP bezpołączeniowy i szybki (DNS, streaming, gry).\n" +
                   "• **Popularne porty:** HTTP `80`, HTTPS `443`, SSH `22`, DNS `53`, MySQL `3306`, RDP `3389`.\n" +
                   "• **Maska `/24` (`255.255.255.0`):** 256 adresów, z czego **254 hosty** (bez adresu sieci i broadcast).";
        }

        if (ContainsAny(norm, "git", "commit", "branch", "merge", "github"))
        {
            return "**Podstawy Git:**\n" +
                   "• `git status` — stan plików\n" +
                   "• `git add .` — dodanie zmian do poczekalni (staging)\n" +
                   "• `git commit -m \"opis\"` — zapisanie migawki\n" +
                   "• `git checkout -b feature` — utworzenie i przełączenie gałęzi\n" +
                   "• `git pull` / `git push` — synchronizacja ze zdalnym repozytorium.";
        }

        if (ContainsAny(norm, "delta", "kwadratow", "pitagoras", "trygonometri", "logarytm"))
        {
            return "**Matematyka — szybka ściąga:**\n" +
                   "• **Równanie kwadratowe** `ax² + bx + c = 0`: `Δ = b² - 4ac`. Dla `Δ > 0`: `x₁,₂ = (-b ± √Δ) / (2a)`.\n" +
                   "• **Jedynka trygonometryczna:** `sin²α + cos²α = 1`, `tg α = sin α / cos α`.\n" +
                   "• **Logarytm:** `log_a(b) = c ⇔ a^c = b` (dla `a > 0, a ≠ 1, b > 0`).";
        }

        if (ContainsAny(norm, "zsa os", "sala 603", "zet", "ztv", "mans"))
        {
            return "**Ekosystem ZSA OS 9.1.0 (AT MANS Łomża):**\n" +
                   "• **ZSA OS** — główna powłoka szkolna (Plan lekcji Librus, Terminarz, ZSA Store, Strażnik).\n" +
                   "• **ZET** — szybkie przesyłanie plików kodem 6-cyfrowym, QR i LAN Turbo Direct.\n" +
                   "• **ZTV** — telewizja szkolna i wiadomości AT MANS Łomża.\n" +
                   "• **ZAS** — ZSA Asystent (tryb Offline + poufne proxy AI bez kluczy API w aplikacji).";
        }

        return null;
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        foreach (var n in needles)
        {
            if (haystack.Contains(n, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static string NormalizePl(string text)
    {
        var lower = text.ToLowerInvariant();
        var sb = new StringBuilder(lower.Length);
        foreach (var ch in lower)
        {
            sb.Append(ch switch
            {
                'ą' => 'a',
                'ć' => 'c',
                'ę' => 'e',
                'ł' => 'l',
                'ń' => 'n',
                'ó' => 'o',
                'ś' => 's',
                'ź' => 'z',
                'ż' => 'z',
                _ => ch
            });
        }
        return sb.ToString();
    }
}
