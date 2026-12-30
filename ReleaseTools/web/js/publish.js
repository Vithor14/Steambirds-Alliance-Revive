/* the publish screen: the nine steps of a release, from the facts the program reads (from the prototype's s-publish.js).
   The work behind it (builds, proofs, download, publishing) runs as one job whose progress comes as "publishJob" events. */
const PB = { data: null, fetched: null, job: null, loading: false, again: '', error: '', cur: -1, open: {}, at: 0 };

/* refresh: GitHub is asked again (tags, releases), not only what the program already holds */
async function loadPublish(refresh) {
  if (PB.loading) { PB.again = refresh || PB.again === 'refresh' ? 'refresh' : 'state'; return; }
  PB.loading = true;
  PB.error = '';
  try {
    const d = await Host.call(refresh ? 'publishRefresh' : 'publishState');
    PB.data = d.report;
    PB.fetched = d.fetched;
    PB.job = d.job;
    PB.at = Date.now();
  } catch (e) { PB.error = e.message; }
  PB.loading = false;
  if (R.page === 'publish' || R.page === 'home') render(true);
  statusBar();
  if (PB.again) { const next = PB.again === 'refresh'; PB.again = ''; loadPublish(next); }
}

const pbRunning = kind => !!PB.job?.running && (!kind || PB.job.kind === kind);
const say = s => LANG[s] || s;   // a text of the program: translated here when it has a translation
const fill = (s, args) => !s ? '' : s === '{0}' ? esc(args?.[0] ?? '') : esc(t(s, ...(args || [])));
const mb = bytes => nf(bytes / 1048576);
const PBK = { todo: 'o0', run: 'load', ok: 'ok', warn: 'warn', fail: 'x', skip: 'o0' };
const pbIcon = k => ic(PBK[k] || 'o0', k === 'run' ? 'spin' : '');
// "going", not "run": .run is a bar of the video timeline.
const pbItem = ([kind, title, detail, more]) => `<li class="${kind === 'skip' ? 'todo' : kind === 'run' ? 'going' : kind}">${pbIcon(kind)}<div><b>${title}</b>${detail ? `<span class="muted">${detail}</span>` : ''}${more || ''}</div></li>`;
const pbBar = share => `<span class="bar" style="max-width:320px;margin-top:7px"><b style="width:${Math.min(100, share * 100).toFixed(1)}%"></b></span>`;
const pbLog = file => `<button class="lk" data-act="pbOpen" data-x="${esc(file)}">${ic('txt', 's')}${t('See the log')}</button>`;
const stripTags = s => String(s || '').replace(/<[^>]+>/g, '');

/* ---- the nine steps: state (ok, warn, todo, you), one line in the list, what was checked and the buttons ---- */
const PTITLES = ['Project up to date', 'Who to thank', 'Notes and translations', 'Build and test', 'Commit', 'Build the zip', 'Send to GitHub', 'Publish the release', 'Check and open the next cycle'];

function pbProject(d) {
  const p = d.project, v = d.version, n = d.notes, items = [];
  items.push(p.branch === 'main' ? ['ok', t('On main')]
    : ['warn', t('On the branch {0}, not main', esc(p.branch || '?')), t('"Send to GitHub" switches to main first, and refuses while the branch has commits main does not.')]);
  items.push(p.behind > 0 ? ['warn', tn(p.behind, 'GitHub has {0} commit your main does not', 'GitHub has {0} commits your main does not'), t('Get them before building the zip.')]
    : ['ok', t('GitHub has nothing your main misses')]);
  const off = [];
  if (!n.release.exists) off.push(n.release.file);
  if (!n.update.exists) off.push(n.update.file);
  if (p.claude?.version !== v) off.push('CLAUDE.md');
  if (p.checklist?.version !== v) off.push('CHECKLIST.md');
  items.push(off.length ? ['warn', t('The version {0} is not in every place', v), t('Missing in: {0}', off.map(esc).join(', '))]
    : ['ok', t('Version {0} in the launcher, the notes, CLAUDE.md and CHECKLIST.md', v)]);
  // the zip script stops on an AI, behavior or formation that does not say how it was made
  const ai = p.ai;
  items.push(ai.without.length ? ['warn', tn(ai.without.length, '{0} AI file does not say how it was made', '{0} AI files do not say how they were made'),
    ai.without.slice(0, 4).map(f => `<span class="mono">${esc(f)}</span>`).join('<br>') + (ai.without.length > 4 ? '<br>…' : '') + '<br>' + t('Say it in the launcher (Settings > Units > AI files): the zip script stops on them.')]
    : ['ok', t('All {0} AI, behavior and formation files say how they were made', nf(ai.total))]);
  if (PB.fetched && !PB.fetched.ok) items.push(['warn', t('The tags could not be fetched from GitHub'), esc(PB.fetched.error || '')]);
  if (d.published) items.push(['warn', t('{0} is already published', v), t('Open the next cycle in step 9.')]);
  const warn = items.find(i => i[0] === 'warn');
  return {
    state: warn ? 'warn' : 'ok', summary: warn ? warn[1] : t('On main, nothing missing'), items,
    actions: [p.behind > 0 ? { label: t('Get from GitHub'), act: 'runS', x: 'pull' } : null, { label: t('Check again'), act: 'pbRefresh', ic: 're' }],
  };
}

