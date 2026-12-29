'use strict';
// Offline cartography. Only the two packaged numeric datasets are read here.
const geography=Promise.all([fetch('earth.json').then(r=>r.json()),fetch('relief.bin').then(r=>r.arrayBuffer())])
 .then(([geo,raw])=>{
 const path=(parts,close)=>{
  const shape=new Path2D();
  for(const ring of parts){
   shape.moveTo(ring[0][0],ring[0][1]);
   for(let i=1;i<ring.length;i++)shape.lineTo(ring[i][0],ring[i][1]);
   if(close)shape.closePath();
  }
  return shape;
 };
 const surface=el('canvas');surface.width=3600;surface.height=1800;
 const ctx=surface.getContext('2d'),field=new Uint8Array(raw);
 const pixels=ctx.createImageData(3600,1800),out=pixels.data;
 for(let i=0,j=0;i<field.length;i++){
  const f=field[i]-206;
  const t=Math.max(-1,Math.min(1,f/(f>0?19:36)));
  out[j++]=16+t*19;out[j++]=63+t*40;out[j++]=75+t*42;out[j++]=255;
 }
 ctx.putImageData(pixels,0,0);
 return {coast:path(geo.land,true),borders:path(geo.borders,false),surface};
}).catch(()=>null);

let disposeMap=()=>{};
let mapVisible=true;
let syncMotion=()=>{};
const viewport={zoom:1,x:0,y:0};
const reducedMotion=matchMedia('(prefers-reduced-motion: reduce)');
let playMap=!reducedMotion.matches;
reducedMotion.onchange=e=>{playMap=!e.matches;if(state.page==='overview')render()};

