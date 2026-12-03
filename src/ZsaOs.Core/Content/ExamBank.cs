using System.Globalization;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Content;

public static class ExamBank
{
    private static readonly List<ExamQuestion> AllQuestions = BuildQuestions();

    public static IReadOnlyList<ExamQuestion> GetAllQuestions() => AllQuestions;

    public static IReadOnlyList<string> GetSubjects() =>
        AllQuestions.Select(q => q.Subject).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static IReadOnlyList<ExamQuestion> GetBySubject(string subject) =>
        AllQuestions.Where(q => string.Equals(q.Subject, subject, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>
    /// Selects a random set of unique exam questions.
    /// When forcedSubject is null, there is a 50% chance to select INF.03 and 50% chance to pick another subject.
    /// </summary>
    public static (string Subject, List<ExamQuestion> Questions) GetRandomExam(int count, string? forcedSubject = null, Random? rng = null)
    {
        rng ??= Random.Shared;
        count = Math.Clamp(count, 1, 20);

        string chosenSubject;
        if (!string.IsNullOrWhiteSpace(forcedSubject))
        {
            var direct = GetBySubject(forcedSubject);
            if (direct.Count > 0)
            {
                chosenSubject = direct[0].Subject;
            }
            else
            {
                var mapped = SchoolScheduleData.MapLessonSubjectToExamSubject(forcedSubject);
                var mappedPool = GetBySubject(mapped);
                chosenSubject = mappedPool.Count > 0 ? mappedPool[0].Subject : "INF.03";
            }
        }
        else
        {
            var others = GetSubjects().Where(s => !string.Equals(s, "INF.03", StringComparison.OrdinalIgnoreCase)).ToList();
            chosenSubject = rng.NextDouble() < 0.5 || others.Count == 0
                ? "INF.03"
                : others[rng.Next(others.Count)];
        }

        var pool = GetBySubject(chosenSubject).OrderBy(_ => rng.Next()).Take(count).ToList();
        return (chosenSubject, pool);
    }

    /// <summary>
    /// Selects a smart periodic exam for the 5-minute quiz timer.
    /// Prioritizes upcoming non-done Sprawdzian/Kartkówka within 7 days (65% probability),
    /// otherwise picks a random subject from the user's connected schedule or all ExamBank subjects.
    /// </summary>
    public static (string Subject, List<ExamQuestion> Questions, string ReasonBanner, TerminarzItem? MatchedTerminarz) GetSmartPeriodicExam(
        int count,
        IReadOnlyList<TerminarzItem>? terminarz,
        IReadOnlyList<ScheduleDayDto>? weeklySchedule,
        DateTime today,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        count = Math.Clamp(count, 1, 20);
        var todayDate = today.Date;

        if (terminarz is { Count: > 0 })
        {
            var upcoming = terminarz
                .Where(t => !t.IsDone &&
                            (string.Equals(t.Type, "Sprawdzian", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(t.Type, "Kartkówka", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(t.Type, "Kartkowka", StringComparison.OrdinalIgnoreCase)))
                .Select(t =>
                {
                    bool parsed = DateTime.TryParseExact(
                        t.DateIso,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var date) || DateTime.TryParse(t.DateIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
                    int days = parsed ? (date.Date - todayDate).Days : -1;
                    return (Item: t, Parsed: parsed, Days: days);
                })
                .Where(x => x.Parsed && x.Days >= 0 && x.Days <= 7)
                .OrderBy(x => x.Days)
                .ToList();

            if (upcoming.Count > 0 && rng.NextDouble() < 0.65)
            {
                var chosen = upcoming[0];
                var mappedSubject = SchoolScheduleData.MapLessonSubjectToExamSubject(chosen.Item.Subject);
                var pool = GetBySubject(mappedSubject).OrderBy(_ => rng.Next()).Take(count).ToList();
                if (pool.Count == 0)
                {
                    mappedSubject = "INF.03";
                    pool = GetBySubject(mappedSubject).OrderBy(_ => rng.Next()).Take(count).ToList();
                }

                string daysLabel = chosen.Days switch
                {
                    0 => "DZIŚ!",
                    1 => "jutro",
                    _ => $"za {chosen.Days} dni"
                };

                string banner = $"PRZYGOTOWANIE DO SPRAWDZIANU: {chosen.Item.Subject} ({daysLabel})";
                return (mappedSubject, pool, banner, chosen.Item);
            }
        }

        List<string> candidateSubjects;
        if (weeklySchedule is { Count: > 0 })
        {
            candidateSubjects = weeklySchedule
                .SelectMany(d => d.Lessons)
                .Select(l => SchoolScheduleData.MapLessonSubjectToExamSubject(l.Subject))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(s => GetBySubject(s).Count > 0)
                .ToList();
        }
        else
        {
            candidateSubjects = new List<string>();
        }

        if (candidateSubjects.Count == 0)
        {
            candidateSubjects = GetSubjects().ToList();
        }

        var selectedSubject = candidateSubjects[rng.Next(candidateSubjects.Count)];
        var questions = GetBySubject(selectedSubject).OrderBy(_ => rng.Next()).Take(count).ToList();
        var fallbackBanner = $"LOSOWY TEST CO 5 MIN • PRZEDMIOT: {selectedSubject}";
        return (selectedSubject, questions, fallbackBanner, null);
    }

    /// <summary>
    /// Builds a troll/security exam supporting up to 30 unique questions.
    /// Samples from the chosen subject first and cleanly pads with shuffled related/other questions if needed.
    /// Tags each question with the requested difficulty level: podstawowy | rozszerzony | koszmar.
    /// </summary>
    public static (string Subject, string DifficultyLevel, List<ExamQuestion> Questions) GetExamForTroll(
        int count,
        string? subject,
        string? level = "rozszerzony",
        Random? rng = null)
    {
        rng ??= Random.Shared;
        count = Math.Clamp(count, 1, 30);

        var normalizedLevel = (level ?? "rozszerzony").Trim().ToLowerInvariant() switch
        {
            "podstawowy" => "podstawowy",
            "koszmar" => "koszmar",
            _ => "rozszerzony"
        };

        string chosenSubject;
        if (!string.IsNullOrWhiteSpace(subject))
        {
            var direct = GetBySubject(subject.Trim());
            if (direct.Count > 0)
            {
                chosenSubject = direct[0].Subject;
            }
            else
            {
                var mapped = SchoolScheduleData.MapLessonSubjectToExamSubject(subject);
                var mappedPool = GetBySubject(mapped);
                chosenSubject = mappedPool.Count > 0 ? mappedPool[0].Subject : "INF.03";
            }
        }
        else
        {
            var subjects = GetSubjects();
            chosenSubject = subjects.Count > 0 ? subjects[rng.Next(subjects.Count)] : "INF.03";
        }

        var primary = GetBySubject(chosenSubject)
            .OrderBy(_ => rng.Next())
            .Take(count)
            .ToList();

        var selectedIds = new HashSet<string>(primary.Select(q => q.Id), StringComparer.OrdinalIgnoreCase);

        if (primary.Count < count)
        {
            int needed = count - primary.Count;
            // Prioritize related IT/technical questions first, then all remaining subjects
            var related = AllQuestions
                .Where(q => !selectedIds.Contains(q.Id) &&
                            (string.Equals(q.Subject, "INF.04", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(q.Subject, "INF.03", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(_ => rng.Next())
                .Take(needed)
                .ToList();

            foreach (var q in related)
            {
                primary.Add(q);
                selectedIds.Add(q.Id);
            }

            if (primary.Count < count)
            {
                int stillNeeded = count - primary.Count;
                var others = AllQuestions
                    .Where(q => !selectedIds.Contains(q.Id))
                    .OrderBy(_ => rng.Next())
                    .Take(stillNeeded)
                    .ToList();
                primary.AddRange(others);
            }
        }

        var tagged = primary.Select(q => new ExamQuestion
        {
            Id = q.Id,
            Subject = q.Subject,
            Text = q.Text,
            Options = q.Options.ToArray(),
            CorrectIndex = q.CorrectIndex,
            DifficultyLevel = normalizedLevel
        }).ToList();

        return (chosenSubject, normalizedLevel, tagged);
    }

    private static ExamQuestion Q(string id, string subject, string text, string a, string b, string c, string d, int correct) =>
        new()
        {
            Id = id,
            Subject = subject,
            Text = text,
            Options = new[] { a, b, c, d },
            CorrectIndex = correct
        };

    private static List<ExamQuestion> BuildQuestions()
    {
        var list = new List<ExamQuestion>(260)
        {
            // ===================== INF.03 (65 pytań CKE) =====================
            Q("inf03_01", "INF.03", "Który znacznik HTML5 służy do zdefiniowania głównej nawigacji na stronie internetowej?", "<nav>", "<header>", "<section>", "<aside>", 0),
            Q("inf03_02", "INF.03", "Jaki atrybut znacznika <img> w HTML5 jest wymagany ze względów dostępności WCAG i opisuje obraz, gdy ten się nie załaduje?", "title", "alt", "srcset", "caption", 1),
            Q("inf03_03", "INF.03", "Który selektor CSS wybierze wyłącznie elementy <p> będące bezpośrednimi dziećmi elementu <div>?", "div p", "div + p", "div > p", "div ~ p", 2),
            Q("inf03_04", "INF.03", "W języku SQL, które polecenie służy do usunięcia wszystkich wierszy spełniających warunek z tabeli bez usuwania jej struktury?", "DROP TABLE", "DELETE FROM", "ALTER TABLE", "REMOVE ROW", 1),
            Q("inf03_05", "INF.03", "Która funkcja PHP służy do nawiązania połączenia z bazą danych MySQL w rozszerzeniu mysqli (styl proceduralny)?", "mysql_open()", "mysqli_connect()", "pdo_connect()", "db_mysql_init()", 1),
            Q("inf03_06", "INF.03", "Co oznacza kod odpowiedzi HTTP 404?", "Brak autoryzacji", "Wewnętrzny błąd serwera", "Nie znaleziono zasobu", "Przekierowanie stałe", 2),
            Q("inf03_07", "INF.03", "Który typ wejścia HTML5 (<input type=\"...\">) wyświetla w przeglądarce kontrolkę wyboru koloru?", "palette", "rgb", "color", "picker", 2),
            Q("inf03_08", "INF.03", "W CSS3 właściwość `justify-content: space-between;` w kontenerze Flexbox:", "Wyśrodkowuje elementy w pionie", "Rozmieszcza elementy równomiernie z pierwszym przy początku i ostatnim przy końcu osi głównej", "Zmienia kierunek osi na kolumnowy", "Zawija elementy do nowego wiersza", 1),
            Q("inf03_09", "INF.03", "Jaki wynik zwróci w JavaScript wyrażenie `typeof null`?", "\"null\"", "\"undefined\"", "\"object\"", "\"boolean\"", 2),
            Q("inf03_10", "INF.03", "W SQL klauzula `GROUP BY` jest najczęściej używana w połączeniu z:", "Funkcjami agregującymi (COUNT, SUM, AVG)", "Poleceniem CREATE DATABASE", "Kluczami obcymi", "Indeksami pełnotekstowymi", 0),
            Q("inf03_11", "INF.03", "Który operator w JavaScript sprawdza równość wartości ORAZ typu danych bez niejawnej konwersji?", "==", "=", "===", "!=", 2),
            Q("inf03_12", "INF.03", "W PHP tablica superglobalna przechowująca dane przesłane formularzem metodą POST to:", "$_GET", "$_POST", "$_FORM", "$POST_DATA", 1),
            Q("inf03_13", "INF.03", "Który format grafiki rastrowej obsługuje pełny kanał alfa (przezroczystość) i kompresję bezstratną?", "JPEG", "PNG", "BMP 24-bit", "ICO 1-bit", 1),
            Q("inf03_14", "INF.03", "Co oznacza skrót DOM w kontekście przeglądarek internetowych?", "Data Object Manager", "Document Object Model", "Dynamic Output Module", "Direct Order Markup", 1),
            Q("inf03_15", "INF.03", "Która metoda JavaScript pobiera pierwszy element w dokumencie pasujący do podanego selektora CSS?", "document.getElementByCss()", "document.querySelector()", "document.findElement()", "document.selectOne()", 1),
            Q("inf03_16", "INF.03", "W języku SQL klauzula `HAVING` służy do:", "Sortowania wyników zapytania", "Filtrowania grup utworzonych przez GROUP BY", "Łączenia dwóch tabel", "Ograniczania liczby kolumn", 1),
            Q("inf03_17", "INF.03", "Który zapis w CSS ustawia margines górny i dolny na 10px, a lewy i prawy na 20px?", "margin: 20px 10px;", "margin: 10px 20px;", "margin: 10px 20px 20px 10px;", "padding: 10px 20px;", 1),
            Q("inf03_18", "INF.03", "Jaki jest domyślny port protokołu HTTPS?", "21", "80", "443", "3306", 2),
            Q("inf03_19", "INF.03", "Które polecenie SQL tworzy nową kolumnę w istniejącej tabeli?", "UPDATE TABLE ... ADD", "ALTER TABLE ... ADD", "INSERT COLUMN ...", "MODIFY TABLE ... NEW", 1),
            Q("inf03_20", "INF.03", "W HTML5, który atrybut znacznika <form> określa adres skryptu, do którego zostaną wysłane dane?", "method", "target", "action", "enctype", 2),
            Q("inf03_21", "INF.03", "Który model barw jest standardowo wykorzystywany do wyświetlania grafiki na monitorach komputerowych?", "CMYK", "RGB", "Pantone", "RYB", 1),
            Q("inf03_22", "INF.03", "W PHP funkcja `mysqli_fetch_assoc($result)` zwraca kolejny wiersz wyniku zapytania jako:", "Tablicę indeksowaną wyłącznie liczbami", "Tablicę asocjacyjną (kluczami są nazwy kolumn)", "Pojedynczy ciąg znaków CSV", "Obiekt JSON", 1),
            Q("inf03_23", "INF.03", "Który znacznik HTML tworzy komórkę nagłówkową w tabeli?", "<td>", "<tr>", "<th>", "<thead>", 2),
            Q("inf03_24", "INF.03", "W CSS właściwość `box-sizing: border-box;` powoduje, że:", "Element staje się niewidoczny", "Width i height obejmują treść, padding oraz border", "Marginesy zewnętrzne nie są dodawane", "Ramka rysowana jest zawsze na zewnątrz okna", 1),
            Q("inf03_25", "INF.03", "Które z poniższych jest poprawną deklaracją typu dokumentu HTML5?", "<!DOCTYPE HTML PUBLIC>", "<!DOCTYPE html>", "<doctype html5>", "<?xml version=\"html5\"?>", 1),
            Q("inf03_26", "INF.03", "Co robi polecenie SQL `SELECT DISTINCT miasto FROM klienci;`?", "Usuwa duplikaty z tabeli klienci", "Zwraca listę unikalnych nazw miast bez powtórzeń", "Sortuje miasta alfabetycznie", "Zlicza liczbę wszystkich klientów", 1),
            Q("inf03_27", "INF.03", "W JavaScript metoda `Array.prototype.push()`:", "Usuwa ostatni element tablicy", "Dodaje element na końcu tablicy i zwraca nową długość", "Odwraca kolejność elementów", "Sortuje tablicę rosnąco", 1),
            Q("inf03_28", "INF.03", "Jaki typ grafiki charakteryzuje się możliwością dowolnego skalowania bez utraty jakości obrazu?", "Grafika rastrowa", "Grafika wektorowa (np. SVG)", "Grafika bitmapowa (BMP)", "Grafika indeksowana (GIF)", 1),
            Q("inf03_29", "INF.03", "Która funkcja PHP służy do bezpiecznego hashowania hasła użytkownika przed zapisem w bazie danych?", "md5()", "sha1()", "password_hash()", "base64_encode()", 2),
            Q("inf03_30", "INF.03", "W relacyjnej bazie danych klucz obcy (FOREIGN KEY) służy do:", "Przyspieszania zapytań tekstowych", "Zapewnienia integralności referencyjnej między tabelami", "Szyfrowania wierszy tabeli", "Automatycznego tworzenia kopii zapasowej", 1),
            Q("inf03_31", "INF.03", "Która metoda obiektu `Event` w JavaScript blokuje domyślną akcję przeglądarki (np. wysłanie formularza)?", "event.stopBubble()", "event.preventDefault()", "event.cancelAction()", "event.block()", 1),
            Q("inf03_32", "INF.03", "W CSS jednostka `rem` oznacza rozmiar względem:", "Szerokości okna przeglądarki", "Rozmiaru czcionki elementu nadrzędnego", "Rozmiaru czcionki elementu głównego (<html>)", "Rozdzielczości DPI monitora", 2),
            Q("inf03_33", "INF.03", "Który kod statusu HTTP oznacza pomyślne utworzenie nowego zasobu (np. po żądaniu POST)?", "200 OK", "201 Created", "204 No Content", "302 Found", 1),
            Q("inf03_34", "INF.03", "W MySQL typ danych `VARCHAR(50)` przechowuje:", "Stałą liczbę 50 bajtów niezależnie od tekstu", "Ciąg znaków o zmiennej długości do 50 znaków", "Liczbę całkowitą 50-bitową", "Datę i czas z dokładnością do 50 ms", 1),
            Q("inf03_35", "INF.03", "Który znacznik HTML5 służy do osadzenia treści niezależnej, np. wpisu na blogu lub artykułu prasowego?", "<article>", "<aside>", "<span>", "<figure>", 0),
            Q("inf03_36", "INF.03", "Co w PHP oznacza operator `.` (kropka) między dwoma ciągami znaków?", "Wywołanie metody obiektu", "Konkatenację (łączenie) ciągów znaków", "Dostęp do klucza tablicy", "Porównanie długości tekstów", 1),
            Q("inf03_37", "INF.03", "W SQL złączenie `LEFT JOIN` zwraca:", "Tylko pasujące wiersze z obu tabel", "Wszystkie wiersze z lewej tabeli oraz pasujące z prawej (lub NULL)", "Iloczyn kartezjański obu tabel", "Wyłącznie wiersze bez dopasowania", 1),
            Q("inf03_38", "INF.03", "Który atrybut HTML w znaczniku <a href=\"...\"> powoduje otwarcie linku w nowej karcie przeglądarki?", "target=\"_newtab\"", "target=\"_blank\"", "open=\"tab\"", "rel=\"blank\"", 1),
            Q("inf03_39", "INF.03", "W JavaScript słowo kluczowe `const` deklaruje zmienną, której:", "Wartości obiektu nie można modyfikować w żadnym polu", "Referencji nie można ponownie przypisać, o zasięgu blokowym", "Zasięg jest zawsze globalny", "Nie trzeba inicjalizować przy deklaracji", 1),
            Q("inf03_40", "INF.03", "Które polecenie SQL nadaje uprawnienia użytkownikowi bazy danych?", "ALLOW", "PERMIT", "GRANT", "AUTHORIZE", 2),
            Q("inf03_41", "INF.03", "W CSS właściwość `z-index` działa wyłącznie na elementach, które mają ustawione `position` inne niż:", "relative", "absolute", "fixed", "static", 3),
            Q("inf03_42", "INF.03", "Co robi funkcja PHP `session_start()`?", "Kończy połączenie z bazą danych", "Rozpoczyna nową sesję lub wznawia istniejącą na podstawie identyfikatora sesji", "Usuwa wszystkie ciasteczka przeglądarki", "Przekierowuje użytkownika na stronę główną", 1),
            Q("inf03_43", "INF.03", "Który znacznik HTML służy do podpięcia zewnętrznego arkusza stylów CSS w sekcji <head>?", "<style src=\"style.css\">", "<css href=\"style.css\">", "<link rel=\"stylesheet\" href=\"style.css\">", "<import url=\"style.css\">", 2),
            Q("inf03_44", "INF.03", "W SQL operator `LIKE 'K%'` dopasuje wszystkie wartości tekstowe, które:", "Kończą się literą K", "Zaczynają się literą K", "Zawierają dokładnie dwie litery", "Nie zawierają litery K", 1),
            Q("inf03_45", "INF.03", "Która funkcja w JavaScript konwertuje łańcuch JSON na obiekt JavaScript?", "JSON.stringify()", "JSON.parse()", "JSON.decode()", "JSON.toObject()", 1),
            Q("inf03_46", "INF.03", "W MySQL atrybut kolumny `AUTO_INCREMENT` sprawia, że:", "Kolumna automatycznie szyfruje dane", "Dla każdego nowego wiersza generowana jest kolejna unikalna liczba całkowita", "Kolumna przyjmuje wyłącznie wartości tekstowe", "Tabela automatycznie usuwa stare rekordy", 1),
            Q("inf03_47", "INF.03", "Jaki jest domyślny port serwera bazy danych MySQL / MariaDB?", "8080", "5432", "3306", "1433", 2),
            Q("inf03_48", "INF.03", "W CSS media query `@media (max-width: 768px)` stosuje zawarte reguły, gdy:", "Szerokość okna jest większa niż 768px", "Szerokość okna jest mniejsza lub równa 768px", "Wysokość ekranu wynosi dokładnie 768px", "Urządzenie znajduje się w trybie wydruku", 1),
            Q("inf03_49", "INF.03", "Która funkcja PHP chroni przed atakiem XSS poprzez zamianę znaków specjalnych HTML (np. `<` na `&lt;`)?", "strip_slashes()", "htmlspecialchars()", "mysqli_close()", "trim()", 1),
            Q("inf03_50", "INF.03", "W JavaScript pętla `for...of` służy do iterowania po:", "Kluczach (nazwach właściwości) zwykłego obiektu", "Wartościach obiektów iterowalnych (np. tablic, stringów)", "Wyłącznie liczbach parzystych", "Wyłącznie elementach formularza", 1),
            Q("inf03_51", "INF.03", "Które polecenie SQL ogranicza wynik zapytania w MySQL do pierwszych 10 wierszy?", "TOP 10", "LIMIT 10", "FIRST 10", "ROWNUM <= 10", 1),
            Q("inf03_52", "INF.03", "Co oznacza akronim WCAG w tworzeniu stron internetowych?", "Web Color Alignment Guide", "Web Content Accessibility Guidelines", "World Code Architecture Group", "Wide Canvas Animation Graphics", 1),
            Q("inf03_53", "INF.03", "W HTML5 atrybut `required` w polu `<input>` powoduje:", "Ukrycie pola przed użytkownikiem", "Wymuszenie wypełnienia pola przed wysłaniem formularza przez przeglądarkę", "Automatyczne fokusowanie pola", "Zablokowanie edycji pola", 1),
            Q("inf03_54", "INF.03", "Która metoda HTTP powinna być używana do pobierania danych bez modyfikowania stanu serwera?", "POST", "DELETE", "GET", "PATCH", 2),
            Q("inf03_55", "INF.03", "W PHP funkcja `isset($x)` zwraca `true`, gdy zmienna `$x`:", "Jest zadeklarowana i ma wartość różną od NULL", "Ma wartość równą wyłącznie 0", "Jest pustym łańcuchem znaków \"\" i ma wartość NULL", "Została usunięta przez unset()", 0),
            Q("inf03_56", "INF.03", "Który zapis koloru w CSS reprezentuje czysty kolor biały?", "#000000", "#FFFFFF", "rgb(0, 0, 0)", "#0F0F0F", 1),
            Q("inf03_57", "INF.03", "W SQL funkcja `AVG(cena)` oblicza:", "Najwyższą cenę w tabeli", "Sumę wszystkich cen", "Średnią arytmetyczną wartości w kolumnie cena", "Liczbę wierszy z ceną większą od zera", 2),
            Q("inf03_58", "INF.03", "Jak nazywa się atak polegający na wstrzyknięciu złośliwego kodu SQL przez niefiltrowane dane z formularza?", "Cross-Site Scripting (XSS)", "SQL Injection", "DDoS", "Phishing", 1),
            Q("inf03_59", "INF.03", "W CSS Grid właściwość `grid-template-columns: repeat(3, 1fr);` tworzy:", "3 wiersze o wysokości 1px", "3 kolumny o równej szerokości", "1 kolumnę powtórzoną 3 razy z marginesem", "Układ elastyczny bez kolumn", 1),
            Q("inf03_60", "INF.03", "Który obiekt w JavaScript służy do wykonywania asynchronicznych zapytań HTTP w nowoczesnym kodzie?", "fetch()", "window.alert()", "Math.random()", "console.dir()", 0),
            Q("inf03_61", "INF.03", "W PHP plik dołączany przez `require_once` w przypadku braku pliku:", "Wyświetla jedynie ostrzeżenie (Warning) i kontynuuje skrypt", "Zgłasza błąd krytyczny (Fatal Error) i zatrzymuje wykonanie skryptu", "Automatycznie tworzy pusty plik", "Ignoruje brak pliku bez komunikatu", 1),
            Q("inf03_62", "INF.03", "Który parametr w CSS `border-radius: 50%;` na kwadratowym elemencie daje efekt:", "Trójkąta", "Koła", "Rombu", "Ośmiokąta", 1),
            Q("inf03_63", "INF.03", "W relacyjnych bazach danych 1. postać normalna (1NF) wymaga, aby:", "Każda komórka tabeli zawierała wyłącznie wartości atomowe (niepodzielne)", "Tabela nie posiadała klucza głównego", "Wszystkie kolumny miały typ VARCHAR", "Tabela miała maksymalnie 3 kolumny", 0),
            Q("inf03_64", "INF.03", "Który znacznik HTML służy do powiązania etykiety tekstowej z polem formularza (za pomocą atrybutu `for`)?", "<caption for=\"...\">", "<label for=\"...\">", "<legend for=\"...\">", "<hint for=\"...\">", 1),
            Q("inf03_65", "INF.03", "Co w JavaScript zwraca metoda `document.getElementById('box')`, jeśli element o id `box` nie istnieje?", "false", "0", "null", "Pustą tablicę []", 2),

            // ===================== INF.04 (25 pytań CKE: C#/C++/Python/OOP/Algorytmy/Mobile/Desktop) =====================
            Q("inf04_01", "INF.04", "Który filar programowania obiektowego (OOP) pozwala ukryć wewnętrzne pola klasy i udostępnić je wyłącznie przez metody lub właściwości?", "Polimorfizm", "Hermetyzacja (enkapsulacja)", "Dziedziczenie wielokrotne", "Przeciążanie operatorów", 1),
            Q("inf04_02", "INF.04", "W języku C#, jakie słowo kluczowe w klasie pochodnej pozwala nadpisać metodę oznaczoną w klasie bazowej jako `virtual`?", "new", "override", "abstract", "sealed", 1),
            Q("inf04_03", "INF.04", "Jaka jest pesymistyczna złożoność czasowa wyszukiwania binarnego w posortowanej tablicy o rozmiarze n?", "O(n)", "O(n²)", "O(log n)", "O(1)", 2),
            Q("inf04_04", "INF.04", "W języku C++, do czego służy destruktor klasy (`~NazwaKlasy()`)?", "Do kopiowania pól obiektu", "Do zwalniania zasobów (np. pamięci dynamicznej) podczas niszczenia obiektu", "Do konwersji typu na string", "Do deklaracji zmiennej statycznej", 1),
            Q("inf04_05", "INF.04", "Która struktura danych działa zgodnie z zasadą LIFO (Last In, First Out)?", "Kolejka (Queue)", "Stos (Stack)", "Lista dwukierunkowa", "Tablica mieszająca", 1),
            Q("inf04_06", "INF.04", "W Pythonie, jaki typ kolekcji jest niemutowalny (nie można zmieniać jego elementów po utworzeniu)?", "list", "dict", "tuple", "set", 2),
            Q("inf04_07", "INF.04", "Co w zasadach SOLID oznacza litera „S” (Single Responsibility Principle)?", "Klasa powinna mieć dokładnie jeden powód do zmiany (jedną odpowiedzialność)", "Program musi działać w jednym wątku", "Wszystkie metody powinny być statyczne", "Kod musi mieścić się w jednym pliku", 0),
            Q("inf04_08", "INF.04", "W aplikacjach WPF / .NET MAUI wzorzec architektoniczny oddzielający widok (XAML) od logiki prezentacji za pomocą wiązań danych (Binding) to:", "Singleton", "MVVM (Model-View-ViewModel)", "Factory Method", "Decorator", 1),
            Q("inf04_09", "INF.04", "Jaka jest średnia złożoność czasowa algorytmu sortowania szybkiego (QuickSort) oraz sortowania przez scalanie (MergeSort)?", "O(n)", "O(n log n)", "O(n²)", "O(2^n)", 1),
            Q("inf04_10", "INF.04", "W języku C#, do czego służy konstrukcja `async` / `await`?", "Do asynchronicznego wykonywania operacji bez blokowania wątku interfejsu użytkownika", "Do przyspieszenia pętli `for` o 100%", "Do automatycznego szyfrowania połączenia", "Do wymuszenia wywołania Garbage Collectora", 0),
            Q("inf04_11", "INF.04", "W C++, czym różni się wskaźnik (`int* p`) od referencji (`int& r`)?", "Wskaźnik może mieć wartość `nullptr` i można zmienić jego cel, referencja musi być zainicjalizowana obiektem", "Referencja zajmuje zawsze 64 bajty", "Wskaźnik nie działa dla typów prostych", "Nie ma żadnej różnicy", 0),
            Q("inf04_12", "INF.04", "W systemie Android (Kotlin / Java), który plik konfiguruje uprawnienia aplikacji, aktywności oraz nazwę pakietu?", "build.html", "AndroidManifest.xml", "AppConfig.ini", "package.lock", 1),
            Q("inf04_13", "INF.04", "Co w języku C# robi blok `using (var stream = ...)` na obiekcie implementującym `IDisposable`?", "Automatycznie wywołuje `Dispose()` przy wyjściu z bloku (nawet po wyjątku)", "Włącza tryb wielowątkowy", "Importuje przestrzeń nazw z NuGet", "Tworzy kopię głęboką obiektu", 0),
            Q("inf04_14", "INF.04", "Która struktura danych realizuje zasadę FIFO (First In, First Out)?", "Stos (Stack)", "Kolejka (Queue)", "Drzewo BST", "Kopiec (Heap)", 1),
            Q("inf04_15", "INF.04", "Co oznacza w OOP pojęcie „klasa abstrakcyjna”?", "Klasę, z której nie można utworzyć bezpośredniej instancji — służy jako baza dla klas pochodnych", "Klasę bez żadnych metod", "Klasę dostępną tylko w Pythonie", "Klasę, której nie wolno dziedziczyć", 0),
            Q("inf04_16", "INF.04", "W Pythonie wyrażenie `[x * 2 for x in range(5) if x % 2 == 0]` zwraca:", "[0, 4, 8]", "[2, 4, 6, 8]", "[0, 2, 4]", "[1, 3, 5]", 0),
            Q("inf04_17", "INF.04", "W WPF (XAML), który kontener układa elementy potomne jeden za drugim w pionie lub poziomie?", "Canvas", "StackPanel", "Border", "Viewbox", 1),
            Q("inf04_18", "INF.04", "Jak nazywa się błąd polegający na nieskończonym wywoływaniu funkcji przez samą siebie bez warunku stopu w rekurencji?", "NullReferenceException", "StackOverflowException (przepełnienie stosu)", "DivisionByZeroException", "OutOfDiskException", 1),
            Q("inf04_19", "INF.04", "Który algorytm sortowania ma zawsze złożoność pesymistyczną O(n²) i polega na wielokrotnym zamienianiu sąsiednich elementów?", "Sortowanie bąbelkowe (Bubble Sort)", "Sortowanie przez scalanie (Merge Sort)", "Sortowanie przez kopcowanie (Heap Sort)", "Sortowanie pozycyjne (Radix Sort)", 0),
            Q("inf04_20", "INF.04", "W C# technologia LINQ (Language Integrated Query) służy do:", "Deklaratywnego filtrowania, projekcji i grupowania danych w kolekcjach (np. `Where`, `Select`, `OrderBy`)", "Kompilowania aplikacji do asemblera ARM", "Zarządzania pamięcią karty graficznej", "Konfiguracji zapory Windows Defender", 0),
            Q("inf04_21", "INF.04", "W programowaniu mobilnym (Android / iOS / MAUI), która metoda cyklu życia ekranu odpowiada za bezpieczne zwolnienie zasobów, gdy aplikacja schodzi do tła?", "OnCreate / Initialize", "OnPause / OnSleep", "OnClick", "OnBuild", 1),
            Q("inf04_22", "INF.04", "Jakie jest podstawowe zadanie testów jednostkowych (unit tests, np. xUnit / NUnit / pytest)?", "Ręczne klikanie aplikacji przez użytkownika końcowego", "Automatyczna weryfikacja poprawności izolowanych jednostek kodu (metod i klas)", "Kompresja plików wykonywalnych EXE", "Projektowanie makiet UI w Figmie", 1),
            Q("inf04_23", "INF.04", "W języku C++, operator `new` przydziela pamięć na stercie (heap). Jakim operatorem należy ją zwolnić dla pojedynczego obiektu?", "free()", "delete", "dispose()", "remove()", 1),
            Q("inf04_24", "INF.04", "Co oznacza w C# modyfikator dostępu `protected`?", "Składnik dostępny z dowolnego projektu", "Składnik dostępny wewnątrz klasy oraz w klasach po niej dziedziczących", "Składnik dostępny wyłącznie w metodzie Main", "Składnik niezmienny w czasie działania programu", 1),
            Q("inf04_25", "INF.04", "Który wzorzec projektowy gwarantuje istnienie dokładnie jednej instancji klasy w całej aplikacji oraz globalny punkt dostępu do niej?", "Observer", "Singleton", "Strategy", "Adapter", 1),

            // ===================== MATEMATYKA (20 pytań) =====================
            Q("mat_01", "Matematyka", "Ile wynosi wyróżnik (delta) równania kwadratowego x² - 5x + 6 = 0?", "1", "25", "-1", "49", 0),
            Q("mat_02", "Matematyka", "Wartość wyrażenia log₂(32) jest równa:", "4", "5", "6", "16", 1),
            Q("mat_03", "Matematyka", "W trójkącie prostokątnym przyprostokątne mają długości 6 i 8. Ile wynosi długość przeciwprostokątnej?", "9", "10", "12", "14", 1),
            Q("mat_04", "Matematyka", "Ile wynosi pochodna funkcji f(x) = 3x² + 2x - 7?", "6x + 2", "3x + 2", "6x - 7", "x³ + x²", 0),
            Q("mat_05", "Matematyka", "Suma kątów wewnętrznych w dowolnym pięciokącie wypukłym wynosi:", "360°", "450°", "540°", "720°", 2),
            Q("mat_06", "Matematyka", "Jeśli ciąg arytmetyczny ma a₁ = 4 i różnicę r = 3, to ile wynosi a₅?", "13", "16", "19", "12", 1),
            Q("mat_07", "Matematyka", "Ile wynosi wartość sin(30°)?", "1/2", "√2/2", "√3/2", "1", 0),
            Q("mat_08", "Matematyka", "Liczba 2⁻¹⁰ w zapisie ułamkowym wynosi:", "1/512", "1/1024", "-1024", "1/100", 1),
            Q("mat_09", "Matematyka", "Na ile sposobów można ustawić 4 różne książki w rzędzie na półce?", "12", "16", "24", "4", 2),
            Q("mat_10", "Matematyka", "Dziedziną funkcji f(x) = 1 / (x - 4) jest zbiór:", "R \\ {0}", "R \\ {4}", "R \\ {-4}", "(4, +∞)", 1),
            Q("mat_11", "Matematyka", "Ile wynosi pole koła o promieniu r = 5?", "10π", "25π", "50π", "5π", 1),
            Q("mat_12", "Matematyka", "Wartość wyrażenia (a + b)² jest równa:", "a² + b²", "a² + 2ab + b²", "a² - 2ab + b²", "2a + 2b", 1),
            Q("mat_13", "Matematyka", "Ile wynosi NWD (największy wspólny dzielnik) liczb 36 i 48?", "6", "8", "12", "18", 2),
            Q("mat_14", "Matematyka", "W rzucie klasyczną sześcienną kostką prawdopodobieństwo wyrzucenia liczby podzielnej przez 3 wynosi:", "1/6", "1/3", "1/2", "2/3", 1),
            Q("mat_15", "Matematyka", "Która liczba w systemie dwójkowym (binarnym) odpowiada liczbie dziesiętnej 13?", "1011", "1101", "1110", "1001", 1),
            Q("mat_16", "Matematyka", "Proste y = 2x + 1 oraz y = 2x - 5 są względem siebie:", "Prostopadłe", "Równoległe", "Pokrywające się", "Przecinają się w punkcie (0, 2)", 1),
            Q("mat_17", "Matematyka", "Ile wynosi √(144) + ∛(27)?", "15", "18", "21", "13", 0),
            Q("mat_18", "Matematyka", "Liczba szesnastkowa 0xFF w systemie dziesiętnym wynosi:", "128", "255", "256", "512", 1),
            Q("mat_19", "Matematyka", "Jeśli cena produktu 200 zł wzrosła o 15%, to nowa cena wynosi:", "215 zł", "225 zł", "230 zł", "240 zł", 2),
            Q("mat_20", "Matematyka", "Ile wynosi objętość sześcianu o krawędzi długości 4 cm?", "16 cm³", "48 cm³", "64 cm³", "96 cm³", 2),

            // ===================== JĘZYK POLSKI (20 pytań) =====================
            Q("pol_01", "Język polski", "Kto jest autorem powieści „Lalka”?", "Henryk Sienkiewicz", "Bolesław Prus", "Stefan Żeromski", "Eliza Orzeszkowa", 1),
            Q("pol_02", "Język polski", "Jak nazywa się środek stylistyczny polegający na nadaniu rzeczom nieożywionym cech ludzkich?", "Epitet", "Personifikacja (uosobienie)", "Onomatopeja", "Anafora", 1),
            Q("pol_03", "Język polski", "W której epoce literackiej powstał „Pan Tadeusz” Adama Mickiewicza?", "Oświecenie", "Romantyzm", "Pozytywizm", "Młoda Polska", 1),
            Q("pol_04", "Język polski", "Która forma zapisu jest poprawna ortograficznie?", "Wogóle", "W ogóle", "Wógóle", "W ogule", 1),
            Q("pol_05", "Język polski", "Kim jest główny bohater dramatu „Wesele” Stanisława Wyspiańskiego, który rozmawia ze Stańczykiem?", "Poeta", "Dziennikarz", "Gospodarz", "Pan Młody", 1),
            Q("pol_06", "Język polski", "Który utwór Jana Kochanowskiego opłakuje śmierć jego córki Urszulki?", "Fraszki", "Pieśni", "Treny", "Odprawa posłów greckich", 2),
            Q("pol_07", "Język polski", "Co oznacza związek frazeologiczny „syzyfowa praca”?", "Praca bardzo dobrze płatna", "Praca ciężka, żmudna i nieprzynosząca efektów", "Praca wykonana w zespole", "Praca twórcza artysty", 1),
            Q("pol_08", "Język polski", "Która forma dopełniacza liczby mnogiej słowa „pomarańcza” jest wzorcowa?", "Tych pomarańcz", "Tych pomarańczy", "Tych pomarańczów", "Tych pomarańczek", 1),
            Q("pol_09", "Język polski", "Jak nazywa się główny bohater „Zbrodni i kary” Fiodora Dostojewskiego?", "Rodion Raskolnikow", "Stanisław Wokulski", "Cezary Baryka", "Tomasz Judym", 0),
            Q("pol_10", "Język polski", "Która część mowy w języku polskim jest nieodmienna?", "Rzeczownik", "Przymiotnik", "Przysłówek", "Czasownik", 2),
            Q("pol_11", "Język polski", "W którym roku miała miejsce premiera „Dziadów” cz. III (wydanie drezdeńskie)?", "1795", "1832", "1863", "1901", 1),
            Q("pol_12", "Język polski", "Które zdanie zawiera poprawną formę słowa „wziąć”?", "Muszę to wziąść ze sobą.", "Muszę to wziąć ze sobą.", "Muszę to wziąźć ze sobą.", "Muszę to wźiąć ze sobą.", 1),
            Q("pol_13", "Język polski", "Czym jest oksymoron?", "Powtórzeniem tego samego słowa na początku wersów", "Zestawieniem wyrazów o sprzecznych znaczeniach (np. żywy trup)", "Wyolbrzymieniem cechy zjawiska", "Pytaniem nieoczekującym odpowiedzi", 1),
            Q("pol_14", "Język polski", "Kto jest autorem opowiadań obozowych „Proszę państwa do gazu”?", "Tadeusz Borowski", "Gustaw Herling-Grudziński", "Hanna Krall", "Zofia Nałkowska", 0),
            Q("pol_15", "Język polski", "Który rodzaj literacki charakteryzuje się podziałem na akty i sceny oraz obecnością didaskaliów?", "Epika", "Liryka", "Dramat", "Publicystyka", 2),
            Q("pol_16", "Język polski", "Który zapis jest poprawny?", "Na pewno", "Napewno", "Na-pewno", "Napevno", 0),
            Q("pol_17", "Język polski", "Jak nazywa się epoka przypadająca w Polsce na lata ok. 1890–1918?", "Barok", "Młoda Polska", "Dwudziestolecie międzywojenne", "Renesans", 1),
            Q("pol_18", "Język polski", "Kto napisał powieść „Ferdydurke”?", "Bruno Schulz", "Witold Gombrowicz", "Stanisław Ignacy Witkiewicz", "Jarosław Iwaszkiewicz", 1),
            Q("pol_19", "Język polski", "Co oznacza wyrażenie „pięta Achillesa”?", "Niezwykła siła fizyczna", "Słaby, wrażliwy punkt człowieka lub systemu", "Szybkie bieganie", "Zdrada przyjaciela", 1),
            Q("pol_20", "Język polski", "Która forma jest poprawna?", "Poszłem do szkoły.", "Poszedłem do szkoły.", "Poszłam (forma męska).", "Szłem do szkoły.", 1),

            // ===================== JĘZYK ANGIELSKI (20 pytań) =====================
            Q("ang_01", "Język angielski", "Co w dokumentacji technicznej oznacza termin „deprecated”?", "Najnowsza, zalecana funkcja", "Funkcja przestarzała, odradzana do użycia w nowym kodzie", "Błąd krytyczny kompilatora", "Kod zaszyfrowany", 1),
            Q("ang_02", "Język angielski", "Jak po angielsku nazywa się „przepustowość łącza”?", "Latency", "Bandwidth", "Firewall", "Payload", 1),
            Q("ang_03", "Język angielski", "Co oznacza skrót „CRUD” w aplikacjach bazodanowych?", "Copy, Run, Update, Debug", "Create, Read, Update, Delete", "Compile, Render, Upload, Deploy", "Connect, Reset, Undo, Drop", 1),
            Q("ang_04", "Język angielski", "Termin „latency” w sieciach komputerowych oznacza:", "Opóźnienie transmisji danych", "Rozmiar dysku twardego", "Liczbę rdzeni procesora", "Poziom jasności ekranu", 0),
            Q("ang_05", "Język angielski", "Co oznacza czasownik „to deploy” w inżynierii oprogramowania?", "Usunąć repozytorium", "Wdrożyć aplikację na serwer / środowisko produkcyjne", "Zainstalować sterownik drukarki", "Sformatować dysk", 1),
            Q("ang_06", "Język angielski", "Jak po angielsku określamy „kopię zapasową”?", "Rollback", "Backup", "Fallback", "Payback", 1),
            Q("ang_07", "Język angielski", "Co oznacza skrót „UI” w projektowaniu aplikacji?", "Universal Internet", "User Interface", "Unified Index", "Upload Integration", 1),
            Q("ang_08", "Język angielski", "W systemach kontroli wersji (Git) „merge conflict” to:", "Brak dostępu do internetu", "Konflikt podczas scalania gałęzi modyfikujących ten sam fragment kodu", "Błąd logowania do GitHuba", "Usunięcie historii commitów", 1),
            Q("ang_09", "Język angielski", "Co w języku angielskim IT oznacza „troubleshooting”?", "Pisanie nowej gry strzelanki", "Diagnozowanie i rozwiązywanie problemów technicznych", "Tworzenie kopii bazy danych", "Szyfrowanie haseł", 1),
            Q("ang_10", "Język angielski", "Które słowo oznacza „uwierzytelnianie” (sprawdzenie tożsamości użytkownika)?", "Authorization", "Authentication", "Automation", "Allocation", 1),
            Q("ang_11", "Język angielski", "Co oznacza termin „open-source software”?", "Oprogramowanie wyłącznie płatne", "Oprogramowanie z publicznie dostępnym kodem źródłowym", "Oprogramowanie działające tylko w przeglądarce", "Wirus komputerowy", 1),
            Q("ang_12", "Język angielski", "W kontekście bezpieczeństwa „vulnerability” to:", "Zapora sieciowa", "Podatność / luka w zabezpieczeniach", "Certyfikat SSL", "Klucz publiczny", 1),
            Q("ang_13", "Język angielski", "Co oznacza wyrażenie „backward compatibility”?", "Zgodność wsteczna ze starszymi wersjami", "Brak wsparcia dla starszego sprzętu", "Kopia zapasowa w chmurze", "Praca zdalna", 0),
            Q("ang_14", "Język angielski", "Jak po angielsku nazywa się „zmienna środowiskowa”?", "Local parameter", "Environment variable", "System constant", "Global array", 1),
            Q("ang_15", "Język angielski", "Co oznacza akronim „CLI”?", "Cloud Login Interface", "Command-Line Interface", "Central Logic Index", "Client Link Input", 1),
            Q("ang_16", "Język angielski", "Słowo „refactoring” oznacza:", "Całkowite usunięcie projektu", "Ulepszanie struktury istniejącego kodu bez zmiany jego zewnętrznego działania", "Dodawanie reklam do aplikacji", "Kompresję obrazków", 1),
            Q("ang_17", "Język angielski", "Co oznacza „read-only”?", "Tylko do zapisu", "Tylko do odczytu", "Plik ukryty", "Plik wykonywalny", 1),
            Q("ang_18", "Język angielski", "W sieciach „packet loss” to:", "Utrata pakietów danych podczas transmisji", "Szybkie pobieranie plików", "Zmiana adresu IP", "Aktualizacja firmware", 0),
            Q("ang_19", "Język angielski", "Co oznacza „responsive web design”?", "Strona odpowiadająca głosem", "Projektowanie stron dopasowujących się do różnych rozmiarów ekranów", "Strona bez obrazków", "Aplikacja desktopowa", 1),
            Q("ang_20", "Język angielski", "Jakie jest znaczenie skrótu „API”?", "Application Programming Interface", "Automated Process Input", "Advanced Protocol Internet", "Active Page Index", 0),

            // ===================== FIZYKA (15 pytań) =====================
            Q("fiz_01", "Fizyka", "Jednostką oporu elektrycznego w układzie SI jest:", "Wolt (V)", "Amper (A)", "Om (Ω)", "Wat (W)", 2),
            Q("fiz_02", "Fizyka", "Zgodnie z prawem Ohma natężenie prądu I w przewodniku wynosi:", "I = U · R", "I = U / R", "I = R / U", "I = U + R", 1),
            Q("fiz_03", "Fizyka", "Przybliżona wartość prędkości światła w próżni wynosi:", "300 000 m/s", "300 000 km/s", "340 m/s", "9,81 m/s²", 1),
            Q("fiz_04", "Fizyka", "Kto sformułował trzy zasady dynamiki?", "Albert Einstein", "Isaac Newton", "Nikola Tesla", "Galileusz", 1),
            Q("fiz_05", "Fizyka", "Jednostką częstotliwości (liczby cykli na sekundę) jest:", "Dżul (J)", "Herc (Hz)", "Niuton (N)", "Paskal (Pa)", 1),
            Q("fiz_06", "Fizyka", "Wzór na moc prądu elektrycznego stałego P to:", "P = U · I", "P = U / I", "P = I / R", "P = m · g", 0),
            Q("fiz_07", "Fizyka", "Jak nazywa się zjawisko ugięcia fali na przeszkodzie lub szczelinie?", "Refrakcja", "Dyfrakcja", "Polaryzacja", "Absorpcja", 1),
            Q("fiz_08", "Fizyka", "Ile wynosi wartość przyspieszenia ziemskiego g przyjmowana zazwyczaj w zadaniach szkolnych?", "3,14 m/s²", "9,81 m/s²", "15,2 m/s²", "1,62 m/s²", 1),
            Q("fiz_09", "Fizyka", "Wzór na energię kinetyczną ciała o masie m poruszającego się z prędkością v to:", "Ek = m · v", "Ek = (m · v²) / 2", "Ek = m · g · h", "Ek = F · s", 1),
            Q("fiz_10", "Fizyka", "Jednostką ciśnienia w układzie SI jest:", "Niuton (N)", "Paskal (Pa)", "Kelwin (K)", "Kulomb (C)", 1),
            Q("fiz_11", "Fizyka", "Który z poniższych materiałów jest najlepszym przewodnikiem prądu elektrycznego?", "Szkło", "Guma", "Miedź", "Porcelana", 2),
            Q("fiz_12", "Fizyka", "Zgodnie z II zasadą dynamiki Newtona siła wypadkowa F działająca na ciało o masie m wynosi:", "F = m / a", "F = m · a", "F = a / m", "F = m + a", 1),
            Q("fiz_13", "Fizyka", "Temperatura zera bezwzględnego (0 K) w skali Celsjusza wynosi w przybliżeniu:", "0°C", "-100°C", "-273,15°C", "-459,67°C", 2),
            Q("fiz_14", "Fizyka", "Jakie zjawisko fizyczne wykorzystuje światłowód do przesyłania wiązki światła?", "Całkowite wewnętrzne odbicie", "Zjawisko fotoelektryczne", "Rozszczepienie na pryzmacie", "Dyfuzję cieplną", 0),
            Q("fiz_15", "Fizyka", "W połączeniu szeregowym dwóch oporników R₁ i R₂ opór zastępczy Rz jest równy:", "Rz = R₁ + R₂", "Rz = (R₁ · R₂) / (R₁ + R₂)", "Rz = R₁ - R₂", "Rz = R₁ / R₂", 0),

            // ===================== HISTORIA (15 pytań) =====================
            Q("his_01", "Historia", "W którym roku uchwalono Konstytucję 3 maja?", "1772", "1791", "1795", "1815", 1),
            Q("his_02", "Historia", "Który polski król zwyciężył w bitwie pod Grunwaldem w 1410 roku?", "Kazimierz Wielki", "Władysław Jagiełło", "Jan III Sobieski", "Stefan Batory", 1),
            Q("his_03", "Historia", "W którym roku Polska odzyskała niepodległość po 123 latach zaborów?", "1914", "1918", "1920", "1939", 1),
            Q("his_04", "Historia", "W którym roku miał miejsce chrzest Polski?", "966", "1000", "1025", "1138", 0),
            Q("his_05", "Historia", "Która polska uczona zdobyła dwie Nagrody Nobla (z fizyki i z chemii)?", "Wisława Szymborska", "Maria Skłodowska-Curie", "Olga Tokarczuk", "Irena Sendlerowa", 1),
            Q("his_06", "Historia", "W którym roku Polska przystąpiła do Unii Europejskiej?", "1999", "2004", "2007", "1989", 1),
            Q("his_07", "Historia", "Który polski kryptolog odegrał kluczową rolę w złamaniu szyfru Enigmy przed II wojną światową?", "Marian Rejewski", "Ignacy Łukasiewicz", "Tadeusz Kościuszko", "Józef Bem", 0),
            Q("his_08", "Historia", "W którym roku zawarto Unię Lubelską powołującą Rzeczpospolitą Obojga Narodów?", "1385", "1569", "1683", "1795", 1),
            Q("his_09", "Historia", "Kto dowodził odsieczą wiedeńską w 1683 roku?", "Zygmunt III Waza", "Jan III Sobieski", "Bolesław Chrobry", "Stanisław August Poniatowski", 1),
            Q("his_10", "Historia", "Którego dnia wybuchła II wojna światowa atakiem na Polskę?", "17 września 1939", "1 września 1939", "1 sierpnia 1944", "11 listopada 1918", 1),
            Q("his_11", "Historia", "W którym roku Polska wstąpiła do paktu północnoatlantyckiego NATO?", "1989", "1995", "1999", "2004", 2),
            Q("his_12", "Historia", "Jak nazywała się bitwa stoczona w sierpniu 1920 roku, zwana „Cudem nad Wisłą”?", "Bitwa pod Maciejowicami", "Bitwa Warszawska", "Bitwa pod Monte Cassino", "Bitwa pod Kircholmem", 1),
            Q("his_13", "Historia", "Który polski władca został koronowany w 1025 roku jako pierwszy król Polski?", "Mieszko I", "Bolesław Chrobry", "Kazimierz Odnowiciel", "Władysław Łokietek", 1),
            Q("his_14", "Historia", "W którym roku rozpoczęło się powstanie styczniowe?", "1830", "1848", "1863", "1905", 2),
            Q("his_15", "Historia", "Które wydarzenie z czerwca 1989 roku zapoczątkowało upadek komunizmu w Polsce?", "Podpisanie traktatu rzymskiego", "Częściowo wolne wybory do Sejmu i wolne wybory do Senatu", "Uchwalenie Małej Konstytucji", "Wstąpienie do strefy Schengen", 1),

            // ===================== CHEMIA (15 pytań) =====================
            Q("che_01", "Chemia", "Jaki jest symbol chemiczny złota w układzie okresowym pierwiastków?", "Ag", "Au", "Gd", "Zn", 1),
            Q("che_02", "Chemia", "Jakie pH ma roztwór obojętny w temperaturze 25°C?", "0", "5", "7", "14", 2),
            Q("che_03", "Chemia", "Który wzór sumaryczny odpowiada cząsteczce kwasu siarkowego(VI)?", "HCl", "H₂SO₄", "HNO₃", "H₃PO₄", 1),
            Q("che_04", "Chemia", "Jaką liczbę atomową (Z) ma węgiel?", "4", "6", "8", "12", 1),
            Q("che_05", "Chemia", "Wiązanie kowalencyjne polega na:", "Całkowitym przeniesieniu elektronów między atomami", "Uwspólnieniu par elektronowych między atomami niemetali", "Przyciąganiu wyłącznie kationów metali", "Rozpadzie jądra atomowego", 1),
            Q("che_06", "Chemia", "Który gaz stanowi około 78% objętości suchego powietrza atmosferycznego?", "Tlen (O₂)", "Azot (N₂)", "Dwutlenek węgla (CO₂)", "Argon (Ar)", 1),
            Q("che_07", "Chemia", "Jak nazywa się najprostszy alkan o wzorze CH₄?", "Etan", "Metan", "Propan", "Eten", 1),
            Q("che_08", "Chemia", "Reakcja zobojętniania zachodzi między:", "Dwoma metalami szlachetnymi", "Kwasem i zasadą, dając sól oraz wodę", "Dwoma gazami szlachetnymi", "Wodą i tlenem", 1),
            Q("che_09", "Chemia", "Jaki kolor przybiera fenoloftaleina w roztworze zasadowym?", "Bezbarwny", "Malinowy (różowy)", "Żółty", "Zielony", 1),
            Q("che_10", "Chemia", "Który z poniższych pierwiastków należy do gazów szlachetnych (grupa 18)?", "Chlor (Cl)", "Hel (He)", "Sód (Na)", "Wapń (Ca)", 1),
            Q("che_11", "Chemia", "Ile elektronów walencyjnych mają pierwiastki leżące w 1. grupie układu okresowego (litowce)?", "1", "2", "7", "8", 0),
            Q("che_12", "Chemia", "Jak nazywa się reakcja chemiczna, podczas której wydziela się energia w postaci ciepła?", "Endotermiczna", "Egzotermiczna", "Izotermiczna", "Fotolityczna", 1),
            Q("che_13", "Chemia", "Jaki jest wzór chemiczny soli kuchennej (chlorku sodu)?", "KCl", "NaCl", "NaOH", "CaCO₃", 1),
            Q("che_14", "Chemia", "Izotopy tego samego pierwiastka różnią się między sobą liczbą:", "Protonów", "Neutronów w jądrze atomowym", "Elektronów walencyjnych w stanie obojętnym", "Powłok elektronowych", 1),
            Q("che_15", "Chemia", "Która substancja przyspiesza reakcję chemiczną, sama nie ulegając zużyciu?", "Inhibitor", "Katalizator", "Substrat", "Wskaźnik pH", 1),

            // ===================== BIOLOGIA (15 pytań) =====================
            Q("bio_01", "Biologia", "Które organellum komórkowe odpowiada głównie za oddychanie komórkowe i produkcję ATP?", "Rybosom", "Mitochondrium", "Aparat Golgiego", "Wakuola", 1),
            Q("bio_02", "Biologia", "W którym etapie podziału komórki zachodzi redukcja liczby chromosomów o połowę (powstawanie gamet)?", "Mitoza", "Mejoza", "Amitoza", "Cytokineza", 1),
            Q("bio_03", "Biologia", "Która zasada azotowa występuje w RNA zamiast tyminy (T) obecnej w DNA?", "Adenina (A)", "Uracyl (U)", "Guanina (G)", "Cytozyna (C)", 1),
            Q("bio_04", "Biologia", "Jak nazywa się proces wytwarzania związków organicznych z CO₂ i H₂O przy udziale energii świetlnej?", "Oddychanie tlenowe", "Fotosynteza", "Fermentacja", "Transpiracja", 1),
            Q("bio_05", "Biologia", "Które krwinki w ludzkiej krwi odpowiadają za transport tlenu dzięki hemoglobinie?", "Leukocyty", "Erytrocyty", "Trombocyty", "Limfocyty T", 1),
            Q("bio_06", "Biologia", "Ile chromosomów znajduje się w prawidłowej komórce somatycznej człowieka?", "23", "44", "46", "48", 2),
            Q("bio_07", "Biologia", "Który narząd ludzkiego ciała produkuje żółć wspomagającą emulgację tłuszczów?", "Trzustka", "Wątroba", "Śledziona", "Nerka", 1),
            Q("bio_08", "Biologia", "Jak nazywa się podstawowa jednostka strukturalna i funkcjonalna układu nerwowego?", "Nefron", "Neuron", "Alweola", "Osteocyt", 1),
            Q("bio_09", "Biologia", "Która struktura występuje w komórce roślinnej, ale NIE występuje w komórce zwierzęcej?", "Błona komórkowa", "Ściana komórkowa z celulozy i chloroplasty", "Jądro komórkowe", "Rybosomy", 1),
            Q("bio_10", "Biologia", "Który hormon wydzielany przez trzustkę obniża stężenie glukozy we krwi?", "Adrenalina", "Insulina", "Glukagon", "Tyroksyna", 1),
            Q("bio_11", "Biologia", "Która grupa krwi w układzie AB0 nie posiada na erytrocytach antygenów A ani B?", "Grupa A", "Grupa B", "Grupa AB", "Grupa 0", 3),
            Q("bio_12", "Biologia", "W którym organellum zachodzi synteza białek (translacja)?", "W lizosomie", "Na rybosomach", "W peroksysomie", "W wodniczce", 1),
            Q("bio_13", "Biologia", "Jak nazywa się zależność między dwoma gatunkami, z której oba odnoszą korzyść?", "Pasożytnictwo", "Mutualizm (symbioza)", "Drapieżnictwo", "Konkurencja", 1),
            Q("bio_14", "Biologia", "Który układ odpowiada za wymianę gazową między organizmem a środowiskiem?", "Układ pokarmowy", "Układ oddechowy", "Układ wydalniczy", "Układ dokrewny", 1),
            Q("bio_15", "Biologia", "Co jest podstawowym budulcem (monomerem) białek?", "Monosacharydy", "Aminokwasy", "Kwasy tłuszczowe", "Nukleotydy", 1),

            // ===================== GEOGRAFIA (15 pytań) =====================
            Q("geo_01", "Geografia", "Nad jaką rzeką leży Łomża?", "Nad Wisłą", "Nad Narwią", "Nad Bugiem", "Nad Wartą", 1),
            Q("geo_02", "Geografia", "Który szczyt jest najwyższym punktem Polski (2499 m n.p.m.)?", "Śnieżka", "Babia Góra", "Rysy", "Kasprowy Wierch", 2),
            Q("geo_03", "Geografia", "W którym województwie znajduje się Akademickie Technikum MANS w Łomży?", "Mazowieckim", "Podlaskim", "Warmińsko-Mazurskim", "Lubelskim", 1),
            Q("geo_04", "Geografia", "Jaka jest najdłuższa rzeka płynąca przez Polskę?", "Odra", "Wisła", "Warta", "Bug", 1),
            Q("geo_05", "Geografia", "Które morze obmywa północne granice Polski?", "Morze Północne", "Morze Bałtyckie", "Morze Czarne", "Morze Śródziemne", 1),
            Q("geo_06", "Geografia", "Jak nazywa się najgłębszy rów oceaniczny na Ziemi?", "Rów Portorykański", "Rów Mariański", "Rów Tonga", "Rów Kurylsko-Kamczacki", 1),
            Q("geo_07", "Geografia", "Który kontynent jest największy pod względem powierzchni?", "Afryka", "Ameryka Północna", "Azja", "Europa", 2),
            Q("geo_08", "Geografia", "Co wskazuje południk zerowy (0°), od którego mierzymy długość geograficzną?", "Równik", "Południk przechodzący przez obserwatorium Greenwich w Londynie", "Zwrotnik Raka", "Linię zmiany daty", 1),
            Q("geo_09", "Geografia", "Które jezioro jest największe w Polsce pod względem powierzchni?", "Hańcza", "Śniardwy", "Mamry", "Morskie Oko", 1),
            Q("geo_10", "Geografia", "Jak nazywa się warstwa atmosfery najbliższa powierzchni Ziemi, w której zachodzą zjawiska pogodowe?", "Stratosfera", "Troposfera", "Mezosfera", "Termosfera", 1),
            Q("geo_11", "Geografia", "Które państwo ma stolicę w Budapeszcie (cel szkolnych wycieczek ZSA)?", "Słowacja", "Czechy", "Węgry", "Austria", 2),
            Q("geo_12", "Geografia", "Skala mapy 1:100 000 oznacza, że 1 cm na mapie odpowiada w terenie:", "100 metrów", "1 kilometrowi", "10 kilometrom", "100 kilometrom", 1),
            Q("geo_13", "Geografia", "Który wiatr wiejący w Tatrach jest ciepły, suchy i porywisty?", "Pasat", "Halny", "Monsun", "Bryza", 1),
            Q("geo_14", "Geografia", "Ile granic lądowych (z iloma państwami) ma Polska?", "5", "6", "7", "8", 2),
            Q("geo_15", "Geografia", "Jak nazywa się proces niszczenia powierzchni ziemi przez wiatr, wodę lub lodowce?", "Sedymencja", "Erozja", "Kondensacja", "Sublimacja", 1),

            // ===================== JĘZYK HISZPAŃSKI (15 pytań) =====================
            Q("esp_01", "Język hiszpański", "Jak po hiszpańsku powiesz „Dzień dobry” (rano)?", "Buenas noches", "Buenos días", "Hasta luego", "Por favor", 1),
            Q("esp_02", "Język hiszpański", "Co oznacza hiszpańskie słowo „biblioteca”?", "Księgarnia", "Biblioteka", "Szkoła", "Stołówka", 1),
            Q("esp_03", "Język hiszpański", "Która forma czasownika „ser” (być) jest poprawna dla zaimka „yo” (ja)?", "Eres", "Soy", "Es", "Somos", 1),
            Q("esp_04", "Język hiszpański", "Jak po hiszpańsku nazywa się „komputer” (w Hiszpanii)?", "El teclado", "El ordenador", "La pantalla", "El ratón", 1),
            Q("esp_05", "Język hiszpański", "Co oznacza wyrażenie „Muchas gracias”?", "Przepraszam bardzo", "Bardzo dziękuję", "Do zobaczenia jutro", "Nie ma za co", 1),
            Q("esp_06", "Język hiszpański", "Jak po hiszpańsku brzmi liczba 15?", "Cinco", "Quince", "Cincuenta", "Catorce", 1),
            Q("esp_07", "Język hiszpański", "Który dzień tygodnia w języku hiszpańskim to „lunes”?", "Wtorek", "Poniedziałek", "Piątek", "Niedziela", 1),
            Q("esp_08", "Język hiszpański", "Co oznacza słowo „el examen”?", "Przerwa", "Egzamin / sprawdzian", "Zeszyt", "Nauczyciel", 1),
            Q("esp_09", "Język hiszpański", "Jaki rodzajnik określony pasuje do rzeczownika rodzaju żeńskiego w liczbie pojedynczej (np. „clase”)?", "El", "La", "Los", "Unos", 1),
            Q("esp_10", "Język hiszpański", "Co oznacza pytanie „¿Cómo te llamas?”?", "Ile masz lat?", "Jak masz na imię?", "Skąd pochodzisz?", "Która jest godzina?", 1),
            Q("esp_11", "Język hiszpański", "Jak po hiszpańsku powiesz „Nie rozumiem”?", "No hablo", "No entiendo", "No tengo", "No quiero", 1),
            Q("esp_12", "Język hiszpański", "Co oznacza słowo „la ventana”?", "Drzwi", "Okno", "Biurko", "Tablica", 1),
            Q("esp_13", "Język hiszpański", "Który kolor po hiszpańsku to „naranja” (kolor ZSA)?", "Niebieski", "Pomarańczowy", "Zielony", "Żółty", 1),
            Q("esp_14", "Język hiszpański", "Co oznacza zwrot „Hasta mañana”?", "Dobrej nocy", "Do jutra", "Miłego weekendu", "Proszę bardzo", 1),
            Q("esp_15", "Język hiszpański", "Jak po hiszpańsku brzmi czasownik „programować”?", "Estudiar", "Programar", "Escuchar", "Escribir", 1),

            // ===================== EDUKACJA OBYWATELSKA (12 pytań) =====================
            Q("eo_01", "Edukacja Obywatelska", "Jaki jest najwyższy akt prawny w Rzeczypospolitej Polskiej?", "Ustawa zwykła", "Konstytucja RP", "Rozporządzenie ministra", "Uchwała rady miasta", 1),
            Q("eo_02", "Edukacja Obywatelska", "Ile wynosi kadencja Sejmu i Senatu w Polsce (w normalnym trybie)?", "3 lata", "4 lata", "5 lat", "6 lat", 1),
            Q("eo_03", "Edukacja Obywatelska", "Które organy sprawują w Polsce władzę wykonawczą zgodnie z trójpodziałem władzy?", "Sejm i Senat", "Prezydent RP i Rada Ministrów", "Sądy i Trybunały", "Samorząd uczniowski", 1),
            Q("eo_04", "Edukacja Obywatelska", "Od jakiego wieku obywatel Polski uzyskuje czynne prawo wyborcze (prawo do głosowania)?", "16 lat", "18 lat", "21 lat", "25 lat", 1),
            Q("eo_05", "Edukacja Obywatelska", "Jaka jest podstawowa jednostka samorządu terytorialnego w Polsce?", "Województwo", "Powiat", "Gmina", "Sołectwo", 2),
            Q("eo_06", "Edukacja Obywatelska", "Ilu posłów zasiada w Sejmie Rzeczypospolitej Polskiej?", "100", "360", "460", "500", 2),
            Q("eo_07", "Edukacja Obywatelska", "Który organ w Polsce stoi na straży wolności i praw człowieka i obywatela?", "Najwyższa Izba Kontroli", "Rzecznik Praw Obywatelskich", "Rada Polityki Pieniężnej", "Krajowa Rada Radiofonii", 1),
            Q("eo_08", "Edukacja Obywatelska", "Kto jest organem wykonawczym w mieście na prawach powiatu (np. w Łomży)?", "Wójt", "Prezydent miasta", "Marszałek województwa", "Wojewoda", 1),
            Q("eo_09", "Edukacja Obywatelska", "Ile wynosi kadencja Prezydenta RP?", "4 lata", "5 lat", "6 lat", "7 lat", 1),
            Q("eo_10", "Edukacja Obywatelska", "Co oznacza skrót RODO w kontekście ochrony danych obywatela?", "Rejestr Organizacji Demokratycznych", "Rozporządzenie o Ochronie Danych Osobowych", "Rządowy Ośrodek Dokumentacji", "Regulamin Obrad Dyrektorskich", 1),
            Q("eo_11", "Edukacja Obywatelska", "Który dokument międzynarodowy z 1948 roku stanowi fundament praw człowieka ONZ?", "Traktat z Maastricht", "Powszechna Deklaracja Praw Człowieka", "Karta Olimpijska", "Układ z Schengen", 1),
            Q("eo_12", "Edukacja Obywatelska", "Czym jest budżet obywatelski w samorządzie lokalnym?", "Podatkiem wyłącznie dla przedsiębiorców", "Częścią budżetu miasta, o której przeznaczeniu decydują mieszkańcy w głosowaniu", "Kredytem bankowym dla urzędu", "Listą opłat za komunikację miejską", 1),

            // ===================== WIEDZA O ZSA (15 pytań satyrycznych) =====================
            Q("zsa_01", "Wiedza o ZSA", "Co się dzieje, gdy ZSA Guardian przyłapie Cię na otwarciu ChatGPT bez aktywnej przepustki?", "Dostajesz darmową kawę", "Uruchamia się Akt Oskarżenia ZSA, tracisz punkty i otrzymujesz ostrzeżenie", "System instaluje Linuxa", "Nic, Guardian lubi AI", 1),
            Q("zsa_02", "Wiedza o ZSA", "Ile stron liczy oficjalny Kontrakt Lojalnościowy ZSA OS 9.2.0?", "1 stronę", "3 strony", "6 stron z miejscem na podpis myszką i woskową pieczęcią", "100 stron w języku łacińskim", 2),
            Q("zsa_03", "Wiedza o ZSA", "Co należy wykonać w Queście Odkupienia, aby zdobyć 60 minut legalnej przepustki na AI i Gry?", "Kupić 10 bluz", "Obejrzeć 3 reklamy, przeczytać 3 newsy i zdać 1 egzamin", "Zrestartować router w pracowni", "Napisać „przepraszam” 50 razy", 1),
            Q("zsa_04", "Wiedza o ZSA", "Jaki przedmiot z ZSA Market chroni przed jednym wykroczeniem ZSA Guardian bez utraty punktów?", "Kubek INF.03", "Tarcza Anty-Kontraktowa", "Naklejka ZSA OS 9.2.0", "Pluszak Pingwin ZSA", 1),
            Q("zsa_05", "Wiedza o ZSA", "Która sala w AT MANS Łomża słynie z legendarnego rygoru Mister E. i tajnego kultu Agenta P.?", "Sala 100", "Sala 603", "Sala H2", "Bufet na parterze", 1),
            Q("zsa_06", "Wiedza o ZSA", "Jakie są główne kolory firmowe ZSA OS 9.2.0 MANS Edition?", "Różowy i seledynowy", "Granat MANS Navy i Pomarańczowy ZSA Orange", "Tylko szary", "Czerwony i fioletowy", 1),
            Q("zsa_07", "Wiedza o ZSA", "Która ranga w Dzienniku ZSA jest najwyższa i wymaga co najmniej 1500 punktów?", "Pierwszak ZSA", "Adept INF.03", "Dyrektor Generalny ZSA", "Niewolnik Kontraktu", 2),
            Q("zsa_08", "Wiedza o ZSA", "Które dwie gry w ZSA Hub są dostępne całkowicie za darmo od samego początku?", "ZSA Corridor Runner i INF.03 Bug Blaster", "GTA 6 i Cyberpunk", "Flappy Kanapka i ZSA Empire Clicker", "Szachy 4D i Pasjans", 0),
            Q("zsa_09", "Wiedza o ZSA", "Jak nazywa się oficjalny asystent dostępny jako wtyczka w ZSA Store (tryb Offline i AI)?", "Pan Word", "Asystent ZAS", "Doktor SQL", "Kapitan RAM", 1),
            Q("zsa_10", "Wiedza o ZSA", "Który pakiet subskrypcyjny w ZSA OS 9.2.0 gwarantuje immunitet na trollingi, dostęp do zwykłego Windowsa i zwolnienie z blokady Torrent?", "Plan Darmowy", "ZSA Premium Miesięczny", "ZSA MAX lub ZSA ULTRA All-in-One", "Kawa 500%", 2),
            Q("zsa_11", "Wiedza o ZSA", "Jak podpiąć swoją prawdziwą klasę, plan lekcji i Terminarz w ZSA OS 9.2.0?", "Wpisać ręcznie w Notatniku", "Zalogować się przez wbudowany moduł Librus Synergia", "Zrestartować router w s. 606", "Wyłączyć monitor na 10 minut", 1),
            Q("zsa_12", "Wiedza o ZSA", "Jaki skrót klawiszowy podpowiada tajemniczy Haker M. w przechwyconych reklamach ZSA?", "ALT + F4", "CTRL + ALT + ENTER", "WIN + L", "CTRL + Z", 1),
            Q("zsa_13", "Wiedza o ZSA", "Co się stanie, gdy zbierzesz 3 ostrzeżenia (strikes) lub Twoje punkty spadną do -100?", "Wygrywasz nagrodę główną", "Aktywuje się blokada Kontraktu Lojalnościowego ZSA", "Komputer gra hymn szkoły", "Wyłącza się monitor na tydzień", 1),
            Q("zsa_14", "Wiedza o ZSA", "Jak nazywa się wbudowany interaktywny terminal retro w ZSA Hub?", "bash-2000", "zsa-sh", "cmd-pro-max", "powershell-mini", 1),
            Q("zsa_15", "Wiedza o ZSA", "Dlaczego Klawiatura ZSA RGB w ZSA Market nie posiada klawisza AI?", "Bo zabrakło plastiku w fabryce", "Aby 100% kodu na INF.03 pochodziło z własnej głowy ucznia", "Bo ten klawisz służy do parzenia kawy", "To błąd w opisie produktu", 1)
        };

        return list;
    }
}
