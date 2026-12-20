'use strict';
const $ = id => document.getElementById(id);
const desk=$('screen'), scene=desk.querySelector('.scene'), arrow=$('arrow');
const mouse=document.querySelector('.friend'), zip=document.querySelector('.logo img');
const reduced=matchMedia('(prefers-reduced-motion: reduce)');
let playing=!reduced.matches, held=false, target=1, zoom=1, x=.47, y=.53, px=x,py=y, origin=performance.now(), time=origin;
let frame=0, previous='';
const clamp=(n,min,max)=>Math.min(max,Math.max(min,n));
function label(){
  $('auto').textContent=playing?'Ⅱ':'▶';
  $('auto').setAttribute('aria-label',playing?'Pause demo':'Play demo');
  $('pin').textContent=held?'Release':'Hold';
  $('pin').setAttribute('aria-pressed',String(held));
  $('minus').disabled=target<=1.001;
  $('plus').disabled=target>=3.999;
  desk.style.cursor=!playing&&target>1.05?'zoom-out':'zoom-in';
}
function request(){if(!frame)frame=requestAnimationFrame(paint)}
function point(e){
  if(held)return;
  const rect=desk.getBoundingClientRect();
  x=clamp((e.clientX-rect.left)/rect.width,.03,.95);
  y=clamp((e.clientY-rect.top)/rect.height,.04,.92);
}
function set(level){
  playing=false;held=false;target=clamp(level,1,4);
  label();request();
}
function pin(){
  if(!held && zoom<1.005)return;
  if(held){held=false}
  else {playing=false; held=true; target=zoom; x=px; y=py}
  label();request();
}
function play(){
  playing=!playing;held=false;
  if(playing)origin=performance.now();else{target=zoom;x=px;y=py}
  label();request();
}
function reset(){x=.47;y=.53;set(1)}
function smooth(t){t=clamp(t,0,1);return t*t*(3-2*t)}
function paint(now){
  frame=0;
  if (sheet.open) return;
  const dt=Math.min(64,now-time);time=now;
  const tick=(now-origin)%9000;
  if(playing){
    target=1+1.75*(smooth((tick-1250)/1200)-smooth((tick-6100)/1200));
    x=.373+.423*(smooth((tick-3760)/910)-smooth((tick-6740)/1280));
    y=.504-.023*(smooth((tick-3760)/910)-smooth((tick-6740)/1280));
  }
  let ease=reduced.matches&&!playing?1:1-Math.exp(-dt/87);
  zoom+=(target-zoom)*ease;px+=(x-px)*ease;py+=(y-py)*ease;
  if(Math.abs(zoom-target)<.0006) zoom=target;
  // Translate in the coordinate system of the 3× desktop artwork.
  scene.style.transform='translate('+100*px*(1-zoom)/3+'%,'+100*py*(1-zoom)/3+'%) scale('+zoom/3+')';
  mouse.classList.toggle('found',zoom>1.9 && px>.64 && px<.83 && py>.34 && py<.64);
  // Point just beyond the lettering during the guided part of the demo.
  const noteOffset = playing ? smooth((.62-px)/.24)*(.113+.258*smooth((zoom-1)/1.7)) : 0;
  arrow.style.left=(px+noteOffset)*100+'%';
  arrow.style.top=py*100+'%';
  ctrl.classList.toggle('pressed',playing && Math.abs(zoom-target)>.012);
  let text=Math.round(100*zoom)+'%';
  if(text!==previous){$('percent').textContent=text;previous=text}
  if(!reduced.matches) {
    const lift=(zoom-1)*4;
    mouse.style.transform='translateY('+(-lift+(playing?2*Math.sin(tick/365):0))+'px) rotate('+(-9+(px-.5)*36)+'deg) scale('+(1+lift/130)+')';
    zip.style.transform='translate('+(lift*.92)+'px,'+(-lift*.8)+'px) rotate('+(-8-lift*1.7)+'deg)';
  }else{mouse.style.transform='';zip.style.transform=''}
  $('minus').disabled=target<=1.001;
  $('plus').disabled=target>=3.999;
  desk.style.cursor=!playing&&target>1.05?'zoom-out':'zoom-in';
  $('pin').disabled=!held && zoom<1.005;
  if(playing||Math.abs(zoom-target)+Math.abs(px-x)+Math.abs(py-y)>.0003)request();
}
desk.addEventListener('pointermove',e=>{if(!playing&&!held&&zoom>1){point(e);request()}});
desk.addEventListener('click',e=>{const old=zoom;held=false;point(e);set(playing?2.5:old>1.05?1:2.5)});
desk.addEventListener('wheel',e=>{
  if(e.ctrlKey||e.metaKey||e.altKey||!e.deltaY)return;
  const dy=e.deltaMode?e.deltaY*30:e.deltaY;
  if((target<=1&&dy>0)||(target>=4&&dy<0))return;
  e.preventDefault();held=false;point(e);set(target*Math.exp(-clamp(dy,-160,160)*.003));
},{passive:false});
desk.addEventListener('keydown',e=>{
 switch(e.key.toLowerCase()){
   case ' ':case 'enter':play();break;
   case '+':case '=':set(target+.25);break;
   case '-':set(target-.25);break;
   case '0':case 'escape':reset();break;
   case 'h':pin();break;
   default:return;
 }
 e.preventDefault()
});
$('minus').onclick=()=>set(target-.25);
$('plus').onclick=()=>set(target+.25);
$('auto').onclick=play;
$('pin').onclick=pin;
$('reset').onclick=reset;
reduced.addEventListener('change',()=>{if(reduced.matches)reset()});

