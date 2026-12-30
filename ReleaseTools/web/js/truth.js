/* ground truth: recordings of your own, tested against what the server saw ("/truth on"), one reading for each AI */
const GT = { data: null, view: null, id: '', shown: '', player: null, raf: 0, vf: 0, t: 0, pair: '', dots: true, busy: 0, timer: 0, error: '', sig: '',
  mode: 'video', ai: '', frame: null, sync: {} };

/* the AIs: the two Gemini models and Claude Code by hand, plus the ones added with "Add an AI" (js/truth-ais.js) */
const gtDefs = () => GT.data?.ais || [];
const gtDef = id => gtDefs().find(a => a.id === id);
const gtName = id => gtDef(id)?.name || id;
const GTPHASE = { frames: 'Cutting the frames', sheets: 'Drawing the photo sheets', prepare: 'Preparing the copy', upload: 'Sending the file', triage: 'Triage', read: 'Reading of the frames', check: 'Look for cuts' };

async function gtLoad() {
  try {
    GT.data = await Host.call('trialData');
    const trials = GT.data.trials;
    GT.id = R.page === 'truth' && R.arg && trials.some(x => x.id === R.arg) ? R.arg : trials.some(x => x.id === GT.id) ? GT.id : trials[0]?.id || '';
    if (GT.id) GT.view = await Host.call('trialView', { id: GT.id });
    else GT.view = null;
    GT.error = '';
  } catch (e) { GT.error = e.message; toast(esc(e.message)); }
  if (R.page === 'truth') render(true);
}
const gtSoon = () => { clearTimeout(GT.timer); GT.timer = setTimeout(gtLoad, 500); };

async function gtView(command, args) {
  GT.busy++;
  if (R.page === 'truth') render(true);
  try {
    const r = await Host.call(command, args);
    // Most commands answer with the test as it is now; the others only change it.
    if (r?.samples !== undefined) GT.view = r;
    else if (r?.view) GT.view = r.view;
    else if (GT.id) GT.view = await Host.call('trialView', { id: GT.id });
    GT.data = await Host.call('trialData');
    return r;
  } catch (e) { toast(esc(e.message)); return null; }
  finally { GT.busy--; if (R.page === 'truth') render(true); }
}

/* --- the marks over the video ------------------------------------------------------------------------ */

/* where every enemy of the truth was at second s of the truth: smoothly between the two moments around it, the nearest one
   where the camera jumps (a teleport, another map) or the truth has a hole */
function gtSpots(s) {
  const list = GT.view?.samples || [];
  let low = 0, high = list.length;
  while (low < high) { const m = low + high >> 1; if (list[m][0] <= s) low = m + 1; else high = m; }
  const a = list[low - 1], b = list[low];
  if (a && b && b[0] - a[0] <= 1.5 && Math.hypot(b[3] - a[3], b[4] - a[4]) < 15) {
    const f = (s - a[0]) / (b[0] - a[0]), later = new Map(b[2].map(p => [p[4], p])), spots = [];
    for (const p of a[2]) {
      const q = later.get(p[4]);
      if (q) { spots.push([p[0] + (q[0] - p[0]) * f, p[1] + (q[1] - p[1]) * f, p[2], f < .5 ? p[3] : q[3], p[4]]); later.delete(p[4]); }
      else if (f < .5) spots.push(p);
    }
    if (f >= .5) spots.push(...later.values());
    return { dead: (f < .5 ? a : b)[1], spots };
  }
  const near = [a, b].filter(x => x && Math.abs(x[0] - s) <= .8).sort((x, y) => Math.abs(x[0] - s) - Math.abs(y[0] - s))[0];
  return near ? { dead: near[1], spots: near[2] } : null;
}

/* two ids are one enemy to look at when they share the picture or the name, as the score sees it */
function gtSame(a, b) {
  if (a.toLowerCase() === b.toLowerCase()) return true;
  const x = unit(a), y = unit(b);
  return !!(x && y && (x.art === y.art || x.n && x.n === y.n));
}

/* --- the frames the AIs were shown -- */

/* the AI whose answer is drawn: the one chosen, else the one with the most frames */
function gtShownAi() {
  const runs = GT.view?.runs || {};
  if (GT.ai === 'none') return '';
  if (runs[GT.ai]?.frames?.length) return GT.ai;
  return gtDefs().map(a => a.id).filter(k => runs[k]?.frames?.length).sort((a, b) => runs[b].frames.length - runs[a].frames.length)[0] || '';
}

/* the seconds of the video of those frames; with nothing read yet, the ones that would be sent */
function gtFrames() {
  const view = GT.view, ai = gtShownAi();
  const runs = ai ? [view.runs[ai]] : Object.values(view.runs).filter(r => r.frames);
  const times = runs.flatMap(r => r.frames.map(f => f[0] + r.late)).sort((a, b) => a - b).filter((v, i, all) => !i || v - all[i - 1] > .2);
  if (times.length) return times.filter(v => v <= view.trial.duration);
  return Array.from({ length: Math.ceil(view.trial.duration / Math.max(1, view.step)) }, (_, i) => i * view.step);
}

/* what the shown AI answered on the frame at second s: [[id, [[x, y], ...]], ...] */
function gtAnswer(s) {
  const r = GT.view.runs[gtShownAi()];
  return r?.frames.find(f => Math.abs(f[0] + r.late - s) < .2)?.[2] || null;
}

/* the kinds well inside the screen, as the score counts them */
const gtMust = found => found && !found.dead ? found.spots.filter(p => !p[3]).map(p => p[2]).filter((id, i, all) => all.findIndex(x => gtSame(x, id)) === i) : [];

