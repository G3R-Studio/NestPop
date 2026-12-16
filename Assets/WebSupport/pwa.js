(()=>{
 const meta=document.querySelector('meta[name=viewport]')||document.createElement('meta');
 meta.name='viewport';meta.content='width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no, viewport-fit=cover';
 if(!meta.parentNode)document.head.appendChild(meta);
 // Offline preparation must never overlay the game UI.
 if('serviceWorker' in navigator&&window.isSecureContext){
  navigator.serviceWorker.register('./sw.js').catch(error=>console.warn('Nest Pop offline cache registration failed:',error));
 }
})();
