/* Differences: the project, the testing copy and the last release (from the prototype's s-diff.js) */
const DF = { side: 'test', st: '', ty: '', q: '', cur: null, data: null, loading: false, jobs: [], job: null, again: false, error: '', at: 0, details: {}, showKept: false, reveal: false, more: new Set() };   // more: files whose whole description is shown; job and jobs: the choices being done

const DS = {
  onlyProject: ['Missing in test', 'plus', 'warn'], stale: ['Old version in test', 'clock', 'warn'], onlyTest: ['Only in test', 'ask', 'acc'],
  testEdited: ['Changed in test', 'swap', 'acc'], both: ['Changed in both', 'swap', 'warn'], removed: ['Removed from project', 'minus', 'warn'],
  deletedInTest: ['Deleted in test', 'del', 'warn'], comments: ['Only comments differ', 'txt', ''],
  added: ['New', 'plus', 'good'], changed: ['Changed', 'swap', 'acc'], gone: ['Removed', 'minus', 'warn'],
};
const DORDER = ['both', 'stale', 'onlyTest', 'testEdited', 'removed', 'deletedInTest', 'onlyProject', 'comments', 'changed', 'added', 'gone'];
const DCHIPS = {
  test: [['onlyProject', 'Missing from the test'], ['stale', 'Old in the test'], ['onlyTest', 'Only in test'], ['testEdited', 'Changed in test'], ['both', 'Changed in both'], ['removed', 'Removed from project'], ['deletedInTest', 'Deleted in test'], ['comments', 'Only comments differ']],
  release: [['added', 'New files'], ['changed', 'Changed files'], ['gone', 'Removed files']],
};
const DTYPES = { ai: ['AIs', 'unit'], map: ['Maps', 'map'], room: ['Rooms', 'box'], loot: ['Loot tables', 'box'], config: ['Configurations', 'slid'], text: ['Texts', 'txt'] };
const MADE = { hand: 'by hand', assisted: 'AI-assisted', batch: 'batch', original: 'from the original game' };
const PAGEOF = { 'progression.json': 'Progression', 'items.json': 'Items and loot', 'world.json': 'Open world', 'dungeons.json': 'Dungeons', 'enemies.json': 'Enemies', 'quests.json': 'Quests', 'stores.json': 'Stores', 'social.json': 'Social and squads', 'network.json': 'Network and server', 'combatsim.json': 'Combat Sim', 'crafting.json': 'Crafting', 'death-clips.json': 'Death clips', 'redeem-codes.json': 'Redeem codes', 'unit-origins.json': 'Unit origins' };

const dpath = e => 'Server/' + e.rel.replace(/\\/g, '/');
const dshort = e => e.rel.replace(/\\/g, '/');
const famName = f => {
  const [k, ...rest] = f.split(':'), n = rest.join(':');
  return k === 'boss' ? n : k === 'dungeon' ? t('Dungeon: {0}', n) : k === 'rooms' ? t('Rooms: {0}', n) :
    t({ world: 'Open world', generic: 'Generic AIs', original: 'Original AIs', maps: 'Maps', loot: 'Loot tables', settings: 'Configurations', texts: 'Texts' }[k] || 'Other files');
};
const byline = e => e.author ? esc(e.author) + (e.madeBy ? ', ' + t(MADE[e.madeBy] || e.madeBy) : '') : '';
const items = side => (DF.data ? DF.data[side || DF.side] : []);
const listed = () => items().filter(e => DF.side !== 'test' || !e.kept);

