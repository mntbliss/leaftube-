// Keeps the video quality the user picked. A video without it gets the closest lower one.
(() => {
  if (window !== window.top || window.__leafSetQuality) return;

  const AUTO = 'auto';
  // Best first, in the names YouTube uses.
  const RANKED = ['highres', 'hd2880', 'hd2160', 'hd1440', 'hd1080', 'hd720', 'large', 'medium', 'small', 'tiny'];

  let wanted = AUTO;
  let applied = '';

  const playerApi = () => {
    const playerBar = document.querySelector('ytmusic-player-bar');
    return (playerBar && playerBar.playerApi_) || document.getElementById('movie_player');
  };

  const availableLevels = (api) => {
    if (!api || typeof api.getAvailableQualityLevels !== 'function') return [];
    const levels = api.getAvailableQualityLevels() || [];
    return RANKED.filter((level) => levels.includes(level));
  };

  const closestTo = (levels, level) => {
    const rank = RANKED.indexOf(level);
    return levels.find((candidate) => RANKED.indexOf(candidate) >= rank) || levels[levels.length - 1];
  };

  const currentVideoId = (api) => {
    const data = typeof api.getVideoData === 'function' ? api.getVideoData() : null;
    return (data && data.video_id) || '';
  };

  const apply = () => {
    const api = playerApi();
    const levels = availableLevels(api);
    if (!levels.length || typeof api.setPlaybackQualityRange !== 'function') return;
    const level = wanted === AUTO ? AUTO : closestTo(levels, wanted);
    const key = currentVideoId(api) + '|' + level;
    if (key === applied) return;
    applied = key;
    api.setPlaybackQualityRange(level, level);
  };

  window.__leafSetQuality = (level) => {
    wanted = RANKED.includes(level) ? level : AUTO;
    apply();
  };

  window.__leafReadQuality = () => {
    const api = playerApi();
    const levels = availableLevels(api);
    return {
      levels,
      chosen: wanted === AUTO || !levels.length ? AUTO : closestTo(levels, wanted),
      playing: api && typeof api.getPlaybackQuality === 'function' ? api.getPlaybackQuality() || '' : '',
    };
  };

  // The available qualities are known only once a video starts loading.
  for (const name of ['loadeddata', 'playing']) window.addEventListener(name, apply, true);
})();
