'use strict';
let data,mode=2,screens=1,progress={},popupStory,toastTimer;
const names={overview:'Overview',feed:'News feed',trend:'Emerging topics',tree:'Topic tree',hardware:'Hardware',
 discovery:'Discovery',notebook:'Notebook',review:'Review center',feedReview:'Feed review',
 seo:'SEO & AEO',reports:'Top 5 reports',saved:'Favorite stories',library:'My workspace',alerts:'Alerts',sources:'Sources',settings:'Settings'};
let state={page:'overview',mapRange:7,tab:'top',filters:{},limit:50,seo:'keywords',trend:'all',tree:'Cybersecurity'};
const main=$('#main'),popup=$('#popup');
function groupOf(i){return i.topics.map(t=>data.byTopic.get(t)).find(Boolean)||data.bySource.get(i.story.sourceUrl)||'Other'}
const groupColor=g=>colors[data.groups.indexOf(g)]||'#85a4bd';
function isHardware(i){return data.bySource.get(i.story.sourceUrl)==='Hardware'||i.topics.some(t=>data.byTopic.get(t)==='Hardware')}
function navigate(page,filters={}){
 if(sharing)return;
 $('#search')?.blur();
 closeDialog();state.page=page;state.limit=50;state.filters=filters;state.mapOnly=false;main.scrollTop=0;
 if(page==='alerts'&&unread())send('readAlerts');
 render();
}
const unread=()=>data.notices.filter(n=>!data.config.alertsRead||Date.parse(n.time)>Date.parse(data.config.alertsRead)).length;
function toast(t){
 const n=$('#toast');
 if(!popup.open)popup.querySelector('.drawer-toast')?.remove();
 if(popup.open&&popup.classList.contains('drawer')){
  n.classList.remove('visible');
  let info=popup.querySelector('.drawer-toast');
  if(!info){info=div('drawer-toast');info.setAttribute('role','status');popup.prepend(info)}
  info.textContent=t;clearTimeout(toastTimer);toastTimer=setTimeout(()=>info.remove(),3000);return;
 }
 if(popup.open&&popup.className==='modal'){
  let info=popup.querySelector('.error');
  if(!info){info=div('error');popup.append(info)}
  info.textContent=t;return;
 }
 n.textContent=t;n.classList.add('visible');
 clearTimeout(toastTimer);toastTimer=setTimeout(()=>n.classList.remove('visible'),3900);
}
function closeDialog(){hideContext(false);popupStory=null;popup.close()}
popup.oncancel=()=>popupStory=null;
popup.onclick=e=>{if(e.target===popup){const r=popup.getBoundingClientRect();
 if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)closeDialog()}};
