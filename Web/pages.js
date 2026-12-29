'use strict';
function score(i){
 const tone=i.urgent?'#ff7e86':i.score>=60?'#ffba6b':i.score>=40?'#49dcc3':'#88abc7';
 return hint(color(span('score',String(i.score).padStart(2,'0')),tone),i.reasons.join('\n'));
}
function saveButton(s){
 return tool('saved',s.saved?'Remove bookmark':'Save story',e=>{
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
    const open=action(el('button','headline',i.urgent?span('urgent','Urgent'):null,s.title),()=>showStory(s.url));
    const line=div('story-columns story'+(s.seen?' seen':''),score(i),hint(open,s.title),
     chip(g,groupColor(g)),hint(span('publisher clip',s.publisher),s.publisher),
     hint(span('time',ago(s.published)),stamp(s.published)),saveButton(s));
    return action(line,e=>{if(!e.target.closest('button'))showStory(s.url)});
  }));
}
function delta(t){
 const n=t.previous?Math.round((t.recent/t.previous-1)*100):null;
 return hint(span('delta '+(n<0?'neg':''),n==null?'New':(n>0?'+':'')+n+'%'),
  t.recent+' stories in 7 days · '+t.previous+' in the preceding 7 days');
}
function trendsCard(){
 const list=data.result.trends.slice().sort((a,b)=>Number(b.emerging)-Number(a.emerging)).slice(0,6);
 return div('panel topics-card',panelHead('trend','Rising topics',menuLink('View all',()=>navigate('trend'))),
  !list.length?blank('Tracking coverage','Topic activity will appear here.'):
  div('trend-list',list.map((t,j)=>{
   const v=buckets(data.week.filter(i=>i.terms.includes(t.name)),7);
   return action(el('button','trend-row',color(span('dot'),colors[j]),
    hint(span('clip',t.name),t.name),spark(v,colors[j],true),span('num',num(t.recent)),delta(t)),
    ()=>navigate('feed',{term:t.name,range:7}));
  })));
}
function overview(){
 const all=data.result.items,week=data.week,urgent=week.filter(i=>i.urgent);
 const sources=data.sources.filter(s=>s.enabled),ok=sources.filter(s=>s.checked&&!s.error);
 const high=week.filter(i=>i.score>=60);
 const growing=week.filter(i=>i.terms.some(t=>data.emerging.has(t)));
 function metric(text,key,value,sub,c,graph,fn){
  const n=el('button','panel metric',div('metric-name',icon(key,18),text),
    div('value',value),div('metric-note',sub),graph);
  return action(color(n,c),fn);
 }
 const uptime=div('uptime',sources.map(s=>hint(span(s.checked?s.error?'off':'on':''),s.name)));
 const stats=div('stats',
  metric('Stories indexed','feed',num(all.length),num(week.filter(i=>age(i.story.published)<day).length)+' in the last 24h',
   colors[0],spark(buckets(week),colors[0]),()=>navigate('feed')),
  metric('High priority','priority',num(high.length),urgent.length+' urgent · 7 days',
   colors[3],spark(buckets(high),colors[3]),()=>navigate('feed',{view:'high',range:7})),
  metric('Emerging topics','trend',num(data.emerging.size),num(growing.length)+' stories · 7 days',
   colors[2],spark(buckets(growing),colors[2]),()=>{state.trend='emerging';navigate('trend')}),
  metric('Sources online','sources',[num(ok.length),span('muted',' / '+sources.length)],
   sources.filter(s=>s.error).length?sources.filter(s=>s.error).length+' unavailable':data.config.lastRun?'Checked '+ago(data.config.lastRun).toLowerCase():'Checking sources',
   colors[1],uptime,()=>navigate('sources')));
 const f={view:state.tab};
 const table=div('panel',panelHead('pulse','News feed',
   tabs([['top','Top stories'],['latest','Latest'],['emerging','Emerging'],['urgent','Urgent']],state.tab,v=>{state.tab=v;render()}),
   menuLink('Open feed',()=>navigate('feed',f))),storyTable(filtered(f),14));
 return div('stack home',stats,div('features',worldPanel(),trendsCard(),fieldChart(week)),table);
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
     return hint(btn(t.name+'  ·  '+count,null,()=>change('term',f.term===t.name?'':t.name),
      'button slim'+(f.term===t.name?' good':'')),t.keywords.join(', '));
    })));
 return stack(top,div('panel',filters,storyTable(items,state.limit),more));
}

