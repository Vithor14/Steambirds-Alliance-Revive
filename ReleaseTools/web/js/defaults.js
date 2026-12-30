/* Defaults: what each setting is worth in the release, after an update and in my test, and named setups (from the
   prototype's s-diff.js). Values travel as JSON text, the way the program compares them. */
const PF = {
  g: 'world.json', f: 'ver', q: '', su: '', ed: new Map(), data: null, rows: new Map(),
  loading: false, busy: false, again: false, error: '', at: 0,
};

/* ---- reading ---- */
async function loadDefaults() {
  if (PF.loading) { PF.again = true; return; }
  PF.loading = true; PF.error = '';
  try {
    const data = await Host.call('defaults');
    PF.data = data; PF.rows = new Map(data.settings.map(s => [s.id, s])); PF.at = Date.now();
    for (const [id, v] of PF.ed) if (!PF.rows.has(id) || PF.rows.get(id).value === v) PF.ed.delete(id);
    S.setup = data.setups.active?.name ?? null;
  } catch (e) { PF.error = e.message; PF.at = Date.now(); }   // a failed read is not asked again right away
  PF.loading = false;
  if (PF.su === '*') PF.su = PF.data?.setups.active?.id || '';
  if (R.page === 'defaults' || R.page === 'home') { if (!typing()) render(true); } else statusBar();
  if (PF.again) { PF.again = false; loadDefaults(); }
}
const typing = () => document.activeElement?.matches?.('main input');
Host.on('history', () => { PF.at = 0; if (R.page === 'defaults' || R.page === 'home') loadDefaults(); });
window.addEventListener('focus', () => { if (R.page === 'defaults' && !PF.loading && Date.now() - PF.at > 15000) loadDefaults(); });

/* ---- values ---- */
const canon = json => { try { return JSON.stringify(JSON.parse(json)); } catch { return null; } };
// the way the files write lists and objects on one line
const styled = v => Array.isArray(v) ? '[' + v.map(styled).join(', ') + ']'
  : v && typeof v === 'object' ? (Object.keys(v).length ? '{ ' + Object.entries(v).map(([k, x]) => JSON.stringify(k) + ': ' + styled(x)).join(', ') + ' }' : '{}')
  : JSON.stringify(v);
const now = s => PF.ed.get(s.id) ?? s.value;
// what someone who updates gets when the key is not in their file
const updater = (s, e) => s.follows ? e : s.other;
const short = json => json.length > 60 ? json.slice(0, 57) + '…' : json;

function vfmt(json, s) {
  if (json === null || json === undefined) return `<i class="faint">${t('not there')}</i>`;
  if (json === 'true') return t('on');
  if (json === 'false') return t('off');
  if (s?.kind === 'long') return tn(countOf(json), '{0} entry', '{0} entries');
  if (json.startsWith('"')) { const text = JSON.parse(json); return text === '' ? `<i class="faint">${t('empty')}</i>` : esc(short(text)); }
  return esc(short(json));
}
const countOf = json => { const v = JSON.parse(json); return Array.isArray(v) ? v.length : Object.keys(v).length; };

