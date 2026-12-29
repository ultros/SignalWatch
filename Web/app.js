'use strict';
let data,mode=1,progress={},popupStory,toastTimer;
const names={overview:'Overview',feed:'News feed',trend:'Emerging topics',tree:'Topic tree',hardware:'Hardware',
 seo:'SEO & AEO',reports:'Top 5 reports',saved:'Saved stories',alerts:'Alerts',sources:'Sources',settings:'Settings'};
let state={page:'overview',mapRange:7,tab:'top',filters:{},limit:50,seo:'keywords',trend:'all',tree:'Cybersecurity'};
const main=$('#main'),popup=$('#popup');
function groupOf(i){return i.topics.map(t=>data.byTopic.get(t)).find(Boolean)||data.bySource.get(i.story.sourceUrl)||'Other'}
const groupColor=g=>colors[data.groups.indexOf(g)]||'#85a4bd';
function isHardware(i){return data.bySource.get(i.story.sourceUrl)==='Hardware'||i.topics.some(t=>data.byTopic.get(t)==='Hardware')}
function navigate(page,filters={}){
 closeDialog();state.page=page;state.limit=50;state.filters=filters;main.scrollTop=0;
 if(page==='alerts'&&unread())send('readAlerts');
 render();
}
const unread=()=>data.notices.filter(n=>!data.config.alertsRead||Date.parse(n.time)>Date.parse(data.config.alertsRead)).length;
function toast(t){
 const n=$('#toast');
 if(popup.open&&popup.className==='modal'){
  let info=popup.querySelector('.error');
  if(!info){info=div('error');popup.append(info)}
  info.textContent=t;return;
 }
 n.textContent=t;n.classList.add('visible');
 clearTimeout(toastTimer);toastTimer=setTimeout(()=>n.classList.remove('visible'),3900);
}
function closeDialog(){popupStory=null;popup.close()}
popup.oncancel=()=>popupStory=null;
popup.onclick=e=>{if(e.target===popup){const r=popup.getBoundingClientRect();
 if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)closeDialog()}};
