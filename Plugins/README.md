# leaftube plugins

Drop a folder here, or in `%LOCALAPPDATA%\leaftube\plugins`.

Each plugin folder needs `plugin.json`:

```json
{
  "id": "example",
  "name": "example",
  "version": "1.0.0",
  "enabledByDefault": true,
  "script": "inject.js",
  "style": "inject.css"
}
```

`script` and `style` are optional files inside the same folder. Built-in Discord uses the same plugin list in settings.

## Make a theme

1. Copy `usertheme` to `%LOCALAPPDATA%\leaftube\plugins` and rename the folder.
2. In `plugin.json` set your own `id` and `name`, and `base` to `light` or `dark`.
3. Change the colors in `theme.css`, then open settings > look and pick the theme.

Every theme uses the same names, and the built-in themes (`light`, `dark`, `strawberry`, `coffee`, `ocean`, `jungle rain`) are made the same way. A name you leave out comes from the base theme. After changing the active theme's file, pick another theme and come back to see it.

| Name | Colors |
|------|--------|
| `--background-color`, `--surface-color`, `--hover-color` | window, panels, hovered items |
| `--placeholder-color` | covers that are still loading |
| `--borders-color` | borders |
| `--text-color`, `--muted-text-color` | text, less important text |
| `--accent-color`, `--primary-color` | highlights, switches, active buttons (liked, in a playlist, open page) |
| `--buttons-color` | icons |
| `--buttons-inactive-color` | like, playlist and repeat when off |
| `--buttons-inactive-grayscale` | how gray the "off" color gets, `0%` to `100%`. `50%` if left out |
| `--progress-bar-active-color`, `--progress-bar-inactive-color` | played part of the song, the rest |
| `--slider-inner-color`, `--slider-outer-color`, `--slider-handle-color` | volume and settings sliders: filled part, the rest, handle |
| `--overlay-color`, `--overlay-text-color` | labels on covers, tooltips |
| `--drag-preview-color` | song being dragged |
| `--theme-switch-color` | circle shown while the theme changes |
| `--video-corner-radius` | round corners of the big cover and video, such as `28px` |

Colors are `#RRGGBB`, or `#RRGGBBAA` to make them see-through.

## Make a hover motion

The app comes with `scale` and `arc`. To add your own, make a folder in `%LOCALAPPDATA%\leaftube\plugins` with a `plugin.json` that has `"kind": "motion"`, and a `hover.json`:

```json
{
  "lift": 0,
  "scale": 1.04,
  "rotation": 2,
  "durationMs": 640,
  "easing": "smooth"
}
```

`easing` is `smooth` or `arc`.
