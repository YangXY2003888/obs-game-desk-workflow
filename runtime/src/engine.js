import {loadMoc} from '../../.cache/runtime/src/core/moc/model.ts';
import {ModelInstance} from '../../.cache/runtime/src/core/eval/instance.ts';
export function openRig(raw){
  let model=loadMoc(raw);
  let inst=new ModelInstance(model);
  const p=model.parameters,controls=Object.fromEntries(p.ids.map((k,i)=>[k.replace(/^Param/,''),i]));
  const cv=model.canvas, meshes=model.meshes;
  const order=Array.from(meshes.ids.keys());
  const set=(params={})=>{
    for(let [k,i] of Object.entries(controls)) inst.setParameter(i,params[k]===undefined?p.defaults[i]:Math.min(p.max[i],Math.max(p.min[i],params[k])));
    inst.evaluate();
    return inst;
  };
  set();order.sort((a,b)=>inst.drawableRenderOrder[a]-inst.drawableRenderOrder[b]);
  return {model,inst,set,order,controls,cv,meshes};
}