function modal(...children){
 hideContext(false);
 delete popup.dataset.mute;
 popupStory=null;popup.className='modal';
 popup.replaceChildren(tool('close','Close',closeDialog,'x'),stack(...children));
 if(!popup.open)popup.showModal();
 popup.setAttribute('aria-label',popup.querySelector('h1,h2,h3')?.textContent||'SignalWatch');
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
  saveButton(s),notebookButton(item),storyOptions(item),tool('close','Close',closeDialog)),title(s.title,1),
  s.changedAt?revisionButton(s):null,
  div('byline',s.publisher,'  ·  ',stamp(s.published)),div('article-text',s.summary||'No summary provided by this publisher.'),
  row(btn('Open source','external',()=>send('open',{url}),'primary'),small(new URL(url).hostname)),
  storyFolders(item),
  el('hr'),row(title('Why this score?'),fill(),muted(item.score+' / 100')),
  relatedRatings(item),
  div('reasons',item.reasons.map(r=>row(icon('check',15),r))),row(more,less),
  el('hr'),title('Related alerts'),muted('Mute a subject to stop its tray notifications. Matching articles will remain visible.'),
  terms.map(t=>{
   const off=has(data.config.muted,t);
   return keywordTarget(div('topic-line',btn(t,null,()=>navigate('feed',item.terms.length?{term:t}:{publisher:t}),'text-btn clip'),
     fill(),watchButton(t),btn(off?'Unmute':'Mute',off?'alerts':'mute',()=>changeMute(t,off),'button slim')),t);
  }));
 popup.className='drawer';popup.replaceChildren(storyTarget(body,item));
 popup.setAttribute('aria-label',s.title);
 if(!popup.open)popup.showModal();
 popup.scrollTop=old;
 if(!s.seen)send('seen',{url,value:1});
}
function render(){
 if(!data)return;
 document.body.classList.toggle('still',data.config.reduceMotion);
 if(sharing){shareScreen();return}
 const previous=main.scrollTop;
 const scrolls=[...main.querySelectorAll('[data-scroll]')].map(n=>[n.dataset.scroll,n.scrollTop]);
 hideContext(false);disposeMap();
 shell();
 const pages={overview,library:workspacePage,feed:feedPage,saved:feedPage,hardware:feedPage,tree:topicTree,trend:trendsPage,
  seo:seoPage,reports:window.reportPage,alerts:alertsPage,sources:sourcesPage,settings:settingsPage,
  notebook:notebookPage,discovery:discoveryPage,review:reviewPage,feedReview:feedReviewPage};
 main.replaceChildren(pages[state.page]());
 main.setAttribute('aria-label',names[state.page]);enhanceAccess();
 for(const [key,y] of scrolls){
  const target=main.querySelector('[data-scroll="'+key+'"]');
  if(target)target.scrollTop=y;
 }
 main.scrollTop=previous;
 if(popupStory&&popup.open)showStory(popupStory);
}
function settings(changes){send('settings',{config:changes})}
function feedbackChanged({op,url,value}){
 const item=data.byUrl.get(url);
 if(!item)return;
 if(op==='save'){
  if(item.story.saved!==value){item.story.saved=value;render()}
  return;
 }
 if(item.story.seen===value)return;
 item.story.seen=value;
 if(state.filters.view==='unread'||state.page==='library'&&libraryState.sort==='unread'){render();return}
 for(const node of main.querySelectorAll('.story,.library-story')){
  if(node.storyUrl===url)node.classList.toggle('seen',value);
 }
}
window.chrome.webview.addEventListener('message',e=>{
 const m=e.data;
 if(m.type==='sharing'){sharing=m.value;closeDialog();render();return}
 if(sharing&&['route','menu','toast','history','mutePreview'].includes(m.type))return;
 if(m.type==='feedback'&&data)feedbackChanged(m);
 if(m.type==='snapshot'){
  data=m;
  m.byUrl=new Map(m.result.items.map(i=>[i.story.url,i]));
  m.byTopic=new Map(m.catalog.map(t=>[t.name,t.group]));
  const fields=new Map([['InfoSec','Cybersecurity'],['Privacy','Identity & privacy'],['Public policy','Policy & trust'],['Infrastructure','Critical infrastructure']]);
  m.bySource=new Map(m.sources.map(s=>[s.url,fields.get(s.group)||s.group]));
  m.groups=[...new Set(m.catalog.map(t=>t.group))];
  for(const i of m.result.items)i.fields=[...new Set([groupOf(i),...i.topics.map(t=>m.byTopic.get(t)).filter(Boolean)])];
  m.emerging=new Set(m.result.trends.filter(t=>t.emerging).map(t=>t.name));
  m.week=m.result.items.filter(i=>age(i.story.published)<7*day);
  indexWorkspace();
  if(state.seoTopic&&!m.result.trends.some(t=>t.name===state.seoTopic))state.seoTopic='';
  render();
 }
 if(m.type==='config'&&data){
  const changed=JSON.stringify(data.config)!==JSON.stringify(m.config)||mode!==m.mode||screens!==m.screens;
  data.config=m.config;mode=m.mode;screens=m.screens||1;if(changed)render();
 }
 if(m.type==='progress'){progress=m;updateBar()}
 if(m.type==='visibility'){mapVisible=m.visible;syncMotion()}
 if(m.type==='route')navigate(m.page);
 if(m.type==='updates')displayUpdate(sharing?{...m,show:false}:m);
 if(m.type==='workspace')receiveWorkspace(m);
 if(m.type==='menu')handleMenu(m);
 if(m.type==='toast')toast(m.message);
 if(m.type==='added')closeDialog();
});
window.addEventListener('keydown',e=>{
 if(e.ctrlKey&&e.shiftKey&&e.key.toLowerCase()==='p'){e.preventDefault();if(!e.repeat)send('share');return}
 if(sharing)return;
 if(e.key==='F6'){e.preventDefault();if(!popup.open)main.focus();return}
 if(e.key==='Escape'&&!popup.open&&state.mapOnly){e.preventDefault();state.mapOnly=false;render();return}
 if(e.key==='F11'||(e.key==='Escape'&&mode===2&&!popup.open)){e.preventDefault();if(!e.repeat)send('full')}
 if(e.ctrlKey&&e.shiftKey&&['ArrowLeft','ArrowRight'].includes(e.key)&&screens>1){
  e.preventDefault();if(!e.repeat)send('monitor',{direction:e.key==='ArrowLeft'?-1:1});
 }
 if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();closeDialog();$('#search')?.select()}
 if(e.key==='F5'){e.preventDefault();send('scan')}
});
setInterval(updateBar,1000);
send('ready');
