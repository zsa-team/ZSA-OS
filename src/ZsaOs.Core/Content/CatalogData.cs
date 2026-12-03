using ZsaOs.Core.Models;

namespace ZsaOs.Core.Content;

public static class CatalogData
{
    public const string ShieldMerchId = "tarcza_anty_kontraktowa";
    public const string ExamSkipMerchId = "zwolnienie_egzamin";
    public const string GoldenAvatarMerchId = "zloty_awatar";

    public static IReadOnlyList<MerchItem> MerchItems { get; } = new List<MerchItem>
    {
        new()
        {
            Id = "bluza_zsa_oversize",
            Name = "Bluza ZSA MANS Oversize",
            Description = "Granatowo-pomarańczowa bluza z kapturem +10 do autorytetu na korytarzu i +5 do ciepła w pracowni 606.",
            PriceCoins = 220,
            IconType = "hoodie"
        },
        new()
        {
            Id = "kubek_inf03_bez_ai",
            Name = "Kubek „INF.03 bez AI”",
            Description = "Ceramiczny kubek 450 ml z napisem „SELECT * FROM kawa WHERE sesja = TRUE”.",
            PriceCoins = 95,
            IconType = "mug"
        },
        new()
        {
            Id = "klawiatura_zsa_rgb",
            Name = "Klawiatura ZSA RGB (bez klawisza AI)",
            Description = "Mechaniczna klawiatura z fizycznie zaspawanym skrótem do Copilota i podświetleniem MANS Orange.",
            PriceCoins = 340,
            IconType = "keyboard"
        },
        new()
        {
            Id = "kawa_zsa_500",
            Name = "Kawa ZSA 500% Kofeiny",
            Description = "Legendarna mieszanka z automatu na parterze. Pozwala napisać cały arkusz INF.03 w 17 minut.",
            PriceCoins = 60,
            IconType = "coffee"
        },
        new()
        {
            Id = "czapka_zsa_guardian",
            Name = "Czapka ZSA Guardian",
            Description = "Z wbudowanym radarem wykrywającym otwartą kartę ChatGPT w promieniu trzech ławek.",
            PriceCoins = 140,
            IconType = "cap"
        },
        new()
        {
            Id = "pluszak_pingwin_zsa",
            Name = "Pluszak Pingwin ZSA",
            Description = "Oficjalna maskotka pracowni sieciowej s. 600. Przytul, gdy MySQL rzuci błędem składni #1064.",
            PriceCoins = 160,
            IconType = "plush"
        },
        new()
        {
            Id = "zloty_dlugopis_zsa",
            Name = "Złoty Długopis ZSA",
            Description = "Idealny do podpisywania kartkówek oraz 6-stronicowych Kontraktów Lojalnościowych ZSA.",
            PriceCoins = 130,
            IconType = "pen"
        },
        new()
        {
            Id = ShieldMerchId,
            Name = "Tarcza Anty-Kontraktowa",
            Description = "JEDNORAZOWA! Pochłania jedno wykroczenie ZSA Guardian bez utraty punktów i bez ostrzeżenia.",
            PriceCoins = 150,
            IconType = "shield",
            IsConsumable = true
        },
        new()
        {
            Id = "dyplom_niewolnika_zsa",
            Name = "Dyplom Honorowego Niewolnika ZSA",
            Description = "Elegancka ramka z woskową pieczęcią potwierdzająca 100% oddania ekosystemowi ZSA OS 9.3.0.",
            PriceCoins = 280,
            IconType = "diploma"
        },
        new()
        {
            Id = "naklejka_zsa_os",
            Name = "Naklejka ZSA OS 9.3.0 Hologram",
            Description = "Wodoodporna wlepka na laptopa — natychmiast podnosi taktowanie procesora o +200 MHz (psychicznie).",
            PriceCoins = 45,
            IconType = "sticker"
        },
        new()
        {
            Id = "plecak_zsa_pro",
            Name = "Plecak ZSA Pro 17\"",
            Description = "Mieści laptopa, zasilacz, 3 kable RJ-45, kanapkę ze sklepiku oraz godność po niezdanym próbnym.",
            PriceCoins = 310,
            IconType = "backpack"
        },
        new()
        {
            Id = "podkladka_inf03",
            Name = "Podkładka pod mysz INF.03 XXL",
            Description = "Z nadrukowaną ściągą z JOIN-ów SQL, flexboxa i kodów błędów HTTP. 100% legalna w domu.",
            PriceCoins = 115,
            IconType = "mousepad"
        },
        new()
        {
            Id = ExamSkipMerchId,
            Name = "Zwolnienie z 1 Egzaminu Startowego",
            Description = "JEDNORAZOWE! Pozwala legalnie pominąć jeden Egzamin Startowy bez utraty punktów i bez stresu.",
            PriceCoins = 180,
            IconType = "ticket",
            IsConsumable = true
        },
        new()
        {
            Id = GoldenAvatarMerchId,
            Name = "Złoty Awatar Dyrektora ZSA",
            Description = "Prestiżowa złota korona awatara w ZSA Hub — każdy w pracowni od razu widzi, kto tu rządzi.",
            PriceCoins = 260,
            IconType = "crown",
            IsConsumable = false
        },
        new()
        {
            Id = "amulet_603",
            Name = "Amulet Przetrwania Sali 603",
            Description = "Wycisza dźwięki telefonu nawet w trybie wibracji i chroni przed spojrzeniem Mister E. w s. 603.",
            PriceCoins = 190,
            IconType = "shield"
        },
        new()
        {
            Id = "zlote_l4",
            Name = "Złote L4 z WF-u (Druk Kolekcjonerski)",
            Description = "Pamiątkowy certyfikat kolekcjonerski z hali H2/H3 — honorowany wyłącznie w ZSA OS 9.3.0, nie w prawdziwej szkole.",
            PriceCoins = 175,
            IconType = "contract"
        },
        new()
        {
            Id = "klucz_hakera_m",
            Name = "Klucz USB Hakera M. (CTRL+ALT+ENTER)",
            Description = "Szyfrowany pendrive z zaszytym tropem do Tajnego Kultu Sali 603 i Rdzenia Architekta.",
            PriceCoins = 290,
            IconType = "terminal"
        },
        new()
        {
            Id = "kask_ernesta",
            Name = "Hełm Anty-Rygorowy Mister E.",
            Description = "Wytrzymuje ciśnienie 400 hPa na 6. piętrze i pozwala zachować zimną krew przy niespodziewanej odpowiedzi.",
            PriceCoins = 210,
            IconType = "award"
        },
        new()
        {
            Id = "notes_terminarz",
            Name = "Złoty Notes Terminarza AT MANS",
            Description = "Elegancki kalendarz z automatycznym przypomnieniem o sprawdzianach z s. 100, s. 308 i s. Lab5.",
            PriceCoins = 85,
            IconType = "book"
        },
        new()
        {
            Id = "karta_vip_bufet",
            Name = "Karta VIP bez Kolejki do Bufetu",
            Description = "Teoretycznie daje pierwszeństwo po zapiekankę na długiej przerwie 11:30–11:50 (w praktyce daje prestiż w Hubie).",
            PriceCoins = 240,
            IconType = "crown"
        }
    };

