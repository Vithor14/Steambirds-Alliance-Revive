/* a close look at one unit, its report and the package for Claude Code (from the prototype's "pack" and "look closer") */
const CL = { plan: null, box: null };
const MODELNAME = { helium: 'gemini-helium', lite: 'gemini-3.5-flash-lite' };

const closeOf = id => (VD.data?.closeUps || []).find(c => c.unit.toLowerCase() === String(id).toLowerCase());
const nameOf = id => { const u = unit(id); return u ? uname(u) : id; };
const durT = s => { const x = Math.round(s * 10); return dur(Math.floor(x / 10)) + (x % 10 ? '.' + x % 10 : ''); };
const clockIn = text => { const p = String(text).trim().split(':').map(Number); return !text.trim() || p.some(n => !(n >= 0)) || p.length > 3 ? null : p.reduce((a, n) => a * 60 + n, 0); };

/* what a job says about itself, in a few words */
function closeStatus(c) {
  if (!c) return t('Not run yet.');
  if (c.queued) return c.done ? t('{0} of {1} stretches watched; the rest is in the queue.', c.done, c.parts) : t('In the queue.');
  if (c.error) return t('It stopped: {0}', esc(c.error));
  if (c.done < c.parts) return t('{0} of {1} stretches watched.', c.done, c.parts);
  return t('Ready: {0} watched at {1} frames a second.', tn(c.parts, '{0} stretch', '{0} stretches'), c.fps);
}

/* ---- choosing what to watch ---- */
ACT.closeup = () => {
  const list = AN.view?.species.filter(s => s.i !== '?' && unit(s.i)) || [];
  if (!list.length) return toast(t('No unit was recognised in this video yet.'));
  const boss = list.find(s => unit(s.i).k === 'boss');
  const chosen = AN.sel && unit(AN.sel) ? AN.sel : (boss || list[0]).i;
  closeDialog(chosen, { video: AN.id, units: list.map(s => s.i) });
};

async function closeDialog(id, from = {}) {
  let plan;
  try { plan = await Host.call('closePlan', { unit: id }); } catch (e) { return toast(esc(e.message)); }
  // From a video, its stretches come first and are the ones ticked.
  if (from.video) {
    const here = plan.stretches.filter(s => s.video === from.video), rest = plan.stretches.filter(s => s.video !== from.video);
    if (here.length) { let sum = 0; here.forEach((s, i) => { s.on = i < 3 && sum < 180; if (s.on) sum += s.b - s.a; }); rest.forEach(s => s.on = false); plan.stretches = [...here, ...rest]; }
  }
  CL.plan = plan;
  CL.units = from.units || null;
  CL.box?.end();
  CL.box = modal(t('Look closer: {0}', esc(plan.name)), closeBody(), 640, () => { CL.box = null; });
  closeEstimate();
}

function closeBody() {
  const p = CL.plan, video = v => p.videos.find(x => x.id === v);
  const rows = p.stretches.map((s, i) => `<label class="cs"><input type="checkbox" data-ch="clon" value="${i}" ${s.on ? 'checked' : ''}><span class="trunc">${esc(video(s.video)?.title || s.video)}${video(s.video)?.own ? ` <span class="faint">· ${t('your recording, not the original game')}</span>` : ''}</span><span class="num">${t('{0} to {1}', dur(s.a), dur(s.b))}</span><span class="muted num">${hm(s.b - s.a)}${s.named ? ' · ' + t('name read') : ''}${s.check ? ' · ' + t('checked') : ''}</span></label>`).join('');
  return `<div class="mb clbox"><p class="muted">${t('It watches these stretches at several frames a second, with its game sheet, and says how it behaves: phases, attacks and how often, movement and summons, each with its moment.')}</p>` +
    (CL.units ? `<label class="col"><span class="muted">${t('Unit')}</span><select class="sel" data-ch="clunit" style="max-width:none">${CL.units.map(i => `<option value="${esc(i)}" ${i.toLowerCase() === p.unit.toLowerCase() ? 'selected' : ''}>${esc(nameOf(i))} (${esc(i)})</option>`).join('')}</select></label>` : '') +
    (p.job ? `<p class="note">${ic('info', 's')}<span>${closeStatus(p.job)} ${t('A new close look replaces that report.')}</span></p>` : '') +
    `<div class="csl">${rows || `<p class="muted">${t('No video read so far shows it: add the stretch yourself below.')}</p>`}</div>` +
    `<div class="csadd"><select class="sel" id="clvid" aria-label="${t('Video')}">${p.videos.map(v => `<option value="${esc(v.id)}">${esc(v.title)}</option>`).join('')}</select><label class="field"><input id="clfrom" placeholder="1:05" aria-label="${t('From')}"></label><span class="muted">${t('to')}</span><label class="field"><input id="clto" placeholder="1:50" aria-label="${t('Until')}"></label><button class="btn sm" data-act="cladd">${ic('plus', 's')}${t('Add')}</button></div>` +
    `<div class="clopt"><div class="col"><span class="muted">${t('Frames a second')}</span><div class="seg">${[2, 3, 4].map(n => `<button data-act="clfps" data-x="${n}" aria-pressed="${p.fps === n}">${n}</button>`).join('')}</div></div>` +
    `<label class="col"><span class="muted">${t('Model')}</span><select class="sel" data-ch="clmodel">${p.models.map(m => `<option value="${m.id}" ${p.model === m.id ? 'selected' : ''}>${MODELNAME[m.id]}</option>`).join('')}</select></label></div>` +
    `<p class="note" id="clest"></p>${p.hasKey ? '' : `<p class="note err">${ic('warn', 's')}<span>${t('There is no Gemini key yet: type it in Settings.')}</span></p>`}</div>` +
    `<footer><span class="grow"></span><button class="btn" data-close>${t('Cancel')}</button><button class="btn pri" data-act="clgo" ${p.hasKey ? '' : 'disabled'}>${ic('zoom')}${t('Look closer')}</button></footer>`;
}

