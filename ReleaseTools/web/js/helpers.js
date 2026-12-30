/* helpers and icons, from the prototype (core.js) */
/* The same pages make the maintainer's Release Tools and the Steambirds Video Analyser of the release (its index.html says so). */
const ANALYSER = document.documentElement.dataset.edition === 'analyser';
const APP = ANALYSER ? 'Video Analyser' : 'Release Tools';
const HOME = ANALYSER ? 'videos' : 'home';
const $=(s,r=document)=>r.querySelector(s),$$=(s,r=document)=>[...r.querySelectorAll(s)];
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
let LOCALE='pt-BR';   /* numbers and dates, set from the language at start */
const nf=(n,d=0)=>Number(n).toLocaleString(LOCALE,{minimumFractionDigits:d,maximumFractionDigits:d});
const pl=(n,a,b)=>`${nf(n)} ${n===1?a:b}`;
const dur=s=>{s=Math.max(0,Math.round(s));const h=s/3600|0,m=(s%3600)/60|0,x=String(s%60).padStart(2,'0');return h?`${h}:${String(m).padStart(2,'0')}:${x}`:`${m}:${x}`};
const hm=s=>{s=Math.round(s);if(s<60)return s+' s';const h=s/3600|0,m=Math.floor((s%3600)/60),x=s%60;return h?`${h} h${m?' '+m+' min':''}`:`${m} min${x&&m<10?' '+x+' s':''}`};
const fold=s=>String(s).toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'');

