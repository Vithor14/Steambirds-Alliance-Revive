/* the console: the output of the running script (or of the last run), its questions as buttons, the first error on top */
const CON = { run: null, past: {} };          // past: the last run of each script, read from the program when asked
const LN = { l: 'l', h: 'h', g: 'g', w: 'w', e: 'e', f: 'faint', q: 'q', p: 'p' };
const KEPT = 6000;
const STATES = {
  running: ['load', '', 'running'],
  asking: ['ask', 'acc', 'waiting for you'],
  window: ['ext', 'acc', 'waiting in its window'],
  ok: ['ok', 'good', 'finished without errors'],
  warn: ['warn', 'warn', 'finished with warnings'],
  fail: ['x', 'bad', 'finished with errors'],
  stopped: ['stop', 'bad', 'stopped by you'],
};
const stateText = s => t((STATES[s] || STATES.ok)[2]);
const busy = () => !!CON.run && !CON.run.ended;
const elapsed = r => r.ended ? r.seconds : (Date.now() - new Date(r.started).getTime()) / 1000;
const progress = r => r.expected ? Math.min(95, Math.max(2, elapsed(r) / r.expected * 100)) : 30;

Host.on('run', u => {
  const fresh = !CON.run || CON.run.runId !== u.runId;
  if (fresh) CON.run = { lines: [], offset: u.from };
  const r = CON.run, was = r.state;
  const lines = r.lines, offset = r.offset;
  Object.assign(r, u, { lines, offset });
  if (u.from !== r.offset + r.lines.length) { r.lines = []; r.offset = u.from; }
  for (const [k, text] of u.lines) r.lines.push([k, text]);
  if (r.lines.length > KEPT) { const cut = r.lines.length - KEPT; r.lines.splice(0, cut); r.offset += cut; }
  delete CON.past[u.script];
  if (fresh || was !== r.state) { if (R.page === 'scripts' || R.page === 'home') render(true); side(); }
  drawConsoles();   // the drawer too: a render of the page does not redraw it
  statusBar();
  if (r.ended && !(was && ['ok', 'warn', 'fail', 'stopped'].includes(was))) finished(r);
});
Host.on('history', runs => { S.runs = runs; if (R.page === 'scripts' || R.page === 'home') render(true); });

function finished(r) {
  toast(`${esc(t(r.title))}: ${stateText(r.state)}.`);
  refreshProject(true);
}

/* what one console shows: the running script, else the last run of the chosen script (or of any, in the drawer) */
function viewFor(host) {
  const script = host.dataset.view === 'page' ? SC.cur : null;
  if (busy()) return CON.run;
  if (CON.run && (!script || CON.run.script === script)) return CON.run;
  const past = CON.past[script || ''];
  if (past === undefined) { loadPast(script || ''); return null; }
  return past;
}
async function loadPast(script) {
  if (CON.past[script] !== undefined) return;
  CON.past[script] = null;
  const data = await Host.call('lines', { script }).catch(() => null);
  if (!data) return;
  const lines = data.lines, first = lines.findIndex(l => l[0] === 'e');
  CON.past[script] = {
    ...data, runId: 'past:' + script, ended: true, offset: 0, lines,
    title: (S.scripts.find(s => s.id === data.script) || {}).title || data.script,
    firstError: first < 0 ? null : first, firstErrorText: first < 0 ? null : lines[first][1],
  };
  drawConsoles();
}

const lineHtml = ([k, text]) => `<div class="ln ${LN[k] || 'l'}">${esc(text) || '&nbsp;'}</div>`;
const bodyHtml = r => r && r.lines.length ? r.lines.map(lineHtml).join('') : `<div class="ln faint">${t('Nothing running. The script\'s output shows up here, with its colours.')}</div>`;

function headerHtml(r) {
  const live = r && !r.ended;
  let state = '';
  if (r) {
    const [icon, tone] = STATES[r.state] || STATES.ok;
    state = `<span class="st ${tone}">${ic(icon, 's' + (r.state === 'running' ? ' spin' : ''))}${stateText(r.state)}</span>`;
  }
  const time = !r ? '' : live ? `<span class="num faint elapsed">${dur(elapsed(r))}</span>` : `<span class="num faint">${when(r.started)} · ${dur(r.seconds)}</span>`;
  return `<header>${ic('term', 's')}<b>${r ? esc(t(r.title)) : t('Console')}</b>${state}${time}<span class="grow"></span>` +
    (live && r.window ? `<button class="btn sm pri" data-act="front" title="${esc(r.window)}">${ic('ext', 's')}${t('Bring its window to the front')}</button>` : '') +
    (live ? `<button class="btn sm bad" data-act="stop">${ic('stop', 's')}${t('Stop')}</button>` : '') +
    `<button class="btn icon sm ghost" data-act="open" data-x="logs" title="${t('Open the logs folder')}" aria-label="${t('Open the logs folder')}">${ic('folder', 's')}</button>` +
    `<button class="btn icon sm ghost" data-act="copyOutput" title="${t('Copy the output')}" aria-label="${t('Copy the output')}">${ic('copy', 's')}</button></header>`;
}
const errorHtml = r => r && r.errors && r.firstErrorText !== null && r.firstErrorText !== undefined
  ? `<button class="cerr" data-act="toError" data-x="${r.firstError}">${ic('warn', 's')}<b>${t('First error')}</b><span class="trunc mono">${esc(r.firstErrorText.trim())}</span><span class="muted num">${tn(r.errors, '{0} line with an error', '{0} lines with errors')}</span></button>`
  : '';
