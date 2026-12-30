/* shell: navigation, search, notices (from the prototype's shell.js) */
const VIDEO_PAGES = [['videos', 'Videos', 'film'], ['units', 'Units', 'unit'], ['zones', 'Zones', 'map'], ['queue', 'Queue', 'queue'], ['truth', 'Ground truth', 'target']];
const NAV = ANALYSER ? VIDEO_PAGES : [['home', 'Home', 'home'], null, 'Version', ['scripts', 'Scripts', 'term'], ['differences', 'Differences', 'diff'], ['defaults', 'Defaults', 'slid'], ['publish', 'Publish', 'up'], null, 'Videos', ...VIDEO_PAGES, ['received', 'Received', 'dl']];
const PAGES = {};                                    // name -> {name, nav, title, actions, html, after, patch, refresh, onQueue, key, leave}
const page = (n, o) => PAGES[n] = o;
let R = { page: HOME, arg: '', q: {} };
function parse() {
  const h = decodeURI(location.hash.slice(2) || HOME), [p, qs] = h.split('?'), [a, ...b] = p.split('/');
  return { page: PAGES[a] ? a : HOME, arg: b.join('/'), q: Object.fromEntries(new URLSearchParams(qs || '')) };
}
const go = (p, q) => { const h = '#/' + p + (q ? '?' + new URLSearchParams(q) : ''); if (location.hash === h) render(); else location.hash = h; };

const dark = () => S.theme === 'system' ? matchMedia('(prefers-color-scheme: dark)').matches : S.theme === 'dark';
function applyTheme() {
  document.documentElement.dataset.theme = dark() ? 'dark' : 'light';
  Host.call('theme', { dark: dark() });
  side();
}

/* what waits in a screen, shown beside its name */
const badges = () => ({
  differences: !ANALYSER && DF.data?.testCopy ? DF.data.test.filter(e => e.update && !e.kept).length : 0,
  videos: VD.data ? VD.data.videos.filter(v => v.st === 'lido' && v.reading?.need > 0).length : 0,
  queue: VD.data ? VD.data.queue.length + (VD.data.state?.checks || 0) + (VD.data.state?.closeUps?.length || 0) : 0,
  truth: VD.data?.state?.tests || 0,
  received: ANALYSER ? 0 : RC.count,
});

function side() {
  const cur = PAGES[R.page]?.nav || R.page, b = badges();
  const sub = ANALYSER ? 'Steambirds ' + esc(S.version) : S.version ? t('{0} in progress', esc(S.version)) : '';
  $('.side').innerHTML = `<a class="brand" href="#/${HOME}" aria-label="${APP}, ${t(ANALYSER ? 'Videos' : 'Home')}"><img src="img/emblem.svg" alt=""><div><b>${APP}</b><span class="num">${sub}</span></div></a>` +
    NAV.map(n => n === null ? '' : typeof n === 'string' ? `<h2>${t(n)}</h2>` :
      `<button class="nav" data-go="${n[0]}" title="${t(n[1])}" ${cur === n[0] ? 'aria-current="page"' : ''}>${ic(n[2])}<span>${t(n[1])}</span>${b[n[0]] ? `<em>${nf(b[n[0]])}</em>` : ''}</button>`).join('') +
    `<div class="grow"></div><button class="nav" data-go="settings" title="${t('Settings')}" ${cur === 'settings' ? 'aria-current="page"' : ''}>${ic('gear')}<span>${t('Settings')}</span></button><button class="nav" data-act="theme" title="${t('Switch between light and dark')}">${ic(dark() ? 'sun' : 'moon')}<span>${dark() ? t('Light theme') : t('Dark theme')}</span></button>`;
}

function topBar() {
  const p = PAGES[R.page];
  $('.top').innerHTML = `<div style="min-width:0">${p.title()}</div><div class="grow"></div><button class="find" data-act="palette" aria-label="${t('Search')}">${ic('find', 's')}<span class="trunc">${t(ANALYSER ? 'Search a unit or a video' : 'Search a unit, a video or a script')}</span><kbd>Ctrl K</kbd></button>${p.actions ? p.actions() : ''}`;
}