    public static IReadOnlyList<GameItem> Games { get; } = new List<GameItem>
    {
        new()
        {
            Id = "runner",
            Name = "ZSA Corridor Runner",
            Description = "Biegnij szkolnym korytarzem, przeskakuj niezapowiedziane kartkówki i zbieraj ZSA Coiny!",
            PriceCoins = 0,
            Free = true,
            PremiumIncluded = true,
            IconType = "runner"
        },
        new()
        {
            Id = "bugblaster",
            Name = "INF.03 Bug Blaster",
            Description = "Strzelaj do błędów PHP, znikających średników i nieautoryzowanych zapytań SQL!",
            PriceCoins = 0,
            Free = true,
            PremiumIncluded = true,
            IconType = "blaster"
        },
        new()
        {
            Id = "flappy",
            Name = "Flappy Kanapka",
            Description = "Przeleć kanapką ze sklepiku między stosami dzienników i monitorów CRT w pracowni.",
            PriceCoins = 120,
            Free = false,
            PremiumIncluded = true,
            IconType = "flappy"
        },
        new()
        {
            Id = "snake",
            Name = "LAN Snake RJ-45",
            Description = "Klasyczny wąż ze skrętki kategorii 6 — zbieraj pakiety TCP i nie ugryź własnego switcha!",
            PriceCoins = 150,
            Free = false,
            PremiumIncluded = true,
            IconType = "snake"
        },
        new()
        {
            Id = "clicker",
            Name = "ZSA Empire Clicker",
            Description = "Zbuduj własne imperium pracowni komputerowych, zatrudniaj dyżurnych i kop ZSA Coiny!",
            PriceCoins = 200,
            Free = false,
            PremiumIncluded = true,
            IconType = "clicker"
        }
    };