const thankedIn = p => [[p.inRelease, t('the release notes')], [p.inUpdate, t('the update notes')], [p.inReadme, 'README.md']].filter(x => !x[0]).map(x => x[1]);
const didWhat = p => [p.pulls.length ? tn(p.pulls.length, '{0} pull request', '{0} pull requests') + ' ' + p.pulls.map(x => '#' + x.number).join(', ') : '',
  p.commits ? tn(p.commits, '{0} commit', '{0} commits') : '', p.content.length ? tn(p.content.length, '{0} file of content', '{0} files of content') : ''].filter(Boolean).join(' · ');

function pbCredits(d) {
  const c = d.credits, people = c.people;
  const items = people.map(p => {
    const missing = thankedIn(p);
    return [missing.length ? 'warn' : 'ok', `<b>${esc(p.name)}</b>: ${esc(didWhat(p))}`, missing.length ? t('Not thanked yet in: {0}', missing.join(', ')) : t('Thanked in both notes and in README.md')];
  });
  if (!people.length) items.push(['ok', t('Nobody else in this version'), c.since ? t('Nothing from others since {0}', c.since) : '']);
  if (c.error) items.push(['warn', t('GitHub did not answer, so pull requests are not listed'), esc(c.error)]);
  if (people.length) items.push(c.confirmed ? ['ok', t('You checked who to thank')]
    : ['todo', t('Check who to thank'), t('Ideas, testing or help in chat do not show in git: add them by hand.')]);
  const warn = items.some(i => i[0] === 'warn'), names = people.map(p => esc(p.name)).join(', ');
  const missing = people.filter(p => thankedIn(p).length);
  return {
    state: warn ? 'warn' : people.length && !c.confirmed ? 'todo' : 'ok',
    summary: missing.length ? t('Missing: {0}', missing.map(p => esc(p.name)).join(', ')) : people.length ? names : t('Nobody else in this version'),
    items,
    actions: [missing.length ? { label: t('Copy the thanks'), act: 'pbThanks', ic: 'copy' } : null,
      people.length && !c.confirmed ? { label: t('I checked who to thank'), act: 'pbConfirm', ic: 'ok' } : null,
      { label: t('Open the notes'), act: 'openFile', x: d.notes.release.file, ic: 'folder' }],
  };
}

const released = note => note.status?.startsWith('released');
const notedDay = note => (note.status?.match(/\((\d\d\/\d\d\/\d{4})\)/) || [])[1] || '';   // "released (29/12/2026)."
const two = n => String(n).padStart(2, '0');
const isoDay = d => `${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}`;   // what a date field holds

function pbNotes(d) {
  const n = d.notes, r = n.release, u = n.update, items = [];
  if (!r.exists) items.push(['warn', t('{0} is missing', esc(r.file))]);
  else items.push([r.length <= n.limit ? 'ok' : 'warn', t('Short text for GitHub: {0} of {1} characters', nf(r.length), nf(n.limit)), r.length > n.limit ? t('Discord cuts what is past the limit.') : '', pbBar(r.length / n.limit)]);
  if (!u.exists) items.push(['warn', t('{0} is missing', esc(u.file))]);
  if (r.stillToWrite || u.stillToWrite) items.push(['warn', t('Lines noted at the start of the cycle still wait to be rewritten'), t('They are under "Still to be written" or "Changes noted since".')]);
  if (n.pending.length) items.push(['warn', tn(n.pending.length, '{0} line of pending-notes.md waits for the notes', '{0} lines of pending-notes.md wait for the notes'), n.pending.slice(0, 3).map(x => esc(x.slice(0, 100))).join('<br>')]);
  if (n.translationsError) items.push(['warn', t('The translations were not checked'), esc(n.translationsError)]);
  else {
    const bad = n.translations.filter(x => x.errors);
    items.push(bad.length ? ['warn', t('Translations with problems: {0}', bad.map(x => `${esc(x.code)} (${nf(x.errors)})`).join(', ')), t('Normal until the version closes: es, fr and zh-CN are filled at its end.')]
      : ['ok', t('Translations complete: {0}', n.translations.map(x => esc(x.code)).join(', '))]);
  }
  const done = released(r) && released(u);
  items.push(done ? ['ok', t('Marked as released {0}', esc((r.status.match(/\(([^)]+)\)/) || [])[1] || ''))]
    : ['todo', t('Change "not released" to the date'), t('The program does it in both notes, CLAUDE.md and CHECKLIST.md.')]);
  const warn = items.find(i => i[0] === 'warn');
  return {
    state: warn ? 'warn' : done ? 'ok' : 'todo',
    summary: warn ? stripTags(warn[1]) : done ? t('Ready') : t('Waits for the date'),
    items,
    // the button stays once the date is in, to change it or take it off
    actions: [{ label: done ? t('Change the date') : t("Put today's date"), act: 'pbDate', ic: done ? 're' : 'ok', quiet: done },
      n.translations.some(x => x.errors) ? { label: t('Copy the translation request'), act: 'pbTranslate', ic: 'copy' } : null,
      { label: t('Open the notes'), act: 'openFile', x: r.file, ic: 'folder' }],
    peek: r.exists ? `<h3>${t('How players will read it')}</h3><div class="md card" lang="en">${mdown(n.releaseText)}</div>` : '',
  };
}

