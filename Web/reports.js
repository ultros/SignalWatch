'use strict';
// Draw the preview and the exported image from the same local coverage or session draft.
const reportOptions={kind:'topics',name:'',query:'',range:'7',currency:'',category:0};
const reportKinds=[['topics','Trending topics'],['news','Top news'],['hardware','Hardware news'],
 ['awards','Contracts & awards'],['saved','Favorite stories'],['custom','Custom ranking']];
const reportDraft={name:'',subject:'',rows:[]};
const reportPrices=[['','Sort by relevance'],['$','Amount · $ (unspecified)'],['USD','Amount · US dollars'],
 ['€','Amount · euros'],['£','Amount · pounds sterling']];
const reportScale={thousand:3,k:3,million:6,mn:6,mln:6,mil:6,m:6,billion:9,bn:9,bln:9,bil:9,b:9,trillion:12,tn:12,t:12};

// Use a single amount adjacent to an award or procurement phrase. Leave incomplete
// figures, ranges, conversions and competing prices for source review.
function reportPrice(title){
 const text=title.replace(/\s+/g,' ').trim();
 const currency=s=>/^(?:us|u\.s)/i.test(s)?'USD':/^(?:£|gbp|pound)/i.test(s)?'£':
  /^(?:€|eur)/i.test(s)?'€':'$';
 let found;
 for(const n of text.matchAll(/(\d+(?:[.,]\d+)*)(?:\s*[-‑]?\s*(thousand|million|billion|trillion|mln|mil|bln|bil|mn|bn|tn|[kmbt])\b)?/gi)){
  const left=text.slice(0,n.index),right=text.slice(n.index+n[0].length);
  const pre=left.match(/(\bU\.?S\.?\s*\$|\bUSD|\bGBP|\bEUR|[$€£])\s*$/i);
  const post=right.match(/^\s*((?:U\.?S\.?\s+)?dollars?|pounds?(?: sterling)?|euros?|USD|GBP|EUR)\b/i);
  if(!pre&&!post)continue;
  if(found||!/^(?:\d+|\d{1,3}(?:,\d{3})+)(?:\.\d+)?$/.test(n[1])||(!n[2]&&/\.\d{3,}$/.test(n[1])))return;
  const a=pre&&currency(pre[1]),b=post&&currency(post[1]);
  if(a&&b&&a!==b&&!(a==='$'&&b==='USD'))return;
  const symbol=b||a,before=left.slice(0,pre?.index??left.length),after=right.slice(post?.[0].length||0);
  if(/[\p{L}\d._]$|(?:\d[\d,.]*\s*(?:[-–—]|to|and|or)|\bminus|-)\s*$/iu.test(before)||
    /^(?:[\p{L}\d%]|[.,]\s*\d|\s*(?:[-–—]|to|and|or)?\s*\d|\s*(?:\/|per\b|each\b|annually\b|crore|lakh|mio|mm\b|bn\b|millions\b|billions\b|trillions\b|thousands\b))/iu.test(after))return;
  const other=before+' '+after;
  if(/[$£€¥₹]|\b(?:USD|EUR|GBP|CAD|AUD|NZD|HKD|SGD|MXN|JPY|INR|BRL|CNY|CHF|ZAR|AED|SAR|dollars?|euros?|pounds?)\b|\d\s*(?:[kmbt]|million|billion|trillion|thousand|bn|mn)\b/i.test(other))return;
  if(symbol==='$'&&/\b(?:AU|NZ|CA|HK|SG|NT|C|R|Canadian|Australian|Hong Kong|New Zealand|Singapore|Taiwan|Brazilian)\s*$/i.test(before))return;
  if(/\b(?:per (?:year|month|unit|share)|annual(?:ly)?|monthly|unit price|shares?|revenue|sales|profits?|budget|valuation|funding round|savings|fine|penalty|plus options)\b/i.test(other))return;
  const qualifier=before.match(/\b(up to|as much as|at most|maximum(?: of)?|not to exceed|no more than|at least|more than|less than|over|under|nearly|about|around|approximately|approx\.?|estimated(?: at)?|from)\s*$/i);
  const prior=before.slice(0,qualifier?.index??before.length);
  const precedes=/\b(?:contracts?|procurements?|tenders?|framework agreements?|supply agreements?|awards?|awarded)(?:\s+(?:worth|for|valued|at|of|totalling|totaling|is|a|an|the|value|ceiling|cap|capped|issued|total|maximum|to|exceed)){0,6}[\s:,-]*$/i;
  const follows=/^[\s-]*(?:(?!(?:after|before|due|in|for|of|and|or|from|to|over|under|ahead|on|as|with|near|if|when)\b)[\p{L}&]+[\s-]+){0,4}(?:contracts?|procurements?|tenders?|framework agreements?|supply agreements?|awards?)\b/iu;
  if(!precedes.test(prior)&&!follows.test(after))return;
  let limit=qualifier?.[1]||'';
  if(/^(?:up to|as much as|at most|maximum|not to exceed|no more than)/i.test(limit)||
    /\b(?:ceiling|capped at|cap of|maximum value)\b/i.test(other))limit='Up to';
  else if(/^(?:approx|estimated|around|about)/i.test(limit))limit='About';
  else if(limit)limit=limit[0].toUpperCase()+limit.slice(1).toLowerCase();
  else if(/\b(?:up to|maximum|minimum|not exceeding|at least|more than|less than|estimate[ds]?|around|nearly|about|approximately)\b|[~+<>≈]/i.test(other))return;
  const power=reportScale[n[2]?.toLowerCase()]||0;
  const amount=Number(n[1].replaceAll(',',''))*10**power;
  if(!(amount>0)||!Number.isSafeInteger(Math.round(amount*100)))return;
  const cents=Math.round(amount*100);
  if(!cents||Math.abs(amount*100-cents)>.01)return;
  // Only abbreviate when the numeric value can be preserved exactly.
  const [scale,suffix]=[[1e12,'T'],[1e9,'B'],[1e6,'M'],[1e3,'K']].find(([s])=>amount>=s&&amount<1000*s&&cents%(s/10)===0)||[1,''];
  const figure=(cents/100/scale).toLocaleString('en-US',{maximumFractionDigits:3})+suffix;
  const metric=(limit?limit+' ':'')+(symbol==='USD'?'US$':symbol)+figure;
  found={symbol,amount:cents/100,metric,unit:'Headline figure'};
 }
 return found;
}

