/* start: ask the program what it knows, then draw */
(async () => {
  const init = await Host.call('init');
  LANG = init.strings;
  LOCALE = { en: 'en-US', es: 'es-ES', fr: 'fr-FR', 'zh-CN': 'zh-CN' }[init.settings.language] || 'pt-BR';
  document.documentElement.lang = LOCALE;
  Object.assign(S, {
    language: init.settings.language,
    theme: init.settings.theme, powershell: init.settings.powershell,
    answers: init.settings.answers, switches: init.settings.switches, lastScript: init.settings.lastScript,
    scripts: init.scripts, runs: init.runs, paths: init.paths, version: init.version, setup: init.setup, about: init.about,
  });
  R = parse();
  applyTheme();
  render();
  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => { if (S.theme === 'system') { applyTheme(); render(true); } });
  loadVideos();
  loadUnits();
  if (ANALYSER) return;
  Host.call('receivedCount').then(n => { RC.count = n; side(); }).catch(e => console.warn(e.message));
  refreshProject(true);
  // Tags and GitHub's main are fetched once at the start: if they moved, what compares with the last release reads again.
  Host.call('tags').then(fetched => {
    if (!fetched.changed) return;
    refreshProject(true);
    DF.at = PF.at = PB.at = 0;
    if (R.page === 'differences' || R.page === 'home') loadDiff();
    if (R.page === 'defaults' || R.page === 'home') loadDefaults();
    if (PB.data) loadPublish();
  }).catch(e => console.warn(e.message));
  // Coming back to the window: what changed outside it (a commit, a build in a terminal) shows up.
  window.addEventListener('focus', () => refreshProject());
})().catch(e => { document.body.textContent = e.message; });