// the line under a row's name
function rowDesc(e) {
  if (e.type === 'config' && e.keys) {
    const missing = e.keys.filter(k => k[1] === null).map(k => k[0]);
    if (missing.length) return DF.side === 'test' ? t('Missing in your test: {0}', missing.join(', ')) : t('New: {0}', missing.join(', '));
    if (e.keys.length) return tn(e.keys.length, '{0} key differs', '{0} keys differ');
  }
  if (e.desc) return e.desc;
  if (e.type === 'config' && PAGEOF[e.name]) return t(PAGEOF[e.name]);
  return dshort(e);
}
function dpic(e, s) {
  return e.picture ? `<span class="dic pic" style="--s:${s}px"><img src="${esc(e.picture)}" alt="" loading="lazy"></span>`
    : `<span class="dic" style="--s:${s}px">${ic((DTYPES[e.type] || DTYPES.text)[1])}</span>`;
}
/* the choice waiting or being done for a file, if any */
function pendingOf(rel) {
  if (DF.side !== 'test') return null;
  for (const job of [DF.job, ...DF.jobs]) {
    const found = job?.list.find(x => x.rel === rel);
    if (found) return { action: found.action, now: job === DF.job };
  }
  return null;
}
const turning = (p, cls = 's') => ic(p.now ? 'load' : 'clock', p.now ? cls + ' spin' : cls);
function dstate(e) {
  const p = pendingOf(e.rel);
  return p ? `<span class="st acc">${turning(p)}${t(p.now ? 'Working…' : 'In the queue')}</span>`
    : `<span class="st ${DS[e.status][2]}">${ic(DS[e.status][1], 's')}${t(DS[e.status][0])}</span>`;
}
const drow = e => `<article class="drow ${DF.cur === e.rel ? 'on' : ''}" tabindex="0" data-act="dcur" data-x="${esc(e.rel)}">${dpic(e, 38)}<div class="m"><b class="trunc">${esc(e.name)}${e.sub ? ` <span class="sub muted">${esc(e.sub)}</span>` : ''}</b><span class="muted trunc" title="${esc(dpath(e))}">${esc(rowDesc(e))}</span></div><span class="by muted trunc">${byline(e)}</span>${dstate(e)}</article>`;

/* ---- notices: two AIs for one unit, and world-enemies.json ---- */
function notices() {
  const d = DF.data;
  if (!d) return [];
  const sides = DF.side === 'test' ? ['project', 'test'] : ['release', 'project'];
  const list = d.doubles.filter(x => sides.some(s => x.sides[s])).map(x => ({ id: 'double:' + x.unit, kind: 'double', x }));
  if (DF.side === 'test' && d.worldEnemies) list.push({ id: 'world', kind: 'world' });
  return list;
}
const sideName = s => s === 'project' ? t('Project') : s === 'test' ? t('My test') : d0();
const d0 = () => DF.data?.tag || '';
function noticeRow(n) {
  if (n.kind === 'world')
    return `<article class="drow ${DF.cur === 'notice:world' ? 'on' : ''}" tabindex="0" data-act="dcur" data-x="notice:world"><span class="dic" style="--s:38px">${ic('info')}</span><div class="m"><b class="trunc">world-enemies.json</b><span class="muted trunc">${t('The AIs and formations you chose for each biome: players do not get them.')}</span></div><span class="by"></span><span class="st acc">${ic('ask', 's')}${t('Only in test')}</span></article>`;
  const x = n.x, where = Object.keys(x.sides).map(sideName).join(', ');
  return `<article class="drow ${DF.cur === 'notice:' + n.id ? 'on' : ''}" tabindex="0" data-act="dcur" data-x="notice:${esc(n.id)}">${x.picture ? `<span class="dic pic" style="--s:38px"><img src="${esc(x.picture)}" alt=""></span>` : `<span class="dic" style="--s:38px">${ic('warn')}</span>`}<div class="m"><b class="trunc">${esc(x.name)}</b><span class="muted trunc">${t('Two AIs for this unit: it runs the generic one.')}</span></div><span class="by muted trunc"></span><span class="st warn">${ic('warn', 's')}${esc(where)}</span></article>`;
}

/* ---- the list ---- */
function filtered() {
  const q = fold(DF.q);
  return listed().filter(e => (!DF.st || e.status === DF.st) && (!DF.ty || e.type === DF.ty) && (!q || fold(e.name + ' ' + e.sub + ' ' + dshort(e) + ' ' + e.desc + ' ' + e.author).includes(q)));
}
function groups(list) {
  const g = new Map();
  list.forEach(e => { if (!g.has(e.family)) g.set(e.family, []); g.get(e.family).push(e); });
  const out = [...g].sort((a, b) => b[1].length - a[1].length || famName(a[0]).localeCompare(famName(b[0])));
  out.forEach(x => x[1].sort((a, b) => DORDER.indexOf(a.status) - DORDER.indexOf(b.status) || a.name.localeCompare(b.name)));
  return out;
}
function dbody() {
  const list = filtered(), notes = !DF.st && !DF.ty && !DF.q ? notices() : [], kept = DF.side === 'test' ? items().filter(e => e.kept) : [];
  let html = notes.length ? `<section class="dgr"><h3>${t('Attention')}<span class="num muted">${notes.length}</span></h3>${notes.map(noticeRow).join('')}</section>` : '';
  if (!list.length)
    html += `<div class="empty">${ic('ok')}<p>${listed().length ? t('Nothing with these filters.') : DF.side === 'test' ? t('Your testing copy is the same as the project.') : t('Nothing changed since {0}.', d0())}</p></div>`;
  else html += groups(list).map(([f, a]) => `<section class="dgr"><h3>${esc(famName(f))}<span class="num muted">${a.length}</span></h3>${a.map(drow).join('')}</section>`).join('');
  if (kept.length)
    html += `<section class="dgr kept"><button class="lk muted" data-act="dkept">${DF.showKept ? t('Hide the ones left as they are') : tn(kept.length, '{0} left as it is, not listed. Show it', '{0} left as they are, not listed. Show them')}</button>${DF.showKept ? kept.map(drow).join('') : ''}</section>`;
  if (DF.data) html += `<p class="faint foot">${t('{0} files identical. Compared at {1}.', nf(DF.data.identical), clockOf(new Date(DF.at)))}</p>`;
  return html;
}

