/* the video screens: what the program told about videos and units, and how they are drawn (from the prototype's core.js) */
const VD = { data: null, byId: new Map(), places: {}, seen: new Map(), units: null, U: new Map(), unitProblem: '', loading: null, unitsLoading: null, error: '' };

function setVideoData(d) {
  VD.data = d;
  VD.byId = new Map(d.videos.map(v => [v.id, v]));
  VD.places = Object.fromEntries(d.places.map(p => [p.key, p]));
  VD.seen = new Map(Object.entries(d.seen).map(([k, v]) => [k.toLowerCase(), v]));
}

function loadVideos(force) {
  if (VD.loading) return VD.loading;
  if (VD.data && !force) return Promise.resolve();
  VD.loading = (async () => {
    try { setVideoData(await Host.call('videoData')); VD.error = ''; }
    catch (e) { VD.error = e.message; toast(esc(e.message)); }
    VD.loading = null;
    videoRefresh();
  })();
  return VD.loading;
}

function loadUnits(force) {
  if (VD.unitsLoading) return VD.unitsLoading;
  if (VD.units && !force) return Promise.resolve();
  VD.unitsLoading = (async () => {
    try {
      const r = await Host.call('unitData');
      VD.units = r.units;
      VD.unitProblem = r.problem;
      VD.U = new Map(r.units.map(u => [u.id.toLowerCase(), u]));
    } catch (e) { toast(esc(e.message)); }
    VD.unitsLoading = null;
    videoRefresh();
  })();
  return VD.unitsLoading;
}

/* the screen that shows video data draws it again, keeping what is being typed */
function videoRefresh() {
  statusBar(); side();
  const p = PAGES[R.page];
  if (p.refresh) p.refresh();
  else if (['home', 'settings'].includes(R.page)) render(true);
}

let videoTimer = 0;
const videoSoon = () => { clearTimeout(videoTimer); videoTimer = setTimeout(() => loadVideos(true), 350); };

/* units and places */
const unit = id => VD.U.get(String(id).toLowerCase());
const uname = u => u.n || u.id;
const place = k => VD.places[k] || { key: k, name: k || '?', color: '#8a7fa0', kind: '', bg: null };
const bgStyle = k => { const p = place(k); return p.bg ? `background-image:url('${p.bg}')` : `background-color:${p.color}`; };
const zn = (k, extra = '') => `<span class="zn"><i style="${bgStyle(k)}"></i><span class="trunc">${esc(place(k).name)}</span>${extra}</span>`;

/* portraits: the editor's picture of the unit */
const pt = (u, s = 36, n = 0, c = '') => u
  ? `<i class="pt img ${c}" style="--s:${typeof s === 'number' ? s + 'px' : s};--img:url('${u.pic}')" title="${esc(uname(u))}">${n > 1 ? `<em>×${n}</em>` : ''}</i>`
  : `<i class="pt unk ${c}" style="--s:${typeof s === 'number' ? s + 'px' : s}" title="${t('Not recognised')}">?</i>`;
const pts = (us, s, max, tot = us.length) => `<span class="pts">${us.slice(0, max).map(u => pt(u, s)).join('')}${tot > max ? `<span class="more num">+${tot - max}</span>` : ''}</span>`;

const AIST = { '': ['No AI', 'o0', 'warn'], batch: ['Batch AI', 'o1', 'warn'], original: ['AI of the old game', 'o1', 'acc'], assisted: ['Assisted AI', 'ok', 'good'], hand: ['Hand-made AI', 'hand', 'good'] };
const KIND = { boss: 'Boss', armed: 'Armed', unarmed: 'Unarmed', scenery: 'Scenery' };
const aiSt = u => { if (u.k === 'scenery' && !u.ai) return `<span class="faint">${t('uses no AI')}</span>`; const a = AIST[u.ai] || AIST['']; return `<span class="st ${a[2]}">${ic(a[1], 's')}${t(a[0])}</span>`; };

/* where each unit was seen */
const seen = u => VD.seen.get(u.id.toLowerCase()) || [];
const moments = u => seen(u).reduce((n, x) => n + x.runs.length, 0);

/* a unit with the same picture, in one of the same places */
const samePhoto = u => VD.units.filter(x => x.art === u.art && x.id !== u.id && x.k !== 'scenery' && x.p.some(p => u.p.includes(p)));

