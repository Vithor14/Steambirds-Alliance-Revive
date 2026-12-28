/* the bottom bar: the console and what waits to be sent */
function statusBar() {
  const r = CON.run, p = S.project, live = r && !r.ended;
  let text = t('Console idle');
  if (live) text = `<span class="trunc">${esc(t(r.title))}${r.state === 'asking' ? '' : ': ' + esc(r.step || t('running'))}</span><i class="bar ${r.expected ? '' : 'wait'}"><b style="width:${progress(r)}%"></b></i>`;
  else if (r) text = `<span class="trunc">${esc(t(r.title))}: ${stateText(r.state)}</span>`;
  const tag = live && r.state === 'asking' ? `<span class="tag hot">${t('waiting for you')}</span>` : live && r.state === 'window' ? `<span class="tag hot">${t('window open')}</span>` : '';
  $('.status').innerHTML = `<button data-act="console" title="${t('Open the console (Ctrl+\')')}">${ic('term', 's')}${text}${tag}</button><span class="grow"></span>` +
    (p && p.ahead !== null && p.ahead !== undefined ? `<button class="opt" data-go="scripts/push" title="${esc(t('You send them with "Send to GitHub"'))}">${ic('git', 's')}${esc(p.branch || '')}, <span class="num">${tn(p.ahead, '{0} commit to send', '{0} commits to send')}</span></button>` : '');
}