function modal(...children){
 popupStory=null;popup.className='modal';
 popup.replaceChildren(tool('close','Close',closeDialog,'x'),stack(...children));
 if(!popup.open)popup.showModal();
}
function showStory(url){
 const item=data.byUrl.get(url);
 if(!item){send('open',{url});return}
 const s=item.story;
 const old=popupStory===url?popup.scrollTop:0;
 popupStory=url;
 const vote=v=>send('vote',{url,value:s.vote===v?0:v});
 const more=btn('More like this','up',()=>vote(1),s.vote===1?'button good':'button');
 const less=btn('Less like this','up',()=>vote(-1),'button less'+(s.vote===-1?' bad':''));
 const terms=item.terms.length?item.terms:[s.publisher];
 const body=stack(row(score(item),chip(groupOf(item),groupColor(groupOf(item))),fill(),
  saveButton(s),tool('close','Close',closeDialog)),title(s.title,1),
  div('byline',s.publisher,'  ·  ',stamp(s.published)),div('article-text',s.summary||'No summary provided by this publisher.'),
  row(btn('Open source','external',()=>send('open',{url}),'primary'),small(new URL(url).hostname)),
  el('hr'),row(title('Why this score?'),fill(),muted(item.score+' / 100')),
  div('reasons',item.reasons.map(r=>row(icon('check',15),r))),row(more,less),
  el('hr'),title('Related alerts'),muted('Mute a subject to stop its tray notifications. Matching articles will remain visible.'),
  terms.map(t=>{
   const off=has(data.config.muted,t);
   return div('topic-line',btn(t,null,()=>navigate('feed',item.terms.length?{term:t}:{publisher:t}),'text-btn clip'),
     fill(),watchButton(t),btn(off?'Unmute':'Mute',off?'alerts':'mute',()=>send('mute',{term:t,add:!off}),'button slim'));
  }));
 popup.className='drawer';popup.replaceChildren(body);
 if(!popup.open)popup.showModal();
 popup.scrollTop=old;
 if(!s.seen){s.seen=true;send('seen',{url,value:1})}
}
function shell(){
 document.body.classList.toggle('windowed',mode===0);
 const cfg=data.config;
 const nav=k=>{
  const n=k==='alerts'?unread():k==='saved'?data.result.items.filter(i=>i.story.saved).length:0;
  return hint(action(el('button','nav'+(k===state.page?' active':''),icon(k,19),span('nav-label',names[k]),
    n?span('badge',num(n)):null),()=>navigate(k)),names[k]);
 };
 const connected=data.sources.filter(s=>s.enabled&&s.checked&&!s.error).length;
 const running=cfg.automatic&&data.sources.some(s=>s.enabled);
 const status=!running?'Paused':!cfg.lastRun?'Starting':connected?'Monitoring':'Offline';
 const system=div('system',row(span('light '+(running&&connected?'':'idle')),span('nav-label',status)),
  div('next',cfg.automatic?('Every '+(cfg.intervalHours===1?'hour':cfg.intervalHours===168?'week':cfg.intervalHours+' hours')):'Manual scans'));
 const links=div('links',label('Workspace'),['overview','feed','trend','tree','hardware','saved'].map(nav),
  label('Analysis'),['seo','reports'].map(nav),label('Monitor'),['alerts','sources'].map(nav));
 const sidebar=$('#sidebar'),position=sidebar.querySelector('.links')?.scrollTop||0;
 sidebar.replaceChildren(div('brand',icon('logo',33),span('brand-text','Signal',span('accent','Watch'))),
  links,div('side-end',nav('settings'),system));
 links.scrollTop=position;
 const find=input('Search news, topics, sources…',state.filters.query||'');
 find.type='search';find.id='search';
 find.onkeydown=e=>{if(e.key==='Enter')navigate('feed',{query:find.value.trim()})};
 find.onsearch=()=>{if(!find.value&&state.filters.query)navigate('feed')};
 const prior=$('#search'),searching=prior===document.activeElement;
 if(searching)find.value=prior.value;
 const search=el('label','search',icon('search',17),find,el('kbd','','Ctrl K'));
 const windows=div('window-tools',tool('min','Minimize to tray',()=>send('min')),
  tool(mode?'restore':'max',mode?'Restore window':'Maximize',()=>send('max')),
  tool('close',cfg.closeToTray?'Close to tray':'Exit',()=>send('close'),'win-close'));
 const clock=div('clock');clock.id='clock';
 const scan=btn('Scan now','refresh',()=>send('scan'),'primary');scan.id='scan';
 const bell=tool('alerts','Alerts',()=>navigate('alerts'),'bell');if(unread())bell.append(span('light'));
 $('#header').replaceChildren(title(names[state.page],1),search,fill(),clock,scan,bell,
  tool('full','Full screen · F11',()=>send('full')),windows);
 if(searching)find.focus();
 updateBar();
}
function updateBar(){
 if(!data||!$('#clock'))return;
 const now=new Date(),cfg=data.config;
 $('#clock').textContent=now.toISOString().slice(11,19)+' UTC';
 const scan=$('#scan');
 scan.disabled=!!progress.active;
 scan.replaceChildren(icon('refresh',16),progress.active?progress.finished+' / '+progress.total:'Scan now');
 scan.title=cfg.lastRun?'Last scan · '+stamp(cfg.lastRun):'Collect the latest news';
 $('.next').textContent=progress.active?'Scanning '+progress.finished+' / '+progress.total:
  !cfg.automatic?'Manual scans':cfg.lastRun?'Next scan '+new Date(Date.parse(cfg.lastRun)+cfg.intervalHours*3600000)
   .toLocaleString(undefined,{weekday:'short',hour:'2-digit',minute:'2-digit'}):'First scan pending';
}
function render(){
 if(!data)return;
 const previous=main.scrollTop;
 shell();
 const pages={overview,feed:feedPage,saved:feedPage,hardware:feedPage,tree:topicTree,trend:trendsPage,
  seo:seoPage,reports:window.reportPage,alerts:alertsPage,sources:sourcesPage,settings:settingsPage};
 main.replaceChildren(pages[state.page]());
 main.scrollTop=previous;
 if(popupStory&&popup.open)showStory(popupStory);
}
function settings(changes){send('settings',{config:{...data.config,...changes}})}
window.chrome.webview.addEventListener('message',e=>{
 const m=e.data;
 if(m.type==='snapshot'){
  data=m;
  m.byUrl=new Map(m.result.items.map(i=>[i.story.url,i]));
  m.byTopic=new Map(m.catalog.map(t=>[t.name,t.group]));
  const fields=new Map([['InfoSec','Cybersecurity'],['Privacy','Identity & privacy'],['Public policy','Policy & trust'],['Infrastructure','Critical infrastructure']]);
  m.bySource=new Map(m.sources.map(s=>[s.url,fields.get(s.group)||s.group]));
  m.groups=[...new Set(m.catalog.map(t=>t.group))];
  m.emerging=new Set(m.result.trends.filter(t=>t.emerging).map(t=>t.name));
  m.week=m.result.items.filter(i=>age(i.story.published)<7*day);
  if(state.seoTopic&&!m.result.trends.some(t=>t.name===state.seoTopic))state.seoTopic='';
  render();
 }
 if(m.type==='config'&&data){
  const changed=JSON.stringify(data.config)!==JSON.stringify(m.config)||mode!==m.mode;
  data.config=m.config;mode=m.mode;if(changed)render();
 }
 if(m.type==='progress'){progress=m;updateBar()}
 if(m.type==='route')navigate(m.page);
 if(m.type==='toast')toast(m.message);
 if(m.type==='added')closeDialog();
});
window.addEventListener('keydown',e=>{
 if(e.key==='F11'||(e.key==='Escape'&&mode===2&&!popup.open)){e.preventDefault();send('full')}
 if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();closeDialog();$('#search')?.select()}
 if(e.key==='F5'){e.preventDefault();send('scan')}
});
setInterval(updateBar,1000);
send('ready');