function render(keep) {
  const af = document.activeElement, fk = af && af !== document.body && af.matches(':focus-visible') && (af.dataset.act || af.dataset.go) ? { ...af.dataset } : null;
  const refocus = () => fk && $$('.app [data-act],.app [data-go]').find(e => e.dataset.act === fk.act && e.dataset.go === fk.go && e.dataset.x === fk.x)?.focus({ preventScroll: true });
  const m = $('main'), p = PAGES[R.page];
  // a screen that can change in place does, so that a video goes on playing
  if (keep && p.patch?.()) { topBar(); side(); statusBar(); refocus(); document.title = t(p.name) + ' · ' + APP; return; }
  const sc = keep ? $$('[data-keep]', m).map(e => [e.dataset.keep, e.scrollTop, e.scrollLeft]) : [];
  topBar(); side(); statusBar();
  const console_ = keep ? $('.conhost[data-view=page]', m) : null;   // moved over as it is, not rebuilt
  m.innerHTML = p.html();
  if (console_) $('.conhost[data-view=page]', m)?.replaceWith(console_);
  sc.forEach(([k, a, b]) => { const e = $(`[data-keep="${k}"]`, m); if (e) { e.scrollTop = a; e.scrollLeft = b; } });
  p.after && p.after(keep);
  refocus();
  document.title = t(p.name) + ' · ' + APP;
}
window.addEventListener('hashchange', () => { const old = R; R = parse(); const pg = PAGES[old.page]; if (old.page !== R.page && pg.leave) pg.leave(); closePop(); render(old.page === R.page); });

/* actions: data-act="name" data-x="…" */
const ACT = {};
document.addEventListener('click', e => {
  const g = e.target.closest('[data-go],[data-act]');
  if (!e.target.closest('.pop') && !(g && g.dataset.act && g.dataset.pop !== undefined)) closePop();
  if (!g || g.hasAttribute('disabled')) return;
  if (g.dataset.act) { const f = ACT[g.dataset.act]; if (f) { e.preventDefault(); f(g.dataset.x, g, e); } }
  else { e.preventDefault(); go(g.dataset.go); }
});
document.addEventListener('input', e => { const f = e.target.dataset.in && ACT[e.target.dataset.in]; if (f) f(e.target.value, e.target, e); });
document.addEventListener('change', e => { const f = e.target.dataset.ch && ACT[e.target.dataset.ch]; if (f) f(e.target.value, e.target, e); });
document.addEventListener('submit', e => { e.preventDefault(); const f = e.target.dataset.form && ACT[e.target.dataset.form]; if (f) f(new FormData(e.target).get('value'), e.target, e); });
ACT.theme = () => { S.theme = dark() ? 'light' : 'dark'; save({ theme: S.theme }); applyTheme(); if (R.page === 'settings') render(true); };
const openPlace = args => Host.call('open', args).then(ok => ok || toast(t('That is not there yet.'))).catch(e => toast(esc(e.message)));
ACT.open = x => openPlace({ what: x });
ACT.openFile = x => openPlace({ what: 'file', path: x });
ACT.link = x => Host.call('link', { url: x });
ACT.closeside = () => { $('.split')?.classList.remove('open'); };
/* the button that closes the side panel on a narrow window */
const closer = () => `<div class="closer"><button class="btn icon sm" data-act="closeside" aria-label="${t('Close')}">${ic('x', 's')}</button></div>`;
/* two clicks open: a video its analysis, a unit its best moment */
document.addEventListener('dblclick', e => {
  if (e.target.closest('button')) return;
  const v = e.target.closest('.vrow'), u = e.target.closest('.uline:not(.hd),.ucard');
  if (v && VD.byId.get(v.dataset.x)?.reading) go('video/' + v.dataset.x);
  else if (u) { const best = bestOf(unit(u.dataset.x)); if (best) go('video/' + best.video, { t: best.best }); }
});
/* the analysis measures its line: a new width draws it again */
let resizeTimer = 0, width = innerWidth;
addEventListener('resize', () => {
  if (innerWidth === width) return;
  width = innerWidth;
  closePop();
  clearTimeout(resizeTimer);
  resizeTimer = setTimeout(() => PAGES[R.page].patch && render(true), 160);
});

