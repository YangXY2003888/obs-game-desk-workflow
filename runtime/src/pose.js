// One motion controller drives both the program output and the preview. Angles use
// the viewer's left/right. Keycap positions are measured on the facing-away board.
const keys=['W','A','S','D','Q','E','R','F','Space','Shift','Ctrl','1','2','3','4'];
const points=[[729,756],[752,736],[714,736],[676,736],[767,756],[691,756],[654,756],[640,736],[621,694],[814,716],[815,694],[783,776],[744,776],[706,776],[670,776]];
const buttons=['PadA','PadB','PadX','PadY','Back',null,'Menu','StickL','StickR','BumperL','BumperR','DUp','DDown','DLeft','DRight'];
const clamp=(x,l=-1,h=1)=>Math.max(l,Math.min(h,x));
const {sin,cos,abs,exp,max,min}=Math;
const bit=(m,i)=>m>>>i&1;
const pct=x=>clamp((x||0)/100);
export function demonstration(d,t){
 let q={d,m:2,hud:1,mx:0,my:0,k:0,mouse:0,b:0,lx:0,ly:0,rx:0,ry:0,lt:0,rt:0};
 if(d===0){
   let i=Math.floor(t/.32)%12, phase=t%.32;
   q.k=(phase<.205?1<<[0,1,0,3,2,4,5,0,7,8,11,6][i]:0)|(i===1&&phase<.15?1:0);
   q.mx=83*sin(t*2.6)*cos(t*.74); q.my=62*cos(t*3.9);
   q.mouse=t%.71<.15?1:t%1.33<.23?2:t%3<.15?4:0;
 }else if(d!==3){
   q.lx=89*sin(t*3.4);q.ly=90*cos(t*3.4);
   q.rx=83*cos(t*2.1)*sin(t*.94);q.ry=-79*sin(t*3.5);
   q.b=t%.425<.24?1<<[0,2,3,1,0,3,2,1][Math.floor(t/.425)%8]:0;
   if(t%.64<.28)q.b|=1<<[11,14,12,13][Math.floor(t/.64)%4];
   if(t%1.46<.24)q.b|=1<<9;
   q.lt=100*max(0,sin(2.86*t-1));q.rt=100*max(0,cos(4.2*t+1));
 }
 return q;
}
const blink=(t,at)=>{let d=t-at;if(d<0||d>.192)return 1;return d<.069?1-d/.069:d<.092?0:(d-.092)/.10};
export function animator(){
 const sm={},vel={};
 let lastK=0,lastM=0,lastB=0,hit=0,click=0,kt=0,ky=0,energy=0,prev=-1,hair=0,lastAngle=0,heldK=0;
 function smooth(k,val,dt,ln=18){let a=sm[k]??val;return sm[k]=a+(val-a)*(1-exp(-dt*ln))}
 function spring(k,x,dt,w=20,z=.8){
   let y=sm[k]??x, v=vel[k]||0;
   for(let h=0;h<dt;h+=.008){
     let step=Math.min(.008,dt-h);
     v+=step*(w*w*(x-y)-2*z*w*v);
     y+=step*v;
   }
   vel[k]=v;return sm[k]=y;
 }
 return function move(s,t,dt){
   dt=clamp(dt,1/240,.075);
   let dev=s.d|0, read=dev===3, play=dev===1||dev===2;
   let a=s.m===2?demonstration(dev,t):s.m===1?s:{};
   let p={Device:dev,Feedback:s.hud===0?0:1};
   if(prev!==dev){
     prev=dev;lastK=lastM=lastB=click=hit=energy=heldK=0;
     for(let k of Object.keys(sm))if(!['x','y','z','hair','lean'].includes(k))delete sm[k];
     for(let k of Object.keys(vel))if(!['x','y','z','hair','lean'].includes(k))delete vel[k];
     kt=ky=0;
   }
   const mask=!play&&!read?a.k|0:0,m=!play&&!read?a.mouse|0:0,b=play?a.b|0:0;
   const press=mask&~lastK, tap=m&~lastM, buttonsDown=b&~lastB;
   if(press){
     let i=31-Math.clz32(press);if(i>=15)i=0;
     let [cx,cy]=points[i];
     kt=(723-cx)/105;ky=clamp((752-cy)/36);
     hit=1;heldK=.27;energy=max(energy,.42);
   }
   if(mask&&!(mask&lastK)&&!press)hit=.55;
   if(tap){click=1;energy=max(energy,.52)}
   if(buttonsDown)energy=max(energy,.65);
   heldK-=dt;
   if(!mask&&heldK<0){kt*=exp(-dt*5);ky*=exp(-dt*5)}
   for(let i=0;i<keys.length;i++){
     const k='Key'+keys[i];p[k]=smooth(k,bit(mask,i),dt,bit(mask,i)?90:11);
   }
   p.KeyboardX=clamp(spring('kx',kt,dt,37,.82));
   p.KeyboardY=clamp(spring('ky',ky,dt,34,.8));
   p.KeyPress=clamp(spring('press',max(hit,mask?.43:0),dt,46,.66),0,1);
   p.MouseX=clamp(spring('mx',pct(a.mx),dt,26,.86));
   p.MouseY=clamp(spring('my',pct(a.my),dt,25,.86));
   p.Click=clamp(spring('click',max(click,m?.4:0),dt,42,.72),0,1);
   for(let i=0;i<3;i++){
     const key=['MouseL','MouseR','MouseM'][i];
     p[key]=smooth(key,bit(m,i),dt,bit(m,i)?90:13);
   }
   for(let i=0;i<buttons.length;i++){
     const k=buttons[i];if(k)p[k]=smooth(k,bit(b,i),dt,bit(b,i)?95:13);
   }
   const lx=p.StickLX=smooth('lx',pct(a.lx),dt,35),ly=p.StickLY=smooth('ly',pct(a.ly),dt,35),
    rx=p.StickRX=smooth('rx',pct(a.rx),dt,36),ry=p.StickRY=smooth('ry',pct(a.ry),dt,36);
   const lt=p.TriggerL=smooth('lt',pct(a.lt),dt,45),rt=p.TriggerR=smooth('rt',pct(a.rt),dt,45);
   p.GripL=clamp(spring('rightFingers',max(abs(rx)*.31,abs(ry)*.31,rt*.8,p.BumperR,b&15?.92:0),dt,30,.75),0,1);
   p.GripR=clamp(spring('leftFingers',max(abs(lx)*.38,abs(ly)*.38,lt*.8,p.BumperL,b&0x7800?.88:0),dt,30,.75),0,1);
   p.Breath=.5-.5*cos(1.72*t+.19*sin(1.1*t));
   p.PadSlide=read?.10*sin(.8*t):clamp(-.59*lx-.24*rx+.18*(p.GripL-p.GripR));
   p.PadLift=read?.20+.48*p.Breath:clamp(.17*p.Breath+.32*energy+.23*(p.GripL+p.GripR)-.12*ly,0,1);
   let focus=play? -9*rx-6*lx : (bit(mask,1)-bit(mask,3))*6+8*p.MouseX;
   const lookAside=read?Math.max(0,cos(t*.83))**7:0;
   let Y=read?-19+19*lookAside:play?1-5*ry:-2+3*p.MouseY-3*hit;
   let X=read?7*sin(2*t):focus+4.5*sin(.95*t)+2*sin(.4*t);
   p.AngleX=spring('x',X,dt,9,.76);
   p.AngleY=spring('y',Y+1.9*sin(1.68*t)+energy*3,dt,12,.71);
   p.AngleZ=spring('z',(read?-2:0)+4.3*sin(1.08*t+.4)+.49*X,dt,8.5,.77);
   p.BodyAngleX=spring('lean',clamp(X*.34+sin(.8*t)*1.55,-9,9),dt,6,.82);
   let av=(p.AngleZ-lastAngle)/dt;lastAngle=p.AngleZ;
   hair=spring('hair',clamp(-av*.009-.024*p.AngleX+.22*sin(t*2.5)),dt,12,.38);
   p.HairSwing=clamp(hair);
   let clock=(t+1.8)%11.8;
   let eyes=min(blink(clock,3.14),blink(clock,6.48),blink(clock,6.83),blink(clock,10.89));
   p.EyeLOpen=p.EyeROpen=clamp(eyes*(read?.62+.38*lookAside:1),0,1);
   p.BrowLY=smooth('lb',read?-.26:energy*.53-.06,dt,10);
   p.BrowRY=smooth('rb',read?-.26:energy*.77-.03,dt,10);
   // The envelope already has a noise gate, attack and decay. While enabled
   // it exclusively controls the existing lip layers, including when reading.
   if(s.mic>0){
     const amp=s.mic===2?0:clamp((s.voice||0)/100,0,1);
     const lip=amp<.085?0:.17+.83*amp;
     p.MouthOpenY=smooth('mouth',lip,dt,lip>0?65:40);
     if(p.MouthOpenY<.01)p.MouthOpenY=sm.mouth=0;
   }else p.MouthOpenY=smooth('mouth',(!read&&(bit(mask,8)||bit(b,3)||bit(b,6)))?.49:0,dt,21);
   hit*=exp(-dt*10.7);click*=exp(-dt*13.5);energy*=exp(-dt*6.7);
   lastK=mask;lastM=m;lastB=b;
   return p;
 }
}
