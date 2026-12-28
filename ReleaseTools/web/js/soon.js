/* screens of later phases: in the menu, greyed out, saying when they arrive */
const COMING = {
  differences: ['Differences', 'diff', 'Compares the project, your testing copy and the last release, file by file and AI by AI, and brings or sends each one, with a backup.'],
  defaults: ['Defaults', 'slid', 'What each setting is worth on a new install, after an update and in your test, and named setups.'],
  publish: ['Publish', 'up', 'The nine steps of a release checked one by one, with the install and update proofs.'],
  videos: ['Videos', 'film', 'Reads gameplay videos with Gemini and lets you correct what it saw.'],
  units: ['Units', 'unit', 'Each unit with the moments the videos show it.'],
  zones: ['Zones', 'map', 'What each zone has, from the videos, with an outline of its map.'],
  queue: ['Queue', 'queue', 'The videos waiting to be read and the day\'s quota.'],
};
for (const [name, [title, icon, text]] of Object.entries(COMING))
  page(name, {
    name: title,
    title: () => `<h1>${t(title)}</h1><p class="sub">${t('Arrives in phase {0}', SOON[name])}</p>`,
    html: () => `<div class="page"><div class="empty soonpage">${ic(icon)}<h2>${t(title)}</h2><p>${t(text)}</p><span class="tag">${t('Arrives in phase {0}', SOON[name])}</span></div></div>`,
  });