function reportRows(){
 const {kind,range,query,currency}=reportOptions;
 if(kind==='custom')return reportDraft.rows;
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
 const prices=new Map();
 if(kind==='awards'){
  const seen=new Set();
  filtered=filtered.filter(i=>{
   const headline=i.story.title;
   const procurement=i.topics.includes('Contracts & procurement')||/\b(contracts?|procurements?|tenders?|awarded|procures?)\b/i.test(headline);
   if(!procurement&&!/\bawards?\b/i.test(headline))return false;
   const price=reportPrice(headline);
   if((!procurement&&!price)||(currency&&price?.symbol!==currency))return false;
   const key=headline.trim().replace(/\s+/g,' ').toLowerCase();
   if(seen.has(key))return false;
   seen.add(key);prices.set(i,price);return true;
  });
  if(currency)filtered.sort((a,b)=>prices.get(b).amount-prices.get(a).amount);
 }
 return filtered.slice(0,5).map(i=>{
  const s=i.story;
  const record={item:i,name:s.title,detail:s.publisher+'  ·  '+stamp(s.published).split(',').slice(0,2).join(','),
   metric:String(i.score),unit:'News score',label:s.publisher.slice(0,2).toUpperCase(),open:()=>showStory(s.url)};
  if(kind==='awards'){
   Object.assign(record,prices.get(i)||{metric:'—',unit:'Check source'});
  }
  return record;
 });
}

