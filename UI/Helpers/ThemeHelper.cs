using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace leaftube.UI.Helpers;

internal static class ThemeHelper
{
    public static bool IsDark(string? themeName)
    {
        return ThemePluginService.IsDark(themeName);
    }

    public static Brush GetBrush(string key, bool isDarkTheme)
    {
        var themeKey = isDarkTheme ? "Dark" : "Light";
        foreach (var mergedDictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (mergedDictionary.ThemeDictionaries.TryGetValue(themeKey, out var themeDictionary)
                && themeDictionary is ResourceDictionary resourceDictionary
                && resourceDictionary.TryGetValue(key, out var value)
                && value is Brush brush)
            {
                return brush;
            }
        }
        return new SolidColorBrush(Microsoft.UI.Colors.Gray);
    }

    public static void ApplyElementTheme(FrameworkElement root, bool isDarkTheme)
    {
        root.RequestedTheme = isDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
    }

    public static void ApplyTextBoxColors(TextBox textBox, bool isDarkTheme)
    {
        var textColor = ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color;
        var placeholderColor = ((SolidColorBrush)GetBrush("LeafMutedTextBrush", isDarkTheme)).Color;
        textBox.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(128, textColor.R, textColor.G, textColor.B));
        textBox.PlaceholderForeground = new SolidColorBrush(Windows.UI.Color.FromArgb(107, placeholderColor.R, placeholderColor.G, placeholderColor.B));
        textBox.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        textBox.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    public static void ApplyShellIconColors(DependencyObject root, bool isDarkTheme)
    {
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is FontIcon fontIcon)
            {
                var keepPrimary = fontIcon.Foreground is SolidColorBrush brush
                    && brush.Color == ((SolidColorBrush)GetBrush("LeafPrimaryBrush", isDarkTheme)).Color;
                if (!keepPrimary)
                    fontIcon.Foreground = GetBrush("LeafTextBrush", isDarkTheme);
            }
            ApplyShellIconColors(child, isDarkTheme);
        }
    }

    public static void ApplyAccentControls(bool isDarkTheme)
    {
        var primary = ((SolidColorBrush)GetBrush("LeafPrimaryBrush", isDarkTheme)).Color;
        var accent = ((SolidColorBrush)GetBrush("LeafAccentBrush", isDarkTheme)).Color;
        var deep = ((SolidColorBrush)GetBrush("LeafDeepBrush", isDarkTheme)).Color;
        var themeKey = isDarkTheme ? "Dark" : "Light";
        foreach (var mergedDictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (!mergedDictionary.ThemeDictionaries.TryGetValue(themeKey, out var themeDictionary)
                || themeDictionary is not ResourceDictionary resourceDictionary)
                continue;
            SetBrush(resourceDictionary, "AccentFillColorDefaultBrush", primary);
            SetBrush(resourceDictionary, "AccentFillColorSecondaryBrush", accent);
            SetBrush(resourceDictionary, "AccentFillColorTertiaryBrush", deep);
            SetBrush(resourceDictionary, "SliderThumbBackground", primary);
            SetBrush(resourceDictionary, "SliderThumbBackgroundPointerOver", accent);
            SetBrush(resourceDictionary, "SliderThumbBackgroundPressed", deep);
            SetBrush(resourceDictionary, "SliderTrackValueFill", primary);
            SetBrush(resourceDictionary, "SliderTrackValueFillPointerOver", accent);
            SetBrush(resourceDictionary, "SliderTrackValueFillPressed", deep);
            SetBrush(resourceDictionary, "SliderTrackFill", ((SolidColorBrush)GetBrush("LeafDeepBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "SliderTrackFillPointerOver", ((SolidColorBrush)GetBrush("LeafBorderBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "SliderTrackFillPressed", ((SolidColorBrush)GetBrush("LeafDeepBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "TextControlHeaderForeground", ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "ToggleSwitchFillOn", primary);
            SetBrush(resourceDictionary, "ToggleSwitchFillOnPointerOver", accent);
            SetBrush(resourceDictionary, "ToggleSwitchFillOnPressed", deep);
            SetBrush(resourceDictionary, "ToggleSwitchStrokeOn", primary);
            SetBrush(resourceDictionary, "ToggleSwitchStrokeOnPointerOver", accent);
            SetBrush(resourceDictionary, "ToggleSwitchStrokeOnPressed", deep);
            foreach (var key in new[] { "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed" })
                SetBrush(resourceDictionary, key, ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "TextFillColorPrimaryBrush", ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "TextFillColorSecondaryBrush", ((SolidColorBrush)GetBrush("LeafMutedTextBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "ToggleSwitchHeaderForeground", ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "ToggleSwitchContentForeground", ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color);
            SetBrush(resourceDictionary, "SliderHeaderForeground", ((SolidColorBrush)GetBrush("LeafTextBrush", isDarkTheme)).Color);
        }
    }

    public static void ApplySettingsText(DependencyObject root, bool isDarkTheme)
    {
        var text = GetBrush("LeafTextBrush", isDarkTheme);
        if (root is ToggleSwitch toggle)
            toggle.Foreground = text;
        if (root is Slider slider)
            slider.Foreground = text;
        if (root is TextBox textBox)
        {
            textBox.Foreground = text;
            textBox.PlaceholderForeground = GetBrush("LeafMutedTextBrush", isDarkTheme);
        }
        if (root is TextBlock textBlock && IsSettingsControlLabel(root))
            textBlock.Foreground = text;
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
            ApplySettingsText(VisualTreeHelper.GetChild(root, index), isDarkTheme);
    }

    private static bool IsSettingsControlLabel(DependencyObject node)
    {
        var current = VisualTreeHelper.GetParent(node);
        while (current is not null)
        {
            if (current is TextBox || current is Slider || current is ToggleSwitch)
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private static void SetBrush(ResourceDictionary resourceDictionary, string key, Windows.UI.Color color)
    {
        if (resourceDictionary.TryGetValue(key, out var value) && value is SolidColorBrush brush)
            brush.Color = color;
    }

    public static void ApplyLeafIcons(DependencyObject root)
    {
        if (root is leaftube.LeafIcon leafIcon)
            leafIcon.Rebuild();
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
            ApplyLeafIcons(VisualTreeHelper.GetChild(root, index));
    }
}
