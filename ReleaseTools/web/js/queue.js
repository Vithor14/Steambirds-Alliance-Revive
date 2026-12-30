/* the videos waiting to be read and the day's quota (from the prototype's "fila" page) */
const queued = () => VD.data.queue.map(i => VD.byId.get(i)).filter(Boolean);
// What the AI has done so far: a reading made by hand says nothing about the queue.
const aiRead = v => v?.reading && v.reading.source !== 'claude' ? v.reading : null;
const clockAt = value => clockOf(new Date(value));
// The models that read the queue, and their short names.
const SHORTMODEL = { helium: 'helium', lite: 'flash-lite' };
const readers = () => config().twoReaders ? ['helium', 'lite'] : [config().model];
// Days of the free plan: 8 h of video a day, and the requests a day of the models that read, counted in requests of the
// first choice (a request carries as many frames as its model takes).
const freeDays = (seconds, requests) => {
  const models = readers().map(limitsOf), per = limitsOf(config().model).frames;
  const rpd = models.every(m => m.rpd) ? models.reduce((n, m) => n + m.rpd * m.frames / per, 0) : 0;
  return Math.max(1, Math.ceil(seconds / 28800), rpd ? Math.ceil(requests / rpd) : 0);
};
// Which AI reads a video: yours, or the program's choice ("Automatic"), named once it has one. Your other AIs are offered
// for a video there is a file of, or one that can be downloaded for them.
function aiSelect(v) {
  const auto = v.readBy ? t('Automatic: {0}', aiName(v.readBy)) : t('Automatic');
  const yours = (VD.data.ais || []).filter(a => (a.queue && (hasFile(v) || canFetch(v))) || a.id === v.ai);
  const options = [['', auto], ['helium', SHORTMODEL.helium], ['lite', SHORTMODEL.lite], ...yours.map(a => [a.id, a.name])];
  return `<select class="sel" data-ch="qai" data-x="${v.id}" title="${t('Which AI reads this video')}" aria-label="${t('Which AI reads this video')}">` +
    options.map(([k, n]) => `<option value="${esc(k)}" ${(v.ai || '') === k ? 'selected' : ''}>${esc(n)}</option>`).join('') + '</select>';
}
// Why a video you gave to one of your AIs is not being read.
function waitsFor(v, st) {
  const a = (VD.data.ais || []).find(x => x.id === (v.ai || v.readBy));
  if (!a) return '';
  if (!hasFile(v)) return downloading(v) ? t('being downloaded') : canFetch(v) ? t('waits for its download') : t('waits for its file');
  if (!a.queue) return t('{0} is switched off', a.name);
  return st.resting?.some(r => r.ai === a.id) ? t('waits for {0}', a.name) : '';
}
const attachButton = v => v.file || hasFile(v) || downloading(v) ? '' : `<button class="btn icon sm ghost" data-act="vattach" data-x="${v.id}" title="${t('Attach its file, so your other AIs can read it')}" aria-label="${t('Attach its file')}">${ic('folder', 's')}</button>`;
// One of your AIs that stopped, and why.
const restingNotes = st => (st.resting || []).map(r => `<p class="note err">${ic('warn', 's')}<span>${r.until ? t('{0} waits until {1}: {2}', esc(r.name), clockAt(r.until), esc(r.why)) : t('{0} stopped: {1} Start tries it again.', esc(r.name), esc(r.why))}</span></p>`).join('');

function queueNote(st, job) {
  if (st.problem) return `<p class="note err">${ic('warn', 's')}<span>${esc(st.problem)}</span></p>`;
  if (job?.until) return `<p class="note">${ic('clock', 's')}<span>${t('Waiting until {0}.', clockAt(job.until))} ${esc(job.message)}</span></p>`;
  if (job?.message) return `<p class="note">${ic('info', 's')}<span>${esc(job.message)}</span></p>`;
  return '';
}