/* ---- who gets the value ---- */
function who(s) {
  const e = now(s), u = updater(s, e), r = s.release, edited = PF.ed.has(s.id);
  if (!PF.data.tag) return `<span class="faint">${t('everyone')}</span>`;
  const st = (cls, icon, text) => `<span class="st ${cls}">${ic(icon, 's')}${t(text)}</span>`;
  // a list is not said in a line: what matters is whose list stays
  const gets = (text, v) => s.kind !== 'long' ? `<span class="muted">${t(text)} <b class="num">${vfmt(v, s)}</b></span>`
    : `<span class="muted">${t(s.isNew ? 'whoever updates gets the value in the code' : 'whoever updates keeps their own list')}</span>` +
      (s.id === 'dungeons.json|dungeons' ? `<span class="muted">${t('a new dungeon is added to it once')}</span>` : '');
  if (s.isNew) {
    if (u === e) return st('good', 'ok', 'everyone gets it') + `<span class="muted">${t('new key')}</span>`;
    if (u === null) return st('acc', 'info', 'new installs get this') + `<span class="muted">${t('whoever updates gets the value in the code')}</span>`;
    return (s.written ? st('warn', 'swap', 'different on purpose') : st('acc', 'info', 'new installs only')) + gets('whoever updates gets', u);
  }
  if (s.written && u !== e && e === r) return st('warn', 'swap', 'different on purpose') + gets('updating from an older version gives', u);
  if (s.written && edited && u === e && r === e) return st('good', 'ok', 'the same for everyone') + gets('whoever updates already has', e);
  if (e !== r) return st('acc', 'info', 'new installs only') + gets('whoever updates keeps', r) + (s.written && u !== r && u !== e ? gets('from before the key', u) : '');
  return `<span class="faint">${t('everyone')}</span>`;
}

/* the last column: the release's value when it says something, and the testing copy's when it differs */
function last(s) {
  const e = now(s), parts = [];
  if (PF.data.tag && (s.isNew || PF.ed.has(s.id) || e !== s.release)) {
    if (s.kind === 'long' && s.release !== null) {
      const n = entryChanges(s.release, e).length;
      parts.push(`<span class="muted">${(n ? tn(n, '{0} entry differs from {1}', '{0} entries differ from {1}') : t('only the order differs from {1}')).replace('{1}', esc(PF.data.tag))}</span>`);
    } else parts.push(`<span class="muted">${t('in {0}', PF.data.tag)}</span> ${vfmt(s.release, s)}`);
  }
  if (PF.data.testCopy) {
    if (s.test === null) parts.push(`<span class="st warn">${ic('warn', 's')}${t('missing in the test')}</span>`);
    else if (s.test !== s.value) parts.push(`<span class="muted">${t('in my test')}</span> <b>${vfmt(s.test, s)}</b>`);
  }
  const setup = activeSetup();
  if (setup && s.id in setup.values) parts.push(`<span class="tag" title="${esc(t('The testing copy holds the value of the setup that is on'))}">${esc(setup.name)}</span>`);
  if (PF.f === 'test' && s.test !== null && s.test !== s.value && !(setup && s.id in setup.values))
    parts.push(`<button class="btn sm ghost" data-act="pbring" data-x="${esc(s.id)}">${ic('up', 's')}${t('Use my test value')}</button>`);
  return parts.map(p => `<div>${p}</div>`).join('');
}

/* ---- the control of a row ---- */
function control(s) {
  const v = now(s), id = esc(s.id);
  if (s.kind === 'bool') return `<button class="tgl" role="switch" aria-checked="${v === 'true'}" data-act="pset" data-x="${id}" aria-label="${esc(s.title)}"><i></i>${v === 'true' ? t('On') : t('Off')}</button>`;
  if (s.kind === 'choice') return `<div class="seg wrap">${s.choices.map(c => `<button data-act="popt" data-x="${id}|${esc(c)}" aria-pressed="${v === JSON.stringify(c)}">${esc(c)}</button>`).join('')}</div>`;
  if (s.kind === 'long') return `<button class="btn sm" data-act="plong" data-x="${id}">${ic('txt', 's')}${tn(s.items, 'See the {0} entry', 'See the {0} entries')}</button>`;
  const text = s.kind === 'text' && v.startsWith('"') ? JSON.parse(v) : v;
  const note = s.noteValue !== null && s.noteValue !== undefined && v === String(s.noteValue) ? `<span class="faint vn">${esc(s.valueNote)}</span>` : '';
  return `<label class="field" style="width:${s.kind === 'number' ? 104 : 214}px"><input value="${esc(text)}" data-in="pnum" data-k="${id}" aria-label="${esc(s.title)}" spellcheck="false" autocomplete="off" ${s.kind === 'number' ? 'inputmode="decimal"' : ''}></label>${note}`;
}