function gtDraw(force, at) {
  const video = GT.player?.el, box = $('.tdots');
  if (!video || !box || !GT.view) return;
  const now = at ?? (video.currentTime || 0);
  GT.t = now;
  const label = $('.ttime'), slide = $('.tbar input');
  if (label) label.textContent = `${dur(now)} / ${dur(GT.view.trial.duration)}`;
  if (slide && document.activeElement !== slide) { slide.value = now; slide.style.setProperty('--p', now / Math.max(1, GT.view.trial.duration) * 100 + '%'); }
  const found = gtSpots(now + GT.view.trial.offset);
  const msg = !GT.view.trial.truth ? t('No truth file yet') : !found ? t('No truth for this second') : found.dead ? t('Your plane is down') : '';
  /* each mark under a key, so that it moves instead of being made again */
  const marks = new Map();
  if (GT.dots && found) for (const [x, y, id, zone, n] of found.spots) marks.set('t' + n, [x, y, id, zone ? 'spot z1' : 'spot']);
  if (GT.mode === 'frames') {
    let i = 0;
    for (const [id, points] of gtAnswer(now) || []) {
      const cls = found && !found.spots.some(p => gtSame(id, p[2])) ? 'spot ai wrong' : 'spot ai right';
      for (const [x, y] of points) marks.set('a' + i++, [x, y, id, cls]);
    }
    gtFrameNow(now, found);
  }
  gtPlace(box, msg, marks, force);
}

function gtPlace(box, msg, marks, force) {
  if (force) box.innerHTML = '';
  for (const el of [...box.children]) if (el.dataset.k && !marks.has(el.dataset.k)) el.remove();
  for (const [key, [x, y, id, cls]] of marks) {
    let el = box.querySelector(`[data-k="${key}"]`);
    if (!el) { el = document.createElement('span'); el.dataset.k = key; el.innerHTML = '<i></i><em></em>'; box.append(el); }
    if (el.dataset.id !== id) { const u = unit(id); el.dataset.id = id; el.lastChild.textContent = u ? uname(u) : id; }
    if (el.className !== cls) el.className = cls;
    el.style.left = x * 100 + '%';
    el.style.top = y * 100 + '%';
  }
  let note = box.querySelector('.tmsg');
  if (!msg) note?.remove();
  else {
    if (!note) { note = document.createElement('span'); note.className = 'tmsg'; box.append(note); }
    if (note.textContent !== msg) note.textContent = msg;
  }
}

/* which frame it is and what was on it: only written again when it changes */
function gtFrameNow(now, found) {
  const pos = $('.tfpos'), side = $('.tfcompare');
  if (!pos || !side) return;
  const times = gtFrames(), i = times.findIndex(v => Math.abs(v - now) < .2);
  const key = `${GT.id}|${gtShownAi()}|${i}|${GT.view.trial.offset}`;
  if (GT.frame === key && side.childElementCount) return;
  GT.frame = key;
  pos.textContent = i < 0 ? t('Between two frames') : t('Frame {0} of {1}', nf(i + 1), nf(times.length)) + ' · ' + dur(times[i]);
  const must = gtMust(found), ai = gtShownAi(), answer = i < 0 ? null : gtAnswer(times[i]);
  side.innerHTML = i < 0 ? '' : `<span class="tside"><span class="muted">${t('Truth')}</span>${gtPortraits(must, must, false) || '<span class="faint">—</span>'}</span>` +
    (ai ? `<span class="tside"><span class="muted">${esc(gtName(ai))}</span>${answer ? gtPortraits(answer.map(g => g[0]), found?.spots.map(p => p[2]) || [], true) || '<span class="faint">—</span>' : `<span class="faint">${t('did not read this frame')}</span>`}</span>` : '');
}

function gtStill() {
  cancelAnimationFrame(GT.raf);
  GT.player?.el.cancelVideoFrameCallback?.(GT.vf);
}
/* redraws on every picture the video shows, at that picture's time */
function gtLoop() {
  const v = GT.player?.el;
  if (!v || v.paused) return;
  if (v.requestVideoFrameCallback) GT.vf = v.requestVideoFrameCallback((_, frame) => { gtDraw(false, frame.mediaTime); gtLoop(); });
  else GT.raf = requestAnimationFrame(() => { gtDraw(); gtLoop(); });
}
function gtPlayer(m) {
  if (m.type === 'state') {
    const b = $('[data-act="gtplay"]');
    if (b) b.innerHTML = ic(m.playing ? 'pause' : 'play');
    gtStill();
    if (m.playing) gtLoop(); else gtDraw();
  } else if (m.type === 'ready') gtDraw(true);
  else if (m.type === 'error') toast(t('The video file could not be played.'));
}
function gtKill() {
  gtStill();
  GT.player?.destroy();
  GT.player = null;
  GT.shown = '';
}
function gtSeek(s) {
  if (!GT.player) return;
  GT.player.el.currentTime = Math.max(0, Math.min(GT.view.trial.duration, s));
  GT.player.el.addEventListener('seeked', () => gtDraw(), { once: true });
  gtDraw();
}

/* --- the parts of the page ----------------------------------------------------------------------- */

const gtTrial = () => GT.data?.trials.find(x => x.id === GT.id);
const gtPct = (n, of) => of ? nf(n / of * 100, 0) + '%' : '—';

function gtList() {
  return GT.data.trials.map(x => {
    const done = gtDefs().filter(a => x.ais[a.id]?.st === 'done').map(a => a.name);
    const busy = Object.values(x.ais).some(a => a.st === 'running' || a.st === 'waiting' || a.st === 'packing');
    return `<button class="tcard" data-go="truth/${esc(x.id)}" ${x.id === GT.id ? 'aria-current="true"' : ''}><b class="trunc">${esc(x.title)}</b>` +
      `<span class="muted num">${dur(x.duration)} · ${when(x.added)}</span>` +
      `<span class="${x.truth ? 'muted' : 'bad'} trunc">${x.truth ? t('truth covers {0}', nf(x.covered * 100, 0) + '%') : t('no truth file')}</span>` +
      `<span class="muted trunc">${busy ? ic('load', 's spin') + ' ' : ''}${done.length ? esc(done.join(', ')) : t('not read yet')}</span></button>`;
  }).join('');
}

