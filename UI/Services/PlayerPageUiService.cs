using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.UI.Services;

internal sealed class PlayerPageUiService
{
    public void Show(Grid playerPage, ScrollViewer catalogScroll)
    {
        catalogScroll.Visibility = Visibility.Collapsed;
        playerPage.Visibility = Visibility.Visible;
        playerPage.Opacity = 1;
        playerPage.IsHitTestVisible = true;
    }

    public void Hide(Grid playerPage, ScrollViewer catalogScroll)
    {
        playerPage.Visibility = Visibility.Collapsed;
        catalogScroll.Visibility = Visibility.Visible;
    }
}
