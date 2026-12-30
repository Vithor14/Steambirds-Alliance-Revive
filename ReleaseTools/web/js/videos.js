/* the list of videos (from the prototype's s-videos.js) */
const VF = { q: '', st: 'all', ch: '', pl: '', ord: 'attention', len: '', noai: false, sel: new Set(), cur: null };

const vplaces = v => v.reading ? v.reading.places : v.top && VD.places[v.top] ? [v.top] : [];
const vunits = v => v.reading ? v.reading.units.map(unit).filter(Boolean) : [];
const vneed = v => v.reading && v.st === 'lido' ? v.reading.need : 0;
const vmeta = v => [vage(v), v.views ? tn(v.views, '{0} view', '{0} views') : ''].filter(Boolean).map(x => ' · ' + esc(x)).join('');
/* why a video is left out: the reasons the program and the shared list give, else the words written */
const OFF = { 'ignored by you': 'ignored by you', 'edited video': 'edited from cuts', 'left out of the project': 'left out of the project', 'another game of the series': 'another game of the series', 'music or a trailer': 'music or a trailer', 'not the game': 'not the game' };
const offText = v => Object.hasOwn(OFF, v.off) ? t(OFF[v.off]) : esc(v.off);
/* what the look at a video's first minutes found */
const TALK = { none: 'nobody speaks', live: 'someone talks while playing', narration: 'a voice explains over it' };
const cutNote = v => {
  const c = v.cuts;
  if (!c) return '';
  return `<section><h3>${t('Cuts')}</h3><p class="note">${ic(c.cuts ? 'cut' : 'ok', 's')}<span><b>${c.cuts ? t('Edited from cuts') : t('One continuous play')}</b>, ${t(TALK[c.talk] || TALK.none)}. ${esc(c.why)}</span></p>` +
    (c.quotes.length ? `<ul class="plist sm said">${c.quotes.map(q => `<li>${ic('txt', 's')}<span>${esc(q)}</span></li>`).join('')}</ul>` : '') + '</section>';
};
const canCheck = v => v.st !== 'fora' && !v.checking && !v.cuts && v.duration;
const checkButton = v => canCheck(v) ? `<button class="btn ghost" data-act="cuts" data-x="${v.id}">${ic('cut')}${t('Check for cuts')}</button>` : '';

const VLEN = { '': () => true, c: v => v.duration <= 300, m: v => v.duration > 300 && v.duration <= 1800, l: v => v.duration > 1800 };
const vwhen = v => v.published ? new Date(v.published).getTime() : Date.now() - (v.ageYears || 100) * 3.156e10;
const vrank = v => v.st === 'lendo' ? 90 : vneed(v) ? 80 : v.st === 'lido' ? 70 : v.error ? 65 : v.st === 'triado' ? 55 : v.st === 'fila' ? 50 : v.st === 'conferido' ? 40 : v.revive ? -10 : 10;
const VORD = {
  attention: ['Needs you first', (a, b) => vrank(b) - vrank(a) || b.views - a.views],
  newest: ['Newest', (a, b) => vwhen(b) - vwhen(a)],
  views: ['Most seen on YouTube', (a, b) => b.views - a.views],
  longest: ['Longest', (a, b) => b.duration - a.duration],
  shortest: ['Shortest', (a, b) => a.duration - b.duration],
  added: ['Added last', (a, b) => new Date(b.added) - new Date(a.added)],
};
const VSTATES = [['all', 'All videos'], ['ler', 'To read'], ['fila', 'In the queue'], ['lido', 'Read'], ['conferido', 'Checked'], ['fora', 'Ignored']];
const stMatch = (v, st) => st === 'all' ? v.st !== 'fora' : st === 'ler' ? v.st === 'ler' || v.st === 'triado' : st === 'fila' ? v.st === 'fila' || v.st === 'lendo' : v.st === st;

function vfilter(st = VF.st) {
  const q = fold(VF.q.trim()).split(/\s+/);
  return VD.data.videos.filter(v => {
    if (!stMatch(v, st)) return false;
    if (config().hideRevive && v.revive && st !== 'fora') return false;
    if (VF.ch && v.channel !== VF.ch) return false;
    if (VF.pl && !vplaces(v).includes(VF.pl) && !(VF.pl === 'z:events' && vunits(v).some(u => u.p.includes(VF.pl)))) return false;
    if (!VLEN[VF.len](v)) return false;
    if (VF.noai && !vunits(v).some(u => !u.ai && u.k !== 'scenery')) return false;
    return !VF.q || q.every(w => fold([v.title, v.channel, ...vplaces(v).map(p => place(p).name), ...vunits(v).flatMap(u => [u.n, u.id])].join(' ')).includes(w));
  }).sort(VORD[VF.ord][1]);
}

const band = r => `<span class="band" title="${t('Colour: zone. Hatched: skipped.')}">${r.scenes.map(s => `<i class="${isSkipped(s) ? 'hatch' : ''}" style="flex:${s.b - s.a} 0 0;${isSkipped(s) ? '' : `background:${place(s.pl).color}`}"></i>`).join('')}</span>`;

function vstat(v) {
  const need = vneed(v);
  if (need) return `<span class="st warn">${ic('ask', 's')}${tn(need, '{0} doubt', '{0} doubts')}</span>`;
  if (v.checking) {
    const now = liveJobs(VD.data.state).some(j => j.kind === 'check' && j.id === v.id);
    return `<span class="st acc">${ic(now ? 'load' : 'clock', now ? 's spin' : 's')}${t(now ? 'Checking for cuts' : 'To be checked')}</span>`;
  }
  if (v.error && (v.st === 'ler' || v.st === 'triado')) return `<span class="st bad" title="${esc(v.error)}">${ic('warn', 's')}${t('It failed')}</span>`;
  if (aiRead(v)?.left && (v.st === 'lido' || v.st === 'conferido')) return `<span class="st acc" title="${t('Stretches no longer skipped were not read: the queue can read them.')}">${ic('queue', 's')}${t('Read, stretches left')}</span>`;
  const s = STAT[v.st];
  const pct = v.st === 'lendo' ? ' <span class="num">' + Math.round((liveJobs(VD.data.state).find(j => j.kind === 'read' && j.id === v.id)?.fraction || 0) * 100) + '%</span>' : '';
  return `<span class="st ${s[2]}">${ic(s[1], 's')}${t(s[0])}${pct}</span>`;
}

