/* settings of the program; what comes later is greyed out */
const AI_KEYS = [['Gemini', 'reads YouTube links', true], ['Claude', 'reads your files, to compare'], ['OpenAI', 'reads your files'], ['YouTube Data', 'searches videos and titles']];
const segment = (name, options, current) => `<div class="seg" role="group" aria-label="${name}">${options.map(([v, label]) => `<button data-act="setS" data-x="${name}|${v}" aria-pressed="${current === v}">${t(label)}</button>`).join('')}</div>`;
const folder = (what, path) => `<dd><button class="lk mono" data-act="open" data-x="${what}" title="${t('Open the folder')}">${esc(path)}</button></dd>`;
const SKIP = [['Nexus', 'home'], ['Menu', 'rows'], ['Loading', 'load'], ['Outside the game', 'film']];
const videoSettings = () =>
  `<section class="soon"><h2>${t('What to skip in videos')}</h2><p class="muted">${t('Arrives in phase 2: when a frame is one of these, the reading skips it and the next seconds.')}</p><div class="card pad"><div class="chips">${SKIP.map(([n, i]) => `<button class="chip" aria-pressed="true" disabled>${ic(i, 's')}${t(n)}</button>`).join('')}</div><label class="rng"><span>${t('When found, skip')}<b class="num">15 s</b></span><input type="range" min="10" max="20" value="15" disabled><span class="faint num"><span>10 s</span><span>20 s</span></span></label><p class="muted rngnote">${t('After the skip it looks again. If the fight is back, it rereads the skipped seconds so the beginning is not lost.')}</p></div></section>` +
  `<section class="soon"><h2>${t('Limits')}</h2><div class="card pad col"><label class="rng"><span>${t('Stop the day after spending')}<b class="num">US$ 5</b></span><input type="range" min="1" max="30" value="5" disabled></label><button class="tgl" role="switch" aria-checked="false" disabled><i></i>${t('Show the cost and ask before each paid queue')}</button><button class="tgl" role="switch" aria-checked="false" disabled><i></i>${t('Read on its own the videos I add')}</button></div></section>`;

page('settings', {
  name: 'Settings',
  title: () => `<h1>${t('Settings')}</h1><p class="sub">${t('Only for this program, only on this PC')}</p>`,
  html: () => `<div class="page sett" data-keep="st"><div class="col2">` +
    `<section><h2>${t('Appearance')}</h2><div class="card pad col">${segment('theme', [['dark', 'Dark'], ['light', 'Light'], ['system', 'Same as Windows']], S.theme)}</div></section>` +
    `<section><h2>${t('Scripts')}</h2><p class="muted">${t('What runs them.')}</p><div class="card pad col">${segment('powershell', [['windows', 'Windows PowerShell 5.1'], ['core', 'PowerShell 7']], S.powershell)}` +
    `<span class="faint">${S.about.pwsh ? t('Windows PowerShell is what "Run with PowerShell" uses.') : t('PowerShell 7 is not on this PC: Windows PowerShell runs them.')}</span></div></section>` +
    `<section><h2>${t('Folders')}</h2><dl class="card pad kv"><dt>${t('Project')}</dt>${folder('project', S.paths.project)}<dt>${t('My test')}</dt>${folder('test', S.paths.test)}<dt>${t('This program\'s data')}</dt><dd><button class="lk mono" data-act="open" data-x="data">${esc(S.paths.data)}</button> <span class="tag">${t('out of git')}</span></dd></dl></section>` +
    `<section><h2>${t('About')}</h2><dl class="card pad kv"><dt>Release Tools</dt><dd>${t('for version {0} of the project', esc(S.version))}</dd><dt>WebView2</dt><dd class="num">${esc(S.about.webview)}</dd><dt>.NET</dt><dd class="num">${esc(S.about.dotnet)}</dd><dt>PowerShell 7</dt><dd class="mono">${S.about.pwsh ? esc(S.about.pwsh) : t('not installed')}</dd></dl></section></div>` +
    `<div class="col2"><section class="soon"><h2>${t('AI keys')}</h2><p class="muted">${t('Arrives in phase 2: you will paste them here, and Windows keeps them for your account only.')}</p><div class="card">${AI_KEYS.map(([n, d]) => `<div class="krow"><div><b>${n}</b><span class="muted">${t(d)}</span></div><span class="field"><input type="password" placeholder="${t('Paste the key')}" aria-label="${n}" disabled></span><button class="btn sm ghost" disabled>${ic('ext', 's')}${t('Create a key')}</button></div>`).join('')}</div></section>` +
    videoSettings() + `</div></div>`,
});
ACT.setS = x => {
  const [name, value] = x.split('|');
  S[name] = value;
  save({ [name]: value });
  if (name === 'theme') applyTheme();
  render(true);
};
