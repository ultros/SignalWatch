'use strict';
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
 return svg('svg',{class:compact?'spark mini':'spark',viewBox:'0 0 150 45',preserveAspectRatio:'none',
 'data-description':'Coverage, oldest to newest · '+values.join(', ')},
 svg('defs',{},grad),svg('path',{d:d+'L146 45H2Z',fill:'url(#'+id+')'}),
 svg('path',{d,stroke:c,'stroke-width':compact?1.6:1.9,'vector-effect':'non-scaling-stroke',fill:'none'}),
 svg('circle',{cx:146,cy:p.at(-1)[1],r:3,fill:c}));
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
  arc.append(svg('title',{},g+' · '+count));chart.append(keywordTarget(action(arc,()=>navigate('feed',{group:g,range:7})),g));position+=amount;
 }
 chart.append(svg('text',{x:70,y:73,'text-anchor':'middle',fill:'#f1f6fc','font-size':27,'font-weight':600},num(items.length)),
  svg('text',{x:70,y:91,'text-anchor':'middle',fill:'#90a4bc','font-size':11},'Stories'));
 return div('panel field-chart',panelHead('layers','Field distribution',small('7 days')),div('ring-body',chart,
  div('ring-list',entries.map(([g,n])=>keywordTarget(action(el('button','row',color(span('dot'),groupColor(g)),span('clip',g),fill(),span('num',num(n))),
   ()=>navigate('feed',{group:g,range:7})),g)))));
}
