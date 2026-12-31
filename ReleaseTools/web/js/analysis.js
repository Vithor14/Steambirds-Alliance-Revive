/* one video: what is on screen, second by second (from the prototype's s-analysis.js). The line is in timeline.js. */
const AN = { id: null, data: null, view: null, species: new Map(), ok: new Set(), t: 0, sel: null, pin: null, only: false, z: 1, mode: 'line', play: false, tick: 0, player: null, playerOk: false, playerError: null, loading: null, reload: 0, error: '' };

const fidx = q => Math.max(0, Math.min(AN.view.frames.length - 1, Math.floor(q / AN.view.step + 1e-6)));
const frame = () => AN.view.frames[fidx(AN.t)];
const sp = i => AN.species.get(String(i).toLowerCase());
const isOk = i => AN.ok.has(String(i).toLowerCase());
const U = i => unit(i) || { id: i, n: i === '?' ? t('Unknown') : '', k: 'armed', p: [], pic: '', half: .6, art: '' };
const ptU = (i, s, n) => pt(unit(i), s, n);
// Units with the same name show what tells their ids apart under the name.
const labS = s => {
  const name = `<span class="trunc nm ${s.mono ? 'mono' : ''}">${esc(s.lab || (s.i === '?' ? t('Unknown') : s.i))}</span>`;
  return s.suf ? `<span class="two">${name}<span class="suf trunc">${esc(s.suf)}</span></span>` : name;
};
const labH = s => `${esc(s.lab || (s.i === '?' ? t('Unknown') : s.i))}${s.suf ? ` <span class="suf">${esc(s.suf)}</span>` : ''}`;
const surew = c => c >= 90 ? t('high certainty') : c >= 70 ? t('good certainty') : c >= 62 ? t('medium certainty') : t('low certainty');

/* ---- loading ---- */
function resetAnalysis(id) {
  killPlayer();
  clearInterval(AN.tick);
  Object.assign(AN, { id, data: null, view: null, species: new Map(), ok: new Set(), t: 0, sel: null, pin: null, z: 1, only: false, mode: 'line', play: false, playerError: null, playerOk: false, error: '' });
}

function setReading(data) {
  AN.data = data;
  AN.view = data.view && data.view.frames.length ? data.view : null;
  AN.species = new Map((AN.view?.species || []).map(s => [s.i.toLowerCase(), s]));
  AN.ok = new Set((AN.view?.ok || []).map(i => i.toLowerCase()));
}

// The second a link asked for, and the unit it came for.
const takeT = () => {
  if (R.q.t === undefined || !AN.view) return false;
  AN.t = Math.max(0, Math.min(+R.q.t || 0, AN.view.duration - .5));
  if (R.q.u) AN.sel = R.q.u;
  delete R.q.t;
  delete R.q.u;
  return true;
};

async function loadReading(quiet) {
  const id = R.arg;
  if (AN.loading === id) return;
  AN.loading = id;
  try {
    await Promise.all([loadVideos(), loadUnits()]);
    const data = await Host.call('readingGet', { id });
    if (R.page !== 'video' || R.arg !== id || AN.id !== id) return;
    setReading(data);
    if (!takeT() && !AN.t && AN.view) { const f = AN.view.frames.find(x => x.n > 2) || AN.view.frames.find(x => x.n); AN.t = f ? f.t : 0; }
    if (quiet && $('.an') && AN.view) redraw(); else render(true);
  } catch (e) {
    AN.error = e.message;
    if (R.page === 'video' && R.arg === id) render(true);
  } finally {
    AN.loading = null;
  }
}

/* ---- the drawing of the moment ---- */
const looksIn = s => AN.view.looks.filter(q => q >= s.a - .01 && q < s.b - .01).length;
function lookLine(s) {
  if (!AN.view.looks.length) return '';   // a reading made by hand has no triage, so there were no jumps
  const n = looksIn(s), m = Math.ceil((s.b - s.a) / AN.view.step);
  return n === 0 ? t('The jump went over it: none of its frames was looked at.')
    : n >= m ? tn(n, '{0} frame looked at, only to know what it is.', '{0} frames looked at, only to know what it is.')
      : t('It looked at {0} instead of {1}.', tn(n, '{0} frame', '{0} frames'), nf(m));
}
const sceneOf = f => AN.view.scenes.find(q => f.t >= q.a && f.t < q.b);
const mobW = u => Math.max(42, Math.min(250, (u.half || .6) * 2 * 54)) / 1280 * 100 * 1.08;
// The plane clicked in the drawing, while the frame and the selected unit are still its own: it can be corrected alone.
const pinned = g => {
  const p = AN.pin;
  return p && p.i === g.i && AN.sel === g.i && p.t === frame().t && g.p.some(([x, y]) => x === p.x && y === p.y) ? p : null;
};

