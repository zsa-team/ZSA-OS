ZSA OS 4.1 (MANS EDITION) — WINDOWS 10 / 11 x64
================================================

[RU] БЫСТРЫЙ СТАРТ
------------------
1. Установка (рекомендуется):
   Запустите `ZSA_OS_Setup.exe` — мастер установки сделает полный бэкап
   настроек Windows, установит ZSA OS 4.1 в `%LOCALAPPDATA%\ZSA_OS\`, применит
   обои, 19 иконок, курсоры и звуки ZSA, создаст ярлыки и зарегистрирует
   деинсталлятор в «Установленные приложения» Windows.

2. Быстрый тест без установки:
   Можно запустить напрямую `payload\ZSA_OS.exe`
   (или `payload\ZSA_OS.exe --no-boot-exam` — пропустить вступительный тест).

3. Логи и диагностика:
   Подробный журнал событий записывается в:
   `%LOCALAPPDATA%\ZSA_OS\logs\zsa_os.log`

4. Как вернуть обычный Windows:
   - Нажмите «Przywróć zwykły Windows» в Меню Пуск ZSA или в Ustawienia ZSA OS;
   - ИЛИ запустите ярлык «Przywróć zwykły Windows» на рабочем столе;
   - ИЛИ удалите «ZSA OS 4.1» в стандартных Параметрах Windows → Приложения;
   - ИЛИ в любой момент (даже на экране экзамена или Контракта) нажмите
     ЭКСТРЕННУЮ КОМБИНАЦИЮ ВЛАДЕЛЬЦА:  Ctrl + Shift + Alt + W

[PL] SZYBKI START
-----------------
1. Instalacja:
   Uruchom `ZSA_OS_Setup.exe`. Instalator automatycznie tworzy pełną kopię
   zapasową Windows (`%LOCALAPPDATA%\ZSA_OS\backup\snapshot.json`) i pozwala
   w dowolnej chwili całkowicie przywrócić oryginalny system Windows.

2. Główne funkcje ZSA OS 4.1:
   - Powłoka ZSA OS 4.1: ZsaBar 2.0 (własne zakładki otwartych okien, płynne
     przełączanie i minimalizacja) + Menu Start ZSA + 19 ikon + kursory + dźwięki
   - ZSA NEWS TV 2.0: animowane studio wiadomości 60fps z prezenterem na żywo,
     przełącznik trybu tapety (`workerw` / `borderless` / `window`), zatrzymania
     uczniów na AI/grach, roczne statystyki Kontraktów ZSA, RSS Polska
   - Ekran startowy + obowiązkowy egzamin wstępny (INF.03 lub losowy przedmiot)
   - Ulepszone reklamy ZSA: brak przycisku natychmiastowego wyłączenia, przycisk
     „Pomiń reklamę” aktywny po 15 sekundach (0 reklam z ZSA Premium!)
   - ZSA Guardian + Bezpieczne Przechwytywanie Instalatorów (Safe UI Intercept):
     blokada stron/aplikacji AI oraz gier spoza ZSA Market, kary punktowe,
     parodia ekranu przechwycenia instalatora (100% bezpieczna nakładka UI, bez
     modyfikacji plików .exe), Kwest Odblokowania (3 reklamy + 3 wiadomości +
     egzamin -> 60 min)
   - Rekomendacja USB Share (opt-in): po podłączeniu pendrive'a ZSA OS proponuje
     utworzenie folderu instalacyjnego `ZSA_OS_4.1_Setup\` (wyłącznie za zgodą
     użytkownika, bez autorun.inf) z nagrodą +30 ZSA Coins
   - System KONTRAKT ZSA 2.0: 7-stronicowy pergaminowy kontrakt satyryczny
     z podpisem własnoręcznym myszką i pieczęcią (po 3 naruszeniach lub spadku
     poniżej -100 pkt)
   - Nowe aplikacje ZSA Hub 4.1: Kalkulator ZSA, ZSA CodePad (Notatnik INF.03
     + Pan ZSA Linter), Koło Fortuny ZSA (ruletka przerw i nagród) oraz
     ZSA Radio & Soundboard (offline WebAudio Synth + wizualizator)
   - ZSA Market: subskrypcja ZSA Premium (za wirtualne ZSA Coins), 12+ gadżetów
     merchu oraz 5 grywalnych gier ZSA (Runner, Bug Blaster, Flappy, LAN Snake,
     Clicker), Dziennik ZSA, Asystent Pan ZSA, Terminal zsa-sh i Orange Screen

3. Logi diagnostyczne:
   `%LOCALAPPDATA%\ZSA_OS\logs\zsa_os.log`

4. Awaryjne wyjście właściciela:
   Ctrl + Shift + Alt + W — otwiera bezpieczne menu wyjścia lub deinstalacji.