function vrow(v) {
  const r = v.reading, us = vunits(v), ps = vplaces(v), on = VF.sel.has(v.id);
  const open = r ? `<button class="btn sm" data-go="video/${v.id}">${t('Open')}</button>`
    : v.st === 'ler' ? `<button class="btn sm ghost" data-act="enq" data-x="${v.id}">${ic('plus', 's')}${t('Queue')}</button>`
    : v.st === 'fora' ? `<button class="btn sm ghost" data-act="vback" data-x="${v.id}">${t('Bring back')}</button>`
    : `<button class="btn sm ghost" data-go="queue">${t('See the queue')}</button>`;
  const note = v.st === 'fora' ? offText(v) : v.cuts?.cuts ? t('has cuts') : v.revive ? t('shows our AIs') : '';
  return `<article class="vrow ${VF.cur === v.id ? 'on' : ''} ${on ? 'ck' : ''}" data-act="vcur" data-x="${v.id}"><button class="box" role="checkbox" aria-checked="${on}" data-act="vsel" data-x="${v.id}" aria-label="${t('Choose {0}', esc(v.title))}">${ic('ok', 's')}</button>${thumb(v)}
  <div class="m"><h3 title="${esc(v.title)}">${esc(vname(v))}</h3><p class="muted trunc">${esc(v.channel)}<span class="faint">${vmeta(v)}${v.copy && !v.copyGone ? ' · ' + t('has its file') : downloading(v) ? ' · ' + t('downloading') : downloadWaits(v) ? ' · ' + t('waits to be downloaded') : ''}</span></p>${r ? band(r) : `<span class="band todo" title="${t('Not read yet')}"></span>`}</div>
  <div class="us">${us.length ? pts(us, 34, 5, r.units.length) : `<span class="faint">${note}</span>`}</div>
  <div class="zs">${ps.length ? `<span class="${r ? '' : 'guess'}" ${r ? '' : `title="${t('A guess from the title. The reading confirms it.')}"`}>${zn(ps[0])}</span>${ps.length > 1 ? `<span class="muted num">+${ps.length - 1}</span>` : ''}` : ''}</div>
  <div class="sx">${vstat(v)}${r?.source === 'claude' ? `<span class="tag real">${t('by hand')}</span>` : ''}</div>
  <div class="go">${open}</div></article>`;
}

/* ---- the inspector ---- */
function vinsp(v) {
  if (!v) return `<div class="empty" style="height:100%">${ic('film')}<p>${t('Choose a video to see its stretches and units.')}</p></div>`;
  const r = v.reading;
  const act = r ? `data-go="video/${v.id}"` : v.file ? `data-act="vopen" data-x="${v.id}"` : `data-act="link" data-x="${yt(v.id)}"`;
  const head = `<button class="thumb big" style="${v.top ? bgStyle(v.top) : ''}" ${act} aria-label="${r ? t('Open the analysis') : v.file ? t('Open the file') : t('Open on YouTube')}">${v.file ? '' : `<img alt="" src="https://i.ytimg.com/vi/${esc(v.id)}/hqdefault.jpg">`}<span class="pb">${ic('play')}</span><time>${vdur(v)}</time></button>` +
    `<div><h2>${esc(vname(v))}</h2><p class="muted" style="margin-top:4px">${esc(v.channel)}${vmeta(v)}</p></div>`;
  return r ? vreadInsp(v, head) : vtodoInsp(v, head);
}

const outside = v => v.file
  ? `<button class="btn ghost" data-act="vopen" data-x="${v.id}">${ic('ext')}${t('Open the file')}</button>`
  : `<button class="btn ghost" data-act="link" data-x="${yt(v.id)}">${ic('ext')}YouTube</button>`;

// The outline of the map from the radar, which needs the file (outline.js).
const outlineButton = v => `<button class="btn sm ghost" data-go="outline/${v.id}">${ic('map', 's')}${t('Map outline')}</button>`;

// A YouTube video's file: with it your other AIs can read it too. Downloaded here (yt-dlp) or attached; a file of yours
// says what it is.
function fileSection(v) {
  if (v.file) return `<section><h3>${t('Footage')}</h3><button class="tgl" role="switch" aria-checked="${!!v.original}" data-act="voriginal" data-x="${v.id}"><i></i>${t('It is footage of the original game')}</button><p class="muted rngnote">${t('A recording of your own shows the project, not how the original game moved its units, so movement is not studied from it. Switch this on for a file from someone who played the original.')}</p><div class="chips" style="margin-top:8px">${outlineButton(v)}</div></section>`;
  const button = (act, icon, text, look = 'btn sm ghost') => `<button class="${look}" data-act="${act}" data-x="${v.id}">${icon ? ic(icon, 's') : ''}${t(text)}</button>`;
  const head = `<section><h3>${t('Its file')}</h3>`, chips = html => `<div class="chips" style="margin-top:8px">${html}</div></section>`;
  if (downloading(v) || downloadWaits(v))
    return head + `<p class="note">${ic('dl', 's')}<span>${!downloading(v) ? t('It waits for the download that runs to end.') : VD.data.download.keep ? t('Being downloaded.') : t('Being downloaded for your other AIs: it is deleted once read.')}</span></p>${downloading(v) ? dlBar(v.id) : ''}` +
      chips(button('vdlstop', 'x', 'Cancel'));
  if (v.copy && !v.copyGone)
    return head + `<p class="note">${ic('film', 's')}<span class="trunc" title="${esc(v.copy)}">${esc(v.copy)}</span></p>` +
      (v.auto ? `<p class="muted">${t('Downloaded for your other AIs: it is deleted once read.')}</p>` : '') +
      chips(button('vopen', 'ext', 'Open') + button('vattach', 'folder', 'Change') + (v.auto ? button('vdl', 'ok', 'Keep the file') : '') +
        button('vdetach', '', v.ours ? 'Delete the file' : 'Remove') + outlineButton(v));
  const get = VD.data.ytdlp && v.fetch !== false, paused = VD.data.download?.paused;
  return head + (v.copyGone ? `<p class="note err">${ic('warn', 's')}<span>${t('{0} is no longer there.', esc(v.copy))}</span></p>`
      : `<p class="muted">${t('Your other AIs read videos from files: download it here, or attach one you have. With it, the 8 hours a day of Gemini go to the videos only it can read.')}</p>`) +
    (v.noDownload ? `<p class="note err">${ic('warn', 's')}<span>${t('The download failed: {0}', esc(v.noDownload))}</span></p>` : '') +
    (paused ? `<p class="note">${ic('clock', 's')}<span>${esc(paused)}</span></p>` : '') +
    (VD.data.ytdlp ? '' : `<p class="muted">${t('To download videos here, install yt-dlp (winget install yt-dlp.yt-dlp) and open the program again.')}</p>`) +
    chips((VD.data.ytdlp ? button('vdl', 'dl', 'Download', 'btn sm') : '') + button('vattach', 'folder', 'Attach its file', get ? 'btn sm ghost' : 'btn sm') +
      (v.copyGone ? button('vdetach', '', 'Remove') : ''));
}