function pbTests(d) {
  const job = PB.job?.kind === 'checks' && (PB.job.running || PB.job.error) ? PB.job : null;
  const list = job ? job.items : d.checks.items;
  const items = list.map(i => [i.state, t(i.label), fill(i.detail, i.args), i.log && (i.state === 'fail' || i.state === 'warn') ? pbLog(i.log) : '']);
  // "warn": only the build of this program, which the release does not need. It does not hold the publish back (soft).
  const failed = list.filter(i => i.state === 'fail').length, ok = list.every(i => i.state === 'ok' || i.state === 'warn'), stale = !job && d.checks.stale;
  const own = list.some(i => i.state === 'warn');
  if (stale) items.unshift(['warn', t('The files changed since it ran'), t('The newest: {0}', `<span class="mono">${esc(d.checks.newest || '')}</span>`)]);
  const running = pbRunning('checks');
  return {
    state: ok && !stale && !own ? 'ok' : failed || stale || own ? 'warn' : 'todo',
    soft: ok && !stale && own,
    summary: running ? t('Running: {0} of {1}', nf(list.filter(i => i.state !== 'todo').length), nf(list.length))
      : ok && !stale ? (own ? t('Passed, but this program does not build') : t('6 builds and 4 tests passed')) : failed ? tn(failed, '{0} failed', '{0} failed') : stale ? t('The files changed since') : t('Not run in this version'),
    items,
    note: d.checks.at && !running ? t('Last run: {0}', when(d.checks.at)) : '',
    actions: [running ? { label: t('Stop'), act: 'pbStop', ic: 'stop' } : { label: t('Run the 10'), act: 'pbChecks', ic: 'play' }],
  };
}

function commitList(title, commits) {
  return commits.length ? `<h3>${title}</h3><ol class="cm card">${commits.map(c => `<li><b class="ini" title="${esc(c.author)}">${esc(c.author.slice(0, 1))}</b><div><span class="trunc" lang="en" title="${esc(c.subject)}">${esc(c.subject.replace(/^[\d.]+: /, ''))}</span><span class="muted num">${esc(c.author)}, ${esc(c.date)} <span class="mono">${esc(c.hash)}</span></span></div></li>`).join('')}</ol>` : '';
}

function pbCommit(d) {
  const files = d.push.files, commits = d.commits, items = [];
  items.push(files.length ? ['todo', tn(files.length, '{0} file not committed', '{0} files not committed'), files.slice(0, 4).map(f => `<span class="mono">${esc(f.path)}</span>`).join('<br>') + (files.length > 4 ? '<br>…' : '')]
    : ['ok', t('Everything is committed')]);
  items.push(['ok', tn(commits.length, '{0} commit since {1}', '{0} commits since {1}').replace('{1}', esc(d.previous || '?')),
    commits[0] ? t('The last: {0}', `<span class="mono">${esc(commits[0].hash)}</span> ${esc(commits[0].subject)}`) : '']);
  return {
    state: files.length ? 'todo' : 'ok', summary: files.length ? tn(files.length, '{0} file not committed', '{0} files not committed') : t('Everything committed'), items,
    actions: [files.length ? { label: t('Commit (without sending)'), act: 'pbCommitNow', ic: 'git' } : null],
    peek: commitList(t('Commits since {0}', esc(d.previous || '?')), commits),
  };
}

/* one of the two proofs: the run on the zip that is there now, or what it does */
function pbProof(d, which) {
  const name = which === 'install' ? t('Installation proof') : t('Update proof');
  const about = which === 'install' ? t('Unpacks it in a new folder and sees the launcher and the server open.')
    : t('Installs {0}, changes it like a player, updates it and sees their things kept.', esc(d.previous || '?'));
  const steps = list => `<ul class="sub">${list.map(i => pbItem([i.state, t(i.label), fill(i.detail, i.args), i.log ? pbLog(i.log) : ''])).join('')}</ul>`;
  const live = PB.job?.kind === 'proofs' ? PB.job.items.filter(i => i.id.startsWith(which + '-')) : [];
  if (live.length && (PB.job.running || PB.job.error)) {
    const kind = live.some(i => i.state === 'fail') ? 'fail' : live.every(i => i.state === 'ok') ? 'ok' : PB.job.running && live.some(i => i.state !== 'todo') ? 'run' : 'todo';
    return [kind, name, about, steps(live)];
  }
  const run = d[which];
  if (!run) return ['todo', name, about];
  if (!run.current) return ['todo', name, t('It ran on another zip ({0}): run it again.', when(run.at))];
  const open = PB.open[which] ?? !run.ok;
  const toggle = `<button class="lk" data-act="pbToggle" data-x="${which}" aria-expanded="${open}">${ic(open ? 'down' : 'next', 's')}${open ? t('Hide the steps') : t('Show the steps')}</button>`;
  const folder = run.folder ? `<button class="lk" data-act="pbOpen" data-x="${esc(run.folder)}">${ic('folder', 's')}${t('Open the folder of the proof')}</button>` : '';
  return [run.ok ? 'ok' : 'fail', run.ok ? t('{0} passed', name) : t('{0} failed', name), when(run.at), `<div class="chips">${toggle}${folder}</div>${open ? steps(run.items) : ''}`];
}

