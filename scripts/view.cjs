'use strict';
const {createCanvas,loadImage,ImageData}=require('@napi-rs/canvas');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const binaries=path.resolve(__dirname,'..','.cache','built');
function bundle(){
 const {buildSync}=require('esbuild');
 for(const name of ['engine','raster','pose']){
  buildSync({entryPoints:[path.resolve(__dirname,'..','runtime','src',name+'.js')],platform:'node',
    target:'node22',bundle:true,outfile:path.join(binaries,name+'.cjs')});
 }
}
async function load(w,h,folder){
 const {openRig}=require(path.join(binaries,'engine.cjs'));
 const {makeRaster}=require(path.join(binaries,'raster.cjs'));
 const r=openRig(fs.readFileSync(path.join(folder,'Avatar.moc3')));
 const tex=await loadImage(path.join(folder,'Avatar.2048.png')),c=createCanvas(tex.width,tex.height),cx=c.getContext('2d');
 cx.drawImage(tex,0,0);
 const draw=makeRaster(r,cx.getImageData(0,0,c.width,c.height),w,h);
 const out=createCanvas(w,h),g=out.getContext('2d');
 const frame=params=>{r.set(params);g.putImageData(new ImageData(draw(),w,h),0,0);return out};
 return {r,frame,draw};
}
async function preview(dir){
 bundle();
 const {r,frame}=await load(1024,896,path.join(dir,'model'));
 const {animator}=require(path.join(binaries,'pose.cjs'));
 const sheet=createCanvas(1280,1120),g=sheet.getContext('2d');
 const poses=['Keyboard','Xbox','PlayStation','Book'];
 for(const [i,name] of poses.entries()){
  const move=animator();let pose;
  for(let tick=0;tick<50;tick++)pose=move({d:i,m:2,hud:1,mic:i===2?1:0,voice:65},.1+tick/60,1/60);
  const c=frame(pose);
  const a=c.getContext('2d').getImageData(0,0,1024,896).data;
  let count=0,edge=0;
  for(let j=3;j<a.length;j+=4){
   if(a[j]<32)continue;
   count++;const k=(j-3)/4;
   if(k%1024===0||k%1024===1023||k<1024||k>=895*1024)edge++;
  }
  assert(count>1000&&count<1024*896*.94,name+' missing art or transparency');
  assert(edge<20,name+' clipping at frame edge');
  fs.writeFileSync(path.join(dir,name+'.png'),c.toBuffer('image/png'));
  const x=i%2*640,y=(i>>1)*560;
  g.fillStyle=['#f6f3ee','#e4e6eb','#ece5df','#e8eeef'][i];g.fillRect(x,y,640,560);
  g.drawImage(c,x+11,y+12,618,541);g.fillStyle='#3d344d';g.font='bold 17px sans-serif';g.fillText(name,x+16,y+29);
 }
 fs.writeFileSync(path.join(dir,'Preview.png'),sheet.toBuffer('image/png'));
 return {meshes:r.meshes.ids.length,parameters:Object.keys(r.controls).length,poses};
}
module.exports={load,preview,bundle,binaries};