/* seconds as the offset shows them: one decimal, two when there is a second one */
const gtSec = v => (v > 0 ? '+' : '') + nf(v, Math.abs(v * 10 - Math.round(v * 10)) > 1e-6 ? 2 : 1);

/* what the movement of the ground says, and the button that works it out */
function gtFound() {
  const v = GT.view.trial, working = GT.sync[v.id];
  if (working !== undefined || GT.view.syncing) return `<span class="st acc">${ic('load', 's spin')}${t('Looking at the movement…')} ${working ? Math.round(working * 100) + '%' : ''}</span>`;
  const run = `<button class="btn sm" data-act="gtsync" ${v.truth ? '' : 'disabled'} title="${t('From the movement of the ground, against the places the truth says you looked at.')}">${ic('spark', 's')}${t('Find it by the movement')}</button>`;
  if (v.found === null || v.found === undefined) return run;
  return run + `<span class="${v.foundSure ? 'muted' : 'st warn'}">${v.foundSure ? t('Found: {0} s', gtSec(v.found)) : ic('warn', 's') + t('Found {0} s, but not sure', gtSec(v.found))}</span>` +
    (Math.abs(v.found - v.offset) > .001 ? `<button class="btn sm ghost" data-act="gtuse">${t('Use it')}</button>` : '');
}

function gtAlign() {
  const v = GT.view.trial, off = v.offset;
  const files = GT.data.files.map(f => `<option value="${esc(f.path)}" ${f.name === v.truth ? 'selected' : ''}>${esc(f.name)} · ${dur((f.last - f.first) / 1000)}</option>`).join('');
  return `<span class="muted">${t('Truth file')}</span>` +
    (GT.data.files.length ? `<select class="sel" data-ch="gttruth" aria-label="${t('Truth file')}">${v.truth && !GT.data.files.some(f => f.name === v.truth) ? `<option selected>${esc(v.truth)}</option>` : ''}${v.truth ? '' : `<option selected value="">${t('choose one')}</option>`}${files}</select>` : `<span>${v.truth ? esc(v.truth) : t('none found')}</span>`) +
    `<button class="btn sm ghost" data-act="gtfile">${ic('folder', 's')}${t('Other file')}</button><span class="grow"></span>` +
    `<span class="toffs"><span class="muted">${t('Offset')}</span>${[-5, -1, -.2].map(d => `<button class="btn sm" data-act="gtoff" data-x="${d}">${nf(d, d % 1 ? 1 : 0)} s</button>`).join('')}` +
    `<b class="num toff">${gtSec(off)} s</b>${[.2, 1, 5].map(d => `<button class="btn sm" data-act="gtoff" data-x="${d}">+${nf(d, d % 1 ? 1 : 0)} s</button>`).join('')}</span>` +
    `<button class="tgl" role="switch" aria-checked="${GT.dots}" data-act="gtdots"><i></i>${t('Show the truth')}</button>` +
    `<span class="tfound">${gtFound()}</span>`;
}
const gtAlignNow = () => { const el = $('.talign'); if (el && GT.view) el.innerHTML = gtAlign(); };

/* the controls of the frames mode */
function gtFrameBar() {
  if (GT.mode !== 'frames') return '';
  const read = gtDefs().filter(a => GT.view.runs[a.id]?.frames?.length), ai = gtShownAi();
  return `<div class="tfbar"><button class="btn sm icon" data-act="gtstep" data-x="-1" aria-label="${t('Frame before')}" title="${t('Frame before (←)')}">${ic('prev', 's')}</button>` +
    `<b class="num tfpos"></b><button class="btn sm icon" data-act="gtstep" data-x="1" aria-label="${t('Next frame')}" title="${t('Next frame (→)')}">${ic('next', 's')}</button><span class="grow"></span>` +
    (read.length ? `<span class="muted">${t('Answer of')}</span><select class="sel" data-ch="gtai" aria-label="${t('Answer of')}">${read.map(a => `<option value="${esc(a.id)}" ${a.id === ai ? 'selected' : ''}>${esc(a.name)}</option>`).join('')}<option value="none" ${ai ? '' : 'selected'}>${t('none')}</option></select>`
      : `<span class="muted">${t('No AI has read it yet: these are the frames that would be sent.')}</span>`) +
    `</div><div class="tfcompare"></div><p class="muted tsmall">${t('Circle: where the server saw it. Square: where the AI marked it, green when it was there, red when it was not.')}</p>`;
}

/* tokens without the word: the column says it */
const gtShort = n => n >= 1e6 ? t('{0} million', nf(n / 1e6, 1)) : n >= 1000 ? t('{0} thousand', nf(n / 1000, 0)) : nf(n, 0);

