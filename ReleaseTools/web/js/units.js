/* the list of units, and where each one was filmed (from the prototype's s-units.js) */
const UF = { q: '', ai: 'all', pl: '', k: 'enemy', ord: 'seen', seen: false, view: 'list', cur: null, more: new Set() };
const UK = {
  enemy: ['Enemies', u => u.k === 'boss' || u.k === 'armed'], boss: ['Only bosses', u => u.k === 'boss'],
  unarmed: ['Unarmed', u => u.k === 'unarmed'], scenery: ['Scenery', u => u.k === 'scenery'], all: ['Everything', () => true],
};
const UORD = {
  seen: ['Most seen in videos', (a, b) => moments(b) - moments(a) || (b.k === 'boss') - (a.k === 'boss') || (b.n ? 1 : 0) - (a.n ? 1 : 0) || uname(a).localeCompare(uname(b))],
  name: ['Name', (a, b) => (a.n ? 0 : 1) - (b.n ? 0 : 1) || uname(a).localeCompare(uname(b)) || a.id.localeCompare(b.id)],
  health: ['Most health', (a, b) => (b.hp || 0) - (a.hp || 0)],
};
const UAI = [['all', 'All units', () => true], ['none', 'No AI', u => !u.ai && u.k !== 'scenery'], ['batch', 'Batch AI', u => u.ai === 'batch'],
  ['original', 'Old game', u => u.ai === 'original'], ['reviewed', 'Reviewed', u => u.ai === 'assisted' || u.ai === 'hand']];

function ufilter(ai = UF.ai) {
  const q = fold(UF.q.trim()).split(/\s+/), f = UAI.find(a => a[0] === ai)[2], k = UK[UF.k][1];
  return VD.units.filter(u => k(u) && f(u) && (!UF.pl || u.p.includes(UF.pl)) && (!UF.seen || seen(u).length) && (!UF.q || q.every(w => fold(u.n + ' ' + u.id).includes(w)))).sort(UORD[UF.ord][1]);
}

const seenLine = u => {
  const s = seen(u);
  return s.length ? `<b class="num">${tn(moments(u), '{0} moment', '{0} moments')}</b><span class="muted">${tn(s.length, 'in {0} video', 'in {0} videos')}</span>` : `<span class="faint">${t('not seen yet')}</span>`;
};
const urow = u => `<article class="uline ${UF.cur === u.id ? 'on' : ''}" data-act="ucur" data-x="${esc(u.id)}">${pt(u, 46)}<div class="m"><h3 class="trunc">${esc(uname(u))}</h3><p class="mono faint trunc">${esc(u.id)}</p></div><div class="k muted">${t(KIND[u.k])}</div>` +
  `<div class="z">${u.p.length ? zn(u.p[0]) : ''}${u.p.length > 1 ? `<span class="muted num" title="${u.p.slice(1).map(p => esc(place(p).name)).join(', ')}">+${u.p.length - 1}</span>` : ''}</div><div class="a">${aiSt(u)}</div><div class="s">${seenLine(u)}</div></article>`;
const ucard = u => `<article class="ucard ${UF.cur === u.id ? 'on' : ''}" data-act="ucur" data-x="${esc(u.id)}">${pt(u, 76)}<h3 class="trunc">${esc(uname(u))}</h3><p class="muted">${u.ai || u.k === 'scenery' ? '' : `<span class="st warn" title="${t('No AI')}">${ic('o0', 's')}</span>`}${moments(u) ? `<span class="num">${tn(moments(u), '{0} moment', '{0} moments')}</span>` : t('not seen')}</p></article>`;

/* who shows up at the same time, from the stretches of both */
function company(u) {
  const mine = seen(u), found = [];
  for (const other of VD.units) {
    if (other.id === u.id) continue;
    let together = 0;
    for (const theirs of seen(other)) for (const a of mine) if (a.video === theirs.video)
      for (const x of a.runs) for (const y of theirs.runs) together += Math.max(0, Math.min(x.b, y.b) - Math.max(x.a, y.a));
    if (together > 0) found.push([other, together]);
  }
  return found.sort((a, b) => b[1] - a[1]).slice(0, 6);
}
const bestOf = u => [...seen(u)].sort((a, b) => b.named - a.named || b.max - a.max)[0];
const miniMap = (v, s) => {
  const length = v.duration || Math.max(1, ...(v.reading?.scenes || []).map(x => x.b));
  const at = (a, b) => `left:${a / length * 100}%;width:${(b - a) / length * 100}%`;
  return `<span class="mm" title="${t('Where it shows in the video')}"><i style="left:0;width:100%"></i>${(v.reading?.scenes || []).filter(isSkipped).map(x => `<i class="hatch" style="${at(x.a, x.b)}"></i>`).join('')}${s.runs.map(q => `<b style="left:${q.a / length * 100}%;width:max(3px,${(q.b - q.a) / length * 100}%)"></b>`).join('')}</span>`;
};

