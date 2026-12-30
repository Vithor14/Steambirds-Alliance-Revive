/* settings of the program; what comes later is greyed out */
/* the AI keys: name in the program, shown name, what it does, where one is created, and, for those with no key here, why */
const AI_KEYS = [
  ['gemini', 'Gemini', 'reads the videos', 'https://aistudio.google.com/apikey'],
  ['youtube', 'YouTube Data', 'searches videos and titles', 'https://console.cloud.google.com/apis/library/youtube.googleapis.com'],
  ['other', 'Other service', 'OpenAI-compatible, to compare', ''],
  ['', 'Claude Code', 'reads your recordings, to compare', '', 'No key: your Claude subscription'],
  ['', 'Grok Build', 'reads your recordings, to compare', '', 'No key: your grok sign-in'],
];
const KEYS = { have: null, tested: {} };
const segment = (name, options, current) => `<div class="seg" role="group" aria-label="${name}">${options.map(([v, label]) => `<button data-act="setS" data-x="${name}|${v}" aria-pressed="${current === v}">${t(label)}</button>`).join('')}</div>`;
/* the players' program is offered in the game's languages; the maintainer's window in two */
const languages = () => [['pt-BR', 'Português (Brasil)'], ['en', 'English']].concat(ANALYSER ? [['es', 'Español'], ['fr', 'Français'], ['zh-CN', '简体中文']] : []);
const folder = (what, path) => `<dd><button class="lk mono" data-act="open" data-x="${what}" title="${t('Open the folder')}">${esc(path)}</button></dd>`;
/* the services go by their names; only "Other service" is a word to translate */
const keyName = (id, name) => id === 'other' ? t(name) : name;
function keyRow([id, name, what, url, why]) {
  const k = KEYS.have?.[id], tested = KEYS.tested[id];
  if (!id) return `<div class="krow soon"><div><b>${keyName(id, name)}</b><span class="muted">${t(what)}</span></div><span class="field"><input type="password" placeholder="${t(why)}" aria-label="${name}" disabled></span><span></span></div>`;
  const state = !k ? '' : tested === 'busy' ? `<span class="st">${ic('load', 's spin')}${t('Testing…')}</span>`
    : tested ? (tested.ok ? `<span class="st good">${ic('ok', 's')}${t('It works.')}</span>` : `<span class="st bad">${ic('warn', 's')}<span>${esc(tested.message)}</span></span>`)
      : k.has ? `<span class="st good">${ic('ok', 's')}${t('Saved')}</span>` : `<span class="faint">${t('No key yet')}</span>`;
  return `<form class="krow" data-form="keySave" data-x="${id}" autocomplete="off"><div><b>${keyName(id, name)}</b><span class="muted">${t(what)}</span></div>` +
    `<span class="field"><input type="password" name="value" data-in="keyTyped" placeholder="${k?.has ? t('Saved key, ends in {0}', esc(k.hint.replace('…', ''))) : t('Paste the key')}" aria-label="${name}" autocomplete="off" spellcheck="false"></span>` +
    `<button class="btn sm pri" type="submit" disabled>${t('Save')}</button>` +
    `<div class="ksub">${state}<span class="grow"></span>${k?.has ? `<button type="button" class="lk" data-act="keyTest" data-x="${id}">${t('Test')}</button><button type="button" class="lk" data-act="keyDel" data-x="${id}">${t('Remove')}</button>` : ''}${url ? `<button type="button" class="lk" data-act="link" data-x="${url}">${ic('ext', 's')}${t('Create a key')}</button>` : ''}</div></form>`;
}
const keysCard = () => AI_KEYS.map(keyRow).join('');
/* the keys are on the settings page, and one of them in the form of an AI (js/truth-ais.js) */
function keysRedraw() {
  if ($('#keys')) $('#keys').innerHTML = keysCard();
  const form = $('#aikey');
  if (form) form.innerHTML = keyRow(AI_KEYS.find(k => k[0] === AIF.service));
}
async function loadKeys() {
  try { KEYS.have = await Host.call('keys'); }
  catch (e) { toast(esc(e.message)); return; }
  keysRedraw();
}
ACT.keyTyped = (value, input) => { $('button[type=submit]', input.form).disabled = !value.trim(); };
ACT.keySave = async (value, form) => {
  if (!String(value || '').trim()) return;
  const id = form.dataset.x;
  try {
    KEYS.have = await Host.call('keySet', { name: id, key: value });
    delete KEYS.tested[id];
    keysRedraw();
    toast(t('Key saved. Windows keeps it for your account only.'));
  } catch (e) { toast(esc(e.message)); }
};
ACT.keyDel = async id => {
  try {
    KEYS.have = await Host.call('keySet', { name: id, key: '' });
    delete KEYS.tested[id];
    keysRedraw();
    toast(t('Key removed'));
  } catch (e) { toast(esc(e.message)); }
};
ACT.keyTest = async id => {
  KEYS.tested[id] = 'busy';
  keysRedraw();
  try { KEYS.tested[id] = await Host.call('keyTest', { name: id }); }
  catch (e) { KEYS.tested[id] = { ok: false, message: e.message }; }
  keysRedraw();
};

