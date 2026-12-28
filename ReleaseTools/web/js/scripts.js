/* the scripts of the project (from the prototype's s-scripts.js) */
const SC = { cur: null, texts: {} };
const scriptById = id => S.scripts.find(s => s.id === id);
const SHORT_STATE = { ok: 'no errors', warn: 'with warnings', fail: 'with errors', stopped: 'stopped', running: 'running', asking: 'waiting for you', window: 'waiting in its window' };
const lastText = id => {
  if (busy() && CON.run.script === id) return t(SHORT_STATE[CON.run.state]);
  const r = S.runs[id];
  return r ? `${when(r.started)} · ${t(SHORT_STATE[r.state] || r.state)}` : t('not run here yet');
};
const switchOn = (s, w) => S.switches[s.id + '.' + w.param] ?? w.default;
const textOf = (s, x) => SC.texts[s.id + '.' + x.param] ?? (x.param === 'Message' && S.version ? S.version + ': ' : '');

function optionsHtml(s) {
  if (!s.switches.length && !s.texts.length) return '';
  return `<div class="opts">` +
    s.switches.map(w => `<button class="tgl" role="switch" aria-checked="${switchOn(s, w)}" data-act="optS" data-x="${s.id}|${w.param}"><i></i>${tx(w.label)}</button>`).join('') +
    s.texts.map(x => `<label class="col"><span class="muted">${tx(x.label)}</span><span class="field"><input value="${esc(textOf(s, x))}" placeholder="${tx(x.placeholder)}" data-in="textS" data-key="${s.id}.${x.param}" spellcheck="false"></span></label>`).join('') +
    `</div>`;
}
function aheadHtml(s) {
  if (!s.ahead.length) return '';
  return `<div class="opts"><span class="muted">${t('Answers given ahead, so it does not stop')}</span>` +
    s.ahead.map(a => `<div class="pre"><span>${tx(a.label)}</span><div class="seg" role="group" aria-label="${tx(a.label)}">${[['', 'Ask'], ['Y', 'Yes'], ['N', 'No']].map(([v, n]) => `<button data-act="preS" data-x="${a.id}|${v}" aria-pressed="${(S.answers[a.id] || '') === v}">${t(n)}</button>`).join('')}</div></div>`).join('') +
    `</div>`;
}

page('scripts', {
  name: 'Scripts',
  title: () => `<h1>${t('Scripts')}</h1><p class="sub">${t('Your .ps1 files, with their questions as buttons')}</p>`,
  html() {
    if (R.arg && scriptById(R.arg)) SC.cur = R.arg;
    if (!scriptById(SC.cur)) SC.cur = scriptById(S.lastScript) ? S.lastScript : S.scripts[0]?.id;
    const s = scriptById(SC.cur);
    if (!s) return `<div class="page"><div class="empty">${ic('term')}<p>${t('There is no .ps1 file in the project folder.')}</p></div></div>`;
    const run = s.id === 'push' ? t('Check and send') : s.id === 'release' ? t('Check and build') : t('Run');
    return `<div class="scr"><nav class="sl" aria-label="${t('Scripts')}" data-keep="sl">${S.scripts.map(x => `<button data-act="pickS" data-x="${x.id}" aria-current="${x.id === s.id}">${ic(x.icon)}<span><b>${tx(x.title)}</b><span class="muted">${lastText(x.id)}</span></span>${x.onlyYou ? `<span class="tag" title="${t('Runs only when you click, never by itself')}">${t('only you')}</span>` : ''}</button>`).join('')}</nav>` +
      `<section class="sd" data-keep="sd"><div class="sh"><div><h2>${tx(s.title)}</h2><p>${tx(s.description)}</p><p class="mono faint">${esc(s.file)}</p></div>` +
      `<button class="btn pri big" data-act="runS" data-x="${s.id}" ${busy() ? `disabled title="${t('Another script is running')}"` : ''}>${ic('play')}${run}</button></div>` +
      `<div class="so">${s.summary.length ? `<ul class="plist sm">${s.summary.map(x => `<li>${ic('ok', 's')}<span>${tx(x)}</span></li>`).join('')}</ul>` : ''}${optionsHtml(s)}${aheadHtml(s)}</div>` +
      `<div class="conhost" data-view="page"></div></section></div>`;
  },
  after() { drawConsoles(); },
});

ACT.pickS = x => { SC.cur = x; S.lastScript = x; save({ lastScript: x }); go('scripts/' + x); };
ACT.optS = x => {
  const [id, param] = x.split('|'), s = scriptById(id), w = s.switches.find(w => w.param === param);
  S.switches[id + '.' + param] = !switchOn(s, w);
  save({ switches: S.switches });
  render(true);
};
ACT.textS = (value, input) => { SC.texts[input.dataset.key] = value; };
ACT.preS = x => {
  const [id, value] = x.split('|');
  if (value) S.answers[id] = value; else delete S.answers[id];
  save({ answers: S.answers });
  render(true);
};

ACT.runS = id => {
  const s = scriptById(id);
  if (!s) return;
  if (busy()) return toast(t('A script is already running. One at a time.'));
  if (s.id === 'push') return confirmPush(s);
  if (s.onlyYou) return confirmRun(s);
  startRun(s);
};

async function startRun(s) {
  const switches = {}, texts = {};
  s.switches.forEach(w => switches[w.param] = switchOn(s, w));
  s.texts.forEach(x => texts[x.param] = textOf(s, x));
  try { await Host.call('run', { script: s.id, switches, texts }); }
  catch (e) { toast(esc(t(e.message))); return; }
  S.lastScript = s.id;
  if (R.page === 'scripts') { SC.cur = s.id; if (R.arg && R.arg !== s.id) go('scripts/' + s.id); }
  else if (!$('.drawer')) ACT.console();
}