/* the download going on, and why downloads stopped */
function downloadCard() {
  const d = VD.data.download;
  if (!d || !d.video && !d.paused) return '';
  const v = d.video && VD.byId.get(d.video), more = d.waiting?.length ? ' · ' + tn(d.waiting.length, '{0} more waits', '{0} more wait') : '';
  const what = v ? `<h3 class="trunc">${t('Downloading: {0}', esc(vname(v)))}</h3><p class="muted trunc">${d.keep ? t('The file is kept.') : t('For your other AIs: it is deleted once read.')}${more}</p>`
    : `<h3>${d.until ? t('Downloads stopped until {0}', clockAt(d.until)) : t('Downloads stopped')}</h3><p class="muted">${esc(d.paused)}</p>`;
  return `<section class="card cutcard">${ic(v ? 'dl' : 'warn', 's')}<div style="min-width:0;flex:1">${what}</div>${v ? dlBar(v.id) + `<button class="btn sm ghost" data-act="vdlstop" data-x="${v.id}">${t('Cancel')}</button>` : ''}</section>`;
}

/* the looks for cuts asked for, which go before the queue */
function looksCard(st) {
  if (!st.checks) return '';
  const on = st.checking, job = liveJobs(st).find(j => j.kind === 'check'), v = job && VD.byId.get(job.id);
  const what = !on ? t('Paused.') : job?.until ? t('Waiting until {0}.', clockAt(job.until)) : v ? esc(vname(v)) : '';
  return `<section class="card cutcard">${ic(on ? 'load' : 'pause', on ? 's spin' : 's')}<div style="min-width:0;flex:1"><h3>${tn(st.checks, 'Checking {0} video for cuts', 'Checking {0} videos for cuts')}</h3><p class="muted trunc">${what}</p></div>` +
    `${on ? '' : `<button class="btn sm" data-act="qlookgo">${ic('play', 's')}${t('Go on')}</button>`}<button class="btn sm ghost" data-act="qlookstop">${t('Cancel')}</button></section>`;
}

/* the readings of your recordings (Ground truth), which also go before the queue: one for each AI at a time */
function testsCard(st) {
  if (!st.tests) return '';
  const on = st.testing, jobs = liveJobs(st).filter(j => j.kind === 'test'), titles = VD.data.testTitles || {};
  const reading = jobs.filter(j => !j.until).map(j => titles[j.id] || ''), id = (jobs[0]?.id || Object.keys(titles)[0] || '').split('/')[0];
  const what = !on ? t('Paused.') : reading.length ? reading.map(esc).join(', ') : jobs.length ? t('Waiting until {0}.', clockAt(jobs[0].until)) : esc(Object.values(titles)[0] || '');
  return `<section class="card cutcard">${ic(on ? 'load' : 'pause', on ? 's spin' : 's')}<div style="min-width:0;flex:1"><h3>${tn(st.tests, '{0} reading against the ground truth', '{0} readings against the ground truth')}</h3><p class="muted trunc" title="${what}">${what}</p></div>` +
    `${on ? '' : `<button class="btn sm" data-act="qtestgo">${ic('play', 's')}${t('Go on')}</button>`}<button class="btn sm ghost" data-go="truth${id ? '/' + esc(id) : ''}">${t('See')}</button></section>`;
}