function uinsp(u) {
  if (!u) return `<div class="empty" style="height:100%">${ic('unit')}<p>${t('Choose a unit to see in which videos and seconds it shows up.')}</p></div>`;
  const list = seen(u).map(s => ({ s, v: VD.byId.get(s.video) })).filter(x => x.v), tw = samePhoto(u), best = bestOf(u), co = company(u);
  const num = x => nf(Math.abs(x), x % 1 ? 1 : 0);
  const speed = u.min === u.max ? (u.max ? num(u.max) : '0') : t('{0} to {1}', num(u.min), num(u.max));
  const guess = list.length ? [] : VD.data.videos.filter(v => v.st === 'ler' && (u.p.includes(v.top) || (u.n && fold(v.title).includes(fold(u.n))))).slice(0, 3);
  const videos = list.length
    ? `<p class="muted" style="font-size:12.5px;margin-top:2px">${t('{0} in {1}. A click opens at that second.', tn(moments(u), '{0} moment', '{0} moments'), tn(list.length, '{0} video', '{0} videos'))}</p><div class="ws">${list.map(({ s, v }) => {
      const key = u.id + '|' + v.id, all = UF.more.has(key), n = 9;
      return `<div class="wv"><button class="wh" data-go="video/${v.id}?t=${s.runs[0].a}&u=${esc(encodeURIComponent(u.id))}">${thumb(v, 92)}<span><b>${esc(vname(v))}</b><span class="muted">${esc(v.channel)}${v.reading?.source === 'claude' ? ' · ' + t('by hand') : ''}</span></span></button>${miniMap(v, s)}` +
        `<div class="chips tight">${s.runs.slice(0, all ? 999 : n).map(z => tchip(v.id, z, u.id)).join('')}${s.runs.length > n && !all ? `<button class="tc more" data-act="umore" data-x="${esc(key)}">${t('{0} more', s.runs.length - n)}</button>` : ''}</div></div>`;
    }).join('')}</div><button class="btn sm ghost" data-act="ulinks" data-x="${esc(u.id)}" style="margin-top:4px">${ic('copy', 's')}${t('Copy the links with the times')}</button>`
    : `<p class="muted" style="margin-top:4px">${guess.length ? t('These videos still to read may have it, by their titles:') : t('No video still to read names it or its place in the title. The triage of the others will tell.')}</p>` +
      guess.map(v => `<div class="wh st2">${thumb(v, 92)}<span><b>${esc(vname(v))}</b><button class="btn sm" data-act="enq" data-x="${v.id}">${ic('plus', 's')}${t('Put in the queue')}</button></span></div>`).join('');
  return `<div class="uhead" style="${u.p.length ? bgStyle(u.p[0]) : ''}"><span class="fade"></span>${pt(u, 104, 0, 'bare')}</div><div class="insp" style="padding-top:4px"><div><h2>${esc(uname(u))}</h2><p class="mono faint">${esc(u.id)}</p><div class="chips" style="margin-top:9px;gap:12px">${aiSt(u)}<span class="muted">${t(KIND[u.k])}${u.tier ? ', ' + t('level {0}', u.tier) : ''}</span></div></div>` +
    `<div class="facts"><div><b class="num">${u.hp ? nf(u.hp) : '?'}</b><span>${t('health')}</span></div><div><b class="num">${speed}</b><span>${u.min === 0 && u.max === 0 ? t('stands still') : t('speed')}</span></div><div><b class="num">${u.guns || 0}</b><span>${u.guns === 1 ? t('gun') : t('guns')}</span></div></div>` +
    `<div class="chips">${best ? `<button class="btn pri" data-act="jump" data-x="${best.video}|${best.best}|${esc(u.id)}">${ic('play')}${t('See the best moment')}</button>` : ''}<button class="btn tools-only ${best ? '' : 'pri'}" data-act="pack" data-x="${esc(u.id)}">${ic('box')}${t('Package for Claude Code')}</button>` +
    `${u.aiFile ? `<button class="btn ghost" data-act="openAi" data-x="${esc(u.aiFile)}" data-u="${esc(u.id)}" title="${ANALYSER ? t('In the launcher, where the simulator is') : t("In your testing copy's launcher, where the simulator is")}">${ic('ext', 's')}${t('Open its AI')}</button>` : ''}</div>` +
    closeSection(u) +
    `<section><h3>${list.length ? t('Videos and times') : t('Not seen yet')}</h3>${videos}</section>` +
    (co.length ? `<section><h3>${t('Shows up with')}</h3><div class="co">${co.map(([x, seconds]) => `<button data-act="ucur" data-x="${esc(x.id)}" title="${t('{0}: {1} together', esc(uname(x)), hm(seconds))}">${pt(x, 42)}<span class="trunc">${esc(uname(x))}</span></button>`).join('')}</div></section>` : '') +
    (tw.length ? `<section><h3>${t('Same photo as')}</h3><p class="muted" style="font-size:12.5px;margin:2px 0 8px">${t('Without the name on screen, only you can tell them apart.')}</p><div class="co">${tw.slice(0, 6).map(x => `<button data-act="ucur" data-x="${esc(x.id)}" title="${esc(uname(x))} (${esc(x.id)})">${pt(x, 42)}<span class="trunc ${uname(x) === uname(u) ? 'mono' : ''}">${esc(uname(x) === uname(u) ? x.id : uname(x))}</span></button>`).join('')}</div></section>` : '') +
    `<dl class="kv"><dt>${t('Places')}</dt><dd>${u.p.map(p => `<button class="lk" data-act="upl" data-x="${esc(p)}">${esc(place(p).name)}</button>`).join(', ') || '—'}</dd>${u.aiFile ? `<dt>${t('AI file')}</dt><dd class="mono">${esc(u.aiFile)}</dd>` : ''}</dl></div>`;
}