/* the requests and tokens it will take, as the program counts them */
function closeEstimate() {
  const p = CL.plan, el = $('#clest');
  if (!p || !el) return;
  const on = p.stretches.filter(s => s.on), parts = on.reduce((n, s) => n + Math.max(1, Math.ceil((s.b - s.a) / p.maxPart)), 0);
  const seconds = on.reduce((n, s) => n + s.b - s.a, 0), tokens = seconds * p.fps * 280 + parts * 6000, model = p.models.find(m => m.id === p.model);
  const left = model.rpd ? Math.max(0, model.rpd - model.used) : null;
  const money = p.plan === 'paid' ? ' ' + t('On the paid plan: {0}.', usd(tokens * model.price / 1e6)) : '';
  el.innerHTML = on.length
    ? `${ic('info', 's')}<span>${t('{0} of video: {1} of {2}, about {3}.', hm(seconds), tn(parts, '{0} request', '{0} requests'), MODELNAME[p.model], toks(tokens))}${left === null || p.plan === 'paid' ? '' : ' ' + t('{0} left today on your free plan.', tn(left, '{0} request', '{0} requests'))}${money}</span>`
    : `${ic('info', 's')}<span>${t('No stretch is ticked.')}</span>`;
}

ACT.clon = (x, g) => { CL.plan.stretches[+x].on = g.checked; closeEstimate(); };
ACT.clfps = x => { CL.plan.fps = +x; $$('[data-act=clfps]').forEach(b => b.setAttribute('aria-pressed', b.dataset.x === x)); closeEstimate(); };
ACT.clmodel = x => { CL.plan.model = x; closeEstimate(); };
ACT.clunit = x => closeDialog(x, { video: AN.id, units: CL.units });
ACT.cladd = () => {
  const p = CL.plan, video = $('#clvid').value, v = p.videos.find(x => x.id === video), a = clockIn($('#clfrom').value), b = clockIn($('#clto').value);
  if (a === null || b === null || b <= a) return toast(t('Write the start and the end as minutes and seconds, like 1:05.'));
  if (v?.duration && a >= v.duration) return toast(t('That video is shorter than that.'));
  p.stretches.unshift({ video, a, b: v?.duration ? Math.min(b, v.duration) : b, on: true });
  $('.clbox').outerHTML = closeBody().split('<footer>')[0];
  closeEstimate();
};
ACT.clgo = async () => {
  const p = CL.plan, stretches = p.stretches.filter(s => s.on).map(({ video, a, b }) => ({ video, a, b }));
  if (!stretches.length) return toast(t('No stretch is ticked.'));
  const seconds = stretches.reduce((n, s) => n + s.b - s.a, 0), price = p.models.find(m => m.id === p.model).price;
  if (!await confirmPaid(t('Paid reading'), t('{0} of video, up to {1}.', hm(seconds), usd((seconds * p.fps * 280 + 6000) * price / 1e6)), t('Look closer'))) return;
  try {
    const q = await Host.call('closeStart', { unit: p.unit, model: p.model, fps: p.fps, stretches });
    Object.assign(VD.data, { queue: q.queue, state: q.state, config: q.config });
    CL.box?.end();
    toast(t('{0}: the close look is in the queue.', esc(p.name)), () => go('queue'), t('See'));
    await loadVideos(true);
  } catch (e) { toast(esc(e.message)); }
};
ACT.clstop = async x => { try { await Host.call('closeCancel', { unit: x }); await loadVideos(true); toast(t('The close look left the queue.')); } catch (e) { toast(esc(e.message)); } };
ACT.clfor = x => closeDialog(x);

