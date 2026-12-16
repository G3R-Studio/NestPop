(()=>{
 const meta=document.querySelector('meta[name=viewport]')||document.createElement('meta');
 meta.name='viewport';meta.content='width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no, viewport-fit=cover';
 if(!meta.parentNode)document.head.appendChild(meta);
 // Size the actual drawing buffer, independent of CSS and pointer layout.
 let canvas=null, density=1, ceiling=1, bad=0, good=0, observer=null;
 function resize(){
  if(!canvas)return;
  const r=canvas.getBoundingClientRect();
  if(r.width<1||r.height<1)return;
  const w=Math.max(1,Math.round(r.width*density)),h=Math.max(1,Math.round(r.height*density));
  if(canvas.width!==w)canvas.width=w;
  if(canvas.height!==h)canvas.height=h;
 }
 window.nestPopConfigureCanvas=function(element){
  canvas=element;ceiling=Math.max(1,Math.min(window.devicePixelRatio||1,3));density=ceiling;
  resize();
  if(observer)observer.disconnect();
  if(typeof ResizeObserver!=='undefined'){observer=new ResizeObserver(resize);observer.observe(canvas);}
  window.addEventListener('resize',resize);
 };
 window.nestPopFrameQuality=function(fps,p95,slow){
  if(!canvas||document.hidden)return;
  const target=60;
  if(fps<target*.88||p95>29||slow>20){bad++;good=0;}
  else if(fps>=target*.97&&p95<19&&slow<=2){good++;bad=0;}
  else{bad=0;good=0;}
  let next=density;
  if(bad>=2)next=Math.max(Math.min(1.5,ceiling),density-.5);
  else if(good>=6)next=Math.min(ceiling,density+.5);
  if(next!==density){density=next;bad=good=0;resize();console.info('[NestPop Graphics] Adaptive DPR: '+density);}
 };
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