// Copy text and local story references only. A draft stays independent of the live feed.
function startReportDraft(heading,subject,rows){
 const start=()=>{
  reportDraft.name=heading;reportDraft.subject=subject;
  reportDraft.rows=rows.slice(0,5).map(r=>({
   name:r.name,detail:r.detail,metric:r.metric==='—'?'':r.metric,unit:r.metric==='—'?'':r.unit,
   label:r.label,source:r.item?.story.url,term:r.item?null:r.name,reviewed:false,asOf:r.item?.story.changedAt
  }));
  reportOptions.kind='custom';
  closeDialog();render();
 };
 if(!reportDraft.rows.length&&!reportDraft.name){start();return}
 modal(title('Replace your custom ranking?'),muted('This replaces the current draft. Export it first if you want to keep a copy.'),
  row(btn('Cancel',null,closeDialog),fill(),btn('Replace draft','reports',start,'primary')));
}
function editReportRow(index){
 const rows=reportDraft.rows,r=rows[index]||{};
 if(index<0||index>rows.length||index>=5)return;
 const fields=[
  ['name','Name or organization','Name shown on the poster',130],
  ['detail','Source and details','Publisher · date · description',160],
  ['metric','Figure','e.g. Up to €12M',26],
  ['unit','Figure label','e.g. Contract ceiling',26]
 ];
 const inputs=fields.map(([key,,placeholder,max])=>input(placeholder,r[key]||'',max));
 function confirm(){
  const edited={...r,reviewed:true};
  for(let j=0;j<fields.length;j++){
   const [key,caption,,max]=fields[j];
   const value=inputs[j].value.replace(/[\u0000-\u001f\u007f\u202a-\u202e\u2066-\u2069]/g,'').trim();
   if(!value||value.length>max){
    toast(caption+' needs 1 to '+max+' characters.');inputs[j].focus();return;
   }
   edited[key]=value;
  }
  edited.label=[...edited.name.toUpperCase()].slice(0,2).join('');
  if(edited.source)edited.asOf=data.byUrl.get(edited.source)?.story.changedAt;
  rows[index]=edited;closeDialog();render();
 }
 modal(title((rows[index]?'Review':'Add')+' row #'+(index+1)),
  small('Check the figure against your source. Include estimates or limits in the figure field.'),
  ...fields.flatMap(([,caption],j)=>[label(caption),inputs[j]]),
  row(btn('Cancel',null,closeDialog),fill(),btn('Confirm row','check',confirm,'primary')));
 inputs[0].focus();
}
function reportRowTools(r,index){
 const rows=reportDraft.rows;
 const move=select(rows.map((_,j)=>[j,'#'+(j+1)]),index,to=>{
  rows.splice(+to,0,rows.splice(index,1)[0]);render();
 });
 move.setAttribute('aria-label','Move row '+(index+1)+' to rank');
 const edit=()=>editReportRow(index);
 const remove=()=>modal(title('Remove row #'+(index+1)+'?'),muted(r.name),
  row(btn('Cancel',null,closeDialog),fill(),btn('Remove','trash',()=>{rows.splice(index,1);closeDialog();render()},'primary')));
 const source=r.source&&data.byUrl.has(r.source)?()=>showStory(r.source):
  r.term?()=>navigate('feed',{term:r.term,range:7}):null;
 const item=row(span('',move),hint(btn(r.name,null,edit,'text-btn clip'),'Edit row '+(index+1)),fill(),
  source?tool('feed','Review original source',source):null,tool('trash','Remove row '+(index+1),remove));
 return contextual(stack(item,small(r.reviewed?'Confirmed · '+r.metric+' · '+r.unit:'Select the name to review this row')),
  ()=>[{heading:'Row #'+(index+1)},choice('Edit row…','reports',edit),
   ...(source?[choice('Review original source','feed',source)]:[]),choice('Remove row…','trash',remove)]);
}