function watchlist(){
 const list=data.config.watchTerms;
 return div('panel padded stack',row(icon('watch'),title('My watchlist'),fill(),btn('Add term','plus',()=>askTerm('watch'))),
  list.length?div('wrap',list.map(t=>row(btn(t,null,()=>navigate('feed',{term:t}),'text-btn'),watchButton(t)))):
  muted('Watch a topic or add a phrase to boost matching news and filter the feed.'));
}
function topicTree(){
 const active=state.tree,all=data.result.items;
 const count=name=>all.filter(i=>i.topics.includes(name)).length;
 const left=div('panel branch-list',panelHead('layers','Fields',small(data.groups.length+' groups')),
  data.groups.map(g=>{
   const n=all.filter(i=>i.topics.some(t=>data.byTopic.get(t)===g)).length;
   return action(el('button','branch '+(active===g?'current':''),color(span('dot'),groupColor(g)),g,fill(),
    small(n),icon('right',14)),()=>{state.tree=g;render()});
  }));
 const right=div('panel',panelHead('tree',active,menuLink('Open feed',()=>navigate('feed',{group:active}))),
  div('leaves',data.catalog.filter(t=>t.group===active).map(t=>
   div('leaf',action(el('button','leaf-key',span('',t.name),hint(small(t.keywords.slice(1).join(' · ')),t.keywords.join(', '))),
     ()=>navigate('feed',{term:t.name})),span('num',count(t.name)),watchButton(t.name)))));
 return stack(watchlist(),div('tree-layout',left,right));
}
function grid(head,rows,cls=''){
 return div('grid-wrap',el('table','data-grid '+cls,el('thead','',el('tr','',head.map(t=>el('th','',t)))),
  el('tbody','',rows.map(r=>el('tr','',r.map(v=>el('td','',v)))))));
}
function termLink(t){return btn(t,null,()=>navigate('feed',{term:t,range:7}),'text-btn')}
function trendsPage(){
 const trends=data.result.trends.filter(t=>state.trend==='all'||t.emerging);
 const rows=trends.slice(0,state.limit).map((t,j)=>[row(termLink(t.name),t.emerging?chip('Rising',colors[0]):null),
   spark(buckets(data.week.filter(i=>i.terms.includes(t.name)),7),colors[j%6],true),
   t.recent,t.previous,delta(t),t.publishers,t.score,watchButton(t.name)]);
 return stack(div('panel padded stack',row(title('Topic momentum'),fill(),
   tabs([['all','All topics'],['emerging','Emerging only']],state.trend,v=>{state.trend=v;render()})),
   muted('Compares the past seven days with the previous seven. A rising topic needs at least two publishers, different headlines, two additional stories and 50% growth. Short feed histories can inflate growth.')),
  div('trends-layout',div('panel',rows.length?grid(['Topic','7 days','Now','Prior','Change','Sources','Score','Watch'],rows):
   blank('No trends in this view','Try all topics or wait for more coverage.'),
   trends.length>state.limit?btn('Show more','plus',()=>{state.limit+=50;render()},'button more'):null),
   stack(fieldChart(data.week),watchlist())));
}

