(()=>{
 const meta=document.querySelector('meta[name=viewport]')||document.createElement('meta');
 meta.name='viewport';meta.content='width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no, viewport-fit=cover';
 if(!meta.parentNode)document.head.appendChild(meta);
 // Start offline preparation only after the actual game menu is ready.
 let started=false;
 window.nestPopMenuReady=function(){
  if(started)return;
  started=true;
  console.info('[NestPop Performance] Navigation to menu: '+Math.round(performance.now())+' ms');
  if(!('serviceWorker' in navigator)||!window.isSecureContext)return;
  const register=()=>navigator.serviceWorker.register('./sw.js').catch(error=>console.warn('Nest Pop offline cache registration failed:',error));
  if('requestIdleCallback' in window)window.requestIdleCallback(register,{timeout:3000});
  else setTimeout(register,1000);
 };
})();
