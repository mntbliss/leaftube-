using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace leaftube.Core.Catalog;

internal sealed class InnerTubeClient
{
    private readonly HttpClient http;

    public InnerTubeClient()
    {
        http = new HttpClient(new HttpClientHandler
        {
            // The cookies come from the browser. With its own copies too, old ones would be sent next to the new ones.
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
        })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:88.0) Gecko/20100101 Firefox/88.0");
        http.DefaultRequestHeaders.TryAddWithoutValidation("Origin", "https://music.youtube.com");
        http.DefaultRequestHeaders.Referrer = new Uri("https://music.youtube.com/");
    }

    // The browser that is signed in, and the account it uses.
    public CoreWebView2? Browser { get; set; }
    public AccountSession Session { get; set; } = AccountSession.Default;

    // How often YouTube was asked since the start of the app.
    public int RequestCount { get; private set; }
    public string LastEndpoint { get; private set; } = "";
    public string LastRequestId { get; private set; } = "";
    public int LastByteCount { get; private set; }
    public string LastJsonPreview { get; private set; } = "";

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
        // Read for every request, because Google replaces some of them every few minutes.
        var cookies = Browser is null ? [] : await Browser.CookieManager.GetCookiesAsync("https://music.youtube.com");
        if (cookies.Count > 0)
            request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", cookies.Select(cookie => cookie.Name + "=" + cookie.Value)));
        var sapisid = (cookies.FirstOrDefault(cookie => cookie.Name == "SAPISID") ?? cookies.FirstOrDefault(cookie => cookie.Name == "__Secure-3PAPISID"))?.Value;
        if (!string.IsNullOrWhiteSpace(sapisid))
        {
            request.Headers.TryAddWithoutValidation("Authorization", BuildSapisidHash(sapisid));
            request.Headers.TryAddWithoutValidation("X-Goog-AuthUser", Session.Index);
            if (Session.PageId.Length > 0) request.Headers.TryAddWithoutValidation("X-Goog-PageId", Session.PageId);
        }

        RequestCount++;
        using var response = await http.SendAsync(request);
        var json = await response.Content.ReadAsStringAsync();
        LastEndpoint = endpoint;
        LastRequestId = body.TryGetValue("query", out var query) ? query?.ToString() ?? ""
            : body.TryGetValue("browseId", out var browseId) ? browseId?.ToString() ?? ""
            : body.TryGetValue("videoId", out var videoId) ? videoId?.ToString() ?? ""
            : "";
        LastByteCount = Encoding.UTF8.GetByteCount(json);
        LastJsonPreview = json.Length <= 4000 ? json : json[..4000];
        if (!response.IsSuccessStatusCode)
            throw new CatalogRequestException((LastEndpoint + " " + LastRequestId).TrimEnd(), LastJsonPreview, response.StatusCode, !string.IsNullOrWhiteSpace(sapisid));
        return JsonDocument.Parse(json);
    }

    // A page of youtube.com. It is public, so nothing about the signed-in account is sent.
    public async Task<JsonDocument> BrowsePublicAsync(string field, string value, CancellationToken cancellation = default)
    {
        var body = new Dictionary<string, object?>
        {
            [field] = value,
            ["context"] = new { client = new { clientName = "WEB", clientVersion = "2." + DateTime.UtcNow.ToString("yyyyMMdd") + ".01.00", hl = "en", gl = "US" } },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/browse?prettyPrint=false")
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Origin", "https://www.youtube.com");
        request.Headers.Referrer = new Uri("https://www.youtube.com/");
        RequestCount++;
        using var response = await http.SendAsync(request, cancellation);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellation));
    }

    private static string BuildSapisidHash(string sapisid)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(timestamp + " " + sapisid + " https://music.youtube.com"))).ToLowerInvariant();
        return "SAPISIDHASH " + timestamp + "_" + hash;
    }
}
