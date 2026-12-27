using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.Core.Playback;

internal static class WebViewJson
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static async Task<T?> ExecuteAsync<T>(WebView2 webView, string script)
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync(script);
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return default;
            return JsonSerializer.Deserialize<T>(raw, Options);
        }
        catch
        {
            return default;
        }
    }

    public static async Task<string> ExecuteStringAsync(WebView2 webView, string script)
    {
        try
        {
            var raw = await webView.ExecuteScriptAsync(script);
            if (string.IsNullOrWhiteSpace(raw) || raw == "null") return "";
            return JsonSerializer.Deserialize<string>(raw, Options) ?? raw.Trim('"');
        }
        catch
        {
            return "";
        }
    }

    public static string Encode(string? value) => JsonSerializer.Serialize(value ?? "");
}