function vtodoInsp(v, head) {
  const off = v.st === 'fora';
  const buttons = off ? `<button class="btn pri" data-act="vback" data-x="${v.id}">${t('Bring back')}</button>`
    : v.st === 'ler' || v.st === 'triado' ? `<button class="btn pri" data-act="enq" data-x="${v.id}">${ic('queue')}${v.error ? t('Try again') : t('Put in the queue')}</button>${checkButton(v)}<button class="btn ghost" data-act="vout" data-x="${v.id}">${t('Ignore')}</button>`
    : `<button class="btn pri" data-go="queue">${t('See in the queue')}</button>`;
  return `<div class="insp">${head}<div class="chips">${buttons}${outside(v)}</div>` +
    (off ? `<p class="note">${ic('info', 's')}<span>${t('Left out: {0}. It spends no quota.', `<b>${offText(v)}</b>`)}</span></p>` + cutNote(v)
      : (v.error ? `<p class="note err">${ic('warn', 's')}<span>${esc(v.error)}</span></p>` : '') + cutNote(v) + fileSection(v) + willHappen(v)) + '</div>';
}

/* the interval between frames of one video's fights: its own, or the general setting */
const FRAME_STEPS = [1, 2, 3, 4, 5, 8, 10, 15, 20, 30];
const stepSelect = (own, attrs) => `<select class="sel" ${attrs} aria-label="${t('One frame every')}"><option value="0" ${own ? '' : 'selected'}>${t('{0} s, as in the queue', config().step)}</option>` +
  [...new Set([...FRAME_STEPS, own].filter(Boolean))].sort((a, b) => a - b).map(s => `<option value="${s}" ${own === s ? 'selected' : ''}>${s} s</option>`).join('') + '</select>';
ACT.vstep = async (value, el) => {
  try { await Host.call('videoStep', { id: el.dataset.x, step: +value }); await loadVideos(true); }
  catch (e) { toast(esc(e.message)); }
};

const willHappen = v => {
  const n = videoTokens(v), free = config().plan === 'free';
  return `<section><h3>${t('What will happen')}</h3><ol class="steps2">` +
    (needsCheck(v) ? `<li><b>${t('Cuts')}</b><span class="muted">${t('Its first 5 minutes are looked at: if it is edited from cuts, it is left out without being read.')}</span></li>` : '') +
    `<li><b>${t('Triage')}</b><span class="muted">${t('One frame every {0} s, at low quality, only to tell fights from the Nexus, menus and loading screens.', config().skipSeconds)}</span></li>` +
    `<li><b>${t('Reading')}</b><span class="muted">${t('Only in the fights, with the photos of the units of the zone, one frame every')} ${stepSelect(v.step, `data-ch="vstep" data-x="${v.id}"`)}</span></li>` +
    `<li><b>${t('You check')}</b><span class="muted">${t('Only the doubts. The rest goes straight to the index.')}</span></li></ol></section>` +
    `<dl class="kv">${v.duration ? `<dt>${t('Tokens')}</dt><dd>${t('about {0}, in {1}', toks(n.input + n.output), tn(n.requests, '{0} request', '{0} requests'))}</dd>` : ''}` +
    `<dt>${t('Estimated cost')}</dt><dd>${!v.duration ? t('the length is not known yet') : othersOn() && hasFile(v) ? t('your other AIs read it first; Gemini only when it has nothing else') : free ? (v.file ? t('US$ 0 on the free plan') : t('US$ 0 on the free plan ({0} of the day\'s 8 h)', hm(quotaSeconds(v)))) : t('up to {0}', usd(priceOf(n)))}</dd>` +
    `<dt>${t('Zone')}</dt><dd>${v.top && VD.places[v.top] ? `${zn(v.top)} <span class="faint">${t('guessed from the title')}</span>` : t('the triage finds it')}</dd></dl>`;
};

function vreadInsp(v, head) {
  const r = v.reading;
  const segs = r.scenes.map(s => {
    if (s.off) return `<div class="sg off"><span class="hatch"></span><span class="num">${dur(s.a)}</span><span class="muted">${t('{0}, skipped zone, {1}', esc(place(s.pl).name), hm(s.b - s.a))}</span></div>`;
    if (skipped(s.s)) return `<div class="sg off"><span class="hatch"></span><span class="num">${dur(s.a)}</span><span class="muted">${t('{0}, skipped {1}', t(SCENE[s.s][0]), hm(s.b - s.a))}</span></div>`;
    const fight = s.s === 'luta';
    return `<button class="sg" data-go="video/${v.id}?t=${s.a}"><span class="im" style="${fight ? bgStyle(s.pl) : 'background:var(--alt)'}"></span><span class="num">${dur(s.a)}</span><span class="w"><b class="trunc">${fight ? esc(place(s.pl).name) : t(SCENE[s.s][0])}</b><span class="muted num">${hm(s.b - s.a)}</span></span>${pts(s.u.map(unit).filter(Boolean), 28, 3)}</button>`;
  }).join('');
  const us = r.units.map(unit).filter(Boolean);
  const list = us.map(u => {
    const first = seen(u).find(x => x.video === v.id)?.runs[0]?.a || 0;
    return `<button data-act="jump" data-x="${v.id}|${first}">${pt(u, 34)}<span class="trunc">${esc(uname(u))}</span>${u.ai || u.k === 'scenery' ? '' : `<span class="st warn" title="${t('No AI')}">${ic('o0', 's')}</span>`}<span class="num muted">${dur(first)}</span></button>`;
  }).join('');
  const busyReading = v.st === 'fila' || v.st === 'lendo', off = v.st === 'fora';
  const chips = off ? `<button class="btn pri" data-act="vback" data-x="${v.id}">${t('Bring back')}</button><button class="btn ghost" data-go="video/${v.id}">${ic('scr')}${t('Open the analysis')}</button>${outside(v)}`
    : `<button class="btn pri" data-go="video/${v.id}">${ic('scr')}${t('Open the analysis')}</button>${outside(v)}${busyReading || r.source === 'claude' ? '' : `<button class="btn ghost" data-act="reread" data-x="${v.id}">${ic('re')}${t('Read again')}</button>`}${r.source === 'claude' && !busyReading ? `<button class="btn ghost" data-act="enq" data-x="${v.id}">${ic('queue')}${t('Read it with Gemini')}</button>` : ''}${r.left && !busyReading ? `<button class="btn" data-act="enq" data-x="${v.id}">${ic('queue')}${t('Read the rest')}</button>` : ''}${checkButton(v)}`;
  return `<div class="insp">${head}<div class="chips">${chips}</div>` +
    (off ? `<p class="note">${ic('info', 's')}<span>${t('Left out: {0}. Its units are not counted.', `<b>${offText(v)}</b>`)}</span></p>` : '') + cutNote(v) +
    `<dl class="kv"><dt>${t('Read')}</dt><dd>${t('{0} of fights, {1} skipped', hm(r.fight), hm(r.skip))}${r.source === 'claude' ? ` <span class="tag real">${t('by hand')}</span>` : ''}</dd><dt>${t('Status')}</dt><dd>${vstat(v)}</dd>${r.version ? `<dt>${t('Game version')}</dt><dd class="num">${esc(r.version)}</dd>` : ''}${r.usage?.requests ? `<dt>${t('Frames')}</dt><dd>${t('one every {0} s', r.step)}</dd><dt>${t('Tokens')}</dt><dd>${t('{0}, in {1}', toks(r.usage.inputTokens + r.usage.outputTokens), tn(r.usage.requests, '{0} request', '{0} requests'))}</dd>` : ''}${r.hand && r.source !== 'claude' ? `<dt>${t('Also')}</dt><dd>${t('a reading by hand, to compare')}</dd>` : ''}</dl>` +
    (v.error ? `<p class="note err">${ic('warn', 's')}<span>${esc(v.error)}</span></p>` : '') + (off ? '' : fileSection(v)) +
    `<section><h3>${t('Stretches')}</h3><div class="sgs">${segs}</div></section>` +
    // Without the unit table of the game nothing has a name or a picture to list, but the units were still found.
    `<section><h3>${tn(VD.unitProblem ? r.units.length : us.length, '{0} unit found', '{0} units found')}</h3><div class="us2">${list}</div></section></div>`;
}