// Keep the demo exactly where the visitor left it while the guide is open.
const sheet=$('shortcuts'), trigger=$('show-keys'), ctrl=$('ctrl');
let pausedAt=0, transition;
function fold(opening){
  if (reduced.matches || !sheet.animate) return null;
  const origin=trigger.getBoundingClientRect();
  const rect=sheet.getBoundingClientRect();
  const dx=(origin.left+origin.width/2)-(rect.left+rect.width/2);
  const dy=(origin.top+origin.height/2)-(rect.top+rect.height/2);
  const folded={opacity:0,transform:'translate('+dx+'px,'+dy+'px) rotate(-7deg) scale(.12)'};
  const flat={opacity:1,transform:'none'};
  return opening
    ? sheet.animate([folded,{opacity:1,transform:'rotate(1.2deg) scale(1.015)',offset:.78},flat],
        {duration:370,easing:'cubic-bezier(.24,.78,.29,1)'})
    : sheet.animate([flat,folded],{duration:190,easing:'cubic-bezier(.5,0,.88,.32)'});
}
function showKeys(){
  if(sheet.open)return;
  pausedAt=performance.now();
  sheet.classList.remove('closing');
  sheet.showModal();
  sheet.scrollTop=0;
  trigger.setAttribute('aria-expanded','true');
  transition=fold(true);
}
function hideKeys(){
  if(!sheet.open || sheet.classList.contains('closing'))return;
  if(transition)transition.cancel();
  sheet.classList.add('closing');
  const finish=()=>{
    sheet.close();
    trigger.setAttribute('aria-expanded','false');
    trigger.focus({preventScroll:true});
    if(location.hash==='#shortcuts' && location.protocol!=='file:'){
      history.replaceState(null,'',location.pathname+location.search);
    }
    time=performance.now();
    origin+=time-pausedAt;
    request();
  };
  transition=fold(false);
  if(transition)transition.finished.then(finish,finish);
  else finish();
}
trigger.onclick=showKeys;
$('close-keys').onclick=hideKeys;
sheet.addEventListener('cancel',e=>{e.preventDefault();hideKeys()});
sheet.addEventListener('click',e=>{if(e.target===sheet)hideKeys()});
document.addEventListener('keydown',e=>{
  if(e.key==='?' && !e.metaKey && !e.ctrlKey && !e.altKey && !e.repeat){
    e.preventDefault();
    if(sheet.open)hideKeys();else showKeys();
  }
});
// Bookmarks from the original two-section page still open the guide.
function followHash(){if(location.hash==='#shortcuts')showKeys();else if(sheet.open)hideKeys()}
window.addEventListener('hashchange',followHash);
label();request();followHash();

// Keep the link and image request out of the page until the scheduled launch.
function scheduleHuntBadge(){
  const badge=$('hunt-badge');
  if(!badge)return;
  const launch=Date.parse(badge.dataset.launch);
  if(!Number.isFinite(launch))return;
  let timer;
  function check(){
    clearTimeout(timer);
    const remaining=launch-Date.now();
    if(remaining>0){
      timer=setTimeout(check,Math.min(remaining,2147483647));
      return;
    }
    document.removeEventListener('visibilitychange',check);
    window.removeEventListener('pageshow',check);
    badge.replaceWith(badge.content);
  }
  document.addEventListener('visibilitychange',check);
  window.addEventListener('pageshow',check);
  check();
}
scheduleHuntBadge();

// Keep the release and repository links usable if GitHub is unavailable.
function githubCounts(){
  const repo='https://api.github.com/repos/haider0072/Speck';
  const interval=5*60*1000;
  const short=new Intl.NumberFormat('en',{notation:'compact',maximumSignificantDigits:3});
  const valid=n=>Number.isSafeInteger(n) && n>=0;

  async function read(path){
    const response=await fetch(repo+path,{signal:AbortSignal.timeout(8000),credentials:'omit'});
    if(!response.ok)throw new Error('GitHub unavailable');
    return response.json();
  }
  async function downloads(){
    let total=0;
    for(let page=1;;page++){
      const releases=await read('/releases?per_page=100&page='+page);
      if(!Array.isArray(releases))throw new Error('Invalid release data');
      for(const release of releases){
        if(release.draft)continue;
        for(const asset of release.assets){
          if(!/\.exe$/i.test(asset.name))continue;
          if(!valid(asset.download_count))throw new Error('Invalid download count');
          total+=asset.download_count;
        }
      }
      if(releases.length<100)return total;
    }
  }
  function show(id,n){
    const node=$(id),link=node.closest('a');
    const label=id==='stars'?'star':'download';
    const unit=label+(n===1?'':'s');
    const exact=n.toLocaleString('en')+' '+unit;
    node.textContent=n>=10000?short.format(n):n.toLocaleString('en');
    if(id==='downloads')$('download-label').textContent=' '+unit;
    link.title=id==='stars'?exact+' on GitHub':exact+' across all releases';
    link.setAttribute('aria-label',id==='stars'?'Star on GitHub, '+exact:link.title);
  }
  function watch(id,load){
    const key='speck:'+id;
    let next=0;
    async function refresh(){
      if(document.hidden || Date.now()<next)return;
      next=Date.now()+interval;
      try{
        const cached=JSON.parse(localStorage.getItem(key));
        if(valid(cached?.value)){
          show(id,cached.value);
          if(cached.until>Date.now() && cached.until<=next)return;
        }
      }catch{} // Storage can be disabled.
      try{
        const value=await load();
        if(!valid(value))return;
        show(id,value);
        localStorage.setItem(key,JSON.stringify({value,until:next}));
      }catch{} // Leave the last successful count in place.
    }
    refresh();
    document.addEventListener('visibilitychange',refresh);
    setInterval(refresh,interval);
  }
  watch('downloads',downloads);
  watch('stars',async()=>(await read('')).stargazers_count);
}
githubCounts();