function sceneBox(f) {
  const s = sceneOf(f);
  if (f.off && !f.g.length) return `<div class="scene hatch off"><div>${ic('map')}<h3>${t('{0}: skipped zone', esc(place(f.pl).name))}</h3><p>${t('From {0} to {1} the reading leaves this place out, as set in Zones.', dur(s.a), dur(s.b))}</p><button class="btn sm" data-act="unskip" data-x="${s.a}">${ic('unit', 's')}${t('Read it anyway')}</button></div></div>`;
  if (f.s !== 'luta') {
    const off = skipped(f.s), text = f.x?.[0] || s?.x;
    return `<div class="scene hatch off"><div>${ic(SCENE[f.s][1])}<h3>${off ? t('{0}: skipped stretch', t(SCENE[f.s][0])) : t(SCENE[f.s][0])}</h3>` +
      `<p>${text ? t('It read {0}.', `<q>${esc(text)}</q>`) + ' ' : ''}${off ? t('From {0} to {1} there is no fight.', dur(s.a), dur(s.b)) + ' ' + lookLine(s) : t('This kind of scene is not being skipped.')}</p>` +
      `<button class="btn sm" data-act="unskip" data-x="${s.a}">${ic('unit', 's')}${t('This is a fight: read it')}</button></div></div>`;
  }
  if (f.nr && !f.g.length) return `<div class="scene hatch off"><div>${ic('clock')}<h3>${t('Not read yet')}</h3><p>${t('The queue reads this stretch later.')}</p></div></div>`;
  const sel = AN.sel && f.g.some(g => g.i === AN.sel);
  const mobs = [...f.g].sort((a, b) => mobW(U(b.i)) - mobW(U(a.i))).flatMap(g => {
    const u = U(g.i), look = sp(g.i), tags = [], pin = pinned(g);
    return g.p.map(([x, y]) => {
      const tag = !tags.some(([a, b]) => Math.hypot(a - x, (b - y) * .5625) < .1) && tags.push([x, y]);
      const rot = Math.atan2((.5 - x) * 1.93, -(.5 - y)) * 180 / Math.PI;   // the pictures face up; turn them to the plane
      return `<button class="mob ${AN.sel === g.i ? 'on' : ''} ${pin && pin.x === x && pin.y === y ? 'pin' : ''} ${g.d && !isOk(g.i) ? 'dbt' : ''}" data-act="sel" data-x="${esc(g.i)}" data-p="${x},${y}" style="left:${x * 100}%;top:${y * 100}%;--w:${mobW(u).toFixed(2)}cqw;--k:var(--c${look?.col || 0})" aria-label="${esc(uname(u))}" title="${esc(uname(u))}">` +
        (u.pic ? `<i class="pt img bare" style="--s:var(--w);--img:url('${u.pic}');transform:rotate(${rot.toFixed(0)}deg)"></i>` : `<i class="pt unk" style="--s:var(--w)">?</i>`) +
        `${tag ? `<b class="num">${look?.no || ''}</b>` : ''}</button>`;
    });
  }).join('');
  return `<div class="scene ${sel ? 'has-sel' : ''} ${f.g.some(g => pinned(g)) ? 'has-pin' : ''}" style="${bgStyle(f.pl)};background-position:${50 + 30 * Math.sin(f.t / 37)}% ${50 + 34 * Math.cos(f.t / 29)}%"><span class="me" title="${t("The player's plane, always in the middle")}"></span>${mobs}${f.g.length ? '' : `<p class="none">${t('No enemy in this frame')}</p>`}</div>`;
}

function videoBox() {
  const v = AN.data.video;
  return `<div class="ytbox" id="ytbox">${v.file ? '' : `<span class="thumb" style="height:100%;aspect-ratio:auto;border-radius:0;${bgStyle(AN.view.top)}"><img alt="" src="https://i.ytimg.com/vi/${esc(AN.id)}/hqdefault.jpg"></span>`}</div>`;
}

/* ---- the panel of this frame ---- */
function unitRow(g) {
  const look = sp(g.i), ok = isOk(g.i), n = g.p.length, doubt = g.d && !ok, name = esc(uname(U(g.i)));
  const how = ok ? `<span class="st good">${ic('ok', 's')}${t('confirmed')}</span>`
    : g.you === n ? `<span class="st good">${ic('ok', 's')}${t('corrected by you')}</span>`
    : g.you ? `<span class="st good">${ic('ok', 's')}${t('{0} of {1} by you', g.you, n)}</span>`
    : g.h === 'nome' ? `<span class="st">${ic('txt', 's')}${n > 1 && g.rd < n ? t('name read on {0} of {1}', g.rd, n) : t('name read')}</span>`
    : g.h === 'fala' ? `<span class="st">${ic('txt', 's')}${t('by what it said')}</span>`
    : `<span class="st ${doubt || g.c < 62 ? 'warn' : ''}">${ic('eye', 's')}${g.near ? t('name read a frame away') : t('by its look')}</span>`;
  return `<div class="urow ${AN.sel === g.i ? 'on' : ''}" data-act="sel" data-x="${esc(g.i)}" style="--k:var(--c${look?.col || 0})"><b class="no num">${look?.no || ''}</b>${ptU(g.i, 44)}<div class="w"><div class="a">${labS(look || { i: g.i, lab: uname(U(g.i)) })}<span class="num x">×${n}</span></div><div class="b">${how}${ok || g.you === n ? '' : `<span class="muted num" title="${surew(g.c)}">${g.c}%</span>`}</div></div>` +
    `<span class="acts"><button class="btn icon sm ghost" data-act="okU" data-x="${esc(g.i)}" title="${t('Right (Enter)')}" aria-label="${t('Confirm {0}', name)}">${ic('ok', 's')}</button><button class="btn icon sm ghost" data-act="swapU" data-pop data-x="${esc(g.i)}" title="${t('Swap for another (T)')}" aria-label="${t('Swap {0}', name)}">${ic('swap', 's')}</button><button class="btn icon sm ghost" data-act="delU" data-x="${esc(g.i)}" title="${t('Not here (X)')}" aria-label="${t('Take {0} off this frame', name)}">${ic('x', 's')}</button></span></div>` +
    (AN.sel === g.i && n > 1 ? oneRow(g, look) : '');
}

/* under the selected unit, when the frame has more than one of it: what can be done to the clicked plane alone */
function oneRow(g, look) {
  if (!pinned(g)) return `<p class="onep faint">${t('To correct only one of them, click it in the drawing.')}</p>`;
  const x = esc(g.i);
  return `<div class="onep" style="--k:var(--c${look?.col || 0})"><span>${t('Only the one you clicked')}</span><button class="btn sm" data-act="swapOne" data-pop data-x="${x}">${ic('swap', 's')}${t('Swap…')}</button><button class="btn sm" data-act="delOne" data-x="${x}">${ic('x', 's')}${t('Not here')}</button></div>`;
}