const cross = () => PF.f !== '' || PF.q !== '';
function prow(s) {
  return `<article class="prow ${PF.ed.has(s.id) ? 'ed' : ''}" data-id="${esc(s.id)}"><div class="m"><h3>${esc(s.title)}</h3>${s.desc ? `<p class="muted">${esc(s.desc)}</p>` : ''}<p class="mono faint">${cross() ? esc(s.file) + ' › ' : ''}${esc(s.key)}</p></div><div class="c">${control(s)}</div><div class="w">${who(s)}</div><div class="v num">${last(s)}</div></article>`;
}

/* ---- which rows each view holds ---- */
const all = () => PF.data?.settings || [];
const differsForUpdaters = s => !s.isNew && s.written && s.other !== null && s.other !== s.value;
const changedSince = s => !!PF.data?.tag && !s.isNew && s.release !== s.value;
const toCheck = s => s.isNew || differsForUpdaters(s) || changedSince(s);
const inTest = s => PF.data?.testCopy && (s.test === null || s.test !== s.value);
function matching() {
  if (PF.q) { const words = fold(PF.q).split(/\s+/).filter(Boolean); return all().filter(s => { const hay = fold(`${s.title} ${s.key} ${s.file} ${s.desc}`); return words.every(w => hay.includes(w)); }); }
  if (PF.f === 'ver') return all().filter(toCheck);
  if (PF.f === 'ed') return all().filter(s => PF.ed.has(s.id));
  if (PF.f === 'test') return all().filter(inTest);
  return all().filter(s => s.file === PF.g);
}

const empty = text => `<div class="empty">${ic('ok')}<p>${text}</p></div>`;
function section(title, note, rows) { return rows.length ? `<section class="pgr"><h2>${title}</h2><p class="muted">${note}</p>${rows.map(prow).join('')}</section>` : ''; }
function pbody() {
  const list = matching();
  if (PF.q) return list.map(prow).join('') || `<div class="empty">${ic('find')}<p>${t('No setting with that name.')}</p></div>`;
  if (PF.f === 'ver') {
    const tag = PF.data.tag || '';
    return section(t('New since {0}', esc(tag)), t('They did not exist in {0}. Whoever updates gets the value shown beside each one.', esc(tag)), list.filter(s => s.isNew)) +
      section(t('Different for whoever updates'), t('A new install starts with the new rule. Whoever already plays keeps the one they had.'), list.filter(differsForUpdaters)) +
      section(t('Changed since {0}', esc(tag)), t('Only new installs get the new value. Whoever updates keeps the one of {0}.', esc(tag)), list.filter(s => changedSince(s) && !differsForUpdaters(s)))
      || empty(t('Nothing to check: everything in the release is worth the same for everyone.'));
  }
  if (PF.f === 'test') {
    const set = activeSetup(), bring = list.filter(s => s.test !== null && !(set && s.id in set.values));
    const head = bring.length ? `<div class="pbarr"><p class="muted">${t('What is different in Launcher\\dist\\server. Nothing here reaches the release unless you bring it and save it.')}</p><button class="btn sm" data-act="pbringall">${ic('up', 's')}${t('Bring them all')}</button><button class="btn sm ghost" data-act="ptestsetup">${ic('box', 's')}${t('Keep as a setup')}</button></div>` : '';
    const world = PF.data.worldEnemies ? `<div class="note wnote">${ic('info', 's')}<span>${t('Your test also has world-enemies.json: the AI and the formation you chose for each biome. No release takes it, so players run each unit\'s default.')} <button class="lk" data-go="differences">${t('See differences')}</button></span></div>` : '';
    return world + head + (list.map(prow).join('') || empty(t('Your testing copy has the same settings as the project.')));
  }
  if (PF.f === 'ed') return list.map(prow).join('') || empty(t('Nothing changed here yet.'));
  const file = `<div class="pbarr"><p class="muted mono">Server\\${esc(PF.g)}</p><button class="btn sm ghost" data-act="openFile" data-x="Server\\${esc(PF.g)}">${ic('folder', 's')}${t('Show the file')}</button></div>`;
  const broken = PF.data.unreadable.includes(PF.g) ? `<div class="note err">${ic('warn', 's')}<span>${t('This file could not be read: it is not valid JSON.')}</span></div>` : '';
  return file + broken + list.map(prow).join('');
}

