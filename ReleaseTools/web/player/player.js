/* The YouTube player, alone in this page: the program's page loads no code from outside. It takes orders from that page
   only (load, probe, seek, play, pause) and tells it what happens. */
const PARENT = 'https://releasetools.example';
const send = m => window.parent.postMessage(m, PARENT);
let player = null, apiReady = false, wanted = null, playing = false, hold = false, ticker = 0, prober = 0;

window.addEventListener('message', e => {
  if (e.origin !== PARENT || e.source !== window.parent) return;
  const m = e.data;
  if (m.type === 'load' || m.type === 'probe') { wanted = m; start(); return; }
  if (!player?.seekTo) return;
  if (m.type === 'seek') {
    player.seekTo(m.t, true);
    // A paused player only shows the new second after playing: it plays and stops at once.
    if (!playing) { hold = true; player.playVideo(); }
  } else if (m.type === 'play') { hold = false; player.playVideo(); }
  else if (m.type === 'pause') player.pauseVideo();
});

function start() {
  if (!apiReady || !wanted) return;
  const m = wanted;
  wanted = null;
  clearInterval(ticker);
  clearInterval(prober);
  player?.destroy();
  playing = hold = false;
  document.getElementById('p').innerHTML = '<div id="y"></div>';
  player = new YT.Player('y', {
    width: '100%', height: '100%', videoId: m.video, host: 'https://www.youtube-nocookie.com',
    playerVars: { playsinline: 1, rel: 0, start: Math.floor(m.start || 0) },
    events: {
      onReady() {
        player.mute();
        if (m.type === 'probe') return measure();
        send({ type: 'ready', duration: player.getDuration() });
        hold = true;
        player.seekTo(m.start || 0, true);
        player.playVideo();
      },
      onError: e => send({ type: 'error', code: e.data }),
      onStateChange(e) {
        if (hold && e.data === 1) { hold = false; player.pauseVideo(); return; }
        const now = e.data === 1;
        if (now !== playing && (e.data === 0 || e.data === 1 || e.data === 2)) { playing = now; send({ type: 'state', playing }); }
        clearInterval(ticker);
        if (playing) ticker = setInterval(() => send({ type: 'time', t: player.getCurrentTime() }), 200);
      },
    },
  });
}

/* how long the video is: the player knows once it starts playing */
function measure() {
  player.playVideo();
  let tries = 0;
  prober = setInterval(() => {
    const d = player.getDuration();
    if (d <= 0 && ++tries < 40) return;
    clearInterval(prober);
    player.stopVideo();
    send({ type: 'duration', seconds: d > 0 ? d : 0 });
  }, 200);
}

window.onYouTubeIframeAPIReady = () => { apiReady = true; start(); };
const api = document.createElement('script');
api.src = 'https://www.youtube.com/iframe_api';
api.onerror = () => send({ type: 'error', code: 'offline' });
document.head.append(api);
send({ type: 'loaded' });