/* with a reading by hand: what it has at this moment, and what the AI missed or added */
function truthPanel(f) {
  if (!AN.data.truth) return '';
  const h = AN.data.truth.find(q => Math.abs(q.t - f.t) <= AN.view.step / 2);
  if (!h) return '';
  if (h.s !== 'luta') return `<section class="truth"><h3>${t('By hand, this frame')}</h3><p class="muted">${t(SCENE[h.s]?.[0] || h.s)}</p></section>`;
  const mine = new Set(f.g.map(g => g.i.toLowerCase())), his = new Set(h.u.map(i => i.toLowerCase()));
  const extra = f.g.filter(g => !his.has(g.i.toLowerCase()));
  const chip = (i, cls) => `<span class="tru ${cls}">${ptU(i, 26)}<span class="trunc">${esc(uname(U(i)))}</span></span>`;
  return `<section class="truth"><h3>${t('By hand, this frame')}</h3><div class="chips">${h.u.map(i => chip(i, mine.has(i.toLowerCase()) ? 'hit' : 'miss')).join('') || `<span class="muted">${t('No enemy')}</span>`}</div>` +
    `${extra.length ? `<p class="muted">${t('Only the AI: {0}', extra.map(g => esc(uname(U(g.i)))).join(', '))}</p>` : ''}</section>`;
}

function doubtBox(q) {
  const u = U(q.i), opts = (q.alt || [q.i]).map(U).slice(0, 3), two = opts.length > 1, same = opts.every(o => o.art === u.art), both = q.ids.length > 1;
  const name = o => esc(uname(o)), ids = esc(q.ids.join(',')), look = sp(q.i);
  const title = q.i === '?' && !two ? t('Which unit is this?') : two ? t('{0}?', opts.map(name).join(` ${t('or')} `)) : t('Is it {0}?', name(u));
  const why = q.clash && two ? t('The name on screen says {0}, but the photo looks like {1}.', name(u), opts.filter(o => o.id !== u.id).map(name).join(` ${t('or')} `))
    : two ? (same ? t('Same photo, and the name did not show up.') : t('Look-alike photos, and the name did not show up.')) : q.i === '?' ? t('The AI did not recognise the photo.') : t('The AI was not sure of the photo.');
  const where = both ? t('It said {0}.', q.ids.map((id, k) => t('{0} in {1}', name(U(id)), tn(q.counts[k], '{0} frame', '{0} frames'))).join(` ${t('and')} `))
    : tn(q.counts[0], '{0} frame.', '{0} frames.');
  const buttons = two
    ? opts.map(o => `<button class="btn sm" data-act="answer" data-x="${ids}|${esc(o.id)}">${both ? t('Only {0}', name(o)) : name(o)}${!both && o.id === q.i ? `<span class="gs">${t('its guess')}</span>` : ''}</button>`).join('') +
      (both ? `<button class="btn sm" data-act="answer" data-x="${ids}|=">${t('Both, as it said')}</button>` : '')
    : (q.i === '?' ? '' : `<button class="btn sm" data-act="answer" data-x="${esc(q.i)}|${esc(q.i)}">${ic('ok', 's')}${t('It is')}</button>`) +
      `<button class="btn sm" data-act="swapU" data-pop data-x="${esc(q.i)}">${q.i === '?' ? t('Choose the unit…') : t('It is another…')}</button>`;
  return `<div class="dbtc"><button class="go" data-act="seek" data-x="${q.first}" title="${t('See the frame')}">${ptU(q.i, 40)}</button><div><b>${title}</b>${look?.suf ? ` <span class="suf">${esc(look.suf)}</span>` : ''}` +
    `<p class="muted">${why} ${where} <button class="lk num" data-act="seek" data-x="${q.first}">${t('First at {0}', dur(q.first))}</button></p><div class="chips">${buttons}</div></div></div>`;
}

function doneBox() {
  const v = AN.view;
  if (!v.complete && v.source !== 'claude') return `<section class="done">${ic('clock')}<div><h3>${t('The reading is not finished')}</h3><p class="muted">${t('{0} of fights still to read. The queue does it.', hm(v.unread))}</p></div></section>`;
  if (v.checked) return `<section class="done">${ic('flag')}<div><h3>${t('Checked')}</h3><p class="muted">${t('You already checked this video.')}</p></div></section>`;
  return `<section class="done">${ic('ok')}<div><h3>${t('No doubt left')}</h3><p class="muted">${t('Check the frames you want and close the video.')}</p><button class="btn sm pri" data-act="closeV">${ic('flag', 's')}${t('Mark as checked')}</button></div></section>`;
}