const proofDone = (d, which) => !!d[which]?.ok && d[which].current;

function pbZip(d) {
  const z = d.zip, running = pbRunning('proofs'), prev = d.previousZip, items = [];
  items.push(!z.exists ? ['todo', t('Build {0}', esc(z.name))]
    : z.stale ? ['warn', t('Files changed after the zip was built'), t('The newest: {0}', `<span class="mono">${esc(z.newest || '')}</span>`)]
      : ['ok', t('{0} built {1}', esc(z.name), when(z.at)), t('{0} MB', mb(z.size))]);
  items.push(pbProof(d, 'install'), pbProof(d, 'update'));
  const missing = prev && !prev.exists, other = prev && prev.exists && !prev.verified && prev.publishedSize;
  if (missing) items.push(['warn', t('The {0} zip is not on this PC', prev.version), t('The update proof installs it: download the published one (about 150 MB).')]);
  else if (other) items.push(['warn', t('The {0} zip here is not the published one', prev.version), t('Players have the published one: download it for the update proof.')]);
  if (pbRunning('download') || (PB.job?.kind === 'download' && PB.job.error)) PB.job.items.forEach(i => items.push([i.state, t(i.label), fill(i.detail, i.args)]));
  const failed = ['install', 'update'].some(w => d[w] && d[w].current && !d[w].ok);
  const ready = z.exists && !z.stale;
  const proved = ready && proofDone(d, 'install') && proofDone(d, 'update');
  return {
    state: running ? 'todo' : !ready ? 'you' : proved ? 'ok' : failed ? 'warn' : 'todo',
    summary: running ? t('Proving…') : !z.exists ? t('Only you') : z.stale ? t('Older than the files') : proved ? t('Built and proved') : failed ? t('A proof failed') : t('Proofs to run'),
    items,
    note: ready ? t('The update proof opens a launcher window for a few seconds. Windows may ask about the firewall the first time.') : '',
    actions: running ? [{ label: t('Stop'), act: 'pbStop', ic: 'stop' }] : [
      !ready ? { label: t('Build the zip'), act: 'runS', x: 'release', ic: 'box' } : { label: t('Run the two proofs'), act: 'pbProofs', x: 'both', ic: 'play', disabled: pbRunning() },
      ready ? { label: t('Build the zip'), act: 'runS', x: 'release', ic: 'box' } : null,
      (missing || other) ? { label: t('Download {0}', prev.version), act: 'pbDownload', ic: 'dl', disabled: pbRunning() } : null],
  };
}

function pbSend(d) {
  const p = d.push, ahead = d.project.ahead, behind = d.project.behind, items = [];
  const bad = byFile(p.warnings).filter(w => w.level === 'bad');
  items.push(bad.length ? ['warn', tn(bad.length, '{0} file that looks wrong', '{0} files that look wrong'), bad.slice(0, 3).map(w => `<span class="mono">${esc(w.path)}</span>: ${w.texts.map(esc).join(' · ')}`).join('<br>')]
    : ['ok', t('No game file, password or key in what goes')]);
  if (p.files.length) items.push(['todo', tn(p.files.length, '{0} file not committed yet', '{0} files not committed yet'), t('Sending commits them too.')]);
  if (behind > 0) items.push(['warn', t('GitHub has commits your main does not'), t('Get them first.')]);
  items.push(ahead > 0 ? ['todo', tn(ahead, '{0} commit to send', '{0} commits to send')] : p.files.length ? ['todo', t('Send the main')] : ['ok', t('GitHub has your main')]);
  const pending = ahead > 0 || p.files.length > 0;
  return {
    state: bad.length ? 'warn' : !pending && !(behind > 0) ? 'ok' : 'you',
    summary: bad.length ? t('Look before sending') : ahead > 0 ? tn(ahead, '{0} commit to send', '{0} commits to send') : pending ? t('Only you') : t('GitHub has your main'),
    items,
    actions: [pending ? { label: t('Check and send'), act: 'runS', x: 'push', ic: 'up' } : null, behind > 0 ? { label: t('Get from GitHub'), act: 'runS', x: 'pull', ic: 'dl' } : null],
    peek: commitList(tn(p.commits.length, '{0} commit to send', '{0} commits to send'), p.commits),
  };
}