/* ---- the list ---- */
function vbar() {
  const l = [...VF.sel].map(i => VD.byId.get(i)).filter(Boolean), s = l.reduce((n, v) => n + v.duration, 0);
  if (!l.length) return '';
  const gemini = othersOn() ? l.filter(v => !hasFile(v)) : l;
  const n = tokensOf(gemini), quota = gemini.reduce((a, v) => a + quotaSeconds(v), 0);
  const extra = gemini.length ? (config().plan === 'free' ? tn(freeDays(quota, n.requests), 'at least {0} day on the free plan', 'at least {0} days on the free plan') : t('up to {0}', usd(priceOf(n)))) + ', ' + t('about {0}', toks(n.input + n.output)) : t('for your other AIs');
  const all = vfilter(), more = all.some(v => !VF.sel.has(v.id));
  const unchecked = l.some(canCheck) ? `<button class="btn sm" data-act="cutsSel">${ic('cut', 's')}${t('Check for cuts')}</button>` : '';
  return `<div class="bulk"><b>${tn(l.length, '{0} video', '{0} videos')}</b><span class="muted num">${hm(s)}, ${extra}</span>${more ? `<button class="btn sm ghost" data-act="vall" title="Ctrl A">${t('Choose all {0}', nf(all.length))}</button>` : ''}<span class="bbtns"><button class="btn pri sm" data-act="enqSel">${ic('queue', 's')}${t('Put in the queue')}</button>${unchecked}<button class="btn sm" data-act="outSel">${t('Ignore')}</button><button class="btn sm ghost" data-act="vclr">${t('Clear')}</button></span></div>`;
}
const vlist = () => {
  const l = vfilter();
  return l.length ? l.map(vrow).join('') : `<div class="empty">${ic('find')}<p>${t('No video with these filters.')}</p><button class="btn" data-act="vreset">${t('Clear the filters')}</button></div>`;
};
const vchips = () => VSTATES.map(([k, n]) => `<button class="chip" aria-pressed="${VF.st === k}" data-act="vst" data-x="${k}">${t(n)}<b>${vfilter(k).length}</b></button>`).join('');
const PLOPT = (cur, all) => {
  const group = (label, kinds) => {
    const l = VD.data.places.filter(p => kinds.includes(p.kind));
    return l.length ? `<optgroup label="${label}">${l.map(p => `<option value="${esc(p.key)}" ${cur === p.key ? 'selected' : ''}>${esc(p.name)}</option>`).join('')}</optgroup>` : '';
  };
  return `<option value="">${all}</option>` + group(t('Open world'), ['zone']) + group(t('Dungeons'), ['dungeon']) + group(t('Others'), ['event', 'nexus']);
};
const vchannels = () => {
  const count = new Map();
  for (const v of VD.data.videos) if (v.st !== 'fora' && v.channel) count.set(v.channel, (count.get(v.channel) || 0) + 1);
  return [...count].sort((a, b) => b[1] - a[1]);
};

page('videos', {
  name: 'Videos',
  title: () => {
    const d = VD.data;
    if (!d) return `<h1>${t('Videos')}</h1><p class="sub">${t('Reading the list…')}</p>`;
    const l = d.videos.filter(v => v.st !== 'fora'), s = l.reduce((n, v) => n + v.duration, 0), read = l.filter(v => v.reading).length;
    return `<h1>${t('Videos')}</h1><p class="sub num">${t('{0} videos, {1} h. Read: {2}.', nf(l.length), nf(s / 3600, 1), nf(read))}</p>`;
  },
  actions: () => (ANALYSER ? `<button class="btn ghost" data-act="vshared" title="${t('Videos and analyses others made, from the project on GitHub')}">${ic('dl')}<span class="lg">${t('Get new analyses')}</span></button><button class="btn ghost" data-act="vsend" title="${t('What you read, for everybody')}">${ic('up')}<span class="lg">${t('Send my analyses')}</span></button>` : '') + `<button class="btn ghost" data-act="vmatch" title="${t('Attach the files of a folder')}">${ic('folder')}<span class="lg">${t('Attach files')}</span></button><button class="btn" data-act="vfind">${ic('find')}<span class="lg">${t('Search YouTube')}</span></button><button class="btn pri" data-act="vadd" data-pop>${ic('plus')}<span class="lg">${t('Add a link')}</span></button>`,
  html() {
    if (!VD.data) return `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Reading the list…')}</p></div></div>`;
    if (!VD.data.videos.length) return `<div class="page"><div class="empty soonpage">${ic('film')}<h2>${t('No video yet')}</h2><p>${t('Paste YouTube links, choose files of your own, search YouTube, or import a list of videos or a reading (JSON).')}</p><div class="chips"><button class="btn pri" data-act="vadd" data-pop>${ic('plus')}${t('Add a link')}</button><button class="btn" data-act="vimport">${ic('dl')}${t('Import')}</button></div></div></div>`;
    if (R.arg && VD.byId.has(R.arg)) VF.cur = R.arg;
    if (!VF.cur || !VD.byId.has(VF.cur)) VF.cur = vfilter()[0]?.id || null;
    const chs = vchannels(), extra = (VF.len ? 1 : 0) + (VF.noai ? 1 : 0) + (config().hideRevive ? 1 : 0);
    VF.channels = chs.map(c => c[0]).join('\n');
    return `<div class="split ${R.arg ? 'open' : ''}"><div class="l">${ANALYSER && VD.unitProblem ? `<p class="note nogame">${ic('warn', 's')}<span>${esc(t(VD.unitProblem))}</span></p>` : ''}<div class="tools"><label class="field" style="flex:1 1 240px;max-width:420px">${ic('find', 's')}<input value="${esc(VF.q)}" data-in="vq" placeholder="${t('Title, channel, zone or unit')}" aria-label="${t('Filter videos')}"></label>` +
      `<select class="sel" data-ch="vpl" aria-label="${t('Zone or dungeon')}">${PLOPT(VF.pl, t('Any place'))}</select>` +
      `<select class="sel" data-ch="vch" aria-label="${t('Channel')}"><option value="">${t('Any channel')}</option>${chs.map(([c, n]) => `<option value="${esc(c)}" ${VF.ch === c ? 'selected' : ''}>${esc(c)} (${n})</option>`).join('')}</select>` +
      `<button class="btn" data-act="vmore" data-pop title="${t('More filters')}">${ic('filter')}<span class="lg2">${t('More filters')}</span>${extra ? `<span class="tag real num">${extra}</span>` : ''}</button>` +
      `<div class="chips" style="flex:1 1 100%"><span id="vchips" class="chips">${vchips()}</span><span class="grow"></span><label class="ord"><span class="muted">${t('Order')}</span><select class="sel" data-ch="vord" aria-label="${t('Order')}">${Object.entries(VORD).map(([k, o]) => `<option value="${k}" ${VF.ord === k ? 'selected' : ''}>${t(o[0])}</option>`).join('')}</select></label></div></div>` +
      `<div class="list vlist ${VF.sel.size ? 'picking' : ''}" id="vlist" data-keep="vl">${vlist()}</div><div id="vbar">${vbar()}</div></div>` +
      `<aside class="r" data-keep="vi" id="vinsp" aria-label="${t('Chosen video')}">${closer()}${vinsp(VD.byId.get(VF.cur))}</aside></div>`;
  },
  after() { loadVideos().then(probeDurations); loadUnits(); },
  refresh() {
    if (!$('#vlist') || !VD.data.videos.length || vchannels().map(c => c[0]).join('\n') !== VF.channels) return render(true);
    topBar();
    vdraw();
    const i = $('#vinsp'), y = i.scrollTop;
    i.innerHTML = closer() + vinsp(VD.byId.get(VF.cur));
    i.scrollTop = y;
  },
  all: () => VD.data && ACT.vall(),
  key(e) {
    if (!VD.data) return;
    const l = vfilter(), i = l.findIndex(v => v.id === VF.cur);
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      const n = l[Math.max(0, Math.min(l.length - 1, i + (e.key === 'ArrowDown' ? 1 : -1)))];
      if (n) { ACT.vcur(n.id, null, null, 1); $('.vrow.on')?.scrollIntoView({ block: 'nearest' }); }
    } else if (e.key === 'Enter' && e.target.tagName !== 'BUTTON' && VD.byId.get(VF.cur)?.reading) go('video/' + VF.cur);
    else if (e.key === ' ' && e.target.tagName !== 'BUTTON' && VF.cur) { e.preventDefault(); ACT.vsel(VF.cur); }
  },
});

