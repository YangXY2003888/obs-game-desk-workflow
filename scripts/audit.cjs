#!/usr/bin/env node
'use strict';
// Read the Git index, not a directory of local drawings or builds.
const cp=require('node:child_process'),path=require('node:path'),assert=require('node:assert/strict');
const git=(...args)=>cp.execFileSync('git',args,{cwd:path.resolve(__dirname,'..'),windowsHide:true,maxBuffer:4*1024*1024});
const approved=/^(?:\.gitattributes|\.gitignore|README\.md|SKILL\.md|AGENTS\.md|agents\/openai\.yaml|package(?:-lock)?\.json|requirements\.txt|references\/[\w-]+\.md|scripts\/[\w-]+\.(?:cjs|py|ps1)|runtime\/src\/[\w-]+\.(?:js|cs)|runtime\/web\/[\w-]+\.(?:css|html)|tests\/[\w-]+\.(?:cs|cjs))$/;
function audit(entries){
 assert(entries.length,'No staged or tracked files. Audit inside the Git checkout.');
 let total=0;
 for(const {name,content} of entries){
  assert(approved.test(name),'Unexpected file: '+name);
  assert(content.length>0&&content.length<128*1024,'Unexpected size: '+name);
  const text=new TextDecoder('utf-8',{fatal:true}).decode(content);
  assert(!text.includes('\0'),'Binary file: '+name);
  const unsafe=[
    /data:(?:image|audio|video|application)\/[^,]+;base64,/i,
    /[a-zA-Z0-9+/]{180,}={0,2}/,
    /[A-Za-z]:[\\\/]Users[\\\/]|\/(?:home|Users)\/[^/]+\//i,
    /-----BEGIN [A-Z ]*PRIVATE KEY-----|github_pat_[a-zA-Z0-9_]{20}|gh[pousr]_[a-zA-Z0-9]{20}/,
    /<svg[^>]+(?:href|src)\s*=\s*["'](?:http|data):/i,
    /(?:api[_-]?key|password|secret)\s*[:=]\s*['"][^'"]{8,}/i
  ];
  for(const re of unsafe)assert(!re.test(text),'Check for personal data or embedded assets: '+name);
  total+=content.length;
 }
 return {files:entries.length,bytes:total};
}
function index(){
 const rows=git('ls-files','--stage','-z').toString('utf8').split('\0').filter(Boolean);
 return rows.map(row=>{
  const match=/^(100644|100755) ([0-9a-f]+) 0\t(.+)$/.exec(row);
  assert(match,'Links, submodules and conflicts are not allowed.');
  return {name:match[3],content:git('cat-file','blob',match[2])};
 });
}
if(require.main===module)console.log('Source-only index:',audit(index()));
module.exports={audit,index};
