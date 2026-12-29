'use strict';
// Draw the preview and the exported image from the same local coverage.
const reportOptions={kind:'topics',name:'',query:'',range:'7',currency:'',category:0};
const reportKinds=[['topics','Trending topics'],['news','Top news'],['hardware','Hardware news'],
 ['awards','Contracts & awards'],['saved','Favorite stories']];
function reportRows(){
 const {kind,range,query,currency}=reportOptions;
 const match=t=>t.toLowerCase().includes(query.toLowerCase().trim());
 const items=data.result.items.filter(i=>!+range||age(i.story.published)<day*(+range));
 if(kind==='topics')return data.result.trends.filter(t=>match(t.name)).slice(0,5).map(t=>{
  const links=data.week.filter(i=>i.terms.includes(t.name));
  return {name:t.name,detail:t.publishers+' publishers  ·  '+[...new Set(links.map(i=>i.story.publisher))].slice(0,3).join(', '),
   metric:num(t.recent),unit:'Stories',label:t.name.slice(0,2).toUpperCase(),
   open:()=>navigate('feed',{term:t.name,range:7})};
 });
 let filtered=items.filter(i=>match([i.story.title,i.story.summary,i.story.publisher,...i.terms].join(' ')));
 if(kind==='hardware')filtered=filtered.filter(isHardware);
 if(kind==='saved')filtered=filtered.filter(i=>i.story.saved);
 if(kind==='category'){
  const c=groupById(reportOptions.category);
  filtered=c?filtered.filter(i=>categoryContains(c,i.story.url)):[];
 }
 if(kind==='awards')filtered=filtered.filter(i=>i.topics.includes('Contracts & procurement')||
  /\b(contracts?|procurements?|tenders?|awarded|procures?)\b|\bawards?\b.*[$€£]/i.test(i.story.title));
 const rows=filtered.map(i=>{
  const s=i.story;
  const record={item:i,name:s.title,detail:s.publisher+'  ·  '+stamp(s.published).split(',').slice(0,2).join(','),
   metric:String(i.score),unit:'News score',label:s.publisher.slice(0,2).toUpperCase(),open:()=>showStory(s.url)};
  if(kind==='awards'){
   const m=s.title.match(/([$£€])\s*([\d,]+(?:\.\d+)?)\s*(trillion|billion|million|thousand|bn|[tbmk])?\b/i);
   if(m){
    const power=({k:3,thousand:3,m:6,million:6,b:9,bn:9,billion:9,t:12,trillion:12})[m[3]?.toLowerCase()]||0;
    record.amount=Number(m[2].replaceAll(',',''))*10**power;
    record.symbol=m[1];record.unit='Headline amount';
    record.metric=m[1]+Intl.NumberFormat('en-US',{notation:'compact',maximumFractionDigits:2}).format(record.amount);
   }
  }
  return record;
 });
 return (kind==='awards'&&currency?rows.filter(r=>r.symbol===currency).sort((a,b)=>b.amount-a.amount):rows).slice(0,5);
}
function reportPage(){
 const o=reportOptions,topics=o.kind==='topics',awards=o.kind==='awards';
 const kinds=library.categories.length?[...reportKinds,['category','User category']]:reportKinds;
 if(o.kind==='category'&&!library.categories.length){o.kind='news';return reportPage()}
 if(!groupById(o.category))o.category=library.categories[0]?.id||0;
 const heading=input('Custom report title',o.name,85),filter=input(topics?'Filter by topic':'Filter by phrase or publisher',o.query,80);
 const img=el('canvas','poster'),links=div('stack report-links'),preview=div('paper',img);
 const save=btn('Export PNG','download',()=>send('png',{base64:img.toDataURL('image/png').split(',')[1]}),'primary');
 const controls=div('panel padded stack',row(icon('reports'),title('Report builder')),label('Report type'),
  select(kinds,o.kind,v=>{o.kind=v;o.name=o.query=o.currency='';o.range=['awards','saved','category'].includes(v)?'0':'7';render()}),
  o.kind==='category'?select(library.categories.map(c=>[c.id,c.name]),o.category,v=>{o.category=+v;draw()}):null,
  awards?select([['','Sort by relevance'],['$','Headline amount · $'],['€','Headline amount · €'],['£','Headline amount · £']],o.currency,v=>{o.currency=v;draw()}):null,
  !topics?select([[1,'Last 24 hours'],[7,'Last 7 days'],[30,'Last 30 days'],[0,'All indexed stories']],o.range,v=>{o.range=v;draw()}):null,
  label('Content'),filter,heading,
  small(topics?'Ranked by momentum over the last seven days. Story totals overlap when an article mentions multiple topics.':
    awards?'Amounts are the first price in each headline and may refer to ceilings or estimates. Check the linked sources before sharing. Amount sorting matches currency symbols only.':
    'Ranked by your local news score. Articles and their claims come from the listed publishers.'),save,el('hr'),title('Review sources',3),links);
 function draw(){
  const rows=reportRows();
  const kind=o.kind==='category'?groupById(o.category).name:kinds.find(k=>k[0]===o.kind)[1];
  save.disabled=!rows.length;
  links.replaceChildren(...rows.map((r,i)=>{
   const b=btn((i+1)+'.  '+r.name,null,r.open,'text-btn');
   return r.item?storyTarget(b,r.item):keywordTarget(b,r.name);
  }));
  contextual(img,e=>{
   const y=e.offsetY/img.clientHeight*img.height/2-248;
   const r=y>=0&&y%151<136?rows[Math.floor(y/151)]:null;
   return [{heading:'Top 5 report'},choice('Export PNG…','download',()=>save.click()),
    ...(r?[null,...(r.item?storyActions(r.item,e):termActions(r.name))]:[])];
  });
  if(!rows.length){
   preview.replaceChildren(blank('No matching stories','Change the report type, date range or phrase to see more results.'));
   return;
  }
  preview.replaceChildren(img);
  const duration=topics?'7 DAYS':o.range==='1'?'24 HOURS':+o.range?o.range+' DAYS':'ALL TIME';
  const date=new Date().toLocaleDateString('en-US',{month:'short',day:'numeric',year:'numeric'}).toUpperCase();
  const heading=o.name.trim()||('Top '+rows.length+' '+(topics?'Trending Topics in Technology & Security':kind==='Top news'?'News Stories':kind));
  drawPoster(img,rows,heading,duration,date,topics?'Ranked by topic momentum':awards&&o.currency?'Ranked by reported headline amount':'Ranked by news score');
 }
 heading.oninput=()=>{o.name=heading.value;draw()};
 filter.oninput=()=>{o.query=filter.value;draw()};
 draw();
 return div('report-layout',preview,controls);
}