function nowPanel(f) {
  const v = AN.view, need = v.need, total = f.n, types = f.g.length;
  const off = f.off && !f.g.length;
  const what = off ? t('Skipped zone') : f.s !== 'luta' ? `${t(SCENE[f.s][0])}${skipped(f.s) ? ', ' + t('skipped') : ''}`
    : total ? t('{0} of {1}', tn(total, '{0} enemy', '{0} enemies'), tn(types, '{0} kind', '{0} kinds')) : f.nr ? t('Not read yet') : t('No enemy');
  return `<div class="insp now"><header><div><h2 class="num">${dur(f.t)}</h2><p class="muted">${what}</p></div>${f.s === 'luta' ? zn(f.pl) : `<span class="tag">${ic(SCENE[f.s][1], 's')}${t(SCENE[f.s][0])}</span>`}</header>` +
    (f.s === 'luta' && !off ? `<div class="urows">${f.g.map(unitRow).join('')}<button class="add" data-act="addU" data-pop>${ic('plus', 's')}${t('A unit is missing in this frame')}</button></div>` : '') +
    (f.x?.length ? `<section><h3>${t('Written on screen')}</h3>${f.x.map((x, i) => `<p class="quote">${esc(x)}${f.who?.[i]?.length ? ` <span class="faint">${t('a line of {0}', f.who[i].map(id => esc(uname(U(id)))).join(` ${t('or')} `))}</span>` : ''}</p>`).join('')}</section>` : '') +
    truthPanel(f) +
    (need.length ? `<section class="doubts"><h3>${tn(need.length, '{0} doubt in this video', '{0} doubts in this video')}</h3><p class="muted">${t('One answer counts for every frame with the same doubt.')}</p>${need.slice(0, 4).map(doubtBox).join('')}${need.length > 4 ? `<p class="muted">${t('and {0} more after these', need.length - 4)}</p>` : ''}</section>` : doneBox()) +
    (v.warnings.length ? `<section>${v.warnings.map(w => `<p class="note">${ic('warn', 's')}<span>${esc(w)}</span></p>`).join('')}</section>` : '') +
    (v.usage?.requests ? `<section><p class="faint num">${t('This reading: {0} sent and {1} received, in {2}.', toks(v.usage.inputTokens), toks(v.usage.outputTokens), tn(v.usage.requests, '{0} request', '{0} requests'))}</p></section>` : '') +
    '</div>';
}

/* ---- the transport bar ---- */
const trans = () => {
  const v = AN.view;
  return `<div class="trans"><button class="btn icon sm ghost" data-act="dprev" title="${t('Previous doubt (Shift+D)')}" aria-label="${t('Previous doubt')}">${ic('prevd')}</button><button class="btn icon sm ghost" data-act="fprev" title="${t('Previous frame (←)')}" aria-label="${t('Previous frame')}">${ic('prev')}</button><button class="btn icon play" data-act="play" title="${t('Play (space)')}" aria-label="${t('Play or pause')}">${ic(AN.play ? 'pause' : 'play')}</button><button class="btn icon sm ghost" data-act="fnext" title="${t('Next frame (→)')}" aria-label="${t('Next frame')}">${ic('next')}</button><button class="btn icon sm ghost" data-act="dnext" title="${t('Next doubt (D)')}" aria-label="${t('Next doubt')}">${ic('nextd')}</button><span class="num ck"><b class="clock">${dur(AN.t)}</b> <span class="muted">/ ${dur(v.duration)}</span></span>` +
    `<span class="grow"></span>${v.skip ? `<button class="tgl" role="switch" aria-checked="${AN.only}" data-act="only" title="${t('Hides what was skipped')}"><i></i>${t('Only the fights')}<span class="muted num">${t('skipped {0}', hm(v.skip))}</span></button>` : ''}<div class="seg"><button data-act="aview" data-x="line" aria-pressed="${AN.mode === 'line'}">${t('Timeline')}</button><button data-act="aview" data-x="times" aria-pressed="${AN.mode === 'times'}">${t('Times')} <span class="num muted">${v.species.length}</span></button></div><span class="zoomer" ${AN.mode === 'line' ? '' : 'hidden'}><button class="btn icon sm ghost" data-act="z" data-x="-1" title="${t('Zoom out')}" aria-label="${t('Zoom out')}" ${AN.z <= 1 ? 'disabled' : ''}>${ic('minus', 's')}</button><button class="btn icon sm ghost" data-act="z" data-x="1" title="${t('Zoom in')}" aria-label="${t('Zoom in')}" ${AN.z >= 8 ? 'disabled' : ''}>${ic('plus', 's')}</button></span></div>`;
};

/* what changes with a correction or a setting, without drawing the player again */
function redraw() {
  if (R.page !== 'video' || !AN.view || !$('.an')) return;
  topBar();
  const f = frame(), line = $('.an .tl'), was = [line.dataset.keep, line.scrollTop, line.scrollLeft], side = $('.an .r'), y = side.scrollTop;
  $('#scenebox').innerHTML = sceneBox(f);
  $('.an .trans').outerHTML = trans();
  line.outerHTML = lower();
  const now = $('.an .tl');
  if (now.dataset.keep === was[0]) { now.scrollTop = was[1]; now.scrollLeft = was[2]; }
  side.innerHTML = closer() + nowPanel(f);
  side.scrollTop = y;
  wireTl();
  here();
  movePh();
}

function frameChange() {
  const f = frame(), box = $('#scenebox'), side = $('.an .r');
  if (box) box.innerHTML = sceneBox(f);
  if (side) { const y = side.scrollTop; side.innerHTML = closer() + nowPanel(f); side.scrollTop = y; }
  here();
}

/* ---- moving in time ---- */
/* AN.t is on the frames' clock; the picture the AI saw of a frame comes later in the video (Reading.PictureLate) */
const late = () => AN.view?.late || 0;
const picAt = q => q + late();
const offAt = q => { const s = AN.only && AN.view.scenes.find(z => q >= z.a && q < z.b); return s && isSkipped(s) ? s : null; };
const land = (q, d) => { for (let s = offAt(q); s; s = offAt(q)) q = d > 0 ? s.b : s.a - 1; return q >= 0 && q < AN.view.duration ? q : null; };