function pbPublish(d, steps) {
  const v = d.version, items = [];
  if (d.published) {
    items.push(['ok', t('{0} is published', v), d.published.asset ? t('With {0}', esc(d.published.asset.name)) : '']);
    return { state: 'ok', summary: t('Published {0}', when(d.published.publishedAt)), items, actions: [{ label: t('See it on GitHub'), act: 'link', x: d.published.url, ic: 'ext' }] };
  }
  const open = steps.map((s, i) => [s, i]).filter(([s]) => s.state !== 'ok'), missing = open.filter(([s]) => !s.soft);
  items.push(['todo', t('Create {0} on GitHub with the zip and the short notes', v), t('Reaches every player: installs offer the update and Discord pings @updates.')]);
  open.forEach(([s, i]) => items.push(['warn', t('Step {0}, {1}', nf(i + 1), t(PTITLES[i])), stripTags(s.summary)]));
  if (d.githubError) items.push(['warn', t('GitHub did not answer'), esc(d.githubError)]);
  if (PB.job?.kind === 'publish') PB.job.items.forEach(i => items.push([i.state, t(i.label), fill(i.detail, i.args)]));
  const hard = !d.zip.exists || !d.notes.release.exists, running = pbRunning('publish');
  return {
    state: 'you', summary: running ? t('Publishing…') : t('When you say so'), items,
    actions: [{ label: t('Publish {0}', v), act: 'pbPublish', ic: 'up', disabled: hard || missing.length > 0 || pbRunning(), tip: hard ? t('The zip and the release notes come first.') : t('Finish the earlier steps first.') },
      missing.length && !hard && !running ? { label: t('Publish anyway…'), act: 'pbPublishAnyway' } : null],
  };
}

function pbAfter(d) {
  const v = d.version, pub = d.published;
  if (!pub) return {
    state: 'todo', summary: t('After publishing'),
    items: [['todo', t('The zip is on the page and it is the latest release')], ['todo', t('The notice arrived on Discord')], ['todo', t('A {0} launcher offers the update', esc(d.previous || '?'))], ['todo', t('Create the notes and the version of the next cycle')]],
    actions: [{ label: t('Start next cycle'), act: 'pbNext', disabled: true, tip: t('After publishing.') }],
  };
  const latest = d.latest === v && !!pub.asset, run = d.discord;
  const items = [
    latest ? ['ok', t('The zip is on the page and {0} is the latest release', v)] : ['warn', pub.asset ? t('{0} is not the latest release on GitHub', v) : t('The release has no zip')],
    run?.conclusion === 'success' ? ['ok', t('The Discord notice was sent'), when(run.at)]
      : run?.status === 'completed' ? ['warn', t('The Discord notice failed'), '', `<button class="lk" data-act="link" data-x="${esc(run.url)}">${ic('ext', 's')}${t('See the run')}</button>`]
        : ['todo', run ? t('The Discord notice is being sent') : t('No Discord run found yet'), esc(d.discordError || '')],
    latest ? ['ok', t('Launchers of {0} offer the update', esc(d.previous || '?')), t('They read the latest release, which is this one.')] : ['todo', t('A {0} launcher offers the update', esc(d.previous || '?'))],
    ['todo', t('Create the notes and the version of the next cycle')],
  ];
  return {
    state: items.some(i => i[0] === 'warn') ? 'warn' : 'todo', summary: t('Open the next cycle'), items,
    actions: [{ label: t('Start next cycle'), act: 'pbNext', ic: 'plus' }, { label: t('Check again'), act: 'pbRefresh', ic: 're' }],
  };
}

function pbSteps(d) {
  const steps = [pbProject(d), pbCredits(d), pbNotes(d), pbTests(d), pbCommit(d), pbZip(d), pbSend(d)];
  steps.push(pbPublish(d, steps), pbAfter(d));
  return steps;
}

/* ---- the page ---- */
const PIC = { ok: ['ok', 'good', 'Ready'], warn: ['warn', 'warn', 'Something is missing'], todo: ['o0', '', 'To do'], you: ['hand', 'acc', 'Only you'] };
const pbButton = (a, lead) => `<button class="btn ${lead ? 'pri' : ''}" data-act="${a.act}" data-x="${esc(a.x ?? '')}" ${a.disabled ? `disabled title="${esc(a.tip || '')}"` : ''}>${a.ic ? ic(a.ic) : ''}${a.label}</button>`;

