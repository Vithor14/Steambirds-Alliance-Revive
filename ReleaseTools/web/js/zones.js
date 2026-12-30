/* what each place has: the AI of its enemies, what the videos showed of it, and whether the reading leaves it out (from the prototype's s-units.js) */
const reviewedAi = u => u.ai === 'hand' || u.ai === 'assisted';

function zoneOf(k) {
  const list = VD.units.filter(u => u.p.includes(k) && (u.k === 'boss' || u.k === 'armed'));
  const videos = VD.data.videos.filter(v => v.st !== 'fora' && !(config().hideRevive && v.revive));
  return {
    list,
    reviewed: list.filter(reviewedAi),
    other: list.filter(u => u.ai && !reviewedAi(u)),
    none: list.filter(u => !u.ai),
    seen: list.filter(u => seen(u).length),
    // the same videos "See videos" lists
    read: videos.filter(v => v.reading && (v.reading.places.includes(k) || (k === 'z:events' && vunits(v).some(u => u.p.includes(k))))),
    toRead: videos.filter(v => !v.reading && v.top === k),
  };
}

const coverBar = z => {
  const part = (cls, n) => n ? `<i class="${cls}" style="flex:${n}"></i>` : '';
  return `<span class="cov" title="${t('{0} reviewed, {1} batch or of the old game, {2} without AI', z.reviewed.length, z.other.length, z.none.length)}">${part('ok', z.reviewed.length)}${part('lot', z.other.length)}${part('n0', z.none.length)}</span>`;
};

/* the enemies still without AI, a click away from their sheet; six fit a card, five when there are more */
const noAiRow = (k, list) => {
  const n = list.length > 6 ? 5 : list.length;
  return n ? `<div class="zno"><span class="muted">${t('Without AI:')}</span>${list.slice(0, n).map(u => `<button data-act="zUnit" data-x="${esc(u.id)}" data-p="${k}" title="${esc(uname(u))}">${pt(u, 26)}</button>`).join('')}${list.length > n ? `<button class="lk num" data-act="zNoAi" data-x="${k}" title="${t('All of them in Units')}">+${list.length - n}</button>` : ''}</div>` : '';
};

function zoneCard(k) {
  const p = place(k), z = zoneOf(k), off = skipZones().includes(k), n = z.list.length, videos = z.read.length + z.toRead.length;
  const about = z.read.length ? tn(z.read.length, '{0} video read', '{0} videos read') + (n ? ', ' + t('{0} of {1} seen', z.seen.length, n) : '')
    : z.toRead.length ? tn(z.toRead.length, '{0} video to read, by its title', '{0} videos to read, by their titles') : t('no video yet');
  const body = n
    ? `${coverBar(z)}<p class="num"><b>${z.reviewed.length + z.other.length}</b> <span class="muted">${tn(n, 'of {0} enemy with AI', 'of {0} enemies with AI')}</span></p><p class="muted num">${about}</p>${noAiRow(k, z.none)}`
    : `<p class="st warn">${ic('warn', 's')}${p.map === false ? t('Not in the project yet') : t('No enemy of its own')}</p><p class="muted num">${about}</p>`;
  const outline = p.kind === 'dungeon' && outlineVideos(k).length;
  return `<article class="zcard ${off ? 'off' : ''}"><button class="zim" style="${bgStyle(k)}" data-act="zUnits" data-x="${k}" aria-label="${t('See the units of {0}', esc(p.name))}"><b class="disp">${esc(p.name)}</b></button><div class="zb">${body}<div class="zf">` +
    (videos ? `<button class="btn sm ghost" data-act="zVideos" data-x="${k}">${ic('film', 's')}${t('See videos')}</button>` : `<button class="btn sm ghost" data-act="vfind" data-x="${esc(k === 'z:events' ? 'event' : p.name)}">${ic('find', 's')}${t('Find videos')}</button>`) +
    (outline ? `<button class="btn icon sm ghost" data-go="outline?place=${k}" title="${t('Build the outline of its map from a video file')}" aria-label="${t('Build the outline of its map from a video file')}">${ic('map', 's')}</button>` : '') +
    `<span class="grow"></span>` +
    (p.kind === 'event' ? '' : `<button class="tgl" role="switch" aria-checked="${off}" data-act="zSkip" data-x="${k}" title="${t('In the videos, do not spend the reading on this place')}"><i></i>${t('Skip')}</button>`) +
    '</div></div></article>';
}

