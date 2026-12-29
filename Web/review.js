'use strict';
let sharing=false,registration={},reviewTab='changes',ratingFilter={field:'',pub:'',from:'',to:''};
paths.review='M5 4h14v17H5zM9 2v4h6V2zM8 13l3 3 5-6';
function stale(s){
 return s.enabled&&!s.error&&s.checked&&(!s.latestStory||age(s.latestStory)>=s.quietDays*day);
}
function measure(labelText,value,detail){
 return div('rev-measure',label(labelText),title(String(value),1),small(detail));
}
function shareScreen(){
 disposeMap();hideContext(false);popup.close();popup.replaceChildren();popupStory=null;
 $('#toast').classList.remove('visible');
 document.body.classList.add('console');
 $('#sidebar').replaceChildren();
 $('#toast').textContent='';
 $('#header').replaceChildren(row(icon('logo'),title('SignalWatch')),fill(),chip('Private',colors[0]),
  tool('min','Minimize to tray',()=>send('min')));
 $('#status').replaceChildren(small('Monitoring follows your existing schedule. Notifications are hidden.'),fill(),small('Ctrl + Shift + P'));
 main.replaceChildren(div('rev-curtain',div('panel padded stack',
  row(icon('shield',24),title('Screen-sharing privacy',1)),muted('Your feeds, research, settings and alerts are hidden.'),
  div('rev-counts',measure('Sources',data.sources.filter(s=>s.enabled).length,'Enabled'),
   measure('Stories',num(data.result.items.length),'In the index'),measure('Topics',data.catalog.length,'In the catalog')),
  btn('Reveal workspace','watch',()=>send('share'),'primary'))));
}
window.addEventListener('contextmenu',e=>{if(sharing){e.preventDefault();e.stopImmediatePropagation()}},true);
window.addEventListener('keydown',e=>{
 if(sharing&&!(e.ctrlKey&&e.shiftKey&&e.key.toLowerCase()==='p')&&!['Tab',' ','Enter'].includes(e.key)){
  e.preventDefault();e.stopImmediatePropagation();
 }
},true);
function enhanceAccess(){
 for(const node of document.querySelectorAll('button.places'))node.setAttribute('aria-label','List locations and story counts');
 for(const n of document.querySelectorAll('select:not([aria-label])')){
  n.setAttribute('aria-label',n.closest('.setting')?.querySelector('h3')?.textContent||
   n.previousElementSibling?.matches('.label')&&n.previousElementSibling.textContent||'Select option · '+(n.selectedOptions[0]?.textContent||''));
 }
 for(const n of document.querySelectorAll('button:not([aria-label])')){
  if(!n.textContent&&n.title)n.setAttribute('aria-label',n.title);
 }
 for(const n of main.querySelectorAll('canvas')){
  n.setAttribute('role','img');
  n.setAttribute('aria-label',n.classList.contains('poster')?'Report preview. Ranked entries follow.':
    n.classList.contains('world')?'Coverage map. Open the locations list for counts.':'Activity overlay');
 }
 for(const n of main.querySelectorAll('svg.spark')){
  n.setAttribute('role','img');n.removeAttribute('aria-hidden');
  n.setAttribute('aria-label',n.getAttribute('data-description')||'Coverage over time');
 }
}
function accessPanel(){
 return div('panel padded stack',row(icon('monitor'),title('Display & privacy')),
  setting('reduceMotion','Reduce motion','Stop map animation and interface transitions.'),
  setting('scalePercent','Interface size','Scale text and controls together.',[100,115,130,150].map(n=>[n,n+'%'])),
  btn('Screen-sharing privacy','shield',()=>send('share')),
  small('Ctrl + Shift + P hides or reveals your workspace. F6 moves focus to the current page.'));
}
function plusPanel(tab){
 return div('panel padded stack',row(chip('PLUS',colors[3]),title(tab==='replay'?'Historical replay':'Publisher impact')),
  muted(tab==='replay'?'Explore earlier rankings using the stories and revisions collected by a date.':
   'Compare today’s rankings with a second calculation excluding a publisher.'),
  small(data.storeEdition?'Verify your purchase with Microsoft Store to unlock this view.':
   'Available with SignalWatch Plus for Microsoft Store. Local registration does not unlock Store features.'),
  data.storeEdition?btn('Recheck Store license','refresh',()=>send('license')):menuLink('Explore story paths',()=>openDiscovery('events')));
}
function registrationPanel(){
 const r=registration,call=action=>send('registration',{action});
 const panel=div('panel padded stack registration-panel',
  row(icon('logo'),title('Edition & registration'),fill(),chip(data.plus?'Plus':data.storeEdition?'Store':'Free',colors[1])),
  data.storeEdition?btn('Recheck Store license','refresh',()=>send('license')):null,
  muted('Optional weekly registration with registration.derdynerdy.com. Sends a random installation token, version, edition and product. Your IP address is visible to the server. Inactive records expire after 90 days.'),
  menuLink('Privacy notice',()=>send('projectLink',{page:'privacy'})),
  small(r.deleting?'Check-ins stopped · deletion pending':r.active?'Enabled · Last confirmed '+stamp(r.last):'Local only · Registration disabled'),
  r.error?div('error',r.error):null,
  r.busy?small('Contacting the registration service…'):div('wrap',
   r.active?btn('Stop and delete registration','trash',()=>call('delete')):r.deleting?null:btn('Register online…','link',()=>call('enable')),
   r.deleting||r.active&&r.error?btn('Retry','refresh',()=>call('retry')):null),
  small('Free features work offline. Microsoft Store manages Plus purchases separately.'));
 return panel;
}
function revisionButton(s){
 return btn((s.revision||'Reviewed')+' · History','clock',()=>send('revisions',{url:s.url}),'button slim');
}
function showHistory(m){
 const s=data.byUrl.get(m.url)?.story;
 if(!s)return;
 modal(label('Revision history'),title(s.title),muted(s.summary),small('Current feed text · '+s.publisher),
  s.revision?btn('Mark reviewed','check',()=>{send('reviewChange',{url:s.url,through:s.changedAt});closeDialog()},'primary'):null,
  small('Labels are inferred from publisher wording. Verify corrections and withdrawals with the source.'),
  m.versions.map(v=>stack(el('hr'),label(v.kind+' · '+stamp(v.replacedAt)),title(v.title,3),muted(v.summary))));
}
function relatedRatings(item){
 const matches=data.result.items.filter(i=>i.story.vote&&i!==item&&(i.story.publisher===item.story.publisher||i.terms.some(t=>item.terms.includes(t))));
 if(!matches.length)return null;
 const section=el('details','rev-feedback',el('summary','',matches.length+' related ratings'),
  matches.slice(0,8).map(i=>row(btn((i.story.vote>0?'+ ':'− ')+i.story.title,null,()=>showStory(i.story.url),'text-btn'),
   tool('close','Clear rating',()=>send('vote',{url:i.story.url,value:0})))),
  menuLink('Manage ratings',()=>{reviewTab='ratings';navigate('review')}));
 return section;
}
function changeMute(term,off){
 if(off){send('mute',{term,add:false});return}
 modal(title('Checking recent coverage…'),muted(term));
 popup.dataset.mute=term;send('mutePreview',{term});
}
function confirmMute(m){
 if(!popup.open||popup.dataset.mute!==m.term)return;
 delete popup.dataset.mute;
 const duration=select([[7,'1 week'],[1,'24 hours'],[30,'30 days'],[0,'Until unmuted']],7,()=>{});
 duration.setAttribute('aria-label','Mute duration');
 modal(label('Mute preview · 30 days'),title(m.term),muted(m.alerts+' matching past alerts · '+m.count+' indexed stories'),
  small('Based on retained alerts and currently indexed stories. Missing history may lower the count.'),
  (m.examples.length?m.examples:m.sample).map(t=>small('• '+t)),
  row(duration,fill(),btn('Mute alerts','mute',()=>{send('mute',{term:m.term,add:true,days:+duration.value});closeDialog()},'primary')));
}
function ratingsView(items){
 const f=ratingFilter;
 const filter=(values,key,caption)=>{
  const list=[...new Set(values)].sort();
  if(!list.includes(f[key]))f[key]='';
  const field=select([['',caption],...list.map(x=>[x,x])],f[key],v=>{f[key]=v;render()});
  field.setAttribute('aria-label',caption);return field;
 };
 const date=(key,name)=>{
  const n=input(name,f[key]);n.type='date';n.onchange=()=>{f[key]=n.value;render()};
  return row(small(name),n);
 };
 const controls=div('controls',filter(items.flatMap(i=>i.terms),'field','All topics'),
  filter(items.map(i=>i.story.publisher),'pub','All publishers'),date('from','From'),date('to','Through'));
 const matches=items.filter(i=>{
  const t=i.story.ratedAt&&new Date(i.story.ratedAt).toLocaleDateString('sv-SE');
  return (!f.pub||i.story.publisher===f.pub)&&(!f.field||i.terms.includes(f.field))&&
   (!f.from||t&&t>=f.from)&&(!f.to||t&&t<=f.to);
 });
 const clear=()=>modal(title('Clear '+matches.length+' ratings?'),muted('This recalculates ranking and keeps favorites, categories and notes.'),
  row(btn('Cancel',null,closeDialog),fill(),btn('Clear ratings','trash',()=>{
   send('clearRatings',{urls:matches.map(i=>i.story.url)});closeDialog();
  },'primary')));
 return div('panel',controls,div('controls',muted('Date filters exclude ratings from older versions without a recorded date.'),fill(),
  matches.length?btn('Clear matching · '+matches.length,'trash',clear):null),
  matches.length?grid(['Rating','Headline','Publisher','Rated',''],matches.slice(0,state.limit).map(i=>[
   i.story.vote>0?'More':'Less',storyTarget(btn(i.story.title,null,()=>showStory(i.story.url),'text-btn'),i),
   i.story.publisher,i.story.ratedAt?stamp(i.story.ratedAt):'Legacy',btn('Undo',null,()=>send('vote',{url:i.story.url,value:0}),'button slim')])):
  blank('No matching ratings','Use More like this or Less like this on a story.'),
  matches.length>state.limit?btn('Show more','plus',()=>{state.limit+=50;render()},'button more'):null);
}
function reviewPage(){
 const items=data.result.items,changed=items.filter(i=>i.story.changedAt)
   .sort((a,b)=>Date.parse(b.story.changedAt)-Date.parse(a.story.changedAt));
 const rated=items.filter(i=>i.story.vote),quiet=data.sources.filter(stale);
 const needs=changed.filter(i=>i.story.revision).length;
 const nav=tabs([['changes','Revisions'],['ratings','Learned preferences'],['quiet','Quiet feeds']],reviewTab,v=>{reviewTab=v;state.limit=50;render()});
 const flags=i=>[i.story.saved?'Favorite':null,data.notices.some(n=>n.url===i.story.url)?'Alert':null,
   library.categories.some(c=>categoryContains(c,i.story.url))?'Filed':null,
   reportDraft.rows.some(r=>r.source===i.story.url)?'Report':null].filter(Boolean).join(' · ')||'Feed';
 const cards=div('rev-counts',measure('Needs review',needs,'Changed since collection'),measure('Learning',rated.length,'Ratings in use'),measure('Quiet feeds',quiet.length,'Online with older coverage'));
 return stack(cards,div('panel controls',nav,fill(),menuLink('Sources',()=>navigate('sources'))),
  reviewTab==='ratings'?ratingsView(rated):reviewTab==='quiet'?div('panel',
   div('controls',muted('A quiet source last published more than three typical intervals ago, with a minimum of 3 days and a maximum of 30. Empty feeds also appear here.')),
   quiet.length?grid(['Source','Affected field','Last publication','Last new entry','Threshold',''],quiet.map(s=>[
    s.name,s.group,stamp(s.latestStory),stamp(s.lastArrival),s.quietDays+' days',btn('Check','refresh',()=>send('scanOne',{url:s.url}),'button slim')])):
    blank('No quiet feeds','See Sources for connection errors.')):
   div('panel',div('controls',muted('Review publisher changes at the same article URL. Check the source before treating a wording change as a correction.')),
    changed.length?grid(['Status','Story','Linked to','Changed'],changed.slice(0,state.limit).map(i=>[
     revisionButton(i.story),storyTarget(btn(i.story.title,null,()=>showStory(i.story.url),'text-btn'),i),flags(i),stamp(i.story.changedAt)])):
    blank('No revisions yet','Changed headlines and summaries will appear on a later scan.'),
    changed.length>state.limit?btn('Show more','plus',()=>{state.limit+=50;render()},'button more'):null));
}
let directoryCache;
async function feedDirectory(){
 try{
  directoryCache??=await (await fetch('feed-directory.json')).json();
  if(sharing||state.page!=='sources')return;
  const search=input('Search publishers or coverage'),list=div('directory-results stack'),count=small('');
  const fields=[...new Set(directoryCache.map(s=>s.group))].sort();
  const field=select([['','All fields'],...fields.map(s=>[s,s])],'',draw);
  field.setAttribute('aria-label','Filter directory by field');
  const status=select([['','All feeds'],['missing','Not added'],['on','Enabled'],['off','Disabled']],'',draw);
  status.setAttribute('aria-label','Filter directory by status');
  const known=new Map(data.sources.map(f=>[new URL(f.url).href,f.enabled]));
  const apply=div('directory-action');
  count.setAttribute('aria-live','polite');
  function add(indexes){send('addDirectory',{indexes})}
  function draw(){
   const q=search.value.trim().toLowerCase(),rows=[],missing=[];
   directoryCache.forEach((s,n)=>{
    const url=new URL(s.url),enabled=known.get(url.href);
    const current=enabled===undefined?'missing':enabled?'on':'off';
    if((field.value&&s.group!==field.value)||(status.value&&status.value!==current)||
      !(s.name+' '+s.group+' '+s.why+' '+url.hostname).toLowerCase().includes(q))return;
    const canAdd=current==='missing';
    if(canAdd)missing.push(n);
    const control=canAdd?btn('Add','plus',()=>add([n]),'button slim'):
      chip(enabled?'Enabled':'Disabled',enabled?colors[0]:'#91aab6');
    if(canAdd)control.setAttribute('aria-label','Add '+s.name);
    rows.push(div('directory-line',row(chip(s.core?'Core':'#'+(n+1),s.core?colors[1]:colors[0]),title(s.name,3),fill(),control),
     small(s.group+' · '+url.hostname),muted(s.why)));
   });
   list.replaceChildren(...(rows.length?rows:[muted('No matching feeds. Try another field or search term.')]));
   list.scrollTop=0;
   count.textContent=rows.length+' of '+directoryCache.length+' feeds · '+missing.length+' missing';
   const all=btn(missing.length?'Add all '+missing.length:'All added',missing.length?'plus':'check',()=>add(missing),'primary');
   all.disabled=!missing.length;
   apply.replaceChildren(count,fill(),all);
  }
  search.oninput=draw;draw();
  modal(title('Feed directory'),muted('Adding feeds checks their public sites and can restore removed sources. Disabled feeds stay off.'),
   div('directory-filters',search,field,status),apply,list);
  popup.className='modal directory';popup.scrollTop=0;search.focus();
 }catch{toast('Could not open the local directory.')}
}
window.chrome.webview.addEventListener('message',e=>{
 const m=e.data;
 if(m.type==='registration'){
  registration=m;const p=$('.registration-panel');if(p&&!sharing)p.replaceWith(registrationPanel());
 }
 if(sharing)return;
 if(m.type==='history')showHistory(m);
 if(m.type==='mutePreview')confirmMute(m);
});
