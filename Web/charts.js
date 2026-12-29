'use strict';
const land=fetch('land.json').then(r=>r.json());
let gradientId=0;
function buckets(items,n=14,duration=7){
 const v=Array(n).fill(0);
 for(const i of items){const x=n-1-Math.floor(age(i.story.published)/day/duration*n);if(x>=0)v[x]++}
 return v;
}
function spark(values,c,compact=false){
 const id='glow'+(++gradientId),w=150,h=45,peak=Math.max(1,...values);
 const p=values.map((v,i)=>[2+i*(w-6)/(values.length-1),h-4-(h-10)*v/peak]);
 let d='M'+p[0];
 for(let i=1;i<p.length;i++){
  const [x,y]=p[i],[px,py]=p[i-1],a=(x-px)*.4;
  d+='C'+[px+a,py,x-a,y,x,y].join(' ');
 }
 const grad=svg('linearGradient',{id,x1:0,y1:0,x2:0,y2:1},
 svg('stop',{offset:0,'stop-color':c,'stop-opacity':.32}),svg('stop',{offset:1,'stop-color':c,'stop-opacity':.01}));
 return svg('svg',{class:compact?'spark mini':'spark',viewBox:'0 0 150 45',preserveAspectRatio:'none'},
 svg('defs',{},grad),svg('path',{d:d+'L146 45H2Z',fill:'url(#'+id+')'}),
 svg('path',{d,stroke:c,'stroke-width':compact?1.6:1.9,'vector-effect':'non-scaling-stroke',fill:'none'}),
 svg('circle',{cx:146,cy:p.at(-1)[1],r:3,fill:c}));
}

