/* start: ask the program what it knows, then draw */
(async () => {
  const init = await Host.call('init');
  LANG = init.strings;
  Object.assign(S, {
    theme: init.settings.theme, powershell: init.settings.powershell,
    answers: init.settings.answers, switches: init.settings.switches, lastScript: init.settings.lastScript,
    scripts: init.scripts, runs: init.runs, paths: init.paths, version: init.version, about: init.about,
  });
  R = parse();
  applyTheme();
  render();
  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => { if (S.theme === 'system') { applyTheme(); render(true); } });
  refreshProject(true);
  // Coming back to the window: what changed outside it (a commit, a build in a terminal) shows up.
  window.addEventListener('focus', () => refreshProject());
})().catch(e => { document.body.textContent = e.message; });
