using System.Net.Http;
using System.Xml.Linq;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Content;

public sealed record SatiricalBroadcastEntry(
    string Category,
    string Title,
    string SceneHint = "studio",
    string LocationTag = "ŁOMŻA • STUDIO ZSA24",
    string InterviewQuote = "",
    string InterviewSpeaker = "");

public static class NewsBank
{
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(4)
    };

    static NewsBank()
    {
        SharedHttp.DefaultRequestHeaders.UserAgent.ParseAdd("ZsaOs/9.4.0 (+https://zsa.local)");
    }

    public static IReadOnlyList<SatiricalBroadcastEntry> SatiricalBroadcasts { get; } = new List<SatiricalBroadcastEntry>
    {
        // =========================================================================
        // 1. ROOM 603 (26) — Legendarny rygor Mister E. + Tajny Kult Agenta P.
        // =========================================================================
        new("SALA 603 • ALERT", "Zastępstwo z Mister E. w s. 603 pobiło światowy rekord ciszy: 0,0 dB przez pełne 45 minut!", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Poniedziałek, 5. lekcja w s. 603: uczeń mrugnął zbyt głośno — Mister E. spojrzał znad okularów i zapadła cisza absolutna.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Na 6. piętrze AT MANS w Łomży uczniowie stają na baczność, gdy tylko usłyszą kroki zbliżające się do s. 603.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Mister E. w s. 603 wykrył wibrację telefonu w trybie samolotowym przez dwie warstwy plecaka i ścianę nośną.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "IMGW Łomża ostrzega: w poniedziałek o 11:50 w okolicach s. 603 ciśnienie atmosferyczne rośnie o 400 hPa.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Klasa {CLASS} przeprowadziła ćwiczenia ewakuacyjne z telefonów przed wejściem do s. 603 — czas: 1,4 sekundy.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "W s. 603 nawet długopis klika wyłącznie po pisemnym wniosku złożonym w dwóch egzemplarzach.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Naukowcy z Łomży badają fenomen s. 603: podczas zastępstwa z Mister E. zegar ścienny zwalnia o 37%.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Długa przerwa 11:30–11:50 w poniedziałek oficjalnie przemianowana na „20 minut modlitwy przed s. 603”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "W s. 603 jeden uczeń odważył się kichnąć — następnego dnia sam zapisał się na dodatkową matematykę w s. 100.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Mister E. ogłosił nową skalę hałasu w s. 603: od „idealna próżnia kosmiczna” do „natychmiastowa uwaga w Librusie”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Po 45 minutach w s. 603 klasa {CLASS} ma tak prosty kręgosłup, że fizjoterapeuci z Łomży są bezrobotni.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • RYGOR", "Świadkowie donoszą: w s. 603 podczas lekcji z Mister E. słychać było pracę dysku SSD z sąsiedniej s. 606.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Sensacja po zmroku! W s. 603 odkryto idealny okrąg z kabli patch-cord RJ-45 — tropy prowadzą do Tajnego Kultu Agenta P.!", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Nocna zmiana ochrony słyszała zza drzwi s. 603 chóralne śpiewy: `SELECT * FROM dusza WHERE sala = 603;`!", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Tajemnicza postać w kapturze opuściła s. 603 o 21:37 ze złotym pendrivem 256 GB — eksperci: „To na pewno Agent P.”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "W s. 603 znaleziono ołtarzyk ze starych monitorów CRT wyświetlających zielony napis „CHWAŁA AGENTOWI P.”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Kult Sali 603 zaprzecza plotkom o czarnej magii: „My tylko kompilujemy C# przy świetle świec z diod LED”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Na tablicy w s. 603 pojawił się zagadkowy diagram sieciowy w kształcie pentagramu RJ-45 — podpis: „A.P.”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Archiwum X AT MANS Łomża bada, czemu router w s. 603 nadaje ukrytą sieć Wi-Fi o nazwie `AGENT_P_MAINFRAME`.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Członkowie Tajnego Kultu 603 rozpoznają się na korytarzu po haśle: „Czy zacisnąłeś dziś T568B?” — „Zawsze dla Agenta P.”.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Pod ławką nr 4 w s. 603 odkryto pergamin z instrukcją rytuału przywracania skasowanej bazy bez backupu.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Agent P. rzekomo zostawił w s. 603 tajną dyskietkę 3,5 cala — nikt w {CLASS} nie wie, do czego ją włożyć.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Legenda 6. piętra: kto trzy razy wyszepcze „Agent P.” przed drzwiami s. 603, temu kompiluje się projekt bez warningów.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("TAJNY KULT 603", "Kamera na 6. piętrze zarejestrowała pięć osób niosących switch Cisco do s. 603 w rytualnej procesji.", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),
        new("SALA 603 • ALERT", "Nawet Tajny Kult Agenta P. odwołuje swoje rytuały w poniedziałek o 11:50 — nikt nie zadziera z Mister E. w s. 603!", "room603", "ŁOMŻA • SALA 603 • STREFA SPECJALNA"),

        // =========================================================================
        // 2. SCHEDULE_LIVE (18) — Prawdziwy plan lekcji {CLASS} (AT MANS Łomża)
        // =========================================================================
        new("PLAN {CLASS}", "Wtorkowy maraton kodowania {CLASS}: 4 lekcje programowania w s. 606 z krótkim oddechem na Edukacji Obywatelskiej w s. B1!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Poniedziałek {CLASS} to test przetrwania: 10 lekcji od 08:00 do 16:45 — od s. 606 przez s. 603 aż z powrotem do s. 606!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Środa ulubionym dniem {CLASS}: start dopiero na 3. lekcji o 09:50 z podwójnym angielskim w s. C06!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Czwartkowy rajd po całym budynku AT MANS: Chemia w s. Lab5 -> Inf. rozsz. w s. 308 -> Geografia s. 207 -> s. 606 -> s. 100 -> s. 600!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Piątek w {CLASS} zaczyna się z przytupem: Webowe i Mobilne w s. 509, potem Historia w s. Hist i dwa razy WF w s. H2!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Długa przerwa 11:30–11:50 trwa równe 20 minut — statystyczny uczeń {CLASS} spędza 18 z nich w kolejce do bufetu.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Na 10. lekcji w poniedziałek w s. 606 (16:00–16:45) mózgi {CLASS} przechodzą na zasilanie awaryjne z kofeiny.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Zespół ratunkowy gotowy: po 4. lekcji WF-u w s. H3 klasa {CLASS} ma tylko 20 minut, by dotrzeć żywa na zastępstwo w s. 603!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Poniedziałkowy hiszpański na 2. lekcji w s. 306: jedyny moment w tygodniu, gdy `¡Hola!` zastępuje `Console.WriteLine`.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Środowa Fizyka na 6. lekcji w s. D1 udowadnia, że grawitacja działa najsilniej na powieki po 12:40.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Piątkowa 9. lekcja (Język angielski zawodowy w s. 502): {CLASS} uczy się mówić „I need weekend” w trzech dialektach IT.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Dwukrotna Matematyka w poniedziałek w s. 100 (6. i 8. lekcja) przedzielona polskim w s. 505 — kanapka z delty i Mickiewicza!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Wtorek kończy się już po 5. lekcji o 12:35! {CLASS} opuszcza s. 606 w tempie przekraczającym prędkość dźwięku.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Czwartkowa Chemia o 08:00 w s. Lab5: pierwsza reakcja egzotermiczna to zetknięcie zaspanych oczu ze światłem świetlówek.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Pracownia baz danych w s. 308 (poniedziałek 9. i środa 7. lekcja) — ulubione miejsce zapytań `SELECT * FROM przerwa`.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Piątkowa Biologia w s. 504 na 8. lekcji bada niezwykły gatunek: ucznia {CLASS}, który przetrwał dwa WF-y w s. H2.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "Zajęcia z wychowawcą w poniedziałek: o 09:50 w s. 104 jeszcze spokojnie, ale o 11:50 w s. 603 zaczyna się szkoła przetrwania!", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),
        new("PLAN {CLASS}", "W czwartek na 6. lekcji w s. 600 klasa {CLASS} testuje, czy komputery zniosą jeszcze jeden projekt po maratonie w s. 606.", "schedule_live", "ŁOMŻA • PLAN {CLASS}"),

        // =========================================================================
        // 3. mZSA LEGITYMACJA & LIBRUS (22) — mLegitymacja, pieczątki, alerty Librus
        // =========================================================================
        new("mZSA LEGITYMACJA", "Nowy hologram w mZSA Legitymacji błyszczy tak mocno, że konduktor w autobusie MPK Łomża założył okulary przeciwsłoneczne!", "studio", "ŁOMŻA • mZSA CENTRUM"),
        new("mZSA LEGITYMACJA", "Fałszywi inspektorzy hologramów na korytarzu przy s. 104! Pamiętaj: prawdziwa mZSA ma animowanego orła i numer ZSA/2026/{CLASS}.", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("LIBRUS PILNE", "Powiadomienie z Librusa „Zastępstwo: sala 603” wywołało natychmiastowy wzrost tętna w całej klasie {CLASS} o 65 BPM!", "room603", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("LIBRUS PILNE", "Librus Synergia zablokował się o 15:02, bo 400 uczniów jednocześnie sprawdzało, czy wpadła ocena z matematyki z s. 100.", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Uczniowie {CLASS} chwalą się cyfrową pieczątką mZSA na 2026 rok — ponoć daje +10% zniżki na szacunek w kolejce do bufetu.", "cafeteria", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "ZSA Guardian 3.0 oficjalnie na białej liście: Librus i Synergia są w 100% legalne — nawet podczas lekcji w s. 606!", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Tryb prywatności w mZSA Legitymacji (maskowanie danych) zdał egzamin: nawet kolega z ławki obok nie podejrzy numeru karty!", "studio", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Wiadomość w Librusie od wychowawcy o treści „Proszę o uwagę w poniedziałek” skróciła weekend {CLASS} o 40%.", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Ktoś próbował odbić mZSA Legitymację o czytnik w bufecie zamiast karty płatniczej — terminal wyświetlił „+5 pkt zachowania”.", "cafeteria", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Rekord w AT MANS Łomża: uczeń odebrał komunikat w Librusie po 0,4 sekundy od wysłania — szybciej niż serwer zapisał logi.", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Akademickie Technikum MANS w Łomży bije rekordy cyfryzacji: 98% klasy {CLASS} ma mZSA Legitymację gotową pod jednym kliknięciem!", "studio", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Najstraszniejsze 4 słowa w historii polskiej edukacji: „Masz nową wiadomość Librus” wysłane w niedzielę o 21:45.", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Klasowy kolekcjoner pieczątek w mZSA domaga się wersji VIP ze złotym podpisem Pana ZSA i certyfikatem INF.03.", "studio", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Szok na 6. piętrze: w Librusie pojawiła się pochwała za ciszę w s. 603 — uczniowie robią zrzuty ekranu na pamiątkę!", "room603", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Afera przy wejściu do szkoły: uczeń pokazał mZSA Legitymację z awatarem pingwina i bez problemu przeszedł przez bramkę!", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("LIBRUS PILNE", "Aktualizacja Librusa na telefonie: dźwięk powiadomienia o nowej ocenie z fizyki w s. D1 brzmi teraz jak syrena alarmowa.", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Asystent ZAS przypomina: mZSA Legitymacja służy do dumnego reprezentowania klasy {CLASS}, a nie do omijania kolejki po tosty!", "cafeteria", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Frekwencja {CLASS} w środy o 09:50 w s. C06 wynosi 100% — Librus podejrzewa błąd w bazie danych.", "schedule_live", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Kod QR na mZSA Legitymacji po zeskanowaniu nie zdradza sekretów — wyświetla tylko „LEGALNY PROGRAMISTA AT MANS ŁOMŻA”.", "studio", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Uczniowie {CLASS} złożyli petycję o tryb „Nie pokazuj ocen z matematyki w s. 100 przed obiadem” w Librusie.", "studio", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("mZSA LEGITYMACJA", "Kontroler biletów w Łomży zachwycony animowaną flagą w mZSA: „Panie, w tym technikum to nawet legitymacja ma 60 FPS!”.", "studio", "ŁOMŻA • mZSA CENTRUM"),
        new("LIBRUS PILNE", "Alert z Librusa: „Odwołana 10. lekcja w poniedziałek” okazał się niestety tylko snem jednego z uczniów na polskim w s. 505.", "schedule_live", "ŁOMŻA • LIBRUS SYNERGIA"),

        // =========================================================================
        // 4. STUDIO (32) — Pilne dekretacje AT MANS Łomża, Wi-Fi, CKE i INF.03
        // =========================================================================
        new("ZSA PILNE", "Dyrekcja AT MANS w Łomży ogłasza: obecność na pierwszej lekcji o 08:00 w s. 606 liczona jest jako osiągnięcie sportowe.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("INF.03", "CKE rozważa dodanie pytania: „Dlaczego mój CSS działa w Firefoxie, a w Chrome w s. 606 płacze?”.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("SZKOLNE WI-FI", "Hasło do szkolnego Wi-Fi w Łomży zmienione z `MANS1234` na `MANS12345` — eksperci cyberbezpieczeństwa biją brawo.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("SZKOLNE WI-FI", "Szkolne Wi-Fi osiągnęło dziś zawrotną prędkość 128 kb/s — wystarczyło na załadowanie jednej czwartej obrazka.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("SZKOLNE WI-FI", "Administrator sieci AT MANS ogłasza sukces: po restarcie routera ping spadł z 999 ms do stabilnych 420 ms!", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("SZKOLNE WI-FI", "Nowa teoria fizyczna z s. D1: szkolne Wi-Fi przyspiesza tylko wtedy, gdy dzwonek kończy przerwę.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA OS 9.4.0", "ZSA OS 9.4.0 AT MANS Łomża Edition wyprzedził Windows 95 w rankingu najbardziej charyzmatycznych pulpitów na Podlasiu.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA TV", "Redakcja ZSA NEWS TV Łomża dementuje plotki: nasz pasek informacyjny nie jest zasilany chomikiem w kołowrotku.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("EGZAMIN", "Próbny INF.03 w s. 606: 87% uczniów zapomniało zamknąć tag `</table>`, ale strona i tak „jakoś wygląda”.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("EGZAMIN USTNY", "Cytat dnia z odpowiedzi w s. 308: „Router działa w warstwie trzeciej, bo ma trzy antenki”.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("HTML5", "Komisja Estetyki AT MANS zakazała używania Comic Sans w projektach zaliczeniowych pod groźbą -20 pkt.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("WCAG", "Żółty tekst na białym tle przegrał walkę z audytem dostępności w s. 509 — autor dostał uwagę i okulary.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("MATEMATYKA", "Delta ujemna w s. 100 po raz kolejny uratowała klasę {CLASS} przed liczeniem dwóch pierwiastków.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ANGIELSKI IT", "Słowo „deprecated” oficjalnie najczęściej błędnie wymawianym terminem na angielskim zawodowym w s. 502.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA MARKET", "Gwałtowny wzrost popytu na Tarczę Anty-Kontraktową przed tygodniem niezapowiedzianych kartkówek w s. 100!", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA MARKET", "Nowość w ZSA Market: „Zwolnienie z 1 Egzaminu Startowego” wyprzedaje się szybciej niż drożdżówki na długiej przerwie!", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA MARKET", "Pluszak Pingwin ZSA wyprzedany w 3 minuty po ogłoszeniu wyników próbnego egzaminu zawodowego w Łomży!", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA PREMIUM", "Posiadacze motywu Gold Obsidian zgłaszają +30% do pewności siebie podczas wywołania do tablicy w s. 100.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("DZIENNIK", "Nowa ranga „Dyrektor Generalny ZSA” wymaga 1500 pkt — pierwsi śmiałkowie z {CLASS} są już w połowie drogi.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("KOŁO FORTUNY", "Koło Fortuny ZSA nie zna litości: trzy osoby z rzędu trafiły na „Błyskawiczną Kartkówkę!” z INF.03.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("KOŁO FORTUNY", "Podatek Szkolny (-15 pkt) z Koła Fortuny trafił na skarbnika klasy {CLASS} — ironia losu w czystej postaci.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("KOŁO FORTUNY", "Szczęściarz z {CLASS} wylosował Tarczę Anty-Kontraktową dokładnie 30 sekund przed przypadkowym kliknięciem w ChatGPT!", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("REKLAMY", "Nowy algorytm ZSA Ads dobiera reklamy z 99,9% precyzją: zawsze gdy masz zminimalizować okno w s. 606.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA EMPIRE", "Gracz z {CLASS} wyklikał w ZSA Empire Clicker miliard coinów — Narodowy Bank ZSA w Łomży bada inflację.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("KLASA 1AT", "Pierwszoklasiści pytają, czy w samym HTML-u można zaprogramować grę 3D z multiplayerem w 15 minut.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("MATURZYŚCI", "Starsze roczniki wspominają piękne czasy, gdy jeszcze nie wiedziały, co oznacza błąd `418 I'm a teapot`.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("PROJEKTOR", "Projektor w s. 207 wyświetla kolor niebieski jako fioletowy — samorząd nazywa to „trybem retro VIP”.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("DEKRET", "Rada Pedagogiczna AT MANS rozważa wprowadzenie trybu Dark Mode na tablicach kredowych dla ochrony oczu.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("QUEST", "Coraz więcej uczniów wybiera legalny Quest Odkupienia zamiast nielegalnych partyjek na Poki w s. 600.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ASYSTENT ZAS", "Wtyczka ZAS nauczyła się rozpoznawać prośby „otwórz mi CrazyGames” i odpowiada soczystym wykładem o dyscyplinie!", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("HISTORIA", "Na lekcji historii w s. Hist padło pytanie, czy Windows XP zalicza się już do epoki starożytnej.", "studio", "ŁOMŻA • STUDIO ZSA24"),
        new("ZSA NEWS", "Koniec tygodnia coraz bliżej! Redakcja ZSA OS Łomża życzy stabilnych commitów i zielonych testów jednostkowych.", "studio", "ŁOMŻA • STUDIO ZSA24"),

        // =========================================================================
        // 5. CORRIDOR (24) — Korytarze AT MANS Łomża (piętra 1-6, H2, H3, szatnia)
        // =========================================================================
        new("KORYTARZ", "Tłok przed salą gimnastyczną s. H2 po plotce, że dzisiaj gramy w siatkówkę zamiast biegać na czas.", "corridor", "ŁOMŻA • HALA H2 / H3"),
        new("SZKOLNY DZWONEK", "Dzwonek na przerwę spóźnił się o 4 sekundy — samorząd AT MANS zapowiada oficjalną notę dyplomatyczną.", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("SZATNIA", "Tajemniczy worek na WF przy s. H3 czeka na właściciela od jesieni 2023 roku — zdążył wykształcić własny ekosystem.", "corridor", "ŁOMŻA • SZATNIA H3"),
        new("PRZERWA 5 MIN", "Szturm na schody AT MANS: {CLASS} próbuje dotrzeć z s. Lab5 na 6. piętro do s. 606 w 300 sekund. Fizyka kapituluje.", "corridor", "ŁOMŻA • KLATKA SCHODOWA"),
        new("DYŻURNY", "Dyżurny klasy {CLASS} zgłosił zaginięcie markera, gąbki oraz trzech klawiszy `Ctrl` z drugiego rzędu w s. 606.", "corridor", "ŁOMŻA • 6. PIĘTRO"),
        new("DYŻURNY", "Dyżurny melduje sukces: wszystkie krzesła pod biurkami w s. 509, żaden kabel HDMI nie został „pożyczony”!", "corridor", "ŁOMŻA • 5. PIĘTRO"),
        new("SZKOLNE WI-FI", "Zasięg Wi-Fi na 6. piętrze znika dokładnie 15 centymetrów przed wejściem do s. 606 i s. 603.", "corridor", "ŁOMŻA • 6. PIĘTRO"),
        new("SZKOLNE WI-FI", "Legenda głosi, że przy oknie obok s. 308 da się złapać 3 kreski Wi-Fi przy bezchmurnym niebie nad Łomżą.", "corridor", "ŁOMŻA • 3. PIĘTRO"),
        new("KORYTARZ", "Nieznany sprawca ustawił dzwonek szkolny w remiksie techno — nawet przy s. 104 ktoś przytupywał do rytmu.", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("KORYTARZ", "Zaginięcie pojedynczego buta na zmianę w szatni przy s. H2 zakwalifikowano jako sprawę dla Archiwum X ZSA.", "corridor", "ŁOMŻA • SZATNIA H2"),
        new("FLAPPY KANAPKA", "Turniej w Flappy Kanapka pod oknem obok s. 505 przerwał dopiero bezlitosny dzwonek na język polski.", "corridor", "ŁOMŻA • 5. PIĘTRO"),
        new("AMBASADOR USB", "Kolejny pendrive opuścił s. 308 z oficjalnym pakietem ZSA OS 9.4.0 — sieć Ambasadorów ZSA w Łomży rośnie w siłę!", "corridor", "ŁOMŻA • AMBASADOR ZSA"),
        new("AMBASADOR USB", "Rekord dnia: jeden pendrive 32 GB odwiedził dziś s. 606, s. 509 i s. 600, rozdając 120 ZSA Coinów premii!", "corridor", "ŁOMŻA • AMBASADOR ZSA"),
        new("AMBASADOR USB", "Uczeń klasy {CLASS} zdobył odznakę Ambasadora ZSA jeszcze przed drugą przerwą — pendrive świeci z dumy.", "corridor", "ŁOMŻA • AMBASADOR ZSA"),
        new("AMBASADOR USB", "Bezpieczne dzielenie się ZSA OS 9.4.0 na USB bije rekordy popularności — zero magii, 100% zgody użytkownika!", "corridor", "ŁOMŻA • AMBASADOR ZSA"),
        new("KORYTARZ", "Tablica ogłoszeń zaktualizowana: kartka „Zastępstwo za 9. lekcję — wolne” przyciągnęła tłum większy niż koncert.", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("KORYTARZ", "Ktoś podłączył głośnik Bluetooth na parterze koło s. 100 i puścił dźwięk ładowania Windows XP — pół szkoły zamarło.", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("SCHODY", "Korek na schodach na 6. piętro: po wejściu z parteru do s. 606 uczniowie żądają zaliczenia z WF-u w s. H3.", "corridor", "ŁOMŻA • SCHODY NA 6. PIĘTRO"),
        new("KORYTARZ", "Tajemnicza kreda unosiła się przez 3 sekundy w powietrzu przed s. 207 — świadkowie winią przeciąg z geografii.", "corridor", "ŁOMŻA • 2. PIĘTRO"),
        new("ZSA GRY", "Nowy rekord w ZSA Corridor Runner: 9420 punktów bez żadnego ostrzeżenia od Guardiana i bez wpadnięcia na dyrektora!", "corridor", "ŁOMŻA • KORYTARZ PARTER"),
        new("SZATNIA", "W szatni odnaleziono ładowarkę do Nokii 3310 — muzeum techniki w Łomży już składa ofertę zakupu.", "corridor", "ŁOMŻA • SZATNIA"),
        new("KORYTARZ", "Alarm fałszywy: krzyk „IDZIE!” na 6. piętrze dotyczył tylko dostawcy pączków, nie kontroli przed s. 603.", "corridor", "ŁOMŻA • 6. PIĘTRO"),
        new("KORYTARZ", "Przed s. B1 na Edukacji Obywatelskiej wybuchła gorąca debata, czy przerwa 5-minutowa łamie prawa człowieka.", "corridor", "ŁOMŻA • SKRZYDŁO B"),
        new("KORYTARZ", "Uczniowie wracający z s. C06 po podwójnym angielskim przez godzinę odpowiadają nauczycielom wyłącznie „Yes, sure”.", "corridor", "ŁOMŻA • SKRZYDŁO C"),

        // =========================================================================
        // 6. CAFETERIA (22) — Bufet AT MANS Łomża, zapiekanki, automat z kawą
        // =========================================================================
        new("BUFET SZKOLNY", "Sensacja na długiej przerwie 11:30–11:50: zapiekanki z serem zniknęły szybciej niż pamięć RAM w Google Chrome.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("KAWA", "Automat z kawą na parterze osiągnął samoświadomość i grzecznie prosi o 3 złote w równych monetach.", "cafeteria", "ŁOMŻA • AUTOMAT Z KAWĄ"),
        new("BUFET SZKOLNY", "Licytacja ostatniego pączka z różą przerodziła się w mini-giełdę papierów wartościowych — cena osiągnęła 12 zł.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("INFLACJA BUFETOWA", "Indeks Zapiekanki ZSA w Łomży wzrósł o 50 groszy — {CLASS} żąda waloryzacji kieszonkowego o wskaźnik CPI.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Ktoś poprosił w bufecie o „tost z podwójnym serem bez przypalenia” — pani z okienka uśmiechnęła się tajemniczo.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("KAWA", "Automat z kawą ogłosił strajk włoski: wydaje kubeczek, miesza powietrze i każe dopłacić za mleko.", "cafeteria", "ŁOMŻA • AUTOMAT Z KAWĄ"),
        new("BUFET SZKOLNY", "Dyplomacja pierogowa: dwie klasy zawarły pokój na długiej przerwie po sprawiedliwym podziale porcji.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Drożdżówka z budyniem zniknęła o 09:41 — naukowcy z s. Lab5 badają, czy kiedykolwiek naprawdę istniała.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Rekord kolejki do bufetu: ogonek sięgał od okienka aż pod s. 100, z własnym systemem biletowym.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("KAWA", "Kawa 500% z automatu na parterze przeszła testy NASA — po jednym łyku słyszysz kolory i kompilujesz w głowie.", "cafeteria", "ŁOMŻA • AUTOMAT Z KAWĄ"),
        new("BUFET SZKOLNY", "Pani z bufetu wprowadziła płatność zbliżeniową — średni czas zakupu hot-doga spadł o 42%.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Afera keczupowa: dozownik wystrzelił z mocą 4 barów, malując białą koszulę na barwy flagi ZSA.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "W menu dnia pojawiła się „bułka fit z rukolą” — do godziny 14:00 nikt nie odważył się jej tknąć.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("KAWA", "Uczeń z {CLASS} wrzucił do automatu 5 złotych i dostał dwie herbaty cytrynowe oraz filozoficzną radę życiową.", "cafeteria", "ŁOMŻA • AUTOMAT Z KAWĄ"),
        new("BUFET SZKOLNY", "Ktoś próbował zapłacić w bufecie ZSA Coinami — pani z okienka odparła, że przyjmuje tylko PLN i pochwały.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("KOŁO FORTUNY", "Sensacja na długiej przerwie: uczeń wykręcił +120 ZSA Coinów w Kole Fortuny i natychmiast postawił kawę całej ławce!", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Tosty z pieczarkami wróciły do oferty po trzech tygodniach nieobecności — pod bufetem odpalono konfetti.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Tajemnicza kanapka z jajkiem została zapomniana na stoliku i po dwóch lekcjach zyskała status obywatela honorowego.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "Mikrofalówka w pokoju socjalnym piszczy głośniej niż alarm przeciwpożarowy — słychać ją aż w s. 505.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("BUFET SZKOLNY", "ZSA Market ogłasza: „Tost z serem” z bufetu nadal nie ma konkurencji w kategorii najlepszego boosta przed INF.03.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),
        new("KAWA", "W poniedziałek przed 9. i 10. lekcją w s. 308 i s. 606 automat z kawą pracuje na czerwonym polu obrotomierza.", "cafeteria", "ŁOMŻA • AUTOMAT Z KAWĄ"),
        new("BUFET SZKOLNY", "Klasa {CLASS} zjadła wszystkie pączki zanim skończyła się przerwa po WF-ie w s. H2 — inne klasy zgłaszają protest.", "cafeteria", "ŁOMŻA • BUFET AT MANS"),

        // =========================================================================
        // 7. LAB204 (32) — Pracownie AT MANS: s. 606, s. 509, s. 308, s. 600, s. Lab5
        //    (SceneHint = "lab204" zachowany dla pełnej kompatybilności z TV studio!)
        // =========================================================================
        new("PRACOWNIA 606", "Sala 606 bije rekord Podlasia: 16 komputerów uruchomiło Visual Studio i XAMPP jednocześnie bez wybuchu zasilacza!", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("DRUKARKA", "Szok w całym kraju: szkolna drukarka sieciowa w s. 606 wydrukowała dokument za PIERWSZYM razem!", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("DRUKARKA", "Drukarka przy s. 308 znów zgłasza „Brak papieru w tacy 2” mimo pełnej ryzy A4 i błagań klasy {CLASS}.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("BAZY DANYCH", "Dramat w s. 308: ktoś wykonał `DELETE FROM produkty` bez `WHERE` na 5 minut przed dzwonkiem!", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("SIECI LAN", "Uczeń w s. 600 zacisnął wtyczkę RJ-45 w standardzie T568B za pierwszym razem — koledzy ustawili się po autograf!", "lab204", "ŁOMŻA • PRACOWNIA 600"),
        new("SIECI LAN", "Tajemniczy kabel RJ-45 w s. 308 okazał się niepodłączony od 2021 roku — nikt niczego nie zauważył.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("PROGRAMOWANIE", "Średnik zaginiony w linii 42 podczas lekcji w s. 606 odnalazł się po dwóch godzinach w zupełnie innym pliku PHP.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("HUMOR IT", "Uczeń w s. 509 zamienił `=` na `==` w warunku `if` i po raz pierwszy jego formularz nie logował każdego.", "lab204", "ŁOMŻA • PRACOWNIA 509"),
        new("EGZAMIN", "Uczeń {CLASS} napisał poprawny `INNER JOIN` trzech tabel z pamięci w s. 308 — koledzy podejrzewają telepatię.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("FRONTEND", "Przełom w s. 509: uczeń wyśrodkował `div` w pionie i poziomie za pierwszym podejściem bez Googla.", "lab204", "ŁOMŻA • PRACOWNIA 509"),
        new("JAVASCRIPT", "W s. 606 widziano `NaN === NaN` zwracające `false` — uczniowie wezwali wsparcie psychologiczne.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("LINUX", "Jeden z uczniów w s. 600 uruchomił Arch Linuxa z pendrive i pochwalił się tym całej pracowni w 12 sekund.", "lab204", "ŁOMŻA • PRACOWNIA 600"),
        new("PHP", "Stary skrypt PHP 5.6 nadal działa w serwerowni AT MANS — informatycy boją się na niego nawet popatrzeć.", "lab204", "ŁOMŻA • SERWEROWNIA MANS"),
        new("SERWEROWNIA", "Temperatura w szafie rackowej osiągnęła idealne warunki do podgrzewania tostów ze szkolnego bufetu.", "lab204", "ŁOMŻA • SERWEROWNIA MANS"),
        new("CHEMIA LAB5", "W s. Lab5 na czwartkowej chemii roztwór zmienił kolor na idealny odcień pomarańczowego ZSA `#FA771D`!", "lab204", "ŁOMŻA • SALA LAB5"),
        new("KLAWIATURA", "Klawisz `F5` w pracowni baz danych s. 308 wymaga pilnej wymiany po przedegzaminacyjnym maratonie odświeżania.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("GIT", "Uczeń w s. 606 zrobił `git push --force` na główną gałąź projektu grupowego — koledzy szukają go po całej Łomży.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("CSS3", "`!important` użyty 47 razy w jednym pliku `style.css` w s. 509 — przeglądarka rozważa złożenie wypowiedzenia.", "lab204", "ŁOMŻA • PRACOWNIA 509"),
        new("SQL", "Indeks na kolumnie `id` w s. 308 przyspieszył zapytanie z 4 sekund do 0,002 sekundy — cała pracownia bije brawo.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("INF.03 MEMY", "Złota zasada s. 606: jeśli strona nie działa, wyczyść cache; jeśli nadal nie działa, zamknij `</div>`.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("INF.03 MEMY", "Uczeń w s. 308 szukał błędu w SQL przez 40 minut — okazało się, że nie włączył usługi MySQL w XAMPP.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("INF.03 MEMY", "Najkrótszy horror programisty z {CLASS}: „U mnie na localhost działało, nie wiem czemu tu nie ma bazy”.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("INF.03 MEMY", "Na próbnym INF.03 w s. 509 połowa klasy użyła `<br><br><br><br>` zamiast `margin-top` — CSS płacze w kącie.", "lab204", "ŁOMŻA • PRACOWNIA 509"),
        new("INF.03 MEMY", "Kiedy `mysqli_fetch_array` wreszcie zwraca wiersze bez `Warning`, cała s. 308 wstaje i śpiewa hymn.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("INF.03 MEMY", "Tajemnica pracowni baz danych s. 308: dlaczego kolumna `cena` zawsze kończy jako `VARCHAR(255)`?", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("PRACOWNIA 606", "Tajemniczy folder `nowy_folder_2_ostateczny_v9_FINAL` na stanowisku nr 7 w s. 606 obchodzi dziś trzecie urodziny.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("PROGRAMOWANIE", "Komentarz `// nie ruszaj tego, bo przestanie działać` oficjalnie uznany za dokumentację klasy {CLASS}.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("SPRZĘT", "Myszka kulkowa znaleziona w szafce w s. 600 została wpisana na listę zabytków techniki UNESCO.", "lab204", "ŁOMŻA • PRACOWNIA 600"),
        new("MOBILE DEV", "Emulator Androida w s. 509 pochłonął 14 GB RAM i zaczął ogrzewać całe piąte piętro budynku AT MANS.", "lab204", "ŁOMŻA • PRACOWNIA 509"),
        new("DESKTOP DEV", "W s. 606 podczas lekcji aplikacji desktopowych ktoś przez przypadek zamknął okno bez zapisania 400 linii XAML-a.", "lab204", "ŁOMŻA • PRACOWNIA 606"),
        new("PYTHON", "Wcięcie zrobione mieszanką spacji i tabulatorów w s. 308 wywołało godzinne śledztwo w grupie projektowej.", "lab204", "ŁOMŻA • PRACOWNIA 308"),
        new("GRAFIKA", "Uczeń w s. 600 eksportował logo AT MANS w 8000×8000 px jako nieskompresowany BMP — pendrive poprosił o litość.", "lab204", "ŁOMŻA • PRACOWNIA 600"),

        // =========================================================================
        // 8. INTERVIEW (28) — Anonimowe wywiady z uczniami {CLASS} (Łomża!)
        // =========================================================================
        new("WYWIAD NA ŻYWO", "Anonimowy uczeń ujawnia prawdę o zaginionych średnikach w pracowni 606.", "interview", "ŁOMŻA • PRZED SALĄ 606",
            "Ja przysięgam, ten średnik tam był minutę temu! Ktoś go chyba wyniósł na pendrive!", "UCZEŃ {CLASS} (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Sensacyjne wyznanie po próbnym egzaminie INF.03 w s. 606 — emocje sięgają zenitu.", "interview", "ŁOMŻA • PRACOWNIA 606",
            "Baza działała, PHP działało, tylko zapomniałem zapisać plik index.html przed oddaniem...", "UCZEŃ {CLASS} (WIZERUNEK ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Ocalały z poniedziałkowego zastępstwa w s. 603 przerywa milczenie!", "interview", "ŁOMŻA • 6. PIĘTRO",
            "Przez 45 minut bałem się nawet przełknąć ślinę. Mister E. słyszy nawet, jak myślisz o Instagramie.", "ŚWIADEK Z S. 603 (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Tajemniczy informator o plotkach dotyczących Tajnego Kultu Agenta P. w s. 603.", "interview", "ŁOMŻA • PRZED S. 603",
            "Widziałem ich po ósmej lekcji: ułożyli krąg z patch-cordów i skandowali jakieś zapytania SQL!", "ANONIMOWY OBSERWATOR 6. PIĘTRA"),
        new("WYWIAD NA ŻYWO", "Stały bywalec bufetu AT MANS komentuje podwyżkę cen zapiekanek z serem.", "interview", "ŁOMŻA • BUFET SZKOLNY",
            "Za 8 złotych to ja oczekuję, że ta zapiekanka sama rozwiąże mi kwerendę SQL w s. 308!", "STAŁY KLIENT BUFETU"),
        new("WYWIAD NA ŻYWO", "Dyżurny s. 308 przerywa milczenie w sprawie tajemniczego braku markerów.", "interview", "ŁOMŻA • SALA 308",
            "Markerów nie ma, gąbka sucha jak pustynia, a klawisz spacji w trzecim rzędzie żyje własnym życiem.", "DYŻURNY SALI 308 (ANONIMOWO)"),
        new("WYWIAD NA ŻYWO", "Pierwszoklasista po swojej pierwszej lekcji z języka C++ w AT MANS.", "interview", "ŁOMŻA • KORYTARZ 3. PIĘTRO",
            "Myślałem, że będziemy robić GTA 6, a przez dwie godziny walczyłem z brakującym nawiasem klamrowym.", "UCZEŃ KL. 1AT (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Świadek historycznego uruchomienia drukarki w s. 606 bez zacięcia papieru.", "interview", "ŁOMŻA • PRACOWNIA 606",
            "Wszyscy wstrzymali oddech. Kartka wyszła prosta, czysta i ciepła. Ktoś nawet zaczął klaskać.", "ŚWIADEK Z ŁAWKI PRZY OKNIE"),
        new("WYWIAD NA ŻYWO", "Ekspert klasowy od sieci LAN zdradza sekret idealnego zaciskania RJ-45.", "interview", "ŁOMŻA • PRACOWNIA 600",
            "Biało-pomarańczowy, pomarańczowy, biało-zielony... jak pomylisz kolejność, to pakiet wraca do 2005 roku.", "MISTRZ ZACISKARKI {CLASS}"),
        new("WYWIAD NA ŻYWO", "Uczeń przyłapany przez ZSA Guardiana na Poki tłumaczy swoją wersję wydarzeń.", "interview", "ŁOMŻA • BIURO DYSCYPLINY",
            "To nie było Poki! To był... eee... test wydajności silnika WebGL na pracownię webową w s. 509!", "UCZEŃ {CLASS} (WIZERUNEK ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Komentarz po przetrwaniu 10-lekcyjnego poniedziałku w {CLASS}.", "interview", "ŁOMŻA • PRZED S. 606 (16:46)",
            "Przyszliśmy jak było ciemno, wychodzimy jak jest ciemno. Mam wrażenie, że s. 606 to mój drugi meldunek.", "WETERAN PONIEDZIAŁKU {CLASS}"),
        new("WYWIAD NA ŻYWO", "Klasowy grafik komentuje projekt kolegi zrobiony w MS Paint na s. 509.", "interview", "ŁOMŻA • PRACOWNIA 509",
            "Dał Comic Sans, czerwony napis na zielonym tle i nazwał to minimalizmem. Moje oczy nadal pieką.", "GRAFIK {CLASS} (ANONIMOWO)"),
        new("WYWIAD NA ŻYWO", "Komentarz po niezapowiedzianej kartkówce z matematyki w s. 100.", "interview", "ŁOMŻA • PRZED SALĄ 100",
            "Mój mózg był jeszcze w trybie BIOS. Jakie funkcje trygonometryczne, ja ledwo pamiętam swój pin!", "UCZEŃ {CLASS} (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Posiadacz ZSA Premium VIP o luksusach motywu Gold Obsidian.", "interview", "ŁOMŻA • STREFA VIP",
            "Odkąd mam złoty kursor i zero reklam, nawet kod w s. 606 kompiluje się z większym szacunkiem.", "POSIADACZ ZSA PREMIUM VIP"),
        new("WYWIAD NA ŻYWO", "Uczeń opowiada o traumatycznym doświadczeniu z `git push --force` w s. 606.", "interview", "ŁOMŻA • PRACOWNIA 606",
            "Chciałem tylko poprawić literówkę w README, a skasowałem trzy tygodnie pracy całej grupy...", "AUTOR COMMITA (ANONIMOWO)"),
        new("WYWIAD NA ŻYWO", "Komentarz na temat prędkości szkolnego Wi-Fi podczas długiej przerwy.", "interview", "ŁOMŻA • KORYTARZ PARTER",
            "Szybciej bym ten obrazek narysował kredkami i zaniósł koledze na 6. piętro niż wysłał po Wi-Fi.", "UCZEŃ {CLASS} (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Wyznanie mistrza gry Flappy Kanapka po pobiciu rekordu AT MANS.", "interview", "ŁOMŻA • STREFA GIER",
            "Trenowałem na każdej przerwie między s. 509 a s. H2. Kiedy Guardian nie patrzy, kanapka leci jak rakieta!", "REKORDZISTA FLAPPY KANAPKA"),
        new("WYWIAD NA ŻYWO", "Właściciel zaginionego pendrive'a apeluje do społeczności AT MANS Łomża.", "interview", "ŁOMŻA • 3. PIĘTRO",
            "Oddajcie chociaż plik `projekt_ostateczny_v14.php`, pendrive możecie sobie zatrzymać!", "ZDESPEROWANY PROGRAMISTA {CLASS}"),
        new("WYWIAD NA ŻYWO", "Uczeń po wylosowaniu Błyskawicznej Kartkówki w Kole Fortuny ZSA.", "interview", "ŁOMŻA • ZSA HUB",
            "Miałem 87% szans na nagrodę, a trafiłem kartkówkę. Moje szczęście w życiu w jednym obrocie koła.", "PECHOWIEC TYGODNIA {CLASS}"),
        new("WYWIAD NA ŻYWO", "Opinia na temat komputera nr 12 przy oknie w pracowni 606.", "interview", "ŁOMŻA • PRACOWNIA 606",
            "Jak go włączysz na pierwszej lekcji, to na trzeciej jest już gotowy do otwarcia Notatnika!", "UŻYTKOWNIK STANOWISKA 12"),
        new("WYWIAD NA ŻYWO", "Tajny korespondent z ostatniej ławki o sztuce minimalizowania okien.", "interview", "ŁOMŻA • OSTATNIA ŁAWKA",
            "Mój refleks na Alt+Tab wynosi 0,08 sekundy. Szkoda tylko, że ZSA Guardian 3.0 jest jeszcze szybszy.", "SPECJALISTA ALT+TAB (ANONIMOWO)"),
        new("WYWIAD NA ŻYWO", "Komentarz po podpisaniu 6-stronicowego Kontraktu Lojalnościowego ZSA.", "interview", "ŁOMŻA • BIURO KONTRAKTÓW",
            "Przeczytałem paragraf 14 i chyba właśnie zobowiązałem się do odkurzania serwerowni w każdą środę.", "SYGNATARIUSZ KONTRAKTU #413"),
        new("WYWIAD NA ŻYWO", "Uczeń komentuje swoje podejście do pisania dokumentacji projektu w s. 509.", "interview", "ŁOMŻA • PRACOWNIA 509",
            "Kod jest samodokumentujący! A że sam nie rozumiem go po weekendzie, to już szczegół techniczny.", "PROGRAMISTA {CLASS}"),
        new("WYWIAD NA ŻYWO", "Relacja ze szturmu na bufet o 11:30 — było gorąco.", "interview", "ŁOMŻA • BUFET SZKOLNY",
            "Staliśmy w kolejce jak po bilety na finał ligi. Zdobyłem ostatnią bułkę z serem i czuję się jak zwycięzca!", "ŁOWCA BUŁEK {CLASS}"),
        new("WYWIAD NA ŻYWO", "Komentarz ucznia po zablokowaniu instalatora `SteamSetup.exe` w s. 600.", "interview", "ŁOMŻA • PRACOWNIA 600",
            "Przecież zmieniłem nazwę na `Zadanie_Historia_PDF.exe`! Skąd ten Guardian 3.0 wiedział?!", "MISTRZ KAMUFLAŻU (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Opinia fana Linuxa o pracowni 606 z systemem Windows.", "interview", "ŁOMŻA • 6. PIĘTRO",
            "ZSA OS 9.4.0 jest całkiem spoko, ale i tak przy okazji wspomnę, że w domu używam Archa.", "ENTUZJASTA LINUXA {CLASS}"),
        new("WYWIAD NA ŻYWO", "Wyznanie po zaliczeniu Questu Odkupienia i odzyskaniu honoru.", "interview", "ŁOMŻA • STUDIO ZSA24",
            "Trzy reklamy, trzy newsy i egzamin na 100% — czuję się jak nowy człowiek z legalną przepustką!", "BOHATER ODKUPIENIA {CLASS}"),
        new("WYWIAD NA ŻYWO", "Uczeń po czwartkowej chemii o 08:00 w s. Lab5.", "interview", "ŁOMŻA • PRZED S. LAB5",
            "O ósmej rano jedyny wzór chemiczny, jaki ogarniam, to C8H10N4O2 — czyli czysta kofeina!", "CHEMIK Z PRZYPADKU {CLASS}"),

        // =========================================================================
        // 9. CCTV (24) — Monitoring CAM-04, Guardian 3.0, AI, GAME_SITE, gry PC
        // =========================================================================
        new("MONITORING CCTV", "Kamera CAM-04 w s. 606 uchwyciła próbę otwarcia ChatGPT w oknie incognito na stanowisku nr 9 — alarm natychmiastowy!", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("ZSA GUARDIAN 3.0", "Guardian 3.0 zamknął kartę z Poki.com w 12 milisekund na stanowisku nr 4 w s. 509 — zero litości dla gier na lekcji!", "cctv", "ŁOMŻA • CAM-05 • SALA 509"),
        new("ZSA GUARDIAN 3.0", "Próba odpalenia CrazyGames na pracowni baz danych w s. 308 zakończyła się karą -45 pkt i wpisem w dzienniku!", "cctv", "ŁOMŻA • CAM-03 • SALA 308"),
        new("ZSA GUARDIAN 3.0", "Uczeń próbował zagrać w Eaglercraft w przeglądarce w s. 600 — Guardian 3.0 wykrył klocki zanim załadował się chunk!", "cctv", "ŁOMŻA • CAM-06 • SALA 600"),
        new("ZSA GUARDIAN 3.0", "Alarm na stanowisku nr 11 w s. 606: wykryto `Krunker.io` zamaskowane za kartą dokumentacji MDN!", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("ZSA GUARDIAN", "ZSA Guardian wykrył ucznia próbującego wpisać „napisz mi sklep PHP” w Notatniku — alarm fałszywy, ale oko czujne.", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("INSTALATORY", "ZSA Guardian przechwycił `SteamSetup.exe` przebrany za `Zadanie_Domowe_Fizyka_v2.exe` — kamuflaż spalony!", "cctv", "ŁOMŻA • GUARDIAN • INSTALATOR"),
        new("INSTALATORY", "Próba instalacji `TLauncher` w s. 606 zakończyła się natychmiastową lekcją historii o licencjach.", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("INSTALATORY", "Uczeń odpalił `OllamaSetup.exe` na komputerze z 4 GB RAM w s. 308 — wentylator poprosił o azyl polityczny.", "cctv", "ŁOMŻA • CAM-03 • SALA 308"),
        new("INSTALATORY", "Alarm w pracowni s. 509: `EpicInstaller` próbował wejść tylnymi drzwiami, ale ZSA Guardian stał na straży!", "cctv", "ŁOMŻA • CAM-05 • SALA 509"),
        new("INSTALATORY", "`DiscordSetup.exe` zatrzymany w ułamku sekundy — komunikacja na lekcji odbywa się wyłącznie przez tablicę!", "cctv", "ŁOMŻA • GUARDIAN • INSTALATOR"),
        new("INSTALATORY", "Ktoś próbował zainstalować `RiotClient` jako „sterownik do rzutnika” w s. 600 — komisja dała -40 pkt.", "cctv", "ŁOMŻA • CAM-06 • SALA 600"),
        new("INSTALATORY", "Instalator `LM-Studio` został uprzejmie wyproszony z dysku C: zanim pochłonął całą pamięć wirtualną.", "cctv", "ŁOMŻA • GUARDIAN • INSTALATOR"),
        new("INSTALATORY", "`RobloxPlayerInstaller` znów na celowniku! ZSA Market oferuje legalną Flappy Kanapkę bez ryzyka Kontraktu.", "cctv", "ŁOMŻA • GUARDIAN • INSTALATOR"),
        new("INSTALATORY", "Statystyka tygodnia: 94% przechwyconych instalatorów miało w nazwie słowo „ważne” albo „prezentacja”.", "cctv", "ŁOMŻA • GUARDIAN • MONITORING"),
        new("AI DETECTOR", "ZSA Guardian zatrzymał próbę uruchomienia lokalnego LLM-a w s. 308 — procesor dziękuje za ratunek!", "cctv", "ŁOMŻA • CAM-03 • SALA 308"),
        new("MONITORING CCTV", "CAM-04 zarejestrowała tajemniczy skrót Alt+Tab z prędkością ponaddźwiękową — DeepSeek zablokowany w 18 ms!", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("MONITORING CCTV", "Stanowisko 14 w s. 606: próba odpalenia `cs2.exe` na lekcji desktopowych. Guardian ogłasza: „Terrorists did not win”.", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("MONITORING CCTV", "Kamera CAM-05 w s. 509 wykryła ukryte okno z Minecraftem za Visual Studio Code — -50 pkt i wpis do dziennika!", "cctv", "ŁOMŻA • CAM-05 • SALA 509"),
        new("ZSA GUARDIAN 3.0", "Aktualizacja Guardian 3.0 rozpoznaje teraz 35+ serwisów AI, 35+ stron z grami i 60+ gier PC — ucieczka niemożliwa!", "cctv", "ŁOMŻA • GUARDIAN • MONITORING"),
        new("BEZPIECZEŃSTWO", "Przypomnienie z monitoringu: nigdy nie zostawiaj odblokowanego konta w s. 606, bo zyskasz tapetę z kotem.", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("MONITORING CCTV", "Próba otwarcia Perplexity pod pretekstem „szukania synonimu do słowa pętla” zakończona interwencją Guardiana.", "cctv", "ŁOMŻA • CAM-04 • SALA 606"),
        new("MONITORING CCTV", "Stanowisko nr 3 w s. 600 próbowało odpalić Valorant bez Przepustki Gier — proces zabity zanim załadowało się logo.", "cctv", "ŁOMŻA • CAM-06 • SALA 600"),
        new("MONITORING CCTV", "ZSA Guardian testuje nowy radar procesów 4.0 i zapowiada: „Żaden nielegalny launcher ani Poki nie przejdzie bez śladu!”.", "cctv", "ŁOMŻA • GUARDIAN • MONITORING"),

        // =========================================================================
        // 10. WEATHER (16) — Satiryczna prognoza pogody szkolnej AT MANS Łomża
        // =========================================================================
        new("PROGNOZA ZSA", "Prognoza dla AT MANS Łomża: 90% szans na niezapowiedzianą kartkówkę z SQL w s. 308, lokalne burze przy tablicy.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Klimat w pracowni 606: 29°C od zasilaczy komputerowych, odczuwalna 38°C podczas egzaminu praktycznego.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Uwaga na front atmosferyczny z 6. piętra — w poniedziałek o 11:50 nad s. 603 nadciąga bezwzględny wyż dyscypliny!", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Ciśnienie w klasie {CLASS} gwałtownie spada na 5 minut przed oddaniem projektu z PHP w s. 509. Zalecana kawa 500%.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Na parterze słonecznie i pachnie zapiekanką; na 6. piętrze gęsta mgła z powodu niezamkniętych tagów HTML.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Przewidywane przelotne opady pochwał dla uczniów z czystym kodem i brakiem ostrzeżeń od Guardiana 3.0.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Wiatr zmian nad Łomżą: jutro skrócone lekcje! Prawdopodobieństwo: 12%, ale nadzieja w {CLASS} umiera ostatnia.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Alert IMGW ZSA pierwszego stopnia: silne porywy stresu przed odpowiedzią ustną z fizyki w s. D1.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Temperatura w szafie serwerowej stabilne 44°C — idealna pogoda na suszenie mokrej kurtki po WF-ie w s. H2.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "W piątek po 9. lekcji w s. 502 całkowite przejaśnienia i gwałtowny wzrost poziomu endorfin w całej Łomży.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Biomet w s. 100 na matematyce dziś skrajnie niekorzystny — delta ujemna jedynym ratunkiem na przejaśnienie.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Wilgotność powietrza w szatni przy s. H3 po WF-ie przekroczyła skalę — widoczność ograniczona do 2 metrów.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Na długiej przerwie 11:30–11:50 spodziewane gwałtowne turbulencje w kolejce do bufetu. Zalecany kask i drobne.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Słoneczny wyż nad ZSA Market: dzisiaj ceny tarcz i przepustek wyjątkowo łagodne dla portfela.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "W s. Lab5 na chemii lokalne opary wiedzy — zalecane okulary ochronne i otwarte okna.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),
        new("PROGNOZA ZSA", "Prognoza długoterminowa dla AT MANS Łomża: w czerwcu 100% słońca, 0% sprawdzianów i pełna stabilność ZSA OS.", "weather", "ŁOMŻA • PROGNOZA SZKOLNA ZSA"),

        // =========================================================================
        // 11. CONTRACTS (16) — Biuro Kontraktów ZSA Łomża, statystyki roczne
        // =========================================================================
        new("KONTRAKTY ZSA", "Nowy rekord roczny podpisanych Kontraktów Lojalnościowych w AT MANS Łomża! Archiwum zamawia trzecią szafę pancerną.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Dział Prawny ZSA ogłasza: 6-stronicowy Kontrakt Lojalnościowy zyskuje nową pieczęć z gorącego wosku MANS.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Analiza grafologiczna wykazała: podpisy pod Kontraktem ZSA rysowane myszką w s. 606 są coraz bardziej artystyczne.", "contracts", "ŁOMŻA • ARCHIWUM PRAWNE MANS"),
        new("KONTRAKTY ZSA", "Klasa {CLASS} utrzymuje zero podpisanych Kontraktów od wtorku — dyrektor podejrzewa, że nie włączyli monitorów.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Raport kwartalny GUS ZSA: liczba podpisów na Kontraktach rośnie o 18,4% zawsze w tygodniu przed wystawianiem ocen.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Ktoś podpisał Kontrakt ZSA rysując uśmiechniętego pingwina — system zaakceptował, bo pingwin miał wyraźny dziób.", "contracts", "ŁOMŻA • ARCHIWUM PRAWNE MANS"),
        new("KONTRAKTY ZSA", "Średni czas podpisywania Kontraktu ZSA myszką spadł do 11,4 sekundy — kaligrafia technikum w Łomży rośnie w siłę!", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Biuro Kontraktów przypomina: 3 ostrzeżenia od Guardiana lub -100 pkt to automatyczne zaproszenie do złożenia podpisu!", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Rekordzista z 6. piętra ma już kolekcję 4 podpisanych Kontraktów — w nagrodę dostał imienny długopis przy stanowisku.", "contracts", "ŁOMŻA • ARCHIWUM PRAWNE MANS"),
        new("KONTRAKTY ZSA", "Spadek liczby Kontraktów o 6% w s. 509! Eksperci przypisują to masowemu wykupieniu Tarczy Anty-Kontraktowych.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Nowy paragraf 21 w Kontrakcie ZSA: podpisujący zobowiązuje się do zamykania wszystkich znaczników HTML5.", "contracts", "ŁOMŻA • ARCHIWUM PRAWNE MANS"),
        new("KONTRAKTY ZSA", "Giełda Kontraktów ZSA: największy skok podpisów odnotowano w czwartek między s. 308 a s. 606.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Drukarka w Biurze Kontraktów przegrzała się od ilości paragonów lojalnościowych — wdrożono chłodzenie wodne.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Rzecznik Dyscypliny ZSA: „Każdy podpis na Kontrakcie to cenna lekcja, że ChatGPT nie zastąpi własnej głowy!”.", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),
        new("KONTRAKTY ZSA", "Archiwum Cyfrowe ZSA Łomża przekroczyło 400 zeskanowanych podpisów PNG — najpiękniejsze trafią na wystawę szkolną.", "contracts", "ŁOMŻA • ARCHIWUM PRAWNE MANS"),
        new("KONTRAKTY ZSA", "Nowy aneks do Kontraktu Lojalnościowego: zakaz grania na Poki, CrazyGames i Robloxie w pracowniach 606, 509, 308 i 600!", "contracts", "ŁOMŻA • BIURO KONTRAKTÓW ZSA"),

        // =========================================================================
        // 12. WSZYSTKIE KLASY ZSA MANS ŁOMŻA (22) — ALO & AT (zsa.mans.edu.pl)
        // =========================================================================
        new("KLASY ALO • S. 100", "Klasa mundurowa 1A ALO z s. 100 pobiła rekord punktualności: o 07:59 wszyscy stoją w dwuszeregu równiej niż kolumny w CSS Grid!", "corridor", "ŁOMŻA • SALA 100 • 1A ALO"),
        new("KLASY ALO • S. 200", "Uczniowie 1B ALO z s. 200 debatują, czy piętro drugie jest optymalną bazą wypadową do bufetu na parterze.", "corridor", "ŁOMŻA • SALA 200 • 1B ALO"),
        new("KLASY ALO • S. 102", "Klasa 2A ALO z s. 102 przeprowadziła błyskawiczny raport obecności w 9 sekund — Librus ledwo nadążył z zapisem!", "studio", "ŁOMŻA • SALA 102 • 2A ALO"),
        new("KLASY ALO • S. 507", "2B ALO z s. 507 ogłasza: widok z 5. piętra na Łomżę poprawia koncentrację przed kartkówką o dokładnie 14%.", "studio", "ŁOMŻA • SALA 507 • 2B ALO"),
        new("KLASY ALO • S. 603", "Szacunek całej szkoły dla 3A ALO! Mieć swoją salę bazową w s. 603 pod okiem Mister E. to codzienny trening komandosa!", "room603", "ŁOMŻA • SALA 603 • 3A ALO"),
        new("KLASY ALO • S. 603", "Maturzyści 4A ALO z s. 603 przyznają: po czterech latach rygoru Mister E. nawet matura rozszerzona nie robi na nich wrażenia!", "room603", "ŁOMŻA • SALA 603 • 4A ALO"),
        new("KLASY ALO • S. 502", "Klasa 4B ALO z s. 502 uruchomiła tajne koło powtórek maturalnych — średnia ilość kawy na ławkę przekroczyła normy UE.", "studio", "ŁOMŻA • SALA 502 • 4B ALO"),
        new("KLASY ALO • S. 108", "4C ALO z s. 108 chwali sobie parter: zero wspinaczki na 6. piętro i błyskawiczny start w kolejce po zapiekanki!", "cafeteria", "ŁOMŻA • SALA 108 • 4C ALO"),
        new("KLASY AT • S. 608", "1A AT z s. 608 oficjalnie przetrwała pierwszą wspinaczkę na 6. piętro z pełnym plecakiem podręczników!", "corridor", "ŁOMŻA • SALA 608 • 1A AT"),
        new("KLASY AT • S. 403", "Klasa 1B AT w s. 403 odkryła, że skrót Ctrl+S ratuje więcej projektów niż jakikolwiek poradnik w internecie.", "lab204", "ŁOMŻA • SALA 403 • 1B AT"),
        new("KLASY AT • S. 306", "2A AT z s. 306 wprowadziła klasowy zakaz wymawiania słów „niezapowiedziana kartkówka” przed godziną 10:00.", "studio", "ŁOMŻA • SALA 306 • 2A AT"),
        new("KLASY AT • S. 305", "Klasa 2BC AT z s. 305 ustanowiła rekord w najcichszym otwieraniu paczki paluszków podczas długiej lekcji.", "corridor", "ŁOMŻA • SALA 305 • 2BC AT"),
        new("KLASY AT • S. 505", "3A AT w s. 505 analizuje „Lalkę” Bolesława Prusa — po głosowaniu klasowym Wokulski dostałby w ZSA OS status VIP.", "studio", "ŁOMŻA • SALA 505 • 3A AT"),
        new("KLASY AT • S. 104", "{CLASS} z s. 104 świętuje: w ZSA OS 9.4.0 każdy może wreszcie podpiąć własną klasę przez Librus zamiast udawać jedną grupę!", "schedule_live", "ŁOMŻA • SALA 104 • {CLASS}"),
        new("KLASY AT • S. 500", "Klasa 4A AT z s. 500 pilnuje 5. piętra: na okrągłym numerze sali nawet oceny podobno zaokrąglają się w górę.", "studio", "ŁOMŻA • SALA 500 • 4A AT"),
        new("KLASY AT • S. 308", "4BC AT z s. 308 bije rekord zapytań SQL: 140 poprawnych JOIN-ów w 45 minut i ani jednego skasowanego rekordu!", "lab204", "ŁOMŻA • SALA 308 • 4BC AT"),
        new("KLASY AT • S. 606", "Klasa 4D AT rezydująca w s. 606 ostrzega młodsze roczniki: „Nie zostawiaj otwartego terminala, bo ZSA Guardian zada pytanie!”.", "lab204", "ŁOMŻA • SALA 606 • 4D AT"),
        new("KLASY AT • S. 400", "Maturzyści 5A AT z s. 400 rozpoczęli wielkie odliczanie do maja — kalkulatory proste pracują na dwie zmiany.", "studio", "ŁOMŻA • SALA 400 • 5A AT"),
        new("KLASY AT • S. 207", "Klasa 5B AT w s. 207 sprawdza na mapach geograficznych, dokąd pojechać na wakacje dzień po ostatnim egzaminie ustnym.", "studio", "ŁOMŻA • SALA 207 • 5B AT"),
        new("KLASY AT • S. 600", "5C AT z s. 600 prezentuje mistrzowską kondycję przed egzaminami INF.02 i INF.03 — switche Cisco same ustawiają się w szeregu!", "lab204", "ŁOMŻA • SALA 600 • 5C AT"),
        new("WYWIAD NA ŻYWO", "Przedstawiciel 3A ALO zdradza, jak przetrwać codzienne lekcje w legendarnej sali 603.", "interview", "ŁOMŻA • SALA 603 • 3A ALO",
            "My tu w 3A ALO i 4A ALO mamy bazę na stałe! Po tygodniu człowiek uczy się oddychać w trybie wyciszonym.", "UCZEŃ 3A ALO (GŁOS ZMIENIONY)"),
        new("WYWIAD NA ŻYWO", "Maturzysta z 5C AT komentuje przygotowania w s. 600 do egzaminów zawodowych INF.02/INF.03.", "interview", "ŁOMŻA • SALA 600 • 5C AT",
            "Kabel RJ-45 zacisnę już z zamkniętymi oczami, ale przy konfiguracji VLAN-ów nadal profilaktycznie trzymam kciuki!", "UCZEŃ 5C AT (ANONIMOWO)"),

        // =========================================================================
        // 13. PRAWDZIWE WYDARZENIA ZSA MANS ŁOMŻA (20) — Satyryczny serwis ZSA 24
        // =========================================================================
        new("SCHRONISKO ARKA", "Wielka Zbiórka Karmy dla Schroniska Arka w Łomży! Góra puszek i worków urosła w holu tak wysoko, że widać ją z 3. piętra!", "corridor", "ŁOMŻA • AKCJA CHARYTATYWNA ZSA"),
        new("SCHRONISKO ARKA", "Pieski ze Schroniska Arka w Łomży wystawiają społeczności ZSA MANS jednogłośną szóstkę z zachowania za rekordową zbiórkę karmy!", "studio", "ŁOMŻA • SCHRONISKO ARKA"),
        new("WYCIECZKA WĘGRY", "Relacja z Wycieczki ZSA na Węgry: Budapeszt i Zakole Dunaju zachwyciły uczniów — w autokarze nikt nie śmiał zapytać o zadane z matmy!", "studio", "BUDAPESZT • WYCIECZKA ZSA"),
        new("WYCIECZKA WĘGRY", "Po powrocie z Budapesztu i Zakola Dunaju połowa szkoły próbuje zamówić w szkolnym bufecie langosza zamiast zapiekanki!", "cafeteria", "ŁOMŻA • PO WYCIECZCE NA WĘGRY"),
        new("SIATKÓWKA SU", "Międzyklasowe Rozgrywki Siatkówki SU rozgrzały halę H2 do czerwoności! Serw 4D AT prawie przestawił tablicę wyników!", "corridor", "ŁOMŻA • HALA H2 • TURNIEJ SU"),
        new("SIATKÓWKA SU", "Doping na Międzyklasowych Rozgrywkach Siatkówki Samorządu Uczniowskiego zagłuszył dzwonek na 5. lekcję — nikt nie narzekał!", "corridor", "ŁOMŻA • ROZGRYWKI SIATKÓWKI"),
        new("POLA NADZIEI", "Żółte żonkile Kampanii Pola Nadziei opanowały korytarze ZSA MANS Łomża! Uczniowie ALO i AT pokazali wielkie serce.", "corridor", "ŁOMŻA • POLA NADZIEI"),
        new("POLA NADZIEI", "Sztab Kampanii Pola Nadziei melduje sukces: kwestujący uczniowie ZSA uzbierali puszki pełne dobra szybciej niż planowano!", "studio", "ŁOMŻA • WOLONTARIAT ZSA"),
        new("PĘTLA TAKTYCZNA", "Pętla Taktyczna i Wojskowy Weekend klas mundurowych ALO: błoto, adrenalina i ani jednego narzekania na brak Wi-Fi!", "weather", "POLIGON • WOJSKOWY WEEKEND"),
        new("PĘTLA TAKTYCZNA", "Po powrocie z Pętli Taktycznej uczniowie 1A ALO i 2A ALO wchodzą na 6. piętro do s. 603 nawet nie łapiąc zadyszki!", "corridor", "ŁOMŻA • KLASY MUNDUROWE"),
        new("SZKOLENIE WOT", "Zajęcia klas pierwszych z żołnierzami WOT w ZSA MANS: pierwszaki opanowały podstawy taktyki i musztry na piątkę z plusem!", "corridor", "ŁOMŻA • ZAJĘCIA Z WOT"),
        new("SZKOLENIE WOT", "Żołnierze WOT pochwalili dyscyplinę klas I podczas szkolenia — jeden z rekrutów pytał, czy ZSA Guardian też podlega pod WOT.", "studio", "ŁOMŻA • SZKOLENIE WOT"),
        new("INTEGRACJA KLAS I", "Wyjazd integracyjny klas pierwszych ZSA zakończony pełnym sukcesem: 1A AT, 1B AT, 1A ALO i 1B ALO już znają wszystkie skróty do bufetu!", "studio", "ŁOMŻA • WYJAZD INTEGRACYJNY"),
        new("PRZEGLĄD MUSZTRY", "III Ogólnopolski Przegląd Musztry: reprezentacja ZSA MANS Łomża maszerowała z precyzją zegarka atomowego!", "studio", "POLSKA • PRZEGLĄD MUSZTRY"),
        new("PRZEGLĄD MUSZTRY", "Podczas prób przed III Ogólnopolskim Przeglądem Musztry nawet echo na boisku stawało na baczność!", "corridor", "ŁOMŻA • PRÓBA MUSZTRY"),
        new("SPOTKANIE Z WAT", "Spotkanie online z Wojskową Akademią Techniczną (WAT) przyciągnęło tłumy przyszłych inżynierów i oficerów z ALO i AT!", "lab204", "ŁOMŻA • SPOTKANIE ONLINE WAT"),
        new("OBÓZ NARCIARSKI", "Obóz Narciarski ZSA: instruktorzy potwierdzają, że zjazd ze stoku idzie uczniom jeszcze sprawniej niż zjazd z s. 606 na dzwonek!", "weather", "GÓRY • OBÓZ NARCIARSKI ZSA"),
        new("KIERMASZ KSIĄŻEK", "Szkolny Kiermasz Podręczników ruszył z kopyta! Rekordzista kupił cały komplet książek w 4 minuty i jeszcze starczyło na tosta!", "corridor", "ŁOMŻA • KIERMASZ PODRĘCZNIKÓW"),
        new("EGZAMINY INF.02/03", "Sezon egzaminów zawodowych INF.02 i INF.03 w AT MANS: 4BC AT, 4D AT i 5C AT szlifują bazy, sieci i aplikacje bez grama AI!", "lab204", "ŁOMŻA • EGZAMINY ZAWODOWE"),
        new("MATURA ZSA", "Odliczanie do matury w 4A/4B/4C ALO oraz 5A/5B/5C AT: czerwone długopisy schowane, czarne cienkopisy w pełnej gotowości!", "studio", "ŁOMŻA • STUDIO MATURALNE"),

        // =========================================================================
        // 14. LORE V9.4.0: HAKER M., MISTER W., TERMINARZ, AKTUALIZACJE (16)
        // =========================================================================
        new("PILNE • HAKER M.", "UWAGA! Ktoś podszywający się pod „Hakera M.” wstrzykuje zakłócone zielone reklamy na pulpity z tajemniczym kodem CTRL+ALT+ENTER!", "secret_breach", "ŁOMŻA • ANOMALIA SYSTEMOWA"),
        new("PILNE • HAKER M.", "Redakcja ZSA 24 ostrzega: jeśli reklama nagle zacznie lagować i migać na zielono, NIE wciskaj CTRL+ALT+ENTER... chyba że chcesz poznać prawdę!", "secret_breach", "ŁOMŻA • SYGNAŁ HAKERA M."),
        new("TAJNY KULT 603", "Śledztwo ZSA 24: tajemniczy log #042 znaleziony na dysku serwerowni łączy Tajny Kult Sali 603 (Agent P.) z samym Rdzeniem ZSA!", "room603", "ŁOMŻA • SALA 603 • AKTA #042"),
        new("TAJNY KULT 603", "Agent P. widziany na 6. piętrze ze świecącym pendrivem! Świadkowie z 3A ALO i 4D AT twierdzą, że zegary zatrzymały się na 11:50.", "room603", "ŁOMŻA • 6. PIĘTRO"),
        new("RDZEŃ ARCHITEKTA", "Sensacja w serwerowni MANS: legendarny Mister W. osobiście przeprowadził audyt rdzenia ZSA-NT 9.4.0 i podniósł poziom szyfrowania!", "secret_breach", "ŁOMŻA • SERWEROWNIA MANS"),
        new("RDZEŃ ARCHITEKTA", "Plotki z 6. piętra głoszą, że Mister W. zaprojektował zaporę Kontraktu Lojalnościowego w jedną noc przy kubku kawy 500%!", "studio", "ŁOMŻA • RDZEŃ ZSA-NT 9.4.0"),
        new("RDZEŃ ARCHITEKTA", "Czy Mister W. i Agent P. naprawdę dzielą jeden klucz dostępu Protocol Zero? Haker M. twierdzi, że ma dowody w logu #042!", "secret_breach", "ŁOMŻA • ARCHIWUM ROOT"),
        new("TERMINARZ 9.4.0", "Nowy Terminarz w ZSA OS 9.4.0 już działa: odznaki SPRAWDZIAN i KARTKÓWKA świecą prosto w Planie Lekcji — koniec z wymówką „nie wiedziałem”!", "schedule_live", "ŁOMŻA • LIBRUS & TERMINARZ"),
        new("TERMINARZ 9.4.0", "Inteligentny test co 5 minut w ZSA OS 9.4.0 wykrył sprawdzian z Chemii w s. Lab5 za 2 dni i natychmiast odpalił szybką powtórkę!", "studio", "ŁOMŻA • SYSTEM POWTÓREK"),
        new("AKTUALIZACJA 9.4.0", "Centrum Aktualizacji ostrzega przed „Bardzo Ważną Aktualizacją ZSA OS 9.4.0” — może pojawić się po 10 minutach i przetestować Twoje nerwy!", "update_changelog", "ŁOMŻA • CENTRUM AKTUALIZACJI"),
        new("AKTUALIZACJA 9.4.0", "Po każdej Bardzo Ważnej Aktualizacji ZSA OS 9.4.0 redakcja ZSA 24 publikuje pełny raport zmian — ostatnio naprawiono grawitację kredy!", "update_changelog", "ŁOMŻA • STUDIO ZSA24"),
        new("PROKURATURA ZSA", "Nowy moduł Aktu Oskarżenia ZSA Guardian 9.4.0! Zamiast zwykłego okienka każdy przyłapany na Poki lub ChatGPT otrzymuje pełną sygnaturę akt!", "cctv", "ŁOMŻA • PROKURATURA ZSA"),
        new("FISZKOWNIK INF.03", "Nowość w ZSA Hub 9.4.0: Fiszkownik 3D INF.03 płaci +1 ZSA Coin za każdą opanowaną fiszkę — twarda ekonomia uczy pokory!", "studio", "ŁOMŻA • ZSA HUB 9.4.0"),
        new("GENERATOR WYMÓWEK", "Hit przerw w AT MANS Łomża: Generator Wymówek dla Nauczyciela wygenerował już 1000 kreatywnych historii o zjedzonym pliku przez antywirusa!", "studio", "ŁOMŻA • ZSA HUB 9.4.0"),
        new("LIBRUS SYNC 9.4.0", "Zero domyślnych klas! W ZSA OS 9.4.0 każdy uczeń ALO i AT loguje się bezpiecznie przez Librus Synergia i zapisuje swoje pakiety na koncie!", "schedule_live", "ŁOMŻA • LIBRUS SYNERGIA"),
        new("WYWIAD NA ŻYWO", "Anonimowy uczeń twierdzi, że wcisnął CTRL+ALT+ENTER podczas zakłóconej reklamy Hakera M.!", "interview", "ŁOMŻA • 6. PIĘTRO",
            "Pulpit pękł jak szyba na tysiąc kawałków, wpadł Mister E. z firewallem, a potem musiałem wybierać między Agentem P. a Mister W.!", "OCALAŁY Z EVENTU (GŁOS ZMIENIONY)"),

        // =========================================================================
        // 15. ZSA OS 9.4.0: MISTER E., ZSA PAY, BLIK, MAX, ULTRA, ZET PRO, ZSA NET 9.4.0, TROLLING, COINFLIP (30)
        // =========================================================================
        new("MISTER E. • S. 603", "Mister E. (najsurowszy nauczyciel ZSA MANS) wkroczył do s. 603 — poziom dźwięku spadł poniżej granicy słyszalności nietoperzy!", "room603", "ŁOMŻA • SALA 603 • MISTER E."),
        new("MISTER E. • RYGOR", "Klasa {CLASS} ustanowiła rekord sprintu z telefonami do plecaków na widok cienia Mister E. na końcu korytarza 6. piętra.", "room603", "ŁOMŻA • 6. PIĘTRO • MISTER E."),
        new("MISTER E. • ALERT", "Mister E. wykrył nieautoryzowany szept w trzecim rzędzie s. 603, stojąc tyłem przy tablicy i pisząc wzór bez odwracania głowy!", "room603", "ŁOMŻA • SALA 603 • MISTER E."),
        new("MISTER E. • RYGOR", "Podczas sprawdzianu u Mister E. w s. 603 nawet wiatraki w komputerach przełączyły się w tryb pasywny ze strachu.", "room603", "ŁOMŻA • SALA 603 • MISTER E."),
        new("MISTER E. • LEGENDARNE", "Legenda ZSA MANS Łomża: Mister E. raz spojrzał na zepsuty rzutnik w s. 603 i urządzenie natychmiast naprawiło się ze wstydu.", "room603", "ŁOMŻA • SALA 603 • MISTER E."),
        new("MISTER E. • KONTROLA", "Uczniowie {CLASS} przyznają: po jednej lekcji z Mister E. nawet 30-pytaniowy egzamin z INF.04 wydaje się relaksem w spa.", "room603", "ŁOMŻA • SALA 603 • MISTER E."),
        new("WYWIAD NA ŻYWO", "Uczniowie {CLASS} komentują słynne spojrzenie Mister E. podczas poniedziałkowego zastępstwa w s. 603.", "interview", "ŁOMŻA • PRZED SALĄ 603",
            "Kiedy Mister E. odkłada marker na biurko, w całej sali 603 zatrzymuje się czas i nikt nie śmie nawet oddychać!", "UCZEŃ {CLASS} (GŁOS ZMIENIONY)"),
        new("MISTER E. • DEKRET", "Mister E. osobiście zatwierdził poziom „Koszmar” w 30-pytaniowym egzaminie karnym ZSA OS 9.4.0 — zero taryfy ulgowej!", "room603", "ŁOMŻA • BIURO MISTER E."),
        new("ZSA PAY • STRIPE", "ZSA Pay 9.4.0 ruszyło pełną parą! Płatności Stripe (BLIK, Przelewy24, Karta) biją rekordy popularności w klasie {CLASS}.", "studio", "ŁOMŻA • CENTRUM ZSA PAY"),
        new("ZSA PAY • PROMOCJA", "Kod rabatowy ZSA2026 (-20%) działa na pakiety ZSA Coins, Premium, ZSA MAX, ZSA ULTRA All-in-One i ZET PRO!", "studio", "ŁOMŻA • PROMOCJA ZSA2026"),
        new("ZSA MAX", "Pierwszy uczeń z {CLASS} zgarnął ZSA MAX Roczny (-40% • 287,88 zł/rok!) — 5 urządzeń, immunitet, Silent Veyon i pełny dostęp do Windowsa!", "studio", "ŁOMŻA • STREFA ZSA MAX"),
        new("ZSA ULTRA ALL-IN-ONE", "Premiera ZSA ULTRA All-in-One (59,99 zł/m lub 431,88 zł/rok -40%)! 10 urządzeń, 25 trollingów/5h, +25% bonus ZSA Coins i ZET PRO w cenie!", "studio", "ŁOMŻA • STREFA ZSA ULTRA"),
        new("ZET PRO", "Nowość w ZSA Store: ZET PRO (9,99 zł/m lub 71,88 zł/rok -40%) — błyskawiczny transfer plików w szkole lub w pakiecie ZSA ULTRA!", "studio", "ŁOMŻA • ZET PRO"),
        new("ZSA MAX / ULTRA", "Posiadacze ZSA MAX i ZSA ULTRA śmieją się z całej pracowni podczas masowego trollingu: ich immunitet odbija nawet tryb 1 FPS i ekran do góry nogami!", "studio", "ŁOMŻA • STREFA ZSA ULTRA"),
        new("ZSA PAY • BLIK", "Dramat w s. 606: uczeń chciał kupić 5 000 ZSA Coins na długiej przerwie, ale zapomniał kodu BLIK i utknął na planie Darmowym.", "studio", "ŁOMŻA • CENTRUM ZSA PAY"),
        new("ZSA PREMIUM", "ZSA Premium Roczny -40% (11,99 zł/mies.) podbija ranking opłacalności w AT MANS — 3 urządzenia i zero reklam na 50% ekranu!", "studio", "ŁOMŻA • OFERTA ZSA 9.4.0"),
        new("ZSA NET 9.4.0", "Premiera Przeglądarki ZSA Net 9.4.0! Wbudowane karty, szybki dostęp do Librus Synergia i natychmiastowy filtr stron z grami oraz torrentami.", "lab204", "ŁOMŻA • ZSA NET 9.4.0"),
        new("ZSA NET 9.4.0", "Klasa {CLASS} testuje Przeglądarkę ZSA Net 9.4.0 w pracowni 509 — ponoć zużywa o połowę mniej RAM niż Chrome z dwiema kartami!", "lab204", "ŁOMŻA • PRACOWNIA 509"),
        new("SPEEDTHROTTLE", "Kolejki SpeedThrottle na planie Darmowym osiągnęły szczyt: otwarcie Kalkulatora w {CLASS} wymagało 15 sekund zadumy nad kupnem Premium.", "studio", "ŁOMŻA • SPEEDTHROTTLE 9.4.0"),
        new("SPEEDTHROTTLE", "Inżynierowie ZSA OS 9.4.0 potwierdzają: pasek kolejki SpeedThrottle zwalnia o 200%, gdy system wyczuje pośpiech przed dzwonkiem!", "studio", "ŁOMŻA • SPEEDTHROTTLE 9.4.0"),
        new("CENTRUM TROLLINGU", "Centrum Trollingu 9.4.0 rozgrzało sieć szkolną! Ktoś z {CLASS} wysłał kolegom tryb Mega-Węża z inwersją sterowania i 18 segmentami!", "cctv", "ŁOMŻA • CENTRUM TROLLINGU"),
        new("CENTRUM TROLLINGU", "Piekielny Plan Lekcji w akcji! Uczeń przyznał w ankiecie, że nie lubi matematyki — przez 2 minuty miał 20 lekcji matematyki dziennie!", "schedule_live", "ŁOMŻA • PIEKIELNY PLAN"),
        new("CENTRUM TROLLINGU", "Masowy Trolling WSZYSTKICH PC (39,99 zł) obrócił monitory w s. 606 o 180 stopni — tylko posiadacze ZSA MAX i ZSA ULTRA kodowali prosto!", "cctv", "ŁOMŻA • PRACOWNIA 606"),
        new("KWARANTANNA ZSA", "Skaner Kwarantanny ZSA (Windows Defender + VirusTotal) odizolował podejrzany plik `darmowe_v_dolce.exe` na stanowisku nr 6 w s. 600!", "cctv", "ŁOMŻA • KWARANTANNA ZSA"),
        new("KWARANTANNA ZSA", "Kwarantanna ZSA działa bez niszczenia dysku: podejrzane pobrania trafiają bezpiecznie do izolacji `.quarantine` w katalogu użytkownika.", "cctv", "ŁOMŻA • KWARANTANNA ZSA"),
        new("COINFLIP 33,3%", "ALARM COINFLIP! Co 10 minut na planie Darmowym leci w powietrze moneta ZSA — 33,3% szans na prawdziwy restart Windowsa!", "update_changelog", "ŁOMŻA • COINFLIP 33,3%"),
        new("COINFLIP 33,3%", "Szczęściarz z {CLASS} przeżył 4 rzuty CoinFlip 33,3% z rzędu bez restartu — koledzy proszą go o skreślenie liczb przed egzaminem INF.04!", "studio", "ŁOMŻA • COINFLIP 33,3%"),
        new("BLOKADA TORRENT", "ZSA Guardian 9.4.0 zablokował qBittorrent i ThePirateBay w pracowni 308! Zwolnienie z blokady Torrent mają wyłącznie pakiety ZSA MAX i ZSA ULTRA!", "cctv", "ŁOMŻA • GUARDIAN TORRENT"),
        new("EGZAMIN INF.04", "Nowy bank pytań INF.04 w ZSA OS 9.4.0! C#, C++, Python, wzorzec MVVM i złożoność O(n log n) sprawdzane już od pierwszej przerwy!", "lab204", "ŁOMŻA • EGZAMIN INF.04"),
        new("EKONOMIA 9.4.0", "Reforma monetarna ZSA OS 9.4.0: wartość ZSA Coins rośnie, a posiadacze ZSA ULTRA All-in-One zgarniają +25% bonusu do każdej nagrody!", "studio", "ŁOMŻA • NARODOWY BANK ZSA")
    };

    public static IReadOnlyList<(string Category, string Title)> SatiricalHeadlines { get; } =
        SatiricalBroadcasts.Select(entry => (entry.Category, entry.Title)).ToList();

    public static string GetRandomClassCode(Random? rng = null)
    {
        rng ??= Random.Shared;
        var directory = SchoolScheduleData.ZsaSchoolDirectory;
        if (directory.Count == 0)
        {
            return "4D AT";
        }

        return directory[rng.Next(directory.Count)].ClassCode;
    }

    public static string ResolveClassPlaceholder(string? text, string classCode)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return text.Replace("{CLASS}", classCode, StringComparison.OrdinalIgnoreCase);
    }

    public static NewsItem GetRandomSatiricalNews(Random? rng = null)
    {
        rng ??= Random.Shared;
        var entry = SatiricalBroadcasts[rng.Next(SatiricalBroadcasts.Count)];
        var classCode = GetRandomClassCode(rng);
        return new NewsItem
        {
            Category = ResolveClassPlaceholder(entry.Category, classCode),
            Title = ResolveClassPlaceholder(entry.Title, classCode),
            Source = "ZSA NEWS TV",
            IsFiction = true,
            IsLiveEvent = false,
            Timestamp = DateTimeOffset.Now,
            SceneHint = entry.SceneHint,
            LocationTag = ResolveClassPlaceholder(entry.LocationTag, classCode),
            InterviewQuote = ResolveClassPlaceholder(entry.InterviewQuote, classCode),
            InterviewSpeaker = ResolveClassPlaceholder(entry.InterviewSpeaker, classCode)
        };
    }

    public static NewsItem CreateDetentionNews(string violationType, string targetName, int penaltyPoints)
    {
        if (string.Equals(violationType, "INSTALLER", StringComparison.OrdinalIgnoreCase))
        {
            return CreateInstallerInterceptNews(targetName);
        }

        string kind;
        if (string.Equals(violationType, "TORRENT", StringComparison.OrdinalIgnoreCase))
        {
            kind = $"klienta lub stronę Torrent ({targetName})";
        }
        else if (string.Equals(violationType, "AI", StringComparison.OrdinalIgnoreCase))
        {
            kind = $"stronę/narzędzie AI ({targetName})";
        }
        else if (string.Equals(violationType, "GAME_SITE", StringComparison.OrdinalIgnoreCase))
        {
            kind = $"stronę z grami ({targetName})";
        }
        else
        {
            kind = $"nieautoryzowaną grę ({targetName})";
        }

        return new NewsItem
        {
            Category = "PILNE • ZSA GUARDIAN",
            Title = $"PILNE: ZSA Guardian zatrzymał ucznia próbującego uruchomić {kind} podczas lekcji! Kara: -{Math.Abs(penaltyPoints)} pkt!",
            Source = "Biuro Dyscypliny ZSA",
            IsFiction = false,
            IsLiveEvent = true,
            Timestamp = DateTimeOffset.Now,
            SceneHint = "cctv",
            LocationTag = "MONITORING • CAM-04"
        };
    }

    public static NewsItem CreateInstallerInterceptNews(string installerName) => new()
    {
        Category = "PILNE • INSTALATOR",
        Title = $"PILNE: ZSA Guardian przechwycił próbę uruchomienia instalatora „{installerName}” na szkolnym stanowisku! Polecamy legalny ZSA Market!",
        Source = "Biuro Dyscypliny ZSA",
        IsFiction = false,
        IsLiveEvent = true,
        Timestamp = DateTimeOffset.Now,
        SceneHint = "cctv",
        LocationTag = "GUARDIAN • INSTALATOR"
    };

    public static NewsItem CreateUsbShareNews(string driveLetter) => new()
    {
        Category = "AMBASADOR ZSA",
        Title = $"AMBASADOR ZSA: Utworzono oficjalny pakiet instalacyjny ZSA OS 9.4.0 na nośniku {driveLetter}! Kolejny uczeń AT MANS Łomża dołączy do ekosystemu!",
        Source = "Dział Promocji ZSA",
        IsFiction = false,
        IsLiveEvent = true,
        Timestamp = DateTimeOffset.Now,
        SceneHint = "corridor",
        LocationTag = "KORYTARZ • AMBASADOR ZSA"
    };

    private static readonly IReadOnlyList<(string Version, string Title, string[] Highlights)> UpdateChangelogPacks = new List<(string, string, string[])>
    {
        ("v9.4.0.1", "Patch Dyscypliny Sali 603", new[]
        {
            "Wzmocniono akustyczny radar Mister E. w s. 603 do czułości 0,001 dB.",
            "Usunięto błąd pozwalający ukryć kartę Poki za notatkami z matematyki w s. 100.",
            "Zoptymalizowano szybkość otwierania Aktu Oskarżenia o 42%.",
            "Dodano wsparcie dla zimnej zapiekanki w sterowniku bufetu AT MANS."
        }),
        ("v9.4.0.2", "Aktualizacja Zabezpieczeń INF.03", new[]
        {
            "Automatyczne domykanie zapomnianych tagów </div> na 3 sekundy przed dzwonkiem.",
            "Zablokowano próbę wpisania DELETE FROM bez klauzuli WHERE w s. 308.",
            "Poprawiono kontrast koloru MANS Orange na projektorze w s. 207.",
            "Podniesiono taktowanie kalkulatora w 5A AT o +15%."
        }),
        ("v9.4.0.3", "Pakiet Stabilności Wi-Fi 6. Piętra", new[]
        {
            "Zwiększono zasięg szkolnego Wi-Fi pod drzwiami s. 606 o imponujące 12 centymetrów.",
            "Naprawiono błąd, przez który ping rósł wykładniczo w momencie startu przerwy.",
            "Dodano automatyczne pozdrowienia dla klasy 4D AT i {CLASS}.",
            "Wyciszono wentylator drukarki w s. 308 (teraz brzmi tylko jak mały helikopter)."
        }),
        ("v9.4.0.4", "Krytyczna Łatka Terminarza Librus", new[]
        {
            "Sprawdziany z Chemii w s. Lab5 wyświetlają teraz podwójny wykrzyknik ostrzegawczy.",
            "Dodano tryb paniki kontrolowanej na 24 godziny przed kartkówką z SQL.",
            "Zsynchronizowano zegar szkolny z biciem serca uczniów wchodzących do s. 603.",
            "Usunięto rzadki błąd powodujący nadzieję na odwołanie 10. lekcji w poniedziałek."
        }),
        ("v9.4.0.5", "Aktualizacja Bufetu i Automatu z Kawą", new[]
        {
            "Kawa 500% z parteru posiada teraz natywny sterownik DirectX 12.",
            "Poprawiono algorytm kolejki po tosty na długiej przerwie 11:30–11:50.",
            "Zredukowano ciśnienie w dozowniku keczupu z 4 barów do bezpiecznych 2,5 bara.",
            "Dodano telemetrię świeżości drożdżówek z budyniem."
        }),
        ("v9.4.0.6", "Poprawka Bezpieczeństwa Kontraktów", new[]
        {
            "Woskowa pieczęć na 6-stronicowym Kontrakcie Lojalnościowym schnie teraz o 2s szybciej.",
            "Ulepszono rozpoznawanie rysowanych myszką pingwinów jako pełnoprawnych podpisów.",
            "Zaktualizowano paragraf 21 o zakaz używania Comic Sans w pracowni 509.",
            "Zwiększono pojemność cyfrowego archiwum podpisów GUS ZSA Łomża."
        }),
        ("v9.4.0.7", "Tajna Łatka Rdzenia ZSA-NT 9.4.0", new[]
        {
            "Mister W. zamknął nieautoryzowany port nasłuchujący w serwerowni MANS.",
            "Wykryto i zignorowano podejrzane komunikaty podpisane jako „Haker M.”.",
            "Zresetowano tajemniczy okrąg z kabli RJ-45 pod ławką nr 4 w s. 603.",
            "Dodano wpis do logów: NIE WCISKAĆ CTRL+ALT+ENTER BEZ ZGODY DYREKCJI."
        }),
        ("v9.4.0.8", "Pakiet Sportowy Hal H2 i H3", new[]
        {
            "Zoptymalizowano fizykę piłki podczas Międzyklasowych Rozgrywek Siatkówki SU.",
            "Odnaleziono i skatalogowano zaginiony worek na WF z szatni przy s. H3.",
            "Zwiększono liczbę kalorii spalanych podczas wejścia z s. Lab5 na 6. piętro.",
            "Dodano certyfikat dla 1A ALO i 2A ALO za wzorową kondycję po Pętli Taktycznej."
        }),
        ("v9.4.0.9", "Aktualizacja Modułu Pana ZSA", new[]
        {
            "Asystent ZAS nauczył się 14 nowych ripost na prośbę o otwarcie CrazyGames.",
            "Dodano automatyczne gratulacje po zdobyciu +3 Coinów w Fiszkowniku 3D.",
            "Poprawiono wykrywanie wymówek o „psie, który skasował repozytorium Git”.",
            "Zwiększono charyzmę maskotki w prawym dolnym rogu o 200%."
        }),
        ("v9.4.0.10", "Patch Egzaminacyjny CKE Turbo", new[]
        {
            "Zaktualizowano pulę 240+ pytań z Chemii, Biologii, Geografii, Hiszpańskiego i EO.",
            "Skrócono czas ładowania 5-minutowego testu wiedzy do 0,2 sekundy.",
            "Naprawiono błąd powodujący utratę pamięci na widok delty ujemnej w s. 100.",
            "Dodano wsparcie dla czarnego cienkopisu w 5B AT i 4B ALO."
        }),
        ("v9.4.0.11", "Aktualizacja Dzwonka Szkolnego", new[]
        {
            "Skorygowano spóźnienie dzwonka na przerwę z 4 sekund do 0,01 sekundy.",
            "Zablokowano próbę wgrania remiksu techno do szkolnego radiowęzła.",
            "Dodano łagodny alarm ostrzegawczy na 2 minuty przed wejściem do s. 603.",
            "Poprawiono akustykę korytarza między s. 305 a s. 308."
        }),
        ("v9.4.0.12", "Pakiet Sieciowy Pracowni 600", new[]
        {
            "Zaimplementowano asystenta kolejności żył T568B dla klasy 5C AT.",
            "Wyłączono błąd luźnej wtyczki RJ-45 w 12% przypadków (reszta wymaga dociśnięcia).",
            "Zoptymalizowano temperaturę szafy rackowej pod kątem podgrzewania kanapek.",
            "Dodano pomnik cyfrowy dla legendarnej myszki kulkowej z s. 600."
        }),
        ("v9.4.0.13", "Łatka Akcji Społecznych ZSA", new[]
        {
            "Podbito licznik dobra dla Zbiórki Karmy dla Schroniska Arka w Łomży.",
            "Dodano żółty akcent żonkili w podziękowaniu za Kampanię Pola Nadziei.",
            "Zapisano w pamięci podręcznej najlepsze wspomnienia z wycieczki do Budapesztu.",
            "Ulepszono harmonogram Kiermaszu Podręczników i Obozu Narciarskiego ZSA."
        }),
        ("v9.4.0.14", "Aktualizacja Salonu Gier ZSA Hub", new[]
        {
            "Wszystkie 4 gry Canvas pracują teraz z idealnym delta-time na monitorach 165Hz!",
            "Wyeliminowano zombie-nasłuchy klawiatury kradnące Spację z Terminala zsa-sh.",
            "Kanapka w Flappy Kanapka przeszła kurs aerodynamiki w pracowni 509.",
            "Wąż LAN Snake RJ-45 obsługuje teraz skrętkę kategorii 6A."
        }),
        ("v9.4.0.15", "Pakiet Holograficzny mZSA", new[]
        {
            "Podniesiono połysk hologramu mZSA Legitymacji o +35% na potrzeby MPK Łomża.",
            "Usunięto twarde przypisanie domyślnej klasy — teraz rządzi synchronizacja Librus!",
            "Wzmocniono tryb maskowania danych przed ciekawskim wzrokiem z ławki obok.",
            "Dodano wsparcie dla wszystkich 20 oddziałów ALO i AT w ZSA MANS Łomża."
        }),
        ("v9.4.0.16", "Super Ważna Aktualizacja Kosmetyczna", new[]
        {
            "Przesunięto jeden piksel na przycisku Start o 0,5 px w prawo dla perfekcji.",
            "Przetłumaczono wszystkie tajne komentarze `// nie ruszaj` na język urzędowy.",
            "Sprawdzono, czy Agent P. nie podmienił ikony kosza na pentagram Ethernet.",
            "Zatwierdzono 100% odwracalności systemu jednym kliknięciem w Ustawieniach."
        })
    };

    public static PendingUpdateChangelog GenerateUpdateChangelog(Random? rng = null)
    {
        rng ??= Random.Shared;
        var pack = UpdateChangelogPacks[rng.Next(UpdateChangelogPacks.Count)];
        var classCode = GetRandomClassCode(rng);
        return new PendingUpdateChangelog
        {
            Version = pack.Version,
            Title = ResolveClassPlaceholder(pack.Title, classCode),
            Highlights = pack.Highlights.Select(h => ResolveClassPlaceholder(h, classCode)).ToList(),
            CreatedAt = DateTimeOffset.Now
        };
    }

    public static NewsItem CreateUpdateChangelogNews(PendingUpdateChangelog changelog)
    {
        var version = string.IsNullOrWhiteSpace(changelog.Version) ? "v9.4.0" : changelog.Version;
        var title = string.IsNullOrWhiteSpace(changelog.Title) ? "Bardzo Ważna Aktualizacja ZSA OS 9.4.0" : changelog.Title;
        var summary = changelog.Highlights is { Count: > 0 }
            ? string.Join(" • ", changelog.Highlights.Take(3))
            : "System zaktualizowany do najnowszego standardu AT MANS Łomża.";

        return new NewsItem
        {
            Category = "AKTUALIZACJA 9.4.0",
            Title = $"RAPORT PO AKTUALIZACJI {version} ({title}): {summary}",
            Source = "Centrum Aktualizacji ZSA",
            IsFiction = false,
            IsLiveEvent = true,
            Timestamp = DateTimeOffset.Now,
            SceneHint = "update_changelog",
            LocationTag = "ŁOMŻA • BARDZO WAŻNA AKTUALIZACJA"
        };
    }

    public static NewsItem CreateSecretEventNews(string endingId, string headline)
    {
        string finalHeadline = !string.IsNullOrWhiteSpace(headline)
            ? headline.Trim()
            : endingId?.Trim().ToLowerInvariant() switch
            {
                "wyzwoliciel_603" => "PILNE: Haker M. i anonimowy uczeń przełamali pieczęć Agenta P.! Sala 603 uwolniona spod rygoru Tajnego Kultu!",
                "architekt_zsa" => "PILNE: PRZEJĘCIE RDZENIA! Mister W. pokonany w serwerowni MANS — ZSA-NT 9.4.0 ma Nowego Architekta!",
                "sojusznik_hakera" => "PILNE: PROTOCOL ZERO AKTYWOWANY! Log #042 odszyfrowany — Haker M. przejmuje pełną kontrolę nad siecią ZSA!",
                "zlapany_przez_rdzen" => "PILNE: Próba włamania do Rdzenia ZSA zatrzymana przez zaporę Sali 603! Podejrzany odesłany na ławkę karną.",
                _ => "PILNE: Wykryto potężną anomalię CTRL+ALT+ENTER w sieci AT MANS Łomża — trwa śledztwo redakcji ZSA 24!"
            };

        return new NewsItem
        {
            Category = "PILNE • HAKER M.",
            Title = finalHeadline,
            Source = "Przechwycona Transmisja ZSA",
            IsFiction = false,
            IsLiveEvent = true,
            Timestamp = DateTimeOffset.Now,
            SceneHint = "secret_breach",
            LocationTag = "ŁOMŻA • SYGNAŁ HAKERA M."
        };
    }

    public static NewsItem CreateContractStatsNews(YearlyContractStats stats, bool increased)
    {
        var direction = increased
            ? $"wzrosła do {stats.TotalSigned} podpisów ({stats.TrendLabel}) — ZSA Guardian pracuje pełną parą!"
            : $"utrzymała się na poziomie {stats.TotalSigned} podpisów ({stats.TrendLabel}) — poprawa dyscypliny w pracowniach!";

        return new NewsItem
        {
            Category = "RAPORT ROCZNY ZSA",
            Title = $"STATYSTYKI {stats.Year}: Liczba uczniów podpisujących Kontrakt ZSA {direction}",
            Source = "GUS ZSA MANS",
            IsFiction = false,
            IsLiveEvent = true,
            Timestamp = DateTimeOffset.Now,
            SceneHint = "contracts",
            LocationTag = "BIURO KONTRAKTÓW ZSA"
        };
    }

    public static NewsItem CreateLiveEventNews(
        string category,
        string title,
        string sceneHint = "studio",
        string locationTag = "ŁOMŻA • STUDIO ZSA24") => new()
    {
        Category = category,
        Title = title,
        Source = "ZSA OS Live",
        IsFiction = false,
        IsLiveEvent = true,
        Timestamp = DateTimeOffset.Now,
        SceneHint = sceneHint,
        LocationTag = locationTag
    };

    public static async Task<List<NewsItem>> FetchGoogleNewsPlAsync(CancellationToken ct = default)
    {
        const string url = "https://news.google.com/rss?hl=pl&gl=PL&ceid=PL:pl";
        try
        {
            using var resp = await SharedHttp.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return BuildFallbackList();
            }

            var xml = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var doc = XDocument.Parse(xml);
            var items = doc.Descendants("item")
                .Take(12)
                .Select(el =>
                {
                    var rawTitle = el.Element("title")?.Value?.Trim() ?? string.Empty;
                    var source = el.Element("source")?.Value?.Trim() ?? "Google News PL";
                    return new NewsItem
                    {
                        Category = "WIADOMOŚCI PL",
                        Title = rawTitle,
                        Source = source,
                        IsFiction = false,
                        IsLiveEvent = false,
                        Timestamp = DateTimeOffset.Now,
                        SceneHint = "studio",
                        LocationTag = "POLSKA • SERWIS RSS"
                    };
                })
                .Where(n => !string.IsNullOrWhiteSpace(n.Title))
                .ToList();

            return items.Count > 0 ? items : BuildFallbackList();
        }
        catch
        {
            return BuildFallbackList();
        }
    }

    private static List<NewsItem> BuildFallbackList()
    {
        var list = new List<NewsItem>();
        for (int i = 0; i < 6; i++)
        {
            list.Add(GetRandomSatiricalNews());
        }
        return list;
    }
}
