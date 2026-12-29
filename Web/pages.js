'use strict';
function score(i){
 const tone=i.urgent?'#ff7e86':i.score>=60?'#ffba6b':i.score>=40?'#49dcc3':'#88abc7';
 return hint(color(span('score',String(i.score).padStart(2,'0')),tone),i.reasons.join('\n'));
}
function saveButton(s){
 return tool('star',s.saved?'Remove from favorites':'Add to favorites',e=>{
  e.stopPropagation();send('save',{url:s.url,value:+!s.saved});
 },s.saved?'bookmarked':'bookmark');
}
function storyTable(items,limit){
 if(!items.length)return blank(data.result.items.length?'No matching stories':'Waiting for stories',
  data.result.items.length?'Try another topic or a wider date range.':'Check your sources or start a scan.',
  data.result.items.length?menuLink('Clear filters',()=>navigate('feed')):menuLink('Check sources',()=>navigate('sources')));
 return div('story-table',
  div('story-columns table-head',['Score','Headline','Field','Publisher','Published',''].map(t=>span('',t))),
  items.slice(0,limit).map(i=>{
    const s=i.story,g=groupOf(i);
    const open=action(el('button','headline',s.revision?span('urgent',s.revision):i.urgent?span('urgent','Urgent'):null,s.title),()=>showStory(s.url));
    const line=div('story-columns story'+(s.seen?' seen':''),score(i),hint(open,s.title),
     contextual(chip(g,groupColor(g)),()=>storyAndKeyword(i,termActions(g))),
     contextual(hint(span('publisher clip',s.publisher),s.publisher),()=>storyAndKeyword(i,publisherActions(s.publisher))),
     hint(span('time',ago(s.published)),stamp(s.published)),saveButton(s));
    return storyTarget(action(line,e=>{if(!e.target.closest('button'))showStory(s.url)}),i);
  }));
}
function delta(t){
 const n=t.previous?Math.round((t.recent/t.previous-1)*100):null;
 return hint(span('delta '+(n<0?'neg':''),n==null?'New':(n>0?'+':'')+n+'%'),
  t.recent+' stories in 7 days · '+t.previous+' in the preceding 7 days');
}
function filtered(f){
 let list=data.result.items;
 if(state.page==='saved')list=list.filter(i=>i.story.saved);
 if(state.page==='hardware')list=list.filter(isHardware);
 if(f.range)list=list.filter(i=>age(i.story.published)<+f.range*day);
 if(f.location){
  const urls=new Set(locateStories(list).find(p=>p.name===f.location)?.urls);
  list=list.filter(i=>urls.has(i.story.url));
 }
 if(f.group)list=list.filter(i=>groupOf(i)===f.group||i.topics.some(t=>data.byTopic.get(t)===f.group));
 if(f.publisher)list=list.filter(i=>i.story.publisher===f.publisher);
 if(f.term)list=list.filter(i=>has(i.terms,f.term));
 if(f.query){
  const parts=f.query.toLowerCase().split(/\s+/);
  list=list.filter(i=>{
   const text=[i.story.title,i.story.summary,i.story.publisher,groupOf(i),...i.terms].join(' ').toLowerCase();
   return parts.every(p=>text.includes(p));
  });
 }
 if(f.view==='latest')list=list.slice().sort((a,b)=>Date.parse(b.story.published)-Date.parse(a.story.published));
 if(f.view==='high')list=list.filter(i=>i.score>=60);
 if(f.view==='unread')list=list.filter(i=>!i.story.seen);
 if(f.view==='urgent')list=list.filter(i=>i.urgent);
 if(f.view==='emerging')list=list.filter(i=>age(i.story.published)<7*day&&i.terms.some(t=>data.emerging.has(t)));
 if(f.view==='watched')list=list.filter(i=>i.topics.some(t=>has(data.config.watchTerms,t)));
 return list;
}
function exportStories(items){
 exportCsv([['Score','Headline','Field','Publisher','Published','URL','Topics'],
  ...items.map(i=>[i.score,i.story.title,groupOf(i),i.story.publisher,i.story.published,i.story.url,i.terms.join(', ')])]);
}
function feedPage(){
 const f=state.filters,items=filtered(f),opts=list=>list.map(t=>[t,t]);
 const change=(k,v)=>{f[k]=v;state.limit=50;render()};
 const more=items.length>state.limit?btn('Load more stories','plus',()=>{state.limit+=50;render()},'more button'):null;
 const hardware=state.page==='hardware';
 const views=[['top','Top stories'],['latest','Latest first'],['emerging','Emerging'],['high','High priority'],['urgent','Urgent'],['unread','Unread'],['watched','Watchlist']];
 const exportRows=()=>exportStories(items);
 const groups=[...new Set([...data.groups,...data.result.items.map(groupOf)])].sort();
 const chips=['query','term','location'].filter(k=>f[k]).map(k=>btn(f[k],'close',()=>change(k,''),'button slim good'));
 if(f.term)chips.push(watchButton(f.term));
 const publishers=[...new Set(data.result.items.map(i=>i.story.publisher))].sort();
 const filters=div('controls',title(num(items.length)+' stories'),...chips,fill(),
  select(views,f.view||'top',v=>change('view',v)),
  hardware?null:select([['','All fields'],...opts(groups)],f.group||'',v=>change('group',v)),
  select([['','All publishers'],...opts(publishers)],f.publisher||'',v=>change('publisher',v)),
  select([['','All time'],[1,'Last 24 hours'],[7,'Last 7 days'],[30,'Last 30 days']],f.range||'',v=>change('range',v)),
  tool('download','Export filtered stories as CSV',exportRows));
 let top;
 if(hardware)top=div('panel padded stack',row(icon('hardware'),title('Hardware topics'),fill(),small('Publisher claims may be unverified')),
    div('wrap',data.catalog.filter(t=>t.group==='Hardware').map(t=>{
     const count=data.result.items.filter(i=>i.topics.includes(t.name)).length;
     return keywordTarget(hint(btn(t.name+'  ·  '+count,null,()=>change('term',f.term===t.name?'':t.name),
      'button slim'+(f.term===t.name?' good':'')),t.keywords.join(', ')),t.name);
    })));
 return stack(top,div('panel',filters,storyTable(items,state.limit),more));
}

