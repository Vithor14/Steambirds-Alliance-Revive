/* the line of one video: ruler, scenes, how many enemies, one row per unit; and the list of times */

/* time <-> place on the line; "only the fights" squeezes what was skipped */
function axis() {
  const v = AN.view, seg = [], thin = v.duration * .012;
  let x = 0;
  for (const s of v.scenes) {
    const w = AN.only && isSkipped(s) ? Math.min(thin, s.b - s.a) : s.b - s.a;
    seg.push({ a: s.a, b: s.b, x0: x, x1: x + w });
    x += w;
  }
  const X = q => { const s = seg.find(z => q <= z.b) || seg[seg.length - 1]; return (s.x0 + (q - s.a) / (s.b - s.a || 1) * (s.x1 - s.x0)) / x; };
  const T = p => { const w = p * x, s = seg.find(z => w <= z.x1) || seg[seg.length - 1]; return s.a + (w - s.x0) / (s.x1 - s.x0 || 1) * (s.b - s.a); };
  return { X, T };
}

const laneW = () => { const w = innerWidth, l = $('.an .l')?.clientWidth || (w > 1240 ? w - 612 : w > 940 ? w - 398 : w - 58); return Math.max(110, l - (w > 940 ? 248 : 164)); };

/* the frames the triage looked at while it was skipping */
const looksHtml = X => AN.only ? '' : AN.view.looks.filter(q => { const s = AN.view.scenes.find(z => q >= z.a && q < z.b); return s && isSkipped(s); }).map(q => `<i style="left:${(X(q) * 100).toFixed(3)}%"></i>`).join('');

function timeline() {
  const v = AN.view, d = v.duration, { X } = axis();
  const W = (a, b) => `left:${(X(a) * 100).toFixed(3)}%;width:max(3px,calc(${((X(b) - X(a)) * 100).toFixed(3)}% - 2px))`;
  const px = laneW() * AN.z, gap = d >= 3600 ? 62 : 50, step = [5, 10, 15, 30, 60, 120, 300, 600].find(s => px / (d / s) >= gap) || 900;
  let ticks = '', lx = -99;
  for (let q = 0; q <= d; q += step) {
    const x = X(q) * px, s = v.scenes.find(z => q >= z.a && q < z.b);
    if (x - lx < gap * .86 || px - x < 14 || (AN.only && q && s && isSkipped(s))) continue;
    lx = x;
    ticks += `<i style="left:${X(q) * 100}%" class="num">${dur(q)}</i>`;
  }
  const max = Math.max(1, ...v.frames.map(f => f.n)), points = [];
  v.frames.forEach((f, i) => {
    const b = i + 1 < v.frames.length ? v.frames[i + 1].t : d, y = 30 - f.n / max * 28;
    points.push(`${(X(f.t) * 1000).toFixed(1)},${y.toFixed(1)} ${(X(b) * 1000).toFixed(1)},${y.toFixed(1)}`);
  });
  const scenes = v.scenes.map(s => {
    const w = X(s.b) - X(s.a), off = isSkipped(s), fight = s.s === 'luta', label = fight ? place(s.pl).name : t(SCENE[s.s][0]);
    return `<button data-act="${fight && !s.off ? 'seekS' : 'skipInfo'}" ${fight && !s.off ? '' : 'data-pop'} data-x="${s.a}" class="${off ? 'hatch' : fight ? '' : 'plain'}" style="${W(s.a, s.b)}${fight && !off ? ';' + bgStyle(s.pl) : ''}" title="${esc(label)}${off ? ', ' + t('skipped') : ''} · ${t('{0} to {1}', dur(s.a), dur(s.b))}">${w * px > (fight ? 52 : label.length * 7 + 16) ? `<span class="trunc">${esc(label)}</span>` : off && w * px >= 25 ? ic(SCENE[s.s][1], 's') : ''}</button>`;
  }).join('');
  const rows = v.species.map(s => {
    const ok = isOk(s.i), name = esc(uname(U(s.i)));
    return `<div class="tr sp ${AN.sel === s.i ? 'on' : ''}" data-i="${esc(s.i)}" style="--k:var(--c${s.col})"><button class="lab" data-act="sel" data-x="${esc(s.i)}" title="${name} (${esc(s.i)})"><b class="no num">${s.no}</b>${ptU(s.i, 26)}${labS(s)}${s.doubt && !ok ? `<span class="q" title="${t('There is a doubt')}">?</span>` : ''}</button>` +
      `<div class="lane">${s.run.map(q => `<i class="run ${s.doubt && !ok && s.alt ? 'unsure' : ''}" style="${W(q.a, q.b)}">${q.n > 1 && (X(q.b) - X(q.a)) * AN.z > .03 ? `<em class="num">×${q.n}</em>` : ''}</i>`).join('')}</div></div>`;
  }).join('');
  return `<div class="tl" data-keep="tl-${esc(AN.id)}"><div class="tl-in" style="--z:${AN.z};--x:${X(AN.t)}"><div class="tr ruler"><div class="lab"></div><div class="lane">${ticks}<b class="phb num">${dur(AN.t)}</b></div></div>` +
    `<div class="tr scn"><div class="lab"><span>${t('Scene')}</span></div><div class="lane">${scenes}<span class="looks" title="${t('The frames it looked at while skipping')}">${looksHtml(X)}</span><i class="phs"></i></div></div>` +
    `<div class="tr cnt"><div class="lab"><span>${t('Enemies on screen')}</span><b class="num muted">${t('up to {0}', max)}</b></div><div class="lane"><svg viewBox="0 0 1000 31" preserveAspectRatio="none" aria-hidden="true"><path d="M0,30 L${points.join(' ')} 1000,30Z"/></svg></div></div>` +
    `${rows}<div class="ph"></div><div class="hv" hidden></div></div></div>`;
}