const vdraw = () => { if (!$('#vlist')) return; $('#vlist').innerHTML = vlist(); $('#vchips').innerHTML = vchips(); $('#vbar').innerHTML = vbar(); };
ACT.vq = x => { VF.q = x; vdraw(); };
ACT.vst = x => { VF.st = x; vdraw(); };
ACT.vpl = x => { VF.pl = x; vdraw(); };
ACT.vch = x => { VF.ch = x; vdraw(); };
ACT.vord = x => { VF.ord = x; vdraw(); };
ACT.vlen = x => { VF.len = x; render(true); };
ACT.vreset = () => { Object.assign(VF, { q: '', st: 'all', ch: '', pl: '', len: '', noai: false }); if (config().hideRevive) saveVideoConfig({ hideRevive: false }); render(); };
ACT.vcur = (x, g, e, key) => {
  VF.cur = x;
  $$('.vrow').forEach(r => r.classList.toggle('on', r.dataset.x === x));
  const i = $('#vinsp');
  i.innerHTML = closer() + vinsp(VD.byId.get(x));
  i.scrollTop = 0;
  if (!key) $('.split').classList.add('open');
};
const vmark = id => {
  const r = $(`.vrow[data-x="${id}"]`);
  if (r) { r.classList.toggle('ck', VF.sel.has(id)); $('.box', r).setAttribute('aria-checked', VF.sel.has(id)); }
};
// Shift and a click choose everything between the last box clicked and this one.
ACT.vsel = (x, g, e) => {
  const list = e?.shiftKey ? vfilter().map(v => v.id) : [], a = list.indexOf(VF.anchor), b = list.indexOf(x);
  if (a >= 0 && b >= 0) list.slice(Math.min(a, b), Math.max(a, b) + 1).forEach(id => { VF.sel.add(id); vmark(id); });
  else { VF.sel.has(x) ? VF.sel.delete(x) : VF.sel.add(x); vmark(x); }
  VF.anchor = x;
  $('#vlist').classList.toggle('picking', VF.sel.size > 0);
  $('#vbar').innerHTML = vbar();
};
ACT.vall = () => {
  if (!$('#vlist')) return;
  vfilter().forEach(v => { VF.sel.add(v.id); vmark(v.id); });
  $('#vlist').classList.toggle('picking', VF.sel.size > 0);
  $('#vbar').innerHTML = vbar();
};
ACT.vclr = () => { VF.sel.clear(); $('#vlist').classList.remove('picking'); vdraw(); };
ACT.vopen = x => Host.call('videoOpen', { id: x }).catch(e => toast(esc(e.message)));

const moreForm = () => `<h3 style="font-size:15px;margin-bottom:10px">${t('More filters')}</h3><div class="col"><label class="col" style="gap:5px"><span class="muted" style="font-size:12.5px">${t('Length')}</span><select class="sel" data-ch="vlen" style="max-width:none;width:100%">${[['', 'Any'], ['c', 'Up to 5 minutes'], ['m', '5 to 30 minutes'], ['l', 'More than 30 minutes']].map(([k, n]) => `<option value="${k}" ${VF.len === k ? 'selected' : ''}>${t(n)}</option>`).join('')}</select></label>` +
  `<button class="tgl" role="switch" aria-checked="${VF.noai}" data-act="vnoai" data-pop><i></i>${t('Only with an enemy without AI')}</button>` +
  `<button class="tgl" role="switch" aria-checked="${!!config().hideRevive}" data-act="vrev" data-pop><i></i>${t('Hide the videos of the Revive')}</button>` +
  `<p class="muted" style="font-size:12.5px">${t('They show our AIs, not the original game\'s.')}</p></div>`;
ACT.vmore = (x, g) => pop(g, moreForm(), 292);
ACT.vnoai = () => { VF.noai = !VF.noai; popEl.innerHTML = moreForm(); vdraw(); };
ACT.vrev = async () => { await saveVideoConfig({ hideRevive: !config().hideRevive }); if (popEl) popEl.innerHTML = moreForm(); vdraw(); };

