/**
 * ZSA 24 — Real Polish 24-Hour Live TV Broadcast Engine (ZSA OS 9.4.1)
 * AT MANS w Łomży Edition — 12 Auto-Directed Live Broadcast Scenes
 * Zero emojis • Zero chapter tabs • 56px bottom safe zone • Full ZsaBridge compatibility
 */
(function () {
  'use strict';

  // ==================== CONSTANTS & 12-SCENE REGISTRY ====================
  const VALID_SCENES = [
    'studio',
    'corridor',
    'cafeteria',
    'lab204',
    'interview',
    'cctv',
    'weather',
    'contracts',
    'room603',
    'schedule_live',
    'update_changelog',
    'secret_breach'
  ];

  const DEFAULT_LOCATIONS = {
    studio: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
    corridor: 'ŁOMŻA • KORYTARZ VI PIĘTRO',
    cafeteria: 'ŁOMŻA • BUFET AT MANS',
    lab204: 'ŁOMŻA • PRACOWNIA 606 • ZSA OS 9.4.1',
    interview: 'ŁOMŻA • AT MANS • ANONIMOWO',
    cctv: 'CAM-606 • PRACOWNIA PROGRAMOWANIA',
    weather: 'ŁOMŻA • STUDIO METEO AT MANS',
    contracts: 'ŁOMŻA • BIURO KONTRAKTÓW ZSA',
    room603: 'ŁOMŻA • SALA 603 • STREFA SPECJALNA',
    schedule_live: 'ŁOMŻA • TABLICA DNIA AT MANS',
    update_changelog: 'ZSA OS 9.4.1 • RAPORT PO AKTUALIZACJI',
    secret_breach: 'SYGNAŁ PRZECHWYCONY • HAKER M.'
  };

  function normalizeSceneName(sceneName) {
    if (!sceneName) return '';
    const key = String(sceneName).trim().toLowerCase();
    if (key === 'lab606') return 'lab204';
    if (key === 'room_603' || key === 'sala603') return 'room603';
    if (key === 'schedule' || key === 'plan') return 'schedule_live';
    if (key === 'changelog' || key === 'update') return 'update_changelog';
    if (key === 'breach' || key === 'hacker' || key === 'haker') return 'secret_breach';
    return VALID_SCENES.indexOf(key) !== -1 ? key : '';
  }

  // ==================== SCHEDULE FALLBACK (AT MANS ŁOMŻA) ====================
  const BELL_SLOTS = [
    { slot: 1, start: '08:00', end: '08:45' },
    { slot: 2, start: '08:55', end: '09:40' },
    { slot: 3, start: '09:50', end: '10:35' },
    { slot: 4, start: '10:45', end: '11:30' },
    { slot: 5, start: '11:50', end: '12:35' },
    { slot: 6, start: '12:40', end: '13:25' },
    { slot: 7, start: '13:30', end: '14:15' },
    { slot: 8, start: '14:20', end: '15:05' },
    { slot: 9, start: '15:10', end: '15:55' },
    { slot: 10, start: '16:00', end: '16:45' }
  ];

  const FALLBACK_WEEKLY_SCHEDULE = {
    1: {
      dayName: 'PONIEDZIAŁEK',
      lessons: [
        { slot: 1, time: '08:00-08:45', subject: 'Pracownia Programowania Aplikacji Desktopowych', room: 's. 606' },
        { slot: 2, time: '08:55-09:40', subject: 'Język hiszpański', room: 's. 306' },
        { slot: 3, time: '09:50-10:35', subject: 'Zajęcia z wychowawcą', room: 's. 104' },
        { slot: 4, time: '10:45-11:30', subject: 'Wychowanie fizyczne', room: 's. H3' },
        { slot: 5, time: '11:50-12:35', subject: 'Zajęcia z wychowawcą', room: 's. 603', isSubstitution: true, note: 'Zastępstwo • Mister E.' },
        { slot: 6, time: '12:40-13:25', subject: 'Matematyka', room: 's. 100' },
        { slot: 7, time: '13:30-14:15', subject: 'Język polski', room: 's. 505' },
        { slot: 8, time: '14:20-15:05', subject: 'Matematyka', room: 's. 100' },
        { slot: 9, time: '15:10-15:55', subject: 'Pracownia systemów baz danych', room: 's. 308' },
        { slot: 10, time: '16:00-16:45', subject: 'Pracownia Programowania Aplikacji Internetowych', room: 's. 606' }
      ]
    },
    2: {
      dayName: 'WTOREK',
      lessons: [
        { slot: 1, time: '08:00-08:45', subject: 'Programowanie zaawansowane aplikacji webowych', room: 's. 606' },
        { slot: 2, time: '08:55-09:40', subject: 'Programowanie aplikacji mobilnych', room: 's. 606' },
        { slot: 3, time: '09:50-10:35', subject: 'Edukacja Obywatelska', room: 's. B1' },
        { slot: 4, time: '10:45-11:30', subject: 'Pracownia Programowania Aplikacji Internetowych', room: 's. 606' },
        { slot: 5, time: '11:50-12:35', subject: 'Programowanie aplikacji desktopowych', room: 's. 606' }
      ]
    },
    3: {
      dayName: 'ŚRODA',
      lessons: [
        { slot: 3, time: '09:50-10:35', subject: 'Język angielski', room: 's. C06' },
        { slot: 4, time: '10:45-11:30', subject: 'Język angielski', room: 's. C06' },
        { slot: 5, time: '11:50-12:35', subject: 'Język polski', room: 's. 505' },
        { slot: 6, time: '12:40-13:25', subject: 'Fizyka', room: 's. D1' },
        { slot: 7, time: '13:30-14:15', subject: 'Pracownia systemów baz danych', room: 's. 308' }
      ]
    },
    4: {
      dayName: 'CZWARTEK',
      lessons: [
        { slot: 1, time: '08:00-08:45', subject: 'Chemia', room: 's. Lab5' },
        { slot: 2, time: '08:55-09:40', subject: 'Informatyka rozszerzona', room: 's. 308' },
        { slot: 3, time: '09:50-10:35', subject: 'Geografia', room: 's. 207' },
        { slot: 4, time: '10:45-11:30', subject: 'Pracownia Programowania Aplikacji Internetowych', room: 's. 606' },
        { slot: 5, time: '11:50-12:35', subject: 'Matematyka', room: 's. 100' },
        { slot: 6, time: '12:40-13:25', subject: 'Informatyka', room: 's. 600' }
      ]
    },
    5: {
      dayName: 'PIĄTEK',
      lessons: [
        { slot: 1, time: '08:00-08:45', subject: 'Pracownia Programowania Aplikacji Webowych', room: 's. 509' },
        { slot: 2, time: '08:55-09:40', subject: 'Pracownia Programowania Aplikacji Mobilnych', room: 's. 509' },
        { slot: 3, time: '09:50-10:35', subject: 'Historia', room: 's. Hist' },
        { slot: 4, time: '10:45-11:30', subject: 'Wychowanie fizyczne', room: 's. H2' },
        { slot: 5, time: '11:50-12:35', subject: 'Język polski', room: 's. 505' },
        { slot: 6, time: '12:40-13:25', subject: 'Matematyka', room: 's. 100' },
        { slot: 7, time: '13:30-14:15', subject: 'Wychowanie fizyczne', room: 's. H2' },
        { slot: 8, time: '14:20-15:05', subject: 'Biologia', room: 's. 504' },
        { slot: 9, time: '15:10-15:55', subject: 'Język angielski zawodowy', room: 's. 502' }
      ]
    }
  };

  // ==================== 50 POLISH SATIRICAL AT MANS ŁOMŻA STORIES (ALL 10 SCENES) ====================
  const FALLBACK_PLAYLIST = [
    // --- SCENE 9: ROOM 603 (MISTER E. & AGENT P. CULT) ---
    {
      title: 'ŚLEDZTWO ZSA 24: SALA 603 POBIŁA REKORD CISZY 0.0 dB NA ZASTĘPSTWIE U MISTER E.',
      category: 'ŚLEDZTWO • SALA 603',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'room603',
      locationTag: 'ŁOMŻA • SALA 603 • STREFA SPECJALNA',
      otsTopic: 'room603',
      otsLead: 'Podczas poniedziałkowej piątej lekcji detektor szeptu na VI piętrze pokazał absolutne zero. Nikt nawet nie mrugnął przy telefonie.'
    },
    {
      title: 'TAJNY KULT AGENTA P. W SALI 603: ODKRYTO KRĄG Z KABLI RJ-45 I CZTERY ŚWIECE Z MONITORÓW CRT',
      category: 'TAJNE AKTA • 603',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'room603',
      locationTag: 'ŁOMŻA • SALA 603 • VI PIĘTRO',
      otsTopic: 'room603',
      otsLead: 'Po 16:45 spod drzwi 603 wydobywała się bursztynowa poświata i cichy śpiew „SELECT * FROM dusza WHERE sala = 603”.'
    },
    {
      title: 'ALARM RYGORU 999%: UCZNIOWIE PRACOWNI STANĘLI NA BACZNOŚĆ SŁYSZĄC KROKI MISTER E. NA VI PIĘTRZE',
      category: 'ŚLEDZTWO • SALA 603',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'room603',
      locationTag: 'ŁOMŻA • SALA 603 • STREFA RYGORU',
      otsTopic: 'room603',
      otsLead: 'W promieniu dwudziestu metrów od drzwi 603 wszystkie smartfony automatycznie przełączyły się w tryb samolotowy.'
    },
    {
      title: 'TAJEMNICZA SYLWETKA W FEDORZE OPUSZCZA SALĘ 603 ZE ZŁOTYM PENDRIVEM — CZY TO AGENT P.?',
      category: 'TAJNE AKTA • 603',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'room603',
      locationTag: 'ŁOMŻA • VI PIĘTRO • SEKTOR 603',
      otsTopic: 'room603',
      otsLead: 'Świadkowie z pracowni donoszą o unoszących się w powietrzu znakach NULL i klamrach z niedomkniętego skryptu.'
    },
    {
      title: 'LIBRUS SYNERGIA: PONIEDZIAŁKOWE ZASTĘPSTWO PRZENIESIONE DO SALI 603 — MISTER E. SPRAWDZI ZESZYTY',
      category: 'PILNE • SALA 603',
      source: 'ZSA 24 • SYMULACJA LIBRUS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'room603',
      locationTag: 'ŁOMŻA • SALA 603 • ZASTĘPSTWO',
      otsTopic: 'room603',
      otsLead: 'Komunikat wywołał błyskawiczną reorganizację ławek na VI piętrze i rekordowe tempo chowania słuchawek.'
    },
    {
      title: 'RAPORT SPECJALNY ZSA 24: KTO REZERWUJE SALĘ 603 PO 16:45 POD PSEUDONIMEM „AGENT P.”?',
      category: 'TAJNE AKTA • 603',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'room603',
      locationTag: 'ŁOMŻA • SALA 603 • ARCHIWUM',
      otsTopic: 'room603',
      otsLead: 'W dzienniku rezerwacji znaleziono jedynie podpis złożony w kodzie szesnastkowym 0x603 oraz pachnący ozonem kabel krosowy.'
    },

    // --- SCENE 10: SCHEDULE LIVE (TABLICA DNIA AT MANS ŁOMŻA) ---
    {
      title: 'TABLICA DNIA AT MANS: WTORKOWY MARATON 4 PRACOWNI PROGRAMOWANIA W SALI 606',
      category: 'PLAN LEKCJI LIVE',
      source: 'ZSA 24 • AT MANS ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'schedule_live',
      locationTag: 'ŁOMŻA • TABLICA DNIA AT MANS',
      otsTopic: 'schedule',
      otsLead: 'Web, Mobile, Aplikacje Internetowe i Desktopowe jednego dnia w s. 606 — klawiatury w pracowni pracują w trybie turbo.'
    },
    {
      title: 'CZWARTEK W AT MANS ŁOMŻA: OD CHEMII W LAB5 PRZEZ BAZY W S. 308 AŻ DO S. 606 I S. 600',
      category: 'PLAN LEKCJI LIVE',
      source: 'ZSA 24 • AT MANS ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'schedule_live',
      locationTag: 'ŁOMŻA • PLAN AT MANS',
      otsTopic: 'schedule',
      otsLead: 'Uczniowie AT MANS pokonują sześć pięter w 10-minutowej przerwie, ustanawiając nowy rekord kondycyjny szkoły.'
    },
    {
      title: 'PIĄTKOWY ROZKŁAD AT MANS: PORANNY KOD W S. 509, DWIE GODZINY WF W S. H2 I ANGIELSKI W S. 502',
      category: 'PLAN LEKCJI LIVE',
      source: 'ZSA 24 • AT MANS ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'schedule_live',
      locationTag: 'ŁOMŻA • TABLICA DNIA AT MANS',
      otsTopic: 'schedule',
      otsLead: 'Długa przerwa 11:30–11:50 pozostaje kluczowym oknem logistycznym na regenerację w bufecie AT MANS.'
    },
    {
      title: 'SYMULACJA LIBRUS: SPRAWDŹ LIVE ODLICZANIE DO DZWONKA I ALARM ZASTĘPSTWA W SALI 603',
      category: 'LIBRUS • PLAN DNIA',
      source: 'ZSA 24 • AT MANS ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'schedule_live',
      locationTag: 'ŁOMŻA • TABLICA DNIA AT MANS',
      otsTopic: 'schedule',
      otsLead: 'System ZSA 24 na bieżąco synchronizuje dziesięć godzin lekcyjnych od 08:00 do 16:45 dla Twojej klasy w AT MANS.'
    },
    {
      title: 'PONIEDZIAŁEK MARATOŃCZYKÓW: 10 GODZIN OD 08:00 W S. 606 DO 16:45 Z PRZYSTANKIEM W S. 603',
      category: 'PLAN LEKCJI LIVE',
      source: 'ZSA 24 • AT MANS ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'schedule_live',
      locationTag: 'ŁOMŻA • PLAN AT MANS',
      otsTopic: 'schedule',
      otsLead: 'Na szkolnej trasie AT MANS: s. 606, s. 306, s. 104, s. H3, strefa 603, s. 100, s. 505, s. 308 i powrót do s. 606.'
    },

    // --- SCENE 4: PRACOWNIA 606 / 509 / 308 (ID: lab204 / ALIAS: lab606) ---
    {
      title: 'PRACOWNIA 606 BIJE REKORD: 16 STANOWISK AT MANS URUCHOMIŁO XAMPP BEZ WYBUCHU ZASILACZA',
      category: 'PRACOWNIA 606',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 606 • AT MANS',
      otsTopic: 'inf03',
      otsLead: 'Technicy AT MANS Łomża potwierdzają: usługa MySQL wstała za pierwszym kliknięciem w całym rzędzie pod oknem.'
    },
    {
      title: 'DRUKARKA SIECIOWA W SALI 606 ZGŁASZA BRAK PAPIERU MIMO PEŁNEJ RYZY A4 NA TACY',
      category: 'PRACOWNIA 606',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 606 • AT MANS',
      otsTopic: 'inf03',
      otsLead: 'Urządzenie wypuściło obłok dymu podczas próby wydruku 120-stronicowej dokumentacji projektu WPF.'
    },
    {
      title: 'DRAMAT W SALI 308: KTOŚ WYKONAŁ DELETE FROM UCZNIOWIE BEZ WHERE 4 MINUTY PRZED DZWONKIEM',
      category: 'BAZY DANYCH • S. 308',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 308 • BAZY SQL',
      otsTopic: 'inf03',
      otsLead: 'Cała tabela zniknęła bezpowrotnie. Ostatni eksport SQL zrobiono przed wtorkowym blokiem w sali 606.'
    },
    {
      title: 'PIĄTKOWY SPRINT W PRACOWNI 509: APLIKACJA MOBILNA SKOMPILOWAŁA SIĘ BEZ JEDNEGO BŁĘDU GRADLE',
      category: 'PRACOWNIA 509',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 509 • MOBILE',
      otsTopic: 'inf03',
      otsLead: 'Emulator Androida uruchomił się przed końcem lekcji — uczniowie pracowni nagrodzili kompilator oklaskami.'
    },
    {
      title: 'STARY SKRYPT PHP 5.6 NA SERWERZE W AT MANS ŁOMŻA NADAL DZIAŁA — NIKT NIE ŚMIE GO DOTKNĄĆ',
      category: 'INF.03 • ŁOMŻA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 606 • AT MANS',
      otsTopic: 'inf03',
      otsLead: 'Komentarz w linii pierwszej ostrzega: // nie usuwaj, bo zniknie rozkład dzwonków na VI piętrze.'
    },
    {
      title: 'UCZEŃ PRACOWNI URUCHOMIŁ ARCH LINUXA Z PENDRIVE W SALI 606 I OGŁOSIŁ TO KLASIE W 9 SEKUND',
      category: 'PRACOWNIA 606',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 606 • AT MANS',
      otsTopic: 'inf03',
      otsLead: 'Rekord czasu wypowiedzenia formuły „używam Arch Linuxa” został wpisany do kroniki pracowni 606.'
    },
    {
      title: 'SALA 600 PODCZAS INFORMATYKI: TRZY RÓŻNE WERSJE NODE.JS WALCZĄ O JEDEN PORT 3000',
      category: 'PRACOWNIA 600',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'lab204',
      locationTag: 'ŁOMŻA • PRACOWNIA 600 • VI PIĘTRO',
      otsTopic: 'inf03',
      otsLead: 'Po interwencji poleceniem taskkill serwer wstał dokładnie na trzy sekundy przed dzwonkiem na przerwę.'
    },

    // --- SCENE 6: CCTV / GUARDIAN 3.0 (GAME_SITE + AI + INSTALLER) ---
    {
      title: 'ZSA GUARDIAN 3.0 ZABLOKOWAŁ POKI.COM ZAMASKOWANE JAKO „NOTATKI_MATEMATYKA_S100.HTML”',
      category: 'ZSA GUARDIAN • GAME_SITE',
      source: 'ZSA 24 • MONITORING AT MANS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cctv',
      locationTag: 'CAM-606 • PRACOWNIA PROGRAMOWANIA',
      otsTopic: 'guardian',
      otsLead: 'Karta przeglądarki została natychmiast zneutralizowana. Wpis -45 pkt trafił do Dziennika ZSA.'
    },
    {
      title: 'DETEKCJA CAM-606: PRÓBA ODPALENIA CRAZYGAMES ORAZ KRUNKER.IO NA STANOWISKU 09 W SALI 606',
      category: 'ZSA GUARDIAN • GAME_SITE',
      source: 'ZSA 24 • MONITORING AT MANS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cctv',
      locationTag: 'CAM-606 • STANOWISKO 09',
      otsTopic: 'guardian',
      otsLead: 'Guardian 3.0 rozpoznał silnik gry przeglądarkowej w 180 milisekund, zostawiając otwartą kartę Librusa.'
    },
    {
      title: 'ALERT CAM-603: KTOŚ PRÓBOWAŁ OTWORZYĆ ROBLOX PODCZAS ZASTĘPSTWA W SALI 603 — SYRENA NA VI PIĘTRZE',
      category: 'ZSA GUARDIAN • SALA 603',
      source: 'ZSA 24 • MONITORING AT MANS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cctv',
      locationTag: 'CAM-603 • SALA 603 (AT MANS)',
      otsTopic: 'guardian',
      otsLead: 'Kamera CAM-603 zarejestrowała błyskawiczną reakcję systemu oraz bezlitosne spojrzenie Mister E.'
    },
    {
      title: 'ZSA GUARDIAN PRZECHWYCIŁ STEAMSETUP.EXE UKRYTY POD NAZWĄ ZADANIE_CHEMIA_LAB5.EXE',
      category: 'ZSA GUARDIAN',
      source: 'ZSA 24 • MONITORING AT MANS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cctv',
      locationTag: 'CAM-606 • PRACOWNIA 509',
      otsTopic: 'guardian',
      otsLead: 'System wykrył kamuflaż instalatora w ułamku sekundy. Konto otrzymało wpis do rejestru naruszeń.'
    },
    {
      title: 'MONITORING CAM-606: WYKRYTO PRÓBĘ ODPALENIA LOKALNEGO LLM ORAZ CHATGPT W PRACOWNI 308',
      category: 'ZSA GUARDIAN • AI',
      source: 'ZSA 24 • MONITORING AT MANS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cctv',
      locationTag: 'CAM-606 • PRACOWNIA 308',
      otsTopic: 'guardian',
      otsLead: 'Wentylator procesora poprosił o azyl, a Guardian 3.0 zamknął podejrzane okno bez utraty projektu SQL.'
    },
    {
      title: 'BLOKADA GAME_SITE W PRACOWNI 509: UCZEŃ PRÓBOWAŁ GRAĆ W EAGLERCRAFT NA LEKCJI WEBOWEJ',
      category: 'ZSA GUARDIAN • GAME_SITE',
      source: 'ZSA 24 • MONITORING AT MANS',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cctv',
      locationTag: 'CAM-606 • PRACOWNIA 509',
      otsTopic: 'guardian',
      otsLead: 'Tłumaczenie, że „to test silnika WebGL na zaliczenie”, nie przekonało algorytmu Guardian 3.0.'
    },

    // --- SCENE 3: CAFETERIA (BUFET AT MANS ŁOMŻA) ---
    {
      title: 'PILNY KOMUNIKAT Z BUFETU AT MANS: OSTATNI PĄCZEK Z RÓŻĄ POD OCHRONĄ KOLEJKI UCZNIÓW AT MANS',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cafeteria',
      locationTag: 'ŁOMŻA • BUFET AT MANS',
      otsTopic: 'cafeteria',
      otsLead: 'Cena pączka osiągnęła 6.50 ZSA, a zapiekanki z serem zniknęły w pierwszej minucie długiej przerwy 11:30.'
    },
    {
      title: 'AUTOMAT Z KAWĄ W AT MANS ŁOMŻA OSIĄGNĄŁ SAMOŚWIADOMOŚĆ I PROSI O 3 ZŁOTE W MONETACH',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cafeteria',
      locationTag: 'ŁOMŻA • BUFET AT MANS',
      otsTopic: 'cafeteria',
      otsLead: 'Ciśnienie kawy utrzymuje się na poziomie 1018 hPa. Kolejka z VI piętra formuje się już od 7:50.'
    },
    {
      title: 'ZAPIEKANKI Z SEREM W BUFECIE AT MANS WYPRZEDANE W 74 SEKUNDY — KRYZYS PODAŻY O 11:30',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cafeteria',
      locationTag: 'ŁOMŻA • BUFET AT MANS • DŁUGA PRZERWA',
      otsTopic: 'cafeteria',
      otsLead: 'Uczniowie schodzący z sali 606 i 509 zastali wyłącznie jedną wystawową drożdżówkę z budyniem.'
    },
    {
      title: 'KAWA 500% Z BUFETU AT MANS PODNIOSŁA PRĘDKOŚĆ PISANIA KODU W S. 606 O 34 PROCENT',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cafeteria',
      locationTag: 'ŁOMŻA • BUFET AT MANS',
      otsTopic: 'cafeteria',
      otsLead: 'Niestety liczba niezamkniętych znaczników </table> wzrosła w tym samym czasie o 19 procent.'
    },
    {
      title: 'SZYBKI SPRINT PO WF W HALI H2 DO BUFETU AT MANS: UCZNIOWIE AT MANS POBILI REKORD SZKOŁY',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'cafeteria',
      locationTag: 'ŁOMŻA • BUFET AT MANS',
      otsTopic: 'cafeteria',
      otsLead: 'Nauczyciele wychowania fizycznego z H2 i H3 rozważają zaliczenie biegu po pączka na ocenę celującą.'
    },

    // --- SCENE 2: CORRIDOR (KORYTARZ VI PIĘTRO — 606, 603, 509, 308) ---
    {
      title: 'KORYTARZ VI PIĘTRO: TŁOK POD SALĄ 606 PO PLOTCE O ODWOŁANYM SPRAWDZIANIE Z DESKTOPU',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'corridor',
      locationTag: 'ŁOMŻA • KORYTARZ VI PIĘTRO',
      otsTopic: 'wifi',
      otsLead: 'Nasz reporter jest między drzwiami 606 a 603. Uczniowie AT MANS weryfikują doniesienia w Librusie.'
    },
    {
      title: 'DZWONEK NA DŁUGĄ PRZERWĘ 11:30 SPÓŹNIŁ SIĘ O 4 SEKUNDY — SAMORZĄD AT MANS ZAPOWIADA NOTĘ',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'corridor',
      locationTag: 'ŁOMŻA • KORYTARZ VI PIĘTRO',
      otsTopic: 'zsa',
      otsLead: 'Na korytarzu VI piętra panowało napięcie porównywalne z oczekiwaniem na wejście do sali 603.'
    },
    {
      title: 'UCZEŃ PRACOWNI ZROBIŁ GIT PUSH FORCE NA MAIN — ZESPÓŁ SZUKA GO MIĘDZY S. 606 A S. 509',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'corridor',
      locationTag: 'ŁOMŻA • KORYTARZ VI PIĘTRO',
      otsTopic: 'inf03',
      otsLead: 'Grupa projektowa próbuje odzyskać 300 linii kodu z lokalnego refloga przed dzwonkiem na lekcję.'
    },
    {
      title: 'DYŻURNY PRACOWNI ZGŁOSIŁ ZAGINIĘCIE MARKERA DO TABLICY I TRZECH KLAWISZY CTRL W S. 509',
      category: 'RELACJA NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'corridor',
      locationTag: 'ŁOMŻA • KORYTARZ V / VI PIĘTRO',
      otsTopic: 'zsa',
      otsLead: 'Klawisz F5 w pracowni baz danych 308 również wymaga wymiany po przedegzaminacyjnym maratonie.'
    },
    {
      title: 'KONTROLA HOLOGRAMÓW mZSA LEGITYMACJI NA KORYTARZU VI PIĘTRA — WSZYSCY Z PIECZĄTKĄ AT MANS',
      category: 'mZSA LEGITYMACJA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'corridor',
      locationTag: 'ŁOMŻA • KORYTARZ VI PIĘTRO',
      otsTopic: 'legitymacja',
      otsLead: 'Uczniowie dumnie prezentują cyfrowe odznaki „Przetrwał Salę 603” oraz „Czysty Kod bez AI”.'
    },

    // --- SCENE 5: INTERVIEW (AT MANS ŁOMŻA) ---
    {
      title: 'WYWIAD NA ŻYWO: ANONIMOWY UCZEŃ AT MANS ZDRADZA PRAWDĘ O ŚREDNIKU W SALI 606',
      category: 'WYWIAD NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'interview',
      locationTag: 'ŁOMŻA • AT MANS • ANONIMOWO',
      interviewSpeaker: 'UCZEŃ AT MANS (ŁOMŻA) • GŁOS I WIZERUNEK ZMIENIONE',
      interviewQuote: '„Szukałem tego średnika przez dwie lekcje w pracowni 606. Okazało się, że edytowałem kopię pliku na pulpicie.”'
    },
    {
      title: 'ŚWIADEK Z AT MANS NAPISAŁ POPRAWNY INNER JOIN W SALI 308 Z PAMIĘCI — KOLEDZY W SZOKU',
      category: 'WYWIAD NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'interview',
      locationTag: 'ŁOMŻA • AT MANS • SALA 308',
      interviewSpeaker: 'ŚWIADEK Z AT MANS (ŁOMŻA) • GŁOS ZMODULOWANY',
      interviewQuote: '„Nie otworzył żadnej notatki, po prostu wpisał INNER JOIN ON w sali 308 i serwer zwrócił wszystkie rekordy!”'
    },
    {
      title: 'SPOWIEDŹ ANONIMOWEGO PROGRAMISTY Z ŁOMŻY: UŻYŁEM CZTERECH BR ZAMIAST MARGIN-TOP',
      category: 'WYWIAD NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'interview',
      locationTag: 'ŁOMŻA • AT MANS • ANONIMOWO',
      interviewSpeaker: 'UCZEŃ AT MANS (ŁOMŻA) • WIZERUNEK UKRYTY',
      interviewQuote: '„Wiedziałem, że to źle, ale dzwonek w sali 509 był za minutę. Przepraszam cały konsorcjum W3C.”'
    },
    {
      title: 'ANONIMOWY UCZEŃ O ZASTĘPSTWIE W SALI 603: NAWET DŁUGOPIS BAŁ SIĘ KLIKNĄĆ PRZY ERNEŚCIE',
      category: 'WYWIAD NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'interview',
      locationTag: 'ŁOMŻA • AT MANS • SALA 603',
      interviewSpeaker: 'OCALAŁY Z S. 603 • AT MANS (ŁOMŻA)',
      interviewQuote: '„Kiedy na Librusie wyskoczyła sala 603, wyłączyłem nawet wibracje w zegarku. Za to dostałem pieczątkę w mZSA!”'
    },
    {
      title: 'CYTAT DNIA Z ODPOWIEDZI USTNEJ W AT MANS ŁOMŻA: ROUTER MA TRZY ANTENKI, WIĘC TO WARSTWA TRZECIA',
      category: 'WYWIAD NA ŻYWO',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'interview',
      locationTag: 'ŁOMŻA • AT MANS • ANONIMOWO',
      interviewSpeaker: 'UCZEŃ AT MANS (ŁOMŻA) • WIZERUNEK ZAMAZANY',
      interviewQuote: '„Switch w sali 606 ma dwadzieścia cztery porty, więc byłem pewien, że pracuje w warstwie dwudziestej czwartej.”'
    },

    // --- SCENE 7: WEATHER (STUDIO METEO AT MANS ŁOMŻA) ---
    {
      title: 'PROGNOZA AT MANS ŁOMŻA: FRONT RYGORU 999% NAD VI PIĘTREM I 85% SZANS NA KARTKÓWKĘ SQL W S. 308',
      category: 'POGODA SZKOLNA',
      source: 'ZSA 24 • STUDIO METEO ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'weather',
      locationTag: 'ŁOMŻA • STUDIO METEO AT MANS',
      otsTopic: 'exam',
      otsLead: 'Nad VI piętrem (s. 606 / 603 / 600) utrzymuje się niż egzaminacyjny. Na parterze w bufecie wyż kawowy 1018 hPa.'
    },
    {
      title: 'RADAR METEO ŁOMŻA: NAD PRACOWNIĄ 509 TEMPERATURA IDEALNA DO PODGRZEWANIA TOSTÓW Z LAPTOPA',
      category: 'POGODA SZKOLNA',
      source: 'ZSA 24 • STUDIO METEO ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'weather',
      locationTag: 'ŁOMŻA • STUDIO METEO AT MANS',
      otsTopic: 'wifi',
      otsLead: 'Biomet na V piętrze (s. 509 / 505 / 504) pozostaje niekorzystny dla osób bez lokalnego commita.'
    },
    {
      title: 'STABILNE CHŁODZENIE W LAB5 I NA HALI H2-H3: FRONT BURZOWY NAD S. 606 OSŁABNIE PO 15:05',
      category: 'POGODA SZKOLNA',
      source: 'ZSA 24 • STUDIO METEO ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'weather',
      locationTag: 'ŁOMŻA • STUDIO METEO AT MANS',
      otsTopic: 'exam',
      otsLead: 'Po lekcji matematyki w s. 100 prognozowane są przejaśnienia i spadek obciążenia serwera baz w s. 308.'
    },
    {
      title: 'OSTRZEŻENIE METEO DLA III PIĘTRA: SILNE OPADY KWEREND JOIN W SALI 308 I SŁÓWEK W S. 306',
      category: 'POGODA SZKOLNA',
      source: 'ZSA 24 • STUDIO METEO ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'weather',
      locationTag: 'ŁOMŻA • STUDIO METEO AT MANS',
      otsTopic: 'exam',
      otsLead: 'Synoptycy ZSA 24 zalecają zabranie parasola składniowego i zapasowego długopisu na polski w s. 505.'
    },

    // --- SCENE 8: CONTRACTS (BIURO KONTRAKTÓW ZSA ŁOMŻA) ---
    {
      title: 'BIURO KONTRAKTÓW ZSA ŁOMŻA: REKORDOWA LICZBA PODPISÓW UCZNIÓW AT MANS PRZED WYSTAWIANIEM OCEN',
      category: 'RAPORT KONTRAKTÓW',
      source: 'ZSA 24 • ZSA BIZNES ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'contracts',
      locationTag: 'ŁOMŻA • BIURO KONTRAKTÓW ZSA',
      otsTopic: 'contract',
      otsLead: 'Dział Archiwizacji AT MANS zamówił trzecią szafę pancerną na 7-stronicowe Kontrakty Lojalnościowe.'
    },
    {
      title: 'ZSA COIN PRZEBIŁ 420 ZŁ NA PARKIECIE AT MANS ŁOMŻA — ROŚNIE POPYT NA TARCZĘ ANTY-KONTRAKTOWĄ',
      category: 'ZSA BIZNES',
      source: 'ZSA 24 • ZSA BIZNES ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'contracts',
      locationTag: 'ŁOMŻA • BIURO KONTRAKTÓW ZSA',
      otsTopic: 'market',
      otsLead: 'Analitycy szkolni wiążą wzrost kursu z poniedziałkowym zastępstwem w sali 603 oraz kartkówką w s. 308.'
    },
    {
      title: 'ŚREDNI CZAS PODPISYWANIA KONTRAKTU ZSA MYSZKĄ W ŁOMŻY SPADŁ DO 11.4 SEKUNDY',
      category: 'RAPORT KONTRAKTÓW',
      source: 'ZSA 24 • ZSA BIZNES ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'contracts',
      locationTag: 'ŁOMŻA • BIURO KONTRAKTÓW ZSA',
      otsTopic: 'contract',
      otsLead: 'Jeden z uczniów AT MANS podpisał akt rysując pingwina z wyraźnym dziobem i odznaką mZSA.'
    },
    {
      title: 'KOŁO FORTUNY ZSA: TRZY OSOBY Z AT MANS TRAFIŁY NA BŁYSKAWICZNĄ KARTKÓWKĘ Z INF.03',
      category: 'ZSA BIZNES',
      source: 'ZSA 24 • ZSA BIZNES ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'contracts',
      locationTag: 'ŁOMŻA • BIURO KONTRAKTÓW ZSA',
      otsTopic: 'market',
      otsLead: 'Szczęściarz z drugiego rzędu w s. 606 wylosował wcześniej Tarczę Anty-Kontraktową 30 sekund przed lekcją.'
    },

    // --- SCENE 1: STUDIO GŁÓWNE ZSA 24 (ŁOMŻA • AT MANS) ---
    {
      title: 'CKE ROZWAŻA PYTANIE: DLACZEGO MÓJ CSS DZIAŁA W S. 606 NA FIREFOXIE, A W CHROME PŁACZE',
      category: 'KRAJ I SZKOŁA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'inf03',
      otsLead: 'Komisja egzaminacyjna analizuje ponad 400 arkuszy z użyciem 47 reguł !important w jednym pliku.'
    },
    {
      title: 'PREMIERA mZSA LEGITYMACJI 9.4.1 W AT MANS ŁOMŻA: HOLOGRAM ŚWIECI JAŚNIEJ NIŻ PROJEKTOR W S. 100',
      category: 'mZSA LEGITYMACJA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'legitymacja',
      otsLead: 'Nowa karta z trybem prywatnym i ośmioma pieczątkami 30 września podbija korytarze AT MANS.'
    },
    {
      title: 'HASŁO DO WI-FI W AT MANS ZMIENIONE Z MANS1234 NA MANS12345 — EKSPERCI CHWALĄ CYBERBEZPIECZEŃSTWO',
      category: 'KRAJ I SZKOŁA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'wifi',
      otsLead: 'Po restarcie routera ping z sali 606 do sali 308 spadł z 999 ms do stabilnych 420 ms.'
    },
    {
      title: 'PRZEŁOM W AT MANS: UCZEŃ WYŚRODKOWAŁ DIV W PIONIE ZA PIERWSZYM PODEJŚCIEM BEZ DOKUMENTACJI',
      category: 'KRAJ I SZKOŁA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'inf03',
      otsLead: 'Świadkowie z pracowni 606 potwierdzają użycie display: flex oraz align-items: center z pamięci.'
    },
    {
      title: 'KOMISJA ESTETYKI AT MANS ZAKAZAŁA COMIC SANS W PREZENTACJACH Z GEOGRAFII W SALI 207',
      category: 'KRAJ I SZKOŁA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'zsa',
      otsLead: 'Za złamanie uchwały grozi -20 punktów w Dzienniku ZSA oraz obowiązkowy wykład o typografii.'
    },
    {
      title: 'OFICJALNY PORTAL LIBRUS SYNERGIA NA BIAŁEJ LIŚCIE GUARDIAN 3.0 — MOŻNA SPRAWDZAĆ OCENY BEZ SYRENY',
      category: 'LIBRUS • SYSTEM',
      source: 'ZSA 24 • AT MANS ŁOMŻA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'schedule',
      otsLead: 'Bezpieczne połączenie z portal.librus.pl działa bez ingerencji ZSA OS, a gry w przeglądarce nadal są blokowane.'
    },
    {
      title: 'PLIK NOWY_FOLDER_2_OSTATECZNY_V9 NA PULPICIE W S. 606 OBCHODZI DZIŚ TRZECIE URODZINY',
      category: 'KRAJ I SZKOŁA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'zsa',
      otsLead: 'Wewnątrz znaleziono prezentację z biologii z s. 504 oraz skrót do nieistniejącego dysku sieciowego.'
    },
    {
      title: 'AMBASADORZY USB W AT MANS ŁOMŻA: JEDEN PENDRIVE 32 GB ODWIEDZIŁ DZIŚ S. 606, S. 509 I S. 308',
      category: 'KRAJ I SZKOŁA',
      source: 'ZSA 24 • FIKCJA SATYRYCZNA',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'studio',
      locationTag: 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24',
      otsTopic: 'zsa',
      otsLead: 'Dział Promocji ZSA potwierdza rekordową liczbę dobrowolnych instalacji ZSA OS 9.4.1 w Łomży.'
    },

    // --- SCENE 11: UPDATE CHANGELOG (ZSA OS 9.4.1) ---
    {
      title: 'BARDZO WAŻNA AKTUALIZACJA ZSA OS 9.4.1 ZAINSTALOWANA: RYGOR SALI 603 WZROSŁ O 14 PROCENT',
      category: 'AKTUALIZACJA 9.4.1',
      source: 'ZSA 24 • CENTRUM AKTUALIZACJI',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'update_changelog',
      locationTag: 'ZSA OS 9.4.1 • RAPORT PO AKTUALIZACJI',
      otsTopic: 'zsa',
      otsLead: 'Nowa łatka usprawniła liczenie punktów w Dzienniku, uszczelniła bufet oraz zoptymalizowała hologram mZSA.'
    },

    // --- SCENE 12: SECRET BREACH (HAKER M.) ---
    {
      title: 'ZAKŁÓCENIA NA ANTENIE ZSA 24: TAJEMNICZY HAKER M. NADAJE SYGNAŁ Z WNĘTRZA RDZENIA ZSA OS 9.4.1',
      category: 'PRZEŁAMANIE • HAKER M.',
      source: 'ZSA 24 • SYGNAŁ NIEZNANY',
      isFiction: true,
      isLiveEvent: false,
      sceneHint: 'secret_breach',
      locationTag: 'SYGNAŁ PRZECHWYCONY • HAKER M.',
      otsTopic: 'guardian',
      otsLead: 'Technicy ZSA wykryli dziwną kombinację CTRL+ALT+ENTER pojawiającą się w zakłóconych reklamach na pulpicie.'
    }
  ];

  const INTERVIEW_FALLBACK_QUOTES = [
    {
      speaker: 'UCZEŃ AT MANS (ŁOMŻA) • GŁOS I WIZERUNEK ZMIENIONE',
      quote: '„U mnie na localhost w pracowni 606 wszystko działało pięć minut temu, przysięgam na wszystkie tabele SQL z sali 308!”'
    },
    {
      speaker: 'UCZEŃ AT MANS (ŁOMŻA) • WIZERUNEK UKRYTY',
      quote: '„Kliknąłem Poki.com całkowicie przypadkiem, myszka sama zjechała mi z Librusa na pasek zakładek!”'
    },
    {
      speaker: 'DYŻURNY AT MANS (ŁOMŻA) • GŁOS ZMODULOWANY',
      quote: '„W bufecie AT MANS widziałem ostatnią zapiekankę o 11:31. Minutę później zniknęła bez śladu.”'
    },
    {
      speaker: 'OCALAŁY Z S. 603 • AT MANS (ŁOMŻA)',
      quote: '„Kiedy Mister E. wszedł do sali 603, nawet wentylatory komputerów w sąsiedniej 606 przeszły w tryb bezgłośny.”'
    }
  ];

  // ==================== STATE ====================
  let activeScene = 'studio';
  let playlistIndex = 0;
  let isTransitioning = false;
  let autoDirectorTimer = null;
  let holdProgram = false;
  let talkingTimeout = null;
  let stingerTimeout = null;
  let currentNews = Object.assign({}, FALLBACK_PLAYLIST.find((item) => item.sceneHint === 'studio') || FALLBACK_PLAYLIST[0]); // Start on Studio (AT MANS Łomża)
  let liveNewsQueue = [];

  let weeklyScheduleData = null; // Normalized map { 1: { dayName, lessons: [...] }, ... }
  let liveScheduleOverride = null; // Optional liveSchedule payload from C# state_update
  let librusState = null; // Optional state.librus { isConnected, className, weeklySchedule }
  let latestUpdateChangelog = {
    version: 'ZSA OS 9.4.1',
    title: 'RAPORT PO BARDZO WAŻNEJ AKTUALIZACJI',
    highlights: [
      'Zwiększono rygor Mister E. w Sali 603 o dodatkowe 14% bez zapowiedzi.',
      'Dodano automatyczną kalibrację ciszy przed kartkówkami z SQL w pracowni 308.',
      'Zoptymalizowano hologram mZSA Legitymacji 9.4.1 — świeci mocniej niż rzutnik w s. 100.',
      'Naprawiono rzadki błąd pozwalający zamknąć reklamę ZSA w 14. sekundzie.',
      'Zaktualizowano kurs pączka z różą w bufecie AT MANS oraz stabilność BufetFS.'
    ]
  };

  let yearlyContracts = {
    year: 2026,
    totalSigned: 342,
    deltaPercent: 18.4,
    trendLabel: '+18.4%'
  };

  const monthlyBaseline = [
    { label: 'STY', val: 19 },
    { label: 'LUT', val: 24 },
    { label: 'MAR', val: 31 },
    { label: 'KWI', val: 28 },
    { label: 'MAJ', val: 42 },
    { label: 'CZE', val: 37 },
    { label: 'LIP', val: 15 },
    { label: 'SIE', val: 20 },
    { label: 'WRZ', val: 39 },
    { label: 'PAŹ', val: 46 },
    { label: 'LIS', val: 51, current: true }
  ];

  const cctvLogEntries = [
    { time: '12:04:18', tag: 'POKI.COM (GAME_SITE)', detail: 'BLOKADA PRZEGLĄDARKI • SALA 606 (-45 PKT)' },
    { time: '11:52:40', tag: 'CHATGPT.COM (AI)', detail: 'DETEKCJA AI • SALA 308 (-35 PKT)' },
    { time: '11:39:12', tag: 'STEAMSETUP.EXE', detail: 'ZATRZYMANO INSTALATOR • SALA 509 (-40 PKT)' },
    { time: '11:18:05', tag: 'ROBLOX (CAM-603)', detail: 'ALERT RYGORU • SALA 603 (-45 PKT)' }
  ];

  const dynamicTickerHeadlines = [];

  // ==================== DOM REFERENCES ====================
  const sceneElements = {};
  VALID_SCENES.forEach((name) => {
    sceneElements[name] = document.getElementById('scene-' + name);
  });

  const cornerBugEl = document.getElementById('tv-corner-bug');
  const bugLocationEl = document.getElementById('bug-location-strip');
  const bottomDockEl = document.getElementById('tv-bottom-dock');
  const lowerThirdEl = document.getElementById('tv-lower-third');
  const categoryEl = document.getElementById('category-tag');
  const headlineEl = document.getElementById('headline-title');
  const sourceEl = document.getElementById('source-tag');
  const clockEl = document.getElementById('tv-clock');
  const tickerTrackEl = document.getElementById('ticker-track');
  const btnAcknowledge = document.getElementById('btn-acknowledge');
  const ackLabelEl = document.getElementById('ack-label');

  const studioAnchorSvg = document.getElementById('studio-anchor-svg');
  const studioOtsCard = document.getElementById('studio-ots-card');
  const otsKickerEl = document.getElementById('ots-kicker');
  const otsVisualEl = document.getElementById('ots-visual');
  const otsTitleEl = document.getElementById('ots-title');
  const otsLeadEl = document.getElementById('ots-lead');

  const corridorFeedLocEl = document.getElementById('corridor-feed-loc');
  const cafeteriaFeedLocEl = document.getElementById('cafeteria-feed-loc');
  const lab204FeedLocEl = document.getElementById('lab204-feed-loc');
  const room603FeedLocEl = document.getElementById('room603-feed-loc');
  const room603StatusNoteEl = document.getElementById('room603-status-note');

  const interviewSpeakerEl = document.getElementById('interview-speaker');
  const interviewQuoteEl = document.getElementById('interview-quote');

  const cctvCamIdEl = document.getElementById('cctv-cam-id');
  const cctvTimecodeEl = document.getElementById('cctv-timecode');
  const cctvDetTargetEl = document.getElementById('cctv-det-target');
  const cctvLogListEl = document.getElementById('cctv-log-list');

  const contractsYearEl = document.getElementById('contracts-year');
  const contractsCountEl = document.getElementById('contracts-count');
  const contractsTrendEl = document.getElementById('contracts-trend');
  const contractsTrendTextEl = document.getElementById('contracts-trend-text');
  const monthlyChartEl = document.getElementById('monthly-chart');

  const bizPriceZsaEl = document.getElementById('biz-price-zsa');
  const bizChgZsaEl = document.getElementById('biz-chg-zsa');

  // Scene 10: Schedule Live DOM refs
  const schedHeadingEl = document.getElementById('sched-heading');
  const schedDayLabelEl = document.getElementById('sched-day-label');
  const schedBellBoxEl = document.getElementById('sched-bell-box');
  const schedBellLabelEl = document.getElementById('sched-bell-label');
  const schedCountdownEl = document.getElementById('sched-countdown');
  const schedUnlinkedPanelEl = document.getElementById('sched-unlinked-panel');
  const schedMainGridEl = document.getElementById('sched-main-grid');
  const sched603CalloutEl = document.getElementById('sched-603-callout');
  const sched603MsgEl = document.getElementById('sched-603-msg');
  const schedRowsEl = document.getElementById('sched-rows');
  const schedSpotlightCardEl = document.getElementById('sched-spotlight-card');
  const schedSpotKickerEl = document.getElementById('sched-spot-kicker');
  const schedSpotRoomEl = document.getElementById('sched-spot-room');
  const schedSpotSubjectEl = document.getElementById('sched-spot-subject');
  const schedSpotTimeEl = document.getElementById('sched-spot-time');
  const schedProgressFillEl = document.getElementById('sched-progress-fill');
  const schedNextSubjectEl = document.getElementById('sched-next-subject');
  const schedNextTimeEl = document.getElementById('sched-next-time');
  const schedBannerNoteEl = document.getElementById('sched-banner-note');

  // Scene 11: Update Changelog DOM refs
  const updHeadingEl = document.getElementById('upd-heading');
  const updVersionValEl = document.getElementById('upd-version-val');
  const updHighlightsListEl = document.getElementById('upd-highlights-list');
  const updEngineerNoteEl = document.getElementById('upd-engineer-note');

  // Scene 12: Secret Breach (Haker M.) DOM refs
  const breachHeadlineEl = document.getElementById('breach-headline');
  const breachLeadEl = document.getElementById('breach-lead');

  const sceneWipeEl = document.getElementById('scene-wipe');
  const breakingStingerEl = document.getElementById('breaking-stinger');
  const stingerTitleEl = document.getElementById('stinger-title');
  const stingerSubtitleEl = document.getElementById('stinger-subtitle');

  // ==================== OTS CRISP BROADCAST VECTOR GRAPHICS ====================
  function getOtsSvg(topic) {
    switch (topic) {
      case 'room603':
        return `<svg viewBox="0 0 120 120" fill="none">
          <rect x="26" y="14" width="68" height="92" fill="#13111C" stroke="#DC2626" stroke-width="3.5"/>
          <rect x="34" y="22" width="52" height="14" fill="#F97316" opacity="0.85"/>
          <rect x="36" y="46" width="48" height="28" fill="#060B17" stroke="#F97316" stroke-width="2"/>
          <text x="60" y="67" text-anchor="middle" font-family="Bahnschrift, sans-serif" font-weight="800" font-size="20" fill="#F97316">603</text>
          <circle cx="82" cy="84" r="3.5" fill="#DC2626"/>
          <line x1="20" y1="106" x2="100" y2="106" stroke="#F97316" stroke-width="4"/>
        </svg>`;
      case 'schedule':
        return `<svg viewBox="0 0 120 120" fill="none">
          <rect x="14" y="20" width="92" height="82" fill="#0F172A" stroke="#3B82F6" stroke-width="3"/>
          <rect x="14" y="20" width="92" height="18" fill="#F97316"/>
          <text x="60" y="33" text-anchor="middle" font-family="Bahnschrift, sans-serif" font-weight="800" font-size="11" fill="#060B17">AT MANS</text>
          <line x1="24" y1="52" x2="96" y2="52" stroke="#F8FAFC" stroke-width="3"/>
          <line x1="24" y1="68" x2="88" y2="68" stroke="#F97316" stroke-width="3"/>
          <line x1="24" y1="84" x2="76" y2="84" stroke="#94A3B8" stroke-width="3"/>
        </svg>`;
      case 'legitymacja':
        return `<svg viewBox="0 0 120 120" fill="none">
          <rect x="12" y="24" width="96" height="68" fill="#0F172A" stroke="#F97316" stroke-width="3.2"/>
          <rect x="12" y="24" width="96" height="14" fill="#DC2626"/>
          <rect x="22" y="46" width="24" height="32" fill="#1E293B" stroke="#38BDF8" stroke-width="2"/>
          <line x1="54" y1="52" x2="98" y2="52" stroke="#F8FAFC" stroke-width="3.5"/>
          <line x1="54" y1="64" x2="90" y2="64" stroke="#94A3B8" stroke-width="3"/>
          <line x1="54" y1="76" x2="82" y2="76" stroke="#F97316" stroke-width="3"/>
        </svg>`;
      case 'guardian':
        return `<svg viewBox="0 0 120 120" fill="none">
          <path d="M60 12 L102 28 V58 C102 84 84 102 60 110 C36 102 18 84 18 58 V28 Z" fill="#171E34" stroke="#DC2626" stroke-width="4"/>
          <path d="M60 28 L86 38 V58 C86 76 74 88 60 94 C46 88 34 76 34 58 V38 Z" fill="rgba(220,38,38,0.16)"/>
          <line x1="60" y1="42" x2="60" y2="66" stroke="#F8FAFC" stroke-width="5" stroke-linecap="square"/>
          <rect x="57" y="74" width="6" height="6" fill="#F97316"/>
        </svg>`;
      case 'inf03':
        return `<svg viewBox="0 0 120 120" fill="none">
          <rect x="12" y="18" width="96" height="68" fill="#0F172A" stroke="#3B82F6" stroke-width="3.5"/>
          <rect x="12" y="18" width="96" height="14" fill="#1E293B"/>
          <polyline points="36,50 24,60 36,70" stroke="#F97316" stroke-width="4" stroke-linecap="square"/>
          <polyline points="84,50 96,60 84,70" stroke="#F97316" stroke-width="4" stroke-linecap="square"/>
          <line x1="66" y1="44" x2="54" y2="76" stroke="#F8FAFC" stroke-width="3.5"/>
          <rect x="44" y="86" width="32" height="10" fill="#334155"/>
          <rect x="30" y="96" width="60" height="6" fill="#475569"/>
        </svg>`;
      case 'cafeteria':
        return `<svg viewBox="0 0 120 120" fill="none">
          <rect x="24" y="42" width="56" height="52" fill="#1E293B" stroke="#F97316" stroke-width="3.5"/>
          <path d="M80 50 H94 V76 H80" stroke="#F97316" stroke-width="3.5" fill="none"/>
          <rect x="34" y="58" width="36" height="12" fill="#F97316"/>
          <line x1="40" y1="32" x2="40" y2="18" stroke="#F8FAFC" stroke-width="3"/>
          <line x1="52" y1="32" x2="52" y2="14" stroke="#F8FAFC" stroke-width="3"/>
          <line x1="64" y1="32" x2="64" y2="18" stroke="#F8FAFC" stroke-width="3"/>
          <line x1="16" y1="98" x2="104" y2="98" stroke="#475569" stroke-width="4"/>
        </svg>`;
      case 'contract':
        return `<svg viewBox="0 0 120 120" fill="none">
          <rect x="22" y="14" width="66" height="90" fill="#F8FAFC" stroke="#94A3B8" stroke-width="3"/>
          <rect x="22" y="14" width="66" height="16" fill="#0C152B"/>
          <line x1="34" y1="44" x2="76" y2="44" stroke="#334155" stroke-width="3.5"/>
          <line x1="34" y1="58" x2="72" y2="58" stroke="#64748B" stroke-width="3"/>
          <line x1="34" y1="72" x2="64" y2="72" stroke="#64748B" stroke-width="3"/>
          <circle cx="84" cy="86" r="18" fill="#DC2626" stroke="#F8FAFC" stroke-width="3"/>
          <text x="84" y="90" text-anchor="middle" font-family="Bahnschrift, sans-serif" font-weight="800" font-size="11" fill="#FFFFFF">ZSA</text>
        </svg>`;
      case 'wifi':
        return `<svg viewBox="0 0 120 120" fill="none">
          <path d="M18 48 A58 58 0 0 1 102 48" stroke="#38BDF8" stroke-width="4.5" fill="none"/>
          <path d="M32 64 A40 40 0 0 1 88 64" stroke="#F8FAFC" stroke-width="4.5" fill="none"/>
          <path d="M46 80 A22 22 0 0 1 74 80" stroke="#F97316" stroke-width="4.5" fill="none"/>
          <rect x="55" y="90" width="10" height="10" fill="#F97316"/>
        </svg>`;
      case 'market':
        return `<svg viewBox="0 0 120 120" fill="none">
          <line x1="16" y1="98" x2="104" y2="98" stroke="#475569" stroke-width="3"/>
          <line x1="16" y1="20" x2="16" y2="98" stroke="#475569" stroke-width="3"/>
          <rect x="28" y="68" width="12" height="30" fill="#3B82F6"/>
          <rect x="48" y="54" width="12" height="44" fill="#3B82F6"/>
          <rect x="68" y="42" width="12" height="56" fill="#F97316"/>
          <rect x="88" y="26" width="12" height="72" fill="#16A34A"/>
          <polyline points="26,56 54,42 74,34 96,18" stroke="#F8FAFC" stroke-width="3" fill="none"/>
        </svg>`;
      case 'exam':
        return `<svg viewBox="0 0 120 120" fill="none">
          <polygon points="60,18 108,42 60,66 12,42" fill="#1E293B" stroke="#F97316" stroke-width="3.5"/>
          <path d="M32 54 V80 C32 90 46 96 60 96 C74 96 88 90 88 80 V54" stroke="#F8FAFC" stroke-width="3.5" fill="#0F172A"/>
          <line x1="100" y1="46" x2="100" y2="82" stroke="#F97316" stroke-width="3.5"/>
          <rect x="96" y="80" width="8" height="10" fill="#F97316"/>
        </svg>`;
      default:
        return `<svg viewBox="0 0 120 120" fill="none">
          <circle cx="60" cy="60" r="44" stroke="#2563EB" stroke-width="2.5"/>
          <ellipse cx="60" cy="60" rx="22" ry="44" stroke="#3B82F6" stroke-width="2"/>
          <line x1="16" y1="60" x2="104" y2="60" stroke="#3B82F6" stroke-width="2"/>
          <rect x="22" y="46" width="48" height="28" fill="#F97316"/>
          <rect x="70" y="46" width="28" height="28" fill="#F8FAFC"/>
          <text x="46" y="66" text-anchor="middle" font-family="Bahnschrift, sans-serif" font-weight="800" font-size="16" fill="#060B17">ZSA</text>
          <text x="84" y="66" text-anchor="middle" font-family="Bahnschrift, sans-serif" font-weight="800" font-size="16" fill="#060B17">24</text>
        </svg>`;
    }
  }

  // ==================== SCENE INFERENCE & ROUTING (ALL 10 SCENES) ====================
  function inferTopicFromNews(news) {
    if (news && news.otsTopic) return news.otsTopic;
    const text = (((news && news.category) || '') + ' ' + ((news && news.title) || '')).toUpperCase();
    if (text.includes('603') || text.includes('MISTER E') || text.includes('AGENT P') || text.includes('KULT')) return 'room603';
    if (text.includes('LEGITYMACJ') || text.includes('MZSA')) return 'legitymacja';
    if (text.includes('PLAN') || text.includes('TABLICA DNIA') || text.includes('LIBRUS') || text.includes('ROZKŁAD')) return 'schedule';
    if (text.includes('GUARDIAN') || text.includes('ZATRZYMAN') || text.includes('INSTALATOR') || text.includes('ALARM') || text.includes('GAME_SITE') || text.includes('POKI')) return 'guardian';
    if (text.includes('KONTRAKT')) return 'contract';
    if (text.includes('BUFET') || text.includes('SKLEPIK') || text.includes('KAWA') || text.includes('PĄCZEK') || text.includes('ZAPIEKANK')) return 'cafeteria';
    if (text.includes('INF.03') || text.includes('PHP') || text.includes('SQL') || text.includes('XAMPP') || text.includes('CSS') || text.includes('HTML') || text.includes('606') || text.includes('509') || text.includes('308')) return 'inf03';
    if (text.includes('WI-FI') || text.includes('WIFI') || text.includes('SIECI') || text.includes('ROUTER') || text.includes('LAN')) return 'wifi';
    if (text.includes('GIEŁD') || text.includes('COIN') || text.includes('MARKET') || text.includes('BIZNES')) return 'market';
    if (text.includes('EGZAMIN') || text.includes('KARTKÓWK') || text.includes('SPRAWDZIAN')) return 'exam';
    return 'zsa';
  }

  function inferSceneFromNews(news) {
    const hinted = normalizeSceneName(news && news.sceneHint);
    if (hinted) return hinted;

    const cat = ((news && news.category) || '').toUpperCase();
    const title = ((news && news.title) || '').toUpperCase();
    const combined = cat + ' ' + title;

    if (
      combined.includes('HAKER M') ||
      combined.includes('PRZEŁAMANIE') ||
      combined.includes('CTRL+ALT+ENTER') ||
      combined.includes('MISTER W') ||
      combined.includes('PROTOKÓŁ ZERO') ||
      combined.includes('RDZEŃ ZSA')
    ) {
      return 'secret_breach';
    }
    if (
      combined.includes('AKTUALIZACJ') ||
      combined.includes('CHANGELOG') ||
      combined.includes('8.0') ||
      combined.includes('7.0.1') ||
      combined.includes('ŁATKA')
    ) {
      return 'update_changelog';
    }
    if (
      cat.includes('ZATRZYMAN') ||
      cat.includes('GUARDIAN') ||
      cat.includes('INSTALATOR') ||
      cat.includes('DETEKCJA') ||
      cat.includes('GAME_SITE') ||
      title.includes('PRZECHWYCIŁ') ||
      title.includes('ZABLOKOWAŁ') ||
      title.includes('STEAM') ||
      title.includes('POKI') ||
      title.includes('CRAZYGAMES') ||
      title.includes('ROBLOX')
    ) {
      return 'cctv';
    }
    if (
      combined.includes('603') ||
      combined.includes('MISTER E') ||
      combined.includes('AGENT P') ||
      combined.includes('KULT') ||
      combined.includes('RYGOR')
    ) {
      return 'room603';
    }
    if (
      cat.includes('PLAN') ||
      cat.includes('TABLICA') ||
      combined.includes('PLAN LEKCJI') ||
      combined.includes('TABLICA DNIA') ||
      combined.includes('ROZKŁAD') ||
      combined.includes('DO DZWONKA')
    ) {
      return 'schedule_live';
    }
    if (cat.includes('KONTRAKT') || cat.includes('BIZNES') || cat.includes('GIEŁD') || title.includes('KONTRAKT')) {
      return 'contracts';
    }
    if (cat.includes('POGOD') || cat.includes('METEO') || title.includes('KARTKÓWK') || title.includes('SERWEROWNI')) {
      return 'weather';
    }
    if (cat.includes('WYWIAD') || (news && news.interviewQuote) || title.includes('CYTAT')) {
      return 'interview';
    }
    if (combined.includes('BUFET') || combined.includes('SKLEPIK') || combined.includes('PĄCZEK') || combined.includes('ZAPIEKANK') || combined.includes('KAWA')) {
      return 'cafeteria';
    }
    if (
      combined.includes('606') ||
      combined.includes('509') ||
      combined.includes('308') ||
      combined.includes('600') ||
      combined.includes('INF.03') ||
      combined.includes('XAMPP') ||
      combined.includes('PHP') ||
      combined.includes('SQL') ||
      combined.includes('DRUKARK')
    ) {
      return 'lab204';
    }
    if (combined.includes('KORYTARZ') || combined.includes('DZWONEK') || combined.includes('DYŻURN')) {
      return 'corridor';
    }
    return 'studio';
  }

  function pickAnchorExpression(news) {
    const cat = ((news && news.category) || '').toUpperCase();
    const title = ((news && news.title) || '').toUpperCase();
    if ((news && news.isLiveEvent) || cat.includes('PILNE') || cat.includes('GUARDIAN') || cat.includes('ALARM') || title.includes('603')) {
      return 'serious';
    }
    if (title.includes('WYBUCH') || title.includes('DRAMAT') || title.includes('DELETE FROM') || title.includes('SZOK') || title.includes('AGENT P')) {
      return 'shocked';
    }
    if (cat.includes('HUMOR') || title.includes('PINGWIN') || title.includes('COMIC SANS') || title.includes('ARCH LINUX')) {
      return 'amused';
    }
    return 'normal';
  }

  function setAnchorExpression(expr) {
    if (!studioAnchorSvg) return;
    studioAnchorSvg.classList.remove('expr-normal', 'expr-serious', 'expr-amused', 'expr-shocked');
    studioAnchorSvg.classList.add('expr-' + (expr || 'normal'));
  }

  function triggerAnchorSpeech(durationMs) {
    if (!studioAnchorSvg) return;
    if (talkingTimeout) clearTimeout(talkingTimeout);
    studioAnchorSvg.classList.add('talking');
    talkingTimeout = setTimeout(() => {
      studioAnchorSvg.classList.remove('talking');
    }, durationMs || 7500);
  }

  // ==================== LIVE SCHEDULE ENGINE (SCENE 10) ====================
  function parseTimeToSec(hhmm) {
    const parts = String(hhmm || '00:00').split(':');
    const h = parseInt(parts[0], 10) || 0;
    const m = parseInt(parts[1], 10) || 0;
    return h * 3600 + m * 60;
  }

  function formatMmSs(totalSec) {
    const clamped = Math.max(0, Math.floor(totalSec));
    const hrs = Math.floor(clamped / 3600);
    const mins = Math.floor((clamped % 3600) / 60);
    const secs = clamped % 60;
    if (hrs > 0) {
      return `${String(hrs).padStart(2, '0')}:${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
    }
    return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
  }

  function normalizeWeeklySchedulePayload(raw) {
    if (!raw) return null;
    const result = {};
    const dayNameMap = {
      monday: 1, poniedziałek: 1, poniedzialek: 1, '1': 1,
      tuesday: 2, wtorek: 2, '2': 2,
      wednesday: 3, środa: 3, sroda: 3, '3': 3,
      thursday: 4, czwartek: 4, '4': 4,
      friday: 5, piątek: 5, piatek: 5, '5': 5
    };
    const defaultNames = { 1: 'PONIEDZIAŁEK', 2: 'WTOREK', 3: 'ŚRODA', 4: 'CZWARTEK', 5: 'PIĄTEK' };

    const entries = Array.isArray(raw) ? raw : Object.values(raw);
    entries.forEach((dayObj) => {
      if (!dayObj || typeof dayObj !== 'object') return;
      const rawDay = dayObj.dayOfWeek !== undefined ? dayObj.dayOfWeek : (dayObj.DayOfWeek !== undefined ? dayObj.DayOfWeek : (dayObj.dayName || dayObj.DayName || ''));
      const key = dayNameMap[String(rawDay).trim().toLowerCase()];
      if (!key) return;
      const rawLessons = dayObj.lessons || dayObj.Lessons || [];
      const lessons = rawLessons.map((l) => {
        const slotNum = Number(l.slot || l.Slot || l.lessonNumber || l.LessonNumber || 1);
        const bell = BELL_SLOTS.find((b) => b.slot === slotNum);
        const start = l.startTime || l.StartTime || (bell ? bell.start : '08:00');
        const end = l.endTime || l.EndTime || (bell ? bell.end : '08:45');
        const timeStr = l.time || l.Time || l.timeRange || l.TimeRange || `${start}-${end}`;
        return {
          slot: slotNum,
          time: timeStr,
          subject: l.subject || l.Subject || 'Zajęcia AT MANS',
          room: l.room || l.Room || 's. 606',
          isSubstitution: Boolean(l.isSubstitution || l.IsSubstitution),
          note: l.note || l.Note || ''
        };
      });
      if (lessons.length > 0) {
        result[key] = {
          dayName: String(dayObj.dayName || dayObj.DayName || defaultNames[key]).toUpperCase(),
          lessons: lessons
        };
      }
    });

    return Object.keys(result).length > 0 ? result : null;
  }

  function isRoom603Lesson(lesson) {
    if (!lesson) return false;
    const room = String(lesson.room || '').toLowerCase();
    const note = String(lesson.note || '').toLowerCase();
    return room.includes('603') || note.includes('mister e') || Boolean(lesson.isSubstitution && room.includes('603'));
  }

  function computeTodayScheduleView() {
    const now = new Date();
    const jsDay = now.getDay(); // 0=Sun, 1=Mon..5=Fri, 6=Sat
    const isWeekend = jsDay === 0 || jsDay === 6;
    const displayDayNum = isWeekend ? 1 : jsDay;

    const sourceMap = weeklyScheduleData || FALLBACK_WEEKLY_SCHEDULE;
    const dayRecord = sourceMap[displayDayNum] || FALLBACK_WEEKLY_SCHEDULE[displayDayNum] || FALLBACK_WEEKLY_SCHEDULE[1];
    const lessons = dayRecord.lessons || [];
    const nowSec = now.getHours() * 3600 + now.getMinutes() * 60 + now.getSeconds();

    let mode = isWeekend ? 'weekend' : 'after';
    let activeIdx = -1;
    let nextIdx = -1;
    let remainingSec = 0;
    let progressPct = 0;

    if (!isWeekend && lessons.length > 0) {
      for (let i = 0; i < lessons.length; i++) {
        const parts = String(lessons[i].time || '08:00-08:45').replace('–', '-').split('-');
        const startSec = parseTimeToSec(parts[0]);
        const endSec = parseTimeToSec(parts[1]);

        if (nowSec >= startSec && nowSec < endSec) {
          mode = 'lesson';
          activeIdx = i;
          nextIdx = i + 1 < lessons.length ? i + 1 : -1;
          remainingSec = endSec - nowSec;
          progressPct = Math.min(100, Math.max(0, ((nowSec - startSec) / Math.max(1, endSec - startSec)) * 100));
          break;
        }
        if (nowSec < startSec) {
          mode = i === 0 ? 'before' : 'break';
          nextIdx = i;
          remainingSec = startSec - nowSec;
          if (i > 0) {
            const prevParts = String(lessons[i - 1].time || '08:00-08:45').replace('–', '-').split('-');
            const prevEndSec = parseTimeToSec(prevParts[1]);
            progressPct = Math.min(100, Math.max(0, ((nowSec - prevEndSec) / Math.max(1, startSec - prevEndSec)) * 100));
          }
          break;
        }
      }
    } else if (isWeekend && lessons.length > 0) {
      nextIdx = 0;
    }

    const room603Lesson = lessons.find((l) => isRoom603Lesson(l)) || null;
    const liveBanner = liveScheduleOverride && (liveScheduleOverride.bannerText || liveScheduleOverride.BannerText);

    return {
      dayName: dayRecord.dayName,
      isWeekend,
      lessons,
      mode,
      activeIdx,
      nextIdx,
      remainingSec,
      progressPct,
      room603Lesson,
      liveBanner
    };
  }

  function isScheduleUnlinked() {
    const liveState = liveScheduleOverride && String(liveScheduleOverride.state || liveScheduleOverride.State || '').toLowerCase();
    if (liveState === 'unlinked') return true;
    if (librusState && librusState.isConnected === false && !weeklyScheduleData) return true;
    return false;
  }

  function renderUpdateChangelogBoard(news) {
    if (!updHighlightsListEl) return;
    const changelog = latestUpdateChangelog || {};
    const title = (news && news.changelogTitle) || changelog.title || 'RAPORT PO BARDZO WAŻNEJ AKTUALIZACJI';
    const ver = (news && news.version) || changelog.version || 'ZSA OS 9.4.1';
    const rawList = (news && Array.isArray(news.highlights) && news.highlights.length > 0)
      ? news.highlights
      : (Array.isArray(changelog.highlights) && changelog.highlights.length > 0
        ? changelog.highlights
        : [
          'Zwiększono rygor Mister E. w Sali 603 o dodatkowe 14%.',
          'Dodano inteligentne testy przed nadchodzącymi sprawdzianami z Terminarza.',
          'Zoptymalizowano hologram mZSA Legitymacji 9.4.1 oraz silnik gier.'
        ]);

    if (updHeadingEl) updHeadingEl.textContent = String(title).toUpperCase();
    if (updVersionValEl) updVersionValEl.textContent = String(ver).toUpperCase();
    if (updEngineerNoteEl && news && news.otsLead) {
      updEngineerNoteEl.textContent = news.otsLead;
    }

    const tags = ['WDROŻONO', 'RYGOR 603', 'KRYTYCZNE', 'ZSA 9.4.1', 'OPTYMALIZACJA'];
    updHighlightsListEl.innerHTML = rawList.slice(0, 5).map((item, idx) => `
      <li class="upd-item">
        <span class="upd-num">0${idx + 1}</span>
        <span class="upd-text">${escapeHtml(item)}</span>
        <span class="upd-tag">${tags[idx % tags.length]}</span>
      </li>
    `).join('');
  }

  function renderScheduleBoard() {
    if (!schedRowsEl) return;

    const unlinked = isScheduleUnlinked();
    if (schedUnlinkedPanelEl) schedUnlinkedPanelEl.classList.toggle('hidden', !unlinked);
    if (schedMainGridEl) schedMainGridEl.classList.toggle('hidden', unlinked);

    if (unlinked) {
      if (schedHeadingEl) schedHeadingEl.textContent = 'PLAN LEKCJI • AT MANS W ŁOMŻY';
      if (schedDayLabelEl) schedDayLabelEl.textContent = 'BRAK KLASY';
      if (schedBellBoxEl) schedBellBoxEl.classList.remove('alert-603');
      if (schedBellLabelEl) schedBellLabelEl.textContent = 'LIBRUS';
      if (schedCountdownEl) schedCountdownEl.textContent = 'NIEPOŁĄCZONY';
      if (sched603CalloutEl) sched603CalloutEl.classList.add('hidden');
      return;
    }

    const activeClassName = (librusState && librusState.className) || (liveScheduleOverride && liveScheduleOverride.className) || 'TWOJA KLASA';
    if (schedHeadingEl) schedHeadingEl.textContent = `PLAN LEKCJI • KLASA ${String(activeClassName).toUpperCase()}`;

    const view = computeTodayScheduleView();

    if (schedDayLabelEl) {
      schedDayLabelEl.textContent = view.isWeekend ? `WEEKEND • PODGLĄD: ${view.dayName}` : view.dayName;
    }

    const activeLesson = view.activeIdx >= 0 ? view.lessons[view.activeIdx] : null;
    const nextLesson = view.nextIdx >= 0 ? view.lessons[view.nextIdx] : null;
    const isCurrentOrNext603 = isRoom603Lesson(activeLesson) || isRoom603Lesson(nextLesson);

    // Countdown Box
    if (schedBellBoxEl) schedBellBoxEl.classList.toggle('alert-603', isCurrentOrNext603);
    if (schedBellLabelEl && schedCountdownEl) {
      if (view.mode === 'lesson') {
        schedBellLabelEl.textContent = 'DO DZWONKA';
        schedCountdownEl.textContent = formatMmSs(view.remainingSec);
      } else if (view.mode === 'break' || view.mode === 'before') {
        schedBellLabelEl.textContent = 'DO LEKCJI';
        schedCountdownEl.textContent = formatMmSs(view.remainingSec);
      } else if (view.mode === 'weekend') {
        schedBellLabelEl.textContent = 'WEEKEND • AT MANS';
        schedCountdownEl.textContent = 'PN 08:00';
      } else {
        schedBellLabelEl.textContent = 'PO LEKCJACH';
        schedCountdownEl.textContent = '00:00';
      }
    }

    // Special Crimson-Orange Callout Whenever s. 603 / Mister E. Is On Today's Schedule
    if (sched603CalloutEl) {
      const has603 = Boolean(view.room603Lesson);
      sched603CalloutEl.classList.toggle('hidden', !has603);
      if (has603 && sched603MsgEl) {
        const l = view.room603Lesson;
        const noteText = l.note ? l.note.toUpperCase() : 'ZASTĘPSTWO • MISTER E. — STREFA NAJWYŻSZEGO RYGORU';
        sched603MsgEl.textContent = `DZIŚ W PLANIE: ${l.slot}. LEKCJA (${l.time}) • ${l.subject.toUpperCase()} • ${l.room.toUpperCase()} • ${noteText}`;
      }
    }

    // Spotlight Card
    if (schedSpotlightCardEl) schedSpotlightCardEl.classList.toggle('alert-603', isCurrentOrNext603);
    const spotlightLesson = activeLesson || nextLesson || view.lessons[0];
    if (spotlightLesson) {
      if (schedSpotKickerEl) {
        if (view.mode === 'lesson') {
          schedSpotKickerEl.textContent = isRoom603Lesson(spotlightLesson) ? 'TRWA TERAZ • ALERT RYGORU 603' : 'TRWA TERAZ • NA ŻYWO';
        } else if (view.mode === 'break') {
          schedSpotKickerEl.textContent = 'PRZERWA • ZA CHWILĘ W SALI';
        } else if (view.mode === 'before') {
          schedSpotKickerEl.textContent = 'PRZED LEKCJAMI • PIERWSZA SALA';
        } else {
          schedSpotKickerEl.textContent = view.isWeekend ? 'PODGLĄD PONIEDZIAŁKU • START' : 'KONIEC LEKCJI • PODSUMOWANIE';
        }
      }
      if (schedSpotRoomEl) schedSpotRoomEl.textContent = String(spotlightLesson.room || 's. 606').toUpperCase();
      if (schedSpotSubjectEl) schedSpotSubjectEl.textContent = spotlightLesson.subject;
      if (schedSpotTimeEl) schedSpotTimeEl.textContent = `${spotlightLesson.slot}. lekcja • ${spotlightLesson.time}`;
      if (schedProgressFillEl) schedProgressFillEl.style.width = `${Math.round(view.mode === 'lesson' || view.mode === 'break' ? view.progressPct : 100)}%`;
    }

    // Next Card
    if (schedNextSubjectEl && schedNextTimeEl) {
      if (view.mode === 'lesson' && nextLesson) {
        schedNextSubjectEl.textContent = `${nextLesson.subject} • ${nextLesson.room}`;
        schedNextTimeEl.textContent = `${nextLesson.slot}. lekcja (${nextLesson.time})`;
      } else if ((view.mode === 'break' || view.mode === 'before') && view.lessons[view.nextIdx + 1]) {
        const afterNext = view.lessons[view.nextIdx + 1];
        schedNextSubjectEl.textContent = `${afterNext.subject} • ${afterNext.room}`;
        schedNextTimeEl.textContent = `${afterNext.slot}. lekcja (${afterNext.time})`;
      } else {
        schedNextSubjectEl.textContent = 'Brak kolejnych lekcji w tym dniu';
        schedNextTimeEl.textContent = 'AT MANS w Łomży • ' + activeClassName;
      }
    }

    // Banner Note
    if (schedBannerNoteEl) {
      if (view.liveBanner) {
        schedBannerNoteEl.textContent = view.liveBanner;
      } else if (view.room603Lesson) {
        schedBannerNoteEl.textContent = `Uwaga ${activeClassName}: w dzisiejszym planie widnieje s. 603 (Zastępstwo • Mister E.). Długa przerwa: 11:30–11:50.`;
      } else {
        schedBannerNoteEl.textContent = `Synchronizacja planu ${activeClassName} (AT MANS w Łomży). Pracownie: s. 606, s. 509, s. 308, Lab5. Długa przerwa: 11:30–11:50.`;
      }
    }

    // Render Timetable Rows
    schedRowsEl.innerHTML = view.lessons.map((l, idx) => {
      const isActive = idx === view.activeIdx;
      const isNext = idx === view.nextIdx && !isActive;
      const isPast = !view.isWeekend && view.mode !== 'before' && (
        view.mode === 'after' ||
        (view.activeIdx >= 0 && idx < view.activeIdx) ||
        (view.activeIdx === -1 && view.nextIdx >= 0 && idx < view.nextIdx)
      );
      const is603 = isRoom603Lesson(l);

      const rowCls = [
        'sched-row',
        isActive ? 'is-active' : '',
        isNext ? 'is-next' : '',
        isPast ? 'is-past' : '',
        is603 ? 'is-room603' : ''
      ].filter(Boolean).join(' ');

      let statusHtml = '<span class="sr-status plan">W PLANIE</span>';
      if (isActive) statusHtml = '<span class="sr-status live">TRWA TERAZ</span>';
      else if (is603) statusHtml = '<span class="sr-status sub603">MISTER E. 603</span>';
      else if (isNext) statusHtml = '<span class="sr-status next">NASTĘPNA</span>';
      else if (isPast) statusHtml = '<span class="sr-status done">KONIEC</span>';

      const noteInline = l.isSubstitution ? `<span class="sr-note">[${escapeHtml(l.note || 'ZASTĘPSTWO')}]</span>` : '';

      return `
        <div class="${rowCls}">
          <span class="sr-slot">${l.slot}.</span>
          <span class="sr-time">${escapeHtml(l.time)}</span>
          <span class="sr-subject">${escapeHtml(l.subject)}${noteInline}</span>
          <span class="sr-room ${is603 ? 'r603' : ''}">${escapeHtml(l.room)}</span>
          ${statusHtml}
        </div>
      `;
    }).join('');
  }

  // ==================== SCENE CUT & TRANSITIONS ====================
  function activateSceneDom(targetScene) {
    const normalized = normalizeSceneName(targetScene) || 'studio';
    VALID_SCENES.forEach((name) => {
      const el = sceneElements[name];
      if (el) {
        el.classList.toggle('active', name === normalized);
      }
    });
    activeScene = normalized;

    if (normalized === 'contracts') {
      renderMonthlyChart(true);
    } else if (normalized === 'schedule_live') {
      renderScheduleBoard();
    } else if (normalized === 'update_changelog') {
      renderUpdateChangelogBoard(currentNews);
    }
  }

  function cutToScene(targetScene, withWipe) {
    const safeScene = normalizeSceneName(targetScene) || 'studio';
    if (!withWipe || !sceneWipeEl || safeScene === activeScene || window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      activateSceneDom(safeScene);
      return;
    }

    isTransitioning = true;
    sceneWipeEl.classList.remove('active');
    void sceneWipeEl.offsetWidth;
    sceneWipeEl.classList.add('active');

    setTimeout(() => {
      activateSceneDom(safeScene);
    }, 310);

    setTimeout(() => {
      sceneWipeEl.classList.remove('active');
      isTransitioning = false;
    }, 680);
  }

  function triggerBreakingStinger(titleText, subtitleText, onMidCut) {
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      if (onMidCut) onMidCut();
      return;
    }
    if (stingerTimeout) clearTimeout(stingerTimeout);
    if (stingerTitleEl) stingerTitleEl.textContent = titleText || 'WYDANIE SPECJALNE • PILNE';
    if (stingerSubtitleEl) stingerSubtitleEl.textContent = subtitleText || 'PRZERYWAMY PROGRAM • AT MANS ŁOMŻA NA ŻYWO';

    if (window.ZsaBridge && typeof window.ZsaBridge.playSound === 'function') {
      window.ZsaBridge.playSound('news_bumper');
    }

    if (breakingStingerEl) {
      breakingStingerEl.classList.add('active');
    }

    setTimeout(() => {
      if (typeof onMidCut === 'function') onMidCut();
    }, 850);

    stingerTimeout = setTimeout(() => {
      if (breakingStingerEl) breakingStingerEl.classList.remove('active');
    }, 2400);
  }

  // ==================== APPLY STORY TO ALL GRAPHICS & 10 SCENES ====================
  function applyStory(news, options) {
    if (!news) return;
    const opts = options || {};
    currentNews = Object.assign({}, currentNews, news);

    const isPilne = Boolean(
      currentNews.isLiveEvent ||
      (currentNews.category && currentNews.category.toUpperCase().includes('PILNE'))
    );

    const targetScene = normalizeSceneName(opts.forceScene) || inferSceneFromNews(currentNews);
    const locTag = (currentNews.locationTag || DEFAULT_LOCATIONS[targetScene] || 'ŁOMŻA • STUDIO GŁÓWNE ZSA 24').toUpperCase();
    const catTag = (currentNews.category || 'KRAJ I SZKOŁA').toUpperCase();
    const titleText = (currentNews.title || 'ZSA 24 NA ŻYWO • AT MANS W ŁOMŻY').toUpperCase();

    let sourceText = 'ZSA 24 • FIKCJA SATYRYCZNA';
    if (currentNews.isFiction === false && currentNews.source) {
      sourceText = 'RSS • ' + String(currentNews.source).toUpperCase();
    } else if (currentNews.source) {
      sourceText = String(currentNews.source).toUpperCase();
    }

    // Update Urgent Mode styling on Corner Bug & Lower-Third
    if (cornerBugEl) cornerBugEl.classList.toggle('mode-pilne', isPilne);
    if (lowerThirdEl) lowerThirdEl.classList.toggle('mode-pilne', isPilne);
    if (bottomDockEl) bottomDockEl.classList.toggle('mode-pilne', isPilne);

    if (bugLocationEl) bugLocationEl.textContent = locTag;
    if (categoryEl) categoryEl.textContent = catTag;
    if (sourceEl) sourceEl.textContent = sourceText;

    // Smooth vertical slide transition on lower-third headline
    if (headlineEl) {
      headlineEl.classList.add('sliding-out');
      setTimeout(() => {
        headlineEl.textContent = titleText;
        headlineEl.classList.remove('sliding-out');
        headlineEl.classList.add('sliding-in');
        void headlineEl.offsetWidth;
        headlineEl.classList.remove('sliding-in');
      }, 210);
    }

    // Update Studio OTS Graphic Card
    const topic = inferTopicFromNews(currentNews);
    if (studioOtsCard) studioOtsCard.classList.toggle('pilne', isPilne);
    if (otsKickerEl) otsKickerEl.textContent = isPilne ? 'WYDANIE SPECJALNE • PILNE' : catTag;
    if (otsVisualEl) otsVisualEl.innerHTML = getOtsSvg(topic);
    if (otsTitleEl) otsTitleEl.textContent = titleText.length > 52 ? titleText.slice(0, 50) + '...' : titleText;
    if (otsLeadEl) {
      otsLeadEl.textContent = currentNews.otsLead || (
        isPilne
          ? 'Redakcja ZSA 24 w Łomży przerywa program. Trwa weryfikacja pilnego zgłoszenia z AT MANS.'
          : 'Zespół reporterski ZSA 24 śledzi bieżące wydarzenia w pracowniach 606, 509, 308 oraz sali 603.'
      );
    }

    // Update Field Feed Location Tags
    if (corridorFeedLocEl && targetScene === 'corridor') corridorFeedLocEl.textContent = locTag;
    if (cafeteriaFeedLocEl && targetScene === 'cafeteria') cafeteriaFeedLocEl.textContent = locTag;
    if (lab204FeedLocEl && targetScene === 'lab204') lab204FeedLocEl.textContent = locTag;
    if (room603FeedLocEl && targetScene === 'room603') room603FeedLocEl.textContent = locTag;
    if (room603StatusNoteEl && targetScene === 'room603') {
      room603StatusNoteEl.textContent = currentNews.otsLead ||
        'Poniedziałkowe zastępstwo w sali 603 pod rygorem Mister E. Po godzinie 16:45 kamery notują sylwetkę Agenta P. z kablem RJ-45.';
    }

    // Update Interview Split-Screen Fields
    if (targetScene === 'interview') {
      const fb = INTERVIEW_FALLBACK_QUOTES[playlistIndex % INTERVIEW_FALLBACK_QUOTES.length];
      if (interviewSpeakerEl) {
        interviewSpeakerEl.textContent = (currentNews.interviewSpeaker || fb.speaker).toUpperCase();
      }
      if (interviewQuoteEl) {
        const rawQuote = currentNews.interviewQuote || fb.quote;
        interviewQuoteEl.textContent = rawQuote.startsWith('„') ? rawQuote : `„${rawQuote}”`;
      }
    }

    // Update CCTV Monitoring Overlay Fields (CAM-606 default, CAM-603 for Room 603 alerts!)
    if (targetScene === 'cctv') {
      const is603Alert = titleText.includes('603') || locTag.includes('603') || titleText.includes('MISTER E');
      if (cctvCamIdEl) {
        if (locTag.includes('CAM-')) {
          cctvCamIdEl.textContent = locTag;
        } else if (is603Alert) {
          cctvCamIdEl.textContent = 'CAM-603 • SALA 603 (AT MANS)';
        } else {
          cctvCamIdEl.textContent = 'CAM-606 • PRACOWNIA PROGRAMOWANIA';
        }
      }
      if (cctvDetTargetEl) {
        cctvDetTargetEl.textContent = 'DETEKCJA GUARDIAN 3.0: ' + titleText.slice(0, 48);
      }
    }

    // Update Scene 11 (Update Changelog) & Scene 12 (Secret Breach)
    if (targetScene === 'update_changelog') {
      renderUpdateChangelogBoard(currentNews);
    }
    if (targetScene === 'secret_breach') {
      if (breachHeadlineEl) breachHeadlineEl.textContent = titleText;
      if (breachLeadEl) {
        breachLeadEl.textContent = currentNews.otsLead ||
          'Sygnał Hakera M. przedarł się przez zaporę ZSA OS 9.4.1. Wciśnij CTRL+ALT+ENTER, jeśli odważysz się wejść do rdzenia.';
      }
    }

    // Anchor Expression & Talking Cadence
    setAnchorExpression(pickAnchorExpression(currentNews));
    triggerAnchorSpeech(isPilne ? 10500 : 8500);

    // Cut to target scene
    if (opts.useStinger) {
      triggerBreakingStinger(
        opts.stingerTitle || 'WYDANIE SPECJALNE • PILNE',
        opts.stingerSub || (catTag + ' • AT MANS ŁOMŻA NA ŻYWO'),
        () => activateSceneDom(targetScene)
      );
    } else {
      cutToScene(targetScene, opts.withWipe !== false);
    }
  }

  // ==================== AUTO-DIRECTOR (15–20S SEAMLESS 10-SCENE CUTS) ====================
  function scheduleNextDirectorCut() {
    clearTimeout(autoDirectorTimer);
    if (holdProgram) return;
    const delayMs = 15500 + Math.floor(Math.random() * 4000); // 15.5s – 19.5s
    autoDirectorTimer = setTimeout(() => {
      if (!isTransitioning) {
        advanceBroadcastDirector();
      }
      scheduleNextDirectorCut();
    }, delayMs);
  }

  function advanceBroadcastDirector() {
    if (liveNewsQueue.length > 0) {
      const nextLive = liveNewsQueue.shift();
      applyStory(nextLive, { withWipe: true });
      return;
    }

    let attempts = 0;
    let candidate = FALLBACK_PLAYLIST[playlistIndex % FALLBACK_PLAYLIST.length];
    playlistIndex = (playlistIndex + 1) % FALLBACK_PLAYLIST.length;

    while (normalizeSceneName(candidate.sceneHint) === activeScene && attempts < 10) {
      candidate = FALLBACK_PLAYLIST[playlistIndex % FALLBACK_PLAYLIST.length];
      playlistIndex = (playlistIndex + 1) % FALLBACK_PLAYLIST.length;
      attempts++;
    }

    applyStory(candidate, { withWipe: true });
  }

  // ==================== CCTV INCIDENT LOG & MILLISECOND TIMECODE ====================
  function renderCctvLog() {
    if (!cctvLogListEl) return;
    cctvLogListEl.innerHTML = cctvLogEntries.slice(0, 4).map((e) => `
      <li class="cctv-log-item">
        [${e.time}] <strong>${escapeHtml(e.tag)}</strong><br>${escapeHtml(e.detail)}
      </li>
    `).join('');
  }

  function pushCctvLog(tag, detail) {
    const now = new Date();
    const t = [
      String(now.getHours()).padStart(2, '0'),
      String(now.getMinutes()).padStart(2, '0'),
      String(now.getSeconds()).padStart(2, '0')
    ].join(':');
    cctvLogEntries.unshift({ time: t, tag: tag, detail: detail });
    if (cctvLogEntries.length > 8) cctvLogEntries.pop();
    renderCctvLog();
  }

  // ==================== CONTRACTS & FINANCIAL WALL ====================
  function renderMonthlyChart(animateFromZero) {
    if (!monthlyChartEl) return;
    const maxVal = Math.max(...monthlyBaseline.map((m) => m.val), 55);
    monthlyChartEl.innerHTML = monthlyBaseline.map((m) => {
      const hPct = Math.max(12, Math.round((m.val / maxVal) * 86));
      return `
        <div class="m-col">
          <span class="m-col-val">${m.val}</span>
          <div class="m-col-bar ${m.current ? 'current' : ''}" data-target-h="${hPct}" style="height: ${animateFromZero ? 4 : hPct}%"></div>
          <span class="m-col-lbl">${m.label}</span>
        </div>
      `;
    }).join('');

    if (animateFromZero) {
      requestAnimationFrame(() => {
        const bars = monthlyChartEl.querySelectorAll('.m-col-bar');
        bars.forEach((b) => {
          b.style.height = b.dataset.targetH + '%';
        });
      });
    }
  }

  function updateContracts(stats) {
    if (!stats) return;
    yearlyContracts = Object.assign(yearlyContracts, stats);
    const total = Number(yearlyContracts.totalSigned) || 342;
    const year = yearlyContracts.year || 2026;
    const delta = typeof yearlyContracts.deltaPercent === 'number' ? yearlyContracts.deltaPercent : 18.4;

    if (contractsYearEl) contractsYearEl.textContent = String(year);
    if (contractsCountEl) contractsCountEl.textContent = String(total);
    if (contractsTrendEl) {
      contractsTrendEl.classList.toggle('up', delta >= 0);
      contractsTrendEl.classList.toggle('down', delta < 0);
    }
    if (contractsTrendTextEl) {
      const formatted = (delta >= 0 ? '+' : '') + delta.toFixed(1) + '%';
      contractsTrendTextEl.textContent = formatted;
    }

    monthlyBaseline[monthlyBaseline.length - 1].val = Math.max(22, (total % 64) + 28);
    renderMonthlyChart(false);
    rebuildTicker();
  }

  // ==================== BOTTOM SCROLLING TICKER ("PASEK INFORMACYJNY") ====================
  function escapeHtml(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function rebuildTicker() {
    if (!tickerTrackEl) return;

    const baseItems = [
      `<span class="ticker-item"><span class="ticker-cat">AT MANS ŁOMŻA:</span> PRACOWNIE 606 / 509 / 308 ONLINE • DŁUGA PRZERWA 11:30–11:50</span>`,
      `<span class="ticker-item"><span class="ticker-cat">ALERT SALI 603:</span> RYGOR MISTER E. 999% • DETEKTOR SZEPTU 0.0 dB • ŚLEDZTWO: KULT AGENTA P.</span>`,
      `<span class="ticker-item"><span class="ticker-cat">KONTRAKTY ${yearlyContracts.year || 2026}:</span> ${yearlyContracts.totalSigned || 342} PODPISANE <span class="ticker-up">+${Math.abs(yearlyContracts.deltaPercent || 18.4).toFixed(1)}%</span> • BIURO ŁOMŻA</span>`,
      `<span class="ticker-item"><span class="ticker-cat">BUFET AT MANS:</span> PĄCZEK 6.50 ZSA <span class="ticker-up">+8.3%</span> • ZAPIEKANKA SER: BRAK • KAWA 500%: GORĄCA</span>`,
      `<span class="ticker-item"><span class="ticker-cat">ZSA GUARDIAN 3.0:</span> BLOKADA AI ORAZ GAME_SITE (POKI, CRAZYGAMES, ROBLOX) AKTYWNA • LIBRUS DOZWOLONY</span>`,
      `<span class="ticker-item"><span class="ticker-cat">ZSA COIN:</span> ${lastClose.toFixed(2)} ZŁ <span class="ticker-up">+14.2%</span> • PARKIET AT MANS ŁOMŻA</span>`
    ];

    const newsItems = dynamicTickerHeadlines.slice(0, 6).map((item) => {
      const cat = escapeHtml((item.category || 'ZSA 24').toUpperCase());
      const title = escapeHtml((item.title || '').toUpperCase());
      return `<span class="ticker-item"><span class="ticker-cat">${cat}:</span> ${title}</span>`;
    });

    const combined = newsItems.concat(baseItems);
    const streamHtml = combined.join('<span class="ticker-sep"></span>') + '<span class="ticker-sep"></span>';
    tickerTrackEl.innerHTML = streamHtml + streamHtml;
  }

  // ==================== CLOCK, TIMECODE & LIVE BELL COUNTDOWN ====================
  let lastScheduleSec = -1;
  function updateClocks() {
    const now = new Date();
    const hh = String(now.getHours()).padStart(2, '0');
    const mm = String(now.getMinutes()).padStart(2, '0');
    const ss = String(now.getSeconds()).padStart(2, '0');
    const ms = String(now.getMilliseconds()).padStart(3, '0');
    const yyyy = now.getFullYear();
    const mo = String(now.getMonth() + 1).padStart(2, '0');
    const dd = String(now.getDate()).padStart(2, '0');

    if (clockEl) clockEl.textContent = `${hh}:${mm}:${ss}`;
    if (cctvTimecodeEl && activeScene === 'cctv') {
      cctvTimecodeEl.textContent = `${yyyy}-${mo}-${dd} ${hh}:${mm}:${ss}.${ms}`;
    }

    const curSec = now.getSeconds();
    if (curSec !== lastScheduleSec) {
      lastScheduleSec = curSec;
      if (activeScene === 'schedule_live') {
        renderScheduleBoard();
      }
    }
  }
  setInterval(updateClocks, 80);
  updateClocks();

  // ==================== 60FPS CANVAS ENGINES ====================
  // 1. Studio Architectural Background Canvas
  const studioCanvas = document.getElementById('studio-canvas');
  const studioCtx = studioCanvas ? studioCanvas.getContext('2d') : null;

  // 2. Pracownia 606 (lab204) Scrolling Monitor Code Canvas
  const labCanvas = document.getElementById('lab-canvas');
  const labCtx = labCanvas ? labCanvas.getContext('2d') : null;

  // 3. Interview Voice-Modulator Waveform Canvas
  const voiceCanvas = document.getElementById('voice-mod-canvas');
  const voiceCtx = voiceCanvas ? voiceCanvas.getContext('2d') : null;

  // 4. CCTV Subtle Grain Canvas
  const cctvCanvas = document.getElementById('cctv-canvas');
  const cctvCtx = cctvCanvas ? cctvCanvas.getContext('2d') : null;

  // 5. Financial Candlestick Canvas
  const stockCanvas = document.getElementById('stock-canvas');
  const stockCtx = stockCanvas ? stockCanvas.getContext('2d') : null;

  // 6. Room 603 Atmospheric Amber Embers & Floating Code Dust Canvas
  const room603Canvas = document.getElementById('room603-canvas');
  const room603Ctx = room603Canvas ? room603Canvas.getContext('2d') : null;

  // 7. Secret Breach (Haker M.) Matrix & Packet-Stream Canvas
  const breachCanvas = document.getElementById('breach-canvas');
  const breachCtx = breachCanvas ? breachCanvas.getContext('2d') : null;

  let stageW = window.innerWidth;
  let stageH = Math.max(400, window.innerHeight - 56);

  function resizeCanvases() {
    stageW = window.innerWidth;
    stageH = Math.max(400, window.innerHeight - 56);
    if (studioCanvas) {
      studioCanvas.width = stageW;
      studioCanvas.height = stageH;
    }
    if (labCanvas) {
      labCanvas.width = stageW;
      labCanvas.height = stageH;
    }
    if (room603Canvas) {
      room603Canvas.width = stageW;
      room603Canvas.height = stageH;
    }
    if (breachCanvas) {
      breachCanvas.width = stageW;
      breachCanvas.height = stageH;
    }
    if (cctvCanvas) {
      cctvCanvas.width = Math.max(320, Math.floor(stageW / 3));
      cctvCanvas.height = Math.max(180, Math.floor(stageH / 3));
    }
  }
  window.addEventListener('resize', resizeCanvases);
  resizeCanvases();

  // Studio Light Sweep + Subtle Newsroom Data Ribbons
  let studioTick = 0;
  function drawStudioBg() {
    if (!studioCtx) return;
    studioTick += 0.006;

    const grad = studioCtx.createLinearGradient(0, 0, 0, stageH);
    grad.addColorStop(0, '#070E1E');
    grad.addColorStop(0.55, '#0C1730');
    grad.addColorStop(1, '#050914');
    studioCtx.fillStyle = grad;
    studioCtx.fillRect(0, 0, stageW, stageH);

    const beamX = stageW * 0.45 + Math.sin(studioTick) * stageW * 0.14;
    const beamGrad = studioCtx.createRadialGradient(beamX, stageH * 0.25, 10, beamX, stageH * 0.45, stageW * 0.42);
    beamGrad.addColorStop(0, 'rgba(37, 99, 235, 0.14)');
    beamGrad.addColorStop(0.6, 'rgba(15, 23, 42, 0.06)');
    beamGrad.addColorStop(1, 'transparent');
    studioCtx.fillStyle = beamGrad;
    studioCtx.fillRect(0, 0, stageW, stageH);

    studioCtx.strokeStyle = 'rgba(148, 163, 184, 0.06)';
    studioCtx.lineWidth = 1;
    for (let y = 70; y < stageH * 0.72; y += 38) {
      studioCtx.beginPath();
      studioCtx.moveTo(0, y);
      studioCtx.lineTo(stageW, y);
      studioCtx.stroke();
    }

    const barW = stageW * 0.26;
    const barX = ((studioTick * 60) % (stageW + barW)) - barW;
    studioCtx.fillStyle = 'rgba(249, 115, 22, 0.09)';
    studioCtx.fillRect(barX, stageH * 0.42 - 1, barW, 3);
  }

  // Pracownia 606 / 509 / 308 Monitor Scrolling Code Lines
  const LAB_CODE_LINES = [
    'SELECT id, imie, ocena FROM uczniowie',
    'WHERE szkola = "AT MANS" AND sala = 308;',
    '<?php $conn = mysqli_connect("mans-lomza");',
    'if (!$conn) { die("Błąd XAMPP s. 606"); }',
    '<div class="pracownia-606-desktop">',
    '  <header>AT MANS ŁOMŻA • PRACOWNIA IT</header>',
    '  <section id="aplikacje-web-509">',
    'while($row = mysqli_fetch_assoc($res)) {',
    '  echo "<li>" . $row["przedmiot"] . "</li>";',
    '} mysqli_close($conn); ?>',
    '/* UWAGA: nie wchodź do s. 603 z telefonem */',
    'UPDATE bufet_mans SET zapiekanki = 0;'
  ];
  let labScroll = 0;

  function drawLabMonitors() {
    if (!labCtx) return;
    labCtx.clearRect(0, 0, stageW, stageH);
    labScroll = (labScroll + 0.42) % (LAB_CODE_LINES.length * 16);

    const sx = stageW / 1280;
    const sy = stageH / 720;
    const screens = [
      { x: 400 * sx, y: 262 * sy, w: 198 * sx, h: 120 * sy, offset: 0 },
      { x: 642 * sx, y: 262 * sy, w: 198 * sx, h: 120 * sy, offset: 5 }
    ];

    screens.forEach((sc, idx) => {
      labCtx.save();
      labCtx.beginPath();
      labCtx.rect(sc.x, sc.y, sc.w, sc.h);
      labCtx.clip();

      labCtx.fillStyle = '#07101E';
      labCtx.fillRect(sc.x, sc.y, sc.w, sc.h);

      const fontSize = Math.max(9, Math.round(11 * sy));
      labCtx.font = `700 ${fontSize}px Consolas, monospace`;

      for (let i = 0; i < 12; i++) {
        const lineIdx = (i + sc.offset) % LAB_CODE_LINES.length;
        const text = LAB_CODE_LINES[lineIdx];
        const lineY = sc.y + ((i * (fontSize + 5) - labScroll) % (sc.h + 40) + sc.h + 40) % (sc.h + 40) - 10;

        if (text.startsWith('SELECT') || text.startsWith('WHERE') || text.startsWith('UPDATE')) {
          labCtx.fillStyle = '#38BDF8';
        } else if (text.startsWith('<?php') || text.startsWith('if') || text.startsWith('while')) {
          labCtx.fillStyle = '#F97316';
        } else if (text.startsWith('/*')) {
          labCtx.fillStyle = '#94A3B8';
        } else {
          labCtx.fillStyle = idx === 1 ? '#4ADE80' : '#E2E8F0';
        }
        labCtx.fillText(text, sc.x + 8, lineY);
      }
      labCtx.restore();
    });
  }

  // Room 603 Ambient Mystery Dust & Rising Amber/Crimson Embers
  const room603Motes = [];
  for (let i = 0; i < 38; i++) {
    room603Motes.push({
      x: Math.random(),
      y: Math.random(),
      r: 1.1 + Math.random() * 2.1,
      vy: 0.00045 + Math.random() * 0.0009,
      vx: (Math.random() - 0.5) * 0.00035,
      amber: Math.random() > 0.35
    });
  }

  function drawRoom603Atmosphere() {
    if (!room603Ctx) return;
    room603Ctx.clearRect(0, 0, stageW, stageH);

    room603Motes.forEach((m) => {
      m.y -= m.vy;
      m.x += m.vx;
      if (m.y < 0.05) {
        m.y = 0.86;
        m.x = 0.08 + Math.random() * 0.62;
      }
      if (m.x < 0.02 || m.x > 0.72) {
        m.x = 0.1 + Math.random() * 0.56;
      }
      const px = m.x * stageW;
      const py = m.y * stageH;
      room603Ctx.fillStyle = m.amber ? 'rgba(249, 115, 22, 0.42)' : 'rgba(220, 38, 38, 0.45)';
      room603Ctx.beginPath();
      room603Ctx.arc(px, py, m.r, 0, Math.PI * 2);
      room603Ctx.fill();
    });
  }

  // Interview Voice-Modulator Equalizer Bars
  let voicePhase = 0;
  function drawVoiceModulator() {
    if (!voiceCtx || !voiceCanvas) return;
    const w = voiceCanvas.width;
    const h = voiceCanvas.height;
    voiceCtx.clearRect(0, 0, w, h);

    voicePhase += 0.16;
    const bars = 28;
    const gap = 3;
    const barW = (w - gap * (bars - 1)) / bars;
    const speechEnvelope = 0.45 + 0.55 * Math.abs(Math.sin(voicePhase * 0.28));

    for (let i = 0; i < bars; i++) {
      const wave = Math.abs(Math.sin(voicePhase + i * 0.48) * Math.cos(voicePhase * 0.65 - i * 0.22));
      const amp = Math.max(3, Math.floor((0.18 + wave * 0.82) * speechEnvelope * (h - 4)));
      const x = i * (barW + gap);
      const y = (h - amp) / 2;
      voiceCtx.fillStyle = amp > h * 0.65 ? '#F97316' : '#F8FAFC';
      voiceCtx.fillRect(x, y, barW, amp);
    }
  }

  // CCTV Subtle Night-Vision Static Grain
  let cctvFrame = 0;
  function drawCctvNoise() {
    if (!cctvCtx || !cctvCanvas) return;
    cctvFrame++;
    if (cctvFrame % 3 !== 0) return;

    const w = cctvCanvas.width;
    const h = cctvCanvas.height;
    cctvCtx.clearRect(0, 0, w, h);

    for (let i = 0; i < 240; i++) {
      const rx = Math.random() * w;
      const ry = Math.random() * h;
      const alpha = Math.random() * 0.22;
      cctvCtx.fillStyle = `rgba(134, 239, 172, ${alpha})`;
      cctvCtx.fillRect(rx, ry, 2, 1);
    }

    const rollY = ((cctvFrame * 4) % h);
    cctvCtx.fillStyle = 'rgba(34, 197, 94, 0.08)';
    cctvCtx.fillRect(0, rollY, w, 14);
  }

  // Live Financial Candlestick Chart (ZSA COIN + ŚREDNIA AT MANS)
  const candles = [];
  let lastClose = 421.5;
  for (let i = 0; i < 28; i++) {
    const open = lastClose;
    const delta = (Math.random() - 0.46) * 15;
    const close = Math.max(365, Math.min(485, open + delta));
    const high = Math.max(open, close) + Math.random() * 7;
    const low = Math.min(open, close) - Math.random() * 7;
    candles.push({ open, close, high, low });
    lastClose = close;
  }

  function stepCandles() {
    const open = lastClose;
    const delta = (Math.random() - 0.47) * 13;
    const close = Math.max(368, Math.min(488, open + delta));
    const high = Math.max(open, close) + Math.random() * 6;
    const low = Math.min(open, close) - Math.random() * 6;
    candles.shift();
    candles.push({ open, close, high, low });
    lastClose = close;

    if (bizPriceZsaEl) bizPriceZsaEl.textContent = `${close.toFixed(2)} ZŁ`;
    if (bizChgZsaEl) {
      const pct = ((close - 370) / 370) * 100;
      bizChgZsaEl.textContent = (pct >= 0 ? '+' : '') + pct.toFixed(1) + '%';
      bizChgZsaEl.className = 'bi-chg ' + (pct >= 0 ? 'up' : 'down');
    }
  }

  function drawCandlestickChart() {
    if (!stockCtx || !stockCanvas) return;
    const w = stockCanvas.width;
    const h = stockCanvas.height;
    stockCtx.clearRect(0, 0, w, h);

    stockCtx.strokeStyle = 'rgba(148, 163, 184, 0.1)';
    stockCtx.lineWidth = 1;
    const minP = 355;
    const maxP = 495;
    const mapY = (val) => h - 22 - ((val - minP) / (maxP - minP)) * (h - 44);

    for (let p = 370; p <= 480; p += 27.5) {
      const gy = mapY(p);
      stockCtx.beginPath();
      stockCtx.moveTo(0, gy);
      stockCtx.lineTo(w - 58, gy);
      stockCtx.stroke();
      stockCtx.fillStyle = '#64748B';
      stockCtx.font = '700 10px Consolas, monospace';
      stockCtx.fillText(p.toFixed(0), w - 50, gy + 3);
    }

    const chartW = w - 64;
    const stepX = chartW / candles.length;

    candles.forEach((c, idx) => {
      const cx = 10 + idx * stepX + stepX * 0.5;
      const isUp = c.close >= c.open;
      const color = isUp ? '#16A34A' : '#DC2626';

      stockCtx.strokeStyle = color;
      stockCtx.lineWidth = 1.6;
      stockCtx.beginPath();
      stockCtx.moveTo(cx, mapY(c.high));
      stockCtx.lineTo(cx, mapY(c.low));
      stockCtx.stroke();

      const yTop = mapY(Math.max(c.open, c.close));
      const yBot = mapY(Math.min(c.open, c.close));
      stockCtx.fillStyle = color;
      stockCtx.fillRect(cx - stepX * 0.3, yTop, stepX * 0.6, Math.max(3, yBot - yTop));
    });

    stockCtx.strokeStyle = '#F97316';
    stockCtx.lineWidth = 2;
    stockCtx.beginPath();
    candles.forEach((c, idx) => {
      const cx = 10 + idx * stepX + stepX * 0.5;
      const ma = (c.open + c.close) * 0.5 + Math.sin(idx * 0.35) * 8;
      if (idx === 0) stockCtx.moveTo(cx, mapY(ma));
      else stockCtx.lineTo(cx, mapY(ma));
    });
    stockCtx.stroke();

    const curY = mapY(lastClose);
    stockCtx.setLineDash([4, 4]);
    stockCtx.strokeStyle = '#F97316';
    stockCtx.lineWidth = 1;
    stockCtx.beginPath();
    stockCtx.moveTo(0, curY);
    stockCtx.lineTo(w - 58, curY);
    stockCtx.stroke();
    stockCtx.setLineDash([]);

    stockCtx.fillStyle = '#F97316';
    stockCtx.fillRect(w - 56, curY - 9, 54, 18);
    stockCtx.fillStyle = '#060B17';
    stockCtx.font = '700 10px Consolas, monospace';
    stockCtx.fillText(lastClose.toFixed(1), w - 50, curY + 3);
  }

  setInterval(() => {
    stepCandles();
    if (activeScene === 'contracts') {
      drawCandlestickChart();
    }
  }, 1600);

  // Secret Breach Matrix Columns
  const breachDrops = [];
  for (let i = 0; i < 48; i++) {
    breachDrops.push({
      col: i,
      y: Math.random() * 40,
      speed: 0.25 + Math.random() * 0.45
    });
  }
  const BREACH_GLYPHS = '01603ZSAHAKERMABCDEF#$%';
  let breachTick = 0;

  function drawSecretBreachCanvas() {
    if (!breachCtx) return;
    breachTick++;
    if (breachTick % 2 !== 0) return;

    breachCtx.fillStyle = 'rgba(2, 9, 4, 0.24)';
    breachCtx.fillRect(0, 0, stageW, stageH);

    const colW = Math.max(18, Math.floor(stageW / breachDrops.length));
    breachCtx.font = '700 13px Consolas, monospace';

    breachDrops.forEach((d) => {
      const ch = BREACH_GLYPHS[(Math.floor(d.y) + d.col) % BREACH_GLYPHS.length];
      const px = d.col * colW + 4;
      const py = d.y * 18;
      breachCtx.fillStyle = (d.col % 9 === 0) ? '#EF4444' : '#22C55E';
      breachCtx.fillText(ch, px, py);
      d.y += d.speed;
      if (py > stageH && Math.random() > 0.92) {
        d.y = 0;
      }
    });
  }

  // Master 60fps Animation Loop (only renders active scene canvas for low CPU!)
  function renderLoop() {
    if (activeScene === 'studio') {
      drawStudioBg();
    } else if (activeScene === 'lab204') {
      drawLabMonitors();
    } else if (activeScene === 'interview') {
      drawVoiceModulator();
    } else if (activeScene === 'cctv') {
      drawCctvNoise();
    } else if (activeScene === 'contracts') {
      drawCandlestickChart();
    } else if (activeScene === 'room603') {
      drawRoom603Atmosphere();
    } else if (activeScene === 'secret_breach') {
      drawSecretBreachCanvas();
    }
    requestAnimationFrame(renderLoop);
  }
  requestAnimationFrame(renderLoop);

  // ==================== QUEST ACKNOWLEDGE BUTTON ====================
  if (btnAcknowledge) {
    btnAcknowledge.addEventListener('click', () => {
      if (window.ZsaBridge) {
        window.ZsaBridge.send('news_acknowledged', { title: currentNews.title });
        window.ZsaBridge.playSound('coin');
      }
      btnAcknowledge.classList.add('acked');
      if (ackLabelEl) ackLabelEl.textContent = 'ZALICZONO';
      setTimeout(() => {
        btnAcknowledge.classList.remove('acked');
        if (ackLabelEl) ackLabelEl.textContent = 'ZALICZ KWEST';
      }, 2800);
    });
  }

  // ==================== ZSABRIDGE INTEGRATION (100% COMPATIBLE) ====================
  if (window.ZsaBridge) {
    window.ZsaBridge.on('state_update', (state) => {
      if (!state) return;

      if (state.yearlyContractStats) {
        updateContracts(state.yearlyContractStats);
      }

      if (state.librus) {
        librusState = state.librus;
        if (state.librus.isConnected && Array.isArray(state.librus.weeklySchedule) && state.librus.weeklySchedule.length > 0) {
          const parsedLibrus = normalizeWeeklySchedulePayload(state.librus.weeklySchedule);
          if (parsedLibrus) weeklyScheduleData = parsedLibrus;
        } else if (state.librus.isConnected === false) {
          weeklyScheduleData = null;
        }
      }

      if (state.weeklySchedule) {
        const parsed = normalizeWeeklySchedulePayload(state.weeklySchedule);
        if (parsed) {
          weeklyScheduleData = parsed;
        }
      }

      if (state.liveSchedule) {
        liveScheduleOverride = state.liveSchedule;
      }

      if (state.lastUpdateChangelog || state.pendingUpdateChangelog) {
        const cl = state.lastUpdateChangelog || state.pendingUpdateChangelog;
        latestUpdateChangelog = {
          version: cl.version || cl.Version || 'ZSA OS 9.4.1',
          title: cl.title || cl.Title || 'RAPORT PO BARDZO WAŻNEJ AKTUALIZACJI',
          highlights: cl.highlights || cl.Highlights || latestUpdateChangelog.highlights
        };
        if (activeScene === 'update_changelog') {
          renderUpdateChangelogBoard(currentNews);
        }
      }

      if (state.weeklySchedule || state.liveSchedule || state.librus) {
        renderScheduleBoard();
      }

      if (Array.isArray(state.recentNews) && state.recentNews.length > 0) {
        dynamicTickerHeadlines.length = 0;
        state.recentNews.slice(0, 8).forEach((item) => {
          if (item && item.title) {
            dynamicTickerHeadlines.push(item);
          }
        });
        rebuildTicker();
      }

      if (state.currentNews && state.currentNews.title && state.currentNews.title !== currentNews.title) {
        applyStory(state.currentNews, { withWipe: false });
      }
    });

    window.ZsaBridge.on('news_push', (news) => {
      if (!news) return;

      if (news.contractStats) {
        updateContracts(news.contractStats);
      }

      if (news.title) {
        dynamicTickerHeadlines.unshift(news);
        if (dynamicTickerHeadlines.length > 10) dynamicTickerHeadlines.pop();
        rebuildTicker();
      }

      const catUpper = (news.category || '').toUpperCase();
      const isUrgent = Boolean(news.isLiveEvent || catUpper.includes('PILNE'));
      const inferredScene = inferSceneFromNews(news);

      if (inferredScene === 'cctv') {
        pushCctvLog(catUpper || 'GUARDIAN 3.0', (news.title || 'Wykryto naruszenie').slice(0, 44));
      }

      if (isUrgent) {
        applyStory(news, {
          forceScene: inferredScene,
          useStinger: true,
          stingerTitle: inferredScene === 'room603' ? 'ALERT SALI 603 • PILNE' : 'WYDANIE SPECJALNE • PILNE',
          stingerSub: (catUpper || 'ZSA 24') + ' • PRZERYWAMY PROGRAM'
        });
        scheduleNextDirectorCut();
      } else {
        applyStory(news, {
          forceScene: inferredScene,
          withWipe: true
        });
        scheduleNextDirectorCut();
      }
    });

    window.ZsaBridge.on('contract_signed_event', (data) => {
      if (data && data.stats) {
        updateContracts(data.stats);
      } else {
        yearlyContracts.totalSigned = (Number(yearlyContracts.totalSigned) || 342) + 1;
        updateContracts(yearlyContracts);
      }

      const contractStory = {
        title: `NOWY KONTRAKT PODPISANY — BIURO KONTRAKTÓW ZSA ŁOMŻA OSIĄGNĘŁO ${yearlyContracts.totalSigned} AKTÓW W ${yearlyContracts.year || 2026} R.`,
        category: 'RAPORT KONTRAKTÓW',
        source: 'ZSA 24 • ZSA BIZNES ŁOMŻA',
        isFiction: true,
        isLiveEvent: true,
        sceneHint: 'contracts',
        locationTag: 'ŁOMŻA • BIURO KONTRAKTÓW ZSA'
      };

      applyStory(contractStory, {
        forceScene: 'contracts',
        useStinger: true,
        stingerTitle: 'NOWY KONTRAKT PODPISANY',
        stingerSub: 'BIURO KONTRAKTÓW ZSA ŁOMŻA • NA ŻYWO'
      });
      scheduleNextDirectorCut();
    });
  }

  // ==================== INITIALIZATION ====================
  if (new URLSearchParams(location.search).get('player') === '1') {
    document.documentElement.classList.add('ztv-player');
    document.querySelector('.player-controls').hidden = false;
    const hold = document.getElementById('player-hold');
    hold.addEventListener('click', () => {
      holdProgram = !holdProgram;
      hold.setAttribute('aria-pressed', String(holdProgram));
      hold.textContent = holdProgram ? 'Wznów zmianę programu' : 'Zatrzymaj zmianę programu';
      scheduleNextDirectorCut();
    });
    document.getElementById('player-next').addEventListener('click', () => {
      if (isTransitioning) return;
      advanceBroadcastDirector();
      scheduleNextDirectorCut();
    });
  }
  renderCctvLog();
  renderMonthlyChart(false);
  renderScheduleBoard();
  renderUpdateChangelogBoard(null);
  drawCandlestickChart();
  rebuildTicker();
  applyStory(currentNews, { forceScene: 'studio', withWipe: false });
  scheduleNextDirectorCut();
})();
