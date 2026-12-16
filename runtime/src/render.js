import {makeRaster} from './raster.js';
// One atlas, pre-multiplied alpha, dynamic vertex buffer in authored draw order.
// Supports the normal blend, single-texture rig shipped with this scene.
function gpu(canvas,rig,image){
 const gl=canvas.getContext('webgl',{alpha:true,premultipliedAlpha:true,depth:false,stencil:false,antialias:true,desynchronized:false});
 if(!gl)throw Error('WebGL unavailable');
 const {cv,order,inst,meshes}=rig;
 let nv=0;for(const k of order)nv+=meshes.vertexCount[k];
 const verts=new Float32Array(nv*5),indices=[];
 let n=0;
 for(const k of order){
   for(const id of meshes.triangles[k])indices.push(id+n);
   const uv=meshes.uvs[k];
   for(let i=0;i<uv.length;i+=2,n++){verts[n*5+2]=uv[i];verts[n*5+3]=uv[i+1]}
 }
 const prog=gl.createProgram();
 function shader(type,code){
  const s=gl.createShader(type);gl.shaderSource(s,code);gl.compileShader(s);
  if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));
  gl.attachShader(prog,s);gl.deleteShader(s);
 }
 shader(gl.VERTEX_SHADER,'attribute vec2 pos;attribute vec2 uv;attribute float opacity;varying vec2 texcoord;varying float opacityV;void main(){texcoord=uv;opacityV=opacity;gl_Position=vec4(pos,0.,1.);}');
 shader(gl.FRAGMENT_SHADER,'precision mediump float;uniform sampler2D page;varying vec2 texcoord;varying float opacityV;void main(){gl_FragColor=texture2D(page,texcoord)*opacityV;}');
 gl.linkProgram(prog);if(!gl.getProgramParameter(prog,gl.LINK_STATUS))throw Error('shader');
 gl.useProgram(prog);
 gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ARRAY_BUFFER,verts,gl.DYNAMIC_DRAW);
 for(const [attr,size,offset] of [['pos',2,0],['uv',2,8],['opacity',1,16]]){
   const i=gl.getAttribLocation(prog,attr);gl.enableVertexAttribArray(i);gl.vertexAttribPointer(i,size,gl.FLOAT,false,20,offset);
 }
 gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,gl.createBuffer());
 gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,new Uint16Array(indices),gl.STATIC_DRAW);
 gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());
 gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,true);
 gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image);
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
 gl.uniform1i(gl.getUniformLocation(prog,'page'),0);
 gl.disable(gl.CULL_FACE);gl.disable(gl.DEPTH_TEST);
 gl.enable(gl.BLEND);gl.blendFunc(gl.ONE,gl.ONE_MINUS_SRC_ALPHA);
 gl.clearColor(0,0,0,0);gl.viewport(0,0,canvas.width,canvas.height);
 const sx=2*cv.pixelsPerUnit/cv.width,sy=2*cv.pixelsPerUnit/cv.height;
 canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();if(canvas.isConnected)setTimeout(()=>location.reload(),750);else canvas.dataset.expired='1'},{once:true});
 return ()=>{
   let j=0;
   for(const k of order){
     const a=inst.drawableOpacity[k],z=inst.drawableVertices[k];
     for(let i=0;i<z.length;i+=2,j+=5){
       verts[j]=a>0?z[i]*sx:-3;verts[j+1]=a>0?z[i+1]*sy:-3;verts[j+4]=a;
     }
   }
   gl.clear(gl.COLOR_BUFFER_BIT);
   gl.bufferSubData(gl.ARRAY_BUFFER,0,verts);gl.drawElements(gl.TRIANGLES,indices.length,gl.UNSIGNED_SHORT,0);
 }
}
export function surface(canvas,rig,image){
 const manual=new URLSearchParams(location.search).has('cpu');
 if(!manual)try{return {canvas,cpu:false,paint:gpu(canvas,rig,image)}}catch{
   const next=canvas.cloneNode(false); canvas.replaceWith(next);canvas=next;
 }
 const temp=document.createElement('canvas');temp.width=image.width;temp.height=image.height;
 const ctx=temp.getContext('2d',{willReadFrequently:true});ctx.drawImage(image,0,0);
 const W=512,H=448;canvas.width=W;canvas.height=H;
 const view=canvas.getContext('2d'),paint=makeRaster(rig,ctx.getImageData(0,0,temp.width,temp.height),W,H);
 temp.width=temp.height=1;const buf=new ImageData(W,H);
 return {canvas,cpu:true,paint(){buf.data.set(paint());view.putImageData(buf,0,0)}}
}
