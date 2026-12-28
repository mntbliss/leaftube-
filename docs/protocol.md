# ⁕ how to use leaf:// links ⁕

<sub>✧ open songs and pages in leaftube from anywhere (´• ω •`)ﾉ ✧</sub>

A `leaf://` link opens leaftube the same way an `https://` link opens your browser. You can put one in a chat, on your site, on a desktop shortcut or in a script.

`leaf:///dQw4w9WgXcQ:43` opens that song at 0:43.

---

## ✦ before you start

- Start leaftube once. It registers the links by itself, only for your Windows user.
- If you have several copies of leaftube, the one you started last opens the links.
- leaftube can be closed, hidden in the tray or open. A closed app starts first, then plays.
- Everyone who opens your link needs leaftube too.

---

## ✦ what it can open

| What | Link | What happens |
|------|------|--------------|
| song or video | `leaf:///dQw4w9WgXcQ` | plays it |
| the same, longer | `leaf:///track/dQw4w9WgXcQ` | plays it |
| the same, like on youtube | `leaf:///watch?v=dQw4w9WgXcQ` | plays it |
| song at a time | `leaf:///dQw4w9WgXcQ:43` | plays it from second 43 |
| the same with `t` or `start` | `leaf:///watch?v=dQw4w9WgXcQ&t=43` | plays it from second 43 |
| song in a playlist | `leaf:///watch?v=VIDEO_ID&list=PLAYLIST_ID` | plays it and goes on with the playlist |
| song in an album | `leaf:///watch?v=VIDEO_ID&album=MPRE...` | plays it and goes on with the album |
| playlist page | `leaf:///playlist/PLAYLIST_ID` | opens the page, plays nothing |
| the same, like on youtube | `leaf:///playlist?list=PLAYLIST_ID` | opens the page, plays nothing |
| album page | `leaf:///browse?browseId=MPRE...` | opens the page, plays nothing |
| channel or artist page | `leaf:///browse?browseId=UC...` | opens the page, plays nothing |
| join a friend | `leaf:///watch?v=VIDEO_ID&at=1767225600` | plays it where your friend is now |

Write **three** slashes. With two, Windows can change the big letters of an id to small ones, and then the song is not found.

### where do i get the id?

| Address on music.youtube.com | Id |
|------------------------------|----|
| `/watch?v=dQw4w9WgXcQ` | `dQw4w9WgXcQ` |
| `/playlist?list=PL...` | `PL...` |
| `/browse/MPRE...` | `MPRE...` |
| `/channel/UC...` | `UC...` |

You can also copy a link from the app: press the id at the top of the window and pick the leaf link. It works for playlists and for the song that is playing.

---

## ✦ all parts of a song link

`leaf:///watch?v=VIDEO_ID&list=PLAYLIST_ID&at=1767225600:43`

| Part | Meaning |
|------|---------|
| `v` | the song. needed |
| `list` | the playlist to go on with. it must be public or unlisted |
| `album` | the album to go on with. used instead of `list` when both are there |
| `t`, `start` | seconds from the start |
| `:43` at the end | also seconds from the start. wins over `t` and `start` |
| `at` | when the song started, in [unix seconds](https://www.unixtimestamp.com). wins over all the seconds |

If the playlist is private, deleted, or does not have the song in its first parts, only the song plays.

---

## ✦ listening with a friend (discord)

The **watch** and **listen** buttons on your discord profile use `at`. When a friend presses the button, leaftube counts how long your song has been playing and starts there.

- pause or skip after that, and your friend does not follow. they can press the button again
- you paused before they pressed it? then they start at the second you paused at
- shuffle is not shared, your friend gets the normal order
- the clocks of both computers should be right. a clock that is 5 seconds off means 5 seconds apart
- your own buttons are not visible to you on discord, only to others

---

## ✦ what it can not open

| Not possible | Use instead |
|--------------|-------------|
| `leaf:///https://music.youtube.com/...` or any other full address | only the part after `music.youtube.com/`, see the table above |
| home, explore, library, settings | open them in the app |
| search, like `leaf:///search?q=cats` | link the song or playlist itself |
| private playlists of other people | make the playlist public or unlisted |
| play, pause, next, volume | media keys on the keyboard work |
| like, save, add to a playlist, log in, change settings | on purpose: a link from a stranger must not change your account |
| run a program or open a file | on purpose too |

A link leaftube does not understand does nothing. Only ids with letters, digits, `-` and `_` are accepted, and every unknown part is dropped.

---

## ✦ examples

**try it:** press <kbd>Win</kbd> + <kbd>R</kbd>, paste the link, press enter.

**PowerShell**

```powershell
Start-Process "leaf:///dQw4w9WgXcQ:43"
```

**cmd or a .bat file** (keep the empty quotes)

```bat
start "" "leaf:///watch?v=dQw4w9WgXcQ&t=43"
```

**your site**

```html
<a href="leaf:///dQw4w9WgXcQ:43">listen in leaftube</a>
```

The browser asks before it opens leaftube, that is normal.

**desktop shortcut:** right click the desktop → new → shortcut → paste the link.

**python: a link that joins you now**

```python
import time

position = 75  # where your song is now, in seconds
print(f"leaf:///watch?v=dQw4w9WgXcQ&at={int(time.time()) - position}")
```

Many chats do not make `leaf://` text clickable. Your friend can copy it and use <kbd>Win</kbd> + <kbd>R</kbd>.

---

## ✦ it does not work (╥﹏╥)

- **nothing opens:** start leaftube once, then try again
- **an old copy opens:** close it, start the copy you want, then try again
- **the app opens but nothing plays:** check the id, and that the video is not private or blocked in your country
- **the playlist does not go on:** open it in a private browser window. if you can not see it there, your friend can not either

<sub>♡ want to change how leaftube looks or sounds? → <a href="plugins.md">how to create a plugin</a> ♡</sub>