const IC={
home:'M3 9.2 10 3.5l7 5.7V16a1 1 0 0 1-1 1h-3.6v-4.6H7.6V17H4a1 1 0 0 1-1-1z',term:'M3 4.5h14v11H3zM6 8l2.4 2L6 12M10.5 12.5h3.6',
diff:'M6.5 3v9.5M6.5 12.5a2 2 0 1 0 0 4 2 2 0 0 0 0-4zM13.5 17V7.5M13.5 7.5a2 2 0 1 0 0-4 2 2 0 0 0 0 4z',slid:'M4 6h7M15 6h1M4 14h1M9 14h7M13 4v4M7 12v4',
up:'M10 13V3.6M6.4 7 10 3.4 13.6 7M3.5 12v3.4a1 1 0 0 0 1 1h11a1 1 0 0 0 1-1V12',film:'M3 4.5h14v11H3zM8.4 7.6v4.8l4-2.4z',
unit:'M10 2.8 12 8l5 2.6v1.6L12 11l-.6 4 1.8 1.3v.9L10 16.4l-3.2.8v-.9L8.6 15 8 11l-5 1.2v-1.6L8 8z',map:'M3 5.4 7.6 3.6l4.8 1.8L17 3.6v11l-4.6 1.8-4.8-1.8L3 16.4zM7.6 3.6v11M12.4 5.4v11',
queue:'M3.5 5h13M3.5 10h8M3.5 15h8M14.5 9.5v6l3-3z',gear:'M10 7.4a2.6 2.6 0 1 0 0 5.2 2.6 2.6 0 0 0 0-5.2zM10 2.6v2M10 15.4v2M2.6 10h2M15.4 10h2M4.8 4.8l1.4 1.4M13.8 13.8l1.4 1.4M15.2 4.8l-1.4 1.4M6.2 13.8l-1.4 1.4',
moon:'M16.4 11.8A6.8 6.8 0 0 1 8.2 3.6a6.8 6.8 0 1 0 8.2 8.2z',sun:'M10 6.6a3.4 3.4 0 1 0 0 6.8 3.4 3.4 0 0 0 0-6.8zM10 2v1.6M10 16.4V18M2 10h1.6M16.4 10H18M4.3 4.3l1.2 1.2M14.5 14.5l1.2 1.2M15.7 4.3l-1.2 1.2M5.5 14.5l-1.2 1.2',
find:'M9 3.6a5.4 5.4 0 1 0 0 10.8A5.4 5.4 0 0 0 9 3.6zM13 13l3.6 3.6',play:'!M6.5 4.2v11.6L16 10z',pause:'!M5.5 4.5h3v11h-3zM11.5 4.5h3v11h-3z',
dl:'M10 3.4V13M6.4 9.4 10 13l3.6-3.6M3.5 12v3.4a1 1 0 0 0 1 1h11a1 1 0 0 0 1-1V12',prev:'M12.4 4.6 7 10l5.4 5.4',next:'M7.6 4.6 13 10l-5.4 5.4',down:'M4.6 7.6 10 13l5.4-5.4',prevd:'M14.5 5 9.5 10l5 5M5.5 5v10',nextd:'M5.5 5l5 5-5 5M14.5 5v10',
ok:'M4 10.6 8.2 14.6 16 6',x:'M5 5l10 10M15 5 5 15',swap:'M4 7h11M12 4l3 3-3 3M16 13H5M8 10l-3 3 3 3',plus:'M10 4v12M4 10h12',minus:'M4 10h12',
eye:'M2.4 10S5 4.9 10 4.9 17.6 10 17.6 10 15 15.1 10 15.1 2.4 10 2.4 10zM10 7.8a2.2 2.2 0 1 0 0 4.4 2.2 2.2 0 0 0 0-4.4z',txt:'M4.5 5.5V4h11v1.5M10 4v12M7.8 16h4.4',
ext:'M8 4.5H4.5v11h11V12M11.5 4H16v4.5M16 4 9.5 10.5',copy:'M7 7h9v9H7zM13 7V4H4v9h3',skip:'M3.5 5l5 5-5 5M10.5 5l5 5-5 5',clock:'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM10 6v4.2l2.8 1.8',
warn:'M10 3.4 17.6 16.4H2.4zM10 8v4M10 14.2v.1',info:'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM10 9v4.6M10 6.4v.1',ask:'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM8 8.2a2 2 0 1 1 2.9 1.8c-.6.3-.9.7-.9 1.4M10 13.8v.1',
filter:'M3.5 5h13l-5 6v4.5l-3 1.4V11z',grid:'M4 4h5v5H4zM11 4h5v5h-5zM4 11h5v5H4zM11 11h5v5h-5z',rows:'M4 5.5h12M4 10h12M4 14.5h12',key:'M12.6 3.6a3.9 3.9 0 1 0 0 7.8 3.9 3.9 0 0 0 0-7.8zM9.6 10.2 4 15.8M5.6 14.2l1.7 1.7M8 11.8l1.4 1.4',
del:'M4.5 6h11M8 6V4h4v2M6 6l.7 10.4h6.6L14 6',re:'M15.8 8A6 6 0 1 0 16 11.6M16 4.2V8h-3.8',box:'M10 3l6.4 3.4v7.2L10 17l-6.4-3.4V6.4zM3.6 6.4 10 9.8l6.4-3.4M10 9.8V17',hand:'M6 10V5.4a1.2 1.2 0 0 1 2.4 0V9M8.4 9V4a1.2 1.2 0 0 1 2.4 0v5M10.8 9V4.8a1.2 1.2 0 0 1 2.4 0V11M13.2 9.6a1.2 1.2 0 0 1 2.4 0V12c0 3-1.8 5-4.8 5-2.6 0-3.8-1.2-5-3.4L4 10.8a1.2 1.2 0 0 1 2-1.2l1 1.4',
br:'M6 3.5v13M6 12c5 0 8-1.4 8-5.2M14 6.8a1.8 1.8 0 1 0 0-3.6 1.8 1.8 0 0 0 0 3.6z',stop:'!M5.5 5.5h9v9h-9z',folder:'M3 5h5l1.6 2H17v9H3z',more:'!M4 8.6a1.4 1.4 0 1 1 0 2.8 1.4 1.4 0 0 1 0-2.8zM10 8.6a1.4 1.4 0 1 1 0 2.8 1.4 1.4 0 0 1 0-2.8zM16 8.6a1.4 1.4 0 1 1 0 2.8 1.4 1.4 0 0 1 0-2.8z',
undo:'M7.5 5 4 8.5 7.5 12M4.4 8.5H12a4 4 0 0 1 0 8H9',zoom:'M9 3.6a5.4 5.4 0 1 0 0 10.8A5.4 5.4 0 0 0 9 3.6zM13 13l3.6 3.6M9 6.8v4.4M6.8 9h4.4',bolt:'M11.4 2.8 4.8 11.4h4.6l-.8 5.8 6.6-8.6h-4.6z',spark:'M10 3v4M10 13v4M3 10h4M13 10h4M5.4 5.4l2 2M12.6 12.6l2 2M14.6 5.4l-2 2M7.4 12.6l-2 2',
menu:'M3.5 5.5h13M3.5 10h13M3.5 14.5h13',load:'M10 3a7 7 0 1 1-6.6 4.6',git:'M6 6.2a1.8 1.8 0 1 0 0-3.6 1.8 1.8 0 0 0 0 3.6zM6 17.4a1.8 1.8 0 1 0 0-3.6 1.8 1.8 0 0 0 0 3.6zM14 9.2a1.8 1.8 0 1 0 0-3.6 1.8 1.8 0 0 0 0 3.6zM6 6.2v7.6M14 9.2c0 3-3 3.4-6 4.4',
flag:'M5 17V3.6M5 4.2h9.5l-2 3.4 2 3.4H5',cut:'M5.5 6.5a1.8 1.8 0 1 0 0-3.6 1.8 1.8 0 0 0 0 3.6zM5.5 17.1a1.8 1.8 0 1 0 0-3.6 1.8 1.8 0 0 0 0 3.6zM6.8 5.9 16 14M6.8 14.1 16 6',o0:'M10 4.2a5.8 5.8 0 1 0 0 11.6 5.8 5.8 0 0 0 0-11.6z',o1:'M10 4.2a5.8 5.8 0 1 0 0 11.6 5.8 5.8 0 0 0 0-11.6zM10 4.2v11.6',scr:'M3 5h14v8.6H3zM7.5 16.6h5M10 13.6v3',
target:'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM10 6.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7zM10 9.2v1.6'};
const ic=(n,c='')=>{const p=IC[n]||IC.info,f=p[0]==='!';return `<svg class="ic ${f?'f':''} ${c}" viewBox="0 0 20 20" aria-hidden="true"><path d="${f?p.slice(1):p}"/></svg>`};