/* a moment of a video, one click away */
const tchip = (id, q, unit) => `<button class="tc num" data-act="jump" data-x="${id}|${q.a}${unit ? '|' + esc(unit) : ''}" title="${q.n > 1 ? t('{0} to {1}, up to {2} together', dur(q.a), dur(q.b), q.n) : t('{0} to {1}', dur(q.a), dur(q.b))}">${dur(q.a)}<span>${q.b - q.a > 5 ? hm(q.b - q.a) : ''}</span></button>`;

/* videos */
const yt = (id, s) => `https://www.youtube.com/watch?v=${id}${s ? `&t=${Math.floor(s)}s` : ''}`;
const vname = v => v.title.replace(/^\s*\[Steambirds Alliance\]\s*/i, '');
const vdur = v => v.duration ? dur(v.duration) : '?';
const vage = v => v.ageText || (v.published ? new Date(v.published).toLocaleDateString(LOCALE, { month: 'short', year: 'numeric' }) : '');
/* the AIs of the queue: Gemini's two models, and yours, which read the videos you have a file of */
const hasFile = v => !!v && (!!v.file || (!!v.copy && !v.copyGone));
/* downloads (yt-dlp): whether one of your AIs can have the file fetched for it, and what is being fetched now */
const canFetch = v => !!VD.data?.ytdlp && config().autoDownload !== false && !!v?.fetch && !hasFile(v);
const downloading = v => VD.data?.download?.video === v?.id;
const downloadWaits = v => !!VD.data?.download?.waiting?.includes(v?.id);
// The bar of a download, updated in place as it goes on (the 'download' event).
const dlBar = id => { const pct = Math.round((VD.data.download?.fraction || 0) * 100); return `<span class="dlp" data-dlp="${esc(id)}"><i class="bar"><b style="width:${pct}%"></b></i><span class="num">${pct}%</span></span>`; };
const othersOn = () => (VD.data?.ais || []).some(a => a.queue);
const aiName = id => SHORTMODEL[id] || VD.data?.ais?.find(a => a.id === id)?.name || id;
/* what you corrected in an AI's readings of the videos you marked as checked: a count, not a score ('' when there is none) */
const fixText = fix => fix ? `<span class="faint num" title="${esc(t('In the videos you marked as checked. A count, not a score: what you did not look at may be wrong too.'))}">${t('You took out {0}, added {1}, swapped {2} ({3})', nf(fix.removed), nf(fix.added), nf(fix.swapped), tn(fix.videos, '{0} checked video', '{0} checked videos'))}</span>` : '';
/* a correction changes those counts: the screens that show them read them again when they are next shown */
const staleFixes = () => { QA.at = 0; GT.stale = true; };
const config = () => VD.data?.config || { model: 'helium', plan: 'free', step: 5, quality: 'high', skipSeconds: 15, dailySpend: 5, askPaid: true, autoRead: false, autoDownload: true, limits: {}, skipEdited: true };
/* the free plan's limits of a model, and the frames it sends in one request (the program's side fills them in) */
const limitsOf = model => config().limits?.[model] || (model === 'lite' ? { rpm: 15, tpm: 250000, rpd: 500, frames: 30 } : { rpm: 5, tpm: 250000, rpd: 20, frames: 80 });

/* what a reading takes, in tokens: Google's figures for a video frame (70 at low or medium quality, 280 at high) and a photo
   sheet, and the program's own requests, put right by what the readings measured */