/* the free plan's requests of a Gemini model: what is left today (null: no limit told), and what a reading takes */
const gtLimits = ai => GT.data.config.limits?.[ai] || limitsOf(ai);
function gtLeft(ai) {
  const rpd = gtLimits(ai).rpd;
  return GT.data.config.plan === 'free' && rpd ? Math.max(0, rpd - (GT.data.state.todayByModel?.[ai] || 0)) : null;
}
const gtNeeds = ai => GT.view.runs[ai]?.state.needs;
function gtQuota(a) {
  const st = GT.view.runs[a.id].state.st, open = st === 'none' || st === 'partial';
  if (a.kind === 'gemini') {
    const left = gtLeft(a.id);
    if (left === null) return '';
    return `<span class="quota ${left ? 'faint' : 'warn'} num">${t('{0} of {1} requests left today', nf(left), nf(gtLimits(a.id).rpd))}` +
      (open ? ' · ' + t('takes about {0}', nf(gtNeeds(a.id))) : '') + '</span>';
  }
  if (a.kind === 'paste') return '';
  if (!a.found) return `<span class="quota warn">${t('Not on this PC')}</span>`;
  if (!a.hasKey) return `<span class="quota warn">${t('No key yet: type it in Settings')}</span>`;
  if (!open || !gtNeeds(a.id)) return '';
  return `<span class="quota faint num">${a.kind === 'api' ? tn(gtNeeds(a.id), 'takes about {0} request', 'takes about {0} requests') : tn(gtNeeds(a.id), 'takes {0} run of up to 40 frames', 'takes {0} runs of up to 40 frames')}</span>`;
}

/* asks before starting a reading that the requests left today cannot finish */
function gtEnough(ai) {
  const left = gtLeft(ai), need = gtNeeds(ai);
  if (left === null || need <= left) return Promise.resolve(true);
  return new Promise(resolve => {
    let yes = false;
    const v = modal(t('Not enough requests today'), `<div class="mb"><p>${t('Requests this reading takes: about {0}. Left today: {1}. It stops when they run out and goes on after {2}.', nf(need), nf(left), clockAt(GT.data.resets))}</p></div>` +
      `<footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="gtgo">${t('Start anyway')}</button></footer>`, 460, () => resolve(yes));
    $('#gtgo', v).onclick = () => { yes = true; v.end(); };
  });
}

/* why there is no price */
const GTNOTE = { subscription: 'subscription', local: 'this PC' };

/* each column, what is better, and how it is written */
const GTCOLS = [
  ['Found', 1, r => r.score && r.score.must ? r.score.found / r.score.must : null, r => `${gtPct(r.score.found, r.score.must)}<span class="faint">${nf(r.score.found)}/${nf(r.score.must)}</span>`,
    'Enemies well inside the screen that the AI named, frame by frame.'],
  ['Wrong', -1, r => r.score && r.score.reported ? r.score.wrong / r.score.reported : null, r => `${gtPct(r.score.wrong, r.score.reported)}<span class="faint">${nf(r.score.wrong)}</span>`,
    'Of what the AI named, how much was not on the screen at all.'],
  ['Kinds', 1, r => r.score && r.score.kinds ? r.score.kindsFound / r.score.kinds : null, r => `${nf(r.score.kindsFound)}<span class="faint">${t('of {0}', nf(r.score.kinds))}</span>`,
    'Different enemies of the recording that the AI saw at least once.'],
  ['How many', -1, r => r.score?.countError ?? null, r => `±${nf(r.score.countError, 1)}`, 'How far off the number of each kind was, on average.'],
  ['Delay', -1, r => r.score?.delay ?? null, r => `${nf(r.score.delay, 1)} s`, 'From coming onto the screen to the first frame that names it, on average.'],
  ['Tokens', -1, r => r.score && r.usage ? r.usage.input + r.usage.output : null, r => (r.usage.estimated ? '≈ ' : '') + gtShort(r.usage.input + r.usage.output), 'What the reading took. ≈: an estimate (by hand and Grok do not say).'],
  ['Paid price', -1, r => r.score && r.usage && r.usage.spend !== null ? r.usage.spend : null, r => r.usage.spend === null ? `<span class="faint">${GTNOTE[r.usage.note] ? t(GTNOTE[r.usage.note]) : '—'}</span>` : usd(r.usage.spend), 'What it would cost on the paid API; on a subscription or on this PC nothing is charged.'],
];