function confirmRun(s) {
  const field = s.texts.find(x => x.param === 'Version'), version = field ? textOf(s, field).trim() : '';
  const v = modal(tx(s.title), `<div class="mb"><p class="muted">${t('This builds the file the players download.')}</p><ul class="plist">${s.summary.map(x => `<li>${ic('ok', 's')}<span>${tx(x)}</span></li>`).join('')}</ul></div>` +
    `<footer><span class="muted">${t('Runs only with your click.')}</span><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-run>${ic(s.icon)}${version ? t('Build {0}', esc(version)) : t('Build (it asks the version)')}</button></footer>`, 560);
  $('[data-run]', v).addEventListener('click', () => { v.end(); startRun(s); });
}

/* sending: what goes, and what looks wrong in it */
function byFile(warnings) {   // one row per file, the serious ones first
  const rows = new Map();
  for (const w of warnings) {
    const row = rows.get(w.path) || { path: w.path, level: 'warn', texts: [] };
    row.texts.push(t(w.text));
    if (w.level === 'bad') row.level = 'bad';
    rows.set(w.path, row);
  }
  return [...rows.values()].sort((a, b) => (a.level === 'bad' ? 0 : 1) - (b.level === 'bad' ? 0 : 1) || a.path.localeCompare(b.path));
}

function previewHtml(p, message) {
  const warned = byFile(p.warnings), bad = warned.some(w => w.level === 'bad');
  return `<dl class="kv"><dt>${t('Message')}</dt><dd><b>${esc(message)}</b></dd><dt>${t('Branch')}</dt><dd>${esc(p.branch)}${p.branch !== 'main' ? ` <span class="st warn">${ic('warn', 's')}${t('the script switches to main first')}</span>` : ''}</dd></dl>` +
    (warned.length
      ? `<h3>${t('Look at these first')}</h3><ul class="pvw">${warned.map(w => `<li class="${w.level}">${ic('warn', 's')}<button class="lk mono trunc" data-act="openFile" data-x="${esc(w.path)}" title="${t('Show in the folder')}">${esc(w.path)}</button><span class="muted">${w.texts.join(' · ')}</span></li>`).join('')}</ul>` +
        (bad ? `<button class="tgl" role="switch" aria-checked="false" data-checked><i></i>${t('I checked them: send anyway')}</button>` : '')
      : `<p class="st good">${ic('ok', 's')}${t('No game file, password or large file in what goes.')}</p>`) +
    `<h3>${tn(p.files.length, '{0} file to commit', '{0} files to commit')}</h3>` +
    (p.files.length
      ? `<ul class="pvf">${p.files.map(f => `<li><span class="tag ${f.status}">${t(f.status)}</span><button class="lk mono trunc" data-act="openFile" data-x="${esc(f.path)}" title="${t('Show in the folder')}">${esc(f.path)}</button></li>`).join('')}</ul>`
      : `<p class="muted">${t('Nothing new to commit.')}</p>`) +
    (p.commits.length
      ? `<h3>${tn(p.commits.length, '{0} commit made and not sent yet', '{0} commits made and not sent yet')}</h3><ol class="cm card">${p.commits.map(c => `<li><b class="ini" title="${esc(c.author)}">${esc(c.author.slice(0, 1))}</b><div><span class="trunc" title="${esc(c.subject)}">${esc(c.subject)}</span><span class="muted num">${esc(c.author)}, ${esc(c.date)} <span class="mono">${esc(c.hash)}</span></span></div></li>`).join('')}</ol>`
      : '');
}

async function confirmPush(s) {
  const message = textOf(s, s.texts[0]).trim();
  if (!message || /^[\d.]+\s*:?$/.test(message)) {
    if (R.page !== 'scripts' || SC.cur !== 'push') go('scripts/push');
    toast(t('Write the commit message first.'));
    setTimeout(() => { const i = $('[data-key="push.Message"]'); if (i) { i.focus(); i.setSelectionRange(i.value.length, i.value.length); } }, 60);
    return;
  }
  const v = modal(tx(s.title), `<div class="mb pv"><p class="muted">${t('This sends your main to GitHub: whoever updates from the code gets it.')}</p><div class="pvb"><p class="faint">${t('Looking at what will be sent…')}</p></div></div>` +
    `<footer><span class="muted">${t('Runs only with your click.')}</span><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-send disabled>${ic(s.icon)}${t('Send')}</button></footer>`, 760);
  let data;
  try { data = await Host.call('preview'); }
  catch (e) { $('.pvb', v).innerHTML = `<p class="note">${ic('warn')}<span>${esc(e.message)}</span></p>`; return; }
  if (!v.isConnected) return;
  $('.pvb', v).innerHTML = previewHtml(data, message);
  const send = $('[data-send]', v), checked = $('[data-checked]', v), count = data.commits.length + (data.files.length ? 1 : 0);
  send.innerHTML = ic(s.icon) + (count ? tn(count, 'Send {0} commit', 'Send {0} commits') : t('Build and send'));
  send.disabled = !!checked;
  checked?.addEventListener('click', () => { const on = checked.getAttribute('aria-checked') !== 'true'; checked.setAttribute('aria-checked', on); send.disabled = !on; });
  send.addEventListener('click', () => { v.end(); startRun(s); });
}
