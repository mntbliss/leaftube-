using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace leaftube.Core.Session;

public sealed class WebViewSessionService
{
    private readonly SettingsService settingsService;
    private readonly AdBlockService adBlockService = new();

    public WebViewSessionService(SettingsService settingsService)
    {
        this.settingsService = settingsService;
    }

    public async Task<CoreWebView2> PrepareAsync(
        WebView2 webView,
        CoreWebView2Environment environment,
        bool enableContextMenus,
        Func<string?, bool>? isAllowedUrl = null)
    {
        await webView.EnsureCoreWebView2Async(environment);
        var core = webView.CoreWebView2 ?? throw new InvalidOperationException("WebView failed to start.");
        ApplyCommonSettings(core, enableContextMenus);
        adBlockService.Attach(core);
        if (isAllowedUrl is not null)
        {
            core.NavigationStarting += (_, args) =>
            {
                if (!isAllowedUrl(args.Uri))
                    args.Cancel = true;
            };
        }

        return core;
    }

    private void ApplyCommonSettings(CoreWebView2 core, bool enableContextMenus)
    {
        core.Settings.AreDefaultContextMenusEnabled = enableContextMenus;
        core.Settings.AreDevToolsEnabled = settingsService.Settings.Developer.IsDeveloperConsoleEnabled;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = true;
        try { core.Settings.IsReputationCheckingRequired = false; } catch { }
    }
}
