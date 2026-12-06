using System.Net.Http;
using System.Text;
using System.Text.Json;
using ZsaOs.Core.Models;

namespace ZsaOs.Zas.Services;

public sealed record ChatHistoryEntry(string Role, string Content);

public sealed class ZasAiProxyClient : IDisposable
{
    private readonly HttpClient _http;

    public ZasAiProxyClient()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("ZAS/9.4.1 (ZSA OS)");
    }

    public async Task<ZasReply> SendAsync(
        string serverBaseUrl,
        string message,
        List<ChatHistoryEntry> history,
        string studentName,
        string activeClass,
        CancellationToken ct = default)
    {
        var baseUrl = BillingEndpoint.Normalize(serverBaseUrl).TrimEnd('/');
        var endpoint = $"{baseUrl}/api/ai/chat";

        var trimmedHistory = history
            .Where(h => !string.IsNullOrWhiteSpace(h.Content) && (h.Role == "user" || h.Role == "assistant"))
            .TakeLast(12)
            .Select(h => new { role = h.Role, content = h.Content })
            .ToList();

        var body = new
        {
            message,
            history = trimmedHistory,
            studentName = string.IsNullOrWhiteSpace(studentName) ? "Uczeń" : studentName,
            activeClass = activeClass ?? string.Empty
        };

        try
        {
            var json = JsonSerializer.Serialize(body, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(endpoint, content, ct);
            var rawResponse = await response.Content.ReadAsStringAsync(ct);

            if (!string.IsNullOrWhiteSpace(rawResponse))
            {
                try
                {
                    using var doc = JsonDocument.Parse(rawResponse);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("notConfigured", out var nc) && nc.ValueKind == JsonValueKind.True)
                    {
                        var serverMsg = TryGetString(root, "error") ?? TryGetString(root, "message")
                            ?? "Usługa AI na serwerze ZSA OS nie została jeszcze skonfigurowana przez administratora.";
                        return new ZasReply(
                            Ok: false,
                            Reply: serverMsg,
                            Source: "ai",
                            NotConfigured: true);
                    }

                    var replyText =
                        TryGetString(root, "reply") ??
                        TryGetString(root, "answer") ??
                        TryGetString(root, "text") ??
                        TryGetString(root, "content");

                    if (response.IsSuccessStatusCode && !string.IsNullOrWhiteSpace(replyText))
                    {
                        return new ZasReply(true, replyText.Trim(), "ai");
                    }

                    var errText = TryGetString(root, "error") ?? TryGetString(root, "message");
                    if (!string.IsNullOrWhiteSpace(errText))
                    {
                        return new ZasReply(false, errText, "ai");
                    }
                }
                catch (JsonException)
                {
                    // Fall through to HTTP status handling
                }
            }

            return new ZasReply(
                false,
                $"Serwer AI ZSA OS zwrócił kod {(int)response.StatusCode}. Możesz przełączyć się na tryb Offline.",
                "ai");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ZasReply(
                false,
                "Przekroczono czas oczekiwania na odpowiedź serwera AI ZSA OS. Możesz przełączyć się na tryb Offline.",
                "ai");
        }
        catch (HttpRequestException)
        {
            return new ZasReply(
                false,
                "Brak połączenia z serwerem AI ZSA OS. Sprawdź internet lub przełącz się na tryb Offline.",
                "ai");
        }
        catch (Exception ex)
        {
            return new ZasReply(
                false,
                $"Nie udało się połączyć z serwerem AI: {ex.Message}",
                "ai");
        }
    }

    private static string? TryGetString(JsonElement root, string name)
    {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(name, out var prop) &&
            prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }
        return null;
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
