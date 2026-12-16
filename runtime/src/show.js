import {voicePanel} from './voicePanel.js';
import {deskPanel} from './deskPanel.js';
import {openRig} from './engine.js';
import {surface} from './render.js';
import {animator} from './pose.js';
const $=id=>document.getElementById(id),controls=$('controls');
let state={actor:"Avatar",sheet:-1,mic:0,voice:0,m:0,d:0,auto:0,edge:1,hud:1,pad:0,stages:0},connected=false,ready=false,render=null,offset=0,lastSeen=0,quit=false;
let actors=new Map([['Avatar','角色']]),desired='',current='',active=null,sequence=0;
const loaded=new Map(),audioUI=controls?voicePanel(send):null;
const deskUI=controls?deskPanel(send):null;
let modeNames=['键鼠','Xbox','PlayStation','读书'];
const bgChoice=document.querySelectorAll('[data-bg]'),buttons=document.querySelectorAll('[data-cmd]');
function banner(msg){
 if(!controls)return;
 $('message').hidden=!msg;$('message').textContent=msg||'';
}
function update(){
 let s=state;
 const output=$('avatar'),still=s.sheet>=0,portrait=$('portrait');
 output.hidden=still;
 portrait.hidden=!still||!connected||!ready||current!==s.actor;
 output.style.visibility=ready&&connected&&!still?'visible':'hidden';
 output.classList.toggle('outline',s.edge===1);
 const label=actors.get(s.actor)||s.actor||'角色';
 portrait.alt=still?label+(s.sheet===1?' · 手柄静态图':' · 键鼠静态图'):'';
 output.setAttribute('aria-label',label+'动态模型');
 if(!controls){document.title=label+' · 透明直播源';return}
 $('backdrop').setAttribute('aria-label',label+'实时预览');
 $('actor').disabled=!connected;
 $('oldStage').hidden=!connected||!(s.legacy>0);
 $('playPanel').hidden=$('voicePanel').hidden=still;
 $('stillPanel').hidden=!still;
 audioUI.update(s,connected);
 deskUI.update(s,connected);
 if(actors.has(s.actor))$('actor').value=s.actor;
 $('led').classList.toggle('on',connected);
 $('connected').textContent=connected?(s.stages>0?'直播源已连接':'本机已连接'):(quit?'助手已退出':'等待助手');
 $('quit').disabled=!connected;
 $('state').textContent=!connected?'已断开':!ready?'加载中':still?label+' · 静态图':(s.d===3?'读书休息':modeNames[s.d]+' · '+['待机','游戏联动','动作演示'][s.m])+(s.mic===1?' · 开麦':s.mic===2?' · 静音':s.mic===3?' · 试口型':'');
 if(still){
  $('state').dataset.m='0';
  for(let k=0;k<2;k++){
    const b=$('thumb'+k).closest('button'),url='/stills/'+s.actor+'/'+k+'.png';
    if($('thumb'+k).getAttribute('src')!==url)$('thumb'+k).src=url;
    b.setAttribute('aria-pressed',String(s.sheet===k));
    b.disabled=!connected;
  }
  $('savePicture').href='/stills/'+s.actor+'/'+s.sheet+'.png';
  $('savePicture').download=label+(s.sheet?'·手柄':'·键鼠')+'.png';
  return;
 }
 $('state').dataset.m=s.m;
 $('pad').textContent=s.pad?'手柄已连接':'未连接手柄';
 for(const b of buttons){
   b.setAttribute('aria-pressed',+b.dataset.mode===s.d?'true':'false');b.disabled=!connected;
 }
 for(const id of ['edge','hud','auto']){
   $(id).checked=s[id]===1;$(id).disabled=!connected||((id==='auto'||id==='hud')&&s.d===3);
 }
 $('try').textContent=s.m===2?'停止演示':'动作演示';
 $('go').textContent=s.m===1?(s.mic>0?'暂停全部联动':'暂停游戏联动'):s.d===3?'回到键鼠':'开始游戏联动';
 $('go').disabled=$('try').disabled=!connected||!ready;
 $('try').disabled=$('try').disabled||s.d===3||s.mic>0;
 $('quit').disabled=!connected;
 $('hint').textContent=!connected?'双击「GameDesk.exe」重新连接。':s.d===3?'读书休息中，游戏输入已暂停。':s.m===2?'当前使用模拟动作，直播画面也会同步演示。':s.m===0?(s.mic>0?'口型可独立使用。点击「开始游戏联动」可同时响应键鼠或手柄。':'选择设备后开始游戏联动，或单独打开下方的麦克风口型。'):s.d!==0&&!s.pad?'手柄尚未连接。可尝试 PC / XInput 模式。':s.d===0?'联动 WASD、QERF、1–4、空格、Shift、Ctrl 和鼠标。输入私密内容前请暂停。':'双摇杆、扳机和按键正在联动。选择任一布局可固定显示。';
}
async function send(name){
 if(!connected)return;
 try{
  const r=await fetch('/set/'+name,{method:'POST',headers:{'X-Avatar-Control':'panel'}});
  if(!r.ok)throw Error('HTTP '+r.status);
  if(name==='quit'){quit=true;connected=false;update()}
 }catch{if(name!=='quit')banner('控制台连接中断，请重新打开助手。')}
}
function panel(){
 $('stageURL').textContent=$('stageURL').href;
 for(const b of document.querySelectorAll('[data-still]'))b.onclick=()=>send('still-'+b.dataset.still);
 $('actor').onchange=()=>send('profile-'+$('actor').value);
 for(const b of buttons)b.addEventListener('click',()=>send(b.dataset.cmd));
 for(const el of document.querySelectorAll('[data-on]'))el.addEventListener('change',()=>send(el.checked?el.dataset.on:el.dataset.off));
 $('go').onclick=()=>send(state.d===3?'keyboard':state.m===1?'pause':'live');
 $('try').onclick=()=>send(state.m===2?'pause':'demo');
 for(const b of bgChoice)b.onclick=()=>{
  $('backdrop').dataset.tone=b.dataset.bg;
  for(const o of bgChoice)o.setAttribute('aria-pressed',o===b?'true':'false');
 };
 const dlg=$('confirmQuit');
 $('quit').onclick=()=>{dlg.returnValue='cancel';dlg.showModal()};
 dlg.addEventListener('close',()=>{if(dlg.returnValue==='ok')send('quit')});
 $('obs').addEventListener('dragstart',event=>{
  if(!event.dataTransfer)return;
  event.dataTransfer.setData('text/uri-list',$('obs').href);
  event.dataTransfer.setData('text/plain',$('obs').href);
  event.dataTransfer.effectAllowed='copyLink';
 });
 let copyTimer;
 $('copy').onclick=async()=>{
  let success=false;
  try{await navigator.clipboard.writeText($('stageURL').href);success=true}catch{
    let range=document.createRange();range.selectNodeContents($('stageURL'));
    let sel=getSelection();sel.removeAllRanges();sel.addRange(range);
    try{success=document.execCommand('copy');if(success)sel.removeAllRanges()}catch{}
  }
  $('copy').lastElementChild.textContent=success?'已复制':'按 Ctrl + C';
  clearTimeout(copyTimer);copyTimer=setTimeout(()=>$('copy').lastElementChild.textContent='复制地址',2100);
 };
}
let previous='',lastDraw=0;
function startFeed(){
 let stream=new EventSource(controls?'/monitor':'/events?v=2');
 stream.onmessage=e=>{
   let s=JSON.parse(e.data);
   if(s.d===undefined)return;
   const now=performance.now();
   let signature=[s.actor,s.sheet,s.mic,s.gain,s.input,s.sources,s.d,s.m,s.edge,s.auto,s.hud,s.pad,s.stages,s.test,s.legacy,s.cal,s.registered,s.check,s.received].join('/');
   if(!connected||s.m!==state.m||Math.abs(s.ms-now-offset)>450)offset=s.ms-now;
   if(!connected)refreshActors();
   state=s;lastSeen=now;
   if(s.sheet>=0){
    const key=s.actor+'/'+s.sheet;
    if(desired!==key)showStill(s.actor,s.sheet,key);
   }else if(desired!==s.actor)switchActor(s.actor);
   if(audioUI&&s.sheet<0)audioUI.levels(s);
   if(!connected||previous!==signature){connected=true;previous=signature;quit=false;update();banner('')}
 };
 stream.onerror=()=>{connected=false;update()};
 setInterval(()=>{if(connected&&performance.now()-lastSeen>2400){connected=false;update()}},800);
}
async function refreshActors(){
 try{
  const r=await fetch('/profiles.json',{cache:'no-store'});
  if(!r.ok)throw Error();
  const rows=await r.json();
  actors=new Map(rows.map(([id,name])=>[id,name]));
  if(controls){
    const picker=$('actor'),multiple=actors.size>1;
    picker.replaceChildren();
    for(const [id,name,still] of rows)picker.add(new Option(name+(still?' · 静态图':' · Live2D'),id));
    picker.hidden=!multiple;$('subtitle').hidden=multiple;
    $('title').textContent=multiple?'游戏直播桌':((rows[0]?.[1]||'角色')+'的游戏桌');
    document.title=$('title').textContent+' · 直播控制台';
  }
  update();
 }catch{}
}
let move=animator(),frameToken=0;
async function showStill(id,num,key){
 if(!/^still-[a-zA-Z0-9_-]{1,22}$/.test(id)||![0,1].includes(num))return;
 const generation=++sequence;
 desired=key;ready=false;
 cancelAnimationFrame(frameToken);frameToken=0;
 try{
  const png=new Image();png.src='/stills/'+id+'/'+num+'.png';await png.decode();
  if(generation!==sequence)return;
  png.id='portrait';png.hidden=true;
  $('portrait').replaceWith(png);current=id;ready=true;banner('');update();
 }catch{if(generation===sequence)banner('无法读取静态图，请检查插画文件夹。')}
}
async function switchActor(id){
 if(typeof id!=='string'||!/^[A-Za-z][A-Za-z0-9_-]{0,31}$/.test(id))return;
 const generation=++sequence;
 if(desired.includes('/')){move=animator();ready=false;}
 desired=id;
 try{
  let entry=loaded.get(id);
  if(!entry||entry.view.canvas.dataset.expired){
   const img=new Image();
   img.src='/model/'+id+'.2048.png';
   const [raw]=await Promise.all([fetch('/model/'+id+'.moc3').then(r=>{if(!r.ok)throw Error('model');return r.arrayBuffer()}),img.decode()]);
   if(generation!==sequence)return;
   const rig=openRig(raw);
   if(!('Device' in rig.controls)||!('Feedback' in rig.controls))throw Error('incompatible');
   const next=$('avatar').cloneNode(false);
   next.width=1024;next.height=896;delete next.dataset.expired;
   const view=surface(next,rig,img);
   entry={rig,view};
  }
  if(generation!==sequence)return;
  active=entry.rig;render=entry.view;
  loaded.delete(id);loaded.set(id,entry);
  while(loaded.size>3){
    const oldest=loaded.keys().next().value;
    const old=loaded.get(oldest).view;
    if(!old.cpu)old.canvas.getContext('webgl')?.getExtension('WEBGL_lose_context')?.loseContext();
    loaded.delete(oldest);
  }
  current=id;
  if(render.canvas!==$('avatar'))$('avatar').replaceWith(render.canvas);
  ready=true;lastDraw=0;banner('');update();
  if(connected)paint(performance.now());
  if(!frameToken)frameToken=requestAnimationFrame(frame);
 }catch{
  if(generation!==sequence)return;
  banner('这个角色未能载入，请检查 Live2D 文件夹里的模型和贴图。');
  if(!ready&&!controls)setTimeout(()=>{if(!ready)location.reload()},5000);
 }
}
function paint(ms){
 if(!connected||!ready||state.sheet>=0||(controls&&document.hidden))return;
 const capped=render.cpu?19:controls?30:state.m===0&&!state.mic?30:60;
 if(ms-lastDraw<1000/capped-1.3)return;
 const dt=lastDraw===0?1/60:Math.min(.08,(ms-lastDraw)/1000);lastDraw=ms;
 const pose=move(state,Math.max(0,(ms+offset)/1000),dt);
 if(!state.hud)for(const key in pose)if(/^Key(?!board|Press)|^Mouse[LRM]$/.test(key))pose[key]=0;
 active.set(pose);render.paint();
}
function frame(ms){frameToken=0;if(state.sheet>=0)return;frameToken=requestAnimationFrame(frame);paint(ms)}
if(controls)panel();
update();startFeed();
