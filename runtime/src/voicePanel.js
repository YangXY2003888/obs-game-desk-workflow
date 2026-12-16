// Controller-only UI. This page has no access to a browser microphone.
const $=id=>document.getElementById(id);
const errors={
 '-1':'输入设备已断开或默认设备已变更。请选择可用麦克风，再开启口型。',
 '-2':'Windows 拒绝了桌面应用的麦克风访问。请检查「设置 → 隐私和安全性 → 麦克风」。',
 '-3':'麦克风无法启动。请检查设备与 Windows 声音设置，或换一个输入设备再试。',
 '-4':'设备没有返回音频，口型已关闭。请检查耳麦与接收器的连接。',
 '-5':'此设备的音频格式暂不支持。请选择常规 PCM 或浮点输入设备。',
 '-6':'麦克风正被其他程序独占。请关闭独占输入，或换一个设备。'
};
export function voicePanel(send){
 const power=$('microphone'),input=$('micInput'),gain=$('gain'),tryVoice=$('testVoice');
 let current={},online=false,rev=-1,options=[],editing=false,query=0,busy=false,action='',noSignal=false,lastSignal=0,spoke=false;
 const setMessage=text=>{const box=$('micMessage');box.hidden=!text;box.textContent=text||''};
 function range(value){
  $('sensitivity').textContent=value;
  $('gateLine').style.left=(100*(46-.36*Number(value))/72)+'%';
 }
 function drawDevices(){
  const chosen=current.input||'default';
  const preferred=options.find(r=>r[2]===1);
  const items=[new Option(preferred?'默认 · '+preferred[1]:'系统默认麦克风','default')];
  for(const [code,name] of options)items.push(new Option(name,code));
  if(!items.some(n=>n.value===chosen))items.push(new Option('上次选择的麦克风已断开',chosen));
  input.replaceChildren(...items);input.value=chosen;input.title=input.selectedOptions[0]?.text||'';
 }
 async function refresh(){
   const seq=++query;
   try{
    const r=await fetch('/microphones.json',{cache:'no-store'});
    if(!r.ok)throw Error();
    const entries=await r.json();
    if(seq!==query||!Array.isArray(entries))return;
    options=entries;drawDevices();updateControls();
   }catch{if(seq===query){rev=-1;setMessage('设备列表读取失败。请重新打开控制台。')}}
 }
 function updateControls(){
   const s=current,sim=s.mic===3,on=s.mic===1||s.mic===2,locked=!online||s.sheet>=0||s.m===2;
   const selected=options.some(row=>s.input==='default'?row[2]===1:row[0]===s.input);
   const canUse=selected||s.test===1;
   power.checked=on;
   power.disabled=busy||locked||sim||(!on&&!canUse);
   input.disabled=!online||sim||on||busy;
   const measuring=s.cal===1;
   gain.disabled=!online||s.sheet>=0||measuring;
   tryVoice.disabled=locked||s.mic===2||busy;
   tryVoice.textContent=sim?'停止试播':on?(measuring?'取消校准':'校准底噪'):'试口型';
   tryVoice.title=on?(measuring?'取消并保留原灵敏度':'保持安静约两秒，根据环境音量自动设置灵敏度'):'模拟四秒说话动作，直播画面同步，不访问麦克风';
   $('micInput').title=input.selectedOptions[0]?.text||'';
   $('voicePanel').dataset.live=on||sim?'1':'0';
   $('micStatus').textContent=!online?'未连接':busy?'正在切换…':sim?'试播中 · 未开麦':s.mic===2?'Windows 已静音':on?(s.test?'模拟输入':'已开启 · 只驱动嘴型'):s.mic<0?'设备不可用':s.m===2?'演示未开麦':!canUse?'等待输入设备':'已关闭 · 本机处理';
   const message=!online?'':errors[s.mic]||(s.mic===2?'麦克风已静音或系统输入音量为零。请检查耳麦和 Windows 的声音设置。':sim?'正在无声演示口型，直播源也会显示。四秒后自动停止。':
    measuring?'请安静两秒，先别说话或敲键盘。校准期间口型暂停。':
    s.cal===2?'校准完成，灵敏度已设为 '+s.gain+'。说几句话试试，随时可以手动调整。':
    s.cal===-1?'没有测到环境声，已保留原灵敏度。请检查耳麦静音键。':
    s.cal===-2?'环境声太大，已保留原灵敏度。请保持安静，再试一次。':
    on&&noSignal?'还没有检测到说话声。请检查耳麦静音键、输入设备，或向右调高灵敏度。':
    !canUse&&s.mic===0&&options.length>0?'所选输入设备不可用。请从列表选择当前使用的麦克风。':'');
   setMessage(message);
 }
 function levels(s){
   const value=online&&s.mic>0?(s.level||0):0;
   $('meterFill').style.transform='scaleX('+(value/100)+')';
   $('meter').setAttribute('aria-valuenow',value);
   const speech=online&&s.mic>0&&s.voice>10;
   $('meter').classList.toggle('talking',speech);if(speech)spoke=true;
   const txt=s.mic<=0||!online?'—':s.cal===1?'校准中':speech?'开口':s.mic===2?'静音':'安静';
   if($('levelText').textContent!==txt)$('levelText').textContent=txt;
   if(s.mic!==1||speech)lastSignal=performance.now();
   const warn=!spoke&&s.mic===1&&performance.now()-lastSignal>8000;
   if(noSignal!==warn){noSignal=warn;updateControls()}
 }
 async function switchMic(cmd){
   if(busy)return;
   busy=true;action=cmd;updateControls();
   await send(cmd);
   if(action===cmd){busy=false;action='';updateControls()}
 }
 power.onchange=()=>switchMic(power.checked?'mic-on':'mic-off');
 tryVoice.onclick=()=>switchMic(current.mic===3?'mic-off':current.mic===1?'mic-calibrate':'mic-try');
 input.onchange=()=>{input.title=input.selectedOptions[0]?.text||'';send('input-'+input.value)};
 gain.oninput=()=>{editing=true;range(gain.value)};
 gain.onchange=()=>{editing=false;send('gain-'+gain.value)};
 gain.onblur=()=>{editing=false};
 return {
   levels,
   update(s,connected){
     if(connected!==online||current.mic!==s.mic||current.cal!==s.cal){lastSignal=performance.now();noSignal=false;spoke=false}
     online=connected;current=s;
     if(!connected){rev=-1;query++}
     if(connected&&s.sheet<0&&s.sources!==rev){rev=s.sources;refresh()}
     if(connected&&input.value!==s.input)drawDevices();
     if(!editing){gain.value=s.gain??52;range(gain.value)}
     updateControls();levels(s);
   }
 };
}
