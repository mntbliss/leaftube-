namespace leaftube.UI.Theming;

// One line of a theme.css: its name, the app brush it colors, and the WinUI brushes that follow it.
internal sealed record ThemeToken(string CssName, string BrushKey, params string[] FollowingBrushKeys);

internal static class ThemeTokens
{
    public const string InactiveGrayscale = "--buttons-inactive-grayscale";
    public const string VideoCornerRadius = "--video-corner-radius";

    public static readonly ThemeToken[] Colors =
    [
        new("--background-color", "LeafBackgroundBrush"),
        new("--surface-color", "LeafSurfaceBrush"),
        new("--hover-color", "LeafSurfaceHoverBrush"),
        new("--placeholder-color", "LeafDeepBrush",
            "AccentFillColorTertiaryBrush", "ToggleSwitchFillOnPressed", "ToggleSwitchStrokeOnPressed"),
        new("--borders-color", "LeafBorderBrush"),
        new("--drag-preview-color", "LeafCreamBrush"),
        new("--theme-switch-color", "LeafThemeBlendBrush"),

        new("--text-color", "LeafTextBrush",
            "TextFillColorPrimaryBrush", "TextControlHeaderForeground", "SliderHeaderForeground",
            "ToggleSwitchHeaderForeground", "ToggleSwitchContentForeground",
            "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed",
            "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused"),
        new("--muted-text-color", "LeafMutedTextBrush",
            "TextFillColorSecondaryBrush", "TextControlPlaceholderForeground",
            "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused"),
        new("--accent-color", "LeafAccentBrush",
            "AccentFillColorSecondaryBrush", "ToggleSwitchFillOnPointerOver", "ToggleSwitchStrokeOnPointerOver", "ToolTipBorderBrush",
            "ScrollBarThumbFill", "ScrollBarThumbFillPointerOver", "ScrollBarThumbFillPressed",
            "ScrollBarThumbBackground", "ScrollBarPanningThumbBackground", "ScrollBarButtonArrowForeground",
            "ScrollBarButtonArrowForegroundPointerOver", "ScrollBarButtonArrowForegroundPressed"),
        new("--primary-color", "LeafPrimaryBrush",
            "AccentFillColorDefaultBrush", "SystemAccentColorBrush", "ToggleSwitchFillOn", "ToggleSwitchStrokeOn"),

        new("--buttons-color", "LeafButtonBrush"),
        new("--buttons-inactive-color", "LeafButtonInactiveBrush"),

        new("--progress-bar-active-color", "LeafProgressActiveBrush"),
        new("--progress-bar-inactive-color", "LeafProgressInactiveBrush"),

        new("--slider-inner-color", "LeafSliderInnerBrush",
            "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed"),
        new("--slider-outer-color", "LeafSliderOuterBrush",
            "SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed", "SliderTrackFillDisabled"),
        new("--slider-handle-color", "LeafSliderHandleBrush",
            "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed"),

        new("--overlay-color", "LeafOverlayBrush", "ToolTipBackground"),
        new("--overlay-text-color", "LeafOverlayTextBrush", "ToolTipForeground"),
    ];
}