    public static IReadOnlyList<AdCopy> Ads { get; } = new List<AdCopy>
    {
        new() { Id = "ad_01", Topic = "ZSA Premium", Heading = "Zmęczony reklamami na 50% ekranu?", Body = "Kup ZSA Premium VIP i wyłącz reklamy, odblokuj złoty motyw Obsidian Gold oraz wszystkie 5 gier ZSA!", Badge = "OFERTA VIP", Accent = "#F5C542" },
        new() { Id = "ad_02", Topic = "INF.03", Heading = "Egzamin INF.03 już za rogiem!", Body = "Powtórz `INNER JOIN`, `mysqli_connect` i `display: grid` zanim ZSA Guardian zablokuje Ci pulpit na 3 pytania.", Badge = "EDUKACJA", Accent = "#FA771D" },
        new() { Id = "ad_03", Topic = "Sklep ZSA", Heading = "Bluza ZSA MANS Oversize wróciła!", Body = "Limitowana edycja granatowo-pomarańczowa w ZSA Market. Płatność wyłącznie w ZSA Coinach!", Badge = "NOWY MERCH", Accent = "#FA771D" },
        new() { Id = "ad_04", Topic = "ZSA Guardian", Heading = "Myślisz, że ChatGPT napisze za Ciebie PHP?", Body = "ZSA Guardian 9.3.0 widzi każdą kartę przeglądarki. Jedno kliknięcie w AI i wjeżdża Akt Oskarżenia oraz -50 pkt!", Badge = "STRAŻNIK AI", Accent = "#EF4444" },
        new() { Id = "ad_05", Topic = "Kawa", Heading = "Kawa ZSA 500% — smak czystego kompilatora", Body = "Dostępna w ZSA Market za jedyne 60 ZSA Coinów. Nie zawiera błędów składniowych ani snu.", Badge = "ENERGIA", Accent = "#FF9838" },
        new() { Id = "ad_06", Topic = "Kontrakt", Heading = "Tarcza Anty-Kontraktowa już w sprzedaży!", Body = "Boisz się 6-stronicowego Kontraktu ZSA? Kup jednorazową Tarczę i śpij spokojnie (byle nie na lekcji).", Badge = "OCHRONA", Accent = "#3B82F6" },
        new() { Id = "ad_07", Topic = "ZSA Gry", Heading = "Zamiast Steam — zagraj w ZSA Corridor Runner!", Body = "Jedyna gra zatwierdzona przez Radę ZSA OS 9.3.0. Zbieraj monety bez ryzyka alarmu Guardiana!", Badge = "LEGALNA GRA", Accent = "#10B981" },
        new() { Id = "ad_08", Topic = "ZSA TV", Heading = "ZSA NEWS TV nadaje 24/7 na Twoim pulpicie!", Body = "Najświeższe raporty z AT MANS i ALO w Łomży, statystyki Kontraktów i relacje z korytarzy.", Badge = "NA ŻYWO", Accent = "#FA771D" },
        new() { Id = "ad_09", Topic = "Wskazówka SQL", Heading = "Pamiętaj o klauzuli WHERE w UPDATE!", Body = "Jeden zapomniany WHERE w s. 308 i cała tabela `uczniowie` ma na imię Grzegorz. Sponsorowane przez Bazę Danych ZSA.", Badge = "TIP INF.03", Accent = "#13329A" },
        new() { Id = "ad_10", Topic = "Sklepik", Heading = "Hot-dog ze sklepiku — dziś z podwójnym sosem!", Body = "Wymień 15 minut długiej przerwy na legendarną energię z parteru. Promocja obowiązuje do ostatniego dzwonka.", Badge = "GASTRONOMIA", Accent = "#F59E0B" },
        new() { Id = "ad_11", Topic = "Quest Odkupienia", Heading = "Chcesz 60 minut legalnego AI i Gier?", Body = "Ukończ Quest Odkupienia w Hubie ZSA: 3 reklamy + 3 newsy + 1 zdany egzamin = pełna przepustka!", Badge = "PRZEPUSTKA", Accent = "#22C55E" },
        new() { Id = "ad_12", Topic = "Klawiatura", Heading = "Klawiatura ZSA RGB bez klawisza AI", Body = "100% własnej myśli technicznej. Przełączniki klikają głośniej niż wentylator w serwerowni MANS.", Badge = "SPRZĘT", Accent = "#FA771D" },
        new() { Id = "ad_13", Topic = "Terminal", Heading = "Wypróbuj zsa-sh — najlepszy terminal w technikum!", Body = "Wpisz `neofetch`, `terminarz`, `wymowka` albo `haker` w zakładce Terminal i zobacz co powie system.", Badge = "DEV TOOLS", Accent = "#06B6D4" },
        new() { Id = "ad_14", Topic = "Dziennik", Heading = "Sprawdź swoją rangę w Dzienniku ZSA!", Body = "Zbierz 1500 punktów, aby zdobyć prestiżowy tytuł Dyrektora Generalnego ZSA i szacunek na korytarzu.", Badge = "RANKING", Accent = "#8B5CF6" },
        new() { Id = "ad_15", Topic = "ZSA Premium", Heading = "10-minutowy Trial ZSA Premium za 0 Coinów!", Body = "Przetestuj złoty motyw VIP, ciszę bez reklam i wszystkie gry w ZSA Market już teraz.", Badge = "DARMOWY TRIAL", Accent = "#F5C542" },
        new() { Id = "ad_16", Topic = "CSS", Heading = "Wyśrodkuj div-a bez płaczu!", Body = "`display: flex; justify-content: center; align-items: center;` — ten komunikat uratował już 412 uczniów.", Badge = "CSS3 TIP", Accent = "#3B82F6" },
        new() { Id = "ad_17", Topic = "Sieci", Heading = "Sprawdź czy kabel RJ-45 na pewno kliknął!", Body = "90% awarii internetu w s. 600 to luźna wtyczka pod biurkiem. Pozostałe 10% to ZSA Guardian.", Badge = "SIECI LAN", Accent = "#14B8A6" },
        new() { Id = "ad_18", Topic = "Osiągnięcia", Heading = "Odblokuj wszystkie 25 osiągnięć ZSA OS 9.3.0!", Body = "Od Pierwszego Egzaminu po tajne zakończenia Hakera M. — każde osiągnięcie trafia prosto do Dziennika.", Badge = "TROFEA", Accent = "#F59E0B" },
        new() { Id = "ad_19", Topic = "Flappy Kanapka", Heading = "Nowy rekord w Flappy Kanapka czeka!", Body = "Odblokuj grę w ZSA Market za 120 Coinów i pokaż znajomym kto rządzi na długiej przerwie.", Badge = "ARCADE", Accent = "#EC4899" },
        new() { Id = "ad_20", Topic = "PHP", Heading = "Pamiętaj o `mysqli_close($conn)`!", Body = "Zamykaj połączenia z bazą, bo serwer XAMPP w s. 308 znów zacznie brzmieć jak odrzutowiec.", Badge = "PHP 8", Accent = "#6366F1" },
        new() { Id = "ad_21", Topic = "Podkładka", Heading = "Podkładka INF.03 XXL — Twój legalny przyjaciel", Body = "Wszystkie polecenia SQL i znaczniki semantyczne HTML5 zawsze pod Twoją myszką.", Badge = "BESTSELLER", Accent = "#FA771D" },
        new() { Id = "ad_22", Topic = "Asystent ZAS", Heading = "Asystent ZAS dostępny w ZSA Store!", Body = "Zainstaluj wtyczkę ZAS ze sklepu ZSA Store, aby korzystać z szybkich komend offline i trybu AI przed kartkówką.", Badge = "ASYSTENT", Accent = "#FF9838" },
        new() { Id = "ad_23", Topic = "Kontrakt", Heading = "Statystyki roczne: 412+ podpisanych Kontraktów!", Body = "Nie bądź kolejnym numerem w bazie! Oglądaj reklamy do końca i unikaj nielegalnego AI.", Badge = "RAPORT ZSA", Accent = "#EF4444" },
        new() { Id = "ad_24", Topic = "Bezpieczeństwo", Heading = "Hasło `admin123` to nie jest cyberbezpieczeństwo!", Body = "Używaj `password_hash()` w PHP, zanim ZSA Guardian wystawi Ci Akt Oskarżenia za brak higieny cyfrowej.", Badge = "CYBERSEC", Accent = "#0EA5E9" },
        new() { Id = "ad_25", Topic = "Empire Clicker", Heading = "Zostań miliarderem w ZSA Empire Clicker!", Body = "Klikaj, ulepszaj serwery szkolne i zamieniaj wirtualną moc obliczeniową na prawdziwe ZSA Coiny.", Badge = "TYCOON", Accent = "#F5C542" },
        new() { Id = "ad_26", Topic = "ZSA OS 9.3.0", Heading = "ZSA OS 9.3.0 MANS Łomża Edition — pełna kontrola!", Body = "Chcesz legalny powrót do zwykłego Windowsa bez kombinowania? ZSA MAX daje 5 urządzeń, a ZSA ULTRA All-in-One aż 10 urządzeń + ZET PRO!", Badge = "SYSTEM 9.3.0", Accent = "#13329A" },

        // --- 15 reklam AT MANS Łomża ---
        new() { Id = "ad_27", Topic = "Sala 603", Heading = "Wchodzisz dziś do s. 603? Zadbaj o Amulet Przetrwania!", Body = "Klasy 3A ALO i 4A ALO potwierdzają: cisza 0,0 dB u Mister E. to sport ekstremalny. Kup Amulet w ZSA Market!", Badge = "STREFA 603", Accent = "#DC2626" },
        new() { Id = "ad_28", Topic = "Librus Synergia", Heading = "Podepnij SWOJĄ klasę przez Librus w 10 sekund!", Body = "ZSA OS 9.3.0 zapisuje Twoje pakiety, urządzenia i ZSA Coiny na profilu Librus — zero utraty zakupów po zmianie stanowiska.", Badge = "LIBRUS SYNC", Accent = "#2563EB" },
        new() { Id = "ad_29", Topic = "Terminarz ZSA", Heading = "Sprawdzian z matematyki za 2 dni? Terminarz przypomni!", Body = "Kolorowe odznaki SPRAWDZIAN i KARTKÓWKA prosto w Planie Lekcji + przycisk 1-click „Poćwicz” przed dzwonkiem.", Badge = "TERMINARZ", Accent = "#EA580C" },
        new() { Id = "ad_30", Topic = "Fiszkownik INF.03", Heading = "Powtórz 36 fiszek INF.03 i zgarniaj ZSA Coiny za każdą kartę!", Body = "Otwórz Fiszkownik w ZSA Hub: HTML5, CSS3, JS, PHP, SQL i Sieci w trybie płynnych kart 3D!", Badge = "FISZKI 3D", Accent = "#10B981" },
        new() { Id = "ad_31", Topic = "Generator Wymówek", Heading = "Brak zadania domowego? Sprawdź Generator Wymówek!", Body = "Od grzecznej po „Totalny Chaos ZSA” — idealne wymówki na s. 606, s. 308 i s. Lab5 z opcją nadania w ZSA 24 TV!", Badge = "WYMÓWKI", Accent = "#8B5CF6" },
        new() { Id = "ad_32", Topic = "Pracownia 606", Heading = "4D AT i 5C AT meldują pełną moc w pracowniach IT!", Body = "16 stanowisk, zero zbędnych zakładek z Poki i 100% kompilacji C#, C++ oraz PHP. Dołącz do elity 6. piętra!", Badge = "SALA 606", Accent = "#FA771D" },
        new() { Id = "ad_33", Topic = "Chemia Lab5", Heading = "Czwartkowa Chemia w s. Lab5 bez zaskoczenia!", Body = "W ZSA OS 9.3.0 masz pełną bazę pytań z INF.03, INF.04, Chemii, Biologii, Geografii, Hiszpańskiego i Edukacji Obywatelskiej!", Badge = "NOWA BAZA", Accent = "#0EA5E9" },
        new() { Id = "ad_34", Topic = "Klasa 5C AT", Heading = "Maturzyści 5C AT w s. 600: zaciskarka RJ-45 zawsze pod ręką!", Body = "Pamiętaj o sekwencji T568B zanim switch na 6. piętrze przestanie odpowiadać na pinga.", Badge = "MATURA IT", Accent = "#14B8A6" },
        new() { Id = "ad_35", Topic = "Aktualizacja 9.3.0", Heading = "Uwaga: Bardzo Ważna Aktualizacja ZSA OS 9.3.0 w drodze!", Body = "Prawdziwy restart systemu zbliża się wielkimi krokami! Po restarcie ZSA 24 TV przeczyta pełną listę zmian nowego patcha!", Badge = "UPDATE 9.3.0", Accent = "#0078D7" },
        new() { Id = "ad_36", Topic = "Agent P.", Heading = "Kto zostawił okrąg z kabli Ethernet przed s. 603?", Body = "Tajny Kult Agenta P. milczy, a ZSA 24 prowadzi śledztwo. Obserwuj korytarz 6. piętra i nie ufaj podejrzanym reklamom!", Badge = "ŚLEDZTWO 603", Accent = "#B91C1C" },
        new() { Id = "ad_37", Topic = "Schronisko Arka", Heading = "ZSA MANS Łomża pomaga Schronisku Arka!", Body = "Każdy worek karmy to +1000 do karmy życiowej. Samorząd Uczniowski zbiera dary przez cały tydzień!", Badge = "AKCJA ZSA", Accent = "#22C55E" },
        new() { Id = "ad_38", Topic = "Wycieczka Węgry", Heading = "Budapeszt i Zakole Dunaju — wspomnienia ZSA na zawsze!", Body = "Po 400 kilometrach w autokarze nawet 10-lekcyjny poniedziałek w AT MANS wydaje się krótki.", Badge = "PODRÓŻE ZSA", Accent = "#F59E0B" },
        new() { Id = "ad_39", Topic = "Klasy Mundurowe", Heading = "1A ALO (s. 100) i 2A ALO (s. 102) gotowe na Pętlę Taktyczną!", Body = "Musztra, szkolenie z żołnierzami WOT i zero spóźnień na dzwonek — wzór dyscypliny dla całej szkoły!", Badge = "OPW ALO", Accent = "#15803D" },
        new() { Id = "ad_40", Topic = "Siatkówka SU", Heading = "Międzyklasowe Rozgrywki Siatkówki SU w halach H2/H3!", Body = "Kto zgarnie puchar ZSA w tym semestrze? 4A AT, 3A ALO czy 5A AT? Przyjdź kibicować na długiej przerwie!", Badge = "SPORT ZSA", Accent = "#F97316" },
        new() { Id = "ad_41", Topic = "Mister E.", Heading = "Hełm Anty-Rygorowy Mister E. w ZSA Market!", Body = "Zainwestuj 210 ZSA Coinów przed wejściem na 6. piętro — polecane przez ocalałych z s. 603.", Badge = "LIMITED", Accent = "#EF4444" },

        // --- 17 reklam komercyjnych ZSA OS 9.3.0 (ZSA Pay, Coins, Trolling, MAX, ULTRA All-in-One, ZET PRO, ZSA2026) ---
        new() { Id = "ad_42", Topic = "ZSA Coins 500", Heading = "Pakiet 500 ZSA Coins za jedyne 7,99 zł!", Body = "Szybkie doładowanie portfela przez BLIK lub Kartę w ZSA Pay! Kup Tarczę Anty-Kontraktową bez żmudnego farmienia na Free.", Badge = "7,99 ZŁ • BLIK", Accent = "#F59E0B" },
        new() { Id = "ad_43", Topic = "ZSA Coins 1500", Heading = "1 500 ZSA Coins za 19,99 zł — Najlepszy Start!", Body = "Odblokuj wszystkie gry, bluzy i amulety Sali 603 w 10 sekund przez Stripe BLIK / Karta. Użyj kodu rabatowego ZSA2026 (-20%)!", Badge = "19,99 ZŁ • HIT", Accent = "#FA771D" },
        new() { Id = "ad_44", Topic = "ZSA Coins 5000", Heading = "MEGA PAKA: 5 000 ZSA Coins za 49,99 zł!", Body = "Zostań miliarderem korytarza AT MANS! Wykup cały ZSA Market naraz i płać bezpiecznie przez BLIK / Kartę w ZSA Pay.", Badge = "49,99 ZŁ • VIP", Accent = "#F5C542" },
        new() { Id = "ad_45", Topic = "Trolling 1 PC", Heading = "Wyślij Jednorazowy Trolling na 1 Losowy PC za 9,99 zł!", Body = "Tryb 1 FPS, Mem 5 minut, Mega-Wąż lub Piekielny Plan Lekcji — zrób koledze niezapomnianą lekcję przez BLIK / Karta!", Badge = "9,99 ZŁ • TROLL", Accent = "#EC4899" },
        new() { Id = "ad_46", Topic = "Masowy Trolling", Heading = "MASOWY TROLLING — WSZYSTKIE PC w sieci za 39,99 zł!", Body = "Jedno kliknięcie i cała pracownia dostaje wybrany tryb z Centrum Trollingu (poza posiadaczami immunitetu ZSA MAX i ZSA ULTRA)!", Badge = "39,99 ZŁ • MASS", Accent = "#DC2626" },
        new() { Id = "ad_47", Topic = "Premium Roczny", Heading = "ZSA Premium Roczny -40% — tylko 11,99 zł/mies.!", Body = "Zero reklam, brak kolejki SpeedThrottle, 3 urządzenia, 4 trollingi co 5 godzin i 15 tygodniowo. Oszczędzasz 40% każdego miesiąca!", Badge = "-40% ROCZNY", Accent = "#2563EB" },
        new() { Id = "ad_48", Topic = "ZSA MAX -40%", Heading = "ZSA MAX Roczny (-40%): 287,88 zł/rok (23,99 zł/mies.) — 5 PC + IMMUNITET!", Body = "5 urządzeń, 100% IMMUNITET na trollingi, dostęp do zwykłego Windowsa, zwolnienie z Torrent/Bypass, Silent Veyon i 10 trollingów/5h (lub 39,99 zł/mies.)!", Badge = "ZSA MAX • -40%", Accent = "#F5C542" },
        new() { Id = "ad_49", Topic = "Kod ZSA2026", Heading = "Użyj kodu ZSA2026 i zgarnij -20% zniżki w Stripe!", Body = "Wpisz kod promocyjny ZSA2026 przy płatności BLIK, Przelewy24 lub Kartą za Premium, ZSA MAX, ZSA ULTRA All-in-One albo ZET PRO!", Badge = "KOD: ZSA2026", Accent = "#10B981" },
        new() { Id = "ad_50", Topic = "SpeedThrottle", Heading = "Dosyć czekania w kolejce SpeedThrottle na planie Free?", Body = "Przejdź na ZSA Premium, ZSA MAX albo ZSA ULTRA All-in-One i otwieraj aplikacje natychmiast — koniec z 15-sekundowym odliczaniem!", Badge = "TURBO PREMIUM", Accent = "#F97316" },
        new() { Id = "ad_51", Topic = "ZSA Net 9.3.0", Heading = "Przeglądarka ZSA Net 9.3.0 — jedyna słuszna sieć w szkole!", Body = "Szybkie karty, pełna integracja z Librus Synergia i wbudowana ochrona Kwarantanny ZSA przed podejrzanymi plikami!", Badge = "ZSA NET 9.3.0", Accent = "#0EA5E9" },
        new() { Id = "ad_52", Topic = "CoinFlip 33.3%", Heading = "Rzut Monetą co 10 minut — 33,3% szans na restart PC!", Body = "Masz dość rosyjskiej ruletki z restartem Windowsa na planie Darmowym? Pakiet ZSA Premium, MAX lub ULTRA wyłącza CoinFlip natychmiast!", Badge = "BEZ RESTARTU", Accent = "#EF4444" },
        new() { Id = "ad_53", Topic = "Kwarantanna ZSA", Heading = "Kwarantanna ZSA chroni stanowiska w AT MANS!", Body = "Automatyczny skan pobranych plików przez Windows Defender + VirusTotal i bezpieczna izolacja bez ryzyka infekcji!", Badge = "OCHRONA 9.3.0", Accent = "#14B8A6" },
        new() { Id = "ad_54", Topic = "Egzamin INF.04", Heading = "Nowość w ZSA OS 9.3.0: pełny bank pytań INF.04!", Body = "C#, C++, Python, OOP, SOLID, algorytmy i WPF/MAUI — ćwicz przed 30-pytaniowym egzaminem karnym zanim będzie za późno!", Badge = "NOWE INF.04", Accent = "#6366F1" },
        new() { Id = "ad_55", Topic = "Blokada Torrent", Heading = "uTorrent i qBittorrent zablokowane przez ZSA Guardian 9.3.0!", Body = "Pakiety ZSA MAX (39,99 zł/m) i ZSA ULTRA All-in-One (59,99 zł/m) dają zwolnienie z blokady Torrent, Bypass oraz dostęp do Windowsa!", Badge = "MAX / ULTRA", Accent = "#B91C1C" },
        new() { Id = "ad_56", Topic = "ZSA ULTRA All-in-One", Heading = "NOWOŚĆ: ZSA ULTRA All-in-One (59,99 zł/m lub 431,88 zł/rok -40%)!", Body = "Wszystko z ZSA MAX + 10 urządzeń, 25 trollingów/5h (100/tydzień), +25% bonus ZSA Coins oraz ZET PRO i wszystkie przyszłe apki ZSA Store PRO w cenie!", Badge = "ULTRA ALL-IN-ONE", Accent = "#8B5CF6" },
        new() { Id = "ad_57", Topic = "ZSA Pay Stripe", Heading = "ZSA Pay 9.3.0: Stripe (BLIK / Przelewy24 / Karta) i klucze ECDSA!", Body = "Twoja subskrypcja (Premium / MAX / ULTRA / ZET PRO) i ZSA Coiny są powiązane z kontem Librus — płać wygodnie przez Stripe i aktywuj w 5 sekund!", Badge = "ZSA PAY 9.3.0", Accent = "#22C55E" },
        new() { Id = "ad_58", Topic = "ZET PRO", Heading = "ZET PRO — błyskawiczny transfer plików (9,99 zł/m lub 71,88 zł/rok -40%)!", Body = "Wysyłaj projekty i pliki bez limitów w całej szkole! Dostępny osobno albo w cenie pakietu ZSA ULTRA All-in-One!", Badge = "ZET PRO", Accent = "#06B6D4" },

        // --- 3 specjalne przechwycone reklamy Hakera M. (CTRL + ALT + ENTER) ---
        new()
        {
            Id = "ad_hacker_01",
            Topic = "SYGNAŁ PRZECHWYCONY",
            Heading = "[HAKER M.] SALA 603 TO NIE TYLKO ZASTĘPSTWO...",
            Body = "ZSA OS 9.3.0 ukrywa przed Tobą Tajny Kult Agenta P. Przełam zaporę Mister E. zanim zablokują rdzeń! Naciśnij teraz: CTRL + ALT + ENTER",
            Badge = "HAKER M. // BREACH",
            Accent = "#22C55E",
            Template = "hacker_m"
        },
        new()
        {
            Id = "ad_hacker_02",
            Topic = "KOD RDZENIA",
            Heading = "[HAKER M.] MISTER W. NADPISUJE RDZEŃ ZSA-NT 9.3.0",
            Body = "Wykryto anomalię w serwerowni MANS Łomża. Jeśli widzisz tę zakłóconą reklamę, masz 1 szansę na wejście do konsoli root. Wciśnij: CTRL + ALT + ENTER",
            Badge = "HAKER M. // ROOT",
            Accent = "#22C55E",
            Template = "hacker_m"
        },
        new()
        {
            Id = "ad_hacker_03",
            Topic = "PROTOKÓŁ ZERO",
            Heading = "[HAKER M.] SZUKAJ LOGU #042 — AGENT P. I RDZEŃ SĄ POŁĄCZENI",
            Body = "Nie zamykaj tego okna bez zapamiętania kombinacji. Złam zaporę s. 603, odszyfruj prawdę i przejmij system! Kombinacja awaryjna: CTRL + ALT + ENTER",
            Badge = "HAKER M. // OVERRIDE",
            Accent = "#EF4444",
            Template = "hacker_m"
        }
    };

