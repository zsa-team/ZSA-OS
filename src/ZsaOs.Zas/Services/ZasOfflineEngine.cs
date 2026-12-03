using System.Globalization;
using System.Text;

namespace ZsaOs.Zas.Services;

public sealed record ZasReply(
    bool Ok,
    string Reply,
    string Source, // "offline" | "ai" | "system"
    bool NotConfigured = false,
    string? ActionExecuted = null);

public sealed record StudyPrepRequest(
    string Subject,
    string Type,
    string Topic,
    string DateIso,
    string Room,
    string ClassName,
    string RequestedAtUtc);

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

        if (ContainsAny(norm, "zsa os", "sala 603", "zet", "ztv", "zcord", "mans"))
        {
            return "**Ekosystem ZSA OS 9.3.0 (AT MANS Łomża):**\n" +
                   "• **ZSA OS** — główna powłoka szkolna (Plan lekcji Librus, Terminarz, ZSA Store, Strażnik).\n" +
                   "• **ZET** — szybkie przesyłanie plików kodem 6-cyfrowym, QR i LAN Turbo Direct.\n" +
                   "• **ZTV** — telewizja szkolna i wiadomości AT MANS Łomża.\n" +
                   "• **ZAS** — ZSA Asystent (tryb Offline, AI oraz Tryb Nauki z Terminarza).\n" +
                   "• **ZCord** — szkolny komunikator klasowy (pokoje E2EE, Tablica Klasy, Pomodoro).";
        }

        return null;
    }

    public ZasReply BuildStudyPrepReply(
        StudyPrepRequest req,
        ZasContextSnapshot ctx,
        string studyAction,
        int studyRound,
        string? userMessage = null,
        string? aiFailureReason = null)
    {
        var subject = string.IsNullOrWhiteSpace(req.Subject) ? "Przedmiot szkolny" : req.Subject.Trim();
        var type = string.IsNullOrWhiteSpace(req.Type) ? "Sprawdzian" : req.Type.Trim();
        var topic = string.IsNullOrWhiteSpace(req.Topic) ? string.Empty : req.Topic.Trim();
        var className = !string.IsNullOrWhiteSpace(req.ClassName) ? req.ClassName.Trim() : ctx.ActiveClass;
        var dateLabel = FormatStudyDate(req.DateIso);
        var round = Math.Max(1, studyRound);

        var combinedNorm = NormalizePl($"{subject} {topic}");
        var domain = DetectStudyDomain(combinedNorm);
        var guide = GetDomainStudyPack(domain, subject, topic, type);

        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(aiFailureReason))
        {
            sb.AppendLine("*Tryb AI jest chwilowo niedostępny (brak połączenia z serwerem ZSA OS) — uruchomiono lokalny przewodnik **ZAS Offline**, abyś mógł od razu powtórzyć materiał.*");
            sb.AppendLine();
        }

        if (string.Equals(studyAction, "followup", StringComparison.OrdinalIgnoreCase))
        {
            var userNorm = NormalizePl(userMessage ?? string.Empty);
            var matchedKb = TryMatchKnowledgeBase(userNorm);
            if (!string.IsNullOrWhiteSpace(matchedKb))
            {
                sb.AppendLine(matchedKb);
                sb.AppendLine();
                sb.AppendLine($"*Jesteś w trybie nauki ({type}: **{subject}**). Gdy połączenie z AI wróci, ZAS oceni też Twoje pełne odpowiedzi na pytania.*");
                return new ZasReply(true, sb.ToString().TrimEnd(), "offline");
            }

            sb.AppendLine($"### Samosprawdzenie — {subject} ({type})");
            if (!string.IsNullOrWhiteSpace(topic))
            {
                sb.AppendLine($"Zakres: **{topic}**");
                sb.AppendLine();
            }

            sb.AppendLine("W trybie **Offline** nie mam pełnego modelu językowego do automatycznej oceny tekstu otwartego, ale możesz od razu zweryfikować swoją odpowiedź według klucza:");
            sb.AppendLine();
            sb.AppendLine("**Klucz weryfikacji (sprawdź, czy Twoja odpowiedź zawiera):**");
            foreach (var item in guide.SelfCheckRubric)
            {
                sb.AppendLine($"- {item}");
            }

            sb.AppendLine();
            sb.AppendLine("**Najważniejsze elementy do powtórki:**");
            foreach (var item in guide.CheatSheet.Take(3))
            {
                sb.AppendLine($"- {item}");
            }

            sb.AppendLine();
            sb.Append("Kliknij **„Nowa seria pytań”** w pasku powyżej po kolejny zestaw, zapytaj o konkretne hasło z **INF.03 / INF.04** (np. *SQL JOIN*, *PHP PDO*, *OOP*, *maska podsieci*, *delta*), albo spróbuj ponownie w trybie **AI**, gdy serwer będzie dostępny.");
            return new ZasReply(true, sb.ToString().TrimEnd(), "offline");
        }

        if (string.Equals(studyAction, "new_questions", StringComparison.OrdinalIgnoreCase))
        {
            var questionSet = guide.QuestionSets[(round - 1) % guide.QuestionSets.Length];
            sb.AppendLine($"### Nowa seria pytań #{round} — {subject} ({type})");
            if (!string.IsNullOrWhiteSpace(topic))
            {
                sb.AppendLine($"Zakres materiału: **{topic}**");
                sb.AppendLine();
            }

            for (int i = 0; i < questionSet.Length; i++)
            {
                sb.AppendLine($"{i + 1}. {questionSet[i]}");
            }

            sb.AppendLine();
            sb.Append("Zapisz swoje odpowiedzi (np. `1. ... 2. ...`) albo zapytaj o konkretne pojęcie ze ściągawki, żeby je powtórzyć przed oceną.");
            return new ZasReply(true, sb.ToString().TrimEnd(), "offline");
        }

        // Default: initial full structured study prep guide
        var metaParts = new List<string> { $"**{type}**", $"**{subject}**" };
        if (!string.IsNullOrWhiteSpace(className)) metaParts.Add($"klasa **{className}**");
        if (!string.IsNullOrWhiteSpace(dateLabel)) metaParts.Add($"termin: `{dateLabel}`");
        if (!string.IsNullOrWhiteSpace(req.Room)) metaParts.Add($"sala `{req.Room.Trim()}`");

        sb.AppendLine($"### Przewodnik nauki (Tryb Offline): {string.Join(" • ", metaParts)}");
        if (!string.IsNullOrWhiteSpace(topic))
        {
            sb.AppendLine($"Temat / zakres z Terminarza: **{topic}**");
        }
        sb.AppendLine();

        sb.AppendLine("### 1. Ściągawka — najważniejsze pojęcia i zasady");
        foreach (var item in guide.CheatSheet)
        {
            sb.AppendLine($"- {item}");
        }
        sb.AppendLine();

        sb.AppendLine($"### 2. Typowe pułapki i checklista ({BuildTypeAdviceLabel(type)})");
        foreach (var trap in guide.Traps)
        {
            sb.AppendLine($"- {trap}");
        }
        sb.AppendLine($"- **Strategia na {BuildTypeAccusative(type)}:** {BuildTypeStrategyHint(type)}");
        sb.AppendLine();

        var initialQuestions = guide.QuestionSets[(round - 1) % guide.QuestionSets.Length];
        sb.AppendLine("### 3. 5 pytań sprawdzających (od łatwych do trudnych)");
        for (int i = 0; i < initialQuestions.Length; i++)
        {
            sb.AppendLine($"{i + 1}. {initialQuestions[i]}");
        }
        sb.AppendLine();
        sb.Append("Wpisz swoje odpowiedzi na pytania 1–5 poniżej (albo kliknij **„Nowa seria pytań”**, aby wylosować kolejny zestaw). Możesz też pytać bezpośrednio o zagadnienia z **INF.03 / INF.04**!");

        return new ZasReply(true, sb.ToString().TrimEnd(), "offline");
    }

    private sealed record DomainStudyPack(
        string[] CheatSheet,
        string[] Traps,
        string[][] QuestionSets,
        string[] SelfCheckRubric);

    private static string DetectStudyDomain(string norm)
    {
        if (ContainsAny(norm, "sql", "baz", "mysql", "mariadb", "kwerend", "join", "select", "normalizacj", "erd", "klucz obcy", "relacyjn", "sqlite", "postgres", "access"))
            return "sql_db";

        if (ContainsAny(norm, "www", "witryn", "stron", "html", "css", "php", "javascript", "dom", "flexbox", "grid", "mysqli", "pdo", "inf.03", "inf03", "aplikacje internetow", "frontend", "backend", "formularz", "session", "cookie"))
            return "web_inf03";

        if (ContainsAny(norm, "programow", "oop", "obiektow", "c#", "c++", "python", "java", "wpf", "desktop", "mobiln", "android", "maui", "react", "angular", "algorytm", "sortow", "rekurencj", "inf.04", "inf04", "testow", "linq", "polimorfizm", "dziedziczen"))
            return "prog_inf04";

        if (ContainsAny(norm, "siec", "tcp", "udp", "osi", "routing", "vlan", "mask", "podsieci", "dns", "dhcp", "linux", "bash", "windows server", "active directory", "systemy operacyjn", "utk", "sprzet", "urzadzen", "inf.02", "inf02", "administracj", "cisco", "firewall"))
            return "net_sys";

        if (ContainsAny(norm, "matemat", "funkcj", "kwadrat", "delta", "trygonometr", "logarytm", "ciag", "geometri", "prawdopodob", "kombinatoryk", "pochodn", "granic", "wielomian", "rownan", "nierownosc", "procent"))
            return "math";

        if (ContainsAny(norm, "polski", "lektur", "epok", "rozprawk", "romantyzm", "pozytywizm", "mloda polska", "barok", "renesans", "oswiecenie", "sredniowiecze", "antyk", "lalka", "dziady", "pan tadeusz", "zbrodnia", "wesele", "ferdydurke", "dzuma", "makbet"))
            return "polish";

        if (ContainsAny(norm, "angielsk", "english", "present", "past", "future", "passive", "conditionals", "reported speech", "modal", "phrasal", "vocabulary", "grammar"))
            return "english";

        return "general";
    }

    private static DomainStudyPack GetDomainStudyPack(string domain, string subject, string topic, string type)
    {
        var topicRef = string.IsNullOrWhiteSpace(topic) ? subject : topic;

        return domain switch
        {
            "sql_db" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**Struktura SELECT:** `SELECT kolumny FROM tabela WHERE warunek GROUP BY ... HAVING ... ORDER BY ... LIMIT n;`",
                    "**Złączenia (JOIN):** `INNER JOIN` zwraca tylko dopasowane wiersze; `LEFT JOIN` zwraca wszystkie wiersze z lewej tabeli i dopasowania z prawej (albo `NULL`).",
                    "**Agregacja:** `COUNT(*)`, `SUM()`, `AVG()`, `MIN()`, `MAX()` — pamiętaj, że `WHERE` filtruje wiersze przed grupowaniem, a `HAVING` filtruje gotowe grupy.",
                    "**Klucze i integralność:** `PRIMARY KEY` jednoznacznie identyfikuje rekord, `FOREIGN KEY` tworzy relację między tabelami i pilnuje spójności danych.",
                    "**Normalizacja (INF.03):** **1NF** (wartości atomowe), **2NF** (brak zależności częściowych od złożonego klucza), **3NF** (brak zależności przechodnich)."
                },
                Traps: new[]
                {
                    "Mylenie `WHERE` z `HAVING` przy funkcjach agregujących (`COUNT`, `AVG`).",
                    "Brak warunku `WHERE` w `UPDATE` lub `DELETE` (zmiana/usunięcie całej tabeli!).",
                    "Porównywanie z `NULL` przez `= NULL` zamiast poprawnego `IS NULL` / `IS NOT NULL`.",
                    "Zapominanie o średniku `;` na końcu zapytań w pliku `kwerendy.txt` na egzaminie **INF.03**."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        "Czym różni się `PRIMARY KEY` od `FOREIGN KEY` w relacyjnej bazie danych?",
                        "Napisz zapytanie `SELECT`, które pobierze imię, nazwisko i średnią ocen uczniów z tabeli `uczniowie` mających średnią >= 4.5, posortowanych malejąco.",
                        "Wyjaśnij różnicę między `INNER JOIN` a `LEFT JOIN` i podaj przykład, kiedy wynik będzie inny.",
                        "Dlaczego w zapytaniu `SELECT klasa, COUNT(*) FROM uczniowie GROUP BY klasa HAVING COUNT(*) > 20;` używamy `HAVING`, a nie `WHERE`?",
                        $"Zaprojektuj w skrócie 2 powiązane tabele w 3NF dla zagadnienia „{topicRef}” i wskaż klucze główne, klucz obcy oraz typ relacji (1:N czy M:N)."
                    },
                    new[]
                    {
                        "Jakie są 3 pierwsze postacie normalne (1NF, 2NF, 3NF) i po co normalizujemy bazę danych?",
                        "Napisz zapytanie `INSERT INTO` dodające nowy rekord oraz `UPDATE` zmieniające tylko jeden wskazany wiersz.",
                        "Jak w SQL poprawnie znaleźć rekordy, w których kolumna `email` jest pusta (`NULL`), a jak te, które zaczynają się od litery `A`?",
                        "Co robi `GROUP BY` w połączeniu z `AVG()` i `ROUND()`, i jakich kolumn NIE wolno wtedy pominąć w `GROUP BY`?",
                        "Jak ochronić bazę danych przed atakiem **SQL Injection** podczas wykonywania zapytań z aplikacji PHP/C#?"
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Poprawna kolejność klauzul SQL: `SELECT → FROM → JOIN → WHERE → GROUP BY → HAVING → ORDER BY → LIMIT`.",
                    "Precyzyjne rozróżnienie `WHERE` (wiersze) vs `HAVING` (grupy) oraz `IS NULL` zamiast `= NULL`.",
                    "Wskazanie kluczy `PK`/`FK` i konkretny przykład kodu SQL bez błędów składniowych."
                }),

            "web_inf03" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**HTML5 semantyczny:** `<header>`, `<nav>`, `<main>`, `<section>`, `<article>`, `<aside>`, `<footer>`, zawsze z `<meta charset=\"utf-8\">` i atrybutem `alt` na obrazach.",
                    "**CSS3 layout:** `box-sizing: border-box;`, Flexbox (`display: flex; justify-content: ...; align-items: ...;`), Grid (`grid-template-columns`), media queries `@media (max-width: ...)`.",
                    "**PHP + MySQL (INF.03):** `mysqli_connect()`, `mysqli_query()`, pętla `while ($row = mysqli_fetch_assoc($res))`, obowiązkowe `mysqli_close($conn)` na końcu skryptu.",
                    "**Bezpieczeństwo web:** `htmlspecialchars()` przeciwko XSS oraz zapytania przygotowane (`mysqli_prepare` / `PDO::prepare`) przeciwko SQL Injection.",
                    "**JavaScript (DOM):** `document.querySelector()`, `addEventListener('click', ...)`, `const`/`let`, ścisłe porównanie `===`, `textContent` zamiast niebezpiecznego `innerHTML`."
                },
                Traps: new[]
                {
                    "Zapominanie o `mysqli_close($conn)` lub błędna nazwa bazy/tabeli w PHP (częsta utrata punktów w INF.03).",
                    "Mylenie metod formularza `GET` (parametry w URL) i `POST` (ciało żądania, np. hasła i zapis do bazy) oraz brak sprawdzenia `isset($_POST[...])`.",
                    "Brak jednostki w CSS (np. `margin: 16` zamiast `16px`) lub pomylenie selektora klasy `.klasa` z identyfikatorem `#id`.",
                    "W JS: użycie `==` zamiast `===` lub brak `event.preventDefault()` przy walidacji formularza po stronie klienta."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        "Wymień 5 znaczników semantycznych HTML5 i wyjaśnij, dlaczego są lepsze od samych `<div>`.",
                        "Czym różni się `display: flex` od `display: grid` i do czego służy `box-sizing: border-box`?",
                        "Napisz krótki fragment w PHP łączący się z bazą MySQL (`mysqli`), wykonujący zapytanie `SELECT` i zamykający połączenie.",
                        "Czym różni się przesyłanie formularza metodą `GET` od `POST` oraz przed czym chroni `htmlspecialchars()`?",
                        $"Zaprojektuj krok po kroku logikę strony/komponentu dla tematu „{topicRef}” (struktura HTML, styl CSS i obsługa zdarzenia w JS lub PHP)."
                    },
                    new[]
                    {
                        "Jaką rolę pełnią selektory CSS: `#menu`, `.karta`, `nav > a` i `input:focus`?",
                        "Czym różni się `let` od `const` w JavaScript i kiedy warto użyć `addEventListener` zamiast `onclick` w HTML?",
                        "Jak w PHP bezpiecznie odebrać dane z formularza `POST` i wstawić je do bazy bez podatności na SQL Injection?",
                        "Czym różni się sesja (`$_SESSION`) od ciasteczka (`$_COOKIE`) pod względem miejsca przechowywania i bezpieczeństwa?",
                        "Na czym polega responsywność (RWD) i jak napisać zapytanie `@media`, które zmienia układ z 3 kolumn na 1 kolumnę na telefonie?"
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Sprawdź poprawność składni HTML/CSS/PHP/JS (domknięte znaczniki, średniki, nazwy funkcji `mysqli_*`).",
                    "Zweryfikuj kwestie bezpieczeństwa (`POST` dla zmian, `prepare` przeciwko SQLi, `htmlspecialchars` / `textContent` przeciwko XSS).",
                    "Upewnij się, że potrafisz podać krótki, działający przykład kodu do każdego punktu."
                }),

            "prog_inf04" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**4 filary OOP (INF.04):** Hermetyzacja (`private`/`protected` + właściwości/gettery), Dziedziczenie (`class B : A`), Polimorfizm (`virtual`/`override`, interfejsy), Abstrakcja (`abstract`, `interface`).",
                    "**Klasy i obiekty:** konstruktor inicjalizuje stan obiektu, pola prywatne chronią dane przed niepoprawną modyfikacją, metody określają zachowanie.",
                    "**Złożoność algorytmów:** wyszukiwanie liniowe `O(n)`, wyszukiwanie binarne `O(log n)` (wymaga posortowanej tablicy!), sortowanie bąbelkowe/wstawianie/wybór `O(n²)`, MergeSort/QuickSort `O(n log n)`.",
                    "**Klasyczne algorytmy INF.04:** NWD Euklidesa, Sito Eratostenesa, przeszukiwanie z wartownikiem, szyfr Cezara, rekurencja z wyraźnym warunkiem stopu.",
                    "**Testowanie i dokumentacja:** testy jednostkowe (Arrange–Act–Assert), przypadki brzegowe (0, pusta lista, wartości ujemne) i komentarze opisujące metodę, parametry oraz wartość zwracaną."
                },
                Traps: new[]
                {
                    "Brak warunku stopu w funkcji rekurencyjnej (prowadzi do `StackOverflowException`).",
                    "Błąd przekroczenia zakresu tablicy (`off-by-one`: `i <= n` zamiast `i < n`).",
                    "Mylenie klasy abstrakcyjnej z interfejsem oraz wystawianie pól jako `public` zamiast hermetyzacji.",
                    "Pomijanie przypadków brzegowych przy testowaniu algorytmu (np. pusta tablica, 1 element, duplikaty)."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        "Wymień 4 filary programowania obiektowego (OOP) i opisz krótko jeden z nich na przykładzie.",
                        "Czym różni się klasa od obiektu oraz po co stosujemy modyfikator dostępu `private`?",
                        "Jak działa wyszukiwanie binarne, jaką ma złożoność obliczeniową i jaki warunek musi spełniać tablica wejściowa?",
                        "Wyjaśnij różnicę między metodą `virtual`/`override` a przeciążaniem metod (overloading) i podaj przykład zastosowania.",
                        $"Zaprojektuj klasę oraz krótki algorytm (lub test jednostkowy AAA) pasujący do tematu „{topicRef}”, uwzględniając co najmniej 2 przypadki brzegowe."
                    },
                    new[]
                    {
                        "Czym różni się klasa abstrakcyjna (`abstract class`) od interfejsu (`interface`)?",
                        "Porównaj sortowanie bąbelkowe z MergeSort/QuickSort pod względem złożoności czasowej w przypadku średnim i pesymistycznym.",
                        "Napisz pseudokod lub kod algorytmu Euklidesa (NWD) albo Sita Eratostenesa i wskaż jego warunek zakończenia.",
                        "Co oznacza zasada **Arrange – Act – Assert** w testach jednostkowych i jakie 3 testy napisałbyś dla funkcji walidującej hasło?",
                        "Wyjaśnij różnicę między przekazywaniem argumentu przez wartość a przez referencję (typ wartościowy vs referencyjny w C#/Java/C++)."
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Czy definicje OOP są precyzyjne i poparte przykładem (modyfikatory dostępu, dziedziczenie, nadpisywanie metod)?",
                    "Czy złożoność obliczeniowa (`O(...)`) i warunki brzegowe (pusta tablica, indeksy `0..n-1`) zostały poprawnie sprawdzone?",
                    "Czy kod/pseudokod jest czytelny i nie zawiera nieskończonych pętli ani błędów zakresu?"
                }),

            "net_sys" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**Model OSI (7 warstw):** 1. Fizyczna → 2. Łącza danych (MAC/Switch) → 3. Sieciowa (IP/Router) → 4. Transportowa (TCP/UDP) → 5. Sesji → 6. Prezentacji → 7. Aplikacji (HTTP/DNS/SSH).",
                    "**TCP vs UDP:** TCP jest połączeniowy, gwarantuje kolejność i retransmisję (HTTP, HTTPS, SSH); UDP jest bezpołączeniowy i szybki (DNS, DHCP, gry, streaming).",
                    "**Adresacja IPv4 i podsieci:** liczba hostów w podsieci = `2^(32 - maska) - 2` (odejmujemy adres sieci i broadcast). Dla `/24` (`255.255.255.0`) to 254 hosty.",
                    "**Kluczowe porty:** HTTP `80`, HTTPS `443`, SSH `22`, FTP `21`, DNS `53`, DHCP `67/68`, MySQL `3306`, RDP `3389`.",
                    "**Diagnostyka i systemy:** `ipconfig /all` (`ip a`), `ping`, `tracert` (`traceroute`), `nslookup`, `netstat -ano`, uprawnienia NTFS / `chmod` w Linux."
                },
                Traps: new[]
                {
                    "Zapominanie o odjęciu 2 adresów (sieci i rozgłoszeniowego broadcast) przy liczeniu liczby hostów w podsieci.",
                    "Mylenie warstwy 2 (Switch, adres MAC) z warstwą 3 (Router, adres IP).",
                    "Mylenie roli serwera **DHCP** (przydziela IP/maskę/bramę/DNS) z **DNS** (tłumaczy nazwy domenowe na IP).",
                    "Błędy w przeliczaniu masek CIDR (`/25` = `.128`, `/26` = `.192`, `/27` = `.224`, `/28` = `.240`)."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        "Wymień warstwy modelu ISO/OSI od najniższej do najwyższej i wskaż, w której działa Switch, a w której Router.",
                        "Czym różni się protokół TCP od UDP? Podaj po 2 przykłady usług korzystających z każdego z nich.",
                        "Dla sieci `192.168.10.0/26` wyznacz maskę dziesiętną, adres sieci, adres broadcast oraz maksymalną liczbę hostów.",
                        "Wyjaśnij, jak działają usługi DNS i DHCP, kiedy komputer łączy się z siecią szkolną i otwiera stronę WWW.",
                        $"Podaj plan diagnostyki problemu sieciowego/systemowego w temacie „{topicRef}” — jakich poleceń użyjesz w pierwszej kolejności i co sprawdzisz?"
                    },
                    new[]
                    {
                        "Podaj numery domyślnych portów dla usług: HTTP, HTTPS, SSH, DNS oraz RDP.",
                        "Czym różni się adres IP publiczny od prywatnego (podaj zakresy adresów prywatnych RFC 1918) i do czego służy NAT?",
                        "Jak podzielić sieć `10.0.0.0/24` na 4 równe podsieci? Podaj nową maskę CIDR i zakres pierwszej podsieci.",
                        "Czym różni się polecenie `ping` od `tracert`/`traceroute` oraz co oznacza odpowiedź `TTL`?",
                        "Wyjaśnij różnicę między VLAN a fizycznym rozdzieleniem sieci oraz podaj praktyczną zaletę stosowania VLAN w pracowni."
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Sprawdź obliczenia binarne/CIDR (`2^h - 2`, pierwszy i ostatni użyteczny host).",
                    "Zweryfikuj poprawność warstw OSI, numerów portów oraz nazw poleceń diagnostycznych.",
                    "Upewnij się, że nie mylisz ról urządzeń (Switch L2 vs Router L3) i protokołów (DNS vs DHCP, TCP vs UDP)."
                }),

            "math" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**Funkcja kwadratowa** `f(x) = ax² + bx + c`: `Δ = b² - 4ac`; dla `Δ > 0`: `x₁,₂ = (-b ± √Δ) / (2a)`; wierzchołek `p = -b / (2a)`, `q = -Δ / (4a)`.",
                    "**Wzory skróconego mnożenia:** `(a ± b)² = a² ± 2ab + b²`, `a² - b² = (a - b)(a + b)`.",
                    "**Trygonometria:** `sin²α + cos²α = 1`, `tg α = sin α / cos α`, wartości dla `30°, 45°, 60°`.",
                    "**Logarytmy i potęgi:** `log_a(b) = c ⇔ a^c = b` (założenia: `a > 0, a ≠ 1, b > 0`); `log(xy) = log x + log y`.",
                    "**Ciągi:** arytmetyczny `a_n = a_1 + (n-1)r`, geometryczny `a_n = a_1 · q^(n-1)`."
                },
                Traps: new[]
                {
                    "Brak wyznaczenia **dziedziny** przed rozwiązaniem równania/nierówności (mianownik `≠ 0`, pod pierwiastkiem `≥ 0`, liczba logarytmowana `> 0`)!",
                    "Błąd znaku przy opuszczaniu nawiasu z minusem lub przy mnożeniu nierówności przez liczbę ujemną (trzeba zmienić zwrot znaku!).",
                    "Pomijanie wartości bezwzględnej: `√(x²) = |x|`, a nie samo `x`.",
                    "Brak sprawdzenia, czy otrzymane rozwiązanie należy do dziedziny i odpowiada na pytanie z treści zadania."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        $"Jakie podstawowe wzory i założenia dziedziny obowiązują w temacie „{topicRef}”?",
                        "Rozwiąż równanie kwadratowe `2x² - 5x - 3 = 0` i zapisz postać iloczynową tej funkcji.",
                        "Wyznacz dziedzinę wyrażenia `f(x) = √(x - 2) / (x² - 9)` i zapisz wynik jako sumę przedziałów.",
                        "Oblicz wartość wyrażenia `log₂(32) - log₂(4) + 3^0` i uzasadnij każdy krok z definicji logarytmu.",
                        "Wykaż, że dla dowolnych liczb rzeczywistych `a, b` zachodzi nierówność `a² + b² ≥ 2ab` i podaj, kiedy zachodzi równość."
                    },
                    new[]
                    {
                        "Kiedy równanie kwadratowe ma dokładnie jedno rozwiązanie, a kiedy nie ma rozwiązań rzeczywistych?",
                        "W ciągu arytmetycznym `a₁ = 3` oraz `a₅ = 15`. Wyznacz różnicę `r` i sumę pierwszych 10 wyrazów `S₁₀`.",
                        "Dla kąta ostrego `α` wiemy, że `sin α = 3/5`. Oblicz `cos α` oraz `tg α`.",
                        "Rozwiąż nierówność `-3(x - 2) ≤ 2x + 1` i zaznacz/zapisz zbiór rozwiązań w postaci przedziału.",
                        $"Ułóż własny krótki przykład zadania egzaminacyjnego z działu „{topicRef}”, wypisz dane, szukane, dziedzinę i pełny tok obliczeń."
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Czy na początku każdego zadania zapisałeś **dziedzinę** i sprawdziłeś, czy wynik do niej należy?",
                    "Czy sprawdziłeś znaki przy przenoszeniu wyrazów i mnożeniu nierówności przez liczby ujemne?",
                    "Czy końcowa odpowiedź ma właściwą jednostkę/przedział i została sprawdzona przez podstawienie?"
                }),

            "polish" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**Struktura analizy / rozprawki:** teza (jasne stanowisko), 2–3 argumenty poparte konkretnymi przykładami z lektur i kontekstem epoki, logiczne podsumowanie.",
                    "**Kluczowe elementy tekstu:** autor, tytuł, epoka, gatunek literacki, problematyka, bohaterowie i ich postawy, środki stylistyczne (metafora, symbol, ironia, hiperbola).",
                    "**Kontekst epoki:** zawsze łącz temat z realiami historyczno-filozoficznymi (np. romantyczny indywidualizm, pozytywistyczna praca u podstaw, katastrofizm XX w.).",
                    "**Poprawność językowa:** unikaj potocznego stylu, dbaj o spójność akapitów i poprawne cytowanie/odwoływanie się do faktów z lektury."
                },
                Traps: new[]
                {
                    "Streszczanie fabuły zamiast argumentowania i odpowiadania bezpośrednio na pytanie z polecenia!",
                    "Błędy rzeczowe (mylenie imion bohaterów, tytułów lub epok literackich).",
                    "Brak jasnej tezy na początku lub wniosek sprzeczny z postawioną tezą.",
                    "Błędy interpunkcyjne przed spójnikami (`że`, `który`, `ponieważ`, `aby`) i brak podziału na akapity."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        $"Podaj ramy czasowe, główne hasła i najważniejsze cechy epoki/zagadnienia związanego z tematem „{topicRef}”.",
                        "Wymień 2 najważniejszych bohaterów lub utworów z tego działu i określ ich główny problem/konflikt.",
                        "Wskaż 2 środki stylistyczne (lub zabiegi kompozycyjne) charakterystyczne dla omawianego tekstu i wyjaśnij ich funkcję.",
                        $"Sformułuj jasną tezę oraz 2 argumenty (nie streszczenie!) do tematu powiązanego z „{topicRef}”.",
                        "Podaj wybrany kontekst (historyczny, filozoficzny lub literacki z innej epoki), który wzbogaciłby Twoją wypowiedź na sprawdzianie."
                    },
                    new[]
                    {
                        "Jaki gatunek literacki reprezentuje omawiany utwór i po jakich 3 cechach można go rozpoznać?",
                        "Jak zmienia się postawa głównego bohatera w trakcie utworu i jakie wydarzenie stanowi punkt zwrotny?",
                        "Wyjaśnij znaczenie wybranego motywu/symbolu z omawianego materiału.",
                        "Porównaj stanowiska dwóch bohaterów lub dwóch tekstów kultury podejmujących podobny problem.",
                        "Napisz krótkie 4-zdaniowe zakończenie podsumowujące najważniejsze wnioski z tego działu bez powtarzania słowo w słowo wstępu."
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Czy odpowiedź bezpośrednio odpowiada na pytanie (argument + przykład), a nie jest tylko streszczeniem?",
                    "Czy tytuły, autorzy, bohaterowie i pojęcia teoretycznoliterackie są bezbłędne?",
                    "Czy wypowiedź ma klarowny układ, kontekst i poprawną polszczyznę?"
                }),

            "english" => new DomainStudyPack(
                CheatSheet: new[]
                {
                    "**Czasy (klucz do wyboru):** Present Simple (rutyna/fakty), Present Continuous (teraz/plany), Past Simple (zakończona przeszłość + określony czas), Present Perfect (skutek teraz / doświadczenia, `since`/`for`), Future (`will` vs `going to`).",
                    "**Strona bierna (Passive Voice):** `be` (w odpowiednim czasie) + **III forma czasownika (Past Participle)**, np. *The app was built in 2026*.",
                    "**Okresy warunkowe:** 0 (`If + Present, Present`), I (`If + Present, will + inf`), II (`If + Past Simple, would + inf`), III (`If + Past Perfect, would have + V3`).",
                    "**Słownictwo i kolokacje:** ucz się całych zwrotów (*make a decision*, *do homework*, *take part in*), nie pojedynczych słówek."
                },
                Traps: new[]
                {
                    "Brak końcówki `-s` w 3. osobie l.poj. Present Simple (`he goes`, `she works`) oraz błędne `didn't went` zamiast `didn't go`!",
                    "Użycie `will` zaraz po `if` w I okresie warunkowym (poprawnie: `If it rains, we will stay`).",
                    "Mylenie czasowników nieregularnych (II forma Past Simple vs III forma Past Participle).",
                    "Dosłowne tłumaczenie z polskiego („kalka językowa”) zamiast naturalnych kolokacji angielskich."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        $"Wypisz 6 kluczowych słówek lub zwrotów po angielsku (z polskim tłumaczeniem) dla tematu „{topicRef}”.",
                        "Wyjaśnij różnicę między Past Simple a Present Perfect i ułóż po jednym poprawnym zdaniu z każdym z nich.",
                        "Przekształć zdanie na stronę bierną (Passive Voice): *„Students write code in the computer lab every week.”*",
                        "Uzupełnij i przetłumacz zdania w I i II okresie warunkowym: *„If I ____ (have) more time, I ____ (learn) another language.”*",
                        $"Napisz krótką wypowiedź (4–5 zdań po angielsku) dotyczącą tematu „{topicRef}”, używając co najmniej dwóch łączników (*however*, *moreover*, *although*, *therefore*)."
                    },
                    new[]
                    {
                        "Podaj 3 formy (V1–V2–V3) czasowników nieregularnych: *write, build, choose, teach, understand*.",
                        "Kiedy używamy `mustn't`, a kiedy `don't have to`? Podaj po jednym przykładzie.",
                        "Przekształć na mowę zależną (Reported Speech): *She said: „I am preparing for the test tomorrow.”*",
                        "Wybierz poprawne słowo i wyjaśnij dlaczego: *make/do a mistake*, *make/do research*, *borrow/lend money from a friend*.",
                        "Przetłumacz 3 trudniejsze zdania z polskiego na angielski związane z Twoim tematem z Terminarza i sprawdź szyk zdania (SVO)."
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Sprawdź poprawność czasu gramatycznego, operatorów (`do/does/did/have`) i form nieregularnych (V2/V3).",
                    "Zweryfikuj szyk zdania (Podmiot → Orzeczenie → Dopełnienie) oraz przedimki (`a/an/the`).",
                    "Upewnij się, że nie ma kalek językowych z polskiego."
                }),

            _ => new DomainStudyPack(
                CheatSheet: new[]
                {
                    $"**Rdzeń tematu ({subject}):** wypisz na kartce 5 najważniejszych definicji, pojęć lub wzorów z działu **„{topicRef}”** i spróbuj wytłumaczyć każde własnymi słowami.",
                    "**Przyczyny → Skutki / Zasada działania:** zamiast uczyć się regułek na pamięć, połącz każde pojęcie z konkretnym przykładem zastosowania.",
                    "**Powiązania z poprzednimi lekcjami:** sprawdź notatki z ostatnich 2–3 lekcji w zeszycie oraz zadania rozwiązywane przy tablicy — to z nich najczęściej powstają zadania na ocenę.",
                    "**Metoda aktywnego przypominania (Active Recall):** zamknij zeszyt i spróbuj z pamięci odtworzyć kluczowe punkty, potem uzupełnij braki innym kolorem."
                },
                Traps: new[]
                {
                    "Bierne czytanie notatek bez rozwiązywania zadań na kartce (daje złudzenie, że „już wszystko umiem”).",
                    "Pomijanie dokładnych definicji, jednostek, wyjątków i warunków brzegowych.",
                    "Zbyt pobieżne przeczytanie polecenia (np. *wymień* vs *wyjaśnij i uzasadnij*)."
                },
                QuestionSets: new[]
                {
                    new[]
                    {
                        $"Zdefiniuj własnymi słowami 3 najważniejsze pojęcia z tematu „{topicRef}” ({subject}).",
                        $"Podaj po jednym konkretnym przykładzie z praktyki dla dwóch kluczowych zagadnień z działu „{topicRef}”.",
                        $"Jakie dwa pojęcia z tematu „{topicRef}” są do siebie podobne i łatwo je pomylić? Wypisz różnice między nimi.",
                        $"Wyjaśnij krok po kroku typowe zadanie, proces lub problem z zakresu „{topicRef}” — tak, jakbyś tłumaczył go koledze z ławki.",
                        $"Gdybyś był nauczycielem przedmiotu {subject}, jakie jedno trudne pytanie „na szóstkę” zadałbyś z tematu „{topicRef}”? Napisz je i sformułuj wzorową odpowiedź."
                    },
                    new[]
                    {
                        $"Jakie najważniejsze zasady, wzory lub wyjątki obowiązują w temacie „{topicRef}”?",
                        $"Która część materiału z „{topicRef}” sprawia Ci teraz największą trudność? Rozpisz ją w 3 prostych punktach.",
                        $"Porównaj dwa główne elementy / zjawiska omawiane w ramach „{topicRef}” (cechy wspólne i różnice).",
                        $"Rozwiąż lub opisz praktyczny przypadek zastosowania wiedzy z „{topicRef}” w zadaniu szkolnym lub egzaminacyjnym.",
                        $"Podsumuj cały zakres „{topicRef}” w maksymalnie 5 zdaniach — bez zaglądania do zeszytu."
                    }
                },
                SelfCheckRubric: new[]
                {
                    "Czy używasz poprawnej terminologii przedmiotowej zamiast ogólników?",
                    "Czy każdą ważną tezę/definicję potrafisz poprzeć konkretnym przykładem?",
                    "Czy sprawdziłeś notatki z lekcji pod kątem wyjątków i poleceń podkreślanych przez nauczyciela?"
                })
        };
    }

    private static string FormatStudyDate(string? dateIso)
    {
        if (string.IsNullOrWhiteSpace(dateIso))
        {
            return string.Empty;
        }

        if (DateTime.TryParseExact(
            dateIso.Trim(),
            new[] { "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.fffZ" },
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var dt))
        {
            return dt.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        }

        return dateIso.Trim();
    }

    private static string BuildTypeAdviceLabel(string type)
    {
        var norm = NormalizePl(type);
        if (norm.Contains("kartkowk")) return "kartkówka";
        if (norm.Contains("sprawdzian") || norm.Contains("praca klasowa")) return "sprawdzian";
        if (norm.Contains("zadanie")) return "zadanie";
        if (norm.Contains("odpowiedz")) return "odpowiedź ustna";
        return type.ToLowerInvariant();
    }

    private static string BuildTypeAccusative(string type)
    {
        var norm = NormalizePl(type);
        if (norm.Contains("kartkowk")) return "kartkówkę";
        if (norm.Contains("sprawdzian")) return "sprawdzian";
        if (norm.Contains("praca klasowa")) return "pracę klasową";
        if (norm.Contains("zadanie")) return "zadanie";
        if (norm.Contains("odpowiedz")) return "odpowiedź ustną";
        return "ocenę";
    }

    private static string BuildTypeStrategyHint(string type)
    {
        var norm = NormalizePl(type);
        if (norm.Contains("kartkowk"))
            return "Kartkówka trwa krótko (10–15 min) i obejmuje ostatnie 1–3 lekcje — skup się na konkretach, definicjach i krótkich przykładach bez lania wody.";
        if (norm.Contains("sprawdzian") || norm.Contains("praca klasowa"))
            return "Sprawdzian przekrojowy wymaga łączenia wątków z całego działu — najpierw rozwiąż pewne zadania za łatwe punkty, potem wróć do najtrudniejszych.";
        if (norm.Contains("zadanie"))
            return "Przeczytaj uważnie wszystkie podpunkty polecenia, sprawdź format oddania (plik/kod/zeszyt) i przetestuj wynik przed wysłaniem.";
        if (norm.Contains("odpowiedz"))
            return "Powiedz kluczowe definicje na głos w 2–3 zdaniach i przygotuj po jednym przykładzie — to daje pewność siebie przy tablicy.";
        return "Zacznij od najpewniejszych definicji i przećwicz 5 pytań kontrolnych poniżej bez podglądania notatek.";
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
