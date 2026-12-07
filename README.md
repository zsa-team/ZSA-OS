# ZSA OS 9.4.3 & 9.4.3-demo

Oficjalne środowisko pracowni komputerowej dla systemu **Windows 10 / 11 (x64)** — zaprojektowane w autorskim stylu **Indeks** (ostre krawędzie `0px`, wysoka czytelność, pełna odwracalność zmian).

---

## Szybka instalacja (1 plik EXE)

1. Przejdź do zakładki **[Releases](https://github.com/zsa-team/ZSA-OS/releases/latest)** i pobierz **`ZSA_OS_Setup.exe`** (lub **`ZSA_OS_9.4.3-demo_Setup.exe`** dla czystej szkolnej wersji prezentacyjnej).
2. Uruchom **`ZSA_OS_Setup.exe`** — instalator automatycznie:
   - sprawdzi i zainstaluje wymagane składniki Microsoft (**WebView2 Runtime** oraz **.NET 10 Desktop Runtime**),
   - pobierze najnowszą zweryfikowaną paczkę **ZSA OS 9.4.3** (z kontrolą sumy **SHA-256**),
   - utworzy pełną kopię zapasową ustawień Windows w `%LOCALAPPDATA%\ZSA_OS\backup\`,
   - skonfiguruje identyfikator stanowiska (numer sali i komputera) oraz natychmiastowy start po zalogowaniu.
3. Po zakończeniu kliknij **Zakończ i uruchom**.

---

## Co nowego w ZSA OS 9.4.3 & 9.4.3-demo

- **Niezawodny Instalator 9.4.3 (CDN-First + Autonaprawa SHA-256 + Bezpieczna Aktualizacja)**: pobieranie manifestu `version.json` najpierw przez **GitHub CDN** (brak limitu 60 zapytań/h API w szkolnej pracowni), automatyczna weryfikacja z autorytatywnym `asset.digest` GitHuba w razie nieaktualnego cache CDN oraz automatyczne zamykanie uruchomionych procesów `ZSA_OS` i `ZSA_OS_Uninstaller` z ponawianiem rozpakowywania przed nadpisaniem plików.
- **Czysty Pipeline Wydań GitHub Actions**: usunięto wyścig wyzwalacza tagów (`workflow_dispatch` only), wyeliminowano nadpisywanie `ZSA_OS_Release.zip` / `version.json`, dodano pełny zestaw 11 artefaktów (w tym **ZCord** i edycję **Demo**) oraz poprawny zapis UTF-8 bez BOM dla polskich znaków.
- **Stabilność Paneli Systemowych WPF**: naprawiono międzywątkowe odświeżanie telemetrii sieciowej w **Panelu Zasobnika** i **Panelu Sieci**, zabezpieczono obsługę błędów asynchronicznych akcji sieciowych oraz zamknięć animacji w **Widoku Zadań**, **Bramce Egzaminacyjnej** i **Kurtynie Przejścia Pulpitów**.
- **Kurtyna Wejścia na Pulpit i Animacje w Czystym Stylu Indeks**: ciepły papier `#F5F2E8`, płynne animacje `QuarticEase`/`CubicEase`, żywe podglądy okien w `Alt+Tab`/`Win+Tab` oraz czysta edycja prezentacyjna **`9.4.3-demo`**.

### Pełny pakiet funkcji ZSA OS 9.4.3

- **Szyfrowany Sejf Lokalny (AES-256-GCM + DPAPI) i Anti-Rollback**: lokalny stan aplikacji i profile są chronione szyfrowaniem uwierzytelnionym **AES-256-GCM** z kluczami wiązanymi przez **Windows DPAPI** oraz weryfikacją monotonicznych epok zapobiegającą cofaniu lub podmiance plików (`vault/`).
- **Bezpieczeństwo Chmury D1 (AES-256-GCM) i Podpisywanie Urządzeń HMAC**: wrażliwe dane w bazie chmurowej Cloudflare D1 są szyfrowane **AES-256-GCM**, a komunikacja stanowisk jest uwierzytelniana kryptograficznym podpisem **HMAC**.
- **Optymalizator Słabszych PC (Weak-PC System Optimizer)**: adaptacyjne zarządzanie pamięcią, animacjami i procesami w tle, zapewniające płynną pracę powłoki także na starszych komputerach w pracowni.
- **Pulpit Incognito 2.0 (Win32 Job Object + Sandbox Środowiskowy)**: odizolowana sesja robocza wykorzystująca **Win32 Job Object** (gwarantowane sprzątanie drzewa procesów) oraz osobny sandbox zmiennych środowiskowych i katalogów tymczasowych.
- **Pełnoekranowe Auto-Ukrywanie ZsaBar i Zarządzanie Obszarem Roboczym**: pasek **ZsaBar** automatycznie ukrywa się dla aplikacji pełnoekranowych i precyzyjnie zarządza obszarem roboczym pulpitu (`SPI_SETWORKAREA`), z pełnym przywróceniem przy wyjściu i deinstalacji.
- **Panel Nauczyciela 3.0 — Kreator Sprawdzianów i Pełna Oś Czasu Aktywności**: wbudowany kreator testów i kartkówek dla pracowni oraz pełna oś czasu aktywności stanowisk w czasie rzeczywistym.
- **Kinowe Intro Startowe i Wejście na Pulpit (WOW Boot & Desktop Entry Cutscenes)**: autorskie animacje rozruchu systemu i płynnego wejścia na pulpit w estetyce **Indeks**.
- **Czysta Wersja Prezentacyjna (`9.4.3-demo`)**: dedykowane wydanie szkolne bez elementów rozrywkowych, reklam i rozpraszaczy — gotowe do lekcji, pokazów i prezentacji pracowni.
- **Powłoka ZSA OS (`Indeks`)**: interaktywna tapeta, pasek ZsaBar, Menu Start (klawisz `Win`), Profil ucznia (**ZSA Synchronizacja** przez Librus z auto-wylogowaniem po 40 min i opcjonalnym 2FA) oraz Terminarz z 1-klikowym przygotowaniem do sprawdzianów w **ZAS**.
- **ZSA Store**: wbudowany sklep z dodatkowymi aplikacjami (pobieranymi na żądanie z GitHub Releases, z wyszukiwarką, ocenami i opiniami):
  - **ZET** — szybkie przesyłanie plików między komputerem a telefonem kodem 6-cyfrowym lub QR,
  - **ZTV** — telewizja szkolna pracowni,
  - **ZAS** — asystent pracowni (tryb Offline, AI oraz tryb przygotowania do kartkówek i sprawdzianów z Terminarza),
  - **ZCord** — szkolny komunikator klasowy z kanałami tematycznymi, pokojami E2EE, Tablicą Klasy i Pokojem Nauki Pomodoro.
- **ZSA Guardian 9.4.3**: ochrona pracowni, 3-etapowe skanowanie pobrań (chmurowa lista SHA-256, ZSA Guard, Windows Defender), kwarantanna pobrań, system ostrzeżeń oraz automatyczne aktualizacje OTA z GitHuba.
- **100% odwracalności**: instalator nie formatuje dysku i nie usuwa plików osobistych. W dowolnym momencie można przywrócić oryginalny system Windows, obszar roboczy pulpitu oraz wyczyścić sejf `vault/` poprzez **ZSA_OS_Uninstaller.exe** (*Ustawienia Windows → Zainstalowane aplikacje*).

---

## Wymagania systemowe

- **System:** Windows 10 (1903+) lub Windows 11 (64-bit)
- **Składniki:** Microsoft Edge WebView2 Runtime oraz .NET 10 Desktop Runtime *(instalowane automatycznie przez `ZSA_OS_Setup.exe`)*
- **Połączenie z internetem:** wymagane do instalacji, ZSA Store, synchronizacji i aktualizacji OTA
