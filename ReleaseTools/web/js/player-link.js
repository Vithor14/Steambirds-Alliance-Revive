/* the players of the video screens. YouTube's runs in a page of its own (player\player.html), so that this page never
   loads code from outside; a file of yours plays in a <video> here. Both report: ready, state, time, duration, error. */
const PLAYER_ORIGIN = 'https://player.releasetools.example';

function youtubePlayer(box, on) {
  const frame = document.createElement('iframe');
  frame.src = PLAYER_ORIGIN + '/player.html';
  frame.allow = 'autoplay; encrypted-media';
  frame.title = t('Video');
  let loaded = false;
  const waiting = [];
  const send = m => { if (loaded) frame.contentWindow?.postMessage(m, PLAYER_ORIGIN); else waiting.push(m); };
  const hear = e => {
    if (e.origin !== PLAYER_ORIGIN || e.source !== frame.contentWindow) return;
    if (e.data.type === 'loaded') { loaded = true; waiting.splice(0).forEach(send); }
    else on(e.data);
  };
  window.addEventListener('message', hear);
  box.append(frame);
  return {
    el: frame,
    load: (video, start) => send({ type: 'load', video, start }),
    probe: video => send({ type: 'probe', video }),
    seek: s => send({ type: 'seek', t: s }),
    play: () => send({ type: 'play' }),
    pause: () => send({ type: 'pause' }),
    destroy() { window.removeEventListener('message', hear); frame.remove(); },
  };
}

function filePlayer(box, on) {
  const v = document.createElement('video');
  v.muted = true; v.preload = 'auto'; v.playsInline = true;
  v.addEventListener('loadedmetadata', () => on({ type: 'ready', duration: v.duration }));
  v.addEventListener('play', () => on({ type: 'state', playing: true }));
  v.addEventListener('pause', () => on({ type: 'state', playing: false }));
  v.addEventListener('timeupdate', () => { if (!v.paused) on({ type: 'time', t: v.currentTime }); });
  v.addEventListener('error', () => on({ type: 'error', code: 'file' }));
  v.addEventListener('click', () => v.paused ? v.play().catch(() => {}) : v.pause());
  box.append(v);
  return {
    el: v,
    load: (url, start) => { v.src = url; v.currentTime = start || 0; },
    seek: s => { v.currentTime = s; },
    play: () => { v.play().catch(() => {}); },
    pause: () => v.pause(),
    destroy() { v.pause(); v.removeAttribute('src'); v.load(); v.remove(); },
  };
}