/* ---- the bar of unsaved changes ---- */
const pbar = () => PF.ed.size ? `<div class="bulk"><b class="n">${tn(PF.ed.size, '{0} change', '{0} changes')}</b><span class="muted">${t('not saved yet')}</span><span class="grow"></span><button class="btn sm ghost" data-act="pundo">${t('Discard')}</button><button class="btn sm" data-act="psetup">${t('Keep as a setup')}</button><button class="btn pri sm" data-act="psave" ${PF.busy || busy() ? 'disabled' : ''}>${t('Save in the project')}</button></div>` : '';

/* ---- the left list ---- */
function nav() {
  const count = f => all().filter(f).length;
  const views = [['ver', t('To check'), count(toCheck), 'eye'], ['ed', t('Changed now'), PF.ed.size, 'slid'], ['test', t('Different in my test'), count(inTest), 'swap']];
  const lists = PF.data.lists;
  return `<label class="field">${ic('find', 's')}<input value="${esc(PF.q)}" data-in="pq" placeholder="${t('Search all of them')}" aria-label="${t('Search a setting')}" spellcheck="false" autocomplete="off"></label>` +
    views.map(([k, n, x, i]) => `<button data-act="pf" data-x="${k}" aria-current="${!PF.su && !PF.q && PF.f === k}" ${x ? '' : 'disabled'}>${ic(i, 's')}<span>${n}</span><b class="num">${nf(x)}</b></button>`).join('') +
    `<button data-act="pf" data-x="lists" aria-current="${!PF.su && !PF.q && PF.f === 'lists'}">${ic('box', 's')}<span>${t('Release files')}</span>${lists.problems ? `<span class="tag hot">${nf(lists.problems)}</span>` : ''}</button><hr>` +
    PF.data.groups.map(g => `<button data-act="pg" data-x="${g.file}" aria-current="${!PF.su && !PF.q && !PF.f && PF.g === g.file}"><span>${t(g.name)}</span><b class="num">${nf(g.count)}</b></button>`).join('') +
    `<hr><h4 class="slh">${t('Setups')}</h4>` + (PF.data.setups.list.map(s => `<button data-act="su" data-x="${s.id}" aria-current="${PF.su === s.id && !PF.q}"><span>${esc(s.name)}</span>${PF.data.setups.active?.id === s.id ? `<span class="tag hot">${t('in the test')}</span>` : `<b class="num">${Object.keys(s.values).length}</b>`}</button>`).join('') || `<p class="slnote muted">${t('Change values and keep them as a setup to try them in your test.')}</p>`);
}