/* the close look of a unit, in its inspector */
function closeSection(u) {
  const c = closeOf(u.id);
  if (!c && !seen(u).length) return '';
  return `<section><h3>${t('Close look')}</h3><p class="muted" style="font-size:12.5px;margin:2px 0 8px">${closeStatus(c)}</p><div class="chips">${c?.readable ? `<button class="btn sm" data-act="creport" data-x="${esc(u.id)}">${ic('txt', 's')}${t('Read it')}</button>` : ''}<button class="btn sm ghost" data-act="clfor" data-x="${esc(u.id)}">${ic('zoom', 's')}${c ? t('Look again') : t('Look closer')}</button></div></section>`;
}

const ulist = () => {
  const l = ufilter();
  if (!l.length) return `<div class="empty">${ic('find')}<p>${t('No unit with these filters.')}</p><button class="btn" data-act="ureset">${t('Clear the filters')}</button></div>`;
  return UF.view === 'list'
    ? `<div class="uline hd"><span></span><span>${t('Unit')}</span><span class="k">${t('Kind')}</span><span class="z">${t('Place')}</span><span class="a">${t('AI')}</span><span class="s">${t('In the videos')}</span></div>` + l.map(urow).join('')
    : `<div class="ugrid">${l.map(ucard).join('')}</div>`;
};
const uchips = () => UAI.map(([k, n]) => `<button class="chip" aria-pressed="${UF.ai === k}" data-act="uai" data-x="${k}">${t(n)}<b>${ufilter(k).length}</b></button>`).join('');