// One card for each video being read (the first one has the queue's buttons); with none, the next one.
function nowCard(st, v, first) {
  const r = aiRead(v), jobs = liveJobs(st), job = jobs.find(j => (j.kind === 'read' || j.kind === 'check') && j.id === v.id), mine = !!job, phase = job?.phase || '';
  const reading = mine && (phase === 'read' || phase === 'sheets'), triaged = !!r?.scenes.length && (!mine || reading);
  // a file sent to Gemini while the cuts are still unknown is part of looking for them
  const looking = mine && (phase === 'check' || (phase === 'upload' && !v.cuts && !v.keep && config().skipEdited !== false));
  const pct = mine ? Math.round(job.fraction * 100) : 0;
  const step = (done, on, text, extra) => `<li class="${done ? 'ok' : on ? 'on' : ''}">${ic(done ? 'ok' : on ? (st.running ? 'load' : 'pause') : 'o0', on && st.running ? 's spin' : 's')}<span>${text}</span>${extra || ''}</li>`;
  const fight = r ? r.scenes.filter(s => s.s === 'luta' && !s.off).reduce((n, s) => n + s.b - s.a, 0) : 0;
  const skip = r ? r.scenes.filter(s => skipped(s.s)).reduce((n, s) => n + s.b - s.a, 0) : 0;
  const zones = r ? r.scenes.filter(s => s.off).reduce((n, s) => n + s.b - s.a, 0) : 0;
  return `<section class="card now2"><header>${thumb(v, 176)}<div style="min-width:0;flex:1"><h2 class="trunc">${esc(vname(v))}</h2><p class="muted">${esc(v.channel)} · ${vdur(v)}${v.copy && !v.copyGone ? ' · ' + t('has its file') : downloading(v) ? ' · ' + t('downloading') : ''}${!mine && waitsFor(v, st) ? ` · <span class="st warn">${esc(waitsFor(v, st))}</span>` : ''}${job?.kind === 'read' && job.ai ? ' · ' + t('Read by {0}', esc(aiName(job.ai))) : ''}</p><ol class="ph2">` +
    (downloading(v) ? step(false, true, t('Download'), dlBar(v.id)) : '') +
    (config().skipEdited !== false || v.cuts ? step(!!v.cuts, looking, t('Look for cuts')) : '') +
    step(triaged, mine && !reading && !looking, mine && phase === 'upload' && !looking ? t('Sending the file') : mine && phase === 'frames' ? t('Cutting the frames') : t('Triage'), mine && (phase === 'triage' || phase === 'frames') ? `<b class="num">${pct}%</b>` : '') +
    step(false, reading, t('Reading of the fights'), reading ? `<b class="num">${pct}%</b>` : '') +
    step(false, false, t('You check')) +
    `</ol></div><div class="chips">${mine ? '' : attachButton(v)}${aiSelect(v)}${!first ? '' : st.running ? `<button class="btn" data-act="qpause">${ic('pause')}${t('Pause')}</button>` : `<button class="btn pri" data-act="qstart">${ic('play')}${r ? t('Go on') : t('Start')}</button>`}<button class="btn icon ghost" data-act="qdel" data-x="${v.id}" title="${t('Take out of the queue')}" aria-label="${t('Take out of the queue')}">${ic('x')}</button></div></header>` +
    queueNote(first ? st : { problem: '' }, job || (first ? jobs.find(j => j.until) : null)) +
    (r ? `<div class="qband" style="--p:${pct}%">${r.scenes.map(s => `<i class="${isSkipped(s) ? 'hatch' : ''}" style="flex:${s.b - s.a} 0 0;${isSkipped(s) ? '' : bgStyle(s.pl)}" title="${s.s === 'luta' ? esc(place(s.pl).name) : t(SCENE[s.s][0])}${isSkipped(s) ? ', ' + t('skipped') : ''} · ${t('{0} to {1}', dur(s.a), dur(s.b))}"></i>`).join('')}<b></b></div>` +
      `<p class="muted num" style="font-size:12.5px">${t('The triage found {0} of fights and skipped {1} of Nexus, menus and loading.', hm(fight), hm(skip))}${zones ? ' ' + t('Skipped zones: {0} more left out.', hm(zones)) : ''}${r.usage?.requests ? ' ' + t('Spent on this video so far: {0}, in {1}.', toks(r.usage.inputTokens + r.usage.outputTokens), tn(r.usage.requests, '{0} request', '{0} requests')) : ''}</p>` : '') +
    '</section>';
}

const hourText = () => { const n = tokensFor(3600); return t('About {0} for an hour of video.', toks(n.input + n.output)); };
function howCard() {
  const c = config();
  return `<section class="card"><h3>${t('How to read')}</h3><label class="col"><span class="muted">${t('First choice')}</span><select class="sel" data-ch="qmodel" style="max-width:none"><option value="helium" ${c.model === 'helium' ? 'selected' : ''}>gemini-helium</option><option value="lite" ${c.model === 'lite' ? 'selected' : ''}>${t('gemini-3.5-flash-lite, 4 times cheaper')}</option></select></label>` +
    `<button class="tgl" role="switch" aria-checked="${!!c.twoReaders}" data-act="qtwo"><i></i>${t('Read two videos at once, one with each model')}</button>` +
    `<label class="col"><span class="muted">${t('When a model runs out for the day')}</span><select class="sel" data-ch="qlimit" style="max-width:none"><option value="switch" ${c.switchReader ? 'selected' : ''}>${t('The other one takes its videos')}</option><option value="wait" ${c.switchReader ? '' : 'selected'}>${t('Its videos wait for tomorrow')}</option></select></label>` +
    `<span class="faint">${t('Each video is read by one AI. Only Gemini opens YouTube links.')}</span>` +
    `<div class="col"><span class="muted">${t('Account')}</span><div class="seg" style="width:100%">${[['free', 'Free'], ['paid', 'Paid']].map(([k, n]) => `<button style="flex:1;justify-content:center" aria-pressed="${c.plan === k}" data-act="qplan" data-x="${k}">${t(n)}</button>`).join('')}</div>${c.plan === 'free' ? `<span class="faint">${t('Free only with a key of a project without billing: the program cannot see it.')}</span>` : ''}</div>` +
    `<label class="rng"><span>${t('One frame every')}<b class="num">${c.step} s</b></span>${range(c.step, 1, 30, 'data-in="qstep" data-ch="qstepSave"')}<span class="faint">${hourText()}</span></label>` +
    `<div class="col"><span class="muted">${t('Picture quality')}</span><div class="seg" style="width:100%">${[['low', 'Low'], ['medium', 'Medium'], ['high', 'High']].map(([k, n]) => `<button style="flex:1;justify-content:center" aria-pressed="${c.quality === k}" data-act="qquality" data-x="${k}">${t(n)}</button>`).join('')}</div><span class="faint">${t('Low costs about a quarter, and misses more.')}</span></div></section>`;
}

