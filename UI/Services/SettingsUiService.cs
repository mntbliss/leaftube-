using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.UI.Services;

internal sealed class SettingsUiService
{
    public void ShowTab(string tab, params (string Name, StackPanel Panel)[] panels)
    {
        foreach (var panel in panels)
            panel.Panel.Visibility = string.Equals(panel.Name, tab, StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
    }
}