/* ---- the file on the right ---- */
const LIGHT = { yes: 'has it', old: 'older version', edited: 'changed', no: 'not there' };
function lights(e) {
  const l = DF.side === 'test' ? [['Project', e.lights.project], ['My test', e.lights.test], [null, e.lights.release]] : [['Project', e.lights.project], [null, e.lights.release]];
  return `<div class="lights">${l.map(([n, v]) => `<div class="${v === 'no' ? '' : 'on'}">${ic(v === 'no' ? 'minus' : 'ok', 's')}<span>${n ? t(n) : esc(d0())}</span><b>${t(LIGHT[v])}</b></div>`).join('')}</div>`;
}
const ACTLABEL = {
  update: ['Update my testing copy'], addKeys: ['Add the new keys'], toProject: ['Send to the project'], useProject: ["Use the project's"],
  removeTest: ['Delete from test', 'ghost bad'], removeProject: ['Delete from the project', 'ghost bad'], restore: ['Restore in test'],
  replaceRemove: ['Copy and delete the previous'],
};
const ACTHINT = { replaceRemove: 'Yours goes to the project under its own name; the previous file is deleted and what named it names yours' };
/* a choice's button: while the file has one waiting they are off, and the one chosen turns */
function choice(e, action, cls, label, hint) {
  const p = pendingOf(e.rel), mine = p?.action === action;
  return `<button class="btn ${cls} ${mine ? 'going' : ''}" data-act="dact" data-x="${action}|${esc(e.rel)}"${hint ? ` title="${esc(t(hint))}"` : ''} ${p ? 'disabled' : ''}>${mine ? turning(p) : ''}${label}</button>`;
}
function working(e) {
  const p = pendingOf(e.rel);
  return p ? `<p class="working" role="status">${turning(p)}<span>${t(p.now ? 'Working on it…' : 'Waiting its turn…')}</span></p>` : '';
}
function actions(e) {
  const chips = e.actions.map((a, i) => {
    if (a === 'open') return `<button class="btn ${i ? 'ghost' : 'pri'}" data-act="openFile" data-x="${esc(dpath(e))}">${ic('folder', 's')}${t('Show in folder')}</button>`;
    if (a === 'reveal') return '';
    if (a === 'keep') return e.kept ? '' : choice(e, a, '', e.status === 'onlyTest' ? t('Keep only in test') : t('Leave as it is'));
    const [label, cls] = ACTLABEL[a];
    return choice(e, a, cls || (i ? '' : 'pri'), t(label), ACTHINT[a]);
  });
  if (DF.side === 'test') {
    const file = e.lights.test !== 'no' ? 'Launcher/dist/server/' + dshort(e) : dpath(e);
    chips.push(`<button class="btn ghost" data-act="openFile" data-x="${esc(file)}">${ic('folder', 's')}${t('Show in folder')}</button>`);
  }
  if (e.kept) chips.unshift(`<button class="btn pri" data-act="dunkeep" data-x="${esc(e.rel)}">${t('Put it back in the list')}</button>`);
  return `<div class="chips">${chips.join('')}</div>`;
}
const whenShort = v => v ? new Date(v).toLocaleDateString(LOCALE, { day: '2-digit', month: '2-digit' }) + ' ' + t('at {0}', clockOf(new Date(v))) : '';
function twin(e) {
  if (!e.twin || DF.side !== 'test') return '';
  const line = (f, newer) => `<dd><span class="mono">${esc(f.id)}</span>, ${whenShort(f.when)}${f.madeBy ? ', ' + t(MADE[f.madeBy] || f.madeBy) : ''}${newer ? `. <b>${t('This is the newest.')}</b>` : ''}</dd>`;
  // the newest one is the button that stands out
  const pick = (action, side, label, hint) => choice(e, action, 'sm ' + (e.twin.newer === side ? 'pri' : ''), t(label), hint);
  return `<section class="twin"><h3>${t('Two AIs for the same unit')}</h3><dl><dt>${t('In test')}</dt>${line(e.twin.test, e.twin.newer === 'test')}<dt>${t('In the project')}</dt>${line(e.twin.project, e.twin.newer === 'project')}</dl><div class="chips">${pick('twinProject', 'project', "Keep the project's", "The one in your test is deleted (a copy goes to _backup)")}${pick('twinTest', 'test', 'Keep the one in test', "The project's file gets what yours has and keeps its name")}</div></section>`;
}
function warningText(w) {
  const rel = r => `<span class="mono">${esc(r.replace(/\\/g, '/'))}</span>`, list = l => l.map(rel).join(', ');
  switch (w.code) {
    case 'conflict': return t('The project already has another one of this: {0} ({1}).', rel(w.rel), t({ place: 'a map of the same place', id: 'the same id', roomName: 'a room with the same name', name: 'the same name, in another folder', unit: 'the same unit' }[w.why] || w.why));
    case 'needs': return t('It uses {0}, which only your testing copy has: send that one too.', list(w.list));
    case 'alsoNew': return t('Another new file of yours is for the same thing: {0}.', list(w.list));
    case 'uses': return t('The project still names "{0}" in {1}.', esc(w.detail), list(w.list));
    case 'dungeonsUses': return t('dungeons.json uses the previous map: a renamed map needs an entry in DungeonListDefaults.Renames.cs, or old installs lose it.');
    case 'noMadeBy': return t('No "madeBy": the release build stops on this file until it says how it was made.');
    case 'invalid': return t('This file could not be read as JSON.');
    case 'editedSince': return t('You changed it after the project removed it.');
    case 'settings': return t('A settings file in the project is what new installs get: check the differences for values that are only yours.');
    case 'setup': return t('The setup "{0}" is on: this file holds its test values, so it does not go to the project. Turn it off first, in Defaults.', esc(w.detail));
    default: return esc(w.code);
  }
}
const warnings = e => e.warnings.map(w => `<div class="note">${ic(w.code === 'settings' ? 'info' : 'warn', 's')}<span>${warningText(w)}</span></div>`).join('');