page('zones', {
  name: 'Zones',
  title: () => `<h1>${t('Zones')}</h1><p class="sub">${t('What already has AI and what the videos showed, in each place')}</p>`,
  actions: () => `<button class="btn ghost tools-only" data-act="zIndex" title="${t('Where each enemy was filmed, as a file for the repository')}">${ic('txt')}<span class="lg">${t('Video index')}</span></button><div class="lgd"><span><i class="ok"></i>${t('reviewed')}</span><span><i class="lot"></i>${t('batch or of the old game')}</span><span><i class="n0"></i>${t('no AI')}</span></div>`,
  html() {
    if (!VD.data || !VD.units) return `<div class="page"><div class="empty">${ic('load', 'spin')}<p>${t('Reading the list…')}</p></div></div>`;
    if (!VD.units.length) return `<div class="page"><div class="empty soonpage">${ic('map')}<p>${esc(VD.unitProblem ? t(VD.unitProblem) : t('There is no unit here yet.'))}</p></div></div>`;
    const section = (title, sub, kind) => {
      const list = VD.data.places.filter(p => p.kind === kind);
      return list.length ? `<section><h2>${title}</h2><p class="muted">${sub}</p><div class="zgrid">${list.map(p => zoneCard(p.key)).join('')}</div></section>` : '';
    };
    return `<div class="page zones" data-keep="zn">${section(t('Open world'), t('The zones, from the easiest to the hardest.'), 'zone')}${section(t('Dungeons'), t('The name is what the game writes in the corner of the screen.'), 'dungeon')}${section(t('Event bosses'), t('They show up in the open world, in any zone of their level.'), 'event')}</div>`;
  },
  after() { loadVideos(); loadUnits(); },
  refresh() { render(true); },
});

const unitsOf = (k, ai, id) => { Object.assign(UF, { q: '', ai, pl: k, k: 'enemy', seen: false }); go(id ? 'units/' + id : 'units'); };
ACT.zUnits = k => unitsOf(k, 'all');
ACT.zNoAi = k => unitsOf(k, 'none');
ACT.zUnit = (id, el) => unitsOf(el.dataset.p, 'all', id);
ACT.zVideos = k => { Object.assign(VF, { q: '', st: 'all', ch: '', pl: k, len: '', noai: false, cur: null }); go('videos'); };

ACT.zSkip = async k => {
  const skip = !skipZones().includes(k), name = esc(place(k).name);
  await saveVideoConfig({ skipPlaces: skip ? [...skipZones(), k] : skipZones().filter(p => p !== k) });
  await loadVideos(true);
  if (skip) return toast(t('{0}: the reading leaves its fights out', name), () => ACT.zSkip(k));
  const left = VD.data.videos.filter(v => v.st !== 'fora' && aiRead(v)?.left && v.reading.places.includes(k));
  if (!left.length) return toast(t('{0} is read again', name));
  toast(`${t('{0} is read again', name)}. ${tn(left.length, '{0} video has stretches left to read', '{0} videos have stretches left to read')}`, () => enqueue(left.map(v => v.id)), t('Put in the queue'));
};

/* docs\video-index.md: what it would say and what changes, before writing it */
const INDEXFILE = 'docs\\video-index.md';
const indexFile = () => openPlace({ what: 'file', path: INDEXFILE });

ACT.zIndex = async () => {
  let r;
  try { r = await Host.call('indexPreview'); } catch (e) { return toast(esc(e.message)); }
  const c = r.changes, changes = [
    c.newEnemies && tn(c.newEnemies, '{0} new enemy', '{0} new enemies'),
    c.goneEnemies && tn(c.goneEnemies, '{0} enemy gone', '{0} enemies gone'),
    c.newVideos && tn(c.newVideos, '{0} new video', '{0} new videos'),
    c.goneVideos && tn(c.goneVideos, '{0} video gone', '{0} videos gone'),
  ].filter(Boolean).join(', ');
  const count = `${tn(r.enemies, '{0} enemy', '{0} enemies')}, ${tn(r.videos, '{0} video', '{0} videos')}, ${tn(r.moments, '{0} moment', '{0} moments')}`;
  modal(t('Video index'), `<div class="mb idx"><p>${t('{0} lists where each enemy was filmed: only moments named on screen, or confirmed by you. It goes to the repository; no picture does.', `<span class="mono">${INDEXFILE}</span>`)}</p>` +
    (r.enemies
      ? `<p class="num"><b>${count}</b></p><p class="muted">${!r.exists ? t('The file is not there yet.') : r.same ? t('The file already says all this.') : t('Against the file: {0}.', changes || t('only times or titles'))}</p>`
      : `<p class="note">${ic('info', 's')}<span>${t('Nothing to list yet: no video read so far names an enemy on screen, and none was confirmed.')}</span></p>`) +
    (r.noLink ? `<p class="muted">${tn(r.noLink, '{0} video read from a file of yours is left out: it has no YouTube link.', '{0} videos read from files of yours are left out: they have no YouTube link.')}</p>` : '') +
    `</div><footer>${r.exists ? `<button class="btn ghost" data-act="zIndexShow">${ic('folder')}${t('Show the file')}</button>` : ''}<span class="grow"></span><button class="btn" data-close>${t('Close')}</button>` +
    (r.enemies && !r.same ? `<button class="btn pri" data-close data-act="zIndexWrite">${ic('ok')}${r.exists ? t('Update the file') : t('Write the file')}</button>` : '') +
    '</footer>', 560);
};
ACT.zIndexShow = () => indexFile();
ACT.zIndexWrite = async () => {
  try { await Host.call('indexWrite'); } catch (e) { return toast(esc(e.message)); }
  toast(t('Written: {0}. It goes with your next push.', INDEXFILE), indexFile, t('Show the file'));
};
