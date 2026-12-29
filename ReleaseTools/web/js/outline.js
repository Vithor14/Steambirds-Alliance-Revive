/* map outlines from a video: the ring on the radar, the stretch, and the pieces that came out */
const OL = { id: '', info: null, job: null, circle: null, from: '', to: '', error: '', loading: false };

async function loadOutline(id) {
  if (OL.loading) return;
  OL.loading = true;
  if (OL.id !== id) Object.assign(OL, { id, info: null, job: null, circle: null, from: '', to: '', error: '' });
  try {
    const info = await Host.call('outlineInfo', { id });
    if (OL.id !== id) return;
    OL.info = info;
    OL.job = info.job;
    OL.circle = OL.circle || (info.circle ? { x: info.circle.x, y: info.circle.y, r: info.circle.r } : null);
    OL.error = info.problem;
  } catch (e) { OL.error = e.message; }
  finally { OL.loading = false; }
  if (R.page === 'outline' && OL.id === id) render(true);
}

/* "12:34", "1:02:03" or seconds; "" is null */
const seconds = text => {
  const parts = String(text).trim().split(':').map(p => Number(p.replace(',', '.')));
  return String(text).trim() === '' || parts.some(p => !Number.isFinite(p) || p < 0) ? null : parts.reduce((s, p) => s * 60 + p, 0);
};

/* the videos whose file is here, with the places their readings name: what an outline can be made from */
const outlineVideos = place => (VD.data?.videos || []).filter(v => v.st !== 'fora' && hasFile(v) && (!place || vplaces(v).includes(place)));

function outlinePick(place) {
  if (!VD.data) return `<div class="empty">${ic('load', 'spin')}<p>${t('Reading…')}</p></div>`;
  const named = outlineVideos(place), all = named.length ? named : outlineVideos('');
  const list = [...all].sort((a, b) => (vplaces(b).some(p => p.startsWith('d:')) ? 1 : 0) - (vplaces(a).some(p => p.startsWith('d:')) ? 1 : 0) || b.duration - a.duration);
  return `<div class="olpick"><p class="muted">${t('The outline is read from the radar of a video you have as a file: a recording of yours, or a copy you downloaded and attached in Videos.')}</p>` +
    (place && !named.length && all.length ? `<p class="note">${ic('info', 's')}<span>${t('No file is known to show {0}: these are all your files.', esc(VD.places[place]?.name || place))}</span></p>` : '') +
    (list.length ? list.map(v => `<button class="olv" data-go="outline/${esc(v.id)}">${thumb(v, 96)}<span><b>${esc(vname(v))}</b><span class="muted">${esc(v.channel)} · ${vdur(v)}</span></span><span class="chips tight">${vplaces(v).slice(0, 4).map(p => zn(p)).join('')}</span></button>`).join('')
      : `<div class="empty">${ic('film')}<p>${t('No video with a file yet. Add a recording of yours (or attach the file of a YouTube video) in Videos.')}</p><button class="btn" data-go="videos">${ic('film', 's')}${t('Videos')}</button></div>`) + '</div>';
}