// who the file reaches, said in a line
function reach(e) {
  if (DF.side === 'test') return e.status === 'onlyTest' ? t('Nobody, until it goes to the project') : e.status === 'removed' ? t('Only your PC: the release no longer has it') : t('Only your PC');
  if (e.status === 'gone') return t('Players who update lose it');
  return e.type === 'config' ? t('New installs. Players who update keep their settings and only get new keys') : t('New installs and players who update');
}
// settings keys, or the differences asked for this file
function diffSection(e) {
  const release = DF.side === 'release';
  const head = release ? [t('Field'), esc(t('In {0}', d0())), t('In the project')] : [t('Field'), t('In test'), t('In the project')];
  const table = rows => `<div class="fd"><div class="hd">${head.map(h => `<span>${h}</span>`).join('')}</div>${rows.map(([k, a, b]) => `<div><span class="mono">${esc(k)}</span><span class="old">${a === null ? `<i>${t('not there')}</i>` : esc(a.replace(/^"|"$/g, ''))}</span><span class="new">${b === null ? `<i>${t('not there')}</i>` : esc(b.replace(/^"|"$/g, ''))}</span></div>`).join('')}</div>`;
  if (e.keys) return e.keys.length ? `<section><h3 class="num">${tn(e.keys.length, '{0} key differs', '{0} keys differ')}</h3>${table(e.keys.slice(0, 40))}</section>`
    : `<section><p class="muted">${t('The values are the same: only comments or formatting differ.')}</p></section>`;
  const both = release ? e.status === 'changed' : ['stale', 'testEdited', 'both'].includes(e.status);
  if (!both) return '';
  const key = DF.side + '|' + e.rel, got = DF.details[key];
  if (!got) { askDetail(e, release, key); return `<section><h3>${t('Differences')}</h3><p class="muted">${t('Comparing…')}</p></section>`; }
  if (got.error) return `<section><h3>${t('Differences')}</h3><p class="muted">${esc(got.error)}</p></section>`;
  if (got.lines) return got.total ? `<section><h3 class="num">${tn(got.total, '{0} line differs', '{0} lines differ')}</h3><div class="fd lines">${got.lines.map(([s, l]) => `<div class="${s === '+' ? 'add' : 'del'}"><span class="mono">${s}</span><span class="mono">${esc(l)}</span></div>`).join('')}</div></section>` : '';
  if (got.unreadable) return `<section><p class="muted">${t('This file could not be read as JSON.')}</p></section>`;
  if (!got.total) return `<section><p class="muted">${t('The values are the same: only comments or formatting differ.')}</p></section>`;
  return `<section><h3 class="num">${tn(got.total, '{0} field differs', '{0} fields differ')}</h3>${table(got.rows)}${got.total > got.rows.length ? `<p class="muted more">${t('Showing the first {0}.', nf(got.rows.length))}</p>` : ''}</section>`;
}
function askDetail(e, release, key) {
  if (DF.details[key] === null) return;
  DF.details[key] = null;
  Host.call('diffDetail', { rel: e.rel, release }).then(d => { DF.details[key] = d; }, err => { DF.details[key] = { error: err.message }; })
    .then(() => { if (R.page === 'differences' && DF.cur === e.rel) drawInsp(); });
}