function gtAis() {
  const runs = GT.view.runs;
  const best = GTCOLS.map(([, way, value]) => {
    const all = Object.values(runs).map(value).filter(v => v !== null && v !== undefined);
    return new Set(all).size > 1 ? (way > 0 ? Math.max(...all) : Math.min(...all)) : null;   // nothing stands out in a tie
  });
  const busy = GT.busy > 0;
  const rows = gtDefs().filter(a => runs[a.id]).map(a => {
    const ai = a.id, r = runs[ai], st = r.state.st;
    const act = (cmd, text, icon, cls = '') => `<button class="btn sm ${cls}" data-act="${cmd}" data-x="${esc(ai)}" ${busy ? 'disabled' : ''}>${icon ? ic(icon, 's') : ''}${text}</button>`;
    // what is done again, or copied once more, needs no words: the table has to fit
    const small = (cmd, text, icon) => `<button class="btn sm icon ghost" data-act="${cmd}" data-x="${esc(ai)}" ${busy ? 'disabled' : ''} title="${esc(text)}" aria-label="${esc(text)}">${ic(icon, 's')}</button>`;
    const own = a.builtIn ? '' : small('aiedit', t('Settings of this AI'), 'gear') + small('airemove', t('Take it off the list'), 'del');
    let actions;
    if (st === 'running') actions = `<span class="st acc">${ic(r.state.until ? 'clock' : 'load', r.state.until ? 's' : 's spin')}${r.state.until ? t('Waiting until {0}.', clockAt(r.state.until)) : `${t(GTPHASE[r.state.phase] || 'Reading now')} ${Math.round(r.state.fraction * 100)}%`}</span>${act('gtstop', t('Stop'), 'x', 'ghost')}`;
    else if (st === 'waiting') actions = `<span class="st">${ic('clock', 's')}${t('Waiting')}</span>${act('gtstop', t('Stop'), 'x', 'ghost')}`;
    else if (st === 'paused') actions = `<span class="st">${ic('pause', 's')}${t('Paused')}</span>${act('gtresume', t('Go on'), 'play', 'pri')}${act('gtstop', t('Stop'), 'x', 'ghost')}`;
    else if (st === 'packing') actions = `<span class="st acc">${ic('load', 's spin')}${t('Cutting the frames')}</span>`;
    else if (a.kind === 'paste') actions = st === 'done' ? small('gtcopy', t('Copy the request'), 'copy') + small('gtrun', t('Make again'), 're')
      : st === 'packed' ? act('gtcopy', t('Copy the request'), 'copy', 'pri') + act('gtimport', t('Import the answer'), 'dl') + small('gtrun', t('Make again'), 're')
        : act('gtrun', t('Make the package'), 'box');
    else {
      const stuck = !a.found || !a.hasKey;
      actions = st === 'done' ? small('gtrun', t('Read again'), 're')
        : st === 'partial' ? act('gtrun', t('Go on'), 'play', stuck ? 'ghost' : 'pri') + small('gtfresh', t('Start over'), 're')
          : act('gtrun', t('Read now'), 'play', stuck ? 'ghost' : '');
      actions += own;
    }
    const cells = GTCOLS.map(([, , value, show], i) => {
      const v = value(r);
      return `<td class="num ${v !== null && v !== undefined && v === best[i] ? 'best' : ''}">${v === null || v === undefined ? (r.score && i === 6 ? show(r) : '<span class="faint">—</span>') : show(r)}</td>`;
    }).join('');
    const notes = [r.state.error ? `<span class="bad">${ic('warn', 's')} ${esc(r.state.error)}</span>` : '', r.state.message ? `<span class="muted">${esc(r.state.message)}</span>` : '', ...(r.warnings || []).map(w => `<span class="muted">${esc(w)}</span>`),
      st === 'packed' ? `<span class="muted">${t('Paste the request into Claude Code. When it says it is done, the answer comes in by itself.')}</span>` : ''].filter(Boolean);
    return `<tr><th><b>${esc(a.name)}</b>${r.step ? `<span class="faint num">${t('one frame every {0} s', r.step)}</span>` : ''}${gtQuota(a)}${fixText(a.fix)}</th>${cells}<td class="tacts">${actions}</td></tr>` +
      (notes.length ? `<tr class="tnote"><td colspan="${GTCOLS.length + 2}">${notes.join('<br>')}</td></tr>` : '');
  }).join('');
  const frames = Math.max(0, ...Object.values(runs).map(r => r.score?.frames || 0));
  return `<div class="thead"><h3>${t('What each AI got right')}</h3><span class="grow"></span>${!GT.view.hasKey ? `<span class="st warn">${ic('key', 's')}${t('No Gemini key: type it in Settings')}</span>` : ''}` +
    `<button class="btn sm" data-act="aiadd">${ic('plus', 's')}${t('Add an AI')}</button></div>` +
    `<div class="tscroll"><table class="ttable"><thead><tr><th>${t('AI')}</th>${GTCOLS.map(c => `<th title="${esc(t(c[4]))}">${t(c[0])}</th>`).join('')}<th></th></tr></thead><tbody>${rows}</tbody></table></div>` +
    `<p class="muted tsmall">${frames ? t('{0} fight frames compared. Frames without truth (menus, the town, while your plane is down) are not counted.', nf(frames)) : GT.view.trial.truth ? t('Read the recording with an AI to see its score. A 10 minute recording takes a few requests of the free plan.') : t('Choose the truth file of this recording first.')}</p>`;
}

function gtPortraits(ids, must, mark) {
  return ids.map(id => {
    const u = unit(id), there = must.some(m => gtSame(m, id));
    return pt(u, 30, 0, mark ? (there ? 'right' : 'wrong') : '') + (u ? '' : `<span class="faint">${esc(id)}</span>`);
  }).join('');
}

function gtDiffs() {
  const pairs = Object.keys(GT.view.pairs);
  if (!pairs.length) return `<h3>${t('Where two AIs disagree')}</h3><p class="muted tsmall">${t('Read the recording with two AIs to compare them frame by frame.')}</p>`;
  if (!pairs.includes(GT.pair)) GT.pair = pairs[0];
  const [a, b] = GT.pair.split('|'), list = GT.view.pairs[GT.pair];
  const names = p => p.split('|').map(x => esc(gtName(x))).join(' / ');
  // three pairs fit as buttons; more AIs than three make a list of them
  const picker = pairs.length < 2 ? '' : pairs.length <= 3 ? `<div class="seg">${pairs.map(p => `<button data-act="gtpair" data-x="${p}" aria-pressed="${p === GT.pair}">${names(p)}</button>`).join('')}</div>`
    : `<select class="sel tpair" data-ch="gtpair" aria-label="${t('Where two AIs disagree')}">${pairs.map(p => `<option value="${p}" ${p === GT.pair ? 'selected' : ''}>${names(p)}</option>`).join('')}</select>`;
  return `<div class="thead"><h3>${t('Where two AIs disagree')}</h3>${picker}<span class="grow"></span><span class="muted num">${tn(list.length, '{0} frame', '{0} frames')}</span></div>` +
    (list.length ? `<div class="tdiffs">${list.slice(0, 200).map(f => `<div class="tdiffrow"><button class="tc num" data-act="gtjump" data-x="${f.t}">${dur(f.t)}</button>` +
      `<span class="tside"><span class="muted">${esc(gtName(a))}</span>${f.onlyA.length ? gtPortraits(f.onlyA, f.must, true) : '<span class="faint">—</span>'}</span>` +
      `<span class="tside"><span class="muted">${esc(gtName(b))}</span>${f.onlyB.length ? gtPortraits(f.onlyB, f.must, true) : '<span class="faint">—</span>'}</span>` +
      `<span class="tside"><span class="muted">${t('Truth')}</span>${gtPortraits(f.must, f.must, false) || '<span class="faint">—</span>'}</span></div>`).join('')}</div>` +
      (list.length > 200 ? `<p class="muted tsmall">${t('The first {0} are shown.', 200)}</p>` : '') : `<p class="muted tsmall">${t('They agree on every frame.')}</p>`) +
    `<p class="muted tsmall">${t('Green: it was on the screen. Red: it was not.')}</p>`;
}