function outlineSide() {
  const i = OL.info, j = OL.job || {}, running = j.running, busy = j.busy && j.busy !== OL.id;
  const part = running && j.total ? Math.min(100, j.done / j.total * 100) : 0;
  const pieces = (j.pieces || []).map(p => `<article class="olp"><img src="${p.picture || ''}" alt="${t('Outline {0}', p.n)}"><div><b>${p.place ? esc(p.place) : t('Outline {0}', p.n)}</b><span class="muted num">${t('{0} × {1} units', nf(p.width * 3 / 8), nf(p.height * 3 / 8))} · ${t('from {0} to {1}', dur(p.from), dur(p.to))}</span><span class="chips tight"><button class="btn sm ghost" data-act="olPath" data-x="${p.n}">${ic('copy', 's')}${t('Copy the path')}</button></span></div></article>`).join('');
  return `<section><h3>${t('The radar')}</h3><p class="muted">${t('Drag the ring onto the radar of the game, top right. The corner handle and the arrow keys (with Shift for the size) set it exactly.')}</p><canvas class="olzoom" width="240" height="240" aria-label="${t('The radar, enlarged')}"></canvas><button class="btn sm ghost" data-act="olUsual">${ic('re', 's')}${t('Usual place')}</button></section>` +
    `<section><h3>${t('Stretch')}</h3><p class="muted">${t('The whole video, unless you give times. Each dungeon comes out as a piece of its own.')}</p><div class="oltimes">` +
    ['from', 'to'].map(k => `<label class="field"><span>${k === 'from' ? t('From') : t('To')}</span><input data-in="olTime" data-k="${k}" value="${esc(OL[k])}" placeholder="${k === 'from' ? '0:00' : dur(i.seconds)}" inputmode="numeric"><button class="btn icon sm ghost" data-act="olNow" data-x="${k}" title="${t('The second shown')}" aria-label="${t('The second shown')}">${ic('play', 's')}</button></label>`).join('') +
    `</div></section><section>` +
    (running ? `<div class="olbar"><i style="width:${part}%"></i></div><p class="muted num">${t('Reading the radar: {0} of {1}', dur(j.done), dur(j.total))}</p><button class="btn" data-act="olCancel">${ic('stop', 's')}${t('Cancel')}</button>`
      : `<button class="btn pri" data-act="olBuild" ${busy || !OL.circle ? 'disabled' : ''}>${ic('map')}${j.pieces?.length ? t('Make it again') : t('Make the outline')}</button>${busy ? `<p class="muted">${t('Another video is being read for an outline.')}</p>` : ''}`) +
    (j.error ? `<p class="note">${ic('warn', 's')}<span>${esc(j.error)}</span></p>` : '') + '</section>' +
    (pieces ? `<section><h3>${t('Outlines')}</h3><div class="olpieces">${pieces}</div><button class="btn sm" data-act="olFolder">${ic('folder', 's')}${t('Open the folder')}</button><p class="note">${ic('info', 's')}<span>${t('To trace over it: in the launcher, open the map editor, View > Tracing image, and choose the picture. Its scale comes with it.')}</span></p></section>` : '');
}

/* where the picture is inside the video element (object-fit: contain), and its pixels per pixel of the video */
function pictureBox(video) {
  const scale = Math.min(video.clientWidth / video.videoWidth, video.clientHeight / video.videoHeight);
  return { scale, x: video.offsetLeft + (video.clientWidth - video.videoWidth * scale) / 2, y: video.offsetTop + (video.clientHeight - video.videoHeight * scale) / 2 };
}

/* the ring over the video, where the circle is in the picture's pixels */
function placeRing() {
  const video = $('#olvideo'), ring = $('#olring');
  if (!video || !ring || !OL.circle || !video.videoWidth) return;
  const b = pictureBox(video), c = OL.circle;
  Object.assign(ring.style, { left: (b.x + (c.x - c.r) * b.scale) + 'px', top: (b.y + (c.y - c.r) * b.scale) + 'px', width: 2 * c.r * b.scale + 'px', height: 2 * c.r * b.scale + 'px' });
  zoomRing();
}

function zoomRing() {
  const video = $('#olvideo'), canvas = $('.olzoom');
  if (!video || !canvas || !OL.circle || video.readyState < 2) return;
  const c = OL.circle, g = canvas.getContext('2d');
  g.imageSmoothingEnabled = false;
  g.clearRect(0, 0, 240, 240);
  g.drawImage(video, c.x - c.r * 1.1, c.y - c.r * 1.1, c.r * 2.2, c.r * 2.2, 0, 0, 240, 240);
  g.strokeStyle = 'rgba(255,122,38,.9)';
  g.lineWidth = 2;
  g.beginPath();
  g.arc(120, 120, 120 / 1.1, 0, 7);
  g.stroke();
}

function mountOutline() {
  const video = $('#olvideo'), ring = $('#olring');
  if (!video || video.dataset.on) return placeRing();
  video.dataset.on = '1';
  video.addEventListener('loadedmetadata', () => { const at = OL.at ?? Math.min(video.duration * .5, video.duration - 1); video.currentTime = Math.max(0, at); placeRing(); });
  video.addEventListener('loadeddata', placeRing);
  video.addEventListener('seeked', () => { OL.at = video.currentTime; zoomRing(); });
  video.addEventListener('timeupdate', () => { OL.at = video.currentTime; zoomRing(); });
  video.addEventListener('error', () => { OL.error = t('This file does not play here.'); render(true); });
  new ResizeObserver(placeRing).observe(video);
  let drag = null;
  ring.addEventListener('pointerdown', e => {
    drag = { x: e.clientX, y: e.clientY, c: { ...OL.circle }, size: e.target.classList.contains('grip'), scale: 1 / pictureBox(video).scale };
    ring.setPointerCapture(e.pointerId);
    e.preventDefault();
    ring.focus();
  });
  ring.addEventListener('pointermove', e => {
    if (!drag) return;
    const dx = (e.clientX - drag.x) * drag.scale, dy = (e.clientY - drag.y) * drag.scale, c = drag.c;
    OL.circle = drag.size ? { x: c.x, y: c.y, r: Math.max(20, c.r + (dx + dy) / 2) } : { x: c.x + dx, y: c.y + dy, r: c.r };
    placeRing();
  });
  ring.addEventListener('pointerup', () => { drag = null; });
  ring.addEventListener('keydown', e => {
    const step = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[e.key];
    if (!step || !OL.circle) return;
    e.preventDefault();
    e.stopPropagation();
    const c = OL.circle;
    OL.circle = e.shiftKey ? { ...c, r: Math.max(20, c.r + step[0] - step[1]) } : { ...c, x: c.x + step[0], y: c.y + step[1] };
    placeRing();
  });
}