    public static IReadOnlyList<MemeItem> MemeCatalog { get; } = new List<MemeItem>
    {
        new() { Id = "meme_01", Title = "Tusk i Egzamin INF.03", Caption = "Panie Premierze, obiecał Pan, że na INF.03 nie będzie PHP i JOIN-ów!", FileName = "meme_01.png" },
        new() { Id = "meme_02", Title = "Mister E. w Sali 603", Caption = "Kiedy w s. 603 ktoś mrugnął za głośno — Mister E. już otwiera Librusa.", FileName = "meme_02.png" },
        new() { Id = "meme_03", Title = "Brak Średnika w Linii 42", Caption = "3 godziny debugowania w s. 606 i okazało się, że zabrakło jednego średnika.", FileName = "meme_03.png" },
        new() { Id = "meme_04", Title = "Sprawdzian z Matmy w s. 100", Caption = "Nauczyciel: to było na poprzedniej lekcji. Ja: byłem wtedy w trybie BIOS.", FileName = "meme_04.png" },
        new() { Id = "meme_05", Title = "Brak BLIKa na ZSA MAX", Caption = "Kiedy patrzysz na 15-sekundową reklamę i marzysz o ZSA MAX Rocznym (-40%) albo ZSA ULTRA All-in-One.", FileName = "meme_05.png" },
        new() { Id = "meme_06", Title = "ZSA Guardian Patrzy", Caption = "Otworzyłeś ChatGPT na 0,2 sekundy — Guardian 9.3.0 już drukuje Akt Oskarżenia.", FileName = "meme_06.png" },
        new() { Id = "meme_07", Title = "DELETE bez WHERE", Caption = "Wykonałeś DELETE FROM uczniowie bez WHERE na 3 minuty przed dzwonkiem.", FileName = "meme_07.png" },
        new() { Id = "meme_08", Title = "Długa Przerwa i Kolejka", Caption = "Przerwa trwa 20 minut, kolejka po zapiekankę w bufecie trwa 21 minut.", FileName = "meme_08.png" },
        new() { Id = "meme_09", Title = "CoinFlip 33,3% Reszka", Caption = "Nie zapisałeś projektu z INF.04, a moneta ZSA właśnie spadła na reszkę.", FileName = "meme_09.png" },
        new() { Id = "meme_10", Title = "U Mnie Działało na Localhost", Caption = "Słynne ostatnie słowa programisty przed oceną projektu w pracowni 606.", FileName = "meme_10.png" },
        new() { Id = "meme_11", Title = "Kolejka SpeedThrottle", Caption = "Plan Darmowy: otwierasz Notatnik i jesteś 412. w kolejce do procesora.", FileName = "meme_11.png" },
        new() { Id = "meme_12", Title = "Zaciskarka RJ-45 T568B", Caption = "Pomarańczowo-biały, pomarańczowy... i znów wtyczka do kosza w s. 600.", FileName = "meme_12.png" },
        new() { Id = "meme_13", Title = "Wiadomość Librus w Niedzielę", Caption = "Niedziela 21:45 — powiadomienie z Librusa skraca weekend o połowę.", FileName = "meme_13.png" },
        new() { Id = "meme_14", Title = "CSS Wyśrodkowanie Diva", Caption = "Kiedy użyłeś 14 razy !important i div dalej ucieka poza ekran.", FileName = "meme_14.png" },
        new() { Id = "meme_15", Title = "Szkolne Wi-Fi 128 kb/s", Caption = "Ładowanie jednej strony dokumentacji trwa dłużej niż 45-minutowa lekcja.", FileName = "meme_15.png" },
        new() { Id = "meme_16", Title = "Git Push --Force na Main", Caption = "Poprawiłeś literówkę w README i skasowałeś 3 tygodnie pracy zespołu.", FileName = "meme_16.png" },
        new() { Id = "meme_17", Title = "Tarcza Anty-Kontraktowa", Caption = "Gdy Guardian łapie Cię na Poki, ale w plecaku masz ostatnią Tarczę ZSA.", FileName = "meme_17.png" },
        new() { Id = "meme_18", Title = "Piekielny Plan Lekcji", Caption = "W ankiecie wpisałeś, że nie lubisz matematyki — teraz masz 20 godzin dziennie!", FileName = "meme_18.png" },
        new() { Id = "meme_19", Title = "uTorrent Bez ZSA MAX", Caption = "Chciałeś pobrać ISO Linuxa przez qBittorrent — Guardian wjechał z -60 pkt.", FileName = "meme_19.png" },
        new() { Id = "meme_20", Title = "ZSA MAX / ULTRA Immunitet", Caption = "Cała pracownia ma ekran do góry nogami, a Ty z ZSA MAX lub ULTRA spokojnie pijesz kawę.", FileName = "meme_20.png" }
    };

