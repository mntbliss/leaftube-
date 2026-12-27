using leaftube.Models;

namespace leaftube.UI.Services;

internal sealed class SearchUiService
{
    private readonly NavigationUiService navigation;

    public SearchUiService(NavigationUiService navigation)
    {
        this.navigation = navigation;
    }

    public string Tab { get; set; } = "all";

    public string UrlFor(string query) =>
        "https://music.youtube.com/search?q=" + Uri.EscapeDataString(query.Trim());

}