function noticeInsp(n) {
  if (n.kind === 'world')
    return `<div class="insp"><h2>world-enemies.json</h2><p class="muted">${t('Server > Open world > Enemies writes it: the AI and the formation you chose for each biome. It exists only in your testing copy. The release does not take it, so players run the default of each unit.')}</p><div class="chips"><button class="btn" data-act="openFile" data-x="Launcher/dist/server/world-enemies.json">${ic('folder', 's')}${t('Show in folder')}</button></div></div>`;
  const x = n.x;
  return `<div class="insp"><div class="dh">${x.picture ? `<span class="dic pic" style="--s:64px"><img src="${esc(x.picture)}" alt=""></span>` : `<span class="dic" style="--s:64px">${ic('warn')}</span>`}<div style="min-width:0"><h2>${esc(x.name)}</h2><p class="mono faint">${esc(x.unit)}</p></div></div>
    <p class="muted">${t('When two open-world AI files name one unit, the server picks neither: the unit runs the generic AI (generic_chase), unless a formation or the host picks one. Keep one of them.')}</p>
    <dl class="kv">${Object.entries(x.sides).map(([s, ids]) => `<dt>${esc(sideName(s))}</dt><dd>${ids.map(i => `<span class="mono">${esc(i)}</span>`).join('<br>')}</dd>`).join('')}</dl>
    ${x.picked ? `<div class="note">${ic('info', 's')}<span>${t('In your test it does not show: world-enemies.json picks one for you. Players do not get that file.')}</span></div>` : ''}</div>`;
}

// a long fight description would push everything else out of sight
function description(e) {
  if (!e.desc) return '';
  const long = e.desc.length > 340, all = DF.more.has(e.rel);
  return `<section><h3>${e.type === 'ai' ? t('What it does') : t('What it is')}</h3><p class="muted desc ${long && !all ? 'clamp' : ''}">${esc(e.desc)}</p>${long ? `<button class="lk muted more" data-act="dmore" data-x="${esc(e.rel)}">${all ? t('Show less') : t('Show all')}</button>` : ''}</section>`;
}
ACT.dmore = rel => { DF.more.has(rel) ? DF.more.delete(rel) : DF.more.add(rel); drawInsp(); };

function dinsp() {
  if (DF.cur?.startsWith('notice:')) { const n = notices().find(x => 'notice:' + x.id === DF.cur); if (n) return noticeInsp(n); }
  const e = items().find(x => x.rel === DF.cur);
  if (!e) return `<div class="empty" style="height:100%">${ic('diff')}<p>${t('Pick a file to see what changes.')}</p></div>`;
  return `<div class="insp"><div class="dh">${dpic(e, 64)}<div style="min-width:0"><h2>${esc(e.name)}</h2><p class="mono faint">${esc(dshort(e))}</p></div></div>
  ${lights(e)}${working(e)}${actions(e)}${twin(e)}${warnings(e)}
  ${description(e)}
  <dl class="kv">${e.author ? `<dt>${t('Made by')}</dt><dd>${byline(e)}</dd>` : ''}${e.states ? `<dt>${t('States')}</dt><dd class="num">${e.states}</dd>` : ''}<dt>${t('Who gets it')}</dt><dd>${reach(e)}</dd></dl>
  ${diffSection(e)}</div>`;
}
function drawInsp() {
  const i = $('#dinsp');
  if (!i) return;
  const at = i.scrollTop;
  i.innerHTML = closer() + dinsp();
  i.scrollTop = at;
}

