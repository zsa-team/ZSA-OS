# Как получить 100% БЕСПЛАТНЫЙ AI API-ключ для ZAS (ZSA OS 9.1.0) за 60 секунд

В ZSA OS 9.1.0 ассистент **ZAS** работает через защищённый прокси Cloudflare Worker (`POST /api/ai/chat`).  
**API-ключ НИКОГДА не хранится в приложении и не попадает в Git** — он хранится исключительно в зашифрованных **Cloudflare Secrets** на сервере.

Ниже два полностью бесплатных варианта (без привязки банковской карты). Рекомендуется **Вариант 1 (Groq)** — он работает по умолчанию, отвечает мгновенно и даёт большой бесплатный лимит на модель `llama-3.3-70b-versatile`.

---

## Вариант 1 (Рекомендуется, работает по умолчанию): Groq (`console.groq.com`)

**Плюсы:** 100% бесплатно, карта не нужна, сверхбыстрые ответы, модель `llama-3.3-70b-versatile` отлично знает польский язык и экзамены INF.03 / INF.04.

### Шаги (60 секунд):
1. Откройте [https://console.groq.com](https://console.groq.com) и войдите через **Google** или **GitHub**.
2. В левом меню нажмите **API Keys** (или откройте напрямую [https://console.groq.com/keys](https://console.groq.com/keys)).
3. Нажмите кнопку **Create API Key**.
4. Введите любое название (например, `zsa-os-zas`) и нажмите **Submit**.
5. Скопируйте появившийся ключ (начинается на `gsk_...`).

### Загрузка ключа в Cloudflare Secrets (PowerShell):
Откройте PowerShell в папке проекта `zsa-os` и выполните:

```powershell
cd billing-server
npx wrangler secret put ZSA_AI_API_KEY
```

Когда терминал спросит `Enter a secret value:`, вставьте ваш ключ `gsk_...` и нажмите **Enter**.  
Готово! Провайдер `groq` и модель `llama-3.3-70b-versatile` используются автоматически — больше ничего настраивать не нужно.

---

## Вариант 2 (Альтернатива): Google AI Studio / Gemini (`aistudio.google.com`)

**Плюсы:** 100% бесплатный тариф Google, карта не нужна, модель `gemini-2.0-flash` отлично отвечает по-польски.

### Шаги (60 секунд):
1. Откройте [https://aistudio.google.com/apikey](https://aistudio.google.com/apikey) и войдите через свой аккаунт **Google**.
2. Нажмите кнопку **Create API key** (при необходимости примите условия использования).
3. Скопируйте созданный ключ (начинается на `AIza...`).

### Загрузка ключа и выбор провайдера в Cloudflare Secrets (PowerShell):
Откройте PowerShell в папке проекта `zsa-os` и выполните две команды:

```powershell
cd billing-server
npx wrangler secret put ZSA_AI_API_KEY
```
*(вставьте ваш ключ `AIza...` и нажмите Enter)*

Затем переключите провайдера на `gemini`:

```powershell
npx wrangler secret put ZSA_AI_PROVIDER
```
*(введите `gemini` и нажмите Enter)*

*(Опционально)* Если захотите сменить модель Gemini (по умолчанию используется `gemini-2.0-flash`):

```powershell
npx wrangler secret put ZSA_AI_MODEL
```

---

## Проверка работы после добавления ключа

Выполните в PowerShell (подставьте URL вашего воркера, если он отличается):

```powershell
$body = @{
  message = "Cześć ZAS! Wyjaśnij w 1 zdaniu co to jest SQL JOIN."
  studentName = "Jan"
  activeClass = "3TP"
} | ConvertTo-Json

Invoke-RestMethod -Method Post `
  -Uri "https://zsa-os-billing-v8.zsa-os.workers.dev/api/ai/chat" `
  -ContentType "application/json; charset=utf-8" `
  -Body ([System.Text.Encoding]::UTF8.GetBytes($body))
```

Если всё настроено верно, сервер вернёт:
```json
{
  "ok": true,
  "reply": "...",
  "mode": "ai"
}
```

Если ключ ещё не добавлен, сервер безопасно вернёт `notConfigured: true` и подсказку переключиться в режим **Offline** (без падений и ошибок).

---

## Безопасность
- **Не добавляйте** ключ в `wrangler.toml`, `worker.js` или исходный код C#.
- Чтобы удалить или заменить ключ в любой момент:
  - Заменить: `npx wrangler secret put ZSA_AI_API_KEY`
  - Удалить: `npx wrangler secret delete ZSA_AI_API_KEY`
