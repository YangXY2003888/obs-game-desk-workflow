const {createCanvas,loadImage}=require('@napi-rs/canvas');
const fs=require('fs'),path=require('node:path');
const project=path.resolve(process.argv[2]);
(async()=>{
 const original=await loadImage(path.join(project,'Keyboard.png'));
 const sizes=[16,24,32,48,64,128,256],head=Buffer.alloc(6+16*sizes.length);head.writeUInt16LE(1,2);head.writeUInt16LE(sizes.length,4);
 let offset=head.length;const chunks=[head];
 for(let i=0;i<sizes.length;i++){
  const n=sizes[i],c=createCanvas(n,n),g=c.getContext('2d');g.imageSmoothingQuality='high';
  g.drawImage(original,198,8,632,611,0,0,n,n);
  const data=c.toBuffer('image/png');
  if(n===64)fs.writeFileSync(path.join(project,'web','favicon.png'),data);
  let p=6+i*16;head[p]=head[p+1]=n%256;
  head.writeUInt16LE(1,p+4);head.writeUInt16LE(32,p+6);head.writeUInt32LE(data.length,p+8);head.writeUInt32LE(offset,p+12);chunks.push(data);offset+=data.length;
 }
 fs.writeFileSync(path.join(project,'desk.ico'),Buffer.concat(chunks));
})()
