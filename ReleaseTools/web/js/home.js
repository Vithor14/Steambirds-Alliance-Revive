/* the start page: what needs you, and where things stand (from the prototype's s-home.js; only real things) */
const STEPS = ['Project', 'Credits', 'Notes', 'Tests', 'Commit', 'Zip', 'Send', 'Publish', 'After'];
let projectAt = 0, projectReads = 0;

async function refreshProject(force) {
  if (!force && Date.now() - projectAt < 5000) return;
  projectAt = Date.now();
  const read = ++projectReads;
  let project;
  try { project = await Host.call('project'); }
  catch (e) { console.warn(e.message); return; }
  if (read !== projectReads) return;   // a newer read was asked meanwhile: its answer is the one that counts
  S.project = project;
  statusBar();
  if (R.page === 'home') render(true);
}

function needs() {
  const p = S.project, list = [];
  if (!p) return null;
  const build = `<button class="btn sm" data-act="fullBuild" ${busy() ? 'disabled' : ''}>${t('Build')}</button>`;
  const open = id => `<button class="btn sm" data-go="scripts/${id}">${t('Open')}</button>`;
  if (!p.test.exists) list.push({ i: 'box', title: t('There is no testing copy yet'), text: t('Build it to try the project.'), button: build });
  else if (p.test.newer) list.push({
    i: 'box', title: t('Your testing copy is older than the project'),
    text: t(p.test.newer === 1 ? '{0} file changed after the last build ({1}). The newest: {2}' : '{0} files changed after the last build ({1}). The newest: {2}', nf(p.test.newer), when(p.test.builtAt), `<span class="mono">${esc(p.test.newest)}</span>`),
    button: build,
  });
  for (const s of S.scripts) {
    const r = S.runs[s.id];
    if (r && r.state === 'fail' && !(busy() && CON.run.script === s.id))
      list.push({ i: 'warn', title: t('The last "{0}" finished with errors', tx(s.title)), text: when(r.started), button: open(s.id) });
  }
  // the videos: what was read and waits for an answer, and a queue that stopped
  const videos = VD.data?.videos || [];
  const asking = videos.filter(v => v.st === 'lido' && v.reading?.need > 0), doubts = asking.reduce((n, v) => n + v.reading.need, 0);
  if (doubts) list.push({
    i: 'ask', title: tn(doubts, '{0} doubt in the video readings', '{0} doubts in the video readings'),
    text: tn(asking.length, 'In {0} video. Each answer counts for the whole video.', 'In {0} videos. Each answer counts for the whole video.'),
    button: `<button class="btn sm" data-go="video/${asking[0].id}">${t('Answer')}</button>`,
  });
  if (VD.data?.state.problem && VD.data.queue.length) list.push({ i: 'warn', title: t('The reading queue stopped'), text: esc(VD.data.state.problem), button: `<button class="btn sm" data-go="queue">${t('Open')}</button>` });
  // what the Differences screen found, asked in the background
  const d = DF.data;
  if (d?.testCopy) {
    const late = d.test.filter(e => e.update && !e.kept), families = {};
    late.forEach(e => families[e.family] = (families[e.family] || 0) + 1);
    const top = Object.entries(families).sort((a, b) => b[1] - a[1]).slice(0, 3).map(([f, n]) => `${esc(famName(f))} (${nf(n)})`).join(', ');
    if (late.length) list.push({
      i: 'diff', title: tn(late.length, '{0} file of the project is not up to date in your test', '{0} files of the project are not up to date in your test'),
      text: top, button: `<button class="btn sm" data-go="differences">${t('See differences')}</button>`,
    });
  }
  // what the Defaults screen would ask to check before a release
  const defaults = PF.data;
  if (defaults) {
    const check = defaults.settings.filter(toCheck), isNew = check.filter(x => x.isNew).length;
    if (check.length) list.push({
      i: 'slid', soft: 1, title: tn(check.length, '{0} setting to check before the release', '{0} settings to check before the release'),
      text: [isNew ? tn(isNew, '{0} new setting', '{0} new settings') : '', check.length - isNew ? tn(check.length - isNew, '{0} setting differs for whoever updates, or changed since {1}', '{0} settings differ for whoever updates, or changed since {1}').replace('{1}', esc(defaults.tag || '')) : ''].filter(Boolean).join(' · '),
      button: `<button class="btn sm" data-act="pcheck">${t('See defaults')}</button>`,
    });
    if (defaults.lists.problems) list.push({
      i: 'box', title: tn(defaults.lists.problems, '{0} settings file is listed wrong for the release', '{0} settings files are listed wrong for the release'),
      text: defaults.lists.files.filter(f => f.problems.length).slice(0, 3).map(f => `<span class="mono">${esc(f.name)}</span>`).join(', '),
      button: `<button class="btn sm" data-act="plists">${t('See the lists')}</button>`,
    });
  }
  for (const x of d?.doubles || [])
    if (x.sides.project) list.push({
      i: 'unit', title: t('{0}: two AIs for the same unit', esc(x.name)), text: x.sides.project.map(i => `<span class="mono">${esc(i)}</span>`).join(', '),
      button: `<button class="btn sm" data-act="dopen" data-x="notice:double:${esc(x.unit)}">${t('Choose')}</button>`,
    });
  if (p.behind > 0) list.push({ i: 'dl', title: tn(p.behind, 'GitHub has {0} commit your main does not', 'GitHub has {0} commits your main does not'), text: t('Get them before you send.'), button: open('pull') });
  if (p.ahead > 0) list.push({ i: 'up', title: tn(p.ahead, '{0} commit waiting to be sent', '{0} commits waiting to be sent'), text: t('Only you send them, with "Send to GitHub".'), button: open('push') });
  if (p.changed > 0) list.push({ i: 'txt', soft: 1, title: tn(p.changed, '{0} file not committed', '{0} files not committed'), text: t('"Send to GitHub" commits everything.'), button: open('push') });
  return list;
}

