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

`script` and `style` are optional files inside the same folder. Built-in plugins (`discord`, `TaskbarPlayer`) are part of the app and use the same list in settings > plugins.

## Make a theme

1. In settings > look, pick the theme you want to start from and press **+**. It is copied to `%LOCALAPPDATA%\leaftube\plugins\my-theme`, and the folder opens.
2. Change the colors in `theme.css` and save. The app shows them right away.
3. To rename it, change `name` in `plugin.json` and restart the app. `base` is `light` or `dark`.

You can also do it by hand: `usertheme` is an empty template and is not shown in the app. Copy it to `%LOCALAPPDATA%\leaftube\plugins`, rename the folder, and set your own `id` and `name`.

Every theme uses the same names, and the built-in themes (`light`, `dark`, `strawberry`, `coffee`, `ocean`, `jungle rain`, `black shores`) are made the same way. A name you leave out comes from the base theme.

| Name | Colors |
|------|--------|
| `--background-color`, `--surface-color`, `--hover-color` | window, panels, hovered items |
| `--placeholder-color` | covers that are still loading |
| `--borders-color` | borders |
| `--text-color`, `--muted-text-color` | text, less important text |
| `--accent-color`, `--primary-color` | highlights, switches, scroll handles, active buttons (liked, in a playlist, open page) |
| `--buttons-color` | icons |
| `--buttons-inactive-color` | like, playlist and repeat when off |
| `--buttons-inactive-grayscale` | how gray the "off" color gets, `0%` to `100%`. `50%` if left out |
| `--progress-bar-active-color`, `--progress-bar-inactive-color` | played part of the song, the rest |
| `--slider-inner-color`, `--slider-outer-color`, `--slider-handle-color` | volume and settings sliders: filled part, the rest, handle (also the song handle) |
| `--overlay-color`, `--overlay-text-color` | labels on covers, tooltips |
| `--drag-preview-color` | song being dragged |
| `--theme-switch-color` | circle shown while the theme changes |
| `--video-corner-radius` | round corners of the big cover and video, such as `28px` |

Colors are `#RRGGBB`, or `#RRGGBBAA` to make them see-through.

## Make a hover motion

The app comes with `scale`, `arc`, `jump`, `droplet`, `puzzle` and `heartbeat`. To add your own, make a folder in `%LOCALAPPDATA%\leaftube\plugins` with a `plugin.json` that has `"kind": "motion"`, and a `hover.json`:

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

To play several poses in a row, like `jump` does, add `steps`. `at` is the moment in the animation, from 0 to 1. The card ends at the `lift`, `scale` and `rotation` from above. `pivot` is the point that stays still while it stretches: `center` or `bottom`.

```json
{
  "scale": 1.02,
  "durationMs": 760,
  "pivot": "bottom",
  "steps": [
    { "at": 0.2, "scaleX": 1.05, "scaleY": 0.93 },
    { "at": 0.5, "y": -14, "x": 0, "rotation": 0 }
  ]
}
```
