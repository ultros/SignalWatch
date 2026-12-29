'use strict';
// Candidates are text-only records. No link or image from a candidate is opened here.
(() => {
 const groups={
  inbox:['Inbox','feedReview','Feeds ready for your approval'],
  failures:['Failing feeds','pulse','Check failures and possible replacements'],
  filtered:['Filtered','shield','Duplicates, weak sources and blocked feeds'],
  dismissed:['Dismissed','restore','Restore a previously dismissed candidate']
 };
 const states={ready:['Ready',colors[0]],weak:['Weak',colors[3]],duplicate:['Duplicate',colors[2]],
  blocked:['Blocked',colors[5]],dismissed:['Dismissed',colors[1]]};
 const options={
  inbox:[['','All scores'],['high','85 and up'],['medium','Below 85']],
  failures:[['','All failing feeds'],['dead','Likely dead'],['options','With suggestions']],
  filtered:[['','All reasons'],['duplicate','Duplicate'],['weak','Weak'],['blocked','Blocked']],
  dismissed:[['','All dismissed']]
 };
 const view={tab:'inbox',query:'',filter:'',limit:24,criteria:false};
 let snapshot={candidates:[],failures:[],enabled:false,busy:false,processed:0,total:0},mounted;
 const lookup=url=>data.sources.find(s=>s.url===url);
 const candidate=url=>snapshot.candidates.find(c=>c.url===url);
 const request=(action,values={})=>send('feedReview',{action,...values});
 const host=url=>{try{return new URL(url).hostname}catch{return 'Address unavailable'}};
 const address=url=>el('code','fr-address',url);
 const date=t=>t&&Number.isFinite(Date.parse(t))?stamp(t):'Unavailable';
 const latest=t=>t&&Number.isFinite(Date.parse(t))?ago(t):'Unknown';
 const reason=c=>c.reason||({ready:'Eligible for review.',weak:'Below the current quality requirements.',
  duplicate:'Overlaps existing coverage.',blocked:'Did not pass feed checks.',dismissed:'Removed from the review queue.'})[c.status];
 const status=c=>chip(...(states[c.status]||['Unavailable',colors[3]]));
 const quality=c=>Number.isFinite(c.quality)?Math.max(0,Math.min(100,Math.round(c.quality))):null;
 const copy=url=>tool('copy','Copy feed address',()=>send('copyText',{text:url}));
 function details(c){
  return div('fr-origin',label('Feed address'),row(address(c.url),copy(c.url)),
   label('Discovered from'),address(c.origin||'Origin unavailable'));
 }
 function stats(c){
  const q=quality(c);
  const bar=el('meter','fr-meter');
  bar.min=0;bar.max=100;bar.low=65;bar.high=85;bar.optimum=100;bar.value=q||0;
  bar.setAttribute('aria-label','Feed quality out of 100');
  return div('fr-stats',
   div('fr-stat',label('Quality'),row(span('fr-value',q==null?'—':q+' / 100'),q==null?null:bar)),
   div('fr-stat',label('Entries'),span('fr-value',num(c.entries||0))),
   hint(div('fr-stat',label('Latest item'),span('fr-value',latest(c.latest))),date(c.latest)),
   hint(div('fr-stat',label('Last check'),span('fr-value',latest(c.checked))),date(c.checked)));
 }
 function feedIdentity(c){
  return div('fr-identity',div('fr-flex',status(c),small(c.group||'Other')),title(c.name||host(c.url)),address(host(c.url)));
 }
 function staleSelection(){
  closeDialog();toast('This feed changed during review. Check the current status and try again.');
 }
 function canApprove(c,replaceUrl){
  const current=candidate(c.url);
  return current?.status==='ready'&&current.checked===c.checked&&!lookup(c.url)&&(!replaceUrl||
   (lookup(replaceUrl)?.enabled&&snapshot.failures.some(f=>f.url===replaceUrl&&
    f.suggestions?.some(s=>s.kind==='candidate'&&s.url===c.url))));
 }
 function approve(c,replaceUrl){
  if(!canApprove(c,replaceUrl)){staleSelection();return}
  const original=replaceUrl?lookup(replaceUrl):null;
  const confirm=btn(original?'Approve and replace':'Approve feed','check',()=>{
   if(snapshot.busy){toast('Wait for the current check to finish.');return}
   if(!canApprove(c,replaceUrl)){staleSelection();return}
   closeDialog();
   request('approve',original?{url:c.url,replaceUrl}:{url:c.url});
  },'primary fr-confirm');
  const cancel=btn('Cancel',null,closeDialog);
  modal(title(original?'Replace this source?':'Add this feed to Sources?'),
   div('fr-dialog',
    original?div('fr-previous',label('Disable'),title(original.name,3),address(original.url)):null,
    div('fr-new',label('Enable'),title(c.name||host(c.url),3),address(host(c.url)),address(c.url)),
    muted(original?'After approval the old feed will be disabled. Its collected stories and favorites stay in your library. You can enable it again in Sources.':
     'This adds the publisher to your monitored feeds. Future scans can collect its articles.'),
    small('SignalWatch checks safety, quality and duplicates again before making the change.')),
   div('fr-flex',cancel,fill(),confirm));
  popup.scrollTop=0;cancel.focus();
 }
 function change(c,action){
  if(snapshot.busy){toast('Wait for the current check to finish.');return}
  if(candidate(c.url)?.status!==c.status){staleSelection();return}
  closeDialog();request(action,{url:c.url});
 }
 function actions(c,replaceUrl){
  const dismissed=c.status==='dismissed',eligible=c.status==='ready'&&!lookup(c.url);
  const action=replaceUrl?'Approve replacement':'Approve';
  return div('fr-flex fr-actions',
   dismissed?btn('Undo dismissal','restore',()=>change(c,'undo'),'button slim fr-undo'):
    btn('Dismiss','close',()=>change(c,'dismiss'),'button slim fr-dismiss'),
   !dismissed?btn('Recheck','refresh',()=>change(c,'recheck'),'button slim fr-recheck'):null,fill(),
   eligible?btn(action,'check',()=>approve(c,replaceUrl),'primary slim fr-approve'):null);
 }
 function preview(c,replaceUrl){
  const headlines=Array.isArray(c.headlines)?c.headlines:[];
  modal(title('Feed preview'),div('fr-dialog',feedIdentity(c),details(c),stats(c),
   div('fr-reason',reason(c)),label('Sample headlines'),
   headlines.length?el('ol','fr-headlines',headlines.map(text=>el('li','',text))):small('No headlines are available for this feed.'),
   small('Last checked · '+date(c.checked)+'   /   Latest entry · '+date(c.latest)),
   small('Publisher text appears as supplied. Previewing does not load external pages.')),
   actions(c,replaceUrl));
  popup.scrollTop=0;
 }
 function context(c){
  const hidden=c.status==='dismissed';
  return [{heading:c.name||host(c.url)},choice('Preview feed','feed',()=>preview(c)),
   ...(c.status==='ready'&&!lookup(c.url)?[choice('Approve feed…','check',()=>approve(c))]:[]),
   ...(hidden?[]:[choice('Recheck feed','refresh',()=>change(c,'recheck'))]),
   choice(hidden?'Undo dismissal':'Dismiss',hidden?'restore':'close',()=>change(c,hidden?'undo':'dismiss')),
   null,copyChoice('Copy feed address',c.url)];
 }
 function card(c){
  const line=div('panel fr-card',
   div('fr-header',feedIdentity(c),btn('Preview','feed',()=>preview(c),'button slim fr-preview')),
   details(c),stats(c),div('fr-reason',reason(c)),
   c.headlines?.length?div('fr-sample',label('Latest sample'),span('',c.headlines[0])):null,
   actions(c));
  line.dataset.status=c.status;
  return contextual(line,()=>context(c));
 }
 function actionForFailure(f,action){
  if(!lookup(f.url)?.enabled){toast('Enable the source before checking it.');return}
  if(action==='retry')send('scanOne',{url:f.url});
  else if(!snapshot.busy)request('find',{url:f.url});
 }
 function existing(url){
  const source=lookup(url);
  if(source)navigate('sources',{sourceSearch:source.name});
  else staleSelection();
 }
 function suggestion(f,s){
  const c=candidate(s.url),known=lookup(s.url);
  const item=div('fr-suggestion',
   div('fr-flex',title(s.name||known?.name||c?.name||host(s.url),3),fill(),
    known?chip(known.enabled?'In Sources':'Disabled',colors[1]):c?status(c):null),
   address(s.url),small(s.reason||'Related publisher coverage.'),
   known?btn('View in Sources','right',()=>existing(s.url),'button slim fr-existing'):
   s.kind==='candidate'&&c?div('fr-flex',
    btn('Preview','feed',()=>preview(c,f.url),'button slim fr-preview'),fill(),
    c.status==='ready'&&lookup(f.url)?.enabled?btn('Replace feed','refresh',()=>approve(c,f.url),'primary slim fr-replace'):null):
   small('This suggestion is no longer in the inbox. Check again for alternatives.'));
  return item;
 }
 function failure(f){
  const s=lookup(f.url),alternates=f.suggestions||[];
  const find=btn('Find alternatives','search',()=>actionForFailure(f,'find'),'button slim fr-find');
  const retry=btn('Retry feed','refresh',()=>actionForFailure(f,'retry'),'button slim fr-retry');
  retry.dataset.frFeed=find.dataset.frFeed=f.url;
  retry.disabled=!s?.enabled||!!progress.active;
  find.disabled=!s?.enabled||snapshot.busy;
  const line=div('panel fr-card fr-failure',
   div('fr-flex',chip(f.dead?'Likely dead':'Unavailable',f.dead?colors[5]:colors[3]),small(s?.group||'Other'),
    fill(),small(num(f.failures)+' failed checks')),
   title(s?.name||host(f.url)),address(f.url),div('fr-reason',f.error||'Feed check failed.'),
   div('fr-flex',small('First failure · '+date(f.since)),small('Latest · '+date(f.last))),
   div('fr-flex',find,retry,fill(),s?menuLink('View source',()=>existing(f.url)):null),
   label('Replacement suggestions'),alternates.length?alternates.map(a=>suggestion(f,a)):
    small('No matching alternatives yet. Find alternatives checks this publisher and related sites.'));
  return contextual(line,()=>[{heading:s?.name||host(f.url)},
   choice('Find alternatives','search',()=>actionForFailure(f,'find'),{disabled:find.disabled}),
   choice('Retry feed','refresh',()=>actionForFailure(f,'retry'),{disabled:retry.disabled}),
   ...(s?[choice('View in Sources','sources',()=>existing(f.url))]:[]),null,copyChoice('Copy feed address',f.url)]);
 }
 function customPage(){
  const field=input('https://news.example.org/', '',2048);field.type='url';field.autocomplete='off';field.spellcheck=false;
  field.id='fr-url';field.setAttribute('aria-label','Public publisher page URL');
  function submit(){
   if(snapshot.busy){toast('Wait for discovery to finish before checking another page.');return}
   const raw=field.value.trim();
   let url;
   try{url=new URL(raw)}catch{}
   if(!url||!/^https:\/\//i.test(raw)||url.protocol!=='https:'||url.username||url.password||url.port||
      /[\s\\%@#]/.test(raw)||!url.hostname.includes('.')||/^\d+(?:\.\d+){3}$/.test(url.hostname)||
      /\.(localhost|local|localdomain|internal|lan|home|arpa|onion)\.?$/i.test(url.hostname)){
    toast('Enter a public HTTPS address without credentials or a custom port.');field.focus();return;
   }
   if(raw.includes('?')&&!/^\?(?:(?:feed|format|output|type|view)=(?:rss2?|atom|rdf)|type=100)$/i.test(url.search)){
    toast('Remove query parameters and use the public publisher page.');field.focus();return;
   }
   closeDialog();request('page',{url:raw});
  }
  field.onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();submit()}};
  modal(title('Check a publisher page'),muted('Look for published RSS or Atom links on a public page. Any candidates return here for review.'),
   field,small('Use a public address without session links, access tokens or other private data.'),
   div('fr-flex',btn('Cancel',null,closeDialog),fill(),btn('Check page','search',submit,'primary fr-submit')));
  popup.scrollTop=0;field.focus();
 }

 const descriptions={
  inbox:['No feeds waiting for approval','Discover feeds now or check a publisher page. New candidates appear here after screening.'],
  filtered:['No filtered feeds','Weak results, duplicates and blocked addresses will appear here with a reason.'],
  failures:['No recorded failures','A feed is flagged as likely dead after at least three failures spanning 24 hours.'],
  dismissed:['No dismissed feeds','Dismiss a candidate to set it aside. You can bring it back at any time.']
 };
 function inGroup(c,tab){
  if(tab==='inbox')return c.status==='ready';
  if(tab==='dismissed')return c.status==='dismissed';
  return tab==='filtered'&&['weak','duplicate','blocked'].includes(c.status);
 }
 function searchText(item){
  if(view.tab==='failures'){
   const s=lookup(item.url);
   return [s?.name,s?.group,item.url,item.error,...(item.suggestions||[]).flatMap(a=>[a.name,a.url])].join(' ');
  }
  return [item.name,item.group,item.url,item.origin,item.reason,...(item.headlines||[])].join(' ');
 }
 function matches(item){
  const filter=view.filter;
  if(filter==='dead')return item.dead;
  if(filter==='options')return item.suggestions?.length;
  if(filter==='high')return quality(item)>=85;
  if(filter==='medium')return quality(item)<85;
  return !filter||item.status===filter;
 }
 function setTab(tab){
  view.tab=tab;view.query='';view.filter='';view.limit=24;
 }
 function explanation(){
  const details=el('details','fr-criteria',
   el('summary','',icon('shield',16),'How screening and replacements work'),
   div('fr-criteria-grid',
    div('',title('Feed quality',3),muted('A feed needs 65/100, at least three entries and a story from the past 45 days. In a sample of up to 20, at least half must have dates, half must link to the publisher and half must have distinct, descriptive headlines. Summaries also count toward the score.')),
    div('',title('Safety and overlap',3),muted('Discovery checks public HTTPS feeds from the same publisher. Previews display text only. A score cannot verify a claim. Existing feeds and samples with at least two matches covering 60% or more are filtered.')),
    div('',title('Failing feeds',3),muted('A feed may be dead after three failures spanning 24 hours. Widespread outages and local access errors can suppress the flag. A replacement pauses the original and keeps its stories.'))));
  details.open=view.criteria;
  details.ontoggle=()=>{if(details.isConnected)view.criteria=details.open};
  return details;
 }
 function feedReviewPage(){
  const focused=document.activeElement;
  const range=focused?.matches?.('.fr-search')?[focused.selectionStart,focused.selectionEnd]:null;
  const run=btn('Discover now','refresh',()=>{if(!snapshot.busy)request('run')},'primary fr-run');
  const page=btn('Check a page','search',customPage,'button fr-page');
  const automatic=toggle(snapshot.enabled,()=>request('automatic',{enabled:!snapshot.enabled}),'Automatic feed discovery');
  const when=small(''),summary=span('fr-summary'),step=span('fr-step');
  summary.setAttribute('aria-live','polite');
  const meter=el('progress','fr-track');
  meter.setAttribute('aria-label','Discovery progress');
  const autoHint=small('');
  const tools=div('panel fr-tools',
   div('fr-header',div('fr-auto',
    div('fr-flex',icon('feedReview',21),title('Automatic discovery'),automatic),
    autoHint),
    div('fr-flex',btn('Sources','sources',()=>navigate('sources'),'button'),page,run)),
   div('fr-progress',div('fr-flex',step,summary,when),meter),explanation());
  const search=input('Search names, domains and headlines',view.query,180);
  search.type='search';search.className='fr-search';
  const filter=select(options[view.tab],view.filter,value=>{view.filter=value;view.limit=24;draw()});
  filter.className='fr-kind';filter.setAttribute('aria-label','Filter results');
  const total=small('');total.setAttribute('role','status');
  const list=div('fr-list'),more=btn('Show more','plus',()=>{view.limit+=24;draw()},'button more fr-more');
  const clear=btn('Clear filters',null,()=>{setTab(view.tab);search.value='';filter.value='';draw();search.focus()},'link fr-clear');
  const counts={},tabs={};
  const nav=div('fr-tabs',Object.entries(groups).map(([id,[caption,glyph,tip]])=>{
   counts[id]=span('fr-count','0');
   const tab=btn([span('',caption),fill(),counts[id]],glyph,()=>{
    setTab(id);search.value='';
    filter.replaceChildren(...options[id].map(([v,t])=>new Option(t,v)));
    filter.value='';draw();
   },'fr-tab');
   tab.dataset.frTab=id;tabs[id]=tab;
   return hint(tab,tip);
  }));
  nav.setAttribute('role','group');nav.setAttribute('aria-label','Feed review sections');
  const root=div('stack fr-page-body',tools,nav,
   div('fr-flex fr-bar',search,filter,clear,fill(),total),list,more);
  function updateCounts(){
   for(const id of Object.keys(groups)){
    const n=id==='failures'?snapshot.failures.length:snapshot.candidates.filter(c=>inGroup(c,id)).length;
    counts[id].textContent=num(n);
    tabs[id].setAttribute('aria-pressed',String(view.tab===id));
    tabs[id].setAttribute('aria-label',groups[id][0]+' · '+num(n));
   }
  }
  function updateHeader(){
   const {busy,processed,enabled,lastRun}=snapshot;
   run.disabled=page.disabled=!!busy;
   automatic.classList.toggle('on',!!enabled);automatic.setAttribute('aria-checked',String(!!enabled));
   autoHint.textContent=!enabled?'Off · Enable for daily checks while automatic scans are on.':
    !data.config.automatic?'Paused while automatic news scans are off.':'Checks active publishers and selected public sites daily. New feeds need approval.';
   const count=Number(snapshot.total)||0;
   step.textContent=busy?(count?'Checking '+num(processed||0)+' / '+num(count):'Discovering…'):'Idle';
   when.textContent=lastRun?'Last discovery · '+date(lastRun):'No completed discovery runs';
   summary.textContent=typeof snapshot.summary==='string'&&snapshot.summary?snapshot.summary:
    busy?'Looking for publisher feeds':'New feeds require approval.';
   meter.hidden=!busy;
   if(count){meter.max=count;meter.value=processed||0}
   else meter.removeAttribute('value');
   root.classList.toggle('fr-busy',!!busy);
   for(const btn of root.querySelectorAll('.fr-approve,.fr-dismiss,.fr-undo,.fr-recheck,.fr-replace'))btn.disabled=!!busy;
   for(const btn of root.querySelectorAll('.fr-find'))btn.disabled=!!busy||!lookup(btn.dataset.frFeed)?.enabled;
   updateCounts();
  }
  function draw(){
   const failed=view.tab==='failures';
   const candidates=failed?snapshot.failures:snapshot.candidates.filter(c=>inGroup(c,view.tab));
   const query=view.query.trim().toLowerCase().split(/\s+/).filter(Boolean);
   const rows=candidates.filter(item=>{
    if(!matches(item))return false;
    if(!query.length)return true;
    const text=searchText(item).toLowerCase();
    return query.every(word=>text.includes(word));
   });
   rows.sort(failed?(a,b)=>Number(b.dead)-Number(a.dead)||b.failures-a.failures:
    view.tab==='inbox'?(a,b)=>quality(b)-quality(a):(a,b)=>Date.parse(b.checked)-Date.parse(a.checked));
   const previous=document.activeElement;
   const index=[...list.querySelectorAll('button')].indexOf(previous);
   const count=Math.min(rows.length,view.limit);
   const filtered=!!(view.filter||view.query);
   total.textContent=num(count)+' of '+num(rows.length)+(filtered?' matches':'');
   clear.hidden=!filtered;filter.hidden=view.tab==='dismissed';more.hidden=rows.length<=view.limit;
   if(count){
    list.replaceChildren(...rows.slice(0,view.limit).map(failed?failure:card));
   }else{
    const [heading,body]=filtered?['No matching feeds','Try a different phrase or clear your filters.']:descriptions[view.tab];
    list.replaceChildren(div('panel fr-empty',blank(heading,body,
     filtered?menuLink('Clear filters',()=>clear.click()):failed?menuLink('View Sources',()=>navigate('sources')):null)));
   }
   if(index>=0){
    const buttons=list.querySelectorAll('button');
    (buttons[Math.min(index,buttons.length-1)]||tabs[view.tab]).focus({preventScroll:true});
   }
   updateHeader();
  }
  search.oninput=()=>{view.query=search.value;view.limit=24;draw()};
  draw();
  if(range)requestAnimationFrame(()=>{
   if(root.isConnected&&!popup.open&&state.page==='feedReview'&&!sharing){
    search.focus({preventScroll:true});search.setSelectionRange(...range);
   }
  });
  mounted={root,draw,updateHeader};
  return root;
 }
 window.chrome.webview.addEventListener('message',e=>{
  const m=e.data;
  if(m.type==='feedReview'){
   snapshot={...snapshot,...m,candidates:Array.isArray(m.candidates)?m.candidates:snapshot.candidates,
    failures:Array.isArray(m.failures)?m.failures:snapshot.failures};
   // Keep the search field, text selection, focus and scroll containers mounted during progress.
   if(!mounted?.root.isConnected||state.page!=='feedReview'||sharing)return;
   if(snapshot.busy)mounted.updateHeader();
   else mounted.draw();
  }else if(m.type==='progress'&&mounted?.root.isConnected&&state.page==='feedReview'&&!sharing){
   for(const n of mounted.root.querySelectorAll('.fr-retry'))n.disabled=!!m.active||!lookup(n.dataset.frFeed)?.enabled;
  }
 });
 window.feedReviewPage=feedReviewPage;
})();
