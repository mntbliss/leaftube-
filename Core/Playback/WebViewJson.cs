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
}
