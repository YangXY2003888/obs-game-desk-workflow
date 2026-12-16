// Export visible and expression meshes from the same production model, in alpha order.
const fs=require('fs'), assert=require('assert/strict');
const {load}=require('./view.cjs');
const psd=require('ag-psd');
const {createCanvas, ImageData}=require('@napi-rs/canvas');
const path=require('node:path');
const project=path.resolve(process.argv[2]);
const parts=JSON.parse(fs.readFileSync(path.join(project,'parts.json'),'utf8'));
psd.initializeCanvas(createCanvas,(w,h)=>new ImageData(w,h));
const W=1280,H=1120,dir=path.join(project,'PSD'),report=[];
fs.mkdirSync(dir,{recursive:true});
const title={
 BackHair:'后发',Dress:'上身与衣领',Face:'脸',CheekR:'脸颊线',CheekL:'脸颊线',EyeR:'眼睛',EyeL:'眼睛',BrowR:'眉毛',BrowL:'眉毛',LidR:'闭眼',LidL:'闭眼',MouthRest:'抿嘴',MouthOpen:'张嘴',Fringe:'刘海与侧发',
 WritingDesk:'桌面与桌垫',KeyboardBase:'键盘',KeyboardEdge:'键盘前沿',MouseBody:'鼠标',ControllerBody:'手柄',BookCover:'书本',
 UpperSleeveL:'右大臂',UpperSleeveR:'左大臂',HoldSleeveL:'右小臂',HoldSleeveR:'左小臂',LowerSleeveL:'右小臂',LowerSleeveR:'左小臂',PageHandL:'右手',PageHandR:'左手',PlayHandL:'右手 · 鼠标',PlayHandR:'左手 · 键盘'
};
const group=l=>l.part=='Head'||l.part=='Body'?'人物与表情':l.part=='Desk'?'桌面':l.part=='Keyboard'?'键盘与鼠标':l.part.endsWith('Display')?'按键与摇杆':l.part.startsWith('UpperArm')?'大臂':l.part.startsWith('Forearm')?'小臂':l.part=='Hands'?'双手':l.part=='Reading'?'书本':'手柄';
function crop(src){
 let x0=W,x1=-1,y0=H,y1=-1;
 for(let y=0,i=3;y<H;y++)for(let x=0;x<W;x++,i+=4){
  if(!src[i])continue;
  if(x<x0)x0=x;if(x>x1)x1=x;if(y<y0)y0=y;y1=y;
 }
 const w=x1-x0+1,h=y1-y0+1;
 assert(w>0&&h>0,'Empty layer');
 const data=new Uint8ClampedArray(w*h*4);
 for(let y=y0;y<=y1;y++){
  let s=(y*W+x0)*4;data.set(src.subarray(s,s+4*w),4*w*(y-y0));
 }
 return {left:x0,top:y0,right:x1+1,bottom:y1+1,imageData:{width:w,height:h,data}};
}
function verify(file,children,ref){
 const decoded=psd.readPsd(fs.readFileSync(file),{useImageData:true,skipThumbnail:true});
 const a=decoded.children.flatMap(group=>group.children), b=children.flatMap(group=>group.children);
 assert.equal(a.length,b.length);
 const dst=createCanvas(W,H),g=dst.getContext('2d');
 let n=0;
 for(let j=0;j<a.length;j++){
   let d=a[j];assert.equal(d.name,b[j].name);assert.equal(!!d.hidden,!!b[j].hidden);
   const {data,width,height}=d.imageData;
   assert.equal(data.length,b[j].imageData.data.length);
   if(d.hidden)continue;
   const item=createCanvas(width,height);
   item.getContext('2d').putImageData(new ImageData(data,width,height),0,0);
   g.drawImage(item,d.left,d.top);n++;
 }
 let rgba=g.getImageData(0,0,W,H).data;
 let maxDiff=0,sum=0,err=0;
 for(let i=0;i<rgba.length;i+=4){
   let diff=Math.abs(ref[i+3]-rgba[i+3]);
   for(let j=i;j<i+3;j++)diff=Math.max(diff,Math.abs(ref[j]*ref[i+3]-rgba[j]*rgba[i+3])/255);
   sum+=diff;maxDiff=Math.max(maxDiff,diff);if(diff>7)err++;
 }
 assert(sum/(W*H)<.7 && err<150,'Mismatch on PSD reconstruction');
 return {file,layers:a.length,visible:n,hidden:a.length-n,groups:decoded.children.map(x=>x.name),maxPremultipliedChannelDiff:+maxDiff.toFixed(3),meanPremultipliedDiff:+(sum/(W*H)).toFixed(4),pixelsOver7:err};
}
(async()=>{
 const {draw,r}=await load(W,H,path.join(project,'model'));
 const seen=new Set();
 for(let d=0;d<4;d++){
   const base={Device:d,EyeLOpen:1,EyeROpen:1,Feedback:1};
   r.set(base);
   const visible=r.inst.drawableOpacity.slice(),composite=draw().slice(),children=[];
   for(let k of r.order){
     const l=parts[k];
     assert.equal(r.meshes.ids[k],'ArtMesh'+l.id);
     if(l.device&&!l.device.includes(d))continue;
     let hidden=visible[k]<.5;
     const alt={...base};
     if(l.act)alt[l.act]=1;
     if(l.id=='LidL'||l.id=='LidR')alt['Eye'+l.id.slice(-1)+'Open']=0;
     if(l.id=='MouthOpen')alt.MouthOpenY=1;
     r.set(alt);
     let buffer=r.inst.drawableOpacity;
     const backup=buffer.slice();
     assert(buffer[k]>.98,'Inaccessible state '+l.id);
     buffer.fill(0);buffer[k]=1;
     const isolated=crop(draw());
     buffer.set(backup);
     const category=group(l);
     if(!children.length||children.at(-1).name!==category)children.push({name:category,opened:category==='大臂'||category==='小臂'||category==='双手',children:[]});
     const name=(title[l.id]||(l.act?'高亮':'按键'))+' · '+l.id;
     children.at(-1).children.push({name,...isolated,hidden});
     seen.add(l.id);
   }
   const file=dir+'/'+path.basename(project)+'-0'+(d+1)+'-'+['键鼠','Xbox','PlayStation','读书'][d]+'.psd';
   fs.writeFileSync(file,psd.writePsdBuffer({width:W,height:H,imageData:{width:W,height:H,data:composite.slice()},children},{generateThumbnail:false,noBackground:true}));
   const result=verify(file,children,composite);
   console.log(path.basename(result.file),result.layers,'layers OK');report.push({...result,file:path.basename(result.file)});
 }
 assert.equal(seen.size,parts.length);
 fs.writeFileSync(dir+'/psd-check.json',JSON.stringify({size:[W,H],totalMeshes:seen.size,report},null,2));
})().catch(e=>{console.error(e);process.exitCode=1});
