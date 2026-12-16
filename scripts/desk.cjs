#!/usr/bin/env node
'use strict';
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process');
const {zipSync,unzipSync}=require('fflate');
const {atlas,guides,readArt}=require('./art.cjs');
const {preview}=require('./view.cjs');
const root=path.resolve(__dirname,'..'),out=path.join(root,'out'),cache=path.join(root,'.cache');
function run(cmd,args){
 const child=cp.spawnSync(cmd,args,{cwd:root,stdio:'inherit',windowsHide:true});
 if(child.error)throw child.error;
 if(child.status!==0)throw Error(path.basename(cmd)+' failed');
}
function save(name,bytes){
 fs.mkdirSync(path.dirname(name),{recursive:true});fs.writeFileSync(name,bytes);
}
function zip(filename,files){
 const obj=Object.fromEntries(Object.entries(files).map(([key,b])=>[key,Buffer.from(b)]));
 const bytes=zipSync(obj,{level:6}),checked=unzipSync(bytes);
 for(const [key,b] of Object.entries(obj))if(!b.equals(Buffer.from(checked[key])))throw Error('Archive mismatch: '+key);
 save(filename,bytes);
}
function validate(id,name){
 if(!/^[A-Za-z][A-Za-z0-9_-]{0,30}$/.test(id||'')||/^(con|prn|aux|nul|com[0-9]|lpt[0-9]|still-.*)$/i.test(id))throw Error('Use a unique ID starting with a letter, up to 31 Latin letters, digits, - or _.');
 if(typeof name!=='string'||!name.trim()||name.trim()!==name||!/^[\u3400-\u9fffA-Za-z0-9 _·-]{1,20}$/.test(name))throw Error('Use a display name with up to 20 Chinese or English letters, spaces, numbers, _, - or ·.');
}
function modelFiles(dir,id,name){
 const get=f=>fs.readFileSync(path.join(dir,'model',f));
 const cfg=JSON.parse(get('Avatar.model3.json')),refs=cfg.FileReferences,files={};
 refs.Moc=id+'.moc3';refs.Textures=[id+'.2048.png'];refs.DisplayInfo=id+'.cdi3.json';
 files[refs.Moc]=get('Avatar.moc3');files[refs.Textures[0]]=get('Avatar.2048.png');
 files[refs.DisplayInfo]=get('Avatar.cdi3.json');files[id+'.model3.json']=Buffer.from(JSON.stringify(cfg,null,2));
 for(const r of [...refs.Expressions,...refs.Motions.Idle])files[r.File]=get(r.File);
 files['name.txt']=Buffer.from(name);
 for(const [f,b] of Object.entries(files))if(!b.length||b.length>16777216||/[\\/:]/.test(f))throw Error('Invalid model entry: '+f);
 return files;
}
function licenses(win){
 const items={'Mochi2D-LICENSE.txt':'runtime/LICENSE','Mochi2D-NOTICES.md':'runtime/THIRD_PARTY_NOTICES.md',
 'Autorig-LICENSE.txt':'rig/LICENSE'};
 if(win)items['SDL3-LICENSE.txt']='sdl/LICENSE.txt';
 return Object.fromEntries(Object.entries(items).map(([k,f])=>['licenses/'+k,fs.readFileSync(path.join(cache,f))]));
}
function windows(dir,files,id,check){
 const web=path.join(dir,'web'),target=path.join(dir,'GameDesk');
 fs.mkdirSync(web,{recursive:true});
 for(const f of ['index.html','stage.html','ui.css'])fs.copyFileSync(path.join(root,'runtime','web',f),path.join(web,f));
 require('esbuild').buildSync({entryPoints:[path.join(root,'runtime','src','show.js')],outfile:path.join(web,'avatar.js'),bundle:true,
   platform:'browser',target:'es2020',minify:true,legalComments:'inline',sourcemap:false});
 run(process.execPath,['scripts/icon.cjs',dir]);
 const pack={...licenses(true),'SDL3.dll':fs.readFileSync(path.join(cache,'sdl','SDL3.dll')),
  'Live2D/entry.txt':id,'打开说明.txt':fs.readFileSync(path.join(root,'references','stream.md'))};
 for(const [key,b] of Object.entries(files))pack['Live2D/'+key]=b;
 for(const [f,b] of Object.entries(pack))save(path.join(target,f),b);
 run('powershell.exe',['-NoProfile','-NonInteractive','-File',path.join(root,'scripts','windows.ps1'),'-Project',dir,...(check?['-Check']:[])]);
 pack['GameDesk.exe']=fs.readFileSync(path.join(target,'GameDesk.exe'));
 zip(path.join(dir,id+'-Windows.zip'),Object.fromEntries(Object.entries(pack).map(([k,b])=>['GameDesk/'+k,b])));
}
function checkRoot(){
 if(fs.existsSync(out)&&fs.lstatSync(out).isSymbolicLink())throw Error('The output directory cannot be a link.');
 fs.mkdirSync(out,{recursive:true});
}
async function build(art,id,name,opts=[]){
 validate(id,name);checkRoot();
 if(!art)throw Error('Supply a local artwork directory.');
 if(opts.some(f=>!['--windows','--psd','--check'].includes(f)))throw Error('Unknown build option');
 const win=opts.includes('--windows')||opts.includes('--check');
 if(win&&process.platform!=='win32')throw Error('Windows packaging requires Windows x64');
 for(const f of ['runtime/LICENSE','rig/LICENSE',...(win?['sdl/SDL3.dll']:[])]){
  if(!fs.existsSync(path.join(cache,f)))throw Error('Run python scripts/deps.py'+(win?' --windows':'')+' first.');
 }
 const dir=path.join(out,id);
 if(fs.existsSync(dir))throw Error('Output already exists. Choose a new ID to preserve the previous result.');
 const warnings=await atlas(path.resolve(art),dir);
 for(const message of warnings)console.warn(message);
 run(process.env.DESK_PYTHON||'python',['scripts/rig.py',dir]);
 const files=modelFiles(dir,id,name),report=await preview(dir);
 const model={...licenses(false)};
 for(const [file,b] of Object.entries(files))model['Live2D/'+id+'/'+file]=b;
 zip(path.join(dir,id+'-Model.zip'),model);
 if(opts.includes('--psd')){
  run(process.execPath,['scripts/psd.cjs',dir]);
  const psdDir=path.join(dir,'PSD');
  const names=fs.readdirSync(psdDir).filter(f=>/\.psd$/.test(f));
  if(names.length!==4)throw Error('Expected 4 PSD files');
  zip(path.join(dir,id+'-PSD.zip'),Object.fromEntries(names.map(f=>[f,fs.readFileSync(path.join(psdDir,f))])));
 }
 if(win)windows(dir,files,id,opts.includes('--check'));
 save(path.join(dir,'report.json'),JSON.stringify({id,name,...report,warnings},null,2));
 console.log('Complete: out/'+id+'  '+report.meshes+' meshes, '+report.parameters+' parameters');return dir;
}
async function main(){
 const [cmd,art,id,name,...opts]=process.argv.slice(2);
 if(cmd==='guide'){
  checkRoot();const dir=fs.mkdtempSync(path.join(out,'guide-'));guides(dir);console.log('Blank guides: '+dir);return;
 }
 if(cmd==='inspect'){const {images,warnings}=await readArt(path.resolve(art));console.log(images.size+' layers checked',warnings);return}
 if(cmd==='build')return build(art,id,name,opts);
 console.log('node scripts/desk.cjs guide | inspect ART_DIR | build ART_DIR ID "NAME" [--windows] [--psd] [--check]');
 if(cmd)process.exitCode=1;
}
module.exports={root,out,build,validate,checkRoot};
if(require.main===module)main().catch(e=>{console.error(e.message);process.exitCode=1});
