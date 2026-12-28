# Todo

- [ ] **If the music starts stopping by itself:** look at the keep-alive timer (`KeepAliveAsync` in `Core/Playback/YoutubePlayerService.cs`). It presses a button in any YouTube pop-up, not only "are you still listening?". Limit it to when the music stopped and the user did not pause it. The slider stays.