/* ---- asking the program ---- */
async function loadDiff() {
  if (DF.loading) { DF.again = true; return; }
  DF.loading = true; DF.error = '';
  if (R.page === 'differences') render(true);
  try {
    DF.data = await Host.call('differences');
    DF.at = Date.now(); DF.details = {};
  } catch (e) { DF.error = e.message; }
  DF.loading = false;
  if (R.page === 'differences') render(true);
  if (R.page === 'home') render(true);
  if (DF.again) { DF.again = false; loadDiff(); }
}
// a script just ran (a build): the list may be old
Host.on('history', () => { DF.at = 0; if (R.page === 'differences' || R.page === 'home') loadDiff(); });
window.addEventListener('focus', () => { if (R.page === 'differences' && !DF.loading && !DF.job && Date.now() - DF.at > 15000) loadDiff(); });
/* from another screen: show one row */
ACT.dopen = x => { Object.assign(DF, { side: 'test', st: '', ty: '', q: '', cur: x, reveal: true }); go('differences'); };

// what is being done, in place of the subtitle: always in view, and it moves nothing
function diffProgress() {
  const text = DF.job ? DF.job.what + (DF.jobs.length ? ' · ' + t('{0} more in the queue', nf(DF.jobs.length)) : '') : DF.loading && DF.data ? t('Checking the files again…') : '';
  return text ? `<p class="sub work" role="status">${ic('load', 's spin')}<span class="trunc">${esc(text)}</span></p>` : '';
}

page('differences', {
  name: 'Differences',
  title: () => `<h1>${t('Differences')}</h1>${diffProgress() || `<p class="sub">${DF.side === 'test' ? t('What the project has and your testing copy does not, and the other way round') : t('Everything that came in since {0}', esc(d0() || '…'))}</p>`}`,
  actions: () => {
    if (DF.side !== 'test' || !DF.data) return '';
    const bulk = [DF.job, ...DF.jobs].some(j => j?.bulk), n = items('test').filter(e => e.update && !e.kept && !pendingOf(e.rel)).length;
    return n || bulk ? `<button class="btn pri" data-act="dbulk" ${bulk ? 'disabled' : ''}>${ic(bulk ? 'load' : 'box', bulk ? 'spin' : '')}<span class="lg num">${bulk ? t('Updating…') : t('Update my testing copy ({0})', nf(n))}</span></button>` : '';
  },
  html() {
    if (!DF.data) {
      return DF.error
        ? `<div class="page"><div class="empty">${ic('warn')}<p>${esc(DF.error)}</p><button class="btn pri" data-act="drefresh">${t('Try again')}</button></div></div>`
        : `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Comparing the project, your testing copy and the last release…')}</p></div></div>`;
    }
    if (DF.side === 'test' && !DF.data.testCopy)
      return `<div class="page"><div class="empty">${ic('box')}<p>${t('There is no testing copy yet (Launcher\\dist\\server).')}</p><button class="btn pri" data-go="scripts/build">${t('Build the testing version')}</button><button class="btn ghost" data-act="dside" data-x="release">${t('Project and release {0}', d0())}</button></div></div>`;
    const all = listed(), count = k => all.filter(e => e.status === k).length, types = Object.keys(DTYPES).filter(k => all.some(e => e.type === k));
    if (DF.st && !count(DF.st)) DF.st = '';
    if (DF.ty && !types.includes(DF.ty)) DF.ty = '';
    const list = filtered();
    if (!DF.cur || !(DF.cur.startsWith('notice:') ? notices().some(n => 'notice:' + n.id === DF.cur) : items().some(e => e.rel === DF.cur)))
      DF.cur = list.length ? groups(list)[0][1][0].rel : notices().length ? 'notice:' + notices()[0].id : null;
    return `<div class="split"><div class="l"><div class="tools">
      ${DF.data.tag ? `<div class="seg"><button data-act="dside" data-x="test" aria-pressed="${DF.side === 'test'}">${t('Project and my test')}</button><button data-act="dside" data-x="release" aria-pressed="${DF.side === 'release'}">${t('Project and release {0}', esc(d0()))}</button></div>` : ''}
      <label class="field find2">${ic('find', 's')}<input value="${esc(DF.q)}" data-in="dq" placeholder="${t('Unit, file or author')}" aria-label="${t('Filter')}"></label>
      <button class="btn icon ghost" data-act="drefresh" title="${t('Compare again')}" aria-label="${t('Compare again')}">${ic(DF.loading ? 'load' : 're', DF.loading ? 'spin' : '')}</button>
      <div class="chips row"><button class="chip" aria-pressed="${!DF.st}" data-act="dst" data-x="">${t('All')}<b>${all.length}</b></button>${DCHIPS[DF.side].filter(s => count(s[0])).map(s => `<button class="chip" aria-pressed="${DF.st === s[0]}" data-act="dst" data-x="${s[0]}">${ic(DS[s[0]][1], 's')}${t(s[1])}<b>${count(s[0])}</b></button>`).join('')}<span class="grow"></span><select class="sel" data-in="dty" aria-label="${t('Type')}"><option value="">${t('Any type')}</option>${types.map(k => `<option value="${k}" ${DF.ty === k ? 'selected' : ''}>${t(DTYPES[k][0])} (${all.filter(e => e.type === k).length})</option>`).join('')}</select></div>
    </div>${DF.error ? `<div class="note err">${ic('warn', 's')}<span>${esc(DF.error)}</span></div>` : ''}<div class="list" id="dlist" data-keep="dl">${dbody()}</div></div><aside class="r" data-keep="di" id="dinsp" aria-label="${t('Chosen file')}">${closer()}${dinsp()}</aside></div>`;
  },
  after() {
    if (DF.reveal && DF.data) { DF.reveal = false; $('.split')?.classList.add('open'); $('#dlist .drow.on')?.scrollIntoView({ block: 'center' }); }
    if (!DF.loading && !DF.job && (DF.data ? Date.now() - DF.at > 60000 : !DF.error)) loadDiff();
  },
  key(e) {
    if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp' && e.key !== 'Enter') return;
    const rows = $$('#dlist .drow'), at = rows.findIndex(r => r.dataset.x === DF.cur);
    if (!rows.length) return;
    if (e.key === 'Enter') { const r = document.activeElement?.closest?.('.drow'); if (r) ACT.dcur(r.dataset.x); return; }
    e.preventDefault();
    const next = rows[Math.max(0, Math.min(rows.length - 1, at + (e.key === 'ArrowDown' ? 1 : -1)))];
    ACT.dcur(next.dataset.x); next.focus({ preventScroll: true }); next.scrollIntoView({ block: 'nearest' });
  },
});