page('publish', {
  name: 'Publish',
  title: () => {
    const d = PB.data;
    if (!d) return `<h1>${t('Publish')}</h1><p class="sub">${t('Reading the project and GitHub…')}</p>`;
    const ready = pbSteps(d).filter(s => s.state === 'ok').length;
    return `<h1>${t('Publish {0}', esc(d.version))}</h1><p class="sub num">${d.published ? t('{0} is published', esc(d.version)) + ' · ' : ''}${t('{0} of 9 steps ready', nf(ready))}</p>`;
  },
  actions: () => `<button class="btn" data-act="pbRefresh" ${PB.loading ? 'disabled' : ''}>${ic(PB.loading ? 'load' : 're', PB.loading ? 'spin' : '')}<span class="lg">${t('Check again')}</span></button>`,
  html() {
    const d = PB.data;
    if (!d) return `<div class="page"><div class="empty">${PB.error ? `${ic('warn')}<p>${esc(PB.error)}</p><button class="btn" data-act="pbRefresh">${t('Try again')}</button>` : `${ic('load', 'spin')}<p>${t('Reading the project and GitHub…')}</p>`}</div></div>`;
    const steps = pbSteps(d);
    if (R.q.s) PB.cur = Math.max(0, Math.min(8, R.q.s - 1));
    else if (PB.cur < 0) PB.cur = d.published ? 8 : Math.max(0, steps.findIndex(s => s.state !== 'ok'));
    const s = steps[PB.cur], p = PIC[s.state], actions = s.actions.filter(Boolean);
    const locked = actions.some(a => a.act === 'pbPublish' && a.disabled);
    const lead = actions.findIndex(a => !a.quiet);   // the primary button: a "quiet" one stays in its place without asking for a click
    return `<div class="pub"><ol class="pst" data-keep="ps">${steps.map((x, i) => `<li class="${x.state} ${i === PB.cur ? 'on' : ''}"><button data-act="pbStep" data-x="${i}" ${i === PB.cur ? 'aria-current="step"' : ''}><i class="num">${x.state === 'ok' ? ic('ok', 's') : i + 1}</i><span><b>${t(PTITLES[i])}</b><span class="muted trunc">${stripTags(x.summary)}</span></span>${x.state === 'warn' ? `<span class="st warn">${ic('warn', 's')}</span>` : x.state === 'you' ? `<span class="st acc" title="${t('Runs only with your click.')}">${ic('hand', 's')}</span>` : ''}</button></li>`).join('')}</ol>` +
      `<div class="pdw" data-keep="pd"><section class="pdt"><header><div><h2>${t(PTITLES[PB.cur])}</h2><span class="st ${p[1]}">${ic(p[0], 's')}${t(p[2])}</span></div></header>` +
      `<ul class="chk">${s.items.map(pbItem).join('')}</ul><div class="chips">${actions.map((a, i) => pbButton(a, i === lead)).join('')}</div>` +
      (s.note ? `<p class="note">${ic('info', 's')}<span>${s.note}</span></p>` : '') +
      (locked ? `<p class="note">${ic('info', 's')}<span>${t('It opens when the earlier steps are ready. "Publish anyway" asks you to type the version.')}</span></p>` : '') +
      `</section>${s.peek ? `<aside class="peek">${s.peek}</aside>` : ''}</div></div>`;
  },
  after() {
    if (!PB.loading && !PB.error && (!PB.data || Date.now() - PB.at > 60000)) loadPublish();
  },
});