const timesTable = () => `<div class="tl times" data-keep="tm-${esc(AN.id)}">${AN.view.species.map(s => `<div class="tt ${AN.sel === s.i ? 'on' : ''}">${ptU(s.i, 40)}<div class="n">${unit(s.i) ? `<button class="lk" data-go="units/${esc(s.i)}" title="${t('{0}: every video with it', esc(s.i))}">${labH(s)}</button><p class="muted">${aiSt(unit(s.i))}</p>` : labH(s)}</div><div class="chips">${s.run.map(q => tchip(AN.id, q)).join('')}</div></div>`).join('') || `<p class="muted" style="padding:14px 0">${t('No unit found.')}</p>`}</div>`;

const lower = () => AN.mode === 'line' ? timeline() : timesTable();

/* the playhead */
const ruler = x => { const W = laneW() * AN.z; $$('.ruler i').forEach(e => e.style.visibility = Math.abs(parseFloat(e.style.left) / 100 - x) * W < 37 ? 'hidden' : ''); };
function movePh() {
  const clock = $('.clock');
  if (clock) clock.textContent = dur(AN.t);
  const p = $('.tl-in');
  if (!p) return;
  const x = axis().X(AN.t);
  ruler(x);
  p.style.setProperty('--x', x);
  $('.phb', p).textContent = dur(AN.t);
  const tl = $('.tl:not(.times)');
  if (tl && AN.z > 1) {
    const at = 200 + (tl.scrollWidth - 216) * x;
    if (at < tl.scrollLeft + 230 || at > tl.scrollLeft + tl.clientWidth - 40) tl.scrollLeft = at - tl.clientWidth / 2;
  }
}

/* the rows of the units of this frame stand out, and stay in view */
function here() {
  const tl = $('.tl:not(.times)');
  if (!tl || !AN.view) return;
  const on = new Set(frame().g.map(g => g.i));
  let first = null;
  $$('.tr.sp', tl).forEach(e => { const h = on.has(e.dataset.i); e.classList.toggle('here', h); if (h && !first) first = e; });
  if (!first) return;
  const top = tl.scrollTop + 66, bottom = tl.scrollTop + tl.clientHeight - 34;
  if (!$$('.tr.sp.here', tl).some(e => e.offsetTop >= top && e.offsetTop <= bottom)) tl.scrollTop = first.offsetTop > 150 ? first.offsetTop - 74 : 0;
}

/* hover and drag on the line */
function wireTl() {
  const tl = $('.tl:not(.times)');
  if (!tl) return;
  const ax = axis(), hv = $('.hv', tl);
  let drag = false;
  const at = e => { const l = $('.ruler .lane', tl).getBoundingClientRect(), p = (e.clientX - l.left) / l.width; return p < -.004 || p > 1.004 ? null : ax.T(Math.min(1, Math.max(0, p))); };
  tl.onpointerdown = e => {
    if (!e.target.closest('.lane') || e.target.closest('.hatch')) return;
    const q = at(e);
    if (q === null) return;
    drag = true;
    tl.setPointerCapture?.(e.pointerId);
    seek(q);
  };
  tl.onpointermove = e => {
    const q = e.target.closest('.lane') || drag ? at(e) : null;
    if (q === null) { hv.hidden = true; return; }
    if (drag) return seek(q);
    const f = AN.view.frames[fidx(q)], box = $('.tl-in', tl).getBoundingClientRect();
    hv.hidden = false;
    hv.style.left = (e.clientX - box.left) + 'px';
    hv.classList.toggle('left', e.clientX > innerWidth - (innerWidth > 940 ? 660 : 260));
    const what = f.s !== 'luta' ? t(SCENE[f.s][0]) : f.n ? tn(f.n, '{0} enemy', '{0} enemies') : t('No enemy');
    hv.innerHTML = `<div><b class="num">${dur(f.t)}</b> ${what}${f.g.length ? `<span class="pts">${f.g.slice(0, 6).map(g => ptU(g.i, 26, g.p.length)).join('')}</span>` : ''}</div>`;
  };
  tl.onpointerup = tl.onpointercancel = () => drag = false;
  tl.onpointerleave = () => { hv.hidden = true; };
  tl.onwheel = e => { if (e.ctrlKey) { e.preventDefault(); ACT.z(e.deltaY < 0 ? 1 : -1); } };
}
