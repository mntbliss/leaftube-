using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;

namespace leaftube.Core.Session;

public sealed class AdBlockService
{
    private readonly HashSet<CoreWebView2> attachedCores = [];

    private static readonly string[] BlockedHostFragments =
    [
        "doubleclick.net",
        "googlesyndication.com",
        "googleadservices.com",
        "google-analytics.com",
        "googletagmanager.com",
        "adservice.google.",
        "pagead2.googlesyndication.com",
        "static.doubleclick.net",
        "fundingchoicesmessages.google.com",
        "googleads.g.doubleclick.net",
        "ad.youtube.com",
    ];

    private static readonly string[] BlockedPathFragments =
    [
        "/pagead/",
        "/ptracking",
        "/api/stats/ads",
        "/get_midroll_",
        "/pcs/activeview",
        "/pagead/adview",
        "/instream/ad_status.js",
        "/youtubei/v1/player/ad",
        "/api/stats/qoe?adformat",
        "/pcs/view",
        "/pagead/lvz",
    ];

    public void Attach(CoreWebView2 coreWebView)
    {
        if (!attachedCores.Add(coreWebView)) return;
        coreWebView.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        coreWebView.WebResourceRequested += OnWebResourceRequested;
    }

    private void OnWebResourceRequested(CoreWebView2 sender, CoreWebView2WebResourceRequestedEventArgs args)
    {
        var requestUrl = args.Request.Uri ?? "";
        if (!ShouldBlock(requestUrl)) return;

        args.Response = sender.Environment.CreateWebResourceResponse(
            new InMemoryRandomAccessStream(),
            204,
            "No Content",
            "Content-Type: text/plain");
    }

    private static bool ShouldBlock(string requestUrl)
    {
        if (string.IsNullOrWhiteSpace(requestUrl)) return false;
        var lowerUrl = requestUrl.ToLowerInvariant();
        foreach (var hostFragment in BlockedHostFragments)
        {
            if (lowerUrl.Contains(hostFragment, StringComparison.Ordinal)) return true;
        }
        foreach (var pathFragment in BlockedPathFragments)
        {
            if (lowerUrl.Contains(pathFragment, StringComparison.Ordinal)) return true;
        }
        return false;
    }
}
