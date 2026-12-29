/* adding an AI to the ground truth tests: Claude Code or Grok Build run by the program, or a service with the chat
   completions API (Ollama on this PC, or another one) */
const AIF = { modal: null };
const AIKINDS = [
  ['claude', 'Claude Code (your subscription)'],
  ['grok', 'Grok Build (your Grok plan)'],
  ['ollama', 'Ollama (on this PC, free)'],
  ['other', 'Another OpenAI-compatible service'],
];
const AINOTE = {
  claude: 'It reads the frames on your subscription, 40 at a time, in a folder with nothing but the frames and the photo sheets.',
  grok: 'Grok Build, xAI\'s coding agent, reads on your Grok sign-in: run "irm https://x.ai/cli/unified/install.ps1 | iex" in PowerShell, then "grok login". Its documentation does not say whether it sees pictures without its window: press Test.',
  ollama: 'Free, on this PC. Download a model that reads pictures and does not think first, such as "ollama pull qwen3-vl:8b-instruct" (about 6 GB, for a graphics card of 8 GB); "List models" shows yours and their sizes. A small model reads much worse than the online ones: check what it says.',
  other: 'Any service with the OpenAI "chat completions" API that takes pictures.',
};
const aiPreset = id => GT.data?.presets.find(p => p.id === id);

function aiService(service) {
  const p = aiPreset(service);
  Object.assign(AIF, {
    service, model: service === 'claude' ? 'sonnet' : service === 'grok' ? 'grok-4.7' : p?.model || '', url: p?.url || '',
    images: p?.images || 4, tiles: p?.tiles || 1, rpm: p?.rpm ?? 0, list: [], result: null,
  });
}
/* what the form holds, as the program takes it */
const aiArgs = () => {
  const api = !!aiPreset(AIF.service);
  return {
    kind: api ? 'api' : AIF.service, preset: api ? AIF.service : '', model: (AIF.model || '').trim(), url: api ? (AIF.url || '').trim() : '',
    images: +AIF.images || 4, tiles: +AIF.tiles || 1, rpm: +AIF.rpm || 0,
  };
};

function aiBody() {
  const p = aiPreset(AIF.service);
  const field = (label, html) => `<label class="col"><span class="muted">${label}</span>${html}</label>`;
  const input = (key, type, more = '') => `<span class="field"><input type="${type}" value="${esc(AIF[key])}" data-in="aiSet" data-x="${key}" spellcheck="false" autocomplete="off" ${more}></span>`;
  const select = (key, options, ch = 'aiSet') => `<select class="sel" data-ch="${ch}" data-x="${key}">${options.map(([v, l]) => `<option value="${esc(v)}" ${String(AIF[key]) === String(v) ? 'selected' : ''}>${esc(l)}</option>`).join('')}</select>`;
  /* the size tells what the graphics card can hold; a typed model that is not in the list is not shown as one of it */
  const about = m => m.id + (m.size ? ' · ' + nf(m.size / 1e9, 1) + ' GB' : '') + (m.vision ? ' · ' + t('sees pictures') : '');
  const models = !AIF.list.length ? '' : select('model', (AIF.list.some(m => m.id === AIF.model) ? [] : [['', t('Choose one of the models…')]])
    .concat(AIF.list.map(m => [m.id, about(m)])), 'aiModel');
  const result = AIF.result === 'busy' ? `<span class="st">${ic('load', 's spin')}${t('Testing…')}</span>`
    : AIF.result ? (AIF.result.ok ? `<span class="st good">${ic('ok', 's')}${esc(AIF.result.message)}</span>` : `<span class="st bad">${ic('warn', 's')}<span>${esc(AIF.result.message)}</span></span>`) : '';
  return (AIF.editing ? '' : field(t('Service'), select('service', AIKINDS.map(([k, l]) => [k, t(l)]), 'aiPick'))) +
    `<p class="note">${ic('info', 's')}<span>${t(AINOTE[AIF.service])}</span></p>` +
    (AIF.service === 'claude' ? field(t('Model'), select('model', [['sonnet', 'Sonnet'], ['haiku', 'Haiku'], ['opus', 'Opus']]))
      : field(t('Model'), input('model', 'text') + models + (p ? `<button type="button" class="lk" data-act="aiList">${ic('rows', 's')}${t('List models')}</button>` : ''))) +
    (p ? field(t('Address'), input('url', 'text')) : '') +
    (p?.key ? `<div id="aikey">${keyRow(AI_KEYS.find(k => k[0] === p.key))}</div>` : '') +
    (p ? `<div class="aiadv">${field(t('Pictures in a request'), input('images', 'number', 'min="1" max="50"'))}` +
      `${field(t('Frames in a picture'), select('tiles', [['1', '1'], ['4', t('4, as a grid')]]))}` +
      `${field(t('Requests a minute'), input('rpm', 'number', `min="0" max="600" placeholder="${t('no limit')}"`))}</div>` : '') +
    `<div class="airesult">${result}</div>`;
}
const aiRedraw = () => { const el = $('#aiform'); if (el) el.innerHTML = aiBody(); };