function gtUnits() {
  const scored = Object.entries(GT.view.runs).filter(([, r]) => r.score);
  if (!scored.length) return '';
  const rows = new Map();
  for (const [ai, r] of scored) for (const u of r.score.units) {
    const row = rows.get(u.id.toLowerCase()) || { id: u.id, shown: 0, by: {} };
    row.shown = Math.max(row.shown, u.shown);
    row.by[ai] = u;
    rows.set(u.id.toLowerCase(), row);
  }
  const list = [...rows.values()].sort((x, y) => y.shown - x.shown).slice(0, 60);
  // The game gives some units the same name (a wingman and its leader): those show their id too.
  const names = list.map(row => unit(row.id) ? uname(unit(row.id)) : row.id);
  const twice = name => names.indexOf(name) !== names.lastIndexOf(name);
  return `<h3>${t('Enemy by enemy')}</h3><div class="tscroll"><table class="ttable"><thead><tr><th>${t('Enemy')}</th><th>${t('Frames on screen')}</th>${scored.map(([ai]) => `<th>${esc(gtName(ai))}</th>`).join('')}</tr></thead><tbody>` +
    list.map(row => {
      const u = unit(row.id), name = u ? uname(u) : row.id;
      return `<tr><th><span class="tunit">${pt(u, 30)}<span class="trunc">${esc(name)}${twice(name) ? `<span class="faint">${esc(row.id)}</span>` : ''}</span></span></th><td class="num">${nf(row.shown)}</td>` +
        scored.map(([ai]) => {
          const s = row.by[ai];
          if (!s) return '<td><span class="faint">—</span></td>';
          return `<td class="num">${s.shown ? gtPct(s.found, s.shown) : '—'}${s.wrong ? `<span class="bad">${tn(s.wrong, '{0} wrong', '{0} wrong')}</span>` : ''}</td>`;
        }).join('') + '</tr>';
    }).join('') + '</tbody></table></div>';
}

/* a truth file of another moment would give an empty or a wrong score */
function gtCover() {
  const x = gtTrial();
  return x && x.truth && x.covered < .5 ? `<p class="note">${ic('warn', 's')}<span>${t('The truth covers less than half of this video: check that it is the file of this recording.')}</span></p>` : '';
}

function gtMain() {
  const v = GT.view.trial;
  return `<section class="card tvid"><div class="thead"><h3 class="trunc">${esc(v.title)}</h3><span class="muted num">${v.width}×${v.height}</span><span class="grow"></span>` +
    `<div class="seg">${[['video', t('Video')], ['frames', t('Frames of the AIs')]].map(([k, label]) => `<button data-act="gtmode" data-x="${k}" aria-pressed="${GT.mode === k}">${label}</button>`).join('')}</div>` +
    `<button class="btn sm ghost" data-act="gtfolder">${ic('folder', 's')}${t('Folder')}</button><button class="btn sm ghost bad" data-act="gtdel">${ic('del', 's')}${t('Delete')}</button></div>` +
    `<div class="tplayer" style="aspect-ratio:${v.width || 16}/${v.height || 9};max-width:calc(62vh * ${(v.width || 16) / (v.height || 9)})"><div class="tvideo"></div><div class="tdots" aria-hidden="true"></div></div>` +
    `<div class="tbar"><button class="btn sm icon" data-act="gtplay" aria-label="${t('Play')}" title="${t('Play or pause (space)')}">${ic('play')}</button>` +
    `<input type="range" min="0" max="${v.duration}" step="0.1" value="0" style="--p:0%" data-in="gtslide" aria-label="${t('Second of the video')}"><span class="ttime num muted">0:00</span></div>` +
    `<div class="tframes">${gtFrameBar()}</div>` +
    `<div class="talign">${gtAlign()}</div>` +
    `<p class="muted tsmall">${t('The dots are where the server says each enemy was. The offset is found from the movement of the ground; move it by hand if the dots do not sit on the enemies. It changes the score only, not what the AIs see.')}</p>` +
    `<div class="tcover">${gtCover()}</div></section>` +
    `<section class="card tais">${gtAis()}</section><section class="card tdiff">${gtDiffs()}</section>` +
    `<section class="card tunits">${gtUnits()}</section>`;
}

const gtSteps = () => `<ol class="tsteps"><li>${ANALYSER ? t('Start your server in the launcher (Server tab) and join it from this PC.') : t('Start your server from a build of this project, and join it from this PC.')}</li>` +
  `<li>${t('In the game, type /truth on, then record the game window alone with OBS (10 minutes of fights are enough).')}</li>` +
  `<li>${t('Type /truth off, stop OBS, and add the recording here with "New test".')}</li></ol>`;