ACT.dside = x => { DF.side = x; DF.st = ''; DF.ty = ''; DF.cur = null; render(); };
ACT.dst = x => { DF.st = x; render(true); };
ACT.dty = x => { DF.ty = x; render(true); };
ACT.dq = x => { DF.q = x; $('#dlist').innerHTML = dbody(); };
ACT.dcur = x => {
  DF.cur = x;
  $$('#dlist .drow').forEach(r => r.classList.toggle('on', r.dataset.x === x));
  const i = $('#dinsp'); i.innerHTML = closer() + dinsp(); i.scrollTop = 0;
  $('.split').classList.add('open');
};
ACT.drefresh = () => loadDiff();
ACT.dkept = () => { DF.showKept = !DF.showKept; $('#dlist').innerHTML = dbody(); };

/* ---- doing it ---- */
const DONE_TEXT = {
  update: n => t('{0}: testing copy updated. The old version is in _backup.', n), addKeys: n => t('{0}: the new keys are in your test.', n),
  toProject: n => t('{0} went to the project.', n), useProject: n => t("{0}: your test has the project's now. Yours is in _backup.", n),
  removeTest: n => t('{0} left the testing copy. A copy is in _backup.', n), removeProject: n => t('{0} deleted from the project. A copy is in _backup.', n),
  restore: n => t('{0} is back in your test.', n), replaceRemove: n => t('{0} went to the project and the previous one was deleted.', n),
  keep: n => t('{0} stays as it is and leaves this list.', n), twinProject: n => t("The project's stays. Yours went to _backup."),
  twinTest: n => t('The one in test went to the project, in place of the other.'),
};
/* Choices are done one at a time, in the order they were made. Each shows at once and waits its turn, so no click is
   lost or silent; the files are compared again when none is left. */