function recentRuns() {
  const list = Object.entries(S.runs).map(([id, r]) => ({ id, r, s: scriptById(id) })).filter(x => x.s)
    .sort((a, b) => new Date(b.r.started) - new Date(a.r.started)).slice(0, 4);
  if (!list.length) return `<div class="empty" style="padding:22px">${ic('term')}<p>${t('No script run from here yet.')}</p></div>`;
  return list.map(({ id, r, s }) => `<button class="need soft" data-go="scripts/${id}">${ic(s.icon)}<div><h3>${tx(s.title)}</h3><p class="muted num">${when(r.started)} · ${dur(r.seconds)}</p></div><span class="st ${(STATES[r.state] || STATES.ok)[1]}">${ic((STATES[r.state] || STATES.ok)[0], 's')}${t(SHORT_STATE[r.state] || r.state)}</span></button>`).join('');
}

/* how far the videos are, and the next one to check */
function videosCard() {
  const d = VD.data;
  if (!d) return `<div class="card vs"><p class="muted">${t('Reading the list…')}</p></div>`;
  const useful = d.videos.filter(v => v.st !== 'fora');
  if (!useful.length) return `<div class="card vs"><p class="muted">${t('No video yet')}</p><button class="btn sm" data-go="videos" style="margin-top:10px">${ic('plus', 's')}${t('Add videos')}</button></div>`;
  const count = st => useful.filter(v => st.includes(v.st)).length;
  const seg = [[count(['conferido']), 'checked', 'var(--good)'], [count(['lido']), 'read, to check', 'var(--accent)'],
    [count(['fila', 'lendo']), 'in the queue', 'var(--c1)'], [count(['ler', 'triado']), 'to read', 'var(--strong)']];
  const next = useful.filter(v => v.st === 'lido').sort((a, b) => (b.reading?.need || 0) - (a.reading?.need || 0) || b.views - a.views)[0];
  return `<div class="card vs"><div class="vbarx">${seg.filter(s => s[0]).map(s => `<i style="flex:${s[0]};background:${s[2]}" title="${nf(s[0])} ${t(s[1])}"></i>`).join('')}</div>` +
    `<dl>${seg.map(s => `<div><dt><i style="background:${s[2]}"></i>${t(s[1])}</dt><dd class="num">${nf(s[0])}</dd></div>`).join('')}</dl>` +
    (next ? `<button class="cont" data-go="video/${next.id}">${thumb(next, 132)}<span><b>${t('Go on checking')}</b><span class="muted trunc">${esc(vname(next))}</span><span class="num muted">${tn(next.reading.need, '{0} doubt', '{0} doubts')}, ${tn(next.reading.units.length, '{0} unit', '{0} units')}</span></span></button>`
      : `<button class="cont" data-go="videos">${ic('film')}<span><b>${t('Choose videos to read')}</b></span></button>`) + '</div>';
}