function worldPanel(){
 const range=state.mapRange,items=data.result.items.filter(i=>age(i.story.published)<range*day);
 const places=locateStories(items),map=el('canvas','world'),motion=el('canvas','motion'),bubble=div('map-tip');
 const area=div('map-body',map,motion,bubble);
 const count=span('map-count',places.length+' locations');
 const legend=[[consoleCyan,'1–2'],[amber,'3–9'],[red,'10+']];
 const desc='Story mentions in headlines and summaries. Arcs connect places named in the same story.';
 const list=()=>modal(title('Locations mentioned'),muted(desc),
  places.map(p=>action(el('button','row text-btn',p.name,fill(),num(p.urls.length),icon('right',14)),
   ()=>navigate('feed',{location:p.name,range}))));
 map.setAttribute('aria-label',desc);bubble.hidden=true;
 const pause=tool(playMap?'pause':'play',playMap?'Pause map motion':'Play map motion',()=>{
  if(data.config.reduceMotion){toast('Reduced motion is enabled in Settings.');return}
  playMap=!playMap;render();
 },'playback');
 if(data.config.reduceMotion){pause.disabled=true;pause.setAttribute('aria-label','Motion reduced in Settings');pause.title='Motion reduced in Settings'}
 const expand=tool(state.mapOnly?'shrink':'full',state.mapOnly?'Restore dashboard · Esc':'Expand map',()=>{
  state.mapOnly=!state.mapOnly;render();
 },'expand-map');
 const panel=div('panel map',panelHead('globe','Global coverage',hint(action(el('button','places',count),list),desc),
  tabs([[1,'24H'],[7,'7D'],[30,'30D']],range,v=>{state.mapRange=v;render()}),pause,expand),area);
 const key=div('legend',span('','Mentions'),legend.map(([c,t])=>row(color(span('dot'),c),t)));
 const controls=div('map-zoom',tool('plus','Zoom in',()=>scale(1.5)),tool('min','Zoom out',()=>scale(1/1.5)),
  tool('aim','Reset map',()=>{Object.assign(viewport,{zoom:1,x:0,y:0});repaint()}));
 area.append(key,controls);
 if(!places.length)area.append(div('no-locations',items.length?'No place mentions in this period':'Waiting for coverage'));
 const pairs=[];
 places.slice(0,32).forEach((a,i)=>{
  const set=new Set(a.urls);
  places.slice(i+1,32).forEach((b,k)=>{
   const n=b.urls.filter(v=>set.has(v)).length;
   if(n&&Math.abs(a.lon-b.lon)>24)pairs.push({i,j:i+k+1,n});
  });
 });
 pairs.sort((a,b)=>b.n-a.n);
 let geo,drag,points=[],arcs=[],w,h,ratio,sw,sh,frame,timer,ms=0,closed=false,ready=false;
 const ctx=map.getContext('2d'),fx=motion.getContext('2d');
 const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
 const X=lon=>w*.5+sw*((lon-4)/360+viewport.x);
 const Y=lat=>h*.485+sh*((14-lat)/148+viewport.y);
 function surface(){
  const transform=new DOMMatrix([sw/360,0,0,-sh/148,X(0),Y(0)]);
  const coast=new Path2D(),borders=new Path2D();
  coast.addPath(geo.coast,transform);borders.addPath(geo.borders,transform);
  ctx.save();
  ctx.lineJoin='round';
  ctx.strokeStyle='#15768627';ctx.lineWidth=6;ctx.stroke(coast);
  ctx.clip(coast,'evenodd');
  ctx.drawImage(geo.surface,X(-180),Y(90),sw,sh*180/148);
  const shade=ctx.createLinearGradient(0,0,0,h);
  shade.addColorStop(0,'#04202f6b');shade.addColorStop(.32,'#126a7618');shade.addColorStop(1,'#03142355');
  ctx.fillStyle=shade;ctx.fillRect(0,0,w,h);
  ctx.lineWidth=.7;ctx.strokeStyle='#7097a578';ctx.stroke(borders);
  ctx.restore();
  ctx.strokeStyle='#4697a7b5';ctx.lineWidth=.7;ctx.stroke(coast);
  const step=viewport.zoom>=3?10:30;
  ctx.lineWidth=.65;ctx.strokeStyle='#34728244';ctx.beginPath();
  for(let lon=-180;lon<=180;lon+=step){ctx.moveTo(X(lon),0);ctx.lineTo(X(lon),h)}
  for(let lat=-80+80%step;lat<=90;lat+=step){ctx.moveTo(0,Y(lat));ctx.lineTo(w,Y(lat))}
  ctx.stroke();
  ctx.fillStyle='#6998a588';ctx.font='10px Consolas,monospace';
  ctx.textAlign='center';
  for(let lon=-150;lon<180;lon+=60){
   const x=X(lon);if(x<26||x>w-26)continue;
   ctx.fillText(Math.abs(lon)+'°'+(lon<0?'W':'E'),x,13);
  }
  ctx.textAlign='left';
  for(let lat=-30;lat<=60;lat+=30){
   const y=Y(lat);if(y<30||y>h-44)continue;
   ctx.fillText(lat?Math.abs(lat)+'°'+(lat<0?'S':'N'):'0°',6,y-4);
  }
 }
 function paint(){
  if(closed||!geo||!map.isConnected)return;
  w=map.clientWidth;h=map.clientHeight;if(!w||!h)return;
  ratio=Math.min(2,devicePixelRatio||1);
  for(const c of [ctx,fx]){
   if(c.canvas.width!==Math.round(w*ratio)||c.canvas.height!==Math.round(h*ratio)){
    c.canvas.width=Math.round(w*ratio);c.canvas.height=Math.round(h*ratio);
   }
   c.setTransform(ratio,0,0,ratio,0,0);c.clearRect(0,0,w,h);
  }
  const z=viewport.zoom;
  sw=Math.min(w*.98,h*2.98)*z;sh=Math.min(h*.94,w*.47)*z;
  const dx=Math.max(0,(1-1/z)/2),dy=dx;
  viewport.x=clamp(viewport.x,-dx,dx);
  viewport.y=clamp(viewport.y,-dy,dy);
  surface();
  points=places.map(p=>({...p,x:X(p.lon),y:Y(p.lat),count:p.urls.length,
    c:legend[p.urls.length>=10?2:p.urls.length>=3?1:0][0],
    r:clamp(2.7+Math.log2(p.urls.length)*.83,2.7,8)*clamp(w/1060,.83,1.4)}));
  arcs=pairs.slice(0,14).map(({i,j,n})=>{
   const a=points[i],b=points[j];
   const cx=(a.x+b.x)/2,cy=Math.max(-h*.09,Math.min(a.y,b.y)-Math.abs(a.x-b.x)*.235);
   ctx.beginPath();ctx.moveTo(a.x,a.y);ctx.quadraticCurveTo(cx,cy,b.x,b.y);
   ctx.strokeStyle=n>1?'#5cf2e8ad':'#53e4df72';ctx.lineWidth=n>1?1.35:1;ctx.stroke();
   return {a,b,cx,cy};
  });
  for(const {x,y,r,c} of points.slice().reverse()){
   const halo=ctx.createRadialGradient(x,y,r,x,y,r*5);
   halo.addColorStop(0,c+'ad');halo.addColorStop(.3,c+'50');halo.addColorStop(1,c+'00');
   ctx.fillStyle=halo;ctx.fillRect(x-r*5,y-r*5,r*10,r*10);
   ctx.strokeStyle=c+'cb';ctx.lineWidth=1;
   ctx.beginPath();ctx.arc(x,y,r*1.86,0,Math.PI*2);ctx.stroke();
   ctx.fillStyle=c;ctx.beginPath();ctx.arc(x,y,r,0,Math.PI*2);ctx.fill();
   ctx.fillStyle='#efffff';ctx.beginPath();ctx.arc(x,y,Math.max(1,r*.39),0,Math.PI*2);ctx.fill();
  }
  labels();
  ready=true;map.dataset.ready='true';
  map.dataset.zoom=z.toFixed(2);
  if(playMap&&!timer)animate(performance.now());
 }
 function labels(){
  const fontSize=clamp(Math.round(w/93),10,14);
  ctx.font='600 '+fontSize+'px Consolas,monospace';ctx.textBaseline='middle';
  const reserved=points.map(({x,y,r})=>[x-r*1.9,y-r*1.9,x+r*1.9,y+r*1.9]);
  reserved.push([0,h-44,245,h],[w-57,h-110,w,h]);
  let placed=0;
  for(const p of points){
   if(placed>=clamp(w/125,4,14)||p.x<0||p.y<0||p.x>w||p.y>h)continue;
   const name=({'United Kingdom':'UK','United States':'US','United Arab Emirates':'UAE'}[p.name]||p.name).toUpperCase();
   const t=name+'  '+p.count;
   const tw=Math.ceil(ctx.measureText(t).width)+12,th=fontSize+9,d=p.r*2+6;
   for(const [dx,dy] of [[-tw/2,d],[d,-th/2],[-tw-d,-th/2],[-tw/2,-th-d]]){
    const x=Math.round(p.x+dx),y=Math.round(p.y+dy);
    if(x<3||x+tw>w-3||y<16||y+th>h-4)continue;
    if(reserved.some(([l,u,r,b])=>x<r+2&&x+tw>l-2&&y<b+2&&y+th>u-2))continue;
    reserved.push([x,y,x+tw,y+th]);p.box=[x,y,x+tw,y+th];
    ctx.fillStyle='#05141beb';ctx.fillRect(x,y,tw,th);
    ctx.strokeStyle=p.c+'75';ctx.lineWidth=.8;ctx.strokeRect(x+.5,y+.5,tw-1,th-1);
    ctx.fillStyle='#d4edef';ctx.fillText(name,x+6,y+th*.5+1);
    ctx.fillStyle=p.c;ctx.fillText(p.count,x+tw-6-ctx.measureText(String(p.count)).width,y+th*.5+1);
    placed++;break;
   }
  }
  ctx.textBaseline='alphabetic';
 }
 function animate(now){
  timer=0;
  if(closed||!playMap||data.config.reduceMotion||!mapVisible||document.hidden||!ready||!points.length||!map.isConnected)return;
  if(now-ms>=48){
   ms=now;fx.clearRect(0,0,w,h);
   fx.save();
   fx.beginPath();fx.rect(0,0,w,h);
   for(const {box} of points)if(box)fx.rect(box[0],box[1],box[2]-box[0],box[3]-box[1]);
   fx.clip('evenodd');
   for(const [i,{a,b,cx,cy}] of arcs.entries()){
    const t=(now/(5600+160*(i%5))+i*.316)%1,u=1-t;
    const x=u*u*a.x+2*u*t*cx+t*t*b.x,y=u*u*a.y+2*u*t*cy+t*t*b.y;
    const glow=fx.createRadialGradient(x,y,0,x,y,6);
    glow.addColorStop(0,'#e2ffff');glow.addColorStop(.3,'#8bfff9ad');glow.addColorStop(1,'#43edec00');
    fx.fillStyle=glow;fx.fillRect(x-6,y-6,12,12);
   }
   for(const [i,p] of points.slice(0,5).entries()){
    const phase=(now/3600+i*.213)%1;
    fx.globalAlpha=.65*(1-phase);fx.strokeStyle=p.c;fx.lineWidth=1.1;
    fx.beginPath();fx.arc(p.x,p.y,p.r*(2+phase*2.8),0,Math.PI*2);fx.stroke();
   }
   fx.restore();
  }
  timer=requestAnimationFrame(animate);
 }
 function repaint(){
  bubble.hidden=true;
  if(!frame)frame=requestAnimationFrame(()=>{frame=0;paint()});
 }
 function scale(factor,x=w/2,y=h/2){
  if(!ready)return;
  const z=viewport.zoom;viewport.zoom=clamp(z*factor,1,6);
  viewport.x+=(x-w*.5)/sw*(z/viewport.zoom-1);
  viewport.y+=(y-h*.485)/sh*(z/viewport.zoom-1);
  repaint();
 }
 function hit(e){
  const x=e.offsetX,y=e.offsetY,d=p=>Math.hypot(x-p.x,y-p.y);
  return points.find(p=>p.box&&x>=p.box[0]&&x<=p.box[2]&&y>=p.box[1]&&y<=p.box[3])||
    points.filter(p=>d(p)<Math.max(10,p.r*2)).sort((a,b)=>d(a)-d(b))[0];
 }
 map.onwheel=e=>{e.preventDefault();scale(e.deltaY<0?1.2:1/1.2,e.offsetX,e.offsetY)};
 map.onpointerdown=e=>{
  if(e.button!==0||!ready)return;
  drag=[e.clientX,e.clientY,viewport.x,viewport.y];map.setPointerCapture(e.pointerId);
 };
 map.onpointermove=e=>{
  if(drag){viewport.x=drag[2]+(e.clientX-drag[0])/sw;viewport.y=drag[3]+(e.clientY-drag[1])/sh;repaint();return}
  const p=hit(e);bubble.hidden=!p;
  map.style.cursor=p?'pointer':viewport.zoom>1?'grab':'default';
  if(p){
   bubble.textContent=p.name+' · '+p.count+(p.count===1?' story':' stories');
   bubble.style.left=clamp(e.offsetX+10,4,w-bubble.offsetWidth-6)+'px';
   bubble.style.top=clamp(e.offsetY-37,4,h-40)+'px';
  }
 };
 map.onpointerup=e=>{
  const p=hit(e),clicked=drag&&Math.hypot(e.clientX-drag[0],e.clientY-drag[1])<5;
  drag=null;if(p&&clicked)navigate('feed',{location:p.name,range});
 };
 map.onpointerleave=()=>bubble.hidden=true;map.onpointercancel=()=>drag=null;
 contextual(map,e=>{
  const p=hit(e);
  return [...(p?[{heading:p.name},choice('View coverage','feed',()=>navigate('feed',{location:p.name,range})),
     ...termActions(p.name).slice(1,3),null]:[]),
   choice('Locations mentioned','globe',list),
   choice(state.mapOnly?'Restore dashboard':'Expand map','full',()=>expand.click()),
   choice(playMap?'Pause motion':'Play motion',playMap?'pause':'play',()=>pause.click()),
   choice('Reset map','aim',()=>controls.lastChild.click())];
 });
 const resize=new ResizeObserver(repaint);
 const wake=()=>{if(!document.hidden&&!timer)repaint()};
 syncMotion=()=>{
  if(mapVisible)wake();
  else{cancelAnimationFrame(timer);timer=0}
 };
 document.addEventListener('visibilitychange',wake);
 disposeMap=()=>{
  closed=true;cancelAnimationFrame(frame);cancelAnimationFrame(timer);resize.disconnect();
  document.removeEventListener('visibilitychange',wake);disposeMap=syncMotion=()=>{};
 };
 geography.then(g=>{
  if(closed)return;
  if(!g){area.append(div('no-locations','Map data unavailable'));return}
  geo=g;resize.observe(map);paint();
 });
 return panel;
}