function seek(q, fromPlayer) {
  if (!AN.view) return;
  q = Math.max(0, Math.min(AN.view.duration - .5, q));
  const same = fidx(q) === fidx(AN.t);
  AN.t = fromPlayer ? q : AN.view.frames[fidx(q)].t;
  if (!fromPlayer) AN.player?.seek(picAt(AN.t));
  if (!same) frameChange();
  movePh();
}
const stepT = d => { const q = land(AN.t + d * AN.view.step, d); if (q !== null) seek(q); };
const nextDoubt = d => {
  const times = [...new Set(AN.view.need.flatMap(q => q.ids).flatMap(i => sp(i)?.dt || []))].sort((a, b) => a - b);
  if (!times.length) return toast(t('This video has no doubt left.'));
  seek(d > 0 ? times.find(x => x > AN.t + .1) ?? times[0] : [...times].reverse().find(x => x < AN.t - .1) ?? times[times.length - 1]);
};

/* ---- the player ---- */
function onPlayer(m) {
  if (R.page !== 'video' || !AN.view) return;
  if (m.type === 'ready') { AN.playerOk = true; $('#ytbox')?.classList.add('live'); }
  else if (m.type === 'state') {
    AN.play = m.playing;
    setPlay();
    if (document.activeElement === AN.player?.el) AN.player.el.blur();   // so the keys keep working
  } else if (m.type === 'time') {
    const at = Math.max(0, m.t - late()), q = land(at, 1);
    if (q === null) AN.player.pause();
    else if (q > at + 1) AN.player.seek(picAt(q));
    else seek(at, true);
  } else if (m.type === 'error') { AN.playerError = m.code; killPlayer(); fallback(m.code); }
}

function fallback(code) {
  const box = $('#ytbox');
  if (!box || $('.ytb', box)) return;
  const why = code === 100 ? t('The video was removed or is private.') : code === 101 || code === 150 ? t('Its owner does not let it play outside YouTube.')
    : code === 'file' ? t('This file cannot be played here (MKV often cannot): open it with your player.') : '';
  const button = AN.data.video.file ? `<button class="ytb" data-act="vopen" data-x="${esc(AN.id)}">${ic('play')}${t('Open the file')}</button>` : `<button class="ytb" data-act="openYt">${ic('play')}${t('See this second on YouTube')}</button>`;
  box.insertAdjacentHTML('beforeend', (why ? `<p class="ytwhy">${why}</p>` : '') + button);
}

function mountPlayer() {
  const box = $('#ytbox');
  if (!box || AN.player) return;
  if (AN.playerError !== null) return fallback(AN.playerError);
  if (AN.data.video.file) {
    if (!AN.data.file) return fallback('file');
    AN.player = filePlayer(box, onPlayer);
    AN.player.load(AN.data.file, picAt(AN.t));
  } else {
    AN.player = youtubePlayer(box, onPlayer);
    AN.player.load(AN.id, picAt(AN.t));
    const mine = AN.player;
    setTimeout(() => { if (AN.player === mine && !AN.playerOk) fallback(); }, 9000);
  }
}
function killPlayer() {
  AN.player?.destroy();
  AN.player = null;
  AN.playerOk = false;
  $('#ytbox')?.classList.remove('live');
}

function setPlay() {
  const b = $('[data-act=play]');
  if (b) b.innerHTML = ic(AN.play ? 'pause' : 'play');
  clearInterval(AN.tick);
  // With no player, the drawing steps through the video by itself.
  if (AN.play && !(AN.player && AN.playerOk)) AN.tick = setInterval(() => {
    if (R.page !== 'video' || !AN.view) return clearInterval(AN.tick);
    const q = land(AN.t + 1, 1);
    if (q === null || q >= AN.view.duration - 1) { AN.play = false; setPlay(); }
    if (q !== null) seek(q, true);
  }, 250);
}

/* ---- actions ---- */
ACT.jump = x => {
  const [id, q, u] = x.split('|');
  if (R.page === 'video' && AN.id === id && AN.view) { AN.mode = 'line'; if (u) AN.sel = u; redraw(); seek(+q); }
  else go('video/' + id, u ? { t: q, u } : { t: q });
};
ACT.seek = x => seek(+x);
ACT.seekS = (x, g, e) => { if (!e.detail) seek(+x); };   // with the mouse, the line already moved there
ACT.fnext = () => stepT(1);
ACT.fprev = () => stepT(-1);
ACT.dnext = () => nextDoubt(1);
ACT.dprev = () => nextDoubt(-1);
ACT.play = () => {
  AN.play = !AN.play;
  if (AN.player && AN.playerOk) AN.play ? AN.player.play() : AN.player.pause();
  setPlay();
};
ACT.only = () => {
  AN.only = !AN.only;
  const q = land(AN.t, 1), moved = q !== null && q !== AN.t;
  if (moved) AN.t = q;
  redraw();
  if (moved) AN.player?.seek(picAt(AN.t));
};
ACT.aview = x => { AN.mode = x; redraw(); };
ACT.z = x => { AN.z = Math.max(1, Math.min(8, x > 0 ? AN.z * 2 : AN.z / 2)); redraw(); };
ACT.sel = (x, g, e, force) => {
  // A plane of the drawing is also pointed at: a second click on that same one lets go, another one of the unit moves to it.
  const p = g?.dataset.p?.split(',').map(Number), pin = p ? { i: x, t: frame().t, x: p[0], y: p[1] } : null;
  const again = AN.sel === x && !force && (!pin || (AN.pin?.t === pin.t && AN.pin.x === pin.x && AN.pin.y === pin.y));
  AN.sel = again ? null : x;
  AN.pin = again ? null : pin;
  let moved = false;
  if (AN.sel && !frame().g.some(q => q.i === x) && g?.classList.contains('lab')) {
    const s = sp(x);
    AN.t = s.t.find(q => q >= AN.t) ?? s.t[0];
    moved = true;
  }
  redraw();
  if (moved) AN.player?.seek(picAt(AN.t));
};