    public static AdCopy GetRandomAd(bool forceHackerM = false, Random? rng = null)
    {
        rng ??= Random.Shared;
        var hackerAds = Ads.Where(a => string.Equals(a.Template, "hacker_m", StringComparison.OrdinalIgnoreCase)).ToList();
        var normalAds = Ads.Where(a => !string.Equals(a.Template, "hacker_m", StringComparison.OrdinalIgnoreCase)).ToList();

        if (hackerAds.Count > 0 && (forceHackerM || rng.NextDouble() < 0.14))
        {
            return hackerAds[rng.Next(hackerAds.Count)];
        }

        if (normalAds.Count > 0)
        {
            return normalAds[rng.Next(normalAds.Count)];
        }

        return Ads[rng.Next(Ads.Count)];
    }

    public static IReadOnlyList<AchievementDefinition> Achievements { get; } = new List<AchievementDefinition>
    {
        new() { Id = "first_exam", Title = "Pierwszy Zaliczeniec", Description = "Zdaj swój pierwszy egzamin w ZSA OS 9.3.0.", Icon = "graduation" },
        new() { Id = "exam_master", Title = "Mistrz INF.03 / INF.04", Description = "Zdaj 5 egzaminów bez pomocy AI.", Icon = "award" },
        new() { Id = "ad_viewer", Title = "Cierpliwy Widz", Description = "Obejrzyj 5 reklam ZSA do końca odliczania.", Icon = "tv" },
        new() { Id = "news_junkie", Title = "Czytelnik ZSA TV", Description = "Zapoznaj się z 5 komunikatami ZSA NEWS.", Icon = "news" },
        new() { Id = "first_merch", Title = "Pierwszy Zakup", Description = "Kup dowolny przedmiot w ZSA Market.", Icon = "market" },
        new() { Id = "collector", Title = "Kolekcjoner MANS", Description = "Posiadaj co najmniej 5 przedmiotów z ZSA Market.", Icon = "gift" },
        new() { Id = "vip_member", Title = "Elita ZSA Premium", Description = "Aktywuj status ZSA Premium, ZSA MAX lub ZSA ULTRA.", Icon = "crown" },
        new() { Id = "gamer", Title = "Legalny Gracz", Description = "Zagraj w zatwierdzoną grę w ZSA Hub.", Icon = "games" },
        new() { Id = "all_games", Title = "Właściciel Salonu Gier", Description = "Odblokuj wszystkie 5 gier ZSA.", Icon = "games" },
        new() { Id = "shield_owner", Title = "Przezorny Zawsze Ubezpieczony", Description = "Kup Tarczę Anty-Kontraktową.", Icon = "shield" },
        new() { Id = "contract_signed", Title = "Oficjalny Sygnatariusz", Description = "Podpisz swój pierwszy Kontrakt Lojalnościowy ZSA.", Icon = "contract" },
        new() { Id = "redemption_hero", Title = "Odkupienie Win", Description = "Ukończ Quest Odkupienia i zdobądź 60-min przepustkę.", Icon = "sparkles" },
        new() { Id = "rich_student", Title = "Krezus ze Sklepiku", Description = "Zgromadź co najmniej 500 ZSA Coinów.", Icon = "coin" },
        new() { Id = "high_rank", Title = "Technik Programista", Description = "Osiągnij 400 punktów w Dzienniku ZSA.", Icon = "code" },
        new() { Id = "director", Title = "Dyrektor Generalny ZSA", Description = "Osiągnij najwyższą rangę 1500 punktów!", Icon = "star" },
        new() { Id = "gold_theme", Title = "Złoty Standard", Description = "Przełącz wygląd ZSA OS 9.3.0 na motyw Gold VIP.", Icon = "sparkles" },
        new() { Id = "ambasador_usb", Title = "Ambasador ZSA", Description = "Podzieliłeś się instalatorem ZSA OS 9.3.0 na pendrive ze znajomym!", Icon = "usb" },
        new() { Id = "wheel_winner", Title = "Szczęściarz z Przerwy", Description = "Zakręciłeś Kołem Fortuny ZSA!", Icon = "wheel" },
        new() { Id = "librus_connected", Title = "Połączony z Librus", Description = "Zsynchronizuj swoją klasę, plan lekcji i Terminarz z Librus Synergia.", Icon = "calendar" },
        new() { Id = "terminarz_planner", Title = "Mistrz Terminarza", Description = "Dodaj lub zalicz sprawdzian w szkolnym Terminarzu ZSA OS 9.3.0.", Icon = "clock" },
        new() { Id = "event_ernest", Title = "Przełamanie Rygoru 603", Description = "Pokonaj zaporę Mister E. w tajnym evencie Hakera M.", Icon = "shield" },
        new() { Id = "event_agent_p", Title = "Wyzwoliciel Sali 603", Description = "Zakończ rytuał Agenta P. w tajnym evencie ZSA OS 9.3.0.", Icon = "skull" },
        new() { Id = "event_wolodymyr", Title = "Nowy Architekt ZSA", Description = "Przejmij rdzeń ZSA-NT 9.3.0 pokonując Mister W.", Icon = "zap" },
        new() { Id = "event_secret_hacker", Title = "Sojusznik Hakera M.", Description = "Odszyfruj log #042 i wykonaj sekretny Protocol Zero u boku Hakera M.", Icon = "terminal" },
        new() { Id = "update_survivor", Title = "Ocalały z Aktualizacji", Description = "Przetrwaj Bardzo Ważną Aktualizację ZSA OS 9.3.0 i przeczytaj raport w ZSA 24.", Icon = "award" }
    };

    public static CatalogSnapshot CreateCatalogSnapshot() => new()
    {
        Merch = MerchItems.ToList(),
        Games = Games.ToList(),
        Achievements = Achievements.ToList(),
        Memes = MemeCatalog.ToList()
    };
}
