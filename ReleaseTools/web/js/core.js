/* texts and messages with the program */

/* The code is in English, the window in the language of lang\*.json (sent by the program at start). */
let LANG = {};
const UNTRANSLATED = new Set();
function t(s, ...a) {
  if (s === null || s === undefined) return '';
  let r = LANG[s];
  if (!r) {
    r = s;
    if (s && Object.keys(LANG).length && !UNTRANSLATED.has(s)) { UNTRANSLATED.add(s); console.warn('no translation: ' + s); }
  }
  return a.reduce((x, v, i) => x.split('{' + i + '}').join(v), r);
}
// French takes the singular below 2 ("0 vidéo").
const tn = (n, one, many) => t((LOCALE === 'fr-FR' ? n < 2 : n === 1) ? one : many, nf(n));
const tx = (s, ...a) => esc(t(s, ...a));   // for HTML: the scripts' texts hold names such as <version>

/* call(cmd) answers once; on(name) hears what the program says by itself */
const Host = (() => {
  let seq = 0;
  const waiting = new Map(), listeners = {};
  window.chrome.webview.addEventListener('message', e => {
    const m = e.data;
    if (m.type === 'reply') {
      const w = waiting.get(m.id);
      waiting.delete(m.id);
      if (w) m.ok ? w.resolve(m.data) : w.reject(new Error(m.error));
    } else if (m.type === 'event') (listeners[m.name] || []).forEach(f => f(m.data));
  });
  return {
    call: (cmd, args) => new Promise((resolve, reject) => {
      const id = ++seq;
      waiting.set(id, { resolve, reject });
      window.chrome.webview.postMessage({ id, cmd, args: args || {} });
    }),
    on: (name, f) => { (listeners[name] ||= []).push(f); },
  };
})();

/* what the program told: scripts, runs, settings, the project */
const S = { theme: 'dark', language: 'pt-BR', powershell: 'windows', scripts: [], runs: {}, answers: {}, switches: {}, lastScript: null, paths: {}, version: '', setup: null, about: {}, project: null };
const save = what => Host.call('set', what).catch(e => toast(esc(e.message)));

/* dates the way a person says them */
const clockOf = d => d.toLocaleTimeString(LOCALE, { hour: '2-digit', minute: '2-digit' });
function when(value) {
  if (!value) return '';
  const d = new Date(value), now = new Date(), day = x => new Date(x.getFullYear(), x.getMonth(), x.getDate()).getTime();
  const days = Math.round((day(now) - day(d)) / 86400000);
  if (days === 0) return t('today, {0}', clockOf(d));
  if (days === 1) return t('yesterday, {0}', clockOf(d));
  return d.toLocaleDateString(LOCALE, { day: '2-digit', month: '2-digit' });
}