function seoPage(){
 const tab=state.seo;
 const profiles=new Map(),questions=[];
 const selected=state.seoTopic||'';
 const topicMenu=select([['','All related topics'],...data.result.trends.map(t=>[t.name,t.name])],
   selected,v=>{state.seoTopic=v;render()});
 const related=selected?data.week.filter(i=>i.terms.includes(selected)):data.week;
 const relatedTerms=new Set(related.flatMap(i=>i.terms));
 const scoped=data.result.trends.filter(t=>!selected||relatedTerms.has(t.name));
 for(const i of related){
  const s=i.story;
  for(const url of s.profiles){
   const p=new URL(url);
   if(!profiles.has(url))profiles.set(url,{url,platform:p.hostname,handle:p.pathname.split('/').at(-1),pubs:new Set(),topics:new Map(),count:0});
   const profile=profiles.get(url);
   profile.pubs.add(s.publisher);profile.count++;
   for(const t of i.terms)profile.topics.set(t,(profile.topics.get(t)||0)+1);
  }
  if(s.title.includes('?'))questions.push(i);
 }
 let head,rows,csv,help;
 if(tab==='social'){
  help='Public profiles linked by publishers or feed entries this week. Counts reflect associated stories. Ownership, endorsements and audience size are unverified.';
  head=['Public account','Network','Linked by','Top related topic','Stories'];
  const accounts=[...profiles.values()].sort((a,b)=>b.count-a.count).map(p=>({...p,
    pubs:[...p.pubs].join(', '),topic:[...p.topics].sort((a,b)=>b[1]-a[1])[0]?.[0]}));
  rows=accounts.map(p=>[hint(btn(p.handle,'external',()=>send('open',{url:p.url}),'text-btn'),p.url),
    p.platform,p.pubs,p.topic?termLink(p.topic):'—',p.count]);
  csv=[[...head,'URL'],...accounts.map(p=>[p.handle,p.platform,p.pubs,p.topic,p.count,p.url])];
 }else if(tab==='answers'){
  help='Questions found in headlines, followed by suggested research questions for the strongest topics. Open a headline or topic to review the reporting before writing an answer.';
  head=['Question','Origin','Publisher or topic','Evidence'];
  const suggestions=scoped.slice(0,20).map(t=>({q:'What changed this week in '+t.name+'?',t}));
  rows=[...questions.map(i=>[btn(i.story.title,null,()=>showStory(i.story.url),'text-btn'),chip('Headline',colors[0]),
   i.story.publisher,ago(i.story.published)]),...suggestions.map(({q,t})=>[
   btn(q,null,()=>navigate('feed',{term:t.name,range:7}),'text-btn'),chip('Suggested',colors[2]),t.name,t.recent+' stories'])];
  csv=[head,...questions.map(i=>[i.story.title,'Headline',i.story.publisher,i.story.url]),
   ...suggestions.map(({q,t})=>[q,'Suggested',t.name,t.recent+' stories'])];
 }else{
  help='Topics and phrases ranked by coverage growth, volume and publisher diversity. The filter shows related terms with their feed-wide totals. Web traffic and AI citations are outside this data.';
  const list=scoped.map(t=>{
   const items=data.week.filter(i=>i.terms.includes(t.name));
   const publishers=[...new Set(items.map(i=>i.story.publisher))];
   const profiles=new Set(items.flatMap(i=>i.story.profiles));
   return {t,publishers,profiles};
  });
  head=['Keyword or phrase','Stories','Growth','Publishers','Accounts','Score','Watch'];
  rows=list.map(({t,profiles})=>[termLink(t.name),t.recent,delta(t),t.publishers,profiles.size,t.score,watchButton(t.name)]);
  csv=[['Keyword','7 days','Prior 7 days','Publishers','Profile links','Momentum'],
    ...list.map(({t,publishers,profiles})=>[t.name,t.recent,t.previous,publishers.join(' | '),[...profiles].join(' | '),t.score])];
 }
 return stack(div('panel padded stack',div('controls plain',
   tabs([['keywords','Keywords · '+scoped.length],['answers','AEO questions'],['social','Social accounts · '+profiles.size]],
    tab,v=>{state.seo=v;render()}),fill(),small('Last 7 days'),topicMenu,btn('Export CSV','download',()=>exportCsv(csv))),
   muted(help)),div('panel',rows.length?grid(head,rows):blank('No coverage yet','Refresh your sources to collect more articles.')));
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
function alertsPage(){
 const cfg=data.config;
 return div('two-cols',stack(div('panel',panelHead('alerts','Alert history',small('Newest first')),
 data.notices.length?data.notices.map(n=>div('notice',score({urgent:true,score:n.score,reasons:[n.topic]}),
  div('fill',btn(n.title,null,()=>showStory(n.url),'text-btn'),div('small',n.topic+' · '+stamp(n.time))),
  tool('mute','Mute '+n.topic,()=>send('mute',{term:n.topic,add:true})))):blank('No alerts yet',
  'Only new urgent stories published in the last 24 hours can trigger a notification.',menuLink('Browse urgent news',()=>navigate('feed',{view:'urgent'})))),
 div('panel padded stack',row(title('Muted alerts'),fill(),btn('Mute term','mute',()=>askTerm('mute'))),
 cfg.muted.length?cfg.muted.map(t=>row(span('clip',t),fill(),btn('Unmute','alerts',()=>send('mute',{term:t,add:false}),'button slim'))):
 muted('Mute a topic, publisher or phrase to silence related notifications.'))),
 div('panel padded stack',row(icon('settings'),title('Notification rules')),
 setting('notifications','Tray notifications','Applies to new urgent stories only.'),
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
 const rows=list.map(s=>[toggle(s.enabled,()=>send('toggle',{url:s.url}),s.name),
  div('source-name',hint(btn(s.name,'external',()=>send('open',{url:s.url}),'text-btn'),s.url),s.error&&div('error',s.error)),s.group,
  !s.enabled?muted('Disabled'):s.error?chip('Unavailable','#ff8184'):s.checked?chip('Online',colors[0]):muted('Pending'),
  s.count,hint(span('time',ago(s.checked)),stamp(s.checked)),tool('trash','Remove source',()=>remove(s))]);
 return div('panel',div('controls',title(list.filter(s=>s.enabled).length+' active feeds'),fill(),btn('Restore defaults','refresh',()=>send('restoreFeeds')),
 btn('Add source','plus',addSource,'primary')),grid(['Enabled','Source','Field','Status','Entries','Last checked',''],rows));
}
function settingsPage(){
 const cfg=data.config;
 return div('two-cols',stack(div('panel padded stack',row(icon('clock'),title('Monitoring')),
  setting('automatic','Automatic scans','Check enabled feeds while SignalWatch is running.'),
  setting('intervalHours','Scan interval','Scheduled from the last completed scan.',[[1,'Every hour'],[12,'Every 12 hours'],[24,'Every 24 hours'],[168,'Weekly']]),
  row(small('Last scan · '+stamp(cfg.lastRun)),fill(),menuLink('Alert rules',()=>navigate('alerts')))),
  div('panel padded stack',row(icon('settings'),title('Window & startup')),
  setting('topmost','Always on top','Keep SignalWatch above other windows.'),
  setting('closeToTray','Close to tray','Keep monitoring when the window is closed.'),
  setting('fullScreen','Full screen at launch','Press F11 to switch at any time.'),
  setting('startMinimized','Start minimized','Open in the notification area.'),
  setting('autoStart','Start with Windows','Launch in the tray when you sign in.'),
  row(muted('Minimize always sends SignalWatch to the tray.'),fill(),btn('Exit app','exit',()=>send('quit'))))),
  stack(div('panel padded stack',row(icon('refresh'),title('App updates')),
   setting('updateChecks','Automatic update checks','Check GitHub for stable releases every 24 hours, independently of news scans.'),
   updatePanel()),
   div('panel padded stack',row(icon('database'),title('Local storage'),fill(),chip((data.bytes/1048576).toFixed(2)+' MB',colors[1])),
   muted('SQLite stores feed history and preferences on this device. Summaries use Brotli compression. The dashboard includes the newest 5,000 stories plus all saved and rated stories.'),
   div('path',data.dbPath),muted('Unmarked stories expire after 120 days. Backups include your preferences, watchlist and feedback. They are compressed and unencrypted.'),
   row(btn('Save compressed backup','download',()=>send('backup')))),
   div('panel padded stack',row(icon('shield'),title('Feed protection'),fill(),chip('Active',colors[0])),
    muted('SignalWatch renders publisher text only. The dashboard blocks remote scripts, frames, downloads and external network requests.'),
    muted('The collector reads public HTTPS feeds and linked profiles in publisher navigation. External links ask for confirmation and open in your default browser.')),
   div('panel padded stack',row(icon('logo'),title('SignalWatch'),fill(),menuLink('About',showAbout)),
    muted('© 2026 Jesse Lee Shelley (ultros). Free to run unchanged. Modification, redistribution, resale and hosting require paid written permission.'),
    small('Map geometry and label positions from Natural Earth.'))));
}