/* your other AIs: each reads the videos you have a file of, and none is on until you switch it on */
const QA = { data: null, at: 0, sig: '', shown: '' };
function loadQueueAis() {
  const sig = (VD.data?.ais || []).map(a => `${a.id}|${a.name}|${a.queue}`).join('\n');
  if (QA.sig === sig && Date.now() - QA.at < 15000) return;
  QA.sig = sig; QA.at = Date.now();
  Host.call('queueAis').then(r => showQueueAis(r.ais), e => toast(esc(e.message)));
}
function showQueueAis(ais) {
  const shown = JSON.stringify(ais);
  QA.data = ais;
  if (shown !== QA.shown && R.page === 'queue') { QA.shown = shown; render(true); }
}
const scoreText = a => a.truth ? t('Ground truth: {0} of {1}', a.truth.found, a.truth.must) : t('no ground truth score yet');
function othersCard() {
  if (!QA.data) return '';
  const yours = QA.data.filter(a => a.kind !== 'gemini'), gemini = QA.data.filter(a => a.kind === 'gemini' && a.truth);
  const row = a => {
    const why = !a.found ? t('not on this PC') : !a.hasKey ? t('no key: type it in Settings') : a.local ? t('on this PC') : '';
    return `<button class="tgl aiq" role="switch" aria-checked="${a.queue}" data-act="qaiOn" data-x="${esc(a.id)}" ${!a.queue && !a.found ? 'disabled' : ''} title="${a.truth ? esc(a.truth.title) : ''}"><i></i><span><b>${esc(a.name)}</b><span class="faint">${scoreText(a)}${why ? ' · ' + why : ''}</span>${fixText(a.fix)}</span></button>`;
  };
  return `<section class="card"><h3>${t('Your other AIs')}</h3><span class="faint">${t('They read videos from files: yours, or downloaded for them. Gemini takes those only when nothing else is left for it.')}</span>` +
    (yours.length ? yours.map(row).join('') : `<p class="muted">${t('None yet: add Claude Code, Grok or a model on this PC in Ground truth.')}</p><button class="btn sm" data-go="truth">${ic('target', 's')}${t('Open Ground truth')}</button>`) +
    (gemini.length ? `<span class="faint num">${t('For comparison: {0}', gemini.map(g => `${esc(aiName(g.id))} ${g.truth.found}/${g.truth.must}`).join(', '))}</span>` : '') +
    QA.data.filter(a => a.kind === 'gemini' && a.fix).map(g => `<span class="faint">${esc(aiName(g.id))}: ${fixText(g.fix)}</span>`).join('') +
    `<button class="btn sm" data-act="vmatch">${ic('folder', 's')}${t('Attach the files of a folder')}</button></section>`;
}
ACT.qaiOn = async id => {
  try {
    const r = await Host.call('queueAiSet', { id, on: !QA.data?.find(a => a.id === id)?.queue });
    QA.at = Date.now();
    showQueueAis(r.ais);
    await loadVideos(true);
    render(true);
  } catch (e) { toast(esc(e.message)); }
};