/* units the videos already show and that have no AI: a good place to start */
function wantedUnits() {
  const want = (VD.units || []).filter(u => !u.ai && (u.k === 'armed' || u.k === 'boss') && moments(u)).sort((a, b) => moments(b) - moments(a)).slice(0, 12);
  if (!want.length) return '';
  return `<section><h2>${t('Filmed already and still without AI')}</h2><p class="muted">${t('A good place to start: a video shows how they behave.')}</p><div class="wants">${want.map(u => `<button data-go="units/${esc(u.id)}"><span class="wim" style="${u.p.length ? bgStyle(u.p[0]) : ''}">${pt(u, 84, 0, 'bare')}</span><b class="trunc">${esc(uname(u))}</b><span class="muted trunc">${u.p.length ? esc(place(u.p[0]).name) : ''}</span><span class="num muted">${tn(moments(u), '{0} moment', '{0} moments')}, ${tn(seen(u).length, '{0} video', '{0} videos')}</span></button>`).join('')}</div></section>`;
}

page('home', {
  name: 'Home',
  title: () => {
    const p = S.project;
    const sub = !p ? t('Reading the project…')
      : (p.lastTag ? t('Last release tag in your git: {0}.', p.lastTag) : t('No release tag in your git yet.')) +
        (p.notes.length ? ' ' + t('Notes written since: {0}.', p.notes.join(', ')) : '');
    return `<h1>${t('{0} in progress', esc(S.version))}</h1><p class="sub trunc">${sub}</p>`;
  },
  actions: () => `<button class="btn pri" data-act="fullBuild" ${busy() ? 'disabled' : ''}>${ic('play')}<span class="lg">${t('Build the test copy')}</span></button>`,
  html() {
    const list = needs();
    const cards = list === null ? `<div class="empty">${ic('load', 'spin')}<p>${t('Reading the project…')}</p></div>`
      : list.length ? list.map(n => `<div class="need ${n.soft ? 'soft' : ''}">${ic(n.i)}<div><h3>${n.title}</h3><p class="muted">${n.text}</p></div>${n.button}</div>`).join('')
      : `<div class="empty">${ic('ok')}<p>${t('Nothing waiting for you.')}</p></div>`;
    // The nine steps of the release, as the Publish screen reads them.
    const release = PB.data ? pbSteps(PB.data) : null;
    return `<div class="page home" data-keep="hm">` +
      `<section class="rel" aria-label="${t('Release steps')}"><ol>${STEPS.map((n, i) => { const x = release?.[i], state = x?.state || 'todo'; return `<li class="${state}"><button data-go="publish?s=${i + 1}" title="${x ? stripTags(x.summary) : t('Reading the project and GitHub…')}"><i>${ic(PIC[state][0], 's')}</i><span>${t(n)}</span></button></li>`; }).join('')}</ol></section>` +
      `<div class="hcols"><section><h2>${t('Needs you')}</h2><div class="needs">${cards}</div></section>` +
      `<section><h2>${t('Last runs')}</h2><div class="needs">${recentRuns()}</div>` +
      `<h2 class="soon-h">${t('Videos')}</h2>${videosCard()}</section></div>${wantedUnits()}</div>`;
  },
  after() {
    refreshProject();
    if (!DF.data && !DF.loading && !DF.error) loadDiff();
    if (!PF.data && !PF.loading && !PF.error) loadDefaults();
    loadVideos();
    loadUnits();
    if (!PB.data && !PB.loading && !PB.error) loadPublish();
  },
});