page('outline', {
  name: 'Map outline',
  nav: 'zones',
  title: () => `<h1>${t('Map outline')}</h1><p class="sub">${R.arg && OL.info?.id === R.arg ? esc(OL.info.title) : t('Read from the radar of a video, to trace over in the map editor')}</p>`,
  actions: () => R.arg ? `<button class="btn ghost" data-go="outline">${ic('film', 's')}${t('Other video')}</button>` : '',
  html() {
    if (!R.arg) return `<div class="page outline">${outlinePick(R.q.place || '')}</div>`;
    const i = OL.info;
    if (OL.id !== R.arg || !i) return `<div class="page outline"><div class="empty">${ic(OL.error ? 'warn' : 'load', OL.error ? '' : 'spin')}<p>${esc(OL.error) || t('Reading…')}</p></div></div>`;
    if (!i.url || !i.width) return `<div class="page outline"><div class="empty">${ic('film')}<p>${esc(OL.error) || t('The video file is no longer there.')}</p></div></div>`;
    return `<div class="page outline"><div class="olgrid"><div class="olstage" data-keep="os"><video id="olvideo" src="${esc(i.url)}" controls preload="auto" muted></video><div id="olring" tabindex="0" role="slider" aria-label="${t('The ring on the radar')}" aria-valuetext="${t('The ring on the radar')}"><i class="grip"></i></div></div><aside class="olside" data-keep="oa" id="olside">${outlineSide()}</aside></div></div>`;
  },
  patch() {
    if (!R.arg || !$('#olvideo') || !OL.info || OL.id !== R.arg) return false;
    const side = $('#olside'), at = side.scrollTop;
    side.innerHTML = outlineSide();
    side.scrollTop = at;
    zoomRing();
    return true;
  },
  after() {
    loadVideos();
    if (R.arg && OL.id !== R.arg) loadOutline(R.arg);
    mountOutline();
  },
  refresh() { if (!R.arg) render(true); },
});

ACT.olUsual = () => {
  const i = OL.info;
  OL.circle = { x: i.width - 100 * i.height / 1080, y: 99 * i.height / 1080, r: 80 * i.height / 1080 };
  placeRing();
};
ACT.olTime = (value, input) => { OL[input.dataset.k] = value; };
ACT.olNow = k => {
  const video = $('#olvideo');
  OL[k] = dur(Math.floor(video?.currentTime || 0));
  render(true);
};
ACT.olBuild = async () => {
  const from = seconds(OL.from) ?? 0, to = seconds(OL.to) ?? OL.info.seconds;
  if (to <= from) return toast(t('The end must come after the start.'));
  try {
    OL.job = await Host.call('outlineBuild', { id: OL.id, cx: OL.circle.x, cy: OL.circle.y, r: OL.circle.r, from, to });
  } catch (e) { toast(esc(e.message)); return; }
  render(true);
};
ACT.olCancel = async () => { OL.job = await Host.call('outlineCancel', { id: OL.id }); render(true); };
ACT.olFolder = () => Host.call('outlineOpen', { id: OL.id }).catch(e => toast(esc(e.message)));
ACT.olPath = async n => copy(await Host.call('outlinePath', { id: OL.id, n: +n }), t('The path is copied.'));

Host.on('outline', job => {
  if (job.id !== OL.id) return;
  const was = OL.job?.running;
  OL.job = job;
  if (was && !job.running && job.pieces?.length && !job.error) toast(t('The outline is ready.'), () => go('outline/' + job.id), t('See'));
  if (R.page === 'outline' && R.arg === job.id) render(true);
});
