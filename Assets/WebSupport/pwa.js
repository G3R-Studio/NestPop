(()=>{
 const meta=document.querySelector('meta[name=viewport]')||document.createElement('meta');
 meta.name='viewport';meta.content='width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no, viewport-fit=cover';
 if(!meta.parentNode)document.head.appendChild(meta);
 const status=document.createElement('div');status.id='nest-pop-status';document.body.appendChild(status);
 const ru=(navigator.language||'').toLowerCase().startsWith('ru');
 if('serviceWorker' in navigator&&window.isSecureContext){
 status.textContent=ru?'Подготовка офлайн-режима…':'Preparing offline play…';
 navigator.serviceWorker.register('./sw.js').then(()=>navigator.serviceWorker.ready).then(()=>{
 status.textContent=ru?'Готово к игре без интернета':'Ready for offline play';
 setTimeout(()=>status.remove(),3500);
 }).catch(()=>{status.textContent=ru?'Офлайн-кэш недоступен':'Offline cache unavailable';setTimeout(()=>status.remove(),5000);});
 }else status.remove();
})();
