import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';
import {createHash} from 'node:crypto';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
if(!process.argv[2])throw Error('Pass a fresh output directory');
const output=path.resolve(process.argv[2]);await fs.mkdir(output);const staging=path.join(output,'package');await fs.mkdir(staging);
const map=[['Packaging/session-package.json','package.json'],['Packaging/session-package.json.meta','package.json.meta'],['Packaging/README-session.md','README.md'],['Packaging/README-session.md.meta','README.md.meta'],['Packaging/GGFramework.GGUser.Hosting.asmdef','Runtime/GGFramework.GGUser.Hosting.asmdef'],['Packaging/GGFramework.GGUser.Hosting.asmdef.meta','Runtime/GGFramework.GGUser.Hosting.asmdef.meta'],['GGUser/Assets/Scripts/GGUser.meta','Runtime.meta'],['GGUser/Packages/com.gonglei.ggframework.gguser.channels/Runtime/Hosting.meta','Runtime/Hosting.meta']];
for(const file of await fs.readdir(path.join(root,'GGUser/Packages/com.gonglei.ggframework.gguser.channels/Runtime/Hosting')))map.push(['GGUser/Packages/com.gonglei.ggframework.gguser.channels/Runtime/Hosting/'+file,'Runtime/Hosting/'+file]);
const sha=b=>createHash('sha256').update(b).digest('hex'),rows=[];
for(const [source,dest]of map.sort((a,b)=>a[1]<b[1]?-1:a[1]>b[1]?1:0)){const bytes=await fs.readFile(path.join(root,source));await fs.mkdir(path.dirname(path.join(staging,dest)),{recursive:true});await fs.writeFile(path.join(staging,dest),bytes,{flag:'wx'});rows.push({source,path:dest,bytes:bytes.length,sha256:sha(bytes)});}
const pkg=JSON.parse(await fs.readFile(path.join(staging,'package.json'),'utf8')),archive='com.gonglei.ggframework.gguser.session-'+pkg.version+'.tgz';execFileSync('tar',['-czf',path.join(output,archive),'-C',output,'package'],{windowsHide:true});
const git=(...args)=>execFileSync('git',args,{cwd:root,encoding:'utf8'}).trim();
const receipt={schemaVersion:1,sourceRepository:git('remote','get-url','origin'),baseCommit:git('rev-parse','HEAD'),sourceCommitIsComplete:!git('status','--porcelain'),unpublished:true,version:pkg.version,files:rows,sourceManifestSha256:sha(rows.map(r=>r.path+' '+r.sha256).join('\n')),archive,archiveSha256:sha(await fs.readFile(path.join(output,archive)))};
await fs.writeFile(path.join(output,'source-receipt.json'),JSON.stringify(receipt,null,2)+'\n',{flag:'wx'});console.log(JSON.stringify({archive,files:rows.length,sha256:receipt.archiveSha256}));
