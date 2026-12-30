/* the bottom bar: the console, what is being read, today's quota and what waits to be sent */
function queueStatus() {
  const d = VD.data;
  if (!d) return { now: '', quota: '', fetching: '' };
  const q = d.state, jobs = liveJobs(q);
  // What reads says what goes on, before what waits for a limit; the others are counted.
  const job = jobs.find(j => !j.until) || jobs[0];
  const v = VD.byId.get(job?.kind === 'read' || job?.kind === 'check' ? job.id : d.queue[0]), name = v ? esc(vname(v)) : '';
  const pct = job ? Math.round(job.fraction * 100) : 0, bar = `<i class="bar"><b style="width:${pct}%"></b></i>`, num = `<span class="num">${pct}%</span>`;
  const others = jobs.length > 1 ? `<span class="num faint" title="${t('Other AIs reading at the same time')}">+${jobs.length - 1}</span>` : '';
  const button = (to, icon, look, html) => `<button data-go="${to}" class="opt">${ic(icon, look)}${html}${others}</button>`;
  const busy = (to, html) => button(to, 'load', 's spin', html);
  let now = '';
  if (job?.until) now = button('queue', 'clock', 's', `<span class="trunc">${t('Reading waits until {0}', clockAt(job.until))}</span>`);
  else if (job?.kind === 'close') now = busy('queue', `<span class="trunc">${t('Looking closer: {0}', esc(nameOf(job.id)))}</span>${bar}`);
  else if (job?.kind === 'test') now = busy(`truth/${esc(job.id.split('/')[0])}`, `<span class="trunc">${t('Testing: {0}', esc(d.testTitles?.[job.id] || ''))}</span>${bar}${num}`);
  else if (job?.kind === 'check') now = busy('queue', `<span class="trunc">${t('Checking for cuts: {0}', name)}</span><span class="num">${tn(q.checks, '{0} left', '{0} left')}</span>`);
  else if (job) now = busy('queue', `<span class="trunc">${t('Reading: {0}', name)}</span>${bar}${num}`);
  else if (!q.running && d.queue.length && aiRead(v)?.scenes.length) now = button('queue', 'pause', 's', `<span class="trunc">${t('Paused: {0}', name)}</span>`);
  const c = config();
  const quota = c.plan === 'free'
    ? `<button data-go="queue" class="opt opt2" title="${t('Free plan of Gemini: up to 8 hours of YouTube video a day')}. ${t('Tokens sent')}: ${toks(q.todayInput)}. ${t('Tokens received')}: ${toks(q.todayOutput)}.">${ic('clock', 's')}<span class="num">${t('Gemini today: {0} of {1} h, {2}', nf(q.todaySeconds / 3600, 1), 8, toks(q.todayInput + q.todayOutput))}</span></button>`
    : `<button data-go="queue" class="opt opt2">${ic('clock', 's')}<span class="num">${t('Gemini today: US$ {0}', nf(q.todaySpend, 2))}</span></button>`;
  const got = d.download?.video && VD.byId.get(d.download.video);
  const fetching = got ? `<button data-go="queue" class="opt opt2" title="${esc(t('Downloading: {0}', vname(got)))}">${ic('dl', 's')}<span>${t('Downloading')}</span>${dlBar(got.id)}</button>` : '';
  return { now, quota, fetching };
}

function statusBar() {
  // the console, the setup in the test and the commits to send are the maintainer's
  const r = ANALYSER ? null : CON.run, p = ANALYSER ? null : S.project, live = r && !r.ended;
  let text = t('Console idle');
  if (live) text = `<span class="trunc">${esc(t(r.title))}${r.state === 'asking' ? '' : ': ' + esc(r.step || t('running'))}</span><i class="bar ${r.expected ? '' : 'wait'}"><b style="width:${progress(r)}%"></b></i>`;
  else if (r) text = `<span class="trunc">${esc(t(r.title))}: ${stateText(r.state)}</span>`;
  const tag = live && r.state === 'asking' ? `<span class="tag hot">${t('waiting for you')}</span>` : live && r.state === 'window' ? `<span class="tag hot">${t('window open')}</span>` : '';
  const setup = S.setup ? `<button class="setupwarn" data-act="sugo" title="${esc(t('The testing copy holds the values of this setup. They do not reach a release by themselves.'))}">${ic('warn', 's')}<span class="trunc">${t('Setup in the test: {0}', esc(S.setup))}</span></button>` : '';
  const videos = queueStatus(), publishing = typeof pbStatus === 'function' ? pbStatus() : '';
  const consoleButton = ANALYSER ? '' : `<button data-act="console" title="${t('Open the console (Ctrl+\')')}">${ic('term', 's')}${text}${tag}</button>`;
  $('.status').innerHTML = `${consoleButton}${publishing}${videos.now}${videos.fetching}<span class="grow"></span>${setup}${videos.quota}` +
    (p && p.ahead !== null && p.ahead !== undefined ? `<button class="opt" data-go="scripts/push" title="${esc(t('You send them with "Send to GitHub"'))}">${ic('git', 's')}${esc(p.branch || '')}, <span class="num">${tn(p.ahead, '{0} commit to send', '{0} commits to send')}</span></button>` : '');
}
