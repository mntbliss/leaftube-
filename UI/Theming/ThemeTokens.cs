namespace leaftube.UI.Theming;

// One line of a theme.css: its name, the app brush it colors, and the WinUI brushes that follow it.
internal sealed record ThemeToken(string CssName, string BrushKey, params string[] FollowingBrushKeys);

internal static class ThemeTokens
{
    public const string InactiveGrayscale = "--buttons-inactive-grayscale";
    // How strong the background color is over the blur. Only with acrylic.
    public const string WindowOpacity = "--window-opacity";
    public const string VideoCornerRadius = "--video-corner-radius";

    public static readonly ThemeToken[] Colors =
    [
        new("--background-color", "LeafBackgroundBrush"),
        new("--surface-color", "LeafSurfaceBrush",
            "ButtonBackgroundPressed", "ComboBoxBackgroundPressed", "ComboBoxDropDownBackground",
            "MenuFlyoutPresenterBackground"),
        new("--hover-color", "LeafSurfaceHoverBrush",
            "ButtonBackground", "ComboBoxBackground", "ComboBoxBackgroundFocused",
            "ComboBoxBackgroundUnfocused", "ComboBoxItemBackgroundPointerOver", "ComboBoxItemBackgroundSelected",
            "ComboBoxItemBackgroundSelectedUnfocused", "ComboBoxItemBackgroundSelectedPointerOver", "MenuFlyoutItemBackgroundPointerOver",
            "ToggleMenuFlyoutItemBackgroundPointerOver", "ToggleSwitchFillOff", "TextControlButtonBackgroundPointerOver",
            "MenuFlyoutSubItemBackgroundPointerOver", "MenuFlyoutSubItemBackgroundSubMenuOpened"),
        new("--placeholder-color", "LeafDeepBrush",
            "AccentFillColorTertiaryBrush", "ToggleSwitchFillOnPressed", "ToggleSwitchStrokeOnPressed",
            "ButtonBackgroundPointerOver", "ComboBoxBackgroundPointerOver", "ComboBoxItemBackgroundPressed",
            "ComboBoxItemBackgroundSelectedPressed", "MenuFlyoutItemBackgroundPressed", "ToggleMenuFlyoutItemBackgroundPressed",
            "ToggleSwitchFillOffPointerOver", "ToggleSwitchFillOffPressed", "TextControlButtonBackgroundPressed",
            "MenuFlyoutSubItemBackgroundPressed"),
        new("--borders-color", "LeafBorderBrush",
            "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed",
            "ComboBoxBorderBrush", "ComboBoxBorderBrushPointerOver", "ComboBoxBorderBrushPressed",
            "ComboBoxDropDownBorderBrush", "MenuFlyoutPresenterBorderBrush"),
        new("--drag-preview-color", "LeafCreamBrush"),
        new("--theme-switch-color", "LeafThemeBlendBrush"),

        new("--text-color", "LeafTextBrush",
            "TextFillColorPrimaryBrush", "TextControlHeaderForeground", "SliderHeaderForeground",
            "ToggleSwitchHeaderForeground", "ToggleSwitchContentForeground",
            "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed",
            "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
            "ComboBoxForeground", "ComboBoxForegroundPointerOver", "ComboBoxForegroundPressed",
            "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed", "ComboBoxHeaderForeground",
            "ComboBoxDropDownForeground", "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver",
            "ComboBoxItemForegroundPressed", "ComboBoxItemForegroundSelected", "ComboBoxItemForegroundSelectedUnfocused",
            "ComboBoxItemForegroundSelectedPointerOver", "ComboBoxItemForegroundSelectedPressed", "MenuFlyoutItemForeground",
            "MenuFlyoutItemForegroundPointerOver", "MenuFlyoutItemForegroundPressed", "ToggleMenuFlyoutItemForeground",
            "ToggleMenuFlyoutItemForegroundPointerOver", "ToggleMenuFlyoutItemForegroundPressed",
            "MenuFlyoutSubItemForeground", "MenuFlyoutSubItemForegroundPointerOver",
            "MenuFlyoutSubItemForegroundPressed", "MenuFlyoutSubItemForegroundSubMenuOpened"),
        new("--muted-text-color", "LeafMutedTextBrush",
            "TextFillColorSecondaryBrush", "TextControlPlaceholderForeground",
            "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused",
            "ComboBoxDropDownGlyphForeground", "ComboBoxDropDownGlyphForegroundFocused", "ComboBoxDropDownGlyphForegroundFocusedPressed",
            "ToggleSwitchStrokeOff", "ToggleSwitchStrokeOffPointerOver", "ToggleSwitchStrokeOffPressed",
            "ToggleSwitchKnobFillOff", "ToggleSwitchKnobFillOffPointerOver", "ToggleSwitchKnobFillOffPressed",
            "TextControlButtonForeground", "TextControlButtonForegroundPointerOver", "TextControlButtonForegroundPressed",
            "MenuFlyoutSubItemChevron", "MenuFlyoutSubItemChevronPointerOver",
            "MenuFlyoutSubItemChevronPressed", "MenuFlyoutSubItemChevronSubMenuOpened"),
        new("--accent-color", "LeafAccentBrush",
            "AccentFillColorSecondaryBrush", "ToggleSwitchFillOnPointerOver", "ToggleSwitchStrokeOnPointerOver", "ToolTipBorderBrush",
            "ScrollBarThumbFill", "ScrollBarThumbFillPointerOver", "ScrollBarThumbFillPressed",
            "ScrollBarThumbBackground", "ScrollBarPanningThumbBackground", "ScrollBarButtonArrowForeground",
            "ScrollBarButtonArrowForegroundPointerOver", "ScrollBarButtonArrowForegroundPressed"),
        new("--primary-color", "LeafPrimaryBrush",
            "AccentFillColorDefaultBrush", "SystemAccentColorBrush", "ToggleSwitchFillOn", "ToggleSwitchStrokeOn",
            "ComboBoxItemPillFillBrush", "TextControlSelectionHighlightColor"),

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

        new("--overlay-color", "LeafOverlayBrush", "ToolTipBackgroundBrush"),
        new("--overlay-text-color", "LeafOverlayTextBrush",
            "ToolTipForegroundBrush", "ToggleSwitchKnobFillOn", "ToggleSwitchKnobFillOnPointerOver", "ToggleSwitchKnobFillOnPressed"),
    ];
}