/* ---- setups: a name and only the values it changes; one at a time on in the testing copy ---- */
const setupOf = id => PF.data?.setups.list.find(s => s.id === id);
const activeSetup = () => PF.data?.setups.active ? setupOf(PF.data.setups.active.id) : null;
function suRow(s, id, v) {
  const row = PF.rows.get(id), [file, key] = id.split('|');
  return `<article class="prow su"><div class="m"><h3>${esc(row?.title || key)}</h3>${row?.desc ? `<p class="muted">${esc(row.desc)}</p>` : ''}<p class="mono faint">${esc(file)} › ${esc(key)}</p></div><div class="c num"><b>${vfmt(v, row)}</b></div><div class="w">${row ? `<span class="num muted"><span class="nl">${t('in the release:')} </span>${vfmt(row.value, row)}</span>` : `<span class="st warn">${ic('warn', 's')}${t('this setting is gone')}</span>`}</div><div class="v"><button class="btn icon sm ghost" data-act="suremove" data-x="${s.id}|${esc(id)}" title="${t('Take out of the setup')}" aria-label="${t('Take out of the setup')}">${ic('x', 's')}</button></div></article>`;
}
function suView(s) {
  const on = PF.data.setups.active?.id === s.id;
  return `<header class="suh"><div><input class="sun" value="${esc(s.name)}" data-ch="suname" data-k="${s.id}" aria-label="${t('Name of the setup')}" spellcheck="false" autocomplete="off"><p class="muted">${t('Kept by you, on this PC.')}</p></div><button class="tgl" role="switch" aria-checked="${on}" data-act="suon" data-x="${s.id}" ${PF.busy || busy() ? 'disabled' : ''}><i></i>${t('On in my test')}</button><button class="btn" data-act="surel" data-x="${s.id}">${ic('up')}${t('Use as the release default')}</button><button class="btn icon ghost" data-act="sudel" data-x="${s.id}" title="${t('Delete this setup')}" aria-label="${t('Delete this setup')}">${ic('del')}</button></header><div class="phd"><span>${t('Setting')}</span><span>${t('In this setup')}</span><span>${t('In the release today')}</span><span></span></div><div class="list" data-keep="su">${Object.entries(s.values).map(([id, v]) => suRow(s, id, v)).join('')}<p class="faint sun2">${t('On, it only counts in Launcher\\dist. To reach the players it has to become a default.')}</p></div>`;
}

/* ---- the release's lists of settings files, written by hand in several places ---- */
function listsView() {
  const l = PF.data.lists;
  const mark = yes => yes ? `<span class="st good">${ic('ok', 's')}</span>` : `<span class="faint">–</span>`;
  const rows = l.files.map(f => `<tr class="${f.problems.length ? 'bad' : ''}"><th scope="row" class="mono">${esc(f.name)}${f.problems.map(p => `<div class="st warn">${ic('warn', 's')}${t(p)}</div>`).join('')}${f.note ? `<div class="muted">${t(f.note)}</div>` : ''}</th><td>${mark(f.project)}</td><td>${mark(f.release)}</td><td>${mark(f.launcher)}</td><td>${mark(f.saves)}</td><td>${mark(f.docs)}</td></tr>`).join('');
  return `<div class="list" data-keep="pls"><section class="pgr"><h2>${t('Settings files in the release')}</h2><p class="muted">${t('Each list is written by hand in a different place. The zip carries what the release script lists.')}</p><div class="tbl"><table class="rlists"><thead><tr><th>${t('File')}</th><th>${t('In Server\\')}</th><th>${t('Release script')}</th><th>${t('Launcher reset')}</th><th>RecompLauncher</th><th>${t('Documentation')}</th></tr></thead><tbody>${rows}</tbody></table></div><div class="pbarr"><button class="btn sm ghost" data-act="openFile" data-x="scripts\\Build launcher release.ps1">${ic('folder', 's')}${t('Show the release script')}</button><button class="btn sm ghost" data-act="openFile" data-x="docs\\adding-content-to-the-release.md">${ic('folder', 's')}${t('Show the documentation')}</button></div></section></div>`;
}