function reportPage(){
 const o=reportOptions,topics=o.kind==='topics',awards=o.kind==='awards',custom=o.kind==='custom';
 const kinds=library.categories.length?[...reportKinds,['category','User category']]:reportKinds;
 if(o.kind==='category'&&!library.categories.length){o.kind='news';return reportPage()}
 if(!groupById(o.category))o.category=library.categories[0]?.id||0;
 const heading=input('Custom report title',custom?reportDraft.name:o.name,85),filter=input(topics?'Filter by topic':'Filter by phrase or publisher',o.query,80);
 const img=el('canvas','poster'),links=div('stack report-links'),preview=div('paper',img);
 const save=btn('Export PNG','download',()=>send('png',{base64:img.toDataURL('image/png').split(',')[1]}),'primary');
 let subject='',rows=[];
 const customize=btn('Edit as custom ranking','reports',()=>startReportDraft(heading.value.trim(),subject,rows));
 for(const r of reportDraft.rows){
  const changed=r.source&&data.byUrl.get(r.source)?.story.changedAt;
  if(changed&&changed!==r.asOf){r.reviewed=false;r.asOf=changed;r.revised=true}
 }
 const pending=reportDraft.rows.filter(r=>!r.reviewed).length;
 const controls=div('panel padded stack',row(icon('reports'),title('Report builder')),label('Report type'),
  select(kinds,o.kind,v=>{o.kind=v;o.name=o.query=o.currency='';o.range=['awards','saved','category'].includes(v)?'0':'7';render()}),
  o.kind==='category'?select(library.categories.map(c=>[c.id,c.name]),o.category,v=>{o.category=+v;draw()}):null,
  awards?select(reportPrices,o.currency,v=>{o.currency=v;draw()}):null,
  !topics&&!custom?select([[1,'Last 24 hours'],[7,'Last 7 days'],[30,'Last 30 days'],[0,'All indexed stories']],o.range,v=>{o.range=v;draw()}):null,
  custom?null:label('Content'),custom?null:filter,label('Report title'),heading,
  small(custom?'Use the rank menu to reorder rows. Drafts stay in this session until you exit SignalWatch.':
    topics?'Ranked by momentum over the last seven days. Story totals overlap when an article mentions multiple topics.':
    awards?'Amount sorting uses a single headline figure tied to the award. Bare $ signs are grouped separately and may refer to different currencies. Check the source for limits and final values.':
    'Ranked by your local news score. Articles and their claims come from the listed publishers.'),
  custom&&pending?small('Confirm '+pending+' imported '+(pending===1?'row':'rows')+' to enable export.'):null,
  save,!custom?customize:null,el('hr'),
  custom?row(title('Ranked rows',3),fill(),small(reportDraft.rows.length+' / 5')):title('Review sources',3),links,
  custom&&reportDraft.rows.length<5?btn('Add row','plus',()=>editReportRow(reportDraft.rows.length)):null);
 function draw(reload=true){
  if(reload)rows=reportRows();
  const kind=o.kind==='category'?groupById(o.category).name:kinds.find(k=>k[0]===o.kind)[1];
  save.disabled=!rows.length||custom&&pending>0;
  customize.disabled=!rows.length;
  links.replaceChildren(...rows.map(custom?reportRowTools:(r,i)=>{
   const flag=r.item?.story?.revision;
   const b=btn((i+1)+'.  '+(flag?'['+flag+'] ':'')+r.name,null,r.open,'text-btn');
   return r.item?storyTarget(b,r.item):keywordTarget(b,r.name);
  }));
  contextual(img,e=>{
   const y=e.offsetY/img.clientHeight*img.height/2-248;
   const index=Math.floor(y/151),r=y>=0&&y%151<136?rows[index]:null;
   return [{heading:'Top 5 report'},
    ...(!save.disabled?[choice('Export PNG…','download',()=>save.click())]:[]),
    ...(!custom?[choice('Edit as custom ranking','reports',()=>customize.click())]:[]),
    ...(r?[null,...(custom?[choice('Edit row #'+(index+1)+'…','reports',()=>editReportRow(index))]:
      r.item?storyActions(r.item,e):termActions(r.name))]:[])];
  });
  if(!rows.length){
   preview.replaceChildren(custom?blank('Create your ranking','Add up to five rows or copy an existing report.',
     btn('Add first row','plus',()=>editReportRow(0),'primary')):
    blank('No matching stories',awards&&o.currency?'Try another currency or sort by relevance to include stories with unclear amounts.':
     'Change the report type, date range or phrase to see more results.'));
   return;
  }
  preview.replaceChildren(img);
  const duration=custom?'CUSTOM REPORT':topics?'7 DAYS':o.range==='1'?'24 HOURS':+o.range?o.range+' DAYS':'ALL TIME';
  const date=new Date().toLocaleDateString('en-US',{month:'short',day:'numeric',year:'numeric'}).toUpperCase();
  subject=custom?(reportDraft.subject||'• Custom Ranking'):
   topics?'Trending Topics in Technology & Security':kind==='Top news'?'News Stories':kind;
  const defaultTitle='Top '+rows.length+' '+subject;
  heading.placeholder=defaultTitle;
  const rank=custom?(pending?'Draft • Awaiting review':'Custom ranking • Figures supplied by author'):
   topics?'Ranked by topic momentum':awards&&o.currency?
   (o.currency==='$'?'Ranked by headline figure • $ currency unspecified':'Ranked by headline figure • Includes estimates and limits'):'Ranked by news score';
  drawPoster(img,rows,heading.value.trim()||defaultTitle,duration,date,rank);
 }
 heading.oninput=()=>{(custom?reportDraft:o).name=heading.value;draw(false)};
 filter.oninput=()=>{o.query=filter.value;draw()};
 draw();
 return div('report-layout',preview,controls);
}

