'use strict';
// Public layout specification. Values are stage coordinates, never paths to art.
// L / R on sleeves and hands indicate screen sides. Eye labels follow anatomy.
const pages=[
 ['01-head',['BackHair','Face','Fringe','Dress']],
 ['02-eyes',['EyeR','EyeL','BrowR','BrowL','LidR','LidL']],
 ['03-expression',['CheekR','CheekL','MouthRest','MouthOpen']],
 ['04-sleeves',['UpperSleeveL','UpperSleeveR','LowerSleeveL','LowerSleeveR','HoldSleeveL','HoldSleeveR']],
 ['05-hands',['PlayHandL','PlayHandR','PageHandL','PageHandR']],
 ['06-props',['WritingDesk','KeyboardBase','KeyboardEdge','MouseBody','ControllerBody','BookCover']]
];
const ids=pages.flatMap(([,rows])=>rows);
function layout(){
 const result=[];
 function add(id,part,type,x,y,w,h,grid=[1,1],device=null,act=null,symbol=null){
  const r={id,part,type,x,y,w,h,grid};
  if(device)r.device=device;if(act)r.act=act;if(symbol)r.symbol=symbol;
  result.push(r);
 }
 const head=(id,t,x,y,w,h,grid)=>add(id,'Head',t,x,y,w,h,grid);
 head('BackHair','back',244,47,536,503,[9,9]);
 add('Dress','Body','dress',301,492,422,350,[5,6]);
 head('Face','face',314,103,396,426,[8,8]);
 for(const side of ['R','L']){
  const eye=side==='R'?414:610;
  head('Cheek'+side,'cheek',side==='R'?350:650,398,24,14);
  head('Eye'+side,'eye'+side,eye-66,283,132,112,[5,5]);
  head('Brow'+side,'brow'+side,eye-60,243,120,12,[5,1]);
  head('Lid'+side,'lid'+side,eye-60,358,120,12,[5,1]);
 }
 head('MouthRest','mouthrest',500,471,24,7);
 head('MouthOpen','mouthopen',495,464,34,24,[3,3]);
 head('Fringe','fringe',222,36,580,520,[10,9]);
 add('WritingDesk','Desk','desk',20,652,984,214,[7,3]);
 add('KeyboardBase','Keyboard','keyboard',348,665,532,130,[9,4],[0]);
 add('KeyboardEdge','Keyboard','edge',334,790,562,19,[5,1],[0]);
 const letters=['W','A','S','D','Q','E','R','F','Space','Shift','Ctrl','1','2','3','4'];
 const points=[[729,756],[752,736],[714,736],[676,736],[767,756],[691,756],[654,756],[640,736],[621,694],[814,716],[815,694],[783,776],[744,776],[706,776],[670,776]];
 for(let i=0;i<letters.length;i++){
  const key='Key'+letters[i],[x,y]=points[i],w=i===8?112:i===9?43:30;
  add(key,'Keyboard','key',x-w/2,y-8,w,16,[1,1],[0],key,{kind:'key'});
 }
 add('MouseBody','Keyboard','mouse',198,667,110,139,[5,4],[0]);
 for(const [k,x,y,w,h] of [['L',256,741,38,50],['R',211,741,38,50],['M',247,736,12,27]]){
  add('Mouse'+k,'Keyboard','mouse',x,y,w,h,[1,1],[0],'Mouse'+k,{kind:'key'});
 }
 for(const d of [1,2]){
  const prefix=d===1?'Xbox':'PS',group=prefix+'Display';
  function item(label,id,x,y,w,h,kind='button',type='status'){
    for(const lit of [false,true]){
      add(prefix+id+(lit?'On':'Off'),group,type,x-w/2,y-h/2,w,h,[1,1],[d],lit?id:null,{label,kind,lit});
    }
  }
  for(const side of ['L','R']){
   const left=side==='L',mx=left?177:847;
   const tag=side==='L'?'L':'R';
   item(d===1?tag+'T':tag+'2','Trigger'+side,left?117:907,700,46,23,'pill');
   item(d===1?tag+'B':tag+'1','Bumper'+side,left?170:854,700,46,23,'pill');
   item(left?'-':'+',left?'Back':'Menu',left?217:807,700,29,21,'pill');
   add(prefix+'Ring'+side,group,'track',mx-29,722,58,58,[1,1],[d],null,{kind:'ring'});
   item('','Stick'+side,mx,751,29,29,'knob','stick'+side);
  }
  for(const [i,id] of ['DUp','DRight','DDown','DLeft'].entries()){
   item(['↑','→','↓','←'][i],id,99+[0,25,0,-25][i],752+[-24,0,24,0][i],25,25,'dpad');
  }
  for(const [i,id] of ['PadA','PadB','PadX','PadY'].entries()){
   item((d===1?['A','B','X','Y']:['×','○','□','△'])[i],id,925+[0,26,-26,0][i],752+[25,0,0,-25][i],25,25);
  }
 }
 for(const s of ['L','R'])add('UpperSleeve'+s,'UpperArm'+s,'upper'+s,s==='L'?278:624,540,122,182,[5,7]);
 add('BookCover','Reading','book',316,549,392,255,[6,4],[3]);
 add('ControllerBody','Controller','pad',322,575,380,202,[6,4],[1,2]);
 for(const s of ['L','R']){
  add('HoldSleeve'+s,'Forearm'+s,'hold'+s,s==='L'?255:661,628,108,128,[4,6],[1,2,3]);
  add('LowerSleeve'+s,'Forearm'+s,'lower'+s,s==='L'?249:682,599,93,150,[4,6],[0]);
 }
 for(const s of ['L','R']){
  add('PlayHand'+s,'Hands','hand'+s,s==='L'?212:729,686,82,60,[4,3],[0]);
  add('PageHand'+s,'Hands','page'+s,s==='L'?295:670,683,62,58,[4,3],[1,2,3]);
 }
 if(result.filter(p=>!p.symbol).some(p=>!ids.includes(p.id))||new Set(result.map(p=>p.id)).size!==result.length)throw Error('Invalid layer schema');
 return result;
}
// Pack from scratch, with a two-pixel gutter around each island.
function pack(rows){
 for(const scale of [1.125,1,.875]){
  const tiles=rows.map(r=>({r,w:Math.max(8,Math.ceil(r.w*(r.symbol?1.5:scale))),h:Math.max(8,Math.ceil(r.h*(r.symbol?1.5:scale)))}));
  tiles.sort((a,b)=>b.h-a.h||b.w-a.w);
  const lines=[];let bottom=0,complete=true;
  for(const {r,w,h} of tiles){
   let line=lines.find(l=>l.x+w+4<=2048);
   if(!line){line={x:2,y:bottom+2};lines.push(line);bottom+=h+4}
   if(bottom>2048){complete=false;break}
   r.uv=[line.x,line.y,w,h];line.x+=w+4;
  }
  if(complete)return rows;
 }
 throw Error('Too many texture islands for the atlas');
}
module.exports={layout,pack,pages,ids};
