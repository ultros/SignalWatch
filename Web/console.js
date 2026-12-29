'use strict';
Object.assign(paths,{
 feedReview:'M3 4h10M3 9h7M3 14h4M19 18l3 3M20 13a5 5 0 1 1-10 0 5 5 0 1 1 10 0',
 shrink:'M9 3v6H3m12-6v6h6M3 15h6v6m6 0v-6h6',
 monitor:'M2 4h20v13H2z M8 21h8m-4-4v4M10 7l4 3-4 3',
 pause:'M7 5h3v14H7zM14 5h3v14h-3z',play:'M6 4l13 8-13 8z',
 aim:'M20 12a8 8 0 1 1-16 0 8 8 0 0 1 16 0 M12 2v5m0 10v5M2 12h5m10 0h5'
});
const consoleCyan='#42e9e2', amber='#ffb454', red='#ff686f';
const workspace=['feed','trend','tree','hardware','library','notebook','discovery','seo','reports','review','alerts','sources','settings'];
const slot=(cls,key,...children)=>{
 const node=div(cls,...children);node.dataset.scroll=key;return node;
};
function gotoPage(k){
 if(k==='trend')state.trend='all';
 navigate(k);
}
let reviewCount=0;
window.chrome.webview.addEventListener('message',e=>{
 const m=e.data;if(m.type!=='feedReview'||!m.candidates)return;
 reviewCount=m.candidates.filter(c=>c.status==='ready').length+m.failures.filter(f=>f.dead).length;
 if(sharing)return;
 const n=$('.nav[data-page="feedReview"]');if(n)n.replaceWith(navButton('feedReview'));
 const t=$('.source-panel .review-feed-link');if(t)t.replaceWith(reviewFeedsLink());
});
function reviewFeedsLink(){
 const t=tool('feedReview',reviewCount?'Feed review · '+reviewCount+' need attention':'Feed review',()=>navigate('feedReview'),'review-feed-link');
 if(reviewCount)t.append(span('light'));
 return t;
}
function navButton(k,compact=false){
 const n=k==='feedReview'?reviewCount:k==='alerts'?unread():k==='library'?data.result.items.filter(i=>i.story.saved).length:0;
 const node=el('button',compact?'launch':'nav'+(k===state.page?' active':''),
  icon(k,18),span('nav-label',names[k]),fill(),n?span('badge',num(n)):null,compact?icon('right',14):null);
 node.setAttribute('aria-label',names[k]);
 node.dataset.page=k;
 return contextual(hint(action(node,()=>gotoPage(k)),names[k]),()=>pageActions(k));
}
function shell(){
 const front=state.page==='overview',cfg=data.config;
 document.body.classList.toggle('windowed',mode===0);
 document.body.classList.toggle('console',front);
 document.body.classList.toggle('immersive',mode===2);
 const sidebar=$('#sidebar'),position=sidebar.querySelector('.links')?.scrollTop||0;
 if(front)sidebar.replaceChildren();
 else {
  const links=div('links',label('Workspace'),['overview',...workspace.slice(0,6)].map(k=>navButton(k)),
   label('Analysis'),workspace.slice(6,9).map(k=>navButton(k)),label('Monitor'),workspace.slice(9,12).map(k=>navButton(k)),navButton('feedReview'));
  sidebar.replaceChildren(links,div('side-end',navButton('settings')));links.scrollTop=position;
 }
 const find=input(innerWidth<1170?'Search news…':'Search news, topics, sources…',state.filters.query||'');
 find.type='search';find.id='search';
 find.onkeydown=e=>{if(e.key==='Enter')navigate('feed',{query:find.value.trim()})};
 find.onsearch=()=>{if(!find.value&&state.filters.query)navigate('feed')};
 const prior=$('#search'),searching=prior===document.activeElement;
 if(searching)find.value=prior.value;
 const search=el('label','search',icon('search',17),find,el('kbd','','Ctrl K'));
 const clock=(name,id)=>{const text=span('readout');text.id=id;return div('clock-block',label(name),text)};
 const scan=btn('Scan now','refresh',()=>send('scan'),'primary');scan.id='scan';
 const bell=tool('alerts','Alerts',()=>navigate('alerts'),'bell');if(unread())bell.append(span('light'));
 const logo=hint(action(el('button','wordmark',icon('logo',34),span('','Signal',span('accent','Watch'))),
  ()=>navigate('overview')),'SignalWatch overview');
 const updates=tool('download','Review update',()=>displayUpdate({...releaseInfo,show:true}),'update-link');
 const screen=tool(mode===2?'shrink':'full',mode===2?'Exit full screen · F11':'Full screen · F11',()=>send('full'),'full-button');
 const controls=div('screen-controls',
  screens>1?tool('monitor','Next monitor · Ctrl+Shift+Right',()=>send('monitor',{direction:1})):null,
  mode===2?tool('min','Minimize to tray',()=>send('min')):null,screen,
  mode===2?tool('close',cfg.closeToTray?'Close to tray':'Exit',()=>send('close'),'win-close'):null);
 $('#header').replaceChildren(...(mode===2?[tool('menu','Application menu',()=>send('toggleMenu'),'main-menu')]:[]),
  logo,...(front?[]:[title(names[state.page],1)]),search,fill(),
  div('clocks',clock('Local time','local-time'),clock('UTC time','clock'),clock('UTC date','today')),
  updates,scan,bell,controls);
 const metric=(k,n,text,page)=>action(el('button','counter',icon(k,15),span('num',num(n)),text),()=>gotoPage(page));
 $('#status').replaceChildren(action(el('button','run-state',span('light'),span('run-label')),()=>navigate('sources')),
  metric('feed',data.result.items.length,'stories','feed'),metric('tree',data.catalog.length,'topics','tree'),
  metric('trend',data.emerging.size,'emerging','trend'),metric('alerts',unread(),'unread alerts','alerts'),
  fill(),span('scan-time'),span('next'),tool('settings','Settings',()=>navigate('settings')));
 if(searching)find.focus();
 updateLink();updateBar();
}
function updateLink(){
 const button=$('.update-link');if(!button)return;
 button.hidden=!releaseInfo.available;
 if(releaseInfo.available)button.title='Review SignalWatch '+releaseInfo.latest;
}
function updateBar(){
 if(!data||sharing||!$('#clock'))return;
 const now=new Date(),cfg=data.config,iso=now.toISOString();
 $('#local-time').textContent=now.toTimeString().slice(0,8);
 $('#clock').textContent=iso.slice(11,19);
 $('#today').textContent=iso.slice(0,10);
 const scan=$('#scan'),active=!!progress.active;
 if(scan.disabled!==active||active){
  scan.disabled=active;
  scan.replaceChildren(icon('refresh',16),active?progress.finished+' / '+progress.total:'Scan now');
 }
 scan.title=cfg.lastRun?'Last scan · '+stamp(cfg.lastRun):'Collect the latest news';
 const enabled=data.sources.filter(s=>s.enabled);
 const working=enabled.some(s=>s.checked&&!s.error);
 const live=cfg.automatic&&enabled.length>0;
 const retry=Date.parse(progress.retry)||0;
 const status=active?'Scanning':!enabled.length?'No sources':!live?'Paused':retry?'Retry pending':!cfg.lastRun?'Starting':working?'Monitoring':'Offline';
 $('.run-label').textContent=status;
 $('.run-state .light').classList.toggle('idle',!active&&!(live&&working));
 const last=cfg.lastRun;
 $('.scan-time').textContent=last?'Last scan '+ago(last).toLowerCase():'';
 const due=retry||(last?Date.parse(last)+cfg.intervalHours*3600000:0);
 const left=Math.ceil(Math.max(0,due-now)/1000);
 const time=[Math.floor(left/3600),Math.floor(left/60)%60,left%60].map(x=>String(x).padStart(2,'0')).join(':');
 $('.next').textContent=active?'Checking '+progress.finished+' / '+progress.total:
   !live?'Manual scans':!left?'Scan pending':(retry?'Retry in ':'Next scan in ')+time;
 if($('#snooze-state')&&Boolean(Date.parse(cfg.snoozeUntil)>now)!==($('#snooze-state').dataset.paused==='true'))
  $('#snooze-state').replaceWith(snoozeControls());
}
function peakPanel(){
 const week=data.week;
 const peak=week.reduce((best,i)=>!best||i.score>best.score?i:best,null);
 const value=peak?.score||0;
 const tone=peak?.urgent?red:value>=60?amber:consoleCyan;
 const gauge=svg('svg',{viewBox:'0 0 260 156',class:'gauge','aria-hidden':'true'});
 const polar=(v,r)=>{const a=(v*2.20-200)*Math.PI/180;return [130+Math.cos(a)*r,121+Math.sin(a)*r]};
 const arc=(start,end,r)=>'M'+polar(start,r)+' A'+r+' '+r+' 0 '+((end-start)>81.82?1:0)+' 1 '+polar(end,r);
 const path=(d,c,w)=>gauge.append(svg('path',{d,fill:'none',stroke:c,'stroke-width':w}));
 path(arc(0,100,87),'#1c4149',1);
 for(let i=0;i<50;i++){
  const v=i*2,c=v>=80?red:v>=60?amber:v>=40?'#74e5b3':consoleCyan;
  path(arc(v,v+1.58,99),v<value?c:'#20434a',10);
 }
 for(let v=0;v<=100;v+=2)
  path('M'+polar(v,108)+'L'+polar(v,v%10?111:116),v<=value?'#90d0cf':'#3f7075',v%10?1:1.6);
 for(const v of [0,25,50,75,100]){
  const [x,y]=polar(v,76);
  gauge.append(svg('text',{x,y:y+3,'text-anchor':'middle',fill:'#81a7ae','font-size':10},String(v)));
 }
 if(peak)path('M'+polar(value,90)+'L'+polar(value,115),'#f8ffff',2);
 gauge.append(svg('text',{x:130,y:117,'text-anchor':'middle',class:'peak-number',fill:tone},peak?String(value):'—'),
  svg('text',{x:130,y:137,'text-anchor':'middle',class:'gauge-caption',fill:'#a3c6c9'},'OUT OF 100'));
 const face=action(el('button','gauge-face',gauge),()=>peak?showStory(peak.story.url):navigate('feed'));
 face.setAttribute('aria-label',peak?'Open highest scoring story, '+value+' out of 100':'Open news feed');
 hint(face,peak?peak.story.title:'No coverage in the last 7 days');
 const metric=(key,text,n,c)=>color(action(el('button','gauge-metric',span('num',num(n)),text),
  ()=>navigate('feed',{view:key,range:7})),c);
 if(peak)storyTarget(face,peak);
 return div('panel priority-panel',panelHead('priority','Peak story score',small('7D')),face,
  div('gauge-stats',metric('high','High priority',week.filter(i=>i.score>=60).length,amber),
   metric('urgent','Urgent',week.filter(i=>i.urgent).length,red)));
}
function momentumPanel(){
 const rising=data.result.trends.filter(t=>t.emerging);
 const list=(rising.length?rising:data.result.trends).slice(0,6);
 return div('panel momentum-panel',panelHead('trend',rising.length?'Rising topics':'Top topics',tool('arrow','See all topics',()=>gotoPage('trend'))),
  !list.length?blank('Tracking coverage','Topic activity will appear here.'):
  slot('trending','trending',list.map(t=>{
   const v=buckets(data.week.filter(i=>i.terms.includes(t.name)),7);
   const open=action(el('button','trend-item',span('clip',t.name),spark(v,consoleCyan,true),delta(t)),
    ()=>navigate('feed',{term:t.name,range:7}));
   return keywordTarget(hint(open,t.name+' · '+num(t.recent)+' stories in 7 days'),t.name);
  })));
}
function fieldsPanel(){
 const counts=new Map();
 for(const i of data.week){
  const fields=new Set([groupOf(i),...i.topics.map(t=>data.byTopic.get(t)).filter(Boolean)]);
  for(const g of fields)counts.set(g,(counts.get(g)||0)+1);
 }
 const list=[...counts].sort((a,b)=>b[1]-a[1]);
 return div('panel fields-panel',panelHead('layers','Field coverage',small('7D')),
  !list.length?blank('No recent stories'):slot('field-list','fields',list.map(([g,n])=>{
   const bar=el('i');bar.style.width=(n/list[0][1]*100)+'%';
   const node=el('button','field-line',row(span('clip',g),fill(),span('num',num(n))),div('meter',bar));
   return keywordTarget(action(hint(node,g+' · '+n+' stories'),()=>navigate('feed',{group:g,range:7})),g);
  })));
}
function sourcePanel(){
 // One proportional band per state keeps every enabled feed in view, even on narrow screens.
 const counts={online:0,quiet:0,pending:0,offline:0};
 for(const s of data.sources){
  if(s.enabled)counts[s.error?'offline':!s.checked?'pending':stale(s)?'quiet':'online']++;
 }
 const {online,quiet,pending,offline}=counts,up=online+quiet,total=up+pending+offline;
 const bands=Object.entries(counts).filter(([,n])=>n).map(([state,n])=>{
  const band=hint(span(state),num(n)+' '+(state==='online'?'current':state));
  band.style.flexGrow=String(n);
  return band;
 });
 const status=!total?span('empty','No enabled feeds'):
  offline?span('offline',offline===total?'All offline':num(offline)+' offline'):
  pending?span('pending',pending===total?'Awaiting scan':num(pending)+' pending'):
  quiet?span('quiet',num(quiet)+' quiet'):span('online','Online');
 const line=span('health-line',total?span('online-total',up,small('/'+total)):null,
  up&&online!==total&&total<1000?span('health-caption','online'):null,status);
 const summary='Open sources · '+(total?num(up)+' of '+num(total)+' online · '+bands.map(b=>b.title).join(' · '):'No enabled feeds');
 const control=hint(el('button','source-body',line,span('segments',bands)),summary);
 control.setAttribute('aria-label',summary);
 return div('panel source-panel',panelHead('sources','Source health',reviewFeedsLink()),
  action(control,()=>navigate('sources')));
}
function activityPanel(){
 const v=buckets(data.week,24,1),count=v.reduce((a,b)=>a+b,0);
 const bars=div('activity-bars',v.map((n,i)=>{
  const bar=span('volume');bar.style.height=Math.max(2,n/Math.max(1,...v)*100)+'%';
  return hint(bar,num(n)+' stories · '+(24-i)+'–'+(23-i)+'h ago');
 }));
 bars.setAttribute('role','img');bars.setAttribute('aria-label','Hourly story counts, oldest first · '+v.join(', '));
 return div('panel activity-panel',panelHead('pulse','News volume',small('24H')),
  action(el('button','activity-body',row(span('online-total',num(count)),span('muted','stories')),bars,
   div('axis',span('','−24h'),span('','−12h'),span('','Now'))),()=>navigate('feed',{view:'latest',range:1})));
}
function commandPanel(){
 return div('panel actions-panel',panelHead('overview','Workspace',tool('plus','Add watch term',()=>askTerm('watch'))),
  slot('launch-list','launch',workspace.map(k=>navButton(k,true))));
}
function overview(){
 if(state.mapOnly)return div('map-focus',worldPanel());
 const f={view:state.tab};
 const table=div('panel broadcast',panelHead('feed','News feed',
   tabs([['top','Top stories'],['latest','Latest'],['emerging','Emerging'],['urgent','Urgent']],state.tab,v=>{state.tab=v;render()}),
   tool('arrow','Open feed',()=>navigate('feed',f))),
  slot('news-window','news-'+state.tab,storyTable(filtered(f),50)));
 return div('board',div('left-stack',peakPanel(),momentumPanel(),fieldsPanel()),
  div('center-stack',worldPanel(),table),div('right-stack',sourcePanel(),activityPanel(),commandPanel()));
}