const videoSettings = () => {
  const c = config(), toggle = (key, text) => `<button class="tgl" role="switch" aria-checked="${!!c[key]}" data-act="vcfg" data-x="${key}"><i></i>${t(text)}</button>`;
  const number = (model, key, text) => `<label class="col"><span class="muted">${t(text)}</span><span class="field"><input type="number" min="0" step="1" value="${limitsOf(model)[key] || ''}" placeholder="${t('no limit')}" data-ch="limitSave" data-x="${model}.${key}"></span></label>`;
  const model = (id, name) => `<h3 class="mono">${name}</h3><div class="lims">${number(id, 'rpm', 'Requests a minute')}${number(id, 'tpm', 'Tokens a minute')}${number(id, 'rpd', 'Requests a day')}${number(id, 'frames', 'Frames in a request')}</div>`;
  return `<section><h2>${t('What to skip in videos')}</h2><p class="muted">${t('When a frame is one of these, the reading skips it and the next seconds.')}</p><div class="card pad"><div class="chips">${skipChips()}</div>${skipRange()}${editedToggle()}</div></section>` +
    `<section><h2>${t('Limits')}</h2><div class="card pad col"><label class="rng"><span>${t('Stop the day after spending')}<b class="num">US$ ${nf(c.dailySpend)}</b></span>${range(c.dailySpend, 1, 30, 'data-in="spend" data-ch="spendSave"')}</label>` +
    `${toggle('askPaid', 'Show the cost and ask before each paid queue')}${toggle('autoRead', 'Read on its own the videos I add')}` +
    `${toggle('autoDownload', 'Download videos for your other AIs')}<span class="faint">${VD.data && !VD.data.ytdlp ? t('yt-dlp is not on this PC: install it (winget install yt-dlp.yt-dlp) and open the program again.') : t('Only when one of them has nothing else to read; the file is deleted once read.')}</span></div></section>` +
    `<section><h2>${t('Free plan limits')}</h2><p class="muted">${t('These start as a free account had them in December 2026: AI Studio shows yours. The queue keeps under each one, and more frames in a request spend fewer requests.')}</p><div class="card pad col">${model('helium', 'gemini-helium')}${model('lite', 'gemini-3.5-flash-lite')}` +
    `<button type="button" class="lk" data-act="link" data-x="https://aistudio.google.com/rate-limit">${ic('ext', 's')}${t('See your limits in AI Studio')}</button></div></section>`;
};
ACT.vcfg = async key => { await saveVideoConfig({ [key]: !config()[key] }); render(true); };
ACT.spend = (value, input) => { input.closest('.rng').querySelector('b').textContent = 'US$ ' + value; };
ACT.spendSave = async value => { await saveVideoConfig({ dailySpend: +value }); render(true); };
ACT.limitSave = async (value, input) => {
  const [model, key] = input.dataset.x.split('.');
  await saveVideoConfig({ limits: { ...config().limits, [model]: { ...limitsOf(model), [key]: Math.max(0, Math.round(+value || 0)) } } });
  render(true);
};

