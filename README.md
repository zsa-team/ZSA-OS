# ZSA OS 9.3.0 — AT MANS Łomża Edition

Oficjalne środowisko pracowni komputerowej dla systemu **Windows 10 / 11 (x64)** — zaprojektowane w autorskim stylu **Indeks** (ostre krawędzie `0px`, wysoka czytelność, pełna odwracalność zmian).

---

## Szybka instalacja (1 plik EXE)

1. Przejdź do zakładki **[Releases](https://github.com/zsa-team/ZSA-OS/releases/latest)** i pobierz **`ZSA_OS_Setup.exe`** (lub **`ZSA_OS_9.3.0-demo_Setup.exe`** dla szkolnej wersji prezentacyjnej).
2. Uruchom **`ZSA_OS_Setup.exe`** — instalator automatycznie:
   - sprawdzi i zainstaluje wymagane składniki Microsoft (**WebView2 Runtime** oraz **.NET 10 Desktop Runtime**),
   - pobierze najnowszą zweryfikowaną paczkę **ZSA OS 9.3.0** (z kontrolą sumy **SHA-256**),
   - utworzy pełną kopię zapasową ustawień Windows w `%LOCALAPPDATA%\ZSA_OS\backup\`,
   - skonfiguruje identyfikator stanowiska (numer sali i komputera) oraz natychmiastowy start po zalogowaniu.
3. Po zakończeniu kliknij **Zakończ i uruchom**.

---

## Co zawiera ZSA OS 9.3.0

- **Powłoka ZSA OS (`Indeks`)**: interaktywna tapeta, pasek zadań, Menu Start (klawisz `Win`), Profil ucznia (**ZSA Synchronizacja** przez Librus z auto-wylogowaniem po 40 min i opcjonalnym 2FA) oraz Terminarz z 1-klikowym przygotowaniem do sprawdzianów w **ZAS**.
- **ZSA Store**: wbudowany sklep z dodatkowymi aplikacjami (pobieranymi na żądanie z GitHub Releases, z wyszukiwarką, ocenami i opiniami):
  - **ZET** — szybkie przesyłanie plików między komputerem a telefonem kodem 6-cyfrowym lub QR,
  - **ZTV** — telewizja szkolna pracowni,
  - **ZAS** — asystent pracowni (tryb Offline, AI oraz tryb przygotowania do kartkówek i sprawdzianów z Terminarza),
  - **ZCord** — szkolny komunikator klasowy z kanałami tematycznymi, pokojami E2EE, Tablicą Klasy i Pokojem Nauki Pomodoro.
- **ZSA Guardian 9.3.0**: ochrona pracowni, 3-etapowe skanowanie pobrań (chmurowa lista SHA-256, ZSA Guard, Windows Defender), kwarantanna pobrań, system ostrzeżeń oraz automatyczne aktualizacje OTA z GitHuba.
- **100% odwracalności**: instalator nie formatuje dysku i nie usuwa plików osobistych. W dowolnym momencie można przywrócić oryginalny system Windows poprzez **ZSA_OS_Uninstaller.exe** (*Ustawienia Windows → Zainstalowane aplikacje*).

---

## Wymagania systemowe

- **System:** Windows 10 (1903+) lub Windows 11 (64-bit)
- **Składniki:** Microsoft Edge WebView2 Runtime oraz .NET 10 Desktop Runtime *(instalowane automatycznie przez `ZSA_OS_Setup.exe`)*
- **Połączenie z internetem:** wymagane do instalacji, ZSA Store, synchronizacji i aktualizacji OTA
