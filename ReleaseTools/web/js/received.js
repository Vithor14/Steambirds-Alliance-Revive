/* what players sent: your community server's inbox and the files you add (Videos\ReceivedInbox.Tools.cs) */
const RC = { data: null, count: 0, loading: false, busy: false, error: '', ticks: {} };
const RC_KIND = { video: 'Video', readings: 'Reading', reference: 'Reading made by hand', closeups: 'Close look' };
const RC_STATE = {
  new: ['good', 'New'], differs: ['warn', 'Replaces yours'], retired: ['warn', 'Taken off your list'],
  newCuts: ['warn', 'New, edited from cuts'], cuts: ['warn', 'Edited from cuts'], noCuts: ['', 'Looked at: not edited from cuts'],
};

async function loadReceived() {
  if (RC.loading) return;
  RC.loading = true;
  try { RC.data = await Host.call('received'); RC.count = await Host.call('receivedCount'); RC.error = ''; }
  catch (e) { RC.error = e.message; }
  finally { RC.loading = false; side(); if (R.page === 'received') render(true); }
}

/* what is ticked of a send: what the program proposes, until you change it */
const rcTicks = s => RC.ticks[s.file] ||= new Set(s.items.filter(i => i.tick).map(i => i.key));

function rcServer(server) {
  if (!server.found) return `<section class="card rcsrv"><p class="st warn">${ic('warn', 's')}${t('There is no server in your testing copy yet: build it (Scripts, Build launcher).')}</p></section>`;
  const [cls, text] = !server.on ? ['', t('Off: your server takes no analyses from players.')]
    : !server.running ? ['warn', t('On, but your server is not running: start it in the launcher (Server tab).')]
    : !server.open ? ['warn', t('On, but only this PC reaches your server (network.json: allowOtherPlayers is off).')]
    : ['good', t('Your server is running and takes analyses.')];
  return `<section class="card rcsrv"><button class="tgl" role="switch" aria-checked="${server.on}" data-act="rcSwitch"><i></i>${t('Take analyses from players on my community server')}</button><p class="st ${cls}">${ic(cls === 'good' ? 'ok' : cls === 'warn' ? 'warn' : 'info', 's')}<span>${text}</span></p></section>`;
}

function rcRow(send, i, ticked) {
  const [cls, state] = RC_STATE[i.state] || ['', i.state];
  const size = i.kind === 'readings' || i.kind === 'reference' ? [tn(i.frames, '{0} frame', '{0} frames'), tn(i.units, '{0} unit', '{0} units')].join(' · ') : '';
  return `<div class="mrow"><input type="checkbox" data-ch="rcTick" data-x="${esc(send.file)}" data-k="${esc(i.key)}" ${ticked.has(i.key) ? 'checked' : ''} aria-label="${esc(i.title)}">` +
    `<span class="tag">${t(RC_KIND[i.kind] || i.kind)}</span><div class="col"><b class="trunc" title="${esc(i.title)}">${esc(i.title)}</b><span class="muted num">${size}</span></div>` +
    `<span class="st ${cls}">${t(state)}</span>` +
    (i.kind === 'closeups' ? '<span class="rcyt"></span>' : `<button class="btn icon sm ghost rcyt" data-act="link" data-x="${yt(esc(i.id))}" title="${t('Open on YouTube')}" aria-label="${t('Open on YouTube')}">${ic('ext', 's')}</button>`) + '</div>';
}

