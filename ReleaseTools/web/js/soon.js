/* screens of later phases: in the menu, greyed out, saying when they arrive */
const COMING = {
  zones: ['Zones', 'map', 'What each zone has, from the videos, with an outline of its map.'],
};
for (const [name, [title, icon, text]] of Object.entries(COMING))
  page(name, {
    name: title,
    title: () => `<h1>${t(title)}</h1><p class="sub">${t('Arrives in phase {0}', SOON[name])}</p>`,
    html: () => `<div class="page"><div class="empty soonpage">${ic(icon)}<h2>${t(title)}</h2><p>${t(text)}</p><span class="tag">${t('Arrives in phase {0}', SOON[name])}</span></div></div>`,
  });