function watchlist(){
 const list=data.config.watchTerms;
 return div('panel padded stack',row(icon('watch'),title('My watchlist'),fill(),btn('Add term','plus',()=>askTerm('watch'))),
  list.length?div('wrap',list.map(t=>keywordTarget(row(btn(t,null,()=>navigate('feed',{term:t}),'text-btn'),watchButton(t)),t))):
  muted('Watch a topic or add a phrase to boost matching news and filter the feed.'));
}
function topicTree(){
 const active=state.tree,all=data.result.items;
 const count=name=>all.filter(i=>i.topics.includes(name)).length;
 const left=div('panel branch-list',panelHead('layers','Fields',small(data.groups.length+' groups')),
  data.groups.map(g=>{
   const n=all.filter(i=>i.topics.some(t=>data.byTopic.get(t)===g)).length;
   return keywordTarget(action(el('button','branch '+(active===g?'current':''),color(span('dot'),groupColor(g)),g,fill(),
    small(n),icon('right',14)),()=>{state.tree=g;render()}),g);
  }));
 const right=div('panel',panelHead('tree',active,menuLink('Open feed',()=>navigate('feed',{group:active}))),
  div('leaves',data.catalog.filter(t=>t.group===active).map(t=>
   keywordTarget(div('leaf',action(el('button','leaf-key',span('',t.name),hint(small(t.keywords.slice(1).map((word,j)=>
     [j?' · ':'',keywordTarget(span('',word),word)])),t.keywords.join(', '))),
     ()=>navigate('feed',{term:t.name})),span('num',count(t.name)),watchButton(t.name)),t.name))));
 return stack(watchlist(),div('tree-layout',left,right));
}
function grid(head,rows,cls=''){
 return div('grid-wrap',el('table','data-grid '+cls,el('thead','',el('tr','',head.map(t=>el('th','',t)))),
  el('tbody','',rows.map(r=>rowContext(el('tr','',r.map(v=>el('td','',v))))))));
}
function termLink(t){return keywordTarget(btn(t,null,()=>navigate('feed',{term:t,range:7}),'text-btn'),t)}
function trendsPage(){
 const trends=data.result.trends.filter(t=>state.trend==='all'||t.emerging);
 const history=buckets(data.result.items,14,14);
 const prior=history.slice(0,7).reduce((a,b)=>a+b,0);
 const collecting=data.result.items.some(i=>age(i.story.collected)>=14*day);
 const coverage=div('wrap',
  hint(spark(history,colors[0],true),'14 daily totals, oldest first · '+history.join(', ')),
  chip(num(data.week.length)+' stories this week',colors[0]),chip(num(prior)+' prior week',colors[1]),
  !collecting?chip('Limited history',colors[3]):null);
 const rows=trends.slice(0,state.limit).map((t,j)=>[row(termLink(t.name),t.emerging?chip('Rising',colors[0]):null),
   spark(buckets(data.week.filter(i=>i.terms.includes(t.name)),7),colors[j%6],true),
   t.recent,t.previous,delta(t),t.publishers,t.score,watchButton(t.name)]);
 return stack(div('panel padded stack',row(title('Topic momentum'),fill(),
   tabs([['all','All topics'],['emerging','Emerging only']],state.trend,v=>{state.trend=v;render()})),
   coverage,
   muted('Rising topics require two publishers and growth of at least 50% and two mentions in both stories and distinct headlines.'+
    (!collecting?' The index has less than 14 days of collection history. Older stories may be missing, which can inflate growth.':''))),
  div('trends-layout',div('panel',rows.length?grid(['Topic','7 days','Now','Prior','Change','Sources','Score','Watch'],rows):
   blank('No trends in this view','Try all topics or wait for more coverage.'),
   trends.length>state.limit?btn('Show more','plus',()=>{state.limit+=50;render()},'button more'):null),
   stack(fieldChart(data.week),watchlist())));
}

