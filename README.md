# ZSA OS 9.4.1 & 9.4.1-demo

Oficjalne środowisko pracowni komputerowej dla systemu **Windows 10 / 11 (x64)** — zaprojektowane w autorskim stylu **Indeks** (ostre krawędzie `0px`, wysoka czytelność, pełna odwracalność zmian).

---

## Szybka instalacja (1 plik EXE)

1. Przejdź do zakładki **[Releases](https://github.com/zsa-team/ZSA-OS/releases/latest)** i pobierz **`ZSA_OS_Setup.exe`** (lub **`ZSA_OS_9.4.1-demo_Setup.exe`** dla czystej szkolnej wersji prezentacyjnej).
2. Uruchom **`ZSA_OS_Setup.exe`** — instalator automatycznie:
   - sprawdzi i zainstaluje wymagane składniki Microsoft (**WebView2 Runtime** oraz **.NET 10 Desktop Runtime**),
   - pobierze najnowszą zweryfikowaną paczkę **ZSA OS 9.4.1** (z kontrolą sumy **SHA-256**),
   - utworzy pełną kopię zapasową ustawień Windows w `%LOCALAPPDATA%\ZSA_OS\backup\`,
   - skonfiguruje identyfikator stanowiska (numer sali i komputera) oraz natychmiastowy start po zalogowaniu.
3. Po zakończeniu kliknij **Zakończ i uruchom**.

---

## Co nowego w ZSA OS 9.4.1 & 9.4.1-demo

- **Kinowe Katsceny Startu i Wejścia na Pulpit**: pełnoekranowe intro startowe 60 FPS bez migotania, kurtyna przejścia na pulpit i płynne wjeżdżanie paska **ZsaBar**.
- **Odświeżony Interfejs Testów i Egzaminów**: nowy ekran powitalny w estetyce **Indeks**, wizualny pasek postępu pytań, płynne animacje przejść oraz odświeżony ekran wyników.
- **Żywe Podglądy Okien i Pulpitów w `Alt+Tab` i `Win+Tab`**: prawdziwe miniatury otwartych okien i wirtualnych pulpitów (w tym **Pulpitu Incognito**) bez zbędnego tekstu.
- **Nowy Design Kart Subskrypcji i Znaczników `-40%`**: przejrzyste, nieprzycinane odznaki promocji rocznej (`-40% TANIEJ`) oraz wyrównana hierarchia kart w **ZSA Market**.
- **Czysta Edycja Prezentacyjna (`9.4.1-demo`)**: dedykowane wydanie szkolne bez elementów rozrywkowych, reklam i rozpraszaczy — gotowe do lekcji i prezentacji pracowni.

### Pełny pakiet funkcji ZSA OS 9.4.1

- **Szyfrowany Sejf Lokalny (AES-256-GCM + DPAPI) i Anti-Rollback**: lokalny stan aplikacji i profile są chronione szyfrowaniem uwierzytelnionym **AES-256-GCM** z kluczami wiązanymi przez **Windows DPAPI** oraz weryfikacją monotonicznych epok zapobiegającą cofaniu lub podmiance plików (`vault/`).
- **Bezpieczeństwo Chmury D1 (AES-256-GCM) i Podpisywanie Urządzeń HMAC**: wrażliwe dane w bazie chmurowej Cloudflare D1 są szyfrowane **AES-256-GCM**, a komunikacja stanowisk jest uwierzytelniana kryptograficznym podpisem **HMAC**.
- **Optymalizator Słabszych PC (Weak-PC System Optimizer)**: adaptacyjne zarządzanie pamięcią, animacjami i procesami w tle, zapewniające płynną pracę powłoki także na starszych komputerach w pracowni.
- **Pulpit Incognito 2.0 (Win32 Job Object + Sandbox Środowiskowy)**: odizolowana sesja robocza wykorzystująca **Win32 Job Object** (gwarantowane sprzątanie drzewa procesów) oraz osobny sandbox zmiennych środowiskowych i katalogów tymczasowych.
- **Pełnoekranowe Auto-Ukrywanie ZsaBar i Zarządzanie Obszarem Roboczym**: pasek **ZsaBar** automatycznie ukrywa się dla aplikacji pełnoekranowych i precyzyjnie zarządza obszarem roboczym pulpitu (`SPI_SETWORKAREA`), z pełnym przywróceniem przy wyjściu i deinstalacji.
- **Panel Nauczyciela 3.0 — Kreator Sprawdzianów i Pełna Oś Czasu Aktywności**: wbudowany kreator testów i kartkówek dla pracowni oraz pełna oś czasu aktywności stanowisk w czasie rzeczywistym.
- **Kinowe Intro Startowe i Wejście na Pulpit (WOW Boot & Desktop Entry Cutscenes)**: autorskie animacje rozruchu systemu i płynnego wejścia na pulpit w estetyce **Indeks**.
- **Czysta Wersja Prezentacyjna (`9.4.1-demo`)**: dedykowane wydanie szkolne bez elementów rozrywkowych, reklam i rozpraszaczy — gotowe do lekcji, pokazów i prezentacji pracowni.
- **Powłoka ZSA OS (`Indeks`)**: interaktywna tapeta, pasek ZsaBar, Menu Start (klawisz `Win`), Profil ucznia (**ZSA Synchronizacja** przez Librus z auto-wylogowaniem po 40 min i opcjonalnym 2FA) oraz Terminarz z 1-klikowym przygotowaniem do sprawdzianów w **ZAS**.
- **ZSA Store**: wbudowany sklep z dodatkowymi aplikacjami (pobieranymi na żądanie z GitHub Releases, z wyszukiwarką, ocenami i opiniami):
  - **ZET** — szybkie przesyłanie plików między komputerem a telefonem kodem 6-cyfrowym lub QR,
  - **ZTV** — telewizja szkolna pracowni,
  - **ZAS** — asystent pracowni (tryb Offline, AI oraz tryb przygotowania do kartkówek i sprawdzianów z Terminarza),
  - **ZCord** — szkolny komunikator klasowy z kanałami tematycznymi, pokojami E2EE, Tablicą Klasy i Pokojem Nauki Pomodoro.
- **ZSA Guardian 9.4.1**: ochrona pracowni, 3-etapowe skanowanie pobrań (chmurowa lista SHA-256, ZSA Guard, Windows Defender), kwarantanna pobrań, system ostrzeżeń oraz automatyczne aktualizacje OTA z GitHuba.
- **100% odwracalności**: instalator nie formatuje dysku i nie usuwa plików osobistych. W dowolnym momencie można przywrócić oryginalny system Windows, obszar roboczy pulpitu oraz wyczyścić sejf `vault/` poprzez **ZSA_OS_Uninstaller.exe** (*Ustawienia Windows → Zainstalowane aplikacje*).

---

## Wymagania systemowe

- **System:** Windows 10 (1903+) lub Windows 11 (64-bit)
- **Składniki:** Microsoft Edge WebView2 Runtime oraz .NET 10 Desktop Runtime *(instalowane automatycznie przez `ZSA_OS_Setup.exe`)*
- **Połączenie z internetem:** wymagane do instalacji, ZSA Store, synchronizacji i aktualizacji OTA
