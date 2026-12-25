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
  window.removeEventListener('resize',resize);
  window.addEventListener('resize',resize);
 };
 window.nestPopFrameQuality=function(fps,p95,slow,requestedTarget){
  if(!canvas||document.hidden)return;
  const target=Math.max(30,Math.min(60,requestedTarget||60));
  const frameMs=1000/target;
  if(fps<target*.88||p95>frameMs*1.74||slow>20){bad++;good=0;}
  else if(fps>=target*.97&&p95<frameMs*1.14&&slow<=2){good++;bad=0;}
  else{bad=0;good=0;}
  let next=density;
  // Allow genuinely constrained GPUs to reach CSS-pixel resolution.
  if(bad>=2)next=Math.max(1,density-.5);
  else if(good>=6)next=Math.min(ceiling,density+.5);
  if(next!==density){density=next;bad=good=0;resize();}
  else if(bad>=2||good>=6){bad=good=0;}
 };
 // Start offline preparation only after the actual game menu is ready.
 let started=false;
 window.nestPopMenuReady=function(){
  if(started)return;
  started=true;
  if(!('serviceWorker' in navigator)||!window.isSecureContext)return;
  const register=()=>navigator.serviceWorker.register('./sw.js',{updateViaCache:'none'}).then(registration=>registration.update()).catch(error=>console.warn('Nest Pop offline cache registration failed:',error));
  if('requestIdleCallback' in window)window.requestIdleCallback(register,{timeout:3000});
  else setTimeout(register,1000);
 };
})();
