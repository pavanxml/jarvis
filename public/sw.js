const version='jarvis-shell-v15';
const files=['./','./index.html','./style.css','./commands.js','./orb.js','./icons.js','./voice.js','./app.js','./manifest.webmanifest','./icon-192.png','./icon-512.png','./mask.png','./apple.png','./manrope.woff2'];
files.push('./wake.js');
self.addEventListener('install',e=>e.waitUntil(caches.open(version).then(cache=>cache.addAll(files)).then(()=>self.skipWaiting())));
self.addEventListener('activate',e=>e.waitUntil((async()=>{
  for(const k of await caches.keys())if(k.startsWith('jarvis-shell-')&&k!==version)await caches.delete(k);
  await self.clients.claim();
})()));
self.addEventListener('fetch',e=>{
  const req=e.request,url=new URL(req.url);
  if(req.method!=='GET'||url.origin!==location.origin||!files.some(f=>new URL(f,location.href).pathname===url.pathname))return;
  e.respondWith((async()=>{
    const cache=await caches.open(version);
    try {
      const res=await fetch(req);
      if(res.ok)return res;
      return (await cache.match(req,{ignoreSearch:true}))||res;
    } catch { return (await cache.match(req,{ignoreSearch:true}))||Response.error(); }
  })());
});
