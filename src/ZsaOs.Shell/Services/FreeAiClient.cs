using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record AiAction(string Type, string Arg);

public sealed record AiChatMessage(string Role, string Content);

public sealed record AiAssistantResponse(
    string Reply,
    string Mood,
    List<AiAction> Actions,
    bool UsedFallback,
    string ProviderLabel);

public sealed class FreeAiClient
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(18)
    };

    private const string SystemPrompt = """
        Jesteś Pan ZSA — sympatyczny, błyskotliwy asystent AI na pulpicie systemu ZSA OS 9.0.1 (Zespół Szkół Akademickich MANS w Łomży).
        Znasz klimat szkoły: pracownia 606 (kodowanie), sala 603 (legendarny rygor Mister E. i plotki o Tajnym Kulcie Agenta P.), egzamin INF.03, mZSA Legitymacja, Terminarz i synchronizacja Librus Synergia.
        ZASADY:
        1. Odpowiadaj WYŁĄCZNIE po polsku, krótko, przyjaźnie i z lekkim szkolnym humorem.
        2. NIE UŻYWAJ ŻADNYCH EMOJI.
        3. Zwracaj CZYSTY JSON (bez znaczników markdown) w formacie:
        {"reply":"krótka odpowiedź po polsku","mood":"happy|working|shocked|normal|angry|sleepy","actions":[{"type":"...","arg":"..."}]}
        DOSTĘPNE AKCJE (używaj tylko gdy użytkownik prosi o działanie na komputerze lub w ZSA OS):
        - open_app: arg = notepad | calc | explorer | cmd | mspaint | taskmgr | browser | market | games | legitymacja | plan | terminarz | librus | dziennik | quest | wymowki | fiszki | kalkulator | codepad | ruletka | radio | terminal | ustawienia | exam | contract_preview | tv
        - create_folder: arg = nazwa nowego folderu na Pulpicie
        - create_note: arg = treść notatki do zapisania na Pulpicie i otwarcia w Notatniku
        - open_folder: arg = desktop | downloads | documents | pictures
        - web_search: arg = zapytanie do wyszukania w Google (lub "youtube:zapytanie")
        - open_url: arg = adres https://...
        - screenshot: arg = ""
        - system_info: arg = ""
        - set_timer: arg = np. "5m" albo "30s"
        - lesson_now: arg = ""
        - toggle_sound: arg = ""
        - minimize_all: arg = ""
        - lock_exam: arg = ""
        Jeśli pytanie jest tylko rozmową, zwróć "actions": [].
        """;

    static FreeAiClient()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("ZsaOs/9.0.1 PanZSA");
    }

    public static string GetDefaultModel(string? provider) => NormalizeProvider(provider) switch
    {
        "groq" => "llama-3.1-8b-instant",
        "gemini" => "gemini-2.0-flash",
        "openrouter" => "meta-llama/llama-3.3-70b-instruct:free",
        "ollama" => "llama3.2",
        _ => "offline-pl"
    };

    public static string GetProviderLabel(string? provider) => NormalizeProvider(provider) switch
    {
        "groq" => "Groq",
        "gemini" => "Gemini",
        "openrouter" => "OpenRouter",
        "ollama" => "Ollama",
        _ => "Offline"
    };

    public static string NormalizeProvider(string? provider)
    {
        var p = (provider ?? "offline").Trim().ToLowerInvariant();
        return p is "groq" or "gemini" or "openrouter" or "ollama" ? p : "offline";
    }

    public async Task<(bool Ok, string Message)> TestConnectionAsync(AssistantConfig config, CancellationToken ct = default)
    {
        var provider = NormalizeProvider(config?.Provider);
        if (provider == "offline")
        {
            return (true, "Tryb Offline gotowy — natychmiastowy parser poleceń bez klucza API.");
        }

        if (provider != "ollama" && string.IsNullOrWhiteSpace(config?.ApiKey))
        {
            return (false, $"Podaj klucz API dla dostawcy {GetProviderLabel(provider)} (lub przełącz na tryb Offline).");
        }

        try
        {
            var probe = await CallRemoteProviderAsync(
                provider,
                config!,
                "Odpowiedz krótko po polsku jednym zdaniem, że połączenie działa.",
                Array.Empty<AiChatMessage>(),
                ct).ConfigureAwait(false);

            return (true, $"Połączenie z {GetProviderLabel(provider)} ({probe.ProviderLabel}) działa poprawnie.");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FreeAiClient", $"Test połączenia ({provider}) nie powiódł się.", ex);
            return (false, $"Nie udało się połączyć z {GetProviderLabel(provider)}: {ShortenError(ex.Message)}");
        }
    }

    public async Task<AiAssistantResponse> SendMessageAsync(
        string userText,
        AssistantConfig config,
        IReadOnlyList<AiChatMessage> history,
        CancellationToken ct = default)
    {
        var trimmed = (userText ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return new AiAssistantResponse(
                "Słucham uważnie! Wpisz polecenie lub pytanie — pomogę z komputerem, Terminarzem i planem lekcji.",
                "normal",
                new List<AiAction>(),
                UsedFallback: true,
                ProviderLabel: "Offline");
        }

        var provider = NormalizeProvider(config?.Provider);
        if (provider == "offline")
        {
            return ParseOfflineIntent(trimmed, fallbackNotice: null);
        }

        if (provider != "ollama" && string.IsNullOrWhiteSpace(config?.ApiKey))
        {
            return ParseOfflineIntent(
                trimmed,
                fallbackNotice: $"Brak klucza API dla {GetProviderLabel(provider)} — zadziałał tryb Offline.");
        }

        try
        {
            return await CallRemoteProviderAsync(provider, config!, trimmed, history, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FreeAiClient", $"Błąd zapytania AI ({provider}), przełączam na parser Offline.", ex);
            return ParseOfflineIntent(
                trimmed,
                fallbackNotice: $"Tryb awaryjny Offline ({GetProviderLabel(provider)} niedostępny).");
        }
    }

    private async Task<AiAssistantResponse> CallRemoteProviderAsync(
        string provider,
        AssistantConfig config,
        string userText,
        IReadOnlyList<AiChatMessage> history,
        CancellationToken ct)
    {
        var model = string.IsNullOrWhiteSpace(config.Model) ? GetDefaultModel(provider) : config.Model.Trim();
        string rawContent;

        if (provider == "gemini")
        {
            rawContent = await CallGeminiAsync(config.ApiKey.Trim(), model, userText, history, ct).ConfigureAwait(false);
        }
        else if (provider == "ollama")
        {
            var baseUrl = string.IsNullOrWhiteSpace(config.CustomEndpoint)
                ? "http://localhost:11434"
                : config.CustomEndpoint.Trim().TrimEnd('/');

            try
            {
                rawContent = await CallOpenAiCompatibleAsync(
                    $"{baseUrl}/v1/chat/completions",
                    apiKey: null,
                    model: model,
                    userText: userText,
                    history: history,
                    extraHeaders: null,
                    ct: ct).ConfigureAwait(false);
            }
            catch
            {
                rawContent = await CallOllamaNativeAsync($"{baseUrl}/api/chat", model, userText, history, ct).ConfigureAwait(false);
            }
        }
        else if (provider == "openrouter")
        {
            var headers = new Dictionary<string, string>
            {
                ["HTTP-Referer"] = "https://zsa.local",
                ["X-Title"] = "ZSA OS 9.0.1 Pan ZSA"
            };
            rawContent = await CallOpenAiCompatibleAsync(
                "https://openrouter.ai/api/v1/chat/completions",
                config.ApiKey.Trim(),
                model,
                userText,
                history,
                headers,
                ct).ConfigureAwait(false);
        }
        else
        {
            rawContent = await CallOpenAiCompatibleAsync(
                "https://api.groq.com/openai/v1/chat/completions",
                config.ApiKey.Trim(),
                model,
                userText,
                history,
                extraHeaders: null,
                ct: ct).ConfigureAwait(false);
        }

        return ParseStructuredLlmOutput(rawContent, GetProviderLabel(provider));
    }

    private static List<AiChatMessage> SanitizePriorHistory(IReadOnlyList<AiChatMessage> history, string currentUserText)
    {
        var result = new List<AiChatMessage>();
        if (history is null || history.Count == 0) return result;

        var slice = history.TakeLast(6).ToList();

        // Guard against a caller passing history that already includes the current user prompt
        while (slice.Count > 0 &&
               !string.Equals(slice[^1].Role, "assistant", StringComparison.OrdinalIgnoreCase) &&
               string.Equals(slice[^1].Content?.Trim(), currentUserText.Trim(), StringComparison.Ordinal))
        {
            slice.RemoveAt(slice.Count - 1);
        }

        // Collapse consecutive identical roles and ensure history never ends with a dangling user turn
        foreach (var item in slice)
        {
            if (string.IsNullOrWhiteSpace(item.Content)) continue;
            var normRole = string.Equals(item.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user";
            if (result.Count > 0 && result[^1].Role == normRole)
            {
                result[^1] = new AiChatMessage(normRole, item.Content);
            }
            else
            {
                result.Add(new AiChatMessage(normRole, item.Content));
            }
        }

        while (result.Count > 0 && result[^1].Role == "user")
        {
            result.RemoveAt(result.Count - 1);
        }

        return result;
    }

    private static async Task<string> CallOpenAiCompatibleAsync(
        string endpoint,
        string? apiKey,
        string model,
        string userText,
        IReadOnlyList<AiChatMessage> history,
        Dictionary<string, string>? extraHeaders,
        CancellationToken ct)
    {
        var messages = new List<object>
        {
            new { role = "system", content = SystemPrompt }
        };

        foreach (var item in SanitizePriorHistory(history, userText))
        {
            messages.Add(new { role = item.Role, content = item.Content });
        }
        messages.Add(new { role = "user", content = userText });

        var body = new
        {
            model,
            messages,
            temperature = 0.4,
            max_tokens = 420
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
        req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        if (extraHeaders is not null)
        {
            foreach (var (k, v) in extraHeaders)
            {
                req.Headers.TryAddWithoutValidation(k, v);
            }
        }

        using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)resp.StatusCode}: {ShortenError(json)}");
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("choices", out var choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0)
        {
            var msg = choices[0].GetProperty("message");
            if (msg.TryGetProperty("content", out var content))
            {
                return content.GetString() ?? string.Empty;
            }
        }

        throw new InvalidOperationException("Pusta odpowiedź modelu.");
    }

    private static async Task<string> CallOllamaNativeAsync(
        string endpoint,
        string model,
        string userText,
        IReadOnlyList<AiChatMessage> history,
        CancellationToken ct)
    {
        var messages = new List<object>
        {
            new { role = "system", content = SystemPrompt }
        };
        foreach (var item in SanitizePriorHistory(history, userText))
        {
            messages.Add(new { role = item.Role, content = item.Content });
        }
        messages.Add(new { role = "user", content = userText });

        var body = new
        {
            model,
            messages,
            stream = false
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

        using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Ollama HTTP {(int)resp.StatusCode}: {ShortenError(json)}");
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("message", out var msg) &&
            msg.TryGetProperty("content", out var content))
        {
            return content.GetString() ?? string.Empty;
        }

        throw new InvalidOperationException("Nieprawidłowa odpowiedź Ollama.");
    }

    private static async Task<string> CallGeminiAsync(
        string apiKey,
        string model,
        string userText,
        IReadOnlyList<AiChatMessage> history,
        CancellationToken ct)
    {
        var contents = new List<object>();
        foreach (var item in SanitizePriorHistory(history, userText))
        {
            var role = string.Equals(item.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
            contents.Add(new
            {
                role,
                parts = new[] { new { text = item.Content } }
            });
        }
        contents.Add(new
        {
            role = "user",
            parts = new[] { new { text = userText } }
        });

        var body = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = SystemPrompt } }
            },
            contents,
            generationConfig = new
            {
                temperature = 0.4,
                maxOutputTokens = 420
            }
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

        using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini HTTP {(int)resp.StatusCode}: {ShortenError(json)}");
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
            candidates.ValueKind == JsonValueKind.Array &&
            candidates.GetArrayLength() > 0)
        {
            var cand = candidates[0];
            if (cand.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.ValueKind == JsonValueKind.Array &&
                parts.GetArrayLength() > 0 &&
                parts[0].TryGetProperty("text", out var textProp))
            {
                return textProp.GetString() ?? string.Empty;
            }
        }

        throw new InvalidOperationException("Pusta odpowiedź Gemini.");
    }

    private static AiAssistantResponse ParseStructuredLlmOutput(string rawText, string providerLabel)
    {
        var cleaned = (rawText ?? string.Empty).Trim();
        var jsonCandidate = ExtractJsonObject(cleaned);
        if (jsonCandidate is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonCandidate);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    string reply = GetStringInsensitive(root, "reply");
                    string mood = NormalizeMood(GetStringInsensitive(root, "mood"));
                    var actions = new List<AiAction>();

                    if (TryGetPropertyInsensitive(root, "actions", out var actionsEl) &&
                        actionsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in actionsEl.EnumerateArray())
                        {
                            if (item.ValueKind != JsonValueKind.Object) continue;
                            var type = GetStringInsensitive(item, "type").Trim().ToLowerInvariant();
                            var arg = GetStringInsensitive(item, "arg").Trim();
                            if (!string.IsNullOrEmpty(type))
                            {
                                actions.Add(new AiAction(type, arg));
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(reply) || actions.Count > 0)
                    {
                        return new AiAssistantResponse(
                            string.IsNullOrWhiteSpace(reply) ? "Już się tym zajmuję!" : StripEmojis(reply),
                            mood,
                            actions,
                            UsedFallback: false,
                            ProviderLabel: providerLabel);
                    }
                }
            }
            catch
            {
                // Fall through to plain text wrapper
            }
        }

        var plain = StripEmojis(cleaned);
        if (string.IsNullOrWhiteSpace(plain))
        {
            plain = "Gotowe! Jak jeszcze mogę pomóc w ZSA OS 9.0.1?";
        }

        return new AiAssistantResponse(plain, "happy", new List<AiAction>(), UsedFallback: false, ProviderLabel: providerLabel);
    }

    public static AiAssistantResponse ParseOfflineIntent(string rawInput, string? fallbackNotice)
    {
        var text = (rawInput ?? string.Empty).Trim();
        var lower = text.ToLowerInvariant();
        var actions = new List<AiAction>();
        string reply;
        string mood = "happy";

        // 1. Screenshot
        if (ContainsAny(lower, "zrzut", "screenshot", "screen", "скрин", "скриншот"))
        {
            actions.Add(new AiAction("screenshot", string.Empty));
            reply = "Robię zrzut całego ekranu i zapisuję PNG prosto na Pulpicie!";
            mood = "working";
        }
        // 2. System diagnostics (word boundaries on short tokens like "ram"/"cpu" to avoid matching "program"/"hologram")
        else if (ContainsAny(lower, "stan pc", "stan komputera", "diagnostyk", "bateri", "dysk", "wydajność", "wydajnosc", "система", "память", "батарея") ||
                 Regex.IsMatch(lower, @"\b(ram|cpu)\b"))
        {
            actions.Add(new AiAction("system_info", string.Empty));
            reply = "Sprawdzam na żywo pamięć RAM, procesor, dysk C: i stan baterii!";
            mood = "working";
        }
        // 3. Timer
        else if (ContainsAny(lower, "minutnik", "timer", "odlicz", "budzik", "таймер"))
        {
            var timerArg = ExtractTimerArg(lower);
            actions.Add(new AiAction("set_timer", timerArg));
            reply = $"Ustawiam minutnik ({timerArg}). Dam znać dzwonkiem, gdy czas minie!";
            mood = "working";
        }
        // 4. Create folder on Desktop
        else if (ContainsAny(lower, "utwórz folder", "stwórz folder", "nowy folder", "zrób folder", "założ folder", "załóż folder", "создай папку", "новая папка"))
        {
            var folderName = ExtractAfterKeywords(text, "folder", "папку", "папка");
            if (string.IsNullOrWhiteSpace(folderName)) folderName = $"ZSA_Projekt_{DateTime.Now:HHmm}";
            actions.Add(new AiAction("create_folder", folderName));
            reply = $"Tworzę bezpieczny folder „{folderName}” na Twoim Pulpicie!";
            mood = "working";
        }
        // 5. Create note on Desktop
        else if (ContainsAny(lower, "utwórz notatk", "stwórz notatk", "zapisz notatk", "nowa notatk", "zrób notatk", "notatka:", "создай заметк", "заметка:"))
        {
            var noteText = ExtractAfterKeywords(text, "notatkę", "notatke", "notatka", "notatki", "заметку", "заметка");
            if (string.IsNullOrWhiteSpace(noteText)) noteText = "Notatka z lekcji w AT MANS Łomża (ZSA OS 9.0.1).";
            actions.Add(new AiAction("create_note", noteText));
            reply = "Zapisuję Twoją notatkę na Pulpicie i otwieram ją w Notatniku!";
            mood = "working";
        }
        // 6. Plan tab specifically vs "Jaka lekcja?"
        else if (ContainsAny(lower, "otwórz plan", "pokaż plan", "plan lekcji", "otworz plan"))
        {
            actions.Add(new AiAction("open_app", "plan"));
            actions.Add(new AiAction("lesson_now", string.Empty));
            reply = "Otwieram Twój Plan Lekcji i sprawdzam bieżący dzwonek!";
            mood = "working";
        }
        else if (ContainsAny(lower, "jaka lekcja", "jakie lekcje", "kiedy dzwonek", "ile do dzwonka", "następna lekcja", "nastepna lekcja", "co teraz mamy", "какой урок", "расписание", "звонок"))
        {
            actions.Add(new AiAction("lesson_now", string.Empty));
            reply = "Już sprawdzam Twój aktualny rozkład zajęć w AT MANS Łomża!";
            mood = "working";
        }
        // 7. Sound toggle
        else if (ContainsAny(lower, "wycisz", "włącz dźwięk", "wyłącz dźwięk", "przełącz dźwięk", "dźwięk", "dzwiek", "звук"))
        {
            actions.Add(new AiAction("toggle_sound", string.Empty));
            reply = "Przełączam ustawienie dźwięków systemowych ZSA OS!";
            mood = "working";
        }
        // 8. Minimize all
        else if (ContainsAny(lower, "zminimalizuj wszystko", "minimalizuj wszystko", "pokaż pulpit", "pokaz pulpit", "сверни все"))
        {
            actions.Add(new AiAction("minimize_all", string.Empty));
            reply = "Minimalizuję otwarte okna — oto czysty pulpit ZSA OS 9.0.1!";
            mood = "working";
        }
        // 9. Lock / Boot exam
        else if (ContainsAny(lower, "zablokuj", "blokada inf", "lock exam", "egzamin startowy"))
        {
            actions.Add(new AiAction("lock_exam", string.Empty));
            reply = "Uruchamiam bramkę egzaminacyjną INF.03! Powodzenia!";
            mood = "shocked";
        }
        // 10. Open folders
        else if (ContainsAny(lower, "otwórz pobrane", "otworz pobrane", "folder pobrane", "downloads", "загрузки"))
        {
            actions.Add(new AiAction("open_folder", "downloads"));
            reply = "Otwieram folder Pobrane w Eksploratorze plików!";
            mood = "working";
        }
        else if (ContainsAny(lower, "otwórz dokumenty", "otworz dokumenty", "folder dokumenty", "documents", "документы"))
        {
            actions.Add(new AiAction("open_folder", "documents"));
            reply = "Otwieram folder Dokumenty!";
            mood = "working";
        }
        else if (ContainsAny(lower, "otwórz obrazy", "otworz obrazy", "folder obrazy", "pictures", "изображения"))
        {
            actions.Add(new AiAction("open_folder", "pictures"));
            reply = "Otwieram folder Obrazy!";
            mood = "working";
        }
        else if (ContainsAny(lower, "otwórz pulpit", "otworz pulpit", "folder pulpit", "рабочий стол"))
        {
            actions.Add(new AiAction("open_folder", "desktop"));
            reply = "Otwieram folder Pulpitu w Eksploratorze!";
            mood = "working";
        }
        // 11. Explicit URL opening
        else if (TryExtractUrl(text, out var extractedUrl))
        {
            actions.Add(new AiAction("open_url", extractedUrl));
            reply = $"Sprawdzam zasady ZSA Guardian i otwieram: {extractedUrl}";
            mood = "working";
        }
        // 12. Web search (Google / YouTube)
        else if (ContainsAny(lower, "wyszukaj", "znajdź w sieci", "znajdz w sieci", "google ", "szukaj ", "youtube ", "найди ", "погугли ", "ютуб "))
        {
            bool isYt = ContainsAny(lower, "youtube", "ютуб");
            var query = ExtractAfterKeywords(text, "wyszukaj", "znajdź w sieci", "znajdz w sieci", "google", "szukaj", "youtube", "найди", "погугли", "ютуб");
            if (string.IsNullOrWhiteSpace(query)) query = "INF.03 arkusze CKE";
            actions.Add(new AiAction("web_search", isYt ? $"youtube:{query}" : query));
            reply = isYt
                ? $"Szukam na YouTube: „{query}”!"
                : $"Wyszukuję w sieci: „{query}”!";
            mood = "working";
        }
        // 13. Open specific ZSA or Windows apps
        else if (TryMatchOpenApp(lower, out var appId, out var appLabel))
        {
            actions.Add(new AiAction("open_app", appId));
            reply = $"Już otwieram {appLabel}!";
            mood = "working";
        }
        // 14. Conversational AT MANS Łomża witty replies
        else if (ContainsAny(lower, "603", "mister e", "agent p", "kult"))
        {
            reply = "Ciiicho! W poniedziałek na 5. lekcji w s. 603 u Mister E. obowiązuje cisza 0,0 dB — a po 16:45 ponoć kręci się tam Tajny Kult Agenta P. z kablami RJ-45!";
            mood = "shocked";
        }
        else if (ContainsAny(lower, "inf.03", "inf03", "egzamin", "sql", "php"))
        {
            reply = "Złota zasada INF.03 w s. 606: nigdy nie odpalaj DELETE ani UPDATE bez WHERE, dodaj alt do img i pamiętaj o mysqli_close($conn)! Chcesz otworzyć CodePad albo szybki test?";
            mood = "happy";
        }
        else if (ContainsAny(lower, "cześć", "czesc", "hej", "siema", "dzień dobry", "dzien dobry", "hello", "hi", "привет"))
        {
            reply = "Cześć! Jestem Pan ZSA — Twój osobisty asystent ZSA OS 9.0.1. Mogę odpalać programy, robić zrzuty ekranu, pilnować dzwonków i ostrzegać przed salą 603!";
            mood = "happy";
        }
        else if (ContainsAny(lower, "pomoc", "help", "co umiesz", "komendy", "помощь"))
        {
            reply = "Napisz np.: „Jaka lekcja?”, „Otwórz Notatnik”, „Zrzut ekranu”, „Stan PC”, „Utwórz folder INF03”, „Minutnik 5 min”, „Otwórz mZSA” albo „Wyszukaj flexbox CSS”. Możesz też podłączyć darmowe AI (Groq/Gemini/Ollama) w ikonie koła zębatego!";
            mood = "happy";
        }
        else
        {
            reply = "Zanotowano w bazie AT MANS Łomża! W trybie Offline najlepiej reaguję na polecenia PC (np. „Zrzut ekranu”, „Stan PC”, „Otwórz Notatnik”, „Jaka lekcja?”, „Utwórz folder Projekt”), a po dodaniu darmowego klucza Groq lub Gemini możemy pogadać o wszystkim!";
            mood = "normal";
        }

        if (!string.IsNullOrWhiteSpace(fallbackNotice))
        {
            reply = $"[{fallbackNotice}] {reply}";
        }

        return new AiAssistantResponse(reply, mood, actions, UsedFallback: true, ProviderLabel: "Offline");
    }

    private static bool TryMatchOpenApp(string lower, out string appId, out string label)
    {
        var mappings = new (string[] Keywords, string Id, string Label)[]
        {
            (new[] { "mzsa", "legitymacj" }, "legitymacja", "mZSA Legitymację Ucznia"),
            (new[] { "librus", "synergi" }, "librus", "oficjalny portal Librus Synergia"),
            (new[] { "notatnik", "notepad", "блокнот" }, "notepad", "Notatnik Windows"),
            (new[] { "kalkulator windows", "calc.exe", "calc" }, "calc", "Kalkulator Windows"),
            (new[] { "kalkulator" }, "kalkulator", "Kalkulator ZSA"),
            (new[] { "paint", "mspaint", "пейнт" }, "mspaint", "Paint"),
            (new[] { "menedżer zadań", "menedzer zadan", "taskmgr", "диспетчер задач" }, "taskmgr", "Menedżer zadań"),
            (new[] { "eksplorator", "explorer", "проводник" }, "explorer", "Eksplorator plików"),
            (new[] { "wiersz poleceń", "wiersz polecen", "cmd" }, "cmd", "Wiersz poleceń Windows"),
            (new[] { "przeglądark", "przegladark", "browser", "браузер" }, "browser", "Przeglądarkę WWW"),
            (new[] { "market", "sklep" }, "market", "ZSA Market"),
            (new[] { "gry", "gier", "games" }, "games", "Centrum Gier ZSA"),
            (new[] { "dziennik" }, "dziennik", "Dziennik ZSA"),
            (new[] { "kwest", "quest", "przepustk" }, "quest", "Kwest Odblokowania AI/Gier"),
            (new[] { "codepad", "edytor kodu" }, "codepad", "ZSA CodePad"),
            (new[] { "ruletk", "koło fortuny", "kolo fortuny" }, "ruletka", "Koło Fortuny ZSA"),
            (new[] { "radio", "soundboard", "muzyk" }, "radio", "ZSA Radio"),
            (new[] { "terminal", "zsa-sh" }, "terminal", "ZSA Terminal"),
            (new[] { "terminarz", "sprawdzian" }, "terminarz", "Terminarz Sprawdzianów i Kartkówek"),
            (new[] { "wymówk", "wymowk" }, "wymowki", "Generator Wymówek ZSA"),
            (new[] { "fiszk" }, "fiszki", "Fiszkownik INF.03"),
            (new[] { "ustawieni", "opcje", "settings" }, "ustawienia", "Ustawienia ZSA OS 9.0.1"),
            (new[] { "egzamin", "kartkówk", "kartkowk", "test inf" }, "exam", "Egzamin INF.03"),
            (new[] { "kontrakt" }, "contract_preview", "Podgląd Kontraktu ZSA"),
            (new[] { "zsa 24", "telewizj", "tapeta tv" }, "tv", "ZSA 24 TV")
        };

        foreach (var (keywords, id, friendly) in mappings)
        {
            if (ContainsAny(lower, keywords))
            {
                appId = id;
                label = friendly;
                return true;
            }
        }

        appId = string.Empty;
        label = string.Empty;
        return false;
    }

    private static bool TryExtractUrl(string text, out string url)
    {
        var explicitMatch = Regex.Match(text, @"https?://[^\s""'<>]+", RegexOptions.IgnoreCase);
        if (explicitMatch.Success)
        {
            url = explicitMatch.Value.TrimEnd('.', ',', ';', ')', '!');
            return true;
        }

        var domainMatch = Regex.Match(text, @"\b((?:www\.)?[a-z0-9-]+\.(?:pl|com|org|net|io|dev|ai|gg|edu\.pl)(?:/[^\s""'<>]*)?)\b", RegexOptions.IgnoreCase);
        if (domainMatch.Success)
        {
            var raw = domainMatch.Groups[1].Value.TrimEnd('.', ',', ';', ')', '!');
            if (!raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                !raw.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + raw;
                return true;
            }
        }

        url = string.Empty;
        return false;
    }

    private static string ExtractTimerArg(string lower)
    {
        var match = Regex.Match(lower, @"(\d+)\s*(s|sek|sec|m|min|мин|сек)?");
        if (match.Success && int.TryParse(match.Groups[1].Value, out int num) && num > 0)
        {
            var unit = match.Groups[2].Value;
            if (unit.StartsWith("s", StringComparison.OrdinalIgnoreCase) || unit.StartsWith("сек", StringComparison.OrdinalIgnoreCase))
            {
                return $"{num}s";
            }
            return $"{num}m";
        }
        return "5m";
    }

    private static string ExtractAfterKeywords(string original, params string[] keywords)
    {
        foreach (var kw in keywords)
        {
            int idx = original.IndexOf(kw, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var tail = original[(idx + kw.Length)..].Trim(' ', ':', '-', '„', '”', '"', '\'');
                if (!string.IsNullOrWhiteSpace(tail))
                {
                    return tail;
                }
            }
        }
        return string.Empty;
    }

    private static bool ContainsAny(string source, params string[] needles)
    {
        foreach (var n in needles)
        {
            if (source.Contains(n, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static string? ExtractJsonObject(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        int start = text.IndexOf('{');
        if (start < 0) return null;

        int depth = 0;
        bool inString = false;
        bool escape = false;
        for (int i = start; i < text.Length; i++)
        {
            char c = text[i];
            if (escape)
            {
                escape = false;
                continue;
            }
            if (c == '\\' && inString)
            {
                escape = true;
                continue;
            }
            if (c == '"')
            {
                inString = !inString;
                continue;
            }
            if (!inString)
            {
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return text[start..(i + 1)];
                    }
                }
            }
        }
        return null;
    }

    private static bool TryGetPropertyInsensitive(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in obj.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static string GetStringInsensitive(JsonElement obj, string name)
    {
        return TryGetPropertyInsensitive(obj, name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString() ?? string.Empty
            : string.Empty;
    }

    private static string NormalizeMood(string? mood) => (mood ?? "normal").Trim().ToLowerInvariant() switch
    {
        "happy" => "happy",
        "working" => "working",
        "shocked" => "shocked",
        "angry" => "angry",
        "sleepy" => "sleepy",
        _ => "normal"
    };

    private static string ShortenError(string msg)
    {
        if (string.IsNullOrWhiteSpace(msg)) return "Nieznany błąd";
        var flat = msg.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return flat.Length > 120 ? flat[..120] + "..." : flat;
    }

    public static string StripEmojis(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var sb = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            int v = rune.Value;
            bool isEmoji =
                (v >= 0x1F300 && v <= 0x1FAFF) ||
                (v >= 0x2600 && v <= 0x27BF) ||
                v == 0xFE0F ||
                v == 0x200D;
            if (!isEmoji)
            {
                sb.Append(rune.ToString());
            }
        }
        return sb.ToString().Trim();
    }
}