function rcSend(s) {
  const ticked = rcTicks(s), n = s.items.filter(i => ticked.has(i.key)).length;
  const when = new Date(s.at).toLocaleString(LOCALE, { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
  const from = s.file.startsWith('added/') ? t('From a file you added') : t('Sent to your server');
  const body = s.problem ? `<p class="st bad">${ic('warn', 's')}${esc(s.problem)}</p>`
    : s.items.length ? `<div class="rclist">${s.items.map(i => rcRow(s, i, ticked)).join('')}</div>`
    : `<p class="muted">${t('Nothing in it is new to you.')}</p>`;
  return `<section class="card rcsend"><header><div><h2>${s.from ? esc(s.from) : t('No name')}</h2><p class="muted num">${when} · ${from} · ${nf(Math.max(1, s.size / 1024))} KB${s.same ? ' · ' + tn(s.same, '{0} the same as yours', '{0} the same as yours') : ''}</p></div><span class="grow"></span>` +
    `<button class="btn ghost" data-act="rcDiscard" data-x="${esc(s.file)}" ${RC.busy ? 'disabled' : ''}>${ic('x', 's')}${t('Discard')}</button>` +
    (s.items.length ? `<button class="btn pri" data-act="rcImport" data-x="${esc(s.file)}" ${n && !RC.busy ? '' : 'disabled'}>${ic('ok', 's')}${tn(n, 'Import {0} item', 'Import {0} items')}</button>` : '') +
    `</header>${body}</section>`;
}

page('received', {
  name: 'Received',
  title: () => `<h1>${t('Received')}</h1><p class="sub">${t('Analyses players sent you, to check before they reach everybody')}</p>`,
  actions: () => `<button class="btn ghost" data-act="open" data-x="inbox" title="${t('Where your server keeps what arrives')}">${ic('folder')}<span class="lg">${t('Open the folder')}</span></button><button class="btn" data-act="rcAdd" title="${t('A file somebody passed to you')}">${ic('plus')}<span class="lg">${t('Add a file')}</span></button>`,
  html() {
    if (!RC.data) return `<div class="page"><div class="empty">${RC.error ? ic('warn') + `<p>${esc(RC.error)}</p>` : ic('load', 'spin') + `<p>${t('Looking at what arrived…')}</p>`}</div></div>`;
    const more = RC.count - RC.data.sends.length;
    const list = RC.data.sends.length ? RC.data.sends.map(rcSend).join('')
      : `<div class="empty">${ic('dl')}<p>${t('Nothing is waiting.')}</p><p class="faint">${t('Players use "Send my analyses" in the Video Analyser. If your server cannot be reached, they pass you a file: add it here.')}</p></div>`;
    return `<div class="page received" data-keep="rc">${rcServer(RC.data.server)}${list}${more > 0 ? `<p class="faint foot">${tn(more, '{0} more waits for its turn.', '{0} more wait for their turn.')}</p>` : ''}</div>`;
  },
  after(keep) { if (!keep) loadReceived(); },
  refresh() { render(true); },
});

ACT.rcTick = (_, el) => {
  const set = RC.ticks[el.dataset.x];
  if (el.checked) set.add(el.dataset.k); else set.delete(el.dataset.k);
  render(true);
};

ACT.rcSwitch = async () => {
  try { RC.data.server = await Host.call('receivedSwitch', { on: !RC.data.server.on }); render(true); }
  catch (e) { toast(esc(e.message)); }
};

ACT.rcAdd = async () => {
  try {
    const r = await Host.call('receivedAdd');
    if (r.problems.length) toast(esc(r.problems.join(' · ')));
    if (R.page !== 'received') go('received'); else if (r.added) loadReceived();
  } catch (e) { toast(esc(e.message)); }
};

ACT.rcImport = async file => {
  const s = RC.data.sends.find(x => x.file === file);
  if (!s || RC.busy) return;
  const ticked = rcTicks(s);
  RC.busy = true; render(true);
  try {
    const r = await Host.call('receivedImport', { file, keys: [...ticked] });
    delete RC.ticks[file];
    toast(t('Imported. Videos: {0}, analyses: {1}. Your next push carries them.', nf(r.videos), nf(r.analyses)));
    loadVideos(true);
  } catch (e) { toast(esc(e.message)); }
  RC.busy = false;
  loadReceived();
};

ACT.rcDiscard = async file => {
  try {
    await Host.call('receivedDiscard', { file });
    delete RC.ticks[file];
    toast(t('Discarded. The file was moved to the done folder.'));
  } catch (e) { toast(esc(e.message)); }
  loadReceived();
};

Host.on('received', d => {
  const more = d.count > RC.count;
  RC.count = d.count;
  side();
  if (more) toast(t('New analyses arrived from a player.'), () => go('received'), t('See them'));
  if (R.page === 'received') loadReceived();
});
