using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace leaftube.UI.Services;

internal sealed class ShellUiService
{
    public void ApplyTheme(FrameworkElement root, bool isDark) =>
        ThemeHelper.ApplyElementTheme(root, isDark);

    public void ApplySearchBox(TextBox searchBox, bool isDark) =>
        ThemeHelper.ApplyTextBoxColors(searchBox, isDark);
}