function drawPoster(canvas,rows,heading,duration,date,rank){
 const w=850,h=337+rows.length*151,ink='#1b232b',muted='#4e5756',accents=['#294f61','#cf653f','#38765e','#375f73','#cb642e'];
 canvas.width=2*w;canvas.height=2*h;
 const c=canvas.getContext('2d');c.scale(2,2);
 const face=(font,size,weight=600)=>{c.font=weight+' '+size+'px '+font};
 const text=(str,x,y,tone=ink,align='left')=>{c.fillStyle=tone;c.textAlign=align;c.fillText(str,x,y)};
 const box=(x,y,a,b,color,radius=0)=>{c.beginPath();c.roundRect(x,y,a,b,radius);c.fillStyle=color;c.fill()};
 function wrap(value,width,limit){
  const lines=[];let line='';
  const words=value.trim().split(/\s+/);
  for(const word of words){
   const next=line?line+' '+word:word;
   if(line&&c.measureText(next).width>width){lines.push(line);line=word}else line=next;
  }
  if(line)lines.push(line);
  return lines.map((s,i)=>{
   const dots=lines.length>limit&&i===limit-1;
   if(!dots&&c.measureText(s).width<=width)return s;
   while(s&&c.measureText(s+'…').width>width)s=s.slice(0,-1);
   return s+'…';
  });
 }
 box(0,0,w,h,'#f9f4e8');
 c.beginPath();c.arc(842,226,255,0,7);c.fillStyle='#f6eede';c.fill();
 box(40,44,10,10,accents[1]);face('Segoe UI',14,700);text('SIGNALWATCH    /    '+duration,62,55);
 text(date,810,55,accents[1],'right');box(40,72,770,1.4,'#ddcfbb');
 let size=53,lines;
 do{face('Georgia',size--,700);lines=wrap(heading,763,3)}while(size>32&&(lines.length>3||lines.length*(size+6)>159));
 const start=168-(lines.length-1)*(size+7)/2+size*.26;
 box(37,start+lines.slice(0,3).length*(size+7)-size-15,Math.min(258,c.measureText(lines.at(-1)).width),16,'#ffcf75',4);
 lines.slice(0,3).forEach((s,j)=>text(s,40,start+j*(size+7)));
 rows.forEach((r,j)=>{
  const y=248+j*151,a=accents[j];
  box(40,y,770,136,'#dcd0bf',14);box(41.5,y+1.5,767,133,'#fffdf7',13);
  box(40,y,770,11,a,[14,14,0,0]);face('Segoe UI',27,750);text('#'+(j+1),64,y+83,a);
  box(120,y+45,55,55,a,14);face('Segoe UI',21,700);text(r.label,147.5,y+80,'#fff','center');
  face('Segoe UI',21,700);const titleLines=wrap(r.name,429,3).slice(0,3);
  const base=y+68-12*(titleLines.length-1);
  titleLines.forEach((line,k)=>text(line,196,base+k*24));
  face('Segoe UI',14.5,450);text(wrap(r.detail,434,1)[0],196,base+24*titleLines.length,muted);
  face('Segoe UI',29,750);if(c.measureText(r.metric).width>145)face('Segoe UI',23,700);
  text(r.metric,787,y+73,ink,'right');face('Segoe UI',14,500);text(r.unit,787,y+96,muted,'right');
 });
 box(40,h-72,770,1,'#d6cab7');box(40,h-52,14,14,accents[1]);
 face('Segoe UI',14,500);text(rank,64,h-40,muted);
 text('SignalWatch  /  News intelligence',810,h-40,muted,'right');
}