page('defaults', {
  name: 'Defaults',
  title: () => `<h1>${t('Defaults')}</h1>${PF.busy ? `<p class="sub work" role="status">${ic('load', 's spin')}<span class="trunc">${t('Working…')}</span></p>` : `<p class="sub">${t('What goes into each release, and who gets it')}</p>`}`,
  actions: () => `<button class="btn icon ghost" data-act="preload" title="${t('Read the files again')}" aria-label="${t('Read the files again')}">${ic(PF.loading ? 'load' : 're', PF.loading ? 'spin' : '')}</button>`,
  html() {
    if (!PF.data) return PF.error
      ? `<div class="page"><div class="empty">${ic('warn')}<p>${esc(PF.error)}</p><button class="btn pri" data-act="preload">${t('Try again')}</button></div></div>`
      : `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Reading the settings…')}</p></div></div>`;
    const setup = PF.su && !PF.q ? setupOf(PF.su) : null;
    if (PF.f === 'ed' && !PF.ed.size && !PF.q) PF.f = 'ver';
    if (PF.f === 'ver' && !PF.q && !all().some(toCheck)) PF.f = '';
    const body = setup ? suView(setup) : PF.f === 'lists' && !PF.q ? listsView()
      : `<div class="phd"><span>${t('Setting')}</span><span>${t('Goes in the release')}</span><span>${t('Who gets it')}</span><span></span></div><div class="list" id="plist" data-keep="pl">${pbody()}</div>`;
    return `<div class="defs"><nav class="sl" aria-label="${t('Groups')}" data-keep="pn">${nav()}</nav><div class="dl">${PF.error ? `<div class="note err">${ic('warn', 's')}<span>${esc(PF.error)}</span></div>` : ''}${body}<div id="pbar">${pbar()}</div></div></div>`;
  },
  after() { if (!PF.loading && (PF.data ? Date.now() - PF.at > 60000 : !PF.error)) loadDefaults(); },
});

/* ---- actions ---- */
ACT.preload = () => loadDefaults();
ACT.pcheck = () => { Object.assign(PF, { f: 'ver', q: '', su: '' }); go('defaults'); };
ACT.plists = () => { Object.assign(PF, { f: 'lists', q: '', su: '' }); go('defaults'); };
ACT.pg = x => { Object.assign(PF, { g: x, f: '', q: '', su: '' }); render(); };
ACT.pf = x => { Object.assign(PF, { f: x, q: '', su: '' }); render(); };
ACT.su = x => { PF.su = x; PF.q = ''; R.page === 'defaults' ? render() : go('defaults'); };
ACT.sugo = () => { PF.su = PF.data?.setups.active?.id || '*'; PF.q = ''; go('defaults'); };
ACT.pq = x => {
  PF.q = x;
  if (x) PF.su = '';
  // while typing only the list changes, so the field keeps the focus (and a dead key its accent)
  if (x && $('#plist')) { $('#plist').innerHTML = pbody(); $$('.sl button[aria-current=true]').forEach(b => b.setAttribute('aria-current', 'false')); return; }
  render(true);
  const input = $('.sl input'); input?.focus(); input?.setSelectionRange(x.length, x.length);
};

function put(id, literal) {
  const s = PF.rows.get(id);
  literal === s.value ? PF.ed.delete(id) : PF.ed.set(id, literal);
}
ACT.pset = x => { put(x, now(PF.rows.get(x)) === 'true' ? 'false' : 'true'); render(true); };
ACT.popt = x => { const i = x.lastIndexOf('|'); put(x.slice(0, i), JSON.stringify(x.slice(i + 1))); render(true); };
ACT.pbring = x => { put(x, PF.rows.get(x).test); render(true); };
ACT.pbringall = () => {
  const set = activeSetup();
  all().filter(s => s.test !== null && s.test !== s.value && !(set && s.id in set.values)).forEach(s => put(s.id, s.test));
  PF.f = 'ed'; render();
  toast(t('Check who gets each value, and save.'));
};

// typing: the row and the bar change in place, so the field keeps the focus and the buttons stay where they are
ACT.pnum = (v, input) => {
  const s = PF.rows.get(input.dataset.k);
  let literal = null;
  if (s.kind === 'text') literal = JSON.stringify(v);
  else if (s.kind === 'number') { const n = v.trim().replace(',', '.'); if (/^-?(\d+(\.\d*)?|\.\d+)$/.test(n)) literal = JSON.stringify(Number(n)); }
  else { const c = canon(v); if (c !== null && c[0] === s.value[0]) literal = c; }
  input.closest('.field').classList.toggle('bad', literal === null);
  if (literal === null) return;
  put(s.id, literal);
  const row = input.closest('.prow');
  row.classList.toggle('ed', PF.ed.has(s.id));
  $('.w', row).innerHTML = who(s); $('.v', row).innerHTML = last(s);
  const count = $('#pbar b.n');
  if (PF.ed.size && count) count.textContent = tn(PF.ed.size, '{0} change', '{0} changes'); else $('#pbar').innerHTML = pbar();
  const ed = $('.sl [data-x=ed]');
  if (ed) { ed.disabled = !PF.ed.size; $('b', ed).textContent = nf(PF.ed.size); }
};

