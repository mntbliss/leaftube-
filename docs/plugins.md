# ⁕ how to create a plugin ⁕

<sub>✧ make leaftube look, move and sound like you want ٩(◕‿◕｡)۶ ✧</sub>

A plugin is a folder with a small `plugin.json` and one or two text files. No building, no installing, notepad is enough.

| I want to change | Make a | Needs code? |
|------------------|--------|-------------|
| colors, see-through window, round corners | [theme](#-themes) | no |
| how covers move under the mouse | [hover motion](#-hover-motions) | no |
| sounds, song speed, things that happen on a click or a new song | [script](#-scripts) | a little javascript |
| new buttons, pages or windows | [part of the app](#-new-buttons-pages-and-windows) | C# |

Fonts, home picture, greeting, slider handles, discord buttons and what home shows need no plugin. They are in **settings**.

---

## ✦ where plugins live

Press <kbd>Win</kbd> + <kbd>R</kbd>, paste this and press enter:

```
%LOCALAPPDATA%\leaftube\plugins
```

If the folder is not there, make it. Every plugin gets its own folder inside:

```
plugins
├─ my-theme
│  ├─ plugin.json
│  └─ theme.css
└─ click-sound
   ├─ plugin.json
   └─ click.js
```

leaftube finds new folders when it starts, so exit it from the tray and open it again. To remove a plugin, delete its folder.

### plugin.json

| Name | Meaning |
|------|---------|
| `id` | needed, and different for every plugin. small letters and `-` |
| `name` | what you see in settings |
| `kind` | `theme`, `motion` or `script`. `script` if left out |
| `enabledByDefault` | scripts only: `true` or `false`, on or off when the app starts |
| `theme`, `base` | themes only: the css file, and `light` or `dark` |
| `script` | scripts only: the javascript file |

---

## 🌸 themes

**The quick way:** in settings → look, pick the theme that is closest to your idea and press **+**. leaftube makes a copy and opens its folder. Change `theme.css`, save, and the app changes right away, no restart.

To rename it, change `name` in `plugin.json` and restart the app.

### example: clean and almost see-through

Only 20% of the window color is left, the rest is your blurred wallpaper.

`plugins\clear\plugin.json`

```json
{
  "id": "clear",
  "name": "clear",
  "kind": "theme",
  "base": "dark",
  "theme": "theme.css"
}
```

`plugins\clear\theme.css`

```css
:root {
  /* how much of the window color is left over the blur */
  --window-opacity: 20%;

  --background-color: #101114;
  --surface-color: #1B1D22;
  --hover-color: #FFFFFF1F;
  --placeholder-color: #FFFFFF14;
  --borders-color: #FFFFFF14;

  --text-color: #FFFFFF;
  --muted-text-color: #FFFFFFB8;
  --accent-color: #FFFFFF;
  --primary-color: #8E95A3;

  --buttons-color: #FFFFFFD9;
  --buttons-inactive-color: #FFFFFF73;

  --progress-bar-active-color: #FFFFFF;
  --progress-bar-inactive-color: #FFFFFF33;
  --slider-inner-color: #FFFFFF;
  --slider-outer-color: #FFFFFF33;
  --slider-handle-color: #FFFFFF;

  --video-corner-radius: 12px;
}
```

Restart the app, pick **clear** in settings → look, and turn on **acrylic** there. Without acrylic there is no blur, so `--window-opacity` does nothing.

- text hard to read? go up to `35%`, or use a calmer wallpaper
- want it light? use `"base": "light"`, a light background and dark text
- keep `--background-color` and `--surface-color` solid (`#RRGGBB`). dropdowns and the video use them, and `--window-opacity` already makes the window see-through
- windows turns the blur off when **transparency effects** are off in windows settings, or in battery saver

### all theme names

Every line is optional. A missing one comes from the `base` theme.

| Name | Colors |
|------|--------|
| `--background-color` | window |
| `--surface-color` | side bar, player bar, open dropdowns |
| `--hover-color` | hovered items, buttons and dropdowns in settings |
| `--placeholder-color` | covers that are still loading, hovered buttons in settings |
| `--borders-color` | borders |
| `--text-color`, `--muted-text-color` | text, less important text |
| `--accent-color`, `--primary-color` | highlights, switches, scroll handles, active buttons (liked, in a playlist, open page) |
| `--buttons-color` | icons |
| `--buttons-inactive-color` | like, playlist and repeat when off |
| `--buttons-inactive-grayscale` | how gray that "off" color gets, `0%` to `100%`. `50%` if left out |
| `--progress-bar-active-color`, `--progress-bar-inactive-color` | played part of the song, the rest |
| `--slider-inner-color`, `--slider-outer-color`, `--slider-handle-color` | volume and settings sliders: filled part, the rest, handle (also the song handle) |
| `--overlay-color`, `--overlay-text-color` | labels on covers, tooltips |
| `--drag-preview-color` | song being dragged |
| `--theme-switch-color` | circle shown while the theme changes |
| `--video-corner-radius` | round corners of the big cover and video, such as `28px` |
| `--window-opacity` | window color over the blur, `0%` to `100%`. only with acrylic |

Colors are `#RRGGBB`, or `#RRGGBBAA` to make them see-through. The last two letters are the strength: `33` is 20%, `80` is 50%, `CC` is 80%.

It looks like css, but only these names work. Rules like `button { ... }`, `rgb()`, `var()` and pictures are ignored.

---

## 🌸 hover motions

How a cover moves when the mouse is over it. leaftube comes with `scale`, `arc`, `jump`, `droplet`, `puzzle` and `heartbeat`.

### example: wiggle

`plugins\wiggle\plugin.json`

```json
{
  "id": "wiggle",
  "name": "wiggle",
  "kind": "motion"
}
```

`plugins\wiggle\hover.json`

```json
{
  "scale": 1.04,
  "durationMs": 700,
  "steps": [
    { "at": 0.2, "rotation": -4 },
    { "at": 0.45, "rotation": 4 },
    { "at": 0.7, "rotation": -2 }
  ]
}
```

Restart the app and pick **wiggle** in settings → look.

| Name | Meaning |
|------|---------|
| `scale`, `rotation`, `lift` | how the cover ends: size (`1` is normal), degrees, pixels up |
| `durationMs` | how long it takes, `240` to `1600` |
| `easing` | `smooth` or `arc` |
| `pivot` | the point that stays still: `center` or `bottom` |
| `steps` | poses on the way. leave it out for one simple move |

In a step, `at` is the moment from `0` to `1`, `x` and `y` move the cover in pixels (`"y": -14` is up), and `scaleX`, `scaleY` stretch it.

---

## 🌸 scripts

leaftube has a hidden YouTube Music page that plays the music. Your script runs **in that page**, and leaftube tells it what happens in the app.

> [!CAUTION]
> A script can do everything you can do on YouTube Music while you are logged in. Only add scripts you trust, and read them first.

### what the app tells you

| Event | When | What is in `payload` |
|-------|------|----------------------|
| `click` | a button, switch, dropdown, cover or song is pressed | `control`: `button`, `switch` or `dropdown`<br />`name`: which one, such as `PlayPauseButton`. often empty |
| `now-playing` | something about the song changed, and every few seconds | `VideoId`, `Title`, `Channel`, `PositionSeconds`, `DurationSeconds`, `IsPaused`, `IsVideo`, `VolumeLevel`, `IsLiked` ... |
| `page-open` | another page opens | `section`: `home`, `explore`, `library`, `search`, `profile` or `detail`<br />`url` |
| `theme` | the theme changes | `theme`: its id |

Every script starts the same way. Put your own `id` in the second line, or you hear every event once for each script you have:

```js
window.addEventListener('leaf-native', ({ detail }) => {
  if (detail.plugin !== 'my-plugin') return
  console.log(detail.event, detail.payload)
})
```

### example: sound on click

`plugins\click-sound\plugin.json`

```json
{
  "id": "click-sound",
  "name": "click sound",
  "enabledByDefault": true,
  "script": "click.js"
}
```

`plugins\click-sound\click.js`

```js
// A short soft "pop". Change the numbers to get your own sound.
const VOLUME = 0.08
const START_HZ = 880
const END_HZ = 440
const SECONDS = 0.09

const audio = new AudioContext()

function pop() {
  const now = audio.currentTime
  const tone = audio.createOscillator()
  const volume = audio.createGain()
  tone.type = 'sine' // or 'triangle', 'square', 'sawtooth'
  tone.frequency.setValueAtTime(START_HZ, now)
  tone.frequency.exponentialRampToValueAtTime(END_HZ, now + SECONDS)
  volume.gain.setValueAtTime(VOLUME, now)
  volume.gain.exponentialRampToValueAtTime(0.0001, now + SECONDS)
  tone.connect(volume).connect(audio.destination)
  tone.start(now)
  tone.stop(now + SECONDS)
}

window.addEventListener('leaf-native', ({ detail }) => {
  if (detail.plugin !== 'click-sound' || detail.event !== 'click') return
  pop()
})
```

Restart the app and press something ✧

- **only some buttons:** add `if (detail.payload.control !== 'switch') return` before `pop()`
- **another sound for play:** check `detail.payload.name === 'PlayPauseButton'`
- the volume slider of leaftube does not change this sound, `VOLUME` does

### use your own sound file

A script can not open files from your computer, so the sound goes into the script as text. Keep it short, under 100 KB. This PowerShell line copies a sound as text:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\sounds\meow.mp3")) | Set-Clipboard
```

Then use this in `click.js` instead of the `pop` function and the numbers:

```js
const SOUND = 'paste the text here'
const VOLUME = 0.3

const audio = new AudioContext()
const bytes = Uint8Array.from(atob(SOUND), (letter) => letter.charCodeAt(0))
const loading = audio.decodeAudioData(bytes.buffer)

async function pop() {
  const sound = audio.createBufferSource()
  const volume = audio.createGain()
  sound.buffer = await loading
  volume.gain.value = VOLUME
  sound.connect(volume).connect(audio.destination)
  sound.start()
}
```

### example: nightcore mode

Plays every song faster and higher. `plugin.json` is like the one above, with its own `id` and file name.

```js
const SPEED = 1.2

window.addEventListener('leaf-native', ({ detail }) => {
  if (detail.plugin !== 'nightcore' || detail.event !== 'now-playing') return
  for (const media of document.querySelectorAll('video')) {
    media.preservesPitch = false
    if (media.playbackRate !== SPEED) media.playbackRate = SPEED
  }
})
```

The time in leaftube can jump a little, because it counts with normal speed. Friends who join you from discord will not be at the same second.

### example: do something on every new song

```js
let lastId = ''

window.addEventListener('leaf-native', ({ detail }) => {
  if (detail.plugin !== 'new-song' || detail.event !== 'now-playing') return
  const { VideoId, Title, Channel } = detail.payload
  if (!VideoId || VideoId === lastId) return
  lastId = VideoId
  console.log(`now: ${Title} by ${Channel}`)
})
```

`now-playing` comes many times for one song, so always compare `VideoId`.

### good to know

- your script runs once each time the hidden page loads. after a change, restart the app
- the switch in settings → plugins works until you close the app. to keep a script off, set `enabledByDefault` to `false`
- when a script is off, it gets no events
- do not add `<audio>` or `<video>` to the page, leaftube would think it is the song. use `AudioContext` like above
- clicks inside small menus and popups are not sent
- two scripts can use the same names, each one runs on its own
- to try a script faster, open music.youtube.com in your browser, press <kbd>F12</kbd>, paste the script into **console**, click once on the page, then send it an event by hand:

```js
window.dispatchEvent(new CustomEvent('leaf-native', {
  detail: { plugin: 'click-sound', event: 'click', payload: { control: 'button', name: '' } },
}))
```

### what a script can not do

- add buttons, pages or text to leaftube. the app is a native window, not a web page
- change how leaftube looks. use a theme
- control the app itself, such as opening a page or changing settings
- read or write files on your computer

---

## 🌸 new buttons, pages and windows

These need a change in the app itself, in C#. The taskbar player is made this way and is a good example: [`Plugins/TaskbarPlayer`](../Plugins/TaskbarPlayer).

1. [Get the code and run it](fork.md#-get-it-running)
2. Make a class that implements [`ILeafPlugin`](../Plugins/ILeafPlugin.cs). `OnNativeEventAsync` gets the same events as scripts
3. Add it to the list in `pluginHost.LoadAsync(...)` in [`MainWindow.xaml.cs`](../MainWindow.xaml.cs)
4. Build it, and open a pull request if others would like it too

---

## ✦ it does not work (╥﹏╥)

- **it is not in the list:** restart from the tray. check that `plugin.json` is directly in your folder, has an `id`, and that no comma is missing or left over
- **the theme did not change:** you may be editing another copy. the right one is in `%LOCALAPPDATA%\leaftube\plugins`
- **one color did not change:** check the `--name` letter by letter, and the `;` at the end
- **the window is not see-through:** turn on acrylic in settings → look
- **no sound:** make sure the `id` in `plugin.json` and in the script are the same

### share it

Zip the folder and send it. Others unpack it into their `plugins` folder and restart.

<sub>♡ want to open songs from outside the app? → <a href="protocol.md">how to use leaf:// links</a> ♡</sub>