/* ---- what the buttons do ---- */
async function pbCall(cmd, args) {
  try { PB.job = await Host.call(cmd, args); render(true); }
  catch (e) { toast(esc(e.message)); }
}
ACT.pbStep = x => { PB.cur = +x; history.replaceState(null, '', '#/publish?s=' + (+x + 1)); R = parse(); render(true); };
ACT.pbRefresh = () => { PB.error = ''; loadPublish(true); render(true); };
ACT.pbChecks = () => pbCall('publishChecks');
ACT.pbProofs = x => pbCall('publishProofs', { which: x });
ACT.pbDownload = () => pbCall('publishDownload');
ACT.pbStop = () => Host.call('publishStop');
ACT.pbToggle = x => { PB.open[x] = !(PB.open[x] ?? !PB.data[x]?.ok); render(true); };
ACT.pbOpen = x => openPlace({ what: 'publish', path: x });
ACT.pbConfirm = () => Host.call('publishCredits', { key: PB.data.credits.key }).then(() => loadPublish()).catch(e => toast(esc(e.message)));
ACT.pbCommitNow = () => {
  const s = scriptById('push');
  if (!s) return;
  const commit = () => confirmPush(s, { CommitOnly: true });
  if (messageReady(textOf(s, s.texts[0]))) return commit();
  // No message yet: asked here, so the click does not jump to the Scripts screen.
  const m = modal(t('Commit (without sending)'), `<div class="mb pbm"><p class="muted">${t('This commits everything on your main. Nothing is sent.')}</p><span class="field wide"><input data-message value="${esc(PB.data.version)}: " aria-label="${t('Commit message')}" spellcheck="false" autocomplete="off"></span></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-next disabled>${t('Continue')}</button></footer>`, 560);
  const input = $('[data-message]', m), next = $('[data-next]', m);
  input.addEventListener('input', () => { next.disabled = !messageReady(input.value); });
  input.addEventListener('keydown', e => { if (e.key === 'Enter' && !next.disabled) next.click(); });
  next.addEventListener('click', () => { SC.texts[s.id + '.Message'] = input.value.trim(); m.end(); commit(); });
  input.focus();
  input.setSelectionRange(input.value.length, input.value.length);
};
const messageReady = message => !!message.trim() && !/^[\d.]+\s*:?$/.test(message.trim());
ACT.pbThanks = () => {
  const people = PB.data.credits.people;
  const notes = people.filter(p => !p.inRelease || !p.inUpdate).map(p => p.draft);
  const readme = people.filter(p => !p.inReadme).map(p => `- **${p.name}**${p.handle ? ` ([@${p.handle}](https://github.com/${p.handle}))` : ''}: …`);
  const text = [notes.join('\n\n'), readme.length ? 'README.md > Credits:\n' + readme.join('\n') : ''].filter(Boolean).join('\n\n');
  copy(text, t('Copied: paste it under "## Thanks" in both notes, and reword it.'));
};
ACT.pbTranslate = () => copy(t('Fill the texts that es.json, fr.json and zh-CN.json of Launcher/lang and of VideoAnalyser/lang are missing for version {0} (see Launcher/lang/README.md), until "python -I tools\\check_translations.py" reports no errors. Keep commands, file names and {1} marks as they are.', PB.data.version, '{n}'),
  t('Copied: paste it in Claude Code.'));

/* the text edits of the recipe (the release date, the next cycle): shown before writing, with undo */
ACT.pbDate = () => pbPlan('date');
ACT.pbNext = () => pbPlan('next');

async function pbPlan(kind) {
  const d = PB.data;
  const marked = released(d.notes.release) || released(d.notes.update);
  const title = kind === 'date' ? t('Release date') : t('Start next cycle');
  // the date: the one already in the notes, else today; "undate" takes it off
  let version = d.nextPatch, plan = null, mode = kind,
    day = notedDay(d.notes.release).split('/').reverse().join('-') || isoDay(new Date());
  const v = modal(title, `<div class="mb plan pbm"><p class="faint">${t('Looking at what will change…')}</p></div><footer><span class="muted">${t('A copy of each file is kept, to undo.')}</span><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-apply disabled>${ic('ok')}${t('Apply')}</button></footer>`, 760);
  const body = $('.mb', v), apply = $('[data-apply]', v);
  const draw = async () => {
    apply.disabled = true;
    $('[data-off]', body)?.setAttribute('aria-pressed', mode === 'undate');
    try { plan = await Host.call('publishPlan', { kind: mode, next: version, day }); }
    catch (e) { plan = null; $('.plan-list', body).innerHTML = `<p class="note">${ic('warn', 's')}<span>${esc(e.message)}</span></p>`; return; }
    if (!v.isConnected) return;
    $('.plan-list', body).innerHTML =
      (plan.problems.length ? `<p class="note">${ic('warn', 's')}<span>${t('Not changed, do these by hand:')}<br>${plan.problems.map(p => `<span class="mono">${esc(p.file)}</span>: ${esc(t(p.label))}`).join('<br>')}</span></p>` : '') +
      (plan.changes.length ? plan.changes.map(c => `<div class="chg"><p><b class="mono">${esc(c.file)}</b> <span class="muted">${esc(t(c.label))}</span>${c.before === null ? ` <span class="tag">${t('new file')}</span>` : ''}</p>${c.before ? `<pre class="was" lang="en">${esc(c.before)}</pre>` : ''}${c.after ? `<pre class="now" lang="en">${esc(c.after)}</pre>` : ''}</div>`).join('') : `<p class="muted">${t('Nothing to change.')}</p>`);
    apply.disabled = !plan.changes.length;
  };
  body.innerHTML = (kind === 'next' ? `<div class="chips"><span class="muted">${t('Next version')}</span><span class="field"><input data-next value="${esc(version)}" aria-label="${t('Next version')}" spellcheck="false" autocomplete="off"></span><button class="btn sm" data-pick="${esc(d.nextPatch)}">${esc(d.nextPatch)}</button><button class="btn sm" data-pick="${esc(d.nextMinor)}">${esc(d.nextMinor)}</button></div>`
    : `<div class="chips"><span class="muted">${t('Release date')}</span><span class="field"><input type="date" data-day value="${esc(day)}" aria-label="${t('Release date')}"></span><button class="btn sm" data-today>${t('Today')}</button>${marked ? `<button class="btn sm" data-off aria-pressed="false">${t('Take the date off')}</button>` : ''}</div>`) +
    `<div class="plan-list"></div>`;
  const date = $('[data-day]', body);
  date?.addEventListener('change', () => { mode = 'date'; day = date.value; draw(); });
  $('[data-today]', body)?.addEventListener('click', () => { mode = 'date'; day = date.value = isoDay(new Date()); draw(); });
  $('[data-off]', body)?.addEventListener('click', () => { mode = 'undate'; draw(); });
  const input = $('[data-next]', body);
  input?.addEventListener('change', () => { version = input.value.trim(); draw(); });
  $$('[data-pick]', body).forEach(b => b.addEventListener('click', () => { version = input.value = b.dataset.pick; draw(); }));
  apply.addEventListener('click', async () => {
    apply.disabled = true;
    try {
      const { stamp } = await Host.call('publishApply', { kind: mode, next: version, day });
      v.end();
      toast(mode === 'date' ? t('The date is in place.') : mode === 'undate' ? t('The date is off: the version is in progress again.') : t('The {0} cycle is open.', esc(version)), () => Host.call('publishUndo', { stamp }).then(() => { loadPublish(); refreshProject(true); toast(t('Undone.')); }).catch(e => toast(esc(e.message))));
      if (kind === 'next') { PB.cur = -1; history.replaceState(null, '', '#/publish'); R = parse(); S.version = version; }
      await loadPublish(true);
      refreshProject(true);
    } catch (e) { apply.disabled = false; toast(esc(e.message)); }
  });
  await draw();
}

/* publishing: a last look, and the version typed when earlier steps are not ready */
function pbAskPublish(anyway) {
  const d = PB.data, v = d.version, ahead = d.project.ahead, dated = notedDay(d.notes.release);
  const missing = pbSteps(d).slice(0, 7).map((s, i) => [s, i]).filter(([s]) => s.state !== 'ok' && !s.soft);
  const m = modal(t('Publish {0}', v), `<div class="mb pbm"><p>${t('This publishes {0} for every player: {1} ({2} MB) and the short notes, on GitHub. Installs offer the update and Discord pings @updates.', `<b>${esc(v)}</b>`, `<span class="mono">${esc(d.zip.name)}</span>`, mb(d.zip.size))}</p>` +
    (ahead > 0 ? `<p class="note">${ic('warn', 's')}<span>${tn(ahead, "GitHub's main lacks {0} of your commits: the release's tag will point to the commit before them.", "GitHub's main lacks {0} of your commits: the release's tag will point to the commit before them.")}</span></p>` : '') +
    (dated && dated !== isoDay(new Date()).split('-').reverse().join('/') ? `<p class="note">${ic('warn', 's')}<span>${t('The notes say released on {0}, not today: step 3 changes it.', esc(dated))}</span></p>` : '') +
    (anyway ? `<h3>${t('Not ready yet')}</h3><ul class="plist">${missing.map(([s, i]) => `<li class="warn">${ic('warn', 's')}<span>${t('Step {0}, {1}', nf(i + 1), t(PTITLES[i]))}: ${stripTags(s.summary)}</span></li>`).join('')}</ul><p>${t('Type {0} to publish anyway.', `<b class="mono">${esc(v)}</b>`)}</p><span class="field"><input data-confirm aria-label="${t('Version to publish')}" spellcheck="false" autocomplete="off"></span>` : '') +
    `</div><footer><span class="muted">${t('Runs only with your click.')}</span><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-go-publish ${anyway ? 'disabled' : ''}>${ic('up')}${t('Publish {0}', esc(v))}</button></footer>`, 620);
  const go = $('[data-go-publish]', m), input = $('[data-confirm]', m);
  input?.addEventListener('input', () => { go.disabled = input.value.trim() !== v; });
  go.addEventListener('click', () => { const confirm = input ? input.value.trim() : v; m.end(); pbCall('publishRelease', { confirm }); });
}
ACT.pbPublish = () => pbAskPublish(false);
ACT.pbPublishAnyway = () => pbAskPublish(true);

/* ---- what the program says by itself ---- */
Host.on('publishJob', job => {
  PB.job = job;
  if (!job.running) {
    if (job.error) toast(esc(say(job.error)));
    loadPublish(job.kind === 'publish');   // published: the tag and the release are new on GitHub
    return;
  }
  if (R.page === 'publish') render(true);
  statusBar();
});
// A script ended (a build, a commit, a sending): the facts changed.
Host.on('history', () => { PB.at = 0; if (R.page === 'publish' || (R.page === 'home' && PB.data)) loadPublish(); });

/* the running job in the bottom bar */
function pbStatus() {
  if (!pbRunning()) return '';
  const names = { checks: 'Building and testing', proofs: 'Proving the zip', download: 'Downloading the previous zip', publish: 'Publishing' };
  const items = PB.job.items, done = items.filter(i => !['todo', 'run'].includes(i.state)).length;
  return `<button data-go="publish" class="opt">${ic('load', 's spin')}<span class="trunc">${t(names[PB.job.kind])}</span>${items.length > 1 ? `<span class="num">${nf(done)}/${nf(items.length)}</span>` : ''}</button>`;
}

/* the release notes as players read them (from the prototype) */
const inl = s => esc(s).replace(/`([^`]+)`/g, '<span class="mono">$1</span>').replace(/\[([^\]]+)\]\([^)]*\)/g, '<span class="lnk">$1</span>').replace(/\*\*([^*]+)\*\*/g, '<b>$1</b>').replace(/\*([^*]+)\*/g, '<i>$1</i>');
const mdown = text => text.split(/\r?\n/).map(l => /^# /.test(l) ? `<h3>${inl(l.slice(2))}</h3>` : /^#+ /.test(l) ? `<h4>${inl(l.replace(/^#+ /, ''))}</h4>` : /^\s*- /.test(l) ? `<li>${inl(l.replace(/^\s*- /, ''))}</li>` : l.trim() ? `<p>${inl(l)}</p>` : '').join('');