page('queue', {
  name: 'Queue',
  title: () => {
    if (!VD.data) return `<h1>${t('Reading queue')}</h1>`;
    const l = queued(), s = l.reduce((n, v) => n + v.duration, 0);
    return `<h1>${t('Reading queue')}</h1><p class="sub num">${tn(l.length, '{0} video', '{0} videos')}${s ? ', ' + hm(s) : ''}</p>`;
  },
  actions: () => `<button class="btn ghost" data-act="skipCfg" data-pop>${ic('skip')}<span class="lg">${t('What to skip')}</span></button><button class="btn pri" data-go="videos">${ic('plus')}<span class="lg">${t('Choose videos')}</span></button>`,
  html() {
    if (!VD.data) return `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Reading…')}</p></div></div>`;
    const st = VD.data.state, c = config(), l = queued(), ids = beingRead(st), busy = l.filter(v => ids.includes(v.id));
    const now = busy.length ? busy : l.slice(0, 1), rest = l.filter(v => !now.includes(v)), cur = now[0];
    const todo = VD.data.videos.filter(v => v.st === 'ler'), total = todo.reduce((n, v) => n + v.duration, 0);
    // Gemini's share: with your other AIs on, the videos with a file are theirs first.
    const theirs = othersOn() ? todo.filter(hasFile) : [], gemini = todo.filter(v => !theirs.includes(v)), all = tokensOf(gemini);
    const quota = gemini.reduce((n, v) => n + quotaSeconds(v), 0);
    const limit = (value, max, text) => max ? t('{0} of {1}', text(value), text(max)) : text(value);
    const spent = c.plan === 'free'
      ? `<h3>${t('Today on the free plan')}</h3><p class="big num">${nf(st.todaySeconds / 3600, 1)} <span class="muted">${t('of {0} h', 8)}</span></p><span class="bar"><b style="width:${Math.min(100, st.todaySeconds / st.limitSeconds * 100)}%"></b></span>` +
        `<dl class="kv"><dt>${t('Tokens sent')}</dt><dd class="num">${toks(st.todayInput)}</dd><dt>${t('Tokens received')}</dt><dd class="num">${toks(st.todayOutput)}</dd><dt>${t('Requests')}</dt><dd class="num">${['helium', 'lite'].map(m => `${SHORTMODEL[m]} ${limit(st.todayByModel?.[m] || 0, limitsOf(m).rpd, n => nf(n, 0))}`).join('<br>')}</dd><dt>${t('Busiest minute')}</dt><dd class="num">${limit(st.peakMinute, limitsOf(c.model).tpm, toks)}</dd></dl>` +
        `<p class="muted">${t('At 8 h it stops by itself and goes on the next day where it was.')}</p>`
      : `<h3>${t('Spent today')}</h3><p class="big num">US$ ${nf(st.todaySpend, 2)} <span class="muted">${t('of US$ {0}', nf(c.dailySpend))}</span></p><span class="bar"><b style="width:${Math.min(100, st.todaySpend / Math.max(1, c.dailySpend) * 100)}%"></b></span><p class="muted">${t('At the limit it stops for the day. The limit is in Settings.')}</p>`;
    return `<div class="page queue" data-keep="qu"><div class="qmain">` + restingNotes(st) + downloadCard() + looksCard(st) + closeUpsCard(st) + testsCard(st) +
      (cur ? now.map((v, k) => nowCard(st, v, !k)).join('') : `<div class="card empty">${ic('queue')}<p>${t('The queue is empty.')}</p><button class="btn pri" data-go="videos">${t('Choose videos')}</button></div>${queueNote(st, liveJobs(st).find(j => j.until))}`) +
      (cur ? `<section><h3>${t('Next')}</h3>${rest.length ? `<div class="qlist">${rest.map((v, k) => `<div class="qrow"><span class="num faint">${k + 1}</span>${thumb(v, 96)}<div style="min-width:0;flex:1"><b class="trunc" style="display:block">${esc(vname(v))}</b><span class="muted trunc" style="display:block">${esc(v.channel)}${v.top && VD.places[v.top] ? ` · ${esc(place(v.top).name)}` : ''}${v.copy && !v.copyGone ? ' · ' + t('has its file') : downloading(v) ? ' · ' + t('downloading') : ''}${waitsFor(v, st) ? ` · <span class="st warn">${esc(waitsFor(v, st))}</span>` : ''}</span></div>${attachButton(v)}${aiSelect(v)}<span class="muted num cst">${othersOn() && hasFile(v) ? hm(v.duration) : c.plan === 'free' ? `${hm(v.duration)} · ${toks(tokensOf([v]).input + tokensOf([v]).output)}` : t('up to {0}', usd(priceOf(tokensOf([v]))))}</span>` +
        `<span class="mv"><button class="btn icon sm ghost" data-act="qup" data-x="${v.id}" ${k ? '' : 'disabled'} aria-label="${t('Up')}" title="${t('Up')}">${ic('down', 's flip')}</button><button class="btn icon sm ghost" data-act="qdown" data-x="${v.id}" ${k < rest.length - 1 ? '' : 'disabled'} aria-label="${t('Down')}" title="${t('Down')}">${ic('down', 's')}</button><button class="btn icon sm ghost" data-act="qdel" data-x="${v.id}" aria-label="${t('Take out of the queue')}" title="${t('Take out of the queue')}">${ic('x', 's')}</button></span></div>`).join('')}</div>` : `<p class="muted" style="margin-top:6px">${t('Nothing after this one.')}</p>`}</section>` : '') + '</div>' +
      `<aside class="qside"><section class="card">${spent}</section>${howCard()}${othersCard()}` +
      `<section class="card"><h3>${t('If everything left is read')}</h3><p class="big num">${nf(todo.length)} <span class="muted">${t(todo.length === 1 ? 'video, {0} h' : 'videos, {0} h', nf(total / 3600, total < 36000 ? 1 : 0))}</span></p><dl class="kv"><dt>${t('Tokens')}</dt><dd class="num">${t('about {0}', toks(all.input + all.output))}</dd><dt>${t('Requests')}</dt><dd class="num">${nf(all.requests, 0)}</dd><dt>${t('Free')}</dt><dd class="num">${tn(gemini.length ? freeDays(quota, all.requests) : 0, 'at least {0} day', 'at least {0} days')}</dd><dt>${t('Paid')}</dt><dd class="num">${t('up to US$ {0}, with no daily limit', nf(priceOf(all), 0))}</dd></dl>${theirs.length ? `<p class="faint">${tn(theirs.length, '{0} video has a file and goes to your other AIs: Gemini is not counted for it.', '{0} videos have a file and go to your other AIs: Gemini is not counted for them.')}</p>` : ''}<p class="muted" style="font-size:12.5px">${t('An estimate. On the free account it is up to 8 hours of video a day, and Google may use what is sent.')}</p></section></aside></div>`;
  },
  after() { loadVideos(); loadUnits(); if (VD.data) loadQueueAis(); },
  refresh() { render(true); },
});