page('units', {
  name: 'Units',
  title: () => {
    if (!VD.units || !VD.data) return `<h1>${t('Units')}</h1><p class="sub">${t('Reading…')}</p>`;
    const enemies = VD.units.filter(UK.enemy[1]), shown = enemies.filter(u => seen(u).length);
    return `<h1>${t('Units')}</h1><p class="sub num">${t('{0} enemies, {1} already seen in a video, {2} of those without AI', nf(enemies.length), nf(shown.length), nf(shown.filter(u => !u.ai).length))}</p>`;
  },
  html() {
    if (!VD.units || !VD.data) return `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Reading…')}</p></div></div>`;
    if (!VD.units.length) return `<div class="page"><div class="empty soonpage">${ic('unit')}<p>${esc(VD.unitProblem ? t(VD.unitProblem) : t('There is no unit here yet.'))}</p></div></div>`;
    if (R.arg && unit(R.arg)) {
      const n = unit(R.arg);
      if (UF.cur !== n.id) { UF.cur = n.id; if (!UK[UF.k][1](n)) UF.k = 'all'; }
    } else if (!UF.cur) UF.cur = ufilter()[0]?.id;
    return `<div class="split ${R.arg ? 'open' : ''}"><div class="l"><div class="tools"><label class="field" style="flex:1 1 220px;max-width:380px">${ic('find', 's')}<input value="${esc(UF.q)}" data-in="uq" placeholder="${t('Name in English or id')}" aria-label="${t('Filter units')}"></label>` +
      `<select class="sel" data-ch="upl" aria-label="${t('Place')}">${PLOPT(UF.pl, t('Any place'))}</select><select class="sel" data-ch="uk" aria-label="${t('Kind')}">${Object.entries(UK).map(([k, o]) => `<option value="${k}" ${UF.k === k ? 'selected' : ''}>${t(o[0])}</option>`).join('')}</select>` +
      `<button class="tgl" role="switch" aria-checked="${UF.seen}" data-act="useen"><i></i>${t('Only those seen in videos')}</button><span class="grow"></span><div class="seg"><button data-act="uview" data-x="list" aria-pressed="${UF.view === 'list'}" title="${t('List')}" aria-label="${t('List')}">${ic('rows', 's')}</button><button data-act="uview" data-x="grid" aria-pressed="${UF.view === 'grid'}" title="${t('Only the photos')}" aria-label="${t('Only the photos')}">${ic('grid', 's')}</button></div>` +
      `<div class="chips" style="flex:1 1 100%"><span id="uchips" class="chips">${uchips()}</span><span class="grow"></span><label class="ord"><span class="muted">${t('Order')}</span><select class="sel" data-ch="uord" aria-label="${t('Order')}">${Object.entries(UORD).map(([k, o]) => `<option value="${k}" ${UF.ord === k ? 'selected' : ''}>${t(o[0])}</option>`).join('')}</select></label></div></div>` +
      `<div class="list ulist" id="ulist" data-keep="ul">${ulist()}</div></div><aside class="r" data-keep="ui" id="uinsp" aria-label="${t('Chosen unit')}">${closer()}${uinsp(UF.cur && unit(UF.cur))}</aside></div>`;
  },
  after(keep) {
    loadVideos();
    loadUnits();
    if (!keep && R.arg) requestAnimationFrame(() => $('.uline.on,.ucard.on')?.scrollIntoView({ block: 'center' }));
  },
  refresh() {
    if (!$('#ulist') || !VD.units) return render(true);
    topBar();
    udraw();
    const i = $('#uinsp'), y = i.scrollTop;
    i.innerHTML = closer() + uinsp(UF.cur && unit(UF.cur));
    i.scrollTop = y;
  },
  key(e) {
    if (!VD.units || (e.key !== 'ArrowDown' && e.key !== 'ArrowUp')) return;
    e.preventDefault();
    const l = ufilter(), i = l.findIndex(u => u.id === UF.cur), n = l[Math.max(0, Math.min(l.length - 1, i + (e.key === 'ArrowDown' ? 1 : -1)))];
    if (n) { ACT.ucur(n.id, null, null, 1); $('.uline.on,.ucard.on')?.scrollIntoView({ block: 'nearest' }); }
  },
});

const udraw = () => { if (!$('#ulist')) return; $('#ulist').innerHTML = ulist(); $('#uchips').innerHTML = uchips(); };
ACT.uq = x => { UF.q = x; udraw(); };
ACT.uai = x => { UF.ai = x; udraw(); };
ACT.uk = x => { UF.k = x; udraw(); };
ACT.uord = x => { UF.ord = x; udraw(); };
ACT.useen = () => { UF.seen = !UF.seen; render(true); };
ACT.uview = x => { UF.view = x; render(true); };
ACT.upl = x => { UF.pl = x; if (R.page !== 'units') return go('units'); render(true); };
ACT.ureset = () => { Object.assign(UF, { q: '', ai: 'all', pl: '', k: 'enemy', seen: false }); render(); };
ACT.ucur = (x, g, e, key) => {
  if (R.page !== 'units') return go('units/' + x);
  UF.cur = x;
  $$('.uline,.ucard').forEach(r => r.classList.toggle('on', r.dataset.x === x));
  const i = $('#uinsp');
  i.innerHTML = closer() + uinsp(unit(x));
  i.scrollTop = 0;
  if (!key) $('.split').classList.add('open');
};
ACT.openAi = async (x, b) => {
  try { await Host.call('openAi', { id: x, unit: b.dataset.u }); toast(t('Opening {0} in the launcher', esc(x))); }
  catch (e) { toast(esc(e.message)); }
};
ACT.umore = x => { UF.more.add(x); const i = $('#uinsp'), y = i.scrollTop; i.innerHTML = closer() + uinsp(unit(UF.cur)); i.scrollTop = y; };
ACT.ulinks = x => {
  const u = unit(x), lines = [`${uname(u)} (${u.id})`];
  let count = 0;
  for (const s of seen(u)) {
    const v = VD.byId.get(s.video);
    if (!v) continue;
    lines.push('', v.title);
    s.runs.forEach(q => { count++; lines.push(`${t('{0} to {1}', dur(q.a), dur(q.b))}  ${v.file ? '' : yt(v.id, q.a)}`); });
  }
  copy(lines.join('\n'), tn(count, '{0} link copied', '{0} links copied'));
};