/* ---- queue and ignore ---- */
// On the paid plan the cost is shown before anything is sent (unless that question is switched off in Settings).
function confirmPaid(title, text, go) {
  if (config().plan !== 'paid' || !config().askPaid) return Promise.resolve(true);
  return new Promise(resolve => {
    let yes = false;
    const v = modal(title, `<div class="mb"><p>${text}</p><p class="muted">${t('The paid plan charges for what is sent. It stops for the day at US$ {0}.', nf(config().dailySpend))}</p></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="costok">${go}</button></footer>`, 460, () => resolve(yes));
    $('#costok', v).onclick = () => { yes = true; v.end(); };
  });
}
const askCost = list => confirmPaid(t('Paid reading'), t('{0} of video, up to {1}.', hm(list.reduce((n, v) => n + v.duration, 0)), usd(priceOf(tokensOf(list)))), t('Read them'));

/* looking for cuts without reading, to clean the list first */
async function lookForCuts(ids) {
  const wanted = ids.map(i => VD.byId.get(i)).filter(v => v && v.st !== 'fora' && !v.checking && v.duration && (!v.cuts || ids.length === 1));
  if (!wanted.length) return toast(t('These videos were already checked for cuts.'));
  const n = wanted.reduce((a, v) => addUp(a, checkTokens(v.duration)), { input: 0, output: 0, requests: 0 });
  if (!await confirmPaid(t('Check for cuts'), t('{0} to check, up to {1}.', tn(wanted.length, '{0} video', '{0} videos'), usd(priceOf(n))), t('Check them'))) return;
  try {
    const r = await Host.call('checkAdd', { ids: wanted.map(v => v.id) });
    VF.sel.clear();
    await loadVideos(true);
    if (r.added.length) toast(tn(r.added.length, '{0} video will be checked for cuts', '{0} videos will be checked for cuts'), async () => { await Host.call('checkCancel'); loadVideos(true); }, t('Cancel'));
  } catch (e) { toast(esc(e.message)); }
}
ACT.cuts = x => lookForCuts([x]);
ACT.cutsSel = () => lookForCuts([...VF.sel]);

async function enqueue(ids) {
  const wanted = ids.filter(i => ['ler', 'triado', 'lido', 'conferido'].includes(VD.byId.get(i)?.st) && (!aiRead(VD.byId.get(i))?.complete || aiRead(VD.byId.get(i)).left));
  if (!wanted.length) return toast(t('These videos are already read or already in the queue.'));
  if (VD.data.state?.running && !await askCost(wanted.map(i => VD.byId.get(i)))) return;
  try {
    const r = await Host.call('queueAdd', { ids: wanted });
    VF.sel.clear();
    await loadVideos(true);
    if (!r.added.length) return toast(t('These videos are already read or already in the queue.'));
    const s = r.added.reduce((n, i) => n + (VD.byId.get(i)?.duration || 0), 0);
    toast(`${tn(r.added.length, '{0} video entered the queue', '{0} videos entered the queue')}, ${hm(s)}`, async () => { await Host.call('queueRemove', { ids: r.added }); loadVideos(true); });
  } catch (e) { toast(esc(e.message)); }
}
ACT.enq = x => enqueue([x]);
ACT.enqSel = () => enqueue([...VF.sel]);

async function setOut(ids) {
  const queued = ids.filter(i => ['fila', 'lendo'].includes(VD.byId.get(i)?.st));
  try {
    await Host.call('videoOut', { ids });
    VF.sel.clear();
    await loadVideos(true);
    toast(tn(ids.length, '{0} video ignored', '{0} videos ignored'), async () => {
      await Host.call('videoBack', { ids });
      if (queued.length) await Host.call('queueAdd', { ids: queued });
      loadVideos(true);
    });
  } catch (e) { toast(esc(e.message)); }
}
ACT.vout = x => setOut([x]);
ACT.outSel = () => setOut([...VF.sel]);
ACT.vback = async x => {
  try { await Host.call('videoBack', { ids: [x] }); await loadVideos(true); toast(t('Back on the list')); }
  catch (e) { toast(esc(e.message)); }
};

ACT.reread = x => {
  const own = VD.byId.get(x)?.step || 0;
  const v = modal(t('Read again'), `<div class="mb"><p>${t('The reading of this video is thrown away, with your corrections, and it goes back to the queue. A reading made by hand stays.')}</p><label class="col" style="margin-top:12px"><span class="muted">${t('One frame every')}</span>${stepSelect(own, 'id="rrstep"')}</label></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="rrok">${t('Read again')}</button></footer>`, 460);
  $('#rrok', v).onclick = async () => {
    const step = +$('#rrstep', v).value;
    v.end();
    try { await Host.call('videoStep', { id: x, step }); await Host.call('videoReread', { id: x }); await loadVideos(true); toast(t('It is in the queue again.')); }
    catch (e) { toast(esc(e.message)); }
  };
};

/* ---- the files you downloaded ---- */
async function fileDone(id, text) {
  await loadVideos(true);
  if (R.page === 'videos' && VF.cur === id) ACT.vcur(id, null, null, 1);
  if (text) toast(text);
}
ACT.vattach = async x => {
  try {
    const r = await Host.call('videoAttach', { id: x });
    if (r.attached) return fileDone(x, t('The file is attached'));
    if (!r.other) return;
    const m = modal(t('Another length'), `<div class="mb"><p>${t('{0} lasts {1}, and the video lasts {2}. It may be another video, or a cut of it.', esc(r.other.name), dur(r.other.seconds), dur(r.other.duration))}</p></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="attok">${t('Attach anyway')}</button></footer>`, 460);
    $('#attok', m).onclick = async () => {
      m.end();
      try { await Host.call('videoAttachAnyway', { id: x }); fileDone(x, t('The file is attached')); }
      catch (e) { toast(esc(e.message)); }
    };
  } catch (e) { toast(esc(e.message)); }
};
ACT.vdetach = x => Host.call('videoDetach', { id: x }).then(() => fileDone(x, t('The file is no longer attached'))).catch(e => toast(esc(e.message)));
ACT.vdl = x => Host.call('videoDownload', { id: x }).then(() => fileDone(x)).catch(e => toast(esc(e.message)));
ACT.vdlstop = x => Host.call('videoDownloadStop', { id: x }).then(() => fileDone(x)).catch(e => toast(esc(e.message)));
ACT.voriginal = x => Host.call('videoOriginal', { id: x, on: !VD.byId.get(x)?.original }).then(() => fileDone(x)).catch(e => toast(esc(e.message)));
// The files of a folder, matched to the videos of the list by the id in their names, or else by their titles and lengths.
ACT.vmatch = async () => {
  closePop();
  let r;
  try { r = await Host.call('videoAttachFolder'); } catch (e) { return toast(esc(e.message)); }
  if (!r.chosen) return;
  if (!r.found.length) return toast(tn(r.files, 'No video of the list matches the {0} file of the folder.', 'No video of the list matches the {0} files of the folder.'));
  const rows = r.found.map(f => `<label class="mrow"><input type="checkbox" value="${esc(f.id)}" ${f.fits ? 'checked' : ''}><span class="col"><b class="trunc">${esc(f.title)}</b><span class="muted trunc">${esc(f.name)}${f.byId ? '' : ' · ' + t('by its title')}</span></span><span class="num ${f.fits ? 'muted' : 'st warn'}">${dur(f.seconds)}${f.fits ? '' : ' ≠ ' + dur(f.duration)}</span></label>`).join('');
  const m = modal(t('Attach files'), `<div class="mb"><p class="muted">${t('{0} of {1} videos waiting for a file were found. One with another length is left unticked.', nf(r.found.length), nf(r.waiting))}</p><div class="mlist">${rows}</div></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="mok">${t('Attach')}</button></footer>`, 640);
  $('#mok', m).onclick = async () => {
    const ids = $$('.mlist input:checked', m).map(i => i.value);
    m.end();
    try {
      const a = await Host.call('videoAttachFound', { ids });
      fileDone(VF.cur, tn(a.attached, '{0} file attached', '{0} files attached'));
    } catch (e) { toast(esc(e.message)); }
  };
};

