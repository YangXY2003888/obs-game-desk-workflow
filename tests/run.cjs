'use strict';
// QA uses transient geometric markers. No person or character artwork is bundled.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),crypto=require('node:crypto');
const {createCanvas}=require('@napi-rs/canvas'),{unzipSync}=require('fflate');
const {root,out,build,checkRoot,validate}=require('../scripts/desk.cjs');
const {pages,ids}=require('../scripts/layout.cjs');
const {schemas,spec,guides,readArt}=require('../scripts/art.cjs');
const {load,binaries}=require('../scripts/view.cjs');
function marker(g,x,y,w,h,i){
 g.fillStyle=['#4793c9','#28a87f','#993b62','#50658b','#a09238'][i%5];
 g.fillRect(x+2,y+2,w-4,h-4);
}
async function main(){
 process.chdir(root);checkRoot();
 const id='QA'+crypto.randomBytes(4).toString('hex');
 for(const v of ['../a','C:','x/x','Nul','con','1bad','still-x'])assert.throws(()=>validate(v,'QA'));
 assert.throws(()=>validate('Valid','x/y'));
 assert.equal(ids.length,30);assert.equal(new Set(ids).size,30);
 for(let i=0;i<schemas.length;i++){
  const [x,y,w,h]=schemas[i].uv;
  assert(x>0&&y>0&&x+w<2048&&y+h<2048);
  for(const prev of schemas.slice(0,i)){
   const [a,b,c,d]=prev.uv;assert(x+w<a||a+c<x||y+h<b||b+d<y,'overlapping UVs');
  }
 }
 const dir=fs.mkdtempSync(path.join(out,'geometry-')),art=path.join(dir,'art');
 fs.mkdirSync(art);await assert.rejects(readArt(art),/missing layers/);
 const plans=guides(path.join(dir,'guide'));assert.equal(plans.length,6);
 await assert.rejects(readArt(path.join(dir,'guide')),/guide/i);
 for(const p of plans){
  const c=createCanvas(p.width,p.height),g=c.getContext('2d');
  for(const [i,b] of p.boxes.entries())marker(g,...b.box,i);
  fs.writeFileSync(path.join(art,p.name+'.png'),c.toBuffer('image/png'));
 }
 const empty=fs.mkdtempSync(path.join(dir,'blank-'));
 for(const p of plans)fs.copyFileSync(path.join(dir,'guide',p.name+'.png'),path.join(empty,p.name+'.png'));
 await assert.rejects(readArt(empty),/blank guide/);
 const custom=spec('Dress'),layer=createCanvas(custom.width,custom.height);
 marker(layer.getContext('2d'),0,0,custom.width,custom.height,2);
 fs.writeFileSync(path.join(art,'Dress.png'),layer.toBuffer('image/png'));
 const assembled=await readArt(art);assert.equal(assembled.images.size,30);assert.deepEqual(assembled.warnings,[]);
 const order=schemas.map(s=>s.id);
 for(const side of ['L','R'])for(const prop of ['BookCover','ControllerBody']){
  assert(order.indexOf('UpperSleeve'+side)<order.indexOf(prop));
  assert(order.indexOf(prop)<order.indexOf('HoldSleeve'+side));
  assert(order.indexOf('HoldSleeve'+side)<order.indexOf('PageHand'+side));
 }
 const win=process.argv.includes('--windows');
 const result=await build(art,id,'QA',['--psd',...(win?['--check']:[])]);
 await assert.rejects(build(art,id,'QA'),/already exists/);
 const get=k=>unzipSync(fs.readFileSync(path.join(result,id+'-'+k+'.zip')));
 const pack=get('Model'),model='Live2D/'+id+'/';
 for(const f of ['.moc3','.model3.json','.2048.png','.cdi3.json'])assert(pack[model+id+f].length);
 assert.equal(Object.keys(get('PSD')).length,4);
 if(win){
  const table=Object.keys(get('Windows'));
  assert.deepEqual(table.filter(f=>f.endsWith('.exe')),['GameDesk/GameDesk.exe']);
  assert(!table.some(f=>/\.ini$|\.log$|TestPanel/.test(f)));
 }
 const {r}=await load(1024,896,path.join(result,'model'));
 const {animator}=require(path.join(binaries,'pose.cjs'));
 assert.equal(r.meshes.ids.length,schemas.length);
 for(let d=0;d<4;d++){
  const move=animator(),seen=new Set();
  for(let i=0;i<280;i++){
   const p=move({m:2,d,hud:1,mic:1,voice:i<110?80:0},i/60,1/60);r.set(p);
   assert.equal(p.Device,d);assert(Number.isFinite(p.AngleX));
   if(p.EyeLOpen<.1)seen.add('blink');
   if(p.MouthOpenY>.6)seen.add('open');
   if(i>210&&p.MouthOpenY===0)seen.add('closed');
   if(p.KeyW>.5&&d===0)seen.add('keyboard');
   if(p.PadA>.5&&d>0&&d<3)seen.add('controller');
  }
  assert(seen.has('blink')&&seen.has('open')&&seen.has('closed'));
  if(d===0)assert(seen.has('keyboard'));if(d===1||d===2)assert(seen.has('controller'));
 }
 require('./test-panel.cjs');
 console.log('Passed: 6 source sheets, 30 layers, 4 layouts, model, transparent output, PSD round trip, 1120 pose frames.');
}
main().catch(e=>{console.error(e);process.exitCode=1});