/* what only one of the programs has: the scripts and folders of the project, or the folders of the Video Analyser */
const toolsSections = () => `<section><h2>${t('Scripts')}</h2><p class="muted">${t('What runs them.')}</p><div class="card pad col">${segment('powershell', [['windows', 'Windows PowerShell 5.1'], ['core', 'PowerShell 7']], S.powershell)}` +
  `<span class="faint">${S.about.pwsh ? t('Windows PowerShell is what "Run with PowerShell" uses.') : t('PowerShell 7 is not on this PC: Windows PowerShell runs them.')}</span></div></section>` +
  `<section><h2>${t('Folders')}</h2><dl class="card pad kv"><dt>${t('Project')}</dt>${folder('project', S.paths.project)}<dt>${t('My test')}</dt>${folder('test', S.paths.test)}<dt>${t('This program\'s data')}</dt><dd><button class="lk mono" data-act="open" data-x="data">${esc(S.paths.data)}</button> <span class="tag">${t('out of git')}</span></dd></dl></section>` +
  `<section><h2>${t('About')}</h2><dl class="card pad kv"><dt>Release Tools</dt><dd>${t('for version {0} of the project', esc(S.version))}</dd><dt>WebView2</dt><dd class="num">${esc(S.about.webview)}</dd><dt>.NET</dt><dd class="num">${esc(S.about.dotnet)}</dd><dt>PowerShell 7</dt><dd class="mono">${S.about.pwsh ? esc(S.about.pwsh) : t('not installed')}</dd></dl></section>`;
const analyserSections = () => `<section><h2>${t('Folders')}</h2><dl class="card pad kv"><dt>${t('Server and game files')}</dt>${folder('test', S.paths.project)}<dt>${t('This program\'s data')}</dt>${folder('data', S.paths.data)}</dl></section>` +
  `<section><h2>${t('About')}</h2><dl class="card pad kv"><dt>Steambirds Video Analyser</dt><dd class="num">${esc(S.version)}</dd><dt>WebView2</dt><dd class="num">${esc(S.about.webview)}</dd><dt>.NET</dt><dd class="num">${esc(S.about.dotnet)}</dd></dl></section>`;

page('settings', {
  name: 'Settings',
  title: () => `<h1>${t('Settings')}</h1><p class="sub">${t('Only for this program, only on this PC')}</p>`,
  html: () => `<div class="page sett" data-keep="st"><div class="col2">` +
    `<section><h2>${t('Appearance')}</h2><div class="card pad col">${segment('theme', [['dark', 'Dark'], ['light', 'Light'], ['system', 'Same as Windows']], S.theme)}` +
    `<span class="muted">${t('Language')}</span>${segment('language', languages(), S.language)}</div></section>` +
    (ANALYSER ? analyserSections() : toolsSections()) + `</div>` +
    `<div class="col2"><section><h2>${t('AI keys')}</h2><p class="muted">${ANALYSER ? t('You paste them here and Windows keeps them for your account only. They go to their own service and nowhere else: not into a file you send.') : t('You paste them here and Windows keeps them for your account only. They never go to the project, to git or to a log.')}</p><div class="card" id="keys">${keysCard()}</div></section>` +
    videoSettings() + `</div></div>`,
  after() { loadKeys(); loadVideos(); },
});
ACT.setS = x => {
  const [name, value] = x.split('|');
  if (name === 'language') {
    if (value !== S.language) save({ language: value }).then(() => location.reload());   // the texts come anew
    return;
  }
  S[name] = value;
  save({ [name]: value });
  if (name === 'theme') applyTheme();
  render(true);
};