/* ---- adding videos ---- */
const ytid = s => (s.match(/(?:v=|youtu\.be\/|shorts\/|embed\/|live\/)([\w-]{11})/) || s.match(/^\s*([\w-]{11})\s*$/) || [])[1];
ACT.vadd = (x, g) => pop(g, `<h3 style="font-size:15px">${t('Add videos')}</h3><p class="muted" style="font-size:12.5px;margin:3px 0 9px">${t('One link per line. A video file of yours (from OBS, for example) works too.')}</p><textarea id="lk" rows="4" data-in="lk" placeholder="https://www.youtube.com/watch?v=…" aria-label="${t('Links')}"></textarea><p id="lkr" class="muted" style="font-size:12.5px;min-height:20px;margin-top:6px"></p><div class="chips" style="justify-content:space-between;margin-top:6px"><span class="chips"><button class="btn sm ghost" data-act="vfile">${ic('folder', 's')}${t('Choose a file')}</button><button class="btn sm ghost" data-act="vimport" title="${t('A list of videos (videos.json) or a reading made by hand (JSON)')}">${ic('dl', 's')}${t('Import')}</button></span><button class="btn sm pri" id="lkb" data-act="lkgo" disabled>${t('Add')}</button></div>`, 380);
// One link per line; a line with two works, and one with none counts as one bad line.
const lineIds = l => { const found = [...l.matchAll(/(?:v=|youtu\.be\/|shorts\/|embed\/|live\/)([\w-]{11})/g)].map(m => m[1]); return found.length ? found : [ytid(l)].filter(Boolean); };
const linksTyped = () => {
  const lines = $('#lk').value.split('\n').map(l => l.trim()).filter(Boolean), ids = lines.map(lineIds), ok = [...new Set(ids.flat())];
  return { links: ok, bad: ids.filter(i => !i.length).length, old: ok.filter(i => VD.byId.has(i)), fresh: ok.filter(i => !VD.byId.has(i)) };
};
ACT.lk = () => {
  const r = linksTyped(), parts = [];
  if (r.fresh.length) parts.push(tn(r.fresh.length, '{0} new video', '{0} new videos'));
  if (r.old.length) parts.push(tn(r.old.length, '{0} already on the list', '{0} already on the list'));
  if (r.bad) parts.push(tn(r.bad, '{0} line is not a YouTube link', '{0} lines are not YouTube links'));
  $('#lkr').textContent = parts.join(', ');
  $('#lkb').disabled = !r.fresh.length;
};
ACT.lkgo = async () => {
  const r = linksTyped();
  if (!r.fresh.length) return;
  $('#lkb').disabled = true;
  try {
    const a = await Host.call('videoAdd', { links: r.links });
    closePop();
    await added(a.added);
    if (a.problem) toast(esc(a.problem));
  } catch (e) { toast(esc(e.message)); }
};
async function added(ids) {
  await loadVideos(true);
  if (!ids.length) return;
  VF.cur = ids[0];
  VF.st = 'all';
  if (R.page !== 'videos') go('videos'); else render(true);
  setTimeout(() => $('.vrow.on')?.scrollIntoView({ block: 'nearest' }), 50);
  toast(tn(ids.length, '{0} video is on the list', '{0} videos are on the list'));
  probeDurations();
}
ACT.vfile = async () => {
  closePop();
  try { const r = await Host.call('videoAddFile'); if (r.added.length) await added(r.added); }
  catch (e) { toast(esc(e.message)); }
};
ACT.vimport = async () => {
  closePop();
  try {
    const r = await Host.call('videoImport');
    if (!r.videos && !r.readings && !r.problems.length) return;
    await loadVideos(true);
    render(true);
    const done = [r.videos ? tn(r.videos, '{0} video imported', '{0} videos imported') : '', r.readings ? tn(r.readings, '{0} reading imported', '{0} readings imported') : ''].filter(Boolean).join(', ');
    if (r.problems.length) modal(t('Import'), `<div class="mb"><p>${done || t('Nothing was imported.')}</p><ul class="plist sm">${r.problems.map(p => `<li>${ic('warn', 's')}<span>${esc(p)}</span></li>`).join('')}</ul></div><footer><span class="grow"></span><button class="btn pri" data-close>${t('Close')}</button></footer>`, 560);
    else toast(done);
    probeDurations();
  } catch (e) { toast(esc(e.message)); }
};

ACT.vshared = async (x, g) => {
  g.disabled = true;
  try {
    const r = await Host.call('sharedGet');
    if (!r.newer) return toast(t('You already have the newest analyses.'));
    await loadVideos(true);
    render(true);
    toast(r.videos || r.analyses ? t('New: {0}, {1}.', tn(r.videos, '{0} video', '{0} videos'), tn(r.analyses, '{0} analysis', '{0} analyses')) : t('Up to date: nothing new for you.'));
  } catch (e) { toast(esc(e.message)); }
  finally { g.disabled = false; }
};

ACT.vsend = async () => {
  try {
    const i = await Host.call('sendInfo');
    if (!i.analyses && !i.videos) return toast(t('There is nothing new to send.'));
    const what = [i.analyses ? tn(i.analyses, '{0} analysis', '{0} analyses') : '', i.videos ? tn(i.videos, '{0} video', '{0} videos') : ''].filter(Boolean).join(', ');
    const m = modal(t('Send my analyses'), `<div class="mb"><p>${t('{0} go to the community server ({1}), where the maintainer looks at them before they reach everybody.', `<b>${esc(what)}</b>`, esc(i.server))}</p><p class="muted">${i.name ? t('They go with your pilot name, {0}. Nothing else of yours is sent: no video files, keys or settings.', `<b>${esc(i.name)}</b>`) : t('Nothing else of yours is sent: no video files, keys or settings.')}</p></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="sendgo">${ic('up')}${t('Send')}</button></footer>`, 520);
    m.querySelector('#sendgo').onclick = async e => {
      e.target.disabled = true;
      try {
        const r = await Host.call('send');
        m.end();
        if (r.sent) return toast(t('Sent. Thank you!'));
        const f = modal(t('Saved to a file'), `<div class="mb"><p>${esc(r.why)}</p><p>${t('They were saved in {0}: send that file to the maintainer, on Discord for example.', `<b class="mono">${esc(r.file)}</b>`)}</p></div><footer><button class="btn" id="sendshow">${ic('folder')}${t('Show the file')}</button><span class="grow"></span><button class="btn pri" data-close>${t('Close')}</button></footer>`, 520);
        f.querySelector('#sendshow').onclick = () => Host.call('showSent');
      } catch (x) { m.end(); toast(esc(x.message)); }
    };
  } catch (e) { toast(esc(e.message)); }
};

