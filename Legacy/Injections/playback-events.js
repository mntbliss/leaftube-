// Tells the app that playback changed, so it does not have to keep asking.
(() => {
  if (window !== window.top || window.__leafPlaybackEvents || !window.chrome || !window.chrome.webview) return;
  window.__leafPlaybackEvents = true;

  const MESSAGE = 'leaf-playback-changed';
  const EVENTS = ['play', 'pause', 'playing', 'waiting', 'seeked', 'ended', 'durationchange', 'loadeddata', 'resize', 'emptied'];
  const BURST_MS = 50;
  // The title and the like button change a little after the song itself.
  const SETTLED_MS = 1000;

  const notify = () => window.chrome.webview.postMessage(MESSAGE);
  let burstTimer = 0;
  let settledTimer = 0;

  const onChange = (event) => {
    if (!(event.target instanceof HTMLMediaElement)) return;
    clearTimeout(burstTimer);
    clearTimeout(settledTimer);
    burstTimer = setTimeout(notify, BURST_MS);
    settledTimer = setTimeout(notify, SETTLED_MS);
  };

  // Media events do not bubble, but they do pass through the window first.
  for (const name of EVENTS) window.addEventListener(name, onChange, true);
})();