function drawPoster(canvas,rows,heading,duration,date,rank){
 const w=850,h=337+rows.length*151,ink='#1b232b',muted='#4e5756',accents=['#294f61','#cf653f','#38765e','#375f73','#cb642e'];
 canvas.width=2*w;canvas.height=2*h;
 const c=canvas.getContext('2d');c.scale(2,2);
 const face=(font,size,weight=600)=>{c.font=weight+' '+size+'px '+font};
 const text=(str,x,y,tone=ink,align='left',width=w)=>{c.fillStyle=tone;c.textAlign=align;c.fillText(str,x,y,width)};
 const figure=(str,y,size,weight,tone=ink)=>{
  do{face('Segoe UI',size--,weight)}while(size>=14&&c.measureText(str).width>148);
  text(str,787,y,tone,'right',148);
 };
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
   const chars=[...s];let lo=0,hi=chars.length;
   while(lo<hi){
    const mid=Math.ceil((lo+hi)/2);
    if(c.measureText(chars.slice(0,mid).join('')+'…').width<=width)lo=mid;
    else hi=mid-1;
   }
   return chars.slice(0,lo).join('')+'…';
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
  box(120,y+45,55,55,a,14);face('Segoe UI',21,700);text(r.label,147.5,y+80,'#fff','center',48);
  face('Segoe UI',21,700);const titleLines=wrap(r.name,429,3).slice(0,3);
  face('Segoe UI',14.5,450);
  const maxDetail=titleLines.length===3?1:2,detail=wrap(r.detail,425,maxDetail).slice(0,maxDetail);
  const base=y+68-12*(titleLines.length-1)-8*(detail.length-1);
  face('Segoe UI',21,700);
  titleLines.forEach((line,k)=>text(line,196,base+k*24));
  face('Segoe UI',14.5,450);
  detail.forEach((line,k)=>text(line,196,base+24*titleLines.length+18*k,muted));
  const qualified=r.metric.match(/^(Up to|About|At least|More than|Less than|Over|Under|Nearly|From)\s+(.+)$/i);
  if(qualified)figure(qualified[1],y+47,15,650,muted);
  figure(qualified?.[2]||r.metric||'—',y+(qualified?78:73),29,750);
  figure(r.unit||'Review source',y+(qualified?101:96),14,500,muted);
 });
 box(40,h-72,770,1,'#d6cab7');box(40,h-52,14,14,accents[1]);
 face('Segoe UI',14,500);text(rank,64,h-40,muted);
 text('SignalWatch  /  News intelligence',810,h-40,muted,'right');
}
