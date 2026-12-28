using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace leaftube.Core.Session;

// The signed-in account. ChannelId is empty when YouTube did not send one.
public sealed record AccountInfo(string Name, string Handle, string AvatarUrl, string ChannelId)
{
    // Opens the account's page without asking YouTube, for an account that has no channel.
    public const string PageWithoutChannel = "https://music.youtube.com/profile";

    // From the channel page. Empty when the channel has no banner.
    public string BannerUrl { get; init; } = "";

    public static readonly AccountInfo None = new("", "", "", "");

    public string PageUrl => ChannelId.Length > 0 ? "https://music.youtube.com/channel/" + ChannelId : PageWithoutChannel;

    public bool IsOwnPage(string? url) =>
        url is not null && (ChannelId.Length > 0 ? url.Contains(ChannelId, StringComparison.Ordinal) : url.StartsWith(PageWithoutChannel, StringComparison.Ordinal));
}

// Which account a YouTube Music page is signed in to. Index is the account's place in Google's account list,
// PageId is set when a channel of that account is used.
public sealed record AccountSession(bool IsLoggedIn, string Index, string PageId)
{
    public static readonly AccountSession Default = new(false, "0", "");

    // Null while the page is loading, or when it is not YouTube Music.
    public static async Task<AccountSession?> ReadAsync(WebView2 webView)
    {
        var session = await ReadPageAsync(webView);
        // YouTube can show a stored copy of its page, which still has the account after signing out. The cookies are always right.
        return session is { IsLoggedIn: true } && !await HasSignInCookieAsync(webView.CoreWebView2) ? Default : session;
    }

    private static async Task<bool> HasSignInCookieAsync(CoreWebView2 browser) =>
        (await browser.CookieManager.GetCookiesAsync("https://music.youtube.com")).Any(cookie => cookie.Name is "SAPISID" or "__Secure-3PAPISID");

    private static Task<AccountSession?> ReadPageAsync(WebView2 webView) => WebViewJson.ExecuteAsync<AccountSession>(webView, """
        (() => {
          const config = window.ytcfg && window.ytcfg.data_;
          if (location.hostname !== 'music.youtube.com' || !config || !('LOGGED_IN' in config)) return null;
          return {
            isLoggedIn: String(config.LOGGED_IN) === 'true' || config.LOGGED_IN === 1,
            index: String(config.SESSION_INDEX || '0'),
            pageId: String(config.DELEGATED_SESSION_ID || '')
          };
        })()
        """);

    // Forgets the account on this computer. The answers to Google's cookie question stay, so it is not asked again.
    public static async Task SignOutAsync(CoreWebView2 browser)
    {
        // YouTube's stored copy of its page, which was made for the account.
        await browser.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.ServiceWorkers | CoreWebView2BrowsingDataKinds.CacheStorage);
        foreach (var cookie in await browser.CookieManager.GetCookiesAsync(""))
            if (cookie.Name is not ("SOCS" or "CONSENT")) browser.CookieManager.DeleteCookie(cookie);
    }
}
