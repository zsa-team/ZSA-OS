# Настройка GitHub и автоматических релизов ZSA OS 9.0

Это пошаговая инструкция, как подключить проект `zsa-os` к GitHub, чтобы при публикации каждого тега (`v9.0.0`, `v9.0.1` и т.д.) **GitHub Actions** автоматически собирал проект, прогонял тесты, упаковывал `ZSA_OS_Release.zip`, генерировал `version.json` с SHA-256 и собирал единый автономный установщик `ZSA_OS_Setup.exe`.

> **Важно:** как только вы один раз выполните шаг 2 (`gh auth login`), **AI-ассистент сможет сам делать коммиты, отправлять обновления на GitHub, ставить теги и публиковать новые релизы автоматически** по вашей команде!

---

## Шаг 1. Установка Git и GitHub CLI

Откройте **PowerShell** (или Windows Terminal) и выполните:

```powershell
winget install Git.Git GitHub.cli
```

После установки **закройте и снова откройте PowerShell**, чтобы команды `git` и `gh` появились в `PATH`.

Проверьте установку:

```powershell
git --version
gh --version
```

Настройте имя и email для Git (если ещё не настроены):

```powershell
git config --global user.name "Ваше Имя"
git config --global user.email "your-email@example.com"
```

---

## Шаг 2. Авторизация в GitHub CLI

Выполните в PowerShell:

```powershell
gh auth login
```

Выберите в интерактивном меню:
1. **Where do you use GitHub?** → `GitHub.com`
2. **What is your preferred protocol for Git operations?** → `HTTPS`
3. **Authenticate Git with your GitHub credentials?** → `Yes`
4. **How would you like to authenticate GitHub CLI?** → `Login with a web browser`

Скопируйте одноразовый код, нажмите `Enter`, подтвердите вход в открывшемся браузере и дождитесь сообщения об успешной авторизации.

> После этого шага AI-ассистент сможет автоматически публиковать обновления и релизы без вашего ручного участия!

---

## Шаг 3. Инициализация репозитория и первый коммит

Перейдите в папку `zsa-os`:

```powershell
cd "c:\Users\Lenovo LOQ\OneDrive\Desktop\Новая папка (4)\zsa-os"
```

Инициализируйте Git-репозиторий (файл `.gitignore` уже настроен и автоматически исключит `.secrets/`, `*.pem`, `*.key`, `bin/`, `obj/`, `node_modules/`, `*.zip` и временные файлы):

```powershell
git init -b main
git status
```

Убедитесь по выводу `git status`, что никакие секретные файлы (`.secrets/`, ключи, пароли) не попали в список, затем сделайте первый коммит:

```powershell
git add .
git commit -m "Release ZSA OS 9.0.0"
```

---

## Шаг 4. Создание репозитория на GitHub и отправка кода

Создайте публичный репозиторий (чтобы онлайн-установщик `ZSA_OS_Setup.exe` мог скачивать релизы без токена) и сразу отправьте код:

```powershell
gh repo create ZSA-OS --public --source=. --remote=origin --push
```

> Если вы хотите разместить проект в организации (например `ZSA-OS/ZSA-OS`), укажите `gh repo create ZSA-OS/ZSA-OS --public --source=. --remote=origin --push`.
> Если имя вашего аккаунта отличается (например `YourNick/ZSA-OS`), вы сможете указать `YourNick/ZSA-OS` прямо в поле «Repozytorium GitHub» в установщике `ZSA_OS_Setup.exe` (или обновить `DefaultGitHubRepo` в `InstallerEngine.cs`).

---

## Шаг 5. Публикация релиза `v9.0.0` (запуск GitHub Actions)

Создайте тег `v9.0.0` и отправьте его на GitHub:

```powershell
git tag v9.0.0
git push origin v9.0.0
```

Что произойдёт автоматически в **GitHub Actions** (`.github/workflows/release.yml`):
1. Запустится runner `windows-latest` с `.NET 10 SDK`.
2. Выполнится сборка `ZsaOs.sln -c Release` и запуск всех юнит-тестов.
3. Опубликуются `ZsaOs.Shell` и `ZsaOs.Uninstaller` (без `.pdb` и `.xml`) и упакуются в `ZSA_OS_Release.zip`.
4. Посчитается контрольная сумма **SHA-256** и сгенерируется манифест `version.json`.
5. Соберётся единый автономный `ZSA_OS_Setup.exe` (`win-x64`, self-contained single-file).
6. Автоматически создастся **GitHub Release `v9.0.0`** с прикреплёнными файлами:
   - `ZSA_OS_Setup.exe`
   - `ZSA_OS_Release.zip`
   - `version.json`

Следить за сборкой можно прямо из терминала:

```powershell
gh run watch
```

Или на вкладке **Actions** вашего репозитория на GitHub.

---

## Как выпускать следующие обновления?

После того как вы выполнили `gh auth login`, достаточно попросить AI-ассистента (например: *«Закоммить изменения и выпусти релиз v9.0.1»*), либо выполнить вручную:

```powershell
git add .
git commit -m "Описание изменений"
git push origin main
git tag v9.0.1
git push origin v9.0.1
```
