// Software fallback for a browser source without WebGL. All input is the evaluated rig.
export function makeRaster(rig,tex,W,H){
  const {cv,inst,meshes,order}=rig,im=new Uint8ClampedArray(W*H*4),ab=new Float32Array(W*H*4);
  const tw=tex.width,th=tex.height;
  const src=new Float32Array(tex.data.length);
  for(let i=0;i<src.length;i+=4){
    const a=tex.data[i+3]/255;
    src[i]=tex.data[i]*a;src[i+1]=tex.data[i+1]*a;src[i+2]=tex.data[i+2]*a;src[i+3]=a;
  }
  const xs=W/cv.width,ys=H/cv.height,xx=xs*cv.pixelsPerUnit,yy=ys*cv.pixelsPerUnit;
  const originX=cv.originX*xs,originY=cv.originY*ys;
  const mark=new Uint16Array(W*H);
  function paint(){
    ab.fill(0);mark.fill(0);
    for(let k of order){
      const opacity=inst.drawableOpacity[k]; if(opacity<=0.0001)continue;
      const v=inst.drawableVertices[k],uv=meshes.uvs[k],idx=meshes.triangles[k];
      for(let j=0;j<idx.length;j+=3){
        const i0=2*idx[j],i1=2*idx[j+1],i2=2*idx[j+2];
        const x0=originX+v[i0]*xx,y0=originY-v[i0+1]*yy;
        const ax=xx*(v[i1]-v[i0]),ay=yy*(v[i0+1]-v[i1+1]);
        const bx=xx*(v[i2]-v[i0]),by=yy*(v[i0+1]-v[i2+1]);
        const den=ax*by-ay*bx;
        if(Math.abs(den)<.00001)continue;
        const L=Math.max(0,Math.ceil(x0+Math.min(0,ax,bx)-.5001)),R=Math.min(W-1,Math.floor(x0+Math.max(0,ax,bx)-.4999));
        const T=Math.max(0,Math.ceil(y0+Math.min(0,ay,by)-.5001)),B=Math.min(H-1,Math.floor(y0+Math.max(0,ay,by)-.4999));
        const s0=uv[i0]*tw-.5,t0=uv[i0+1]*th-.5;
        const su=(uv[i1]-uv[i0])*tw,sv=(uv[i2]-uv[i0])*tw;
        const tu=(uv[i1+1]-uv[i0+1])*th,tv=(uv[i2+1]-uv[i0+1])*th;
        const du=by/den,dv=-ay/den;
        for(let y=T;y<=B;y++){
          let a=((L+.5-x0)*by-(y+.5-y0)*bx)/den,b=(ax*(y+.5-y0)-ay*(L+.5-x0))/den;
          for(let x=L;x<=R;x++,a+=du,b+=dv){
            if(a<-.00001||b<-.00001||a+b>1.00001)continue;
            const j0=y*W+x;
            if(mark[j0]===k+1)continue;
            mark[j0]=k+1;
            const s=s0+a*su+b*sv,t=t0+a*tu+b*tv;
            const ix=Math.floor(s),iy=Math.floor(t),fx=s-ix,fy=t-iy;
            const p=4*(ix+iy*tw),q=p+4*tw,w0=(1-fx)*(1-fy)*opacity,w1=fx*(1-fy)*opacity,w2=(1-fx)*fy*opacity,w3=fx*fy*opacity;
            const alpha=w0*src[p+3]+w1*src[p+7]+w2*src[q+3]+w3*src[q+7];
            if(alpha<.0001)continue;
            const o=4*j0,inv=1-alpha;
            ab[o]=w0*src[p]+w1*src[p+4]+w2*src[q]+w3*src[q+4]+ab[o]*inv;
            ab[o+1]=w0*src[p+1]+w1*src[p+5]+w2*src[q+1]+w3*src[q+5]+ab[o+1]*inv;
            ab[o+2]=w0*src[p+2]+w1*src[p+6]+w2*src[q+2]+w3*src[q+6]+ab[o+2]*inv;
            ab[o+3]=alpha+ab[o+3]*inv;
          }
        }
      }
    }
    for(let p=0;p<ab.length;p+=4){
      const a=ab[p+3];if(a===0){im[p]=im[p+1]=im[p+2]=im[p+3]=0;continue}
      im[p]=ab[p]/a;im[p+1]=ab[p+1]/a;im[p+2]=ab[p+2]/a;im[p+3]=a*255;
    }
    return im
  }
  return paint
}