page('truth', {
  name: 'Ground truth',
  title: () => `<h1>${t('Ground truth')}</h1><p class="sub num">${GT.data ? tn(GT.data.trials.length, '{0} test', '{0} tests') : ''}</p>`,
  actions: () => `<button class="btn ghost" data-act="gthow">${ic('info')}<span class="lg">${t('How to record')}</span></button><button class="btn pri" data-act="gtnew" ${GT.busy ? 'disabled' : ''}>${ic(GT.busy ? 'load' : 'plus', GT.busy ? 'spin' : '')}<span class="lg">${t('New test')}</span></button>`,
  html() {
    if (!GT.data) return `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Reading…')}</p></div></div>`;
    const ffmpeg = GT.data.ffmpeg ? '' : `<p class="note">${ic('warn', 's')}<span>${t('ffmpeg is not on this PC: install it (winget install ffmpeg) and open the program again.')}</span></p>`;
    if (!GT.data.trials.length) return `<div class="page"><div class="empty tempty">${ic('target')}<h2>${t('How much does each AI get right?')}</h2><p>${t('Record yourself playing while the server writes down what was on screen; the program compares each AI with it.')}</p>${gtSteps()}${ffmpeg}<button class="btn pri" data-act="gtnew">${ic('plus')}${t('New test')}</button></div></div>`;
    const waiting = GT.error ? `<p class="note">${ic('warn', 's')}<span>${esc(GT.error)}</span></p><button class="btn" data-act="gtretry">${ic('re', 's')}${t('Try again')}</button>` : `<div class="empty">${ic('load', 'spin')}<p>${t('Reading…')}</p></div>`;
    return `<div class="page gtpage" data-keep="gt"><aside class="tlist" data-keep="gtl">${gtList()}</aside><div class="tmain">${ffmpeg}${GT.view?.trial.id === GT.id ? gtMain() : waiting}</div></div>`;
  },
  after() {
    loadUnits();
    if (!GT.data) return void gtLoad();
    if (GT.stale) { GT.stale = false; return void gtLoad(); }
    if (R.arg && R.arg !== GT.id && GT.data.trials.some(x => x.id === R.arg)) return void gtLoad();
    // The settings changed since the tests were read (the limits, the frames): read them again, once.
    const mine = JSON.stringify(VD.data?.config);
    if (mine && mine !== JSON.stringify(GT.data.config) && mine !== GT.reread) { GT.reread = mine; return void gtLoad(); }
    const box = $('.tvideo');
    if (!box || !GT.view?.url) return;
    const keep = GT.shown === GT.view.trial.id ? GT.t : 0;
    gtKill();
    GT.player = filePlayer(box, gtPlayer);
    GT.player.load(GT.view.url, keep);
    GT.shown = GT.view.trial.id;
    gtDraw(true);
  },
  patch() {
    if (!GT.view || !GT.player || GT.shown !== GT.id || R.arg && R.arg !== GT.id || GT.view.trial.id !== GT.id || !$('.gtpage')) return false;
    $('.tlist').innerHTML = gtList();
    $('.talign').innerHTML = gtAlign();
    $('.tframes').innerHTML = gtFrameBar();
    $$('[data-act="gtmode"]').forEach(b => b.setAttribute('aria-pressed', b.dataset.x === GT.mode));
    $('.tcover').innerHTML = gtCover();
    $('.tais').innerHTML = gtAis();
    $('.tdiff').innerHTML = gtDiffs();
    $('.tunits').innerHTML = gtUnits();
    gtDraw(true);
    return true;
  },
  leave() { gtKill(); clearTimeout(GT.timer); },
  refresh() {
    if (!$('.gtpage')) return;
    topBar();
    if ($('.tunits')) $('.tunits').innerHTML = gtUnits();
    if ($('.tdiff')) $('.tdiff').innerHTML = gtDiffs();
    gtDraw(true);
  },
  // Only what concerns the tests reloads the screen: the queue of videos tells its news here too.
  onQueue() {
    const q = VD.data?.state;
    const tests = (q?.jobs || []).filter(j => j.kind === 'test');
    const sig = q && (tests.length || q.tests) ? [q.tests, q.testing, q.halted, ...tests.map(j => [j.id, j.phase, Math.round(j.fraction * 100), j.until, j.message])].join() : '';
    if (GT.data && sig !== GT.sig) gtSoon();
    GT.sig = sig;
  },
  key(e) {
    if (!GT.player) return;
    const step = { ArrowLeft: -5, ArrowRight: 5, ',': -.5, '.': .5 }[e.key];
    if (e.key === ' ') { e.preventDefault(); ACT.gtplay(); }
    else if (GT.mode === 'frames' && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) { e.preventDefault(); ACT.gtstep(e.key === 'ArrowLeft' ? -1 : 1); }
    else if (step) { e.preventDefault(); gtSeek(GT.player.el.currentTime + step); }
  },
});

