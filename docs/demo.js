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
  const dt=Math.min(64,now-time);time=now;
  const tick=(now-origin)%9000;
  if(playing){
    target=1+1.75*(smooth((tick-1250)/1200)-smooth((tick-6100)/1200));
    x=.408+.389*(smooth((tick-3760)/910)-smooth((tick-6740)/1280));
    y=.502-.043*(smooth((tick-3760)/910)-smooth((tick-6740)/1280));
  }
  let ease=reduced.matches&&!playing?1:1-Math.exp(-dt/87);
  zoom+=(target-zoom)*ease;px+=(x-px)*ease;py+=(y-py)*ease;
  if(Math.abs(zoom-target)<.0006) zoom=target;
  // Translate in the coordinate system of the 3× desktop artwork.
  scene.style.transform='translate('+100*px*(1-zoom)/3+'%,'+100*py*(1-zoom)/3+'%) scale('+zoom/3+')';
  mouse.classList.toggle('found',zoom>1.9 && px>.64 && px<.83 && py>.34 && py<.64);
  arrow.style.left=(px+(playing && px<.62 ? .083*smooth((.62-px)/.2):0))*100+'%';arrow.style.top=py*100+'%';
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
label();request();