const askKey = r => r && !r.ended && r.state === 'asking' && r.prompt ? r.runId + '|' + r.prompt : '';
function askHtml(r) {
  if (!askKey(r)) return '';
  const plain = r.prompt.replace(/\s*\(Y\/N\)\s*$/i, ''), question = r.ask ? t(r.ask) : plain;
  let buttons;
  if (r.askKind === 'confirm') buttons = `<button class="btn pri sm" data-act="answer" data-x="YES">${t('Yes, delete')}</button><button class="btn sm" data-act="answer" data-x="N">${t('No')}</button>`;
  else if (r.askKind === 'yesno') buttons = `<button class="btn pri sm" data-act="answer" data-x="Y">${t('Yes')}</button><button class="btn sm" data-act="answer" data-x="N">${t('No')}</button>`;
  else buttons = `<form class="ans" data-form="answer"><span class="field"><input name="value" autocomplete="off" spellcheck="false" data-in="typing" data-default="${esc(r.askDefault || '')}" placeholder="${r.askDefault ? t('Enter: {0}', esc(r.askDefault)) : t('Your answer')}" aria-label="${esc(question)}"></span><button class="btn pri sm">${r.askDefault ? t('Use {0}', esc(r.askDefault)) : t('Send')}</button></form>`;
  return `<div class="cask">${ic('ask')}<div><b>${esc(question)}</b><span class="mono faint">${esc(r.prompt)}</span></div>${buttons}</div>`;
}

const keyOf = r => r ? r.runId + (r.ended ? ':end' : '') : '';
function drawConsole(host) {
  const r = viewFor(host);
  if (host.dataset.run !== keyOf(r) || !$('.cb', host)) {
    // the same run ending must not throw away where the person was reading
    const old = $('.cb', host), reading = old && r && (host.dataset.run || '').startsWith(r.runId) && old.scrollHeight - old.scrollTop - old.clientHeight >= 40 ? old.scrollTop : null;
    host.dataset.run = keyOf(r);
    host.innerHTML = `<div class="con">${headerHtml(r)}${errorHtml(r)}<div class="cb" data-keep="cb">${bodyHtml(r)}</div>${askHtml(r)}</div>`;
    host._shown = r ? r.offset + r.lines.length : 0;
    host._ask = askKey(r);
    const body = $('.cb', host);
    body.scrollTop = reading ?? body.scrollHeight;
    focusAsk(host, r);
    return;
  }
  const con = $('.con', host), body = $('.cb', host), atEnd = body.scrollHeight - body.scrollTop - body.clientHeight < 40;
  $('header', con).outerHTML = headerHtml(r);
  $('.cerr', con)?.remove();
  if (errorHtml(r)) body.insertAdjacentHTML('beforebegin', errorHtml(r));
  if (r && r.offset + r.lines.length > host._shown) {
    if (host._shown < r.offset) body.innerHTML = bodyHtml(r);
    else body.insertAdjacentHTML('beforeend', r.lines.slice(host._shown - r.offset).map(lineHtml).join(''));
    host._shown = r.offset + r.lines.length;
  }
  if (host._ask !== askKey(r)) {          // the open question keeps what was typed in it
    $('.cask', con)?.remove();
    con.insertAdjacentHTML('beforeend', askHtml(r));
    host._ask = askKey(r);
    focusAsk(host, r);
  }
  if (atEnd) body.scrollTop = body.scrollHeight;
}
function focusAsk(host, r) {
  const ask = $('.cask', host);
  if (!ask || $('.veil')) return;
  // deleting is confirmed with a click: the keyboard starts on "No"
  (ask.querySelector('input') || (r.askKind === 'confirm' ? ask.querySelector('[data-x=N]') : ask.querySelector('.btn.pri')))?.focus({ preventScroll: true });
}
const drawConsoles = () => $$('.conhost').forEach(drawConsole);

/* every second: elapsed time and progress */
setInterval(() => {
  if (!busy()) return;
  $$('.con .elapsed').forEach(e => e.textContent = dur(elapsed(CON.run)));
  const bar = $('.status i.bar b');
  if (bar && CON.run.expected) bar.style.width = progress(CON.run) + '%';
}, 1000);

ACT.answer = value => {
  if (value === null || value === undefined) return;
  Host.call('answer', { value: String(value) });
};
ACT.typing = (v, input) => {
  const d = input.dataset.default;
  if (d) input.closest('form').querySelector('.btn.pri').textContent = v ? t('Send') : t('Use {0}', d);
};
ACT.stop = () => Host.call('stop');
ACT.front = () => Host.call('front');
ACT.copyOutput = (x, button) => {
  const r = viewFor(button.closest('.conhost'));
  if (r) copy(r.lines.map(l => l[1]).join('\n'), t('Output copied'));
};
ACT.toError = (x, button) => {
  const host = button.closest('.conhost'), r = viewFor(host), line = $$('.cb>.ln', host)[x - r.offset];
  if (!line) return;
  line.scrollIntoView({ block: 'center' });
  line.classList.remove('hit'); void line.offsetWidth; line.classList.add('hit');
};
ACT.console = () => {
  const d = $('.drawer');
  if (d) return d.remove();
  if (R.page === 'scripts') {
    const c = $('.sd>.conhost'); c.scrollIntoView({ block: 'nearest' }); c.classList.remove('flash'); void c.offsetWidth; c.classList.add('flash');
    return;
  }
  const e = document.createElement('div');
  e.className = 'drawer';
  e.innerHTML = `<button class="btn icon sm ghost dx" data-act="console" aria-label="${t('Close the console')}">${ic('down', 's')}</button><div class="conhost" data-view="drawer"></div>`;
  document.body.append(e);
  drawConsoles();
};