function worldPanel(){
 const range=state.mapRange,items=data.result.items.filter(i=>age(i.story.published)<range*day);
 const places=locateStories(items),map=el('canvas','world'),bubble=div('map-tip');
 const area=div('map-body',map,bubble);
 const panel=div('panel map',panelHead('globe','Global coverage',
  hint(small(places.length+' locations'),'Country and region mentions in titles and summaries'),
  tabs([[1,'24H'],[7,'7D'],[30,'30D']],range,v=>{state.mapRange=v;render()})),area);
 const legend=[['#47dbeb','1–2'],['#ffbd61','3–9'],['#ff747d','10+']];
 area.append(div('legend',span('','Mentions'),legend.map(([c,t])=>row(color(span('dot'),c),t))));
 let zoom=1,ox=0,oy=0,drag=null,points=[],geo;
 const controls=div('map-zoom',tool('plus','Zoom in',()=>scale(1.5)),tool('min','Zoom out',()=>scale(.66)),
 tool('full','Reset map',()=>{zoom=1;ox=oy=0;paint()}));
 area.append(controls);
 const scale=n=>{zoom=Math.max(1,Math.min(6,zoom*n));paint()};
 let observer;
 function paint(){
  if(!map.isConnected){observer?.disconnect();return}
  const w=map.clientWidth,h=map.clientHeight;
  if(!geo||!w||!h)return;
  const ratio=window.devicePixelRatio||1;
  map.width=w*ratio;map.height=h*ratio;
  const ctx=map.getContext('2d');ctx.scale(ratio,ratio);
  const sw=Math.min(w*.98,h*2.86)*zoom,sh=Math.min(h*.94,w*.46)*zoom;
  ox=Math.max(-w*(zoom-1)/2,Math.min(w*(zoom-1)/2,ox));
  oy=Math.max(-h*(zoom-1)/2,Math.min(h*(zoom-1)/2,oy));
  const X=lon=>w*.5+ox+sw*(lon-5)/360,Y=lat=>h*.48+oy-sh*(lat-14)/148;
  ctx.lineWidth=.65;ctx.strokeStyle='#26435560';
  for(let i=-180;i<=180;i+=30){ctx.beginPath();ctx.moveTo(X(i),0);ctx.lineTo(X(i),h);ctx.stroke()}
  for(let i=-60;i<=90;i+=30){ctx.beginPath();ctx.moveTo(0,Y(i));ctx.lineTo(w,Y(i));ctx.stroke()}
  const mask=new Path2D();
  for(const {geometry} of geo.features){
   for(const ring of geometry.coordinates){
    if(ring[0][1]<-60)continue;
    ring.forEach(([lon,lat],j)=>j?mask.lineTo(X(lon),Y(lat)):mask.moveTo(X(lon),Y(lat)));
    mask.closePath();
   }
  }
  ctx.fillStyle='#152a3b';ctx.fill(mask);
  ctx.strokeStyle='#40607a99';ctx.stroke(mask);
  ctx.save();ctx.clip(mask);
  const density=Math.max(3.2,Math.min(5,w/220));
  ctx.fillStyle='#395a72';ctx.beginPath();
  for(let x=1;x<w;x+=density)for(let y=1;y<h;y+=density){
   ctx.moveTo(x+1.3,y);ctx.arc(x,y,density*.318,0,Math.PI*2);
  }
  ctx.fill();ctx.restore();
  points=places.map(p=>({...p,x:X(p.lon),y:Y(p.lat),count:p.urls.length,
    c:legend[p.urls.length>=10?2:p.urls.length>=3?1:0][0]}));
  // Arcs join places named together in at least one article.
  const links=[];
  points.slice(0,24).forEach((a,i)=>{
    const set=new Set(a.urls);
    for(const b of points.slice(i+1,24)){
     const n=b.urls.filter(v=>set.has(v)).length;
     if(n&&Math.abs(a.x-b.x)>sw*.09)links.push({a,b,n});
    }
  });
  for(const {a,b} of links.sort((a,b)=>b.n-a.n).slice(0,11)){
   const y=Math.max(-h*.08,Math.min(a.y,b.y)-Math.abs(a.x-b.x)*.21);
   ctx.beginPath();ctx.moveTo(a.x,a.y);ctx.quadraticCurveTo((a.x+b.x)*.5,y,b.x,b.y);
   ctx.strokeStyle='#45dcdd72';ctx.lineWidth=1;ctx.stroke();
  }
  for(const {x,y,count,c} of points.slice().reverse()){
   const r=Math.min(7,2.4+Math.log2(count)*.85);
   const halo=ctx.createRadialGradient(x,y,r,x,y,r*4);
   halo.addColorStop(0,c+'63');halo.addColorStop(1,c+'00');
   ctx.fillStyle=halo;ctx.fillRect(x-r*4,y-r*4,r*8,r*8);
   ctx.strokeStyle=c+'8d';ctx.lineWidth=1;
   ctx.beginPath();ctx.arc(x,y,r*1.95,0,Math.PI*2);ctx.stroke();
   ctx.fillStyle=c;ctx.beginPath();ctx.arc(x,y,r,0,Math.PI*2);ctx.fill();
   ctx.fillStyle='#fff9';ctx.beginPath();ctx.arc(x,y,r*.36,0,Math.PI*2);ctx.fill();
  }
 }
 function hit(e){
  const d=p=>Math.hypot(e.offsetX-p.x,e.offsetY-p.y);
  return points.filter(p=>d(p)<12).sort((a,b)=>d(a)-d(b))[0];
 }
 map.onpointerdown=e=>{drag=[e.clientX,e.clientY,ox,oy];map.setPointerCapture(e.pointerId)};
 map.onpointermove=e=>{
  if(drag){ox=drag[2]+e.clientX-drag[0];oy=drag[3]+e.clientY-drag[1];bubble.hidden=true;paint();return}
  const p=hit(e);bubble.hidden=!p;
  map.style.cursor=p?'pointer':zoom>1?'grab':'default';
  if(p){bubble.textContent=p.name+' · '+p.count+(p.count===1?' story':' stories');
   bubble.style.left=Math.max(4,Math.min(map.clientWidth-bubble.offsetWidth-5,p.x+8))+'px';
   bubble.style.top=Math.max(5,p.y-35)+'px'}
 };
 map.onpointerup=e=>{
  const p=hit(e),clicked=drag&&Math.hypot(e.clientX-drag[0],e.clientY-drag[1])<5;
  drag=null;if(p&&clicked)navigate('feed',{location:p.name,range});
 };
 map.onpointerleave=()=>bubble.hidden=true;map.onpointercancel=()=>drag=null;
 bubble.hidden=true;
 land.then(g=>{geo=g;observer=new ResizeObserver(paint);observer.observe(map);paint()});
 panel.title='Locations mentioned in reporting. Lines connect places mentioned in the same story.';
 return panel;
}

function fieldChart(items){
 const counts=new Map();
 for(const i of items){const g=groupOf(i);counts.set(g,(counts.get(g)||0)+1)}
 const entries=[...counts.entries()].sort((a,b)=>b[1]-a[1]);
 const chart=svg('svg',{viewBox:'0 0 140 140',class:'ring'});
 let position=0;
 for(const [g,count] of entries){
  const amount=count/items.length*100;
  const arc=svg('circle',{cx:70,cy:70,r:58,fill:'none',stroke:groupColor(g),'stroke-width':13,pathLength:100,
   'stroke-dasharray':Math.max(.2,amount-.42)+' 100','stroke-dashoffset':-position,transform:'rotate(-90 70 70)'});
  arc.append(svg('title',{},g+' · '+count));chart.append(action(arc,()=>navigate('feed',{group:g,range:7})));position+=amount;
 }
 chart.append(svg('text',{x:70,y:73,'text-anchor':'middle',fill:'#f1f6fc','font-size':27,'font-weight':600},num(items.length)),
  svg('text',{x:70,y:91,'text-anchor':'middle',fill:'#90a4bc','font-size':11},'Stories'));
 return div('panel field-chart',panelHead('layers','Field distribution',small('7 days')),div('ring-body',chart,
  div('ring-list',entries.map(([g,n])=>action(el('button','row',color(span('dot'),groupColor(g)),span('clip',g),fill(),span('num',num(n))),
   ()=>navigate('feed',{group:g,range:7}))))));
}