ACT.pundo = () => { PF.ed.clear(); render(true); };

ACT.psave = async () => {
  if (PF.busy) return;
  const changes = [...PF.ed].map(([id, v]) => { const s = PF.rows.get(id); return { file: s.file, key: s.key, value: styled(JSON.parse(v)) }; });
  PF.busy = true; render(true);
  try {
    const r = await Host.call('defaultsSave', { changes });
    PF.ed.clear();
    toast(tn(r.count, '{0} value saved in Server\\, with a line in the notes', '{0} values saved in Server\\, with lines in the notes'),
      () => Host.call('defaultsUndo', { stamp: r.undo }).then(u => {
        toast(u.left.length ? t('Undone, except the files changed again since: {0}', esc(u.left.map(f => f.split(/[\\/]/).pop()).join(', '))) : t('Undone.'));
        DF.at = 0; loadDefaults();
      }, e => toast(esc(e.message))));
    DF.at = 0;
  } catch (e) { toast(esc(e.message)); }
  await loadDefaults();
  PF.busy = false;
  render(true);
};

/* long values: read them, with what changed since the release */
function entries(json) {
  const v = JSON.parse(json), map = new Map();
  if (Array.isArray(v)) v.forEach((x, i) => map.set(x && typeof x === 'object' ? String(x.type ?? x.id ?? x.name ?? '#' + (i + 1)) : JSON.stringify(x), x));
  else Object.entries(v).forEach(([k, x]) => map.set(k, x));
  return map;
}
function entryChanges(before, after) {
  const out = [], a = entries(before), b = entries(after), show = x => esc(short(x === undefined ? '–' : JSON.stringify(x)));
  for (const [k, x] of b) {
    if (!a.has(k)) { out.push([k, t('new'), '']); continue; }
    const y = a.get(k);
    if (JSON.stringify(x) === JSON.stringify(y)) continue;
    const fields = x && typeof x === 'object' && !Array.isArray(x) ? [...new Set([...Object.keys(y), ...Object.keys(x)])].filter(f => JSON.stringify(x[f]) !== JSON.stringify(y[f])) : [];
    const what = fields.filter(f => f !== 'note').map(f => `<span class="mono">${esc(f)}</span>: ${show(y[f])} → <b>${show(x[f])}</b>`).join('<br>');
    out.push([k, t('changed'), what || (fields.includes('note') ? t('only the note') : '')]);
  }
  for (const k of a.keys()) if (!b.has(k)) out.push([k, t('removed'), '']);
  return out;
}
ACT.plong = x => {
  const s = PF.rows.get(x);
  const table = (title, rows) => rows.length ? `<h3>${title}</h3><div class="fd ch">${rows.map(([k, w, d]) => `<div><span class="mono">${esc(k)}</span><span class="muted">${w}</span><span>${d}</span></div>`).join('')}</div>` : '';
  const since = PF.data.tag && s.release !== null ? entryChanges(s.release, s.value) : [];
  const test = s.test !== null && s.test !== s.value ? entryChanges(s.value, s.test) : [];
  const value = JSON.parse(s.value);
  const pretty = JSON.stringify(value, null, 2);
  modal(esc(s.title), `<div class="mb longv"><p class="muted">${esc(s.desc)}</p>${table(t('Changed since {0}', esc(PF.data.tag || '')), since)}${table(t('Different in my test'), test)}<h3>${t('Goes in the release')}</h3><pre class="mono">${esc(pretty)}</pre></div><footer><span class="muted">${t('Lists are edited in the launcher (Server) or in the file.')}</span><span class="grow"></span><button class="btn" data-act="openFile" data-x="Server\\${esc(s.file)}">${ic('folder', 's')}${t('Show the file')}</button><button class="btn pri" data-close>${t('Close')}</button></footer>`, 760);
};

