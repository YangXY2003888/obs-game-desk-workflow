'use strict';
const fs=require('node:fs'),path=require('node:path');
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const {layout,pack,pages,ids}=require('./layout.cjs');
const cell=512;
const schemas=pack(layout());
function spec(id){
 const s=schemas.find(row=>row.id===id);
 const scale=(cell-80)/Math.max(s.w,s.h);
 return {id,width:s.uv[2],height:s.uv[3],stage:[s.x,s.y,s.w,s.h],guide:[Math.round(s.w*scale),Math.round(s.h*scale)]};
}
function guidePage(name,keys){
  const c=createCanvas(cell*2,cell*keys.length/2),g=c.getContext('2d');
  const boxes=keys.map((id,i)=>{
   const item=spec(id),[w,h]=item.guide,x=cell*(i%2)+(cell-w)/2,y=cell*Math.floor(i/2)+(cell-h)/2;
   g.strokeStyle='#a7a9b1';g.lineWidth=2;g.setLineDash([8,8]);g.strokeRect(x,y,w,h);
   return {...item,box:[x,y,w,h]};
  });
  return {png:c.toBuffer('image/png'),plan:{name,width:c.width,height:c.height,boxes}};
}
function guides(dir){
 fs.mkdirSync(dir,{recursive:true});
 const list=[];
 for(const [name,keys] of pages){
  const {png,plan}=guidePage(name,keys);
  fs.writeFileSync(path.join(dir,name+'.png'),png);list.push(plan);
 }
 fs.writeFileSync(path.join(dir,'slots.json'),JSON.stringify(list,null,2));
 return list;
}
async function readPng(file){
 const info=fs.lstatSync(file);
 if(!info.isFile()||info.isSymbolicLink()||info.size>16*1024*1024)throw Error('Use a regular PNG file up to 16 MB: '+path.basename(file));
 const b=fs.readFileSync(file);
 if(b.length<45||!b.subarray(0,8).equals(Buffer.from([137,80,78,71,13,10,26,10]))||b.toString('ascii',12,16)!=='IHDR')throw Error('Invalid PNG: '+path.basename(file));
 const w=b.readUInt32BE(16),h=b.readUInt32BE(20);
 if(!w||!h||w>4096||h>4096||w*h>12000000)throw Error('PNG exceeds 4096 px or 12 megapixels: '+path.basename(file));
 return await loadImage(b);
}
function bounds(g,x,y,w,h,id,board){
 const rgba=g.getImageData(x,y,w,h).data;
 let left=w,top=h,right=-1,bottom=-1,ink=0;
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){
  if(rgba[(j*w+i)*4+3]<32)continue;
  ink++;left=Math.min(left,i);right=Math.max(right,i);top=Math.min(top,j);bottom=Math.max(bottom,j);
 }
 if(!ink)throw Error('No visible pixels: '+id);
 if(board&&(left<2||right>=w-2||top<2||bottom>=h-2))throw Error('A cell touches its edge or has no transparent background: '+id);
 if(!board&&ink===w*h)throw Error('Expected transparent padding: '+id);
 return [x+left,y+top,right-left+1,bottom-top+1];
}
async function readArt(dir){
 if(fs.existsSync(path.join(dir,'slots.json')))throw Error('Keep the blank guide folder separate. Provide new drawings in a clean folder.');
 const files=fs.readdirSync(dir).filter(x=>/\.png$/i.test(x)),valid=[...ids,...pages.map(([k])=>k)];
 const selected=new Map(),images=new Map(),warnings=[];
 for(const file of files){
  const id=valid.find(s=>(s+'.png').toLowerCase()===file.toLowerCase());
  if(!id)throw Error('Unknown layer '+file+'. Keep references outside the artwork directory.');
  if(selected.has(id))throw Error('Multiple files for '+id);
  selected.set(id,path.join(dir,file));
 }
 const missing=ids.filter(id=>!selected.has(id)&&!pages.some(([key,rows])=>selected.has(key)&&rows.includes(id)));
 if(missing.length)throw Error('Draw the missing layers first: '+missing.join(', '));
 for(const [name,keys] of pages){
  if(!selected.has(name))continue;
  const src=await readPng(selected.get(name));
  if(fs.readFileSync(selected.get(name)).equals(guidePage(name,keys).png))throw Error('A blank guide was copied into the artwork folder: '+name);
  const c=createCanvas(cell*2,cell*keys.length/2),g=c.getContext('2d');
  if(Math.abs((src.width/src.height)/(c.width/c.height)-1)>.04)throw Error(name+' has the wrong aspect ratio');
  g.drawImage(src,0,0,c.width,c.height);
  for(const [i,id] of keys.entries()){
   if(selected.has(id))continue;
   const box=bounds(g,i%2*cell,Math.floor(i/2)*cell,cell,cell,id,true);
   const {width:w,height:h}=spec(id),ratio=(box[2]/box[3])/(w/h);
   if(ratio<.55||ratio>1.8)warnings.push('Check proportions: '+id);
   const canvas=createCanvas(w,h),ctx=canvas.getContext('2d');
   ctx.imageSmoothingQuality='high';ctx.drawImage(c,...box,1,1,w-2,h-2);images.set(id,canvas);
  }
 }
 for(const id of ids){
  if(!selected.has(id))continue;
  const img=await readPng(selected.get(id)),c=createCanvas(img.width,img.height),g=c.getContext('2d');
  g.drawImage(img,0,0);bounds(g,0,0,img.width,img.height,id,false);
  const s=spec(id);if(Math.abs((img.width/img.height)/(s.width/s.height)-1)>.1)warnings.push('Check canvas ratio: '+id);
  images.set(id,c);
 }
 return {images,warnings};
}
function symbol(g,{kind,label,lit},x,y,w,h){
 const r=Math.min(w,h);
 g.save();g.fillStyle=lit?'#ffe998':kind==='ring'?'#24233190':'#302d41df';
 g.strokeStyle='#faf5ffdb';g.lineWidth=1.3;g.beginPath();
 if(kind==='key'){g.fillStyle='#ffc956bb';g.strokeStyle='#fff0ce';g.roundRect(x+1,y+1,w-2,h-2,4)}
 else if(kind==='pill'||kind==='dpad')g.roundRect(x+1,y+1,w-2,h-2,6);
 else g.arc(x+w/2,y+h/2,r/2-1,0,Math.PI*2);
 g.fill();g.stroke();
 if(label){
  g.font='bold '+Math.round(h*.56)+'px "Segoe UI Symbol",sans-serif';
  g.textAlign='center';g.textBaseline='middle';g.fillStyle=lit?'#302d40':'#fff';
  g.fillText(label,x+w/2,y+h/2+1,w-3);
 }
 g.restore();
}
async function atlas(dir,dest){
 const {images,warnings}=await readArt(dir);
 const tex=createCanvas(2048,2048),g=tex.getContext('2d');g.imageSmoothingQuality='high';
 for(const row of schemas){
  if(row.symbol)symbol(g,row.symbol,...row.uv);
  else g.drawImage(images.get(row.id),...row.uv);
 }
 fs.mkdirSync(path.join(dest,'model'),{recursive:true});
 fs.writeFileSync(path.join(dest,'model','Avatar.2048.png'),tex.toBuffer('image/png'));
 fs.writeFileSync(path.join(dest,'parts.json'),JSON.stringify(schemas,null,2));
 return warnings;
}
module.exports={schemas,spec,readArt,atlas,guides,readPng};