/* notices with undo */
function toast(text, undo, label = t('Undo'), ms = undo ? 6500 : 4200) {
  const e = document.createElement('div'); e.className = 'toast'; e.setAttribute('role', 'status'); e.innerHTML = `<span>${text}</span>`;
  if (undo) { const b = document.createElement('button'); b.textContent = label; b.onclick = () => { undo(); e.remove(); }; e.append(b); }
  const h = $('.toasts'); while (h.children.length > 2) h.firstChild.remove(); h.append(e); setTimeout(() => e.remove(), ms);
}

/* pop-up beside a control */
let popEl = null;
function pop(at, html, w = 300) {
  closePop(); popEl = document.createElement('div'); popEl.className = 'pop'; popEl.style.width = w + 'px'; popEl.innerHTML = html; document.body.append(popEl);
  const r = at.getBoundingClientRect(), h = popEl.offsetHeight, W = popEl.offsetWidth; let x = Math.min(innerWidth - W - 12, Math.max(12, r.left)), y = r.bottom + 6; if (y + h > innerHeight - 12) y = Math.max(12, r.top - h - 6); popEl.style.left = x + 'px'; popEl.style.top = y + 'px'; (popEl.querySelector('textarea,input') || popEl.querySelector('button'))?.focus({ preventScroll: true }); return popEl;
}
const closePop = () => { popEl?.remove(); popEl = null; };

const veil = () => { const f = document.activeElement; $('.app').inert = true; return () => { $('.app').inert = false; f?.isConnected && f.focus?.({ preventScroll: true }); }; };

function modal(title, html, w = 640, onClose) {
  const v = document.createElement('div'); v.className = 'veil';
  v.innerHTML = `<div class="pal mod" role="dialog" aria-label="${title}" style="width:min(${w}px,94vw)"><header><h2>${title}</h2><button class="btn icon sm ghost" data-close aria-label="${t('Close')}">${ic('x', 's')}</button></header>${html}</div>`;
  document.body.append(v);
  const back = veil(), onEsc = e => { if (e.key === 'Escape') { e.stopPropagation(); end(); } }, end = () => { v.remove(); back(); document.removeEventListener('keydown', onEsc, true); onClose?.(); };
  v.addEventListener('click', e => { if (e.target === v || e.target.closest('[data-close]')) end(); });
  document.addEventListener('keydown', onEsc, true);
  v.querySelector('input,.btn.pri')?.focus();
  v.end = end;
  return v;
}