/* a correction: the program saves it and sends the reading again; the notice undoes it */
async function edit(args, message) {
  const id = AN.id;
  try {
    const r = await Host.call('readingEdit', { id, ...args });
    if (AN.id === id) { setReading(r.data); redraw(); }
    staleFixes();
    loadVideos(true);
    if (message) toast(message, async () => {
      try {
        const data = await Host.call('readingUndo', { id, batch: r.batch });
        if (AN.id === id) { setReading(data); redraw(); }
        staleFixes();
        loadVideos(true);
      } catch (e) { toast(esc(e.message)); }
    });
  } catch (e) { toast(esc(e.message)); }
}
ACT.okU = x => { const s = sp(x); if (s) edit({ op: 'ok', units: [x] }, tn(s.t.length, '{1}: confirmed in {0} frame', '{1}: confirmed in {0} frames').replace('{1}', esc(uname(U(x))))); };
ACT.answer = x => {
  const [list, choice] = x.split('|');
  edit({ op: 'answer', ids: list.split(','), choice }, choice === '=' ? t('Noted: both are in the video.') : t('Noted: it is {0}. It counts for every frame with this doubt.', esc(uname(U(choice)))));
};
ACT.delU = x => {
  const f = frame(), name = esc(uname(U(x)));
  if (!f.g.some(g => g.i === x)) return;
  AN.sel = null;
  edit({ op: 'remove', unit: x, t: f.t }, t('{0} left the frame at {1}', name, dur(f.t)));
};
/* a reading made by hand, or one two AIs took part in, counts for no AI */
ACT.closeV = () => edit({ op: 'close' }, AN.view.source === 'claude' || AN.view.model.includes(' + ') ? t('Video checked.') : t('Video checked. What you corrected is counted for its AI.'));
ACT.unskip = x => {
  closePop();
  const s = AN.view.scenes.find(q => q.a === +x);
  if (!s) return;
  // A reading made by hand never goes back to the queue: the correction only changes what the stretch is.
  edit({ op: 'scene', a: s.a }, AN.view.source === 'claude' ? t('Noted: this stretch is a fight.')
    : tn(Math.ceil((s.b - s.a) / AN.view.step), '{0} frame goes back to the reading queue', '{0} frames go back to the reading queue'));
};
ACT.openYt = () => Host.call('link', { url: yt(AN.id, picAt(AN.t)) });
ACT.skipInfo = (x, g) => {
  const s = AN.view.scenes.find(q => q.a === +x);
  seek(+x);
  const at = $(`.scn [data-x="${x}"]`) || g;
  const why = s.off ? t('Zones leaves this place out of the reading.') : skipped(s.s) ? lookLine(s) : t('This kind of scene is not being skipped.');
  pop(at, `<h3 style="font-size:15px">${s.off ? esc(place(s.pl).name) : t(SCENE[s.s][0])}, ${t('{0} to {1}', dur(s.a), dur(s.b))}</h3><p class="muted" style="margin:5px 0 12px;font-size:13px">${s.x ? t('It read {0}.', `<q>${esc(s.x)}</q>`) + ' ' : ''}${why}</p><div class="chips"><button class="btn sm" data-act="unskip" data-x="${s.a}">${s.off ? t('Read it anyway') : t('This is a fight: read it')}</button></div>`, 312);
};
function skipHere() {
  const zones = AN.view.scenes.filter(q => q.off).reduce((n, q) => n + q.b - q.a, 0);
  const line = skipScenes();
  return zones ? line + ' ' + t('Of skipped zones, {0} are left out too.', `<b class="num">${hm(zones)}</b>`) : line;
}
function skipScenes() {
  const skip = AN.view.scenes.filter(q => skipped(q.s)).reduce((n, q) => n + q.b - q.a, 0);
  const looked = AN.view.scenes.filter(q => skipped(q.s)).reduce((n, q) => n + looksIn(q), 0);
  if (skip && !AN.view.looks.length) return t('In this video: {0} without a fight.', `<b class="num">${hm(skip)}</b>`);
  return skip ? t('In this video: {0} without a fight. It looks at {1} instead of {2}.', `<b class="num">${hm(skip)}</b>`, `<b class="num">${tn(looked, '{0} frame', '{0} frames')}</b>`, nf(Math.ceil(skip / AN.view.step))) : t('There is nothing to skip in this video.');
}