function toggle(on,fn,name){
 const n=action(el('button','switch'+(on?' on':''),span('')),fn);
 n.setAttribute('role','switch');n.setAttribute('aria-checked',on);n.setAttribute('aria-label',name);return n;
}
function setting(key,text,help,values){
 const value=data.config[key];
 return div('setting',div('setting-text',title(text,3),small(help)),fill(),values?
 select(values,value,v=>settings({[key]:+v})):toggle(value,()=>settings({[key]:!value}),text));
}
function snoozeControls(){
 const until=data.config.snoozeUntil,paused=Date.parse(until)>Date.now();
 const node=div('stack',small(paused?'Quiet until '+stamp(until)+' · Alert history stays live.':'Snooze pop-ups and keep collecting alerts.'),
  paused?btn('Resume notifications','alerts',()=>send('snooze',{hours:0})):
   row(...[1,4,24].map(hours=>btn(hours+'h',null,()=>send('snooze',{hours}),'button slim'))));
 node.id='snooze-state';node.dataset.paused=String(paused);
 return node;
}
function alertsPage(){
 const cfg=data.config;
 return div('two-cols',stack(div('panel',panelHead('alerts','Alert history',small('Newest first')),
 data.notices.length?data.notices.map(n=>div('notice',score({urgent:true,score:n.score,reasons:[n.topic]}),
  contextual(div('fill',btn(n.title,null,()=>showStory(n.url),'text-btn'),div('small',n.topic+' · '+stamp(n.time)),data.byUrl.get(n.url)?.story.revision?revisionButton(data.byUrl.get(n.url).story):null),
   e=>data.byUrl.has(n.url)?storyActions(data.byUrl.get(n.url),e):termActions(n.topic)),
  tool('mute','Mute '+n.topic,()=>changeMute(n.topic,has(cfg.muted,n.topic))))):blank('No alerts yet',
  'Only new urgent stories published in the last 24 hours can trigger a notification.',menuLink('Browse urgent news',()=>navigate('feed',{view:'urgent'})))),
 div('panel padded stack',row(title('Muted alerts'),fill(),btn('Mute term','mute',()=>askTerm('mute'))),
 cfg.muted.length?cfg.muted.map(t=>keywordTarget(row(span('clip',t),fill(),small(Object.hasOwn(cfg.muteExpiry,t)?stamp(cfg.muteExpiry[t]):'Always'),btn('Unmute','alerts',()=>send('mute',{term:t,add:false}),'button slim')),t)):
 muted('Mute a topic, publisher or phrase to silence related notifications.'))),
 div('panel padded stack',row(icon('settings'),title('Notification rules')),
 setting('notifications','Tray notifications','Applies to new urgent stories only.'),
 cfg.notifications?snoozeControls():null,
 setting('alertThreshold','Minimum score','Personal relevance score, out of 100.',[50,60,70,80,90,100].map(v=>[v,v+'+'])),
 setting('cooldownHours','Repeat limit','Minimum time between alerts for a topic.',[[1,'1 hour'],[6,'6 hours'],[12,'12 hours'],[24,'24 hours'],[168,'1 week']]),
 muted('Up to three alerts per scan. Stories marked “Less like this” stay quiet. Windows controls how notifications appear.'),
 btn('Test notification','alerts',()=>send('test'))));
}
function addSource(){
 const name=input('Source name','',80),url=input('https://publisher.org/news.xml','',4096),group=input('Field','Custom',50);
 modal(title('Add a public feed'),muted('Use the public HTTPS address of an RSS or Atom feed. Do not enter credentials or access tokens.'),
 name,url,group,btn('Add source','plus',()=>send('source',{name:name.value,url:url.value,group:group.value}),'primary'));
 name.focus();
}
function sourcesPage(){
 const list=data.sources;
 const remove=s=>modal(title('Remove '+s.name+'?'),muted('Previously collected stories will stay in the database.'),
  row(fill(),btn('Cancel',null,closeDialog),btn('Remove','trash',()=>{send('remove',{url:s.url});closeDialog()},'button bad')));
 const search=input('Find a publisher or field',state.filters.sourceSearch||'');
 const status=select([['','All statuses'],['on','Enabled'],['off','Disabled'],['error','Unavailable'],['quiet','Quiet'],['pending','Pending']],
  state.filters.sourceStatus||'',value=>{state.filters.sourceStatus=value;draw()});
 status.setAttribute('aria-label','Filter sources by status');
 const table=div('source-table'),total=small('');
 total.setAttribute('aria-live','polite');
 function draw(){
  const q=search.value.trim().toLowerCase();
  const visible=list.filter(s=>{
   if(!(s.name+' '+s.group+' '+new URL(s.url).hostname).toLowerCase().includes(q))return false;
   return !status.value||(status.value==='off'?!s.enabled:s.enabled&&(status.value==='on'||
    (status.value==='error'?s.error:status.value==='quiet'?!s.error&&stale(s):!s.checked)));
  });
  const rows=visible.map(s=>[toggle(s.enabled,()=>send('toggle',{url:s.url}),s.name),
  contextual(div('source-name',hint(btn(s.name,'external',()=>send('open',{url:s.url}),'text-btn'),s.url),s.error&&div('error',s.error)),
   ()=>sourceActions(s,remove)),s.group,
  !s.enabled?muted('Disabled'):s.error?chip('Unavailable','#ff8184'):stale(s)?hint(chip('Quiet',colors[3]),'Last story · '+stamp(s.latestStory)):s.checked?chip('Online',colors[0]):muted('Pending'),
  s.count,hint(span('time',ago(s.checked)),stamp(s.checked)),row(
   s.enabled?tool('refresh','Check this feed now',()=>send('scanOne',{url:s.url})):null,
   tool('trash','Remove source',()=>remove(s)))]);
  total.textContent=rows.length+' of '+list.length+' feeds';
  table.replaceChildren(rows.length?grid(['Enabled','Source','Field','Status','Entries','Last checked',''],rows):
   blank('No matching feeds','Clear your filters or open the directory to add sources.'));
 }
 search.oninput=()=>{state.filters.sourceSearch=search.value;draw()};
 draw();
 return div('panel',div('controls',title(list.filter(s=>s.enabled).length+' active feeds'),fill(),
   btn('Feed review','feedReview',()=>navigate('feedReview'),'button fr-open'),
   btn('Feed directory','layers',feedDirectory,'primary'),btn('Add source','plus',addSource)),
   div('controls source-filters',search,status,fill(),total),table);
}
function settingsPage(){
 const cfg=data.config;
 return div('two-cols',stack(div('panel padded stack',row(icon('clock'),title('Monitoring')),
  setting('automatic','Automatic scans','Check enabled feeds while SignalWatch is running.'),
  setting('intervalHours','Scan interval','After a total outage, retry in 5, 15, 30 and then 60 minutes.',[[1,'Every hour'],[12,'Every 12 hours'],[24,'Every 24 hours'],[168,'Weekly']]),
  row(small('Last scan · '+stamp(cfg.lastRun)),fill(),menuLink('Alert rules',()=>navigate('alerts')))),
  div('panel padded stack',row(icon('settings'),title('Window & startup')),
  setting('topmost','Always on top','Keep SignalWatch above other windows.'),
  setting('closeToTray','Close to tray','Keep monitoring when the window is closed.'),
  setting('fullScreen','Full screen at launch','Turn off to start maximized. Press F11 to switch views at any time.'),
  setting('startMinimized','Start minimized','Open in the notification area.'),
  data.storeEdition?btn(cfg.autoStart?'Disable Windows startup':'Start with Windows','settings',()=>send('storeStartup')):setting('autoStart','Start with Windows','Launch in the tray when you sign in.'),
  row(muted('Minimize always sends SignalWatch to the tray.'),fill(),btn('Exit app','exit',()=>send('quit')))),accessPanel(),registrationPanel()),
  stack(div('panel padded stack',row(icon('refresh'),title('App updates')),
   data.storeEdition?null:setting('updateChecks','Automatic update checks','Check GitHub for stable releases every 24 hours, independently of news scans.'),
   updatePanel()),protectionPanel(),
   div('panel padded stack',row(icon('database'),title('Local storage'),fill(),chip((data.bytes/1048576).toFixed(2)+' MB',colors[1])),
   muted('SQLite stores news and workspace data here. The dashboard includes the newest 5,000 stories plus favorites, rated stories and those you manually add to categories.'),
   div('path',data.dbPath),muted('Unmarked stories expire after 120 days. Backups include favorites, categories, notes and preferences. Registration stays on this computer.'),
   div('wrap',!data.encrypted?btn('Unencrypted backup…','download',()=>send('backup')):null,btn('Restore…','refresh',()=>send('restore')))),
   div('panel padded stack',row(icon('shield'),title('Feed protection'),fill(),chip('Active',colors[0])),
    muted('SignalWatch renders publisher text only. The dashboard blocks remote scripts, frames, downloads and external network requests.'),
    muted('The collector reads public HTTPS feeds and linked profiles in publisher navigation. External links ask for confirmation and open in your default browser.')),
   div('panel padded stack',row(icon('logo'),title('SignalWatch'),fill(),menuLink('About',showAbout)),
    muted('© 2026 Jesse Lee Shelley (ultros). '+(data.storeEdition?'Microsoft Store terms apply.':'Free to run unchanged. Modification, redistribution, resale and hosting require paid written permission.')),
    small('Map geometry and label positions from Natural Earth.'))));
}