const FRAME_TOKENS = { low: 70, medium: 70, high: 280 };
const PRICE = { helium: [1.5, 7.5], lite: [.3, 2.5] };   // US$ per million tokens, in and out
const fightShare = () => {
  let fight = 0, skip = 0;
  for (const v of VD.data?.videos || []) if (v.reading && v.reading.source !== 'claude') { fight += v.reading.fight; skip += v.reading.skip; }
  return fight + skip > 600 ? fight / (fight + skip) : .85;
};
function tokensFor(seconds, step = config().step, model = config().model) {
  const looks = Math.ceil(seconds / config().skipSeconds), frames = Math.ceil(seconds * fightShare() / step);
  const per = limitsOf(model).frames, triage = Math.ceil(looks / Math.max(40, per)), reading = Math.ceil(frames / per), k = VD.data?.measured || {};
  const fix = (got, told) => told > 20000 ? Math.min(2, Math.max(.5, got / told)) : 1;
  return {
    input: (looks * 70 + triage * 900 + frames * FRAME_TOKENS[config().quality] + reading * 3200) * fix(k.in, k.predictedIn),
    output: (looks * 35 + frames * 110) * fix(k.out, k.predictedOut),
    requests: triage + reading,
  };
}
const stepOf = v => v.step || config().step;
/* before a video is read, its first 5 minutes are looked at for cuts: a frame every 5 s and what is said */
const CHECK_SECONDS = 300;
const needsCheck = v => config().skipEdited !== false && !v.cuts && !v.keep && v.st !== 'fora';
const checkTokens = seconds => { const s = Math.min(CHECK_SECONDS, seconds); return { input: Math.ceil(s / 5) * 70 + s * 3 + 400, output: 200, requests: 1 }; };
const quotaSeconds = v => v.duration + (needsCheck(v) ? Math.min(CHECK_SECONDS, v.duration) : 0);
const addUp = (a, n) => ({ input: a.input + n.input, output: a.output + n.output, requests: a.requests + n.requests });
const videoTokens = v => { const n = tokensFor(v.duration, stepOf(v)); return needsCheck(v) ? addUp(n, checkTokens(v.duration)) : n; };
const tokensOf = list => list.reduce((a, v) => addUp(a, videoTokens(v)), { input: 0, output: 0, requests: 0 });
// "Up to": the dearest of the models that read the queue.
const priceOf = n => { const [i, o] = PRICE[config().twoReaders ? 'helium' : config().model]; return (n.input * i + n.output * o) / 1e6; };
const toks = n => n >= 1e6 ? t('{0} million tokens', nf(n / 1e6, 1)) : n >= 1000 ? t('{0} thousand tokens', nf(n / 1000, 0)) : t('{0} tokens', nf(n, 0));
const usd = n => n < .01 ? t('less than US$ 0.01') : 'US$ ' + nf(n, 2);
const thumb = (v, w) => `<span class="thumb" style="${w ? `width:${w}px;` : ''}${v.top ? bgStyle(v.top) : ''}">${v.file ? `<span class="nothumb">${ic('film')}</span>` : `<img loading="lazy" alt="" src="https://i.ytimg.com/vi/${esc(v.id)}/mqdefault.jpg">`}<time>${vdur(v)}</time></span>`;

/* a picture that does not load leaves the box behind it */
document.addEventListener('error', e => { if (e.target.tagName === 'IMG' && e.target.closest('.thumb')) e.target.remove(); }, true);

/* scenes: what is worth reading and what is skipped */
const SCENE = { luta: ['Fight', 'unit'], nexus: ['Nexus', 'home'], menu: ['Menu', 'rows'], carregando: ['Loading', 'load'], fora: ['Outside the game', 'film'] };
const SKIPKEY = { nexus: 'skipNexus', menu: 'skipMenu', carregando: 'skipLoading', fora: 'skipOutside' };
const skipped = s => s !== 'luta' && config()[SKIPKEY[s]] !== false;
// A stretch or a frame the reading leaves out: its kind of scene is skipped, or its zone is (Zones > Skip).
const isSkipped = x => !!x.off || skipped(x.s);
const skipZones = () => config().skipPlaces || [];
async function saveVideoConfig(patch) {
  const next = { ...config(), ...patch };
  if (VD.data) VD.data.config = next;
  try { const saved = await Host.call('videoConfig', { config: next }); if (VD.data) VD.data.config = saved; }
  catch (e) { toast(esc(e.message)); }
}