/* choosing a unit by its photo */
function picker(at, title, first, onPick, frames, like = t('Same photo'), not = null) {
  const here_ = frame().pl || AN.view.top, inPlace = (VD.units || []).filter(u => u.p.includes(here_) && u.k !== 'scenery' && u.id !== not), f0 = first.map(i => unit(i)).filter(Boolean);
  let all = true;
  const el = pop(at, `<h3 style="font-size:15px;margin-bottom:8px">${title}</h3><label class="field">${ic('find', 's')}<input placeholder="${t('Name in English or id')}" aria-label="${t('Search a unit')}"></label>${frames > 1 ? `<div class="seg" style="margin-top:8px;width:100%"><button aria-pressed="true" data-all="1" style="flex:1;justify-content:center">${t('In the {0} frames', frames)}</button><button aria-pressed="false" data-all="0" style="flex:1;justify-content:center">${t('Only this one')}</button></div>` : ''}<div class="pk"></div>`, 392);
  const input = $('input', el);
  const draw = () => {
    const q = fold(input.value), hit = u => !q || fold(u.n + ' ' + u.id).includes(q);
    // In each group the exact name comes first, then the names that start with what was typed: Enter takes the first.
    const rank = u => !q ? 0 : fold(uname(u)) === q || fold(u.id) === q ? 0 : fold(uname(u)).startsWith(q) ? 1 : 2, best = list => list.sort((x, y) => rank(x) - rank(y));
    const a = best(f0.filter(hit)), b = best(inPlace.filter(u => !f0.includes(u) && hit(u)));
    const c = q ? best((VD.units || []).filter(u => hit(u) && u.id !== not && !a.includes(u) && !b.includes(u))).slice(0, 16) : [];
    const names = new Map();
    [...a, ...b, ...c].forEach(u => names.set(uname(u), (names.get(uname(u)) || 0) + 1));
    const cell = u => `<button data-u="${esc(u.id)}" title="${esc(uname(u))} (${esc(u.id)})">${pt(u, 58)}<span class="trunc">${esc(uname(u))}</span>${u.n && names.get(u.n) > 1 ? `<span class="mono faint trunc">${esc(u.id)}</span>` : ''}</button>`;
    $('.pk', el).innerHTML = (a.length ? `<h4>${like}</h4><div>${a.map(cell).join('')}</div>` : '') + (b.length ? `<h4>${esc(place(here_).name)}</h4><div>${b.map(cell).join('')}</div>` : '') + (c.length ? `<h4>${t('Other places')}</h4><div>${c.map(cell).join('')}</div>` : '') || `<p class="muted" style="padding:14px 2px">${t('No unit with that name.')}</p>`;
  };
  el.addEventListener('click', e => {
    const s = e.target.closest('[data-all]');
    if (s) { all = s.dataset.all === '1'; $$('[data-all]', el).forEach(b => b.setAttribute('aria-pressed', b === s)); }
    const b = e.target.closest('[data-u]');
    if (b) { closePop(); onPick(b.dataset.u, all); }
  });
  input.oninput = draw;
  input.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); $('.pk button', el)?.click(); } };
  draw();
  const q = el.getBoundingClientRect();
  if (q.bottom > innerHeight - 12) el.style.top = Math.max(12, innerHeight - 12 - q.height) + 'px';
}
ACT.swapU = (x, g) => {
  const s = sp(x), box = g.getBoundingClientRect(), at = { getBoundingClientRect: () => box };
  if (!frame().g.some(q => q.i === x)) seek(s.dt[0] ?? s.t[0]);
  const f = frame(), u = U(x);
  const look = (s.alt || []).some(i => unit(i) && unit(i).art !== u.art) ? t('Look-alikes') : t('Same photo');
  picker(at, t('Swap {0} for…', esc(uname(u))), (s.alt || samePhoto(u).map(q => q.id)).filter(i => i !== x), (to, all) => {
    AN.sel = to;
    edit({ op: 'swap', from: x, to, ...(all ? {} : { t: f.t }) },
      all ? tn(s.t.length, '{1} became {2} in {0} frame', '{1} became {2} in {0} frames').replace('{1}', esc(uname(u))).replace('{2}', esc(uname(U(to))))
        : t('{0} became {1} at {2}', esc(uname(u)), esc(uname(U(to))), dur(f.t)));
  }, s.t.length, look, u.id);
};
/* one plane alone: the AI took two different units for the same one */
ACT.swapOne = (x, g) => {
  const s = sp(x), one = AN.pin, box = g.getBoundingClientRect(), at = { getBoundingClientRect: () => box };
  if (!s || !one) return;
  const u = U(x), look = (s.alt || []).some(i => unit(i) && unit(i).art !== u.art) ? t('Look-alikes') : t('Same photo');
  picker(at, t('Swap only this {0} for…', esc(uname(u))), (s.alt || samePhoto(u).map(q => q.id)).filter(i => i !== x), to => {
    AN.sel = to;
    AN.pin = { ...one, i: to };
    edit({ op: 'swapOne', from: x, to, t: one.t, x: one.x, y: one.y }, t('One {0} became {1} at {2}', esc(uname(u)), esc(uname(U(to))), dur(one.t)));
  }, 1, look, u.id);
};
ACT.delOne = x => {
  const one = AN.pin;
  if (!one) return;
  AN.sel = AN.pin = null;
  edit({ op: 'removeOne', unit: x, t: one.t, x: one.x, y: one.y }, t('One {0} left the frame at {1}', esc(uname(U(x))), dur(one.t)));
};
ACT.addU = (x, g) => {
  const q = frame().t;
  picker(g, t('Which unit is missing?'), [], to => { AN.sel = to; edit({ op: 'add', unit: to, t: q }, t('{0} entered the frame at {1}', esc(uname(U(to))), dur(q))); }, 1);
};

/* how the AI's own answer compares with the reading by hand */
ACT.acompare = () => {
  const c = AN.data.compare;
  if (!c) return;
  const pct = (a, b) => b ? nf(a / b * 100) + '%' : '—';
  // Two units with one name also show their id.
  const names = c.units.map(x => uname(U(x.i))), label = x => { const n = uname(U(x.i)); return names.filter(q => q === n).length > 1 ? `<span class="two"><span class="trunc">${esc(n)}</span><span class="suf trunc">${esc(x.i)}</span></span>` : `<span class="trunc">${esc(n)}</span>`; };
  const v = modal(t('Compared with the reading by hand'), `<div class="mb"><div class="facts"><div><b class="num">${pct(c.hits, c.reference)}</b><span>${t('of what is there, found')}</span></div><div><b class="num">${pct(c.hits, c.ai)}</b><span>${t('of what it said, right')}</span></div><div><b class="num">${pct(c.scenes, c.sceneFrames)}</b><span>${t('fight or not, right')}</span></div></div>` +
    `<p class="muted" style="margin:10px 0 6px">${t("The AI's own answer, before your corrections, in the {0} fight frames both readings have.", nf(c.frames))}</p>` +
    `<div class="cmp">${c.units.map(x => `<button data-s="${esc(x.i)}">${ptU(x.i, 34)}${label(x)}<span class="num">${t('found {0} of {1}', x.hit, x.reference)}</span><span class="num muted">${x.ai - x.hit ? t('+{0} that are not there', x.ai - x.hit) : ''}</span></button>`).join('')}</div></div>` +
    `<footer><span class="muted">${t('A click shows the first frame where they differ.')}</span><span class="grow"></span><button class="btn pri" data-close>${t('Close')}</button></footer>`, 620);
  v.addEventListener('click', e => {
    const b = e.target.closest('[data-s]');
    if (!b) return;
    const id = b.dataset.s.toLowerCase();
    const diff = AN.data.truth.find(h => {
      const f = AN.view.frames[fidx(h.t)];
      return !f.nr && h.s === 'luta' && h.u.some(i => i.toLowerCase() === id) !== f.g.some(g => g.i.toLowerCase() === id);
    });
    v.end();
    if (sp(id)) AN.sel = sp(id).i;
    redraw();
    if (diff) seek(diff.t);
  });
};