/* Ctrl+K */
let PALR = [];
ACT.palette = () => {
  closePop();
  const v = document.createElement('div'); v.className = 'veil';
  v.innerHTML = `<div class="pal" role="dialog" aria-label="${t('Search')}"><label class="field">${ic('find')}<input placeholder="${t(ANALYSER ? 'A unit, a video or a screen' : 'A unit, a video, a script or a screen')}" aria-label="${t('Search')}" autocomplete="off" spellcheck="false"></label><div class="res" role="listbox"></div></div>`;
  document.body.append(v); const back = veil(), i = $('input', v), res = $('.res', v); let sel = 0;
  const draw = () => {
    const q = fold(i.value.trim()), hit = s => q.split(/\s+/).every(w => fold(s).includes(w)), out = [];
    const g = (title, l) => l.length && out.push([title, l]);
    g(t('Screens'), [...NAV.filter(Array.isArray), ['settings', 'Settings', 'gear']].filter(n => hit(t(n[1]) + ' ' + n[1])).slice(0, q ? 4 : 10).map(n => ({ h: `${ic(n[2])}<span>${t(n[1])}</span>`, f: () => go(n[0]) })));
    if (q) {
      g(t('Units'), (VD.units || []).filter(u => u.n && hit(u.n + ' ' + u.id)).sort((a, b) => moments(b) - moments(a)).slice(0, 7).map(u => ({
        h: `${pt(u, 30)}<span class="trunc">${esc(u.n)} <span class="mono faint">${esc(u.id)}</span></span><span class="muted">${moments(u) ? `${tn(seen(u).length, '{0} video', '{0} videos')}, ${tn(moments(u), '{0} moment', '{0} moments')}` : t('not seen yet')}</span>`,
        f: () => go('units/' + u.id),
      })));
      g(t('Videos'), (VD.data?.videos || []).filter(v => !v.off && hit(v.title + ' ' + v.channel)).slice(0, 6).map(v => ({
        h: `${thumb(v, 54)}<span class="trunc">${esc(vname(v))}</span><span class="muted">${esc(v.channel)}</span>`,
        f: () => go((v.reading ? 'video/' : 'videos/') + v.id),
      })));
    }
    g(t('Scripts'), S.scripts.filter(s => hit(t(s.title) + ' ' + s.file)).slice(0, q ? 6 : 20).map(s => ({ h: `${ic(s.icon)}<span>${tx(s.title)}</span><span class="muted mono">${esc(s.file)}</span>`, f: () => go('scripts/' + s.id) })));
    PALR = out.flatMap(o => o[1]); sel = Math.min(sel, Math.max(0, PALR.length - 1)); let k = 0;
    res.innerHTML = out.map(([title, l]) => `<h4>${title}</h4>` + l.map(o => `<button role="option" data-k="${k}" aria-selected="${k++ === sel}">${o.h}</button>`).join('')).join('') || `<div class="empty" style="padding:28px">${ic('find')}<p>${t('Nothing with that name.')}</p></div>`;
    $('[aria-selected=true]', res)?.scrollIntoView({ block: 'nearest' });
  };
  const end = () => { v.remove(); back(); document.removeEventListener('keydown', key, true); }, pick = k => { const o = PALR[k]; end(); o && o.f(); };
  const key = e => { if (e.key === 'Escape') { e.stopPropagation(); end(); } else if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); sel = (sel + (e.key === 'ArrowDown' ? 1 : -1) + PALR.length) % Math.max(1, PALR.length); draw(); } else if (e.key === 'Enter') { e.preventDefault(); pick(sel); } };
  document.addEventListener('keydown', key, true); i.oninput = () => { sel = 0; draw(); }; res.onclick = e => { const b = e.target.closest('button'); if (b) pick(+b.dataset.k); }; v.onmousedown = e => { if (e.target === v) end(); }; draw(); i.focus();
};
document.addEventListener('keydown', e => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); if (!$('.veil')) ACT.palette(); }
  else if ((e.ctrlKey || e.metaKey) && (e.key === "'" || e.code === 'Backquote')) { e.preventDefault(); if (!$('.veil')) ACT.console?.(); }
  else if (e.key === 'Escape') { if (popEl) return closePop(); if ($('.drawer')) return $('.drawer').remove(); ACT.closeside(); }
  // Ctrl A chooses everything of a list, where the page has one.
  else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'a' && PAGES[R.page].all && !/input|select|textarea/i.test(e.target.tagName) && !$('.veil')) { e.preventDefault(); PAGES[R.page].all(); }
  else if (!/input|select|textarea/i.test(e.target.tagName) && !e.ctrlKey && !e.metaKey && !e.altKey && !$('.veil')) { const p = PAGES[R.page]; p.key && p.key(e); }
});
const copy = (text, msg) => navigator.clipboard.writeText(text).then(() => toast(msg), () => toast(t('It could not be copied.')));