/* "what to skip", from the analysis, the queue and Settings */
const range = (value, min, max, attrs) => `<input type="range" min="${min}" max="${max}" step="1" value="${value}" style="--p:${(value - min) / (max - min) * 100}%" ${attrs}>`;
document.addEventListener('input', e => { if (e.target.type === 'range') e.target.style.setProperty('--p', (e.target.value - e.target.min) / (e.target.max - e.target.min) * 100 + '%'); });
const skipChips = () => ['nexus', 'menu', 'carregando', 'fora'].map(k => `<button class="chip" aria-pressed="${config()[SKIPKEY[k]] !== false}" data-act="skipKind" data-pop data-x="${k}">${ic(SCENE[k][1], 's')}${t(SCENE[k][0])}</button>`).join('');
const skipRange = () => `<label class="rng"><span>${t('When found, skip')}<b class="num">${config().skipSeconds} s</b></span>${range(config().skipSeconds, 10, 20, 'data-in="skipSec" data-ch="skipSecSave"')}<span class="faint num"><span>10 s</span><span>20 s</span></span></label><p class="muted rngnote">${t('After the skip it looks again. If the fight is back, it rereads the skipped seconds so the beginning is not lost.')}</p>`;
/* videos edited from cuts are left out before they are read */
const editedToggle = () => `<button class="tgl" role="switch" aria-checked="${config().skipEdited !== false}" data-act="skipEdited" data-pop><i></i>${t('Leave out videos edited from cuts')}</button><p class="muted rngnote">${t('Its first 5 minutes are looked at before the reading: guides, montages and highlights are left out.')}</p>`;
const zonesLine = () => skipZones().length ? `<p class="muted rngnote">${t('Zones skipped: {0}.', skipZones().map(k => esc(place(k).name)).join(', '))} <button class="lk" data-go="zones">${t('Change them in Zones')}</button></p>` : '';
const skipForm = () => `<h3 style="font-size:15px">${t('What to skip')}</h3><p class="muted" style="font-size:12.5px;margin:3px 0 10px">${t('It applies to every reading.')}</p><div class="chips">${skipChips()}</div>${zonesLine()}${skipRange()}${editedToggle()}${R.page === 'video' && AN.view ? `<p class="skh" id="skh">${skipHere()}</p>` : ''}`;
ACT.skipCfg = (x, g) => pop(g, skipForm(), 322);
const skipChanged = () => {
  if (popEl) popEl.innerHTML = skipForm();
  if (R.page === 'video') redraw(); else render(true);
};
ACT.skipKind = async x => { await saveVideoConfig({ [SKIPKEY[x]]: config()[SKIPKEY[x]] === false }); skipChanged(); };
ACT.skipEdited = async () => { await saveVideoConfig({ skipEdited: config().skipEdited === false }); skipChanged(); };
ACT.skipSec = (value, input) => { input.closest('.rng').querySelector('b').textContent = value + ' s'; };
ACT.skipSecSave = async value => { await saveVideoConfig({ skipSeconds: +value }); skipChanged(); };

/* status of each video */
const STAT = { ler: ['To read', 'o0', ''], fila: ['In the queue', 'queue', 'acc'], lendo: ['Reading now', 'load', 'acc'], triado: ['Triaged', 'o1', 'acc'], lido: ['Read', 'ok', 'good'], conferido: ['Checked', 'flag', 'good'], fora: ['Ignored', 'x', ''] };

// What is being read now, one job for each AI; a job stopped while its request is still answered is left out.
function liveJobs(st) {
  const on = { read: st?.running, check: st?.checking, close: st?.closingUp, test: st?.testing };
  return (st?.jobs || []).filter(j => on[j.kind]);
}
// The videos the queue and the looks for cuts are reading.
const beingRead = st => liveJobs(st).filter(j => j.kind === 'read' || j.kind === 'check').map(j => j.id);

/* the program's news */
Host.on('queue', q => {
  if (!VD.data) return;
  const before = beingRead(VD.data.state);
  VD.data.queue = q.queue; VD.data.state = q.state; VD.data.config = q.config; VD.data.testTitles = q.testTitles; VD.data.ais = q.ais;
  VD.data.download = q.download; VD.data.ytdlp = q.ytdlp;
  videoSoon();
  statusBar(); side();
  PAGES[R.page].onQueue?.(before);
});
Host.on('download', d => {
  if (!VD.data) return;
  VD.data.download = d;
  statusBar();
  const pct = Math.round(d.fraction * 100);
  $$(`[data-dlp="${d.video}"]`).forEach(e => { $('b', e).style.width = pct + '%'; $('.num', e).textContent = pct + '%'; });
});
Host.on('downloaded', d => {
  if (d.problem) toast(`${esc(d.title)}: ${t('the download failed: {0}', esc(d.problem))}`, () => go('videos/' + d.id), t('See'));
  else toast(`${esc(d.title)}: ${t('downloaded')}`, () => go('videos/' + d.id), t('See'));
  loadVideos(true);
});
Host.on('readingDone', d => {
  toast(`${esc(d.title)}: ${t('the reading is ready')}`, () => go('video/' + d.id), t('Open'));
  loadVideos(true);
});
Host.on('leftOut', d => {
  toast(`${esc(d.title)}: ${t('left out, it is edited from cuts')}`, () => go('videos/' + d.id), t('See'));
  loadVideos(true);
});
Host.on('checksDone', d => {
  const checked = tn(d.looked, '{0} video checked for cuts', '{0} videos checked for cuts');
  if (d.left) toast(`${checked}. ${tn(d.left, '{0} left out', '{0} left out')}`, () => { VF.st = 'fora'; go('videos'); }, t('See'));
  else toast(`${checked}. ${t('None has cuts.')}`);
  loadVideos(true);
});
