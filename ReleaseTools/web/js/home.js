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
  const build = `<button class="btn sm" data-act="runS" data-x="build" ${busy() ? 'disabled' : ''}>${t('Build')}</button>`;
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

page('home', {
  name: 'Home',
  title: () => {
    const p = S.project;
    const sub = !p ? t('Reading the project…')
      : (p.lastTag ? t('Last release tag in your git: {0}.', p.lastTag) : t('No release tag in your git yet.')) +
        (p.notes.length ? ' ' + t('Notes written since: {0}.', p.notes.join(', ')) : '');
    return `<h1>${t('{0} in progress', esc(S.version))}</h1><p class="sub trunc">${sub}</p>`;
  },
  actions: () => `<button class="btn pri" data-act="runS" data-x="build" ${busy() ? 'disabled' : ''}>${ic('play')}<span class="lg">${t('Build the test copy')}</span></button>`,
  html() {
    const list = needs();
    const cards = list === null ? `<div class="empty">${ic('load', 'spin')}<p>${t('Reading the project…')}</p></div>`
      : list.length ? list.map(n => `<div class="need ${n.soft ? 'soft' : ''}">${ic(n.i)}<div><h3>${n.title}</h3><p class="muted">${n.text}</p></div>${n.button}</div>`).join('')
      : `<div class="empty">${ic('ok')}<p>${t('Nothing waiting for you.')}</p></div>`;
    return `<div class="page home" data-keep="hm">` +
      `<section class="rel soon" aria-label="${t('Release steps')}"><ol>${STEPS.map(n => `<li class="todo"><button data-go="publish" title="${t('arrives in phase {0}', 5)}"><i>${ic('o0', 's')}</i><span>${t(n)}</span></button></li>`).join('')}</ol><p class="soonnote">${t('The release, checked step by step, arrives in phase 5.')}</p></section>` +
      `<div class="hcols"><section><h2>${t('Needs you')}</h2><div class="needs">${cards}</div></section>` +
      `<section><h2>${t('Last runs')}</h2><div class="needs">${recentRuns()}</div>` +
      `<h2 class="soon-h">${t('Videos')}</h2><div class="card vs soon"><p class="muted">${t('Reading and checking the videos arrives in phase 2.')}</p></div></section></div></div>`;
  },
  after() { refreshProject(); },
});
