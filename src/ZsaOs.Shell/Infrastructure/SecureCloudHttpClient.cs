using System.Globalization;
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;

namespace ZsaOs.Shell.Infrastructure;

/// <summary>
/// Hardened cloud HTTP factory and HMAC-SHA256 request signer for ZSA OS 9.4.1.
/// Enforces TLS 1.2/1.3, optional proxy control, pinned billing host validation,
/// and canonical per-device HMAC-SHA256 request signing.
/// </summary>
public static class SecureCloudHttpClient
{
    public const string PinnedCloudHost = "zsa-os-billing-v8.zsa-os.workers.dev";

    /// <summary>
    /// Creates a hardened HttpClient backed by SocketsHttpHandler with strict TLS 1.2/1.3.
    /// </summary>
    public static HttpClient CreateClient(bool allowSystemProxy = false, TimeSpan? timeout = null)
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = allowSystemProxy,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = TimeSpan.FromSeconds(10),
            SslOptions = new SslClientAuthenticationOptions
            {
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }
        };

        var client = new HttpClient(handler)
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZSA-OS-Shell/9.4.1");
        return client;
    }

    /// <summary>
    /// Validates that the cloud endpoint uses HTTPS and matches the pinned production host
    /// (unless admin custom override is explicitly enabled).
    /// </summary>
    public static bool ValidateCloudUrl(string url, bool allowCustomOverride = false)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrWhiteSpace(uri.Host)) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;

        if (!allowCustomOverride)
        {
            return string.Equals(uri.Host, PinnedCloudHost, StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    /// <summary>
    /// Builds an HttpRequestMessage signed with ZSA OS 9.4.1 canonical device HMAC-SHA256 headers:
    /// X-ZSA-Device-Id, X-ZSA-Timestamp (Unix seconds), X-ZSA-Nonce (16B random hex),
    /// X-ZSA-Device-Token, and X-ZSA-Signature.
    /// </summary>
    public static HttpRequestMessage CreateSignedRequest(
        HttpMethod method,
        string url,
        string? jsonBody,
        string deviceId,
        string deviceToken,
        string deviceSecret)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri))
        {
            throw new ArgumentException("Nieprawidłowy adres URL żądania chmurowego.", nameof(url));
        }

        string bodyText = jsonBody ?? string.Empty;
        byte[] bodyBytes = Encoding.UTF8.GetBytes(bodyText);
        string bodySha256 = Convert.ToHexString(SHA256.HashData(bodyBytes)).ToLowerInvariant();

        string ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        string canonical = $"{method.Method.ToUpperInvariant()}\n{uri.AbsolutePath}\n{ts}\n{nonce}\n{bodySha256}";
        byte[] secretBytes = Encoding.UTF8.GetBytes(deviceSecret ?? string.Empty);
        byte[] canonicalBytes = Encoding.UTF8.GetBytes(canonical);
        string signature = Convert.ToHexString(HMACSHA256.HashData(secretBytes, canonicalBytes)).ToLowerInvariant();

        var request = new HttpRequestMessage(method, uri);
        request.Headers.TryAddWithoutValidation("X-ZSA-Device-Id", deviceId ?? string.Empty);
        request.Headers.TryAddWithoutValidation("X-ZSA-Timestamp", ts);
        request.Headers.TryAddWithoutValidation("X-ZSA-Nonce", nonce);
        request.Headers.TryAddWithoutValidation("X-ZSA-Device-Token", deviceToken ?? string.Empty);
        request.Headers.TryAddWithoutValidation("X-ZSA-Signature", signature);

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        return request;
    }
}
