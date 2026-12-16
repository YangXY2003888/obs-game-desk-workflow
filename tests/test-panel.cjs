// Unit tests for our own view-model functions with in-memory mock controls.
// No browser session or external device is accessed.
const {buildSync}=require('esbuild');
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const markup=fs.readFileSync('runtime/web/index.html','utf8');
const elements=new Map();
for(const match of markup.matchAll(/\bid="([^"]+)"/g)){
 const id=match[1];assert(!elements.has(id),'duplicate element '+id);
 elements.set(id,{hidden:false,dataset:{},style:{},classList:{toggle:()=>{}},setAttribute(k,v){this[k]=v;},
   replaceChildren(...nodes){this.nodes=nodes;},get selectedOptions(){return (this.nodes||[]).filter(v=>v.value===this.value)}});
}
function el(id){const n=elements.get(id);assert(n,id);return n;}
function load(file){
 const bundle=buildSync({entryPoints:['runtime/src/'+file+'.js'],write:false,bundle:true,format:'cjs',target:'es2020'});
 const env={module:{exports:{}},performance,document:{getElementById:el},
   Option:class {constructor(text,value){this.text=text;this.value=value;}},
   fetch:async()=>({ok:true,json:async()=>[['foobar','测试设备',1]]})};
 vm.runInNewContext(bundle.outputFiles[0].text,env);
 return env.module.exports[file];
}
(async()=>{
 const calls=[];
 const desk=load('deskPanel')(name=>calls.push(name)),base={sheet:-1,d:0,m:1,mic:0,gain:52,input:'default',sources:1,cal:0,registered:3,check:0};
 desk.update(base,true);assert(!el('checkDesk').hidden&&el('deskResult').hidden);
 el('checkDesk').onclick();assert.equal(calls.pop(),'desk-check');
 for(let check=1;check<=4;check++){
  for(let received=0;received<8;received++){
   desk.update({...base,check,received},true);
   assert(!el('deskResult').hidden&&el('checkNote').textContent.length);
   assert.equal(el('checkList').hidden,check!==3);
   if(check===3)for(const [bit,id] of [[1,'kbdSeen'],[2,'moveSeen'],[4,'clickSeen']])assert.equal(el(id).dataset.ok,received&bit?'1':'0');
  }
 }
 el('hideCheck').onclick();assert.equal(calls.pop(),'desk-end');
 for(const patch of [{d:1},{d:2},{d:3},{m:0},{m:2},{sheet:1}]){
  desk.update({...base,...patch,check:3},true);assert(el('deskResult').hidden&&el('checkDesk').hidden);
 }
 const voice=load('voicePanel')(async name=>{calls.push(name)});
 voice.update(base,true);await new Promise(resolve=>setImmediate(resolve));
 assert.equal(el('microphone').checked,false);assert.equal(el('microphone').disabled,false);
 await el('testVoice').onclick();assert.equal(calls.pop(),'mic-try');
 voice.update({...base,mic:1},true);
 await el('testVoice').onclick();assert.equal(calls.pop(),'mic-calibrate');
 voice.update({...base,mic:1,cal:1},true);assert(el('gain').disabled);assert.equal(el('levelText').textContent,'校准中');
 voice.update({...base,mic:1,cal:2,gain:56},true);
 assert(!el('gain').disabled&&el('micMessage').textContent.includes('56'));
 voice.update({...base,mic:2},true);assert(el('testVoice').disabled);
 voice.update({...base,mic:3},true);assert(el('microphone').disabled);
 voice.update({...base,mic:-1},true);assert(el('micMessage').textContent.includes('断开'));
 console.log('Panel HTML and display logic: focus check, 8 combinations, disabled modes, microphone, calibration, mute and error states OK.');
})().catch(e=>{console.error(e);process.exitCode=1});