async function queueDo(command, args) {
  try {
    const q = await Host.call(command, args);
    Object.assign(VD.data, { queue: q.queue, state: q.state, config: q.config, testTitles: q.testTitles, ais: q.ais, download: q.download, ytdlp: q.ytdlp });
    await loadVideos(true);
  } catch (e) { toast(esc(e.message)); }
}
ACT.qstart = async () => {
  if (!await askCost(queued())) return;
  await queueDo('queueStart');
};
ACT.qpause = () => queueDo('queuePause');
ACT.qlookgo = () => queueDo('checkResume');
ACT.qtestgo = () => Host.call('trialResume').then(() => queueDo('queueData')).catch(e => toast(esc(e.message)));
ACT.qlookstop = () => queueDo('checkCancel');
ACT.qup = x => queueDo('queueMove', { id: x, delta: -1 });
ACT.qdown = x => queueDo('queueMove', { id: x, delta: 1 });
ACT.qdel = async x => {
  const at = VD.data.queue.indexOf(x);
  await queueDo('queueRemove', { ids: [x] });
  toast(t('It left the queue'), async () => {
    await queueDo('queueAdd', { ids: [x] });
    await queueDo('queueMove', { id: x, delta: at - VD.data.queue.indexOf(x) });
  });
};
ACT.qmodel = async x => { await saveVideoConfig({ model: x }); render(true); };
ACT.qtwo = async () => { await saveVideoConfig({ twoReaders: !config().twoReaders }); render(true); };
ACT.qlimit = async x => { await saveVideoConfig({ switchReader: x === 'switch' }); render(true); };
ACT.qai = (value, el) => queueDo('videoAi', { id: el.dataset.x, ai: value });
ACT.qplan = async x => { await saveVideoConfig({ plan: x }); render(true); };
ACT.qquality = async x => { await saveVideoConfig({ quality: x }); render(true); };
ACT.qstep = (value, input) => { input.closest('.rng').querySelector('b').textContent = value + ' s'; };   // the estimate follows when it is saved
ACT.qstepSave = async value => { await saveVideoConfig({ step: +value }); render(true); };
