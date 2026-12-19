// Bundle the same reviewed web UI with the local Chrome worker. No APK, keys,
// dev fixtures or private settings are part of this directory.
const fs=require('node:fs');
const path=require('node:path');
const manifest=require('./extension/manifest.json');
const target=path.resolve(__dirname,'../outputs/JARVIS-Chrome-'+manifest.version);
const files={
  public:['index.html','style.css','app.js','commands.js','icons.js','voice.js','wake.js','orb.js',
    'icon-192.png','icon-512.png','mask.png','apple.png','manifest.webmanifest','manrope.woff2','Manrope-LICENSE.txt'],
  extension:['manifest.json','connect.js','page.js','worker.js']
};
fs.mkdirSync(target,{recursive:true});
const expected=Object.values(files).flat();
if(fs.readdirSync(target).some(f=>!expected.includes(f)))throw Error('Unexpected files in '+target);
for(const [directory,names] of Object.entries(files)){
  for(const name of names){
    const source=path.join(__dirname,directory,name);
    const dest=path.join(target,name);
    fs.copyFileSync(source,dest);
    if(!fs.readFileSync(source).equals(fs.readFileSync(dest)))throw Error('Copy mismatch for '+name);
  }
}
console.log('Verified '+expected.length+' packaged files in '+target);
module.exports=target;