function queueJob(job) {
  DF.jobs.push(job);
  if (DF.job) diffRedraw();
  else work();
}
async function work() {
  while ((DF.job = DF.jobs.shift() || null)) {
    diffRedraw();
    try { await DF.job.run(); }
    catch (e) { toast(esc(e.message)); }
  }
  side();
  loadDiff();
}
const diffRedraw = () => R.page === 'differences' || R.page === 'home' ? render(true) : side();
function choose(list, done, bulk) {
  queueJob({
    list, bulk, what: bulk ? t('Updating your testing copy…') : t('Applying your choice for {0}…', items('test').find(e => e.rel === list[0].rel)?.name || list[0].rel),
    run: async () => {
      const r = await Host.call('diffApply', { actions: list });
      settle(list, r);
      if (!r.skipped?.length) return toast(done, undoOf(r));
      // something stopped some of them: say what, and offer Undo only if something did change
      const why = r.why?.[r.skipped[0]];
      toast(t('Not done: {0}', esc(r.skipped.join(', '))) + (why ? `<br>${esc(why)}` : ''), r.changed ? undoOf(r) : null, undefined, 12000);
    },
  });
}
function undoOf(r) {
  if (!r.undo) return r.kept.length ? () => unkeep(r.kept) : null;
  return () => queueJob({
    list: [], what: t('Undoing…'),
    run: async () => {
      const u = await Host.call('diffUndo', { stamp: r.undo });
      toast(u.left.length ? t('Undone, except the files changed again since: {0}', esc(u.left.map(f => f.split(/[\\/]/).pop()).join(', '))) : t('Undone.'));
    },
  });
}
// What a choice surely did shows at once (the comparison that follows has the last word), and the file shown moves on to
// the next one in the list, so that the next choice is one click away.
function settle(list, r) {
  const data = items('test'), order = $$('#dlist .drow').map(x => x.dataset.x), gone = new Set();
  for (const { rel, action } of list) {
    const e = data.find(x => x.rel === rel);
    if (!e || r.skipped?.includes(rel)) continue;
    if (r.kept.includes(rel)) e.kept = true;
    else if (action === 'addKeys' || (action === 'update' && e.actions.includes('addKeys'))) continue;   // other keys may still differ
    else data.splice(data.indexOf(e), 1);
    gone.add(rel);
  }
  if (!gone.has(DF.cur)) return;
  const at = order.indexOf(DF.cur);
  DF.cur = order.slice(at + 1).find(x => !gone.has(x)) ?? order.slice(0, Math.max(at, 0)).reverse().find(x => !gone.has(x)) ?? null;
  const insp = $('#dinsp');
  if (insp) insp.scrollTop = 0;
}
function unkeep(rels) {
  items('test').forEach(e => { if (rels.includes(e.rel)) e.kept = false; });
  diffRedraw();
  Host.call('diffUnkeep', { rels }).catch(e => toast(esc(e.message))).then(loadDiff);
}
ACT.dact = x => {
  const [action, rel] = x.split('|'), e = items('test').find(i => i.rel === rel);
  if (!e || pendingOf(rel)) return;
  const run = () => choose([{ rel, action }], DONE_TEXT[action](esc(e.name)));
  const confirmFirst = action === 'removeProject' ? t('It will no longer be in the project, so players who update lose it too.')
    : action === 'replaceRemove' ? t('The previous file is deleted from the project and every file that names it points at this one.')
    : action === 'toProject' && e.type === 'config' ? t('New installs would get your values. Check the differences on the right first.') : '';
  if (!confirmFirst) return run();
  const [title, yes] = { removeProject: ['Delete from the project', 'Delete'], replaceRemove: ['Copy and delete the previous', 'Copy and delete'] }[action] || ['Send to the project', 'Send'];
  const v = modal(t(title),
    `<div class="mb"><p><b>${esc(e.name)}</b>${e.name === dshort(e) ? '' : ` <span class="mono muted">${esc(dshort(e))}</span>`}</p><p class="muted" style="margin-top:8px">${confirmFirst}</p></div><footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-go-on>${t(yes)}</button></footer>`, 520);
  $('[data-go-on]', v).onclick = () => { v.end(); run(); };
};
ACT.dunkeep = rel => unkeep([rel]);
ACT.dbulk = () => {
  const list = items('test').filter(e => e.update && !e.kept && !pendingOf(e.rel)).map(e => ({ rel: e.rel, action: 'update' }));
  if (list.length) choose(list, tn(list.length, '{0} file updated in your test. The old version is in _backup.', '{0} files updated in your test. The old versions are in _backup.'), true);
};
