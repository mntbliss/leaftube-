using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace leaftube.Core.Catalog;

internal sealed class InnerTubeClient
{
    private readonly CookieContainer cookies = new();
    private readonly HttpClient http;
    private string cookieHeader = "";

    public InnerTubeClient()
    {
        http = new HttpClient(new HttpClientHandler
        {
            CookieContainer = cookies,
            AutomaticDecompression = DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:88.0) Gecko/20100101 Firefox/88.0");
        http.DefaultRequestHeaders.TryAddWithoutValidation("Origin", "https://music.youtube.com");
        http.DefaultRequestHeaders.Referrer = new Uri("https://music.youtube.com/");
    }

    public string LastEndpoint { get; private set; } = "";
    public string LastRequestId { get; private set; } = "";
    public int LastByteCount { get; private set; }
    public string LastJsonPreview { get; private set; } = "";

    public async Task CopyCookiesAsync(CoreWebView2 core)
    {
        cookieHeader = "";
        foreach (var host in new[] { "https://music.youtube.com", "https://www.youtube.com", "https://youtube.com" })
        {
            var list = await core.CookieManager.GetCookiesAsync(host);
            foreach (var cookie in list)
            {
                try
                {
                    cookies.Add(new Cookie(cookie.Name, cookie.Value, cookie.Path, cookie.Domain.TrimStart('.')));
                }
                catch
                {
                }
            }
        }

        var musicCookies = await core.CookieManager.GetCookiesAsync("https://music.youtube.com");
        cookieHeader = string.Join("; ", musicCookies.Select(cookie => cookie.Name + "=" + cookie.Value));
    }

    public async Task<JsonDocument> PostAsync(string endpoint, Dictionary<string, object?> body)
    {
        body["context"] = new Dictionary<string, object?>
        {
            ["client"] = new Dictionary<string, object?>
            {
                ["clientName"] = "WEB_REMIX",
                ["clientVersion"] = "1." + DateTime.UtcNow.ToString("yyyyMMdd") + ".01.00",
                ["hl"] = "en",
                ["gl"] = "US",
            },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://music.youtube.com/youtubei/v1/" + endpoint + "?prettyPrint=false")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrWhiteSpace(cookieHeader))
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        var sapisid = ReadCookieValue("SAPISID") ?? ReadCookieValue("__Secure-3PAPISID");
        if (!string.IsNullOrWhiteSpace(sapisid))
        {
            request.Headers.TryAddWithoutValidation("Authorization", BuildSapisidHash(sapisid));
            request.Headers.TryAddWithoutValidation("X-Goog-AuthUser", "0");
        }

        using var response = await http.SendAsync(request);
        var json = await response.Content.ReadAsStringAsync();
        LastEndpoint = endpoint;
        LastRequestId = body.TryGetValue("query", out var query) ? query?.ToString() ?? ""
            : body.TryGetValue("browseId", out var browseId) ? browseId?.ToString() ?? ""
            : body.TryGetValue("videoId", out var videoId) ? videoId?.ToString() ?? ""
            : "";
        LastByteCount = Encoding.UTF8.GetByteCount(json);
        LastJsonPreview = json.Length <= 4000 ? json : json[..4000];
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(json);
    }

    private string? ReadCookieValue(string name)
    {
        foreach (Cookie cookie in cookies.GetCookies(new Uri("https://music.youtube.com")))
        {
            if (string.Equals(cookie.Name, name, StringComparison.OrdinalIgnoreCase))
                return cookie.Value;
        }
        return null;
    }

    private static string BuildSapisidHash(string sapisid)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(timestamp + " " + sapisid + " https://music.youtube.com"))).ToLowerInvariant();
        return "SAPISIDHASH " + timestamp + "_" + hash;
    }
}