ACT.vfind = x => {
  let results = [];
  const suggestions = ['steambirds alliance boss', 'steambirds alliance dungeon', 'steambirds alliance event', 'steambirds alliance gameplay'];
  const v = modal(t('Search YouTube'), `<div class="mb"><form data-form="ysearch"><label class="field" style="height:40px">${ic('find')}<input id="yq" name="value" value="${esc('steambirds alliance' + (x ? ' ' + x.toLowerCase() : ''))}" aria-label="${t('Search')}" autocomplete="off"></label></form><div class="chips" style="margin:10px 0 4px">${suggestions.map(s => `<button class="chip" data-s="${s}">${s}</button>`).join('')}</div><div id="yr"></div></div><footer><span class="muted" id="yf">${t('Official YouTube search: up to 100 a day.')}</span><span class="grow"></span><button class="btn pri" id="yadd" hidden></button></footer>`, 720);
  const web = () => 'https://www.youtube.com/results?search_query=' + encodeURIComponent($('#yq', v).value);
  const draw = () => {
    const fresh = results.filter(r => !r.inList);
    $('#yadd', v).hidden = fresh.length < 2;
    $('#yadd', v).textContent = tn(fresh.length, 'Add {0} video', 'Add all {0} new videos');
    $('#yr', v).innerHTML = results.map((r, i) => `<div class="yrw"><button data-act="link" data-x="${yt(r.id)}" title="${t('Open on YouTube')}">${thumb({ id: r.id, duration: r.duration }, 112)}</button><div style="min-width:0;flex:1"><b class="trunc" style="display:block" title="${esc(r.title)}">${esc(r.title)}</b><span class="muted">${esc(r.channel)}${r.views ? ' · ' + tn(r.views, '{0} view', '{0} views') : ''}</span></div>` +
      (r.inList ? `<span class="st good">${ic('ok', 's')}${t('on the list')}</span>` : `<button class="btn sm" data-y="${i}">${ic('plus', 's')}${t('Add')}</button>`) + '</div>').join('') || `<p class="muted" style="margin-top:10px">${t('Nothing found.')}</p>`;
  };
  const search = async () => {
    const q = $('#yq', v).value.trim();
    if (!q) return;
    $('#yr', v).innerHTML = `<div class="empty">${ic('load', 'spin')}<p>${t('Searching…')}</p></div>`;
    try {
      const r = await Host.call('videoSearch', { q });
      if (!v.isConnected) return;
      if (r.noKey) {
        $('#yr', v).innerHTML = `<p class="note">${ic('info', 's')}<span>${t('The search needs a YouTube Data key (Settings). Without one, search on the website and paste the links with "Add a link".')}</span></p><div class="chips" style="margin-top:10px"><button class="btn sm" data-go="settings">${ic('gear', 's')}${t('Settings')}</button><button class="btn sm" data-act="link" data-x="${esc(web())}">${ic('ext', 's')}${t('Search on YouTube')}</button></div>`;
        return;
      }
      results = r.results;
      $('#yf', v).textContent = t('Official YouTube search: up to 100 a day. Today: {0}.', r.today);
      draw();
    } catch (e) { if (v.isConnected) $('#yr', v).innerHTML = `<p class="note err">${ic('warn', 's')}<span>${esc(e.message)}</span></p>`; }
  };
  const put = async items => {
    try {
      const a = await Host.call('videoAddFound', { items });
      results.forEach(r => { if (a.added.includes(r.id)) r.inList = true; });
      draw();
      await loadVideos(true);
      toast(tn(a.added.length, '{0} video is on the list', '{0} videos are on the list'));
      if (R.page === 'videos') render(true);
      probeDurations();
    } catch (e) { toast(esc(e.message)); }
  };
  ACT.ysearch = search;
  v.addEventListener('click', e => {
    const s = e.target.closest('[data-s]'), y = e.target.closest('[data-y]');
    if (s) { $('#yq', v).value = s.dataset.s; search(); }
    else if (y) put([results[+y.dataset.y]]);
    else if (e.target.closest('#yadd')) put(results.filter(r => !r.inList));
    else if (e.target.closest('[data-go]')) v.end();
  });
  search();
};

/* ---- a video with no length (added without a YouTube key, or a file Windows cannot measure): the player itself tells it,
   one at a time ---- */
const PROBE = { tried: new Set(), busy: false };
async function probeDurations() {
  if (PROBE.busy || !VD.data) return;
  const video = VD.data.videos.find(v => !v.duration && !PROBE.tried.has(v.id));
  if (!video) return;
  PROBE.busy = true;
  PROBE.tried.add(video.id);
  const seconds = video.file ? await fileSeconds(video.id) : await youtubeSeconds(video.id);
  PROBE.busy = false;
  if (seconds > 0) {
    try { await Host.call('videoDuration', { id: video.id, seconds }); videoSoon(); } catch { }
  }
  setTimeout(probeDurations, 300);
}
async function youtubeSeconds(id) {
  const box = document.createElement('div');
  box.className = 'probe';
  document.body.append(box);
  let done;
  const answer = new Promise(resolve => done = resolve);
  const player = youtubePlayer(box, m => { if (m.type === 'duration') done(m.seconds); else if (m.type === 'error') done(0); });
  player.probe(id);
  const seconds = await Promise.race([answer, new Promise(resolve => setTimeout(() => resolve(0), 12000))]);
  player.destroy();
  box.remove();
  return seconds;
}
async function fileSeconds(id) {
  const url = await Host.call('videoUrl', { id }).catch(() => null);
  if (!url) return 0;
  return new Promise(resolve => {
    const video = document.createElement('video');
    let done = false;
    const end = seconds => { if (done) return; done = true; video.removeAttribute('src'); video.load(); resolve(seconds); };
    video.preload = 'metadata';
    video.onerror = () => end(0);
    video.onloadedmetadata = () => {
      if (Number.isFinite(video.duration)) return end(video.duration);
      // A recording with no length in its header: reading to its end gives it.
      video.ontimeupdate = () => end(Number.isFinite(video.duration) ? video.duration : video.currentTime);
      video.currentTime = 1e9;
    };
    setTimeout(() => end(0), 12000);
    video.src = url;
  });
}
