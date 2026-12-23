const PREFIX='nest-pop-'+self.registration.scope+'-';
const CACHE=PREFIX+'__BUILD_ID__';
const FILES=[__PRECACHE_URLS__];
self.addEventListener('install',event=>event.waitUntil((async()=>{
 const cache=await caches.open(CACHE);
 // Revalidate cached responses after startup; never reuse stale assets across builds.
 // Keep installation atomic: a failed resource must prevent activation.
 await cache.addAll(FILES.map(url=>new Request(new URL(url,self.registration.scope),{cache:'no-cache'})));
})()));
self.addEventListener('activate',event=>event.waitUntil((async()=>{
 for(const key of await caches.keys())if(key.startsWith(PREFIX)&&key!==CACHE)await caches.delete(key);
 await self.clients.claim();
})()));
self.addEventListener('fetch',event=>{
 const req=event.request;
 if(req.method!=='GET'||!req.url.startsWith(self.registration.scope))return;
 event.respondWith((async()=>{
 const cache=await caches.open(CACHE);
 if(req.mode==='navigate'){
   // Keep the entry page and Unity assets on the same installed build.
   const entry=await cache.match(new URL('index.html',self.registration.scope).href);
   if(entry)return entry;
   try{return await fetch(req);}catch{return Response.error();}
 }
 if(/\/icon-\d+\.png$|\/manifest\.webmanifest$/.test(new URL(req.url).pathname)){
   try{const response=await fetch(req,{cache:'no-cache'});if(response.ok)return response;}catch{}
 }
 return (await cache.match(req))||fetch(req);
 })());
});