/* ---- the report ---- */
ACT.creport = async id => {
  let data;
  try { data = await Host.call('closeReport', { unit: id }); } catch (e) { return toast(esc(e.message)); }
  const u = unit(id), job = data.job;
  const at = (video, s) => `<button class="tc num" data-act="cljump" data-x="${esc(video)}|${s}|${esc(id)}">${durT(s)}</button>`;
  const list = (title, items) => items.length ? `<h4>${title}</h4><ul>${items.join('')}</ul>` : '';
  const sections = data.results.map(r => {
    const v = r.video;
    return `<section class="rsec"><h3>${at(v, r.a)} ${t('to')} ${at(v, r.b)} <span class="muted trunc">${esc(data.videos[v]?.title || '')}</span></h3><p>${esc(r.overview)}</p>` +
      list(t('Phases'), r.phases.map(p => `<li>${at(v, p.from)}–${at(v, p.to)} <b>${esc(p.name)}</b>${p.startsWhen ? `<span class="muted"> · ${t('starts when')} ${esc(p.startsWhen)}</span>` : ''}${p.movement ? `<br><span class="muted">${t('Movement')}:</span> ${esc(p.movement)}` : ''}${p.attacks ? `<br><span class="muted">${t('Attacks')}:</span> ${esc(p.attacks)}` : ''}</li>`)) +
      list(t('Attacks'), r.attacks.map(a => `<li><b>${a.gun >= 0 ? t('gun {0}', a.gun) : t('gun unknown')}</b> ${esc(a.what)}${a.bullets ? ' · ' + t('{0} bullets', a.bullets) : ''}${a.every ? ' · ' + t('every {0} s', nf(a.every, 1)) : ''}${a.times.length ? `<br>${a.times.map(s => at(v, s)).join('')}` : ''}</li>`)) +
      list(t('Movement'), r.movement.map(m => `<li>${at(v, m.from)}–${at(v, m.to)} ${esc(m.what)}</li>`)) +
      list(t('Summons'), r.summons.map(s => `<li>${at(v, s.at)} ${esc(s.what)}${s.count ? ' ×' + s.count : ''}</li>`)) +
      list(t('Health bar'), r.health.map(h => `<li>${at(v, h.at)} ${h.percent}%</li>`)) +
      list(t('Lines on screen'), r.lines.map(l => `<li>${at(v, l.at)} <q>${esc(l.what)}</q></li>`)) +
      list(t('Different from the original script'), r.changed.map(c => `<li>${esc(c)}</li>`)) +
      list(t('Not sure'), r.unsure.map(c => `<li class="muted">${esc(c)}</li>`)) + '</section>';
  }).join('');
  const newer = data.newer ? `<p class="note">${ic('info', 's')}<span>${t('This is the report of the run before. The new one: {0}', closeStatus(data.newer))}</span></p>` : '';
  const box = modal(t('Close look: {0}', esc(u ? uname(u) : id)), `<div class="mb rep">${newer}<p class="muted">${closeStatus(job)} ${MODELNAME[job.model] || job.model}, ${toks(job.tokens)}. ${t('Observations of an AI, not facts: check what changes the fight.')}</p>${sections || `<p>${t('Nothing was watched yet.')}</p>`}</div>` +
    `<footer><button class="btn ghost" data-act="cldel" data-x="${esc(id)}">${ic('del', 's')}${t('Delete the report')}</button><span class="grow"></span><button class="btn" data-act="clfor" data-x="${esc(id)}">${ic('zoom')}${t('Look again')}</button><button class="btn pri tools-only" data-act="pack" data-x="${esc(id)}">${ic('box')}${t('Package for Claude Code')}</button></footer>`, 760);
  CL.report = box;
};
ACT.cljump = x => { CL.report?.end(); CL.report = null; ACT.jump(x); };
ACT.cldel = async x => {
  try {
    await Host.call('closeDelete', { unit: x }); CL.report?.end(); CL.report = null; await loadVideos(true);
    toast(t('The report was deleted.'), () => Host.call('closeRestore', { unit: x })
      .then(async () => { await loadVideos(true); toast(t('Undone.')); }).catch(e => toast(esc(e.message))));
  }
  catch (e) { toast(esc(e.message)); }
};