async function aiForm(def) {
  await loadKeys();
  if (def) {
    Object.assign(AIF, {
      editing: def.id, service: def.kind === 'api' ? def.preset : def.kind, model: def.model, url: def.url, images: def.images, tiles: def.tiles,
      rpm: def.rpm, list: [], result: null,
    });
  } else {
    AIF.editing = '';
    aiService('claude');
  }
  AIF.modal = modal(def ? t('Settings of this AI') : t('Add an AI'), `<div class="mb aimod" id="aiform">${aiBody()}</div>` +
    `<footer><button class="btn" data-act="aiTry">${ic('spark', 's')}${t('Test')}</button><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button>` +
    `<button class="btn pri" data-act="aiDo">${def ? t('Save') : t('Add')}</button></footer>`, 620, () => { AIF.modal = null; });
}
ACT.aiadd = () => aiForm(null);
ACT.aiedit = id => { const def = gtDef(id); if (def) aiForm(def); };
ACT.aiPick = value => { aiService(value); aiRedraw(); };
ACT.aiSet = (value, input) => { AIF[input.dataset.x] = value; AIF.result = null; };
ACT.aiModel = value => { if (!value) return; AIF.model = value; AIF.result = null; aiRedraw(); };
ACT.aiList = async () => {
  const service = AIF.service;
  try {
    const list = await Host.call('aiModels', { preset: service, url: AIF.url });
    if (AIF.service !== service) return;
    AIF.list = list;
    if (!list.length) toast(t(service === 'ollama' ? 'Ollama has no model yet: run "ollama pull qwen3-vl:8b-instruct".' : 'The service named no model.'));
    else if (!AIF.model) AIF.model = list[0].id;
    aiRedraw();
  } catch (e) { toast(esc(e.message)); }
};
ACT.aiTry = async () => {
  if (AIF.result === 'busy') return;
  AIF.result = 'busy';
  aiRedraw();
  const args = aiArgs();
  let result;
  try { result = await Host.call('aiTest', args); }
  catch (e) { result = { ok: false, message: e.message }; }
  AIF.result = result;
  aiRedraw();
};
ACT.aiDo = async () => {
  const args = aiArgs(), editing = AIF.editing;
  if (!args.model) return void toast(t('Say which model.'));
  const saved = await gtView('aiSave', args);
  if (saved === null) return;
  /* another model is another AI: the one edited leaves the list, its readings stay */
  const now = gtDefs().find(a => a.kind === args.kind && a.preset === args.preset && a.model === args.model);
  if (editing && now && now.id !== editing) await gtView('aiRemove', { id: editing });
  AIF.modal?.end();
};
ACT.airemove = id => {
  const v = modal(t('Take it off the list'), `<div class="mb"><p>${t('{0} leaves the list. What it has read stays with the tests: adding it again brings it back.', esc(gtName(id)))}</p></div>` +
    `<footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" id="aiyes">${t('Take it off')}</button></footer>`, 460);
  $('#aiyes', v).onclick = () => { v.end(); gtView('aiRemove', { id }); };
};