/* setups */
async function setupCall(command, args, done) {
  if (PF.busy) return null;
  PF.busy = true; render(true);
  let result = null;
  try { result = await Host.call(command, args); done && done(result); }
  catch (e) { toast(esc(e.message)); }
  await loadDefaults();
  PF.busy = false;
  render(true);
  return result;
}
const names = ids => esc(ids.map(id => PF.rows.get(id)?.title || id).slice(0, 3).join(', ') + (ids.length > 3 ? '…' : ''));
ACT.suon = x => {
  const s = setupOf(x), on = PF.data.setups.active?.id === x, count = Object.keys(s.values).length;
  if (on) setupCall('setupOff', {}, kept => toast(kept.length ? t('{0} turned off. Changed since it was turned on, and left as they are: {1}', esc(s.name), names(kept)) : t('{0} turned off. Your test is back to what it had.', esc(s.name))));
  else setupCall('setupOn', { id: x }, missing => toast(missing.length
    ? t('{0} on, but these are not in your test yet: {1}', esc(s.name), names(missing))
    : tn(count, '{1} on: {0} value changed in your test. The server reads it again by itself.', '{1} on: {0} values changed in your test. The server reads them again by itself.').replace('{1}', esc(s.name))));
};
ACT.surel = x => {
  const s = setupOf(x);
  let changed = 0;
  for (const [id, v] of Object.entries(s.values)) { if (!PF.rows.has(id)) continue; put(id, v); if (PF.ed.has(id)) changed++; }
  if (!changed) return toast(t('Those are already the values of the release.'));
  PF.su = ''; PF.q = ''; PF.f = 'ed'; render();
  toast(t('Values of {0}: check who gets each one, and save.', esc(s.name)));
};
ACT.suname = (v, input) => { if (v.trim()) setupCall('setupKeep', { id: input.dataset.k, name: v.trim() }); };
ACT.suremove = x => {
  const i = x.indexOf('|'), id = x.slice(0, i), key = x.slice(i + 1), s = setupOf(id), values = { ...s.values };
  delete values[key];
  if (!Object.keys(values).length) return ACT.sudel(id);
  setupCall('setupKeep', { id, name: s.name, values }, () => PF.data.setups.active?.id === id && toast(t('It counts the next time you turn it on.')));
};
ACT.sudel = x => {
  const s = setupOf(x), list = PF.data.setups.list, at = list.findIndex(z => z.id === x);
  setupCall('setupDelete', { id: x }, removed => {
    PF.su = (list[at + 1] || list[at - 1])?.id || '';
    toast(t('{0} deleted', esc(s.name)), () => setupCall('setupKeep', { id: '', name: removed.name, values: removed.values }, id => { PF.su = id; }));
  });
};
async function keepSetup(values, after) {
  const id = await setupCall('setupKeep', { id: '', name: t('New setup'), values });
  if (!id) return;
  after && after();
  PF.su = id; PF.q = ''; render();
  toast(tn(Object.keys(values).length, 'Setup kept with {0} value. Give it a name.', 'Setup kept with {0} values. Give it a name.'));
  const name = $('.sun'); name?.focus(); name?.select();
}
ACT.psetup = () => keepSetup(Object.fromEntries(PF.ed), () => PF.ed.clear());
ACT.ptestsetup = () => {
  const set = activeSetup();
  keepSetup(Object.fromEntries(all().filter(s => s.test !== null && s.test !== s.value && !(set && s.id in set.values)).map(s => [s.id, s.test])));
};