ACT.gtnew = async () => {
  GT.busy++; render(true);
  try {
    const r = await Host.call('trialNew');
    if (r.id) { GT.id = r.id; go('truth/' + r.id); }
    await gtLoad();
    if (r.id && GT.view?.trial.id === r.id && GT.view.trial.truth) ACT.gtsync();
  } catch (e) { toast(esc(e.message)); }
  finally { GT.busy--; render(true); }
};
ACT.gtretry = () => { GT.error = ''; render(true); gtLoad(); };
ACT.gthow = () => modal(t('How to record'), `<div class="mb">${gtSteps()}<p class="note">${ic('info', 's')}<span>${t('Record with "Game Capture" (or "Window Capture") at the size of the game window: the dots only fit a picture that is exactly the game.')}</span></p><p class="note">${ic('folder', 's')}<span class="gtpath">${t('The truth files are in the server folder, in truth\\.')} ${esc(GT.data?.folders?.[0] || '')}</span></p></div>`, 560);
/* another truth file: the offset is looked for again */
async function gtTruth(file) {
  const id = GT.id, before = GT.view.trial.truth;
  await gtView('trialTruth', { id, file });
  if (GT.id === id && GT.view?.trial.truth && GT.view.trial.truth !== before) ACT.gtsync();
}
ACT.gttruth = x => x && gtTruth(x);
ACT.gtfile = () => gtTruth('');
ACT.gtoff = x => gtView('trialOffset', { id: GT.id, offset: Math.round((GT.view.trial.offset + +x) * 100) / 100 });
ACT.gtuse = () => gtView('trialOffset', { id: GT.id, offset: GT.view.trial.found });
ACT.gtsync = async () => {
  const id = GT.id;
  if (GT.sync[id] !== undefined) return;
  GT.sync[id] = 0;
  gtAlignNow();
  try {
    const r = await Host.call('trialSync', { id });
    if (GT.view?.trial.id === id) { GT.view = r.view; gtDraw(true); }
    if (r.sure) toast(t('Offset found from the movement: {0} s', gtSec(r.found)), Math.abs(r.found - r.before) > .001 ? () => gtView('trialOffset', { id, offset: r.before }) : null);
    else toast(r.found === null ? t('The movement could not tell the offset: move it by hand.') : t('Not sure of the offset ({0} s): check it by eye.', gtSec(r.found)));
    GT.data = await Host.call('trialData');
  } catch (e) { toast(esc(e.message)); }
  finally {
    delete GT.sync[id];
    if (R.page === 'truth') render(true);
  }
};
ACT.gtdots = () => { GT.dots = !GT.dots; gtAlignNow(); gtDraw(true); };
ACT.gtmode = x => {
  GT.mode = x;
  GT.frame = null;
  if (x === 'frames' && GT.player) {
    GT.player.pause();
    const times = gtFrames(), now = GT.player.el.currentTime;
    if (times.length) gtSeek(times.reduce((best, v) => Math.abs(v - now) < Math.abs(best - now) ? v : best, times[0]));
  }
  render(true);
  gtDraw(true);
};
ACT.gtai = x => { GT.ai = x; GT.frame = null; $('.tframes').innerHTML = gtFrameBar(); gtDraw(true); };
ACT.gtstep = x => {
  if (!GT.player) return;
  GT.player.pause();
  const times = gtFrames(), now = GT.player.el.currentTime;
  const next = +x > 0 ? times.find(v => v > now + .2) : times.findLast(v => v < now - .2);
  if (next !== undefined) gtSeek(next);
};
ACT.gtplay = () => { const v = GT.player?.el; if (v) v.paused ? GT.player.play() : GT.player.pause(); };
ACT.gtslide = value => gtSeek(+value);
ACT.gtjump = x => { gtSeek(+x); $('.tplayer')?.scrollIntoView({ behavior: 'smooth', block: 'center' }); };
ACT.gtpair = x => { GT.pair = x; $('.tdiff').innerHTML = gtDiffs(); };
ACT.gtrun = async (ai, g, e, fresh) => {
  const a = gtDef(ai);
  if (!a) return;
  if (a.kind === 'gemini' && !await confirmPaid(t('Read this recording with {0}?', a.name), t('About {0}.', toks(gtCost())), t('Read now'))) return;
  if (a.kind === 'gemini' && !fresh && !await gtEnough(ai)) return;
  const r = await gtView('trialRun', { id: GT.id, ai, fresh: !!fresh });
  if (r?.prompt) { GT.request = r.prompt; toast(t('The package is ready and the request was copied: paste it into Claude Code.')); }
};
/* a partial reading from the first frame again: what was read of it is thrown away */
ACT.gtfresh = ai => {
  const v = modal(t('Start over?'), `<div class="mb"><p>${t('What {0} has read of this recording is thrown away, and it reads from the start.', esc(gtName(ai)))}</p></div>` +
    `<footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="gtyes">${t('Start over')}</button></footer>`, 460);
  $('#gtyes', v).onclick = () => { v.end(); ACT.gtrun(ai, null, null, true); };
};
/* a reading of the recording: a triage and the fights, as a video of the list */
const gtCost = () => { const n = tokensFor(GT.view.trial.duration, config().step); return n.input + n.output; };
ACT.gtcopy = () => copy(t('Read the file {0} and do what it asks. Read only the files of that folder.', GT.view.pack + '\\request.md'), t('The request was copied: paste it into Claude Code.'));
ACT.gtimport = async () => { await gtView('trialImport', { id: GT.id }); };
ACT.gtstop = ai => gtView('trialStop', { id: GT.id, ai });
ACT.gtresume = () => gtView('trialResume', {});
ACT.gtfolder = () => Host.call('trialFolder', { id: GT.id }).catch(e => toast(esc(e.message)));
ACT.gtdel = () => {
  const x = gtTrial();
  if (!x) return;
  const v = modal(t('Delete this test?'), `<div class="mb"><p>${t('Its readings and copies are deleted. Your recording and the truth file of the server stay where they are.')}</p></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="gtyes">${t('Delete')}</button></footer>`, 460);
  $('#gtyes', v).onclick = async () => {
    v.end();
    gtKill();
    GT.view = null;
    GT.id = '';
    let deleted = false;
    try { await Host.call('trialDelete', { id: x.id }); deleted = true; } catch (e) { toast(esc(e.message)); }
    go('truth');
    await gtLoad();
    if (deleted) toast(t('The test was deleted.'), () => Host.call('trialRestore', { id: x.id })
      .then(async () => { GT.id = x.id; go('truth'); await gtLoad(); toast(t('Undone.')); }).catch(e => toast(esc(e.message))));
  };
};

Host.on('trialSync', d => { if (GT.sync[d.id] !== undefined) { GT.sync[d.id] = d.fraction; if (d.id === GT.id) gtAlignNow(); } });
Host.on('testDone', d => {
  if (d.problem) toast(`${esc(d.title)} (${esc(d.name)}): ${esc(d.problem)}`);
  else toast(`${esc(d.title)}: ${t('{0} has read it', esc(d.name))}`, R.page === 'truth' ? null : () => go('truth/' + d.id), t('See'));
  if (GT.data) gtSoon();
});