page('video', {
  name: 'Video',
  nav: 'videos',
  title: () => {
    const v = AN.data && AN.id === R.arg ? AN.data.video : VD.byId.get(R.arg);
    return `<div class="vt"><button class="btn icon ghost" data-go="videos" aria-label="${t('Back to Videos')}" title="${t('Back to Videos')}">${ic('prev')}</button><div style="min-width:0"><h1 class="trunc" style="font-size:18px">${esc(v ? vname(v) : '')}</h1>` +
      `<p class="sub trunc">${v ? (esc(v.channel || '') + vmeta(v) + (v.duration ? ' · ' + dur(v.duration) : '')).replace(/^ · /, '') : ''}${AN.view?.source === 'claude' ? ` · <span class="tag real">${t('by hand')}</span>` : AN.view?.model ? ' · ' + esc(AN.view.model) : ''}${AN.view?.gameVersion ? ' · ' + t('game {0}', esc(AN.view.gameVersion)) : ''}</p></div></div>`;
  },
  actions: () => `${AN.data?.compare ? `<button class="btn" data-act="acompare">${ic('diff')}<span class="lg">${t('Compare')}</span></button>` : ''}` +
    `<button class="btn ghost" data-act="skipCfg" data-pop title="${t('What to skip')}">${ic('skip')}<span class="lg">${t('Skip')}</span></button>` +
    `<button class="btn" data-act="closeup" ${AN.view ? '' : 'disabled'}>${ic('zoom')}<span class="lg">${t('Look closer')}</span></button>`,
  html() {
    if (AN.id !== R.arg) resetAnalysis(R.arg);
    const empty = (icon, text, buttons) => `<div class="page"><div class="empty soonpage">${ic(icon, icon === 'load' ? 'spin' : '')}<p>${text}</p><div class="chips">${buttons || ''}</div></div></div>`;
    const back = `<button class="btn" data-go="videos/${esc(R.arg)}">${t('Back to the list')}</button>`;
    if (AN.error) return empty('warn', esc(AN.error), back);
    if (!AN.data) return empty('load', t('Reading…'));
    if (!AN.view) return empty('film', t('This video has not been read yet.'), `<button class="btn pri" data-act="enq" data-x="${esc(R.arg)}">${ic('queue')}${t('Put in the queue')}</button>${back}`);
    const f = frame();
    return `<div class="an split"><div class="l"><div class="mon"><section><h4>${t('Video')}</h4>${videoBox()}</section><section><h4>${AN.view.source === 'claude' ? t('The reading by hand') : t('What the AI understood')}<span class="muted">${AN.view.source === 'claude' ? t('redrawn from the reading') : t('redrawn from its answer')}</span></h4><div id="scenebox">${sceneBox(f)}</div></section></div>` +
      `${trans()}${lower()}</div><aside class="r" data-keep="now" aria-label="${t('In this frame')}">${closer()}${nowPanel(f)}</aside></div>`;
  },
  patch() {
    if (!$('.an') || AN.id !== R.arg || !AN.view) return false;
    const moved = takeT();
    redraw();
    if (moved) AN.player?.seek(picAt(AN.t));
    return true;
  },
  after() {
    if (!AN.data && !AN.error) { loadReading(); return; }
    if (!AN.view) return;
    takeT();
    if (AN.player && !AN.player.el.isConnected) killPlayer();
    mountPlayer();
    wireTl();
    here();
    if (AN.mode === 'line') ruler(axis().X(AN.t));
  },
  leave() { killPlayer(); clearInterval(AN.tick); clearTimeout(AN.reload); resetAnalysis(null); },
  refresh() { if (AN.view) topBar(); },
  onQueue(before) {
    const q = VD.data?.state;
    if (!AN.id || !q || !(before.includes(AN.id) || beingRead(q).includes(AN.id))) return;
    clearTimeout(AN.reload);
    AN.reload = setTimeout(() => loadReading(true), 800);
  },
  key(e) {
    if (!AN.view) return;
    const k = e.key, g = frame().g;
    if (k === 'ArrowRight') { e.preventDefault(); ACT.fnext(); }
    else if (k === 'ArrowLeft') { e.preventDefault(); ACT.fprev(); }
    else if (k === ' ' && e.target.tagName !== 'BUTTON') { e.preventDefault(); ACT.play(); }
    else if (k === 'd') nextDoubt(1);
    else if (k === 'D') nextDoubt(-1);
    else if (/^[1-9]$/.test(k) && g[k - 1]) ACT.sel(g[k - 1].i, null, null, true);
    else if (k === 'Enter' && AN.sel && e.target.tagName !== 'BUTTON') ACT.okU(AN.sel);
    else if ((k === 'x' || k === 'X') && AN.sel) ACT.delU(AN.sel);
    else if ((k === 't' || k === 'T') && AN.sel) { e.preventDefault(); const b = $('.urow.on [data-act=swapU]'); if (b) ACT.swapU(AN.sel, b); }
  },
});