/* ---- the package ---- */
ACT.pack = async id => {
  let info;
  try { info = await Host.call('packInfo', { unit: id }); } catch (e) { return toast(esc(e.message)); }
  CL.report?.end(); CL.report = null;
  const r = info.report, ready = !!r?.readable;
  const item = (ok, title, text, button = '') => `<li>${ic(ok ? 'ok' : 'o0', 's')}<span style="min-width:0"><b>${title}</b>${button}<span class="muted">${text}</span></span></li>`;
  const sheet = t('health {0}, speed {1}, {2} with their numbers, {3}', nf(info.health), nf(info.speed, info.speed % 1 ? 1 : 0), tn(info.guns, '{0} gun', '{0} guns'), tn(info.lines, '{0} line', '{0} lines')) +
    (info.summons.length ? '; ' + t('its units: {0}', esc(info.summons.join(', '))) : '');
  const has = [info.ai ? t('AI: {0} ({1})', esc(info.ai.name), t(AIST[info.ai.madeBy]?.[0] || 'No AI')) : t('no AI yet'), info.original ? t('original script of the old game') : ''].filter(Boolean).join(', ');
  CL.box?.end();
  CL.box = modal(t('Package of {0}', esc(info.name)), `<div class="mb"><p class="muted">${t('A folder with everything Claude Code needs to write its AI, and a request ready to paste into it.')}</p><ul class="plist">` +
    item(true, t('Game sheet'), sheet) +
    item(info.videos > 0, t('Where it shows up'), info.videos ? t('{0} in {1}, with links at the right second', tn(info.moments, '{0} moment', '{0} moments'), tn(info.videos, '{0} video', '{0} videos')) : t('not seen in any video yet')) +
    item(ready, t('Close look'), closeStatus(r), ready ? ` <button class="lk" data-act="creport" data-x="${esc(info.unit)}">${t('Read it')}</button>` : '') +
    item(true, t('Project rules'), t('docs\\writing-enemy-ai.md and what the project has of it: {0}', has)) +
    `</ul></div><footer>${info.made ? `<button class="btn ghost" data-act="clfolder" data-x="${esc(info.unit)}">${ic('folder', 's')}${t('Open the folder')}</button>` : ''}<span class="grow"></span>` +
    `<button class="btn" data-act="clfor" data-x="${esc(info.unit)}">${ic('zoom')}${ready ? t('Look again') : t('Look closer first')}</button><button class="btn pri" data-act="packgo" data-x="${esc(info.unit)}">${ic('copy')}${t('Build and copy the request')}</button></footer>`, 620, () => { CL.box = null; });
};
ACT.clfolder = x => openPlace({ what: 'pack', path: x });
ACT.packgo = async (x, button) => {
  button.disabled = true;
  try {
    const made = await Host.call('packMake', { unit: x });
    copy(made.message, t('The request was copied: paste it into Claude Code.'));
    CL.box?.end();
  } catch (e) { toast(esc(e.message)); button.disabled = false; }
};

/* ---- the queue screen ---- */
function closeUpsCard(st) {
  if (!st.closeUps?.length) return '';
  const on = st.closingUp, job = liveJobs(st).find(j => j.kind === 'close'), now = job && closeOf(job.id);
  return `<section class="card cutcard">${ic(on ? 'load' : 'pause', on ? 's spin' : 's')}<div style="min-width:0;flex:1"><h3>${tn(st.closeUps.length, '{0} close look', '{0} close looks')}</h3>` +
    `<p class="muted trunc">${st.closeUps.map(x => `<button class="lk" data-act="creport" data-x="${esc(x)}">${esc(nameOf(x))}</button>`).join(', ')}${on && now ? ' · ' + t('stretch {0} of {1}', Math.min(now.parts, now.done + 1), now.parts) : on ? '' : ' · ' + t('Paused.')}</p></div>` +
    `${on ? '' : `<button class="btn sm" data-act="qstartclose">${ic('play', 's')}${t('Go on')}</button>`}<button class="btn sm ghost" data-act="clstopall">${t('Cancel')}</button></section>`;
}
ACT.qstartclose = () => queueDo('queueStart');
ACT.clstopall = async () => { for (const x of VD.data.state.closeUps) await Host.call('closeCancel', { unit: x }).catch(e => toast(esc(e.message))); await queueDo('queueData'); };

Host.on('closeUpDone', d => {
  toast(t('{0}: the close look is ready.', esc(d.name)), () => ACT.creport(d.unit), t('Read it'));
  loadVideos(true);
});
