'use strict';
// Sources, outcomes and scores come only from the local notebook and feed index.
(() => {
 Object.assign(paths,{
  notebook:'M6 3h13v18H6a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2 M8 3v18 M11 8h5m-5 4h4',
  compare:'M3 6h15l-3-3m3 3-3 3M21 18H6l3-3m-3 3 3 3M3 11v2m18-2v2',
  forecast:'M20 11v1a8 8 0 1 1-8-8h1M16 12a4 4 0 1 1-4-4M12 12l9-9m0 0v4m0-4h-4'
 });
 const views={
  claims:['Compare claims','Compare two sources','compare','Choose two articles and keep their competing figures, dates or statements side by side.'],
  promises:['Promises','Track a promise','clock','Set a due date and keywords to spot commitments that pass without follow-up coverage.'],
  predictions:['Predictions','Record a prediction','forecast','Write a testable yes-or-no forecast. Return on the check-in date to score it against the outcome.'],
  hardware:['Hardware','Track a product','hardware','Build a product timeline from the first demonstration to independent reviews and support updates.']
 };
 const stages={prototype:'Prototype',review:'Independent review',available:'Available',field:'Field results',support:'Support'};
 const decisions={claims:{resolved:'Resolved'},promises:{met:'Delivered',missed:'Missed',cancelled:'Cancelled'},
  predictions:{yes:'Happened',no:'Did not happen',void:'Void'}};
 const active={tab:'claims',filter:'all',limit:20};
 const entries=()=>data.config.notebook||[];
 const sourceOf=i=>i&&i.story;
 const dateKey=(date=new Date(),extra=0)=>{
  const local=new Date(date);
  local.setDate(local.getDate()+extra);
  return [local.getFullYear(),String(local.getMonth()+1).padStart(2,'0'),String(local.getDate()).padStart(2,'0')].join('-');
 };
 const niceDate=date=>new Date(date.length===10?date+'T12:00:00':date).toLocaleDateString(undefined,
  {month:'short',day:'numeric',year:'numeric'});
 const daysLeft=date=>Math.round((Date.parse(date)-Date.parse(dateKey()))/day);
 const deadline=date=>{
  const n=daysLeft(date);
  return n<0?-n+'d overdue':n===0?'Due today':n===1?'Due tomorrow':'Due in '+n+'d';
 };
 const phrase=t=>t.toLowerCase().normalize('NFKC').match(/[\p{L}\p{N}]+/gu)||[];
 const articleWords=new WeakMap();
 function words(s){
  if(!articleWords.has(s))articleWords.set(s,new Set(phrase(s.title+' '+s.summary)));
  return articleWords.get(s);
 }
 const figures=/[$€£¥]?\d+(?:[.,:\-/]\d+)*(?:\s*(?:million|billion|trillion|thousand|percent|days?|months?|years?|hours?|weeks?|km|miles?|gb|tb|mw|kw|mn|bn|kg|k|m|b)\b|%)?/gi;
 const numeric=s=>(s.match(figures)||[]).map(x=>x.toLowerCase().replace(/\s+/g,''));
 function highlight(s){
  const parts=[];let at=0;
  for(const m of s.matchAll(figures)){
   parts.push(s.slice(at,m.index),el('mark','',m[0]));at=m.index+m[0].length;
  }
  return div('nb-statement',parts,s.slice(at));
 }
 const common=new Set(('into will have news year says after with from about this when over than could their more first latest '+
   'that what under plans launch launches update market launch tech report reports billion million percent thousand '+
   'months week years days january february march april june july august september october november december').split(' '));
 function headlineTokens(s){
  return new Set(phrase(s.title).filter(w=>w.length>=4&&!common.has(w)&&!/\d/.test(w)));
 }
 function similar(a,b){
  let score=0;
  for(const word of a)if(b.has(word))score++;
  return score;
 }
 // Suggestions are prompts for a human comparison, never an automatic verdict.
 function claimPairs(items){
  const headlines=items.slice(0,1000).map(sourceOf).map(s=>({s,words:headlineTokens(s),numbers:numeric(s.title)}))
    .filter(x=>x.numbers.length&&x.words.size>=2);
  const index=new Map(),pairs=[];
  for(const a of headlines){
   const pool=new Set();
   for(const w of a.words){
    if(!index.has(w))index.set(w,[]);
    const matches=index.get(w);
    for(const b of matches)pool.add(b);
    matches.unshift(a);if(matches.length>20)matches.pop();
   }
   for(const b of pool){
    if(a.s.publisher===b.s.publisher||a.numbers.join()===b.numbers.join()||
       Math.abs(Date.parse(a.s.published)-Date.parse(b.s.published))>day*30)continue;
    const overlap=similar(a.words,b.words);
    const ratio=overlap/Math.min(a.words.size,b.words.size);
    if(overlap>=2&&ratio>=.4)pairs.push({a:a.s,b:b.s,score:overlap+ratio});
   }
  }
  const result=[],used=new Set();
  for(const pair of pairs.sort((a,b)=>b.score-a.score)){
   if(used.has(pair.a.url)||used.has(pair.b.url))continue;
   used.add(pair.a.url);used.add(pair.b.url);result.push(pair);
   if(result.length===4)break;
  }
  return result;
 }
 function followUps(entry,items){
  const keys=phrase(entry.term),start=Date.parse(entry.source.published),original=phrase(entry.source.title).join(' ');
  if(!keys.length)return [];
  return items.map(sourceOf).filter(s=>s.url!==entry.source.url&&Date.parse(s.published)>start&&
    keys.every(k=>words(s).has(k))&&phrase(s.title).join(' ')!==original)
    .sort((a,b)=>Date.parse(b.published)-Date.parse(a.published));
 }
 function forecastStats(list){
  const closed=list.filter(e=>e.kind==='predictions'&&['yes','no'].includes(e.decision));
  const mean=(a,fn)=>a.length?a.reduce((sum,v)=>sum+fn(v),0)/a.length:null;
  const actual=e=>e.decision==='yes'?1:0;
  const errors=e=>(e.probability/100-actual(e))**2;
  const group=a=>({n:a.length,forecast:mean(a,e=>e.probability),actual:mean(a,e=>actual(e)*100),brier:mean(a,errors)});
  const bins=Array.from({length:5},(_,i)=>group(closed.filter(e=>Math.min(4,Math.floor(e.probability/20))===i)));
  const topics=[...new Set(closed.map(e=>e.source.topic))].map(t=>({name:t,...group(closed.filter(e=>e.source.topic===t))}));
  return {...group(closed),bins,topics:topics.sort((a,b)=>b.n-a.n)};
 }
 const read=s=>showStory(s.url);
 function evidence(s){
  const i=data.byUrl.get(s.url);
  const link=btn(s.title,i?'feed':'external',()=>read(s),'text-btn nb-headline');
  if(i)storyTarget(link,i);
  else contextual(link,()=>[{heading:s.publisher},choice('Open archived link…','external',()=>read(s)),copyChoice('Copy link',s.url)]);
  const changed=i&&i.story.title!==s.title;
  return div('nb-source',link,small(s.publisher+'  ·  '+niceDate(s.published)),
   changed?span('nb-warning','Headline has changed since capture'):null);
 }
 let nextToken=0,pending=null;
 function save(values,tab,message){
  const button=popup.querySelector('.nb-submit');
  if(!button||button.disabled)return;
  for(const key of ['claim','counterclaim','note','result']){
   if(typeof values[key]==='string')values[key]=values[key].replace(/[\r\n\t]+/g,' ').trim();
  }
  button.disabled=true;
  pending={token:++nextToken,button,tab,message};
  send('notebook',{...values,token:pending.token});
 }
 window.chrome.webview.addEventListener('message',event=>{
  const m=event.data;
  if(m.type!=='notebookDone'||!pending||pending.token!==m.token)return;
  const {button,tab,message}=pending;pending=null;
  button.disabled=false;
  if(m.error){toast(m.error);return}
  if(popup.open&&button.isConnected)openNotebook(tab);
  toast(message);
 });
 function field(caption,control){
  control.setAttribute('aria-label',caption);
  return el('label','nb-field',label(caption),control);
 }
 function dateInput(value){
  const n=input('',value);n.type='date';n.min='1900-01-01';n.max='2300-12-31';return n;
 }
 function noteInput(value,max=400){
  const n=el('textarea','nb-note');n.value=value;n.rows=3;n.maxLength=max;
  return n;
 }
 function dialog(heading,body,caption,run){
  const submit=btn(caption,'check',run,'primary nb-submit');
  modal(title(heading),div('nb-form',body),row(btn('Cancel',null,closeDialog),fill(),submit));
  popup.scrollTop=0;
 }
 function editorTitle(value){
  const n=input('',value||'',320);n.id='nb-title';return n;
 }
 function sourcePicker(caption,initial,opts={}){
  const search=input('Filter by headline or publisher');
  const preview=div('nb-preview');
  const picker=el('select','nb-picker');
  const pool=data.result.items.map(sourceOf).filter(s=>s.url!==opts.exclude);
  const sources=new Map(pool.map(s=>[s.url,s]));
  if(initial)sources.set(initial.url,initial);
  const current=()=>sources.get(picker.value);
  function selected(){
   const s=current();
   preview.replaceChildren();
   if(s){
    preview.append(small(s.publisher+'  ·  '+niceDate(s.published)),div('nb-caption',s.title));
    const summary=data.byUrl.get(s.url)?.story.summary;
    if(summary)preview.append(el('details','nb-details',el('summary','','Read summary'),div('nb-excerpt',summary)));
   }
   opts.changed?.(s);
  }
  function update(first){
   const query=phrase(search.value);
   const hits=pool.filter(s=>query.every(q=>(s.title+' '+s.publisher).toLowerCase().includes(q))).slice(0,100);
   if(initial&&!query.length&&!hits.some(s=>s.url===initial.url))hits.unshift(initial);
   picker.replaceChildren(...(opts.optional?[new Option('No additional evidence','')]:[]),
    ...hits.map(s=>new Option(s.publisher+'  ·  '+s.title,s.url)));
   if(first&&initial)picker.value=initial.url;
   if(!first&&hits.length)picker.value=hits[0].url;
   selected();
   if(!hits.length)preview.append(small('No matching stories. Try a shorter phrase.'));
  }
  search.setAttribute('aria-label','Filter '+caption.toLowerCase());
  picker.onchange=selected;search.oninput=()=>update(false);update(true);
  return {node:stack(field(caption,picker),search,preview),url:()=>picker.value,selected:current};
 }
 function createEntry(kind,seed,compare,existing){
  const base=existing?.source||seed||sourceOf(data.result.items[0]);
  if(!base){toast('Collect a story first, then return to the notebook.');return}
  if(kind==='claims'&&!existing&&data.result.items.length<2){toast('Comparisons need two different articles.');return}
  const what=editorTitle(existing?.title||(kind==='hardware'?'':base.title));
  const primaryNote=noteInput(existing?.claim||base.title);
  const otherNote=noteInput(existing?.counterclaim||compare?.title||'');
  let second;
  const first=existing?null:sourcePicker(kind==='claims'?'First source':'Starting article',base,{
   changed:s=>{
    if(!s)return;
    if(kind!=='hardware')what.value=s.title;
    if(kind==='claims')primaryNote.value=s.title;
   }});
  const origin=existing?evidence(base):first.node;
  const source=()=>first?first.url():base.url;
  const submit=extra=>save({action:existing?'edit':'create',id:existing?.id,kind,title:what.value,source:source(),...extra},
    kind,existing?'Notebook entry updated.':'Saved to your notebook.');
  const heading=existing?'Edit '+({claims:'comparison',promises:'promise',hardware:'product name'})[kind]:views[kind][1];
  const caption=existing?'Save changes':'Save entry';
  if(kind==='claims'){
   const alternate=existing?.second||compare||data.result.items.find(i=>i.story.url!==base.url)?.story;
   second=sourcePicker('Second source',alternate,{exclude:existing?.source.url,changed:s=>{
    otherNote.value=s?.url===existing?.second?.url&&existing?existing.counterclaim:s?.title||'';
   }});
   dialog(heading,[field('Question or comparison',what),div('nb-pair',
    stack(origin,field('First statement',primaryNote)),stack(second.node,field('Second statement',otherNote))),
    small('Check the dates, units and definitions in both sources before marking a disagreement.')],caption,()=>{
    if(source()===second.url()){toast('Choose two different stories.');return}
    submit({second:second.url(),claim:primaryNote.value,counterclaim:otherNote.value});
   });
  }else if(kind==='hardware'){
   if(existing)dialog(heading,[field('Product name',what)],caption,()=>submit({}));
   else milestone(null,-1,base,first,what,submit);
  }else{
   const due=dateInput(existing?.due||dateKey(new Date(),30));due.id='nb-due';
   const probability=input('0 to 100','60');probability.id='nb-probability';probability.type='number';
   probability.min='0';probability.max='100';probability.step='1';probability.required=true;
   const term=input('Name or distinctive product keywords',existing?.term||'');
   const forecast=kind==='predictions';
   if(forecast)due.min=dateKey();
   dialog(heading,[origin,field(forecast?'Testable yes-or-no prediction':'Public promise or milestone',what),
    div('nb-pair',field(forecast?'Check-in date':'Promised date',due),
     forecast?field('Probability of yes (%)',probability):field('Follow-up keywords',term)),
    small(forecast?'Forecasts lock when saved. Mark an ambiguous outcome void to exclude it from scoring.':
      'All keywords must occur in the headline or summary of a later story. Use specific names to reduce unrelated matches.')],caption,()=>{
     if(forecast&&!probability.checkValidity()){toast('Enter a whole percentage from 0 to 100.');return}
     submit(forecast?{due:due.value,probability:+probability.value}:{due:due.value,term:term.value});
    });
  }
  what.focus();what.select();
 }

 function milestone(record,at=-1,seed,first,what,create){
  const step=record?.steps[at],story=step?.source||seed||sourceOf(data.result.items[0])||record?.source;
  const picker=first||sourcePicker('Milestone source',story);
  const stage=select(Object.entries(stages),step?.stage||'prototype',()=>{});
  const when=dateInput(step?.date||dateKey(story.published));
  const note=noteInput(step?.note||'');
  note.placeholder='What was demonstrated, tested or changed?';
  const heading=create?'Track a product':step?'Edit milestone':'Add a milestone';
  dialog(heading,[what?field('Product name',what):title(record.title,3),picker.node,
   div('nb-pair',field('Stage',stage),field('Milestone date',when)),field('Evidence or observation',note)],
   step?'Save changes':create?'Save product':'Add milestone',()=>{
    const values={stage:stage.value,date:when.value,note:note.value};
    if(create)create(values);
    else save({action:'step',id:record.id,at,source:picker.url(),...values},'hardware','Product timeline updated.');
   });
 }
 function review(entry,follow){
  const options=Object.entries(decisions[entry.kind]);
  const decision=select([['','Choose outcome'],...options],options.length===1?options[0][0]:'',()=>{});
  const note=noteInput('',500);
  const evidenceSource=sourcePicker('Supporting article (optional)',follow,{optional:true});
  const claim=entry.kind==='claims';
  dialog(claim?'Resolve comparison':'Record outcome',[title(entry.title,3),
   !claim?field('Outcome',decision):null,
   field(claim?'What explains the difference?':'What did you learn? (optional)',note),evidenceSource.node],
   claim?'Mark resolved':'Save outcome',()=>{
    if(!decision.value){toast('Choose an outcome.');return}
    if(claim&&!note.value.trim()){toast('Write a resolution for the comparison.');return}
    save({action:'review',id:entry.id,decision:decision.value,result:note.value,evidence:evidenceSource.url()},
     entry.kind,claim?'Comparison resolved.':'Outcome recorded.');
   });
  (claim?note:decision).focus();
 }
 function confirmChange(entry,action,at){
  const reopen=action==='reopen',step=action==='dropStep';
  const heading=reopen?'Reopen entry?':step?'Remove this milestone?':'Delete notebook entry?';
  const info=reopen?'This clears the recorded outcome, review note and supporting article.':
   step?'The rest of the product timeline will stay in your notebook.':'The original news articles and favorites will stay in your library.';
  dialog(heading,[title(entry.title,3),muted(info)],reopen?'Reopen':'Remove',
   ()=>save({action,id:entry.id,at},entry.kind,reopen?'Review reopened.':step?'Milestone removed.':'Entry removed.'));
 }
 function notebookActions(item){
  const s=item.story;
  const records=entries().filter(e=>e.kind==='hardware');
  return [{heading:'Notebook'},...Object.entries(views).map(([k,v])=>choice(v[1]+'…',v[2],()=>createEntry(k,s))),
   ...(records.length?[submenu('Add milestone to product','plus',records.map(e=>choice(e.title,'hardware',()=>milestone(e,-1,s))))]:[]),
   null,choice('Open notebook','notebook',()=>openNotebook(active.tab))];
 }
 function notebookButton(item){
  return tool('notebook','Add to notebook',e=>openContext(e,notebookActions(item)),'nb-action');
 }
 function openNotebook(tab='claims'){
  active.tab=Object.hasOwn(views,tab)?tab:'claims';active.filter='all';active.limit=20;
  navigate('notebook');
 }
 function card(entry,body,badge,follow){
  const {kind,decision}=entry;
  const hardware=kind==='hardware';
  const commands=[{heading:entry.title}];
  if(hardware)commands.push(choice('Add milestone','plus',()=>milestone(entry)));
  else if(decision)commands.push(choice('Reopen','refresh',()=>confirmChange(entry,'reopen')));
  else commands.push(choice(kind==='claims'?'Resolve comparison':'Record outcome','check',()=>review(entry,follow)));
  if(!decision&&kind!=='predictions')commands.push(choice(hardware?'Rename product':'Edit entry','edit',()=>createEntry(kind,null,null,entry)));
  commands.push(null,choice('Open original story','feed',()=>read(entry.source)),copyChoice('Copy source URL',entry.source.url),
   null,choice('Delete entry…','trash',()=>confirmChange(entry,'remove'),{danger:true}));
  const primary=commands[1];
  const summary=decision?div('nb-recorded',row(icon('check',16),title(decisions[kind][decision],3),fill(),small(niceDate(entry.reviewed))),
    entry.result?div('nb-result',entry.result):null,entry.evidence?evidence(entry.evidence):null):null;
  const node=div('panel nb-card',
   div('nb-toolbar',badge,small('Logged '+niceDate(entry.created)),fill(),
    btn(primary.text,primary.icon,primary.run,'button slim'),
    tool('more','Notebook options',e=>openContext(e,commands))),
   title(entry.title),body,summary);
  node.dataset.id=entry.id;
  return contextual(node,()=>commands);
 }
 function claimCard(entry){
  const body=div('nb-pair',...[entry.source,entry.second].map((s,i)=>div('nb-claim',
   label('Source '+(i?'B':'A')+' · '+s.publisher),highlight(i?entry.counterclaim:entry.claim),evidence(s))));
  return card(entry,body,entry.decision?chip('Resolved',colors[0]):chip('Under review',colors[3]));
 }
 function missionCard(entry){
  const closed=!!entry.decision;
  const after=closed?[]:followUps(entry,data.result.items);
  const late=daysLeft(entry.due)<0;
  const sinceDue=after.some(s=>dateKey(s.published)>=entry.due);
  const quiet=!closed&&late&&!sinceDue;
  const status=closed?decisions.promises[entry.decision]:quiet?'Overdue · no follow-up since due date':deadline(entry.due);
  let panel;
  if(!closed){
   const shown=after.slice(0,4);
   panel=div('nb-follow',label(after.length?after.length+' possible follow-up'+(after.length===1?'':'s'):'No matching later articles in the index'),
    shown.map(evidence),
    row(small('All keywords · '+entry.term),fill(),menuLink('Search feed',()=>navigate('feed',{query:entry.term}))));
  }
  return card(entry,div('nb-pair',div('nb-claim',label('Promised by '+niceDate(entry.due)),evidence(entry.source)),panel),
   chip(status,quiet?colors[5]:closed?colors[0]:colors[3]),after[0]);
 }
 function predictionCard(entry){
  const done=entry.decision!=='';const score=entry.decision==='yes'||entry.decision==='no'?
   (entry.probability/100-(entry.decision==='yes'?1:0))**2:null;
  const bar=el('progress','nb-bar');bar.max=100;bar.value=entry.probability;
  bar.setAttribute('aria-label','Probability of yes');
  return card(entry,div('nb-pair',div('nb-claim',
   row(span('nb-number',entry.probability+'%'),small('chance of yes'),fill(),score!=null?small('Brier '+score.toFixed(3)):null),bar,
   small('Check in '+niceDate(entry.due)+' · '+entry.source.topic)),evidence(entry.source)),
   chip(done?decisions.predictions[entry.decision]:deadline(entry.due),done?colors[0]:daysLeft(entry.due)<=0?colors[3]:colors[1]));
 }
 function timeline(record){
  const list=record.steps.map((s,index)=>({...s,index})).sort((a,b)=>a.date.localeCompare(b.date));
  const progress=div('nb-progress',Object.entries(stages).map(([k,v])=>{
   const logged=list.some(s=>s.stage===k);
   return div('nb-stage'+(logged?' logged':''),icon(logged?'check':'min',14),span('',v));
  }));
  const events=el('ol','nb-timeline',list.map(s=>el('li','nb-event',small(niceDate(s.date)),
   div('nb-observation',title(stages[s.stage],3),div('',s.note),evidence(s.source)),
   row(tool('edit','Edit milestone',()=>milestone(record,s.index)),list.length>1?
    tool('trash','Remove milestone',()=>confirmChange(record,'dropStep',s.index)):null))));
  return card(record,stack(progress,events),chip(list.length+(list.length===1?' milestone':' milestones'),colors[0]));
 }
 function forecastPanel(list){
  const stats=forecastStats(list);
  if(!stats.n)return div('panel nb-inset',title('How calibration works',3),
   muted('Record a yes or no outcome to compare predicted chances with observed results. The Brier score is the mean squared probability error. Zero is best. Void forecasts are excluded.'));
  const percent=n=>n==null?'—':Math.round(n)+'%';
  const table=el('table','nb-calibration',el('thead','',el('tr','',['Probability','Scored','Expected','Observed','Brier'].map(t=>el('th','',t)))),
   el('tbody','',stats.bins.map((b,i)=>el('tr','',[i*20+'–'+(i===4?100:i*20+19)+'%',b.n,percent(b.forecast),percent(b.actual),
    b.n?b.brier.toFixed(3):'—'].map(v=>el('td','',v))))));
  return div('panel nb-inset',div('nb-toolbar',title('Forecast calibration'),chip(stats.n+' scored',colors[0]),fill(),
   small('Brier score · lower is better'),span('nb-number',stats.brier.toFixed(3))),
   div('nb-pair',div('nb-table',table),div('nb-topics',
    label('Results by topic'),stats.topics.slice(0,6).map(t=>row(span('',t.name),fill(),small(t.n+' scored'),chip(t.brier.toFixed(3),colors[1]))),
    small('Expected is your mean forecast. Observed is the share that happened. Small samples may mislead.'))));
 }
 function exportNotebook(list){
  const rows=[['Section','Title','Logged','Source','URL','Statement or observation','Stage','Second source','Second URL','Other statement',
   'Keywords','Date','Probability (%)','Outcome','Reviewed','Result','Evidence URL','Topic']];
  for(const e of list){
   for(const s of e.steps.length?e.steps:[null]){
    const source=s?.source||e.source;
    rows.push([views[e.kind][0],e.title,e.created,source.publisher,source.url,s?.note||e.claim,stages[s?.stage],
     e.second?.publisher,e.second?.url,e.counterclaim,e.term,s?.date||e.due,e.probability,
     decisions[e.kind]?.[e.decision],e.reviewed,e.result,e.evidence?.url,source.topic]);
   }
  }
  exportCsv(rows);
 }
 function suggestions(list){
  const pairs=claimPairs(data.result.items).filter(({a,b})=>
   !list.some(e=>[e.source.url,e.second.url].includes(a.url)&&[e.source.url,e.second.url].includes(b.url)));
  if(!pairs.length)return null;
  return div('panel nb-inset',title('Possible comparisons'),
   muted('Related headlines from different publishers mention different figures. The figures may refer to different things.'),
   pairs.map(({a,b})=>div('nb-suggestion',evidence(a),evidence(b),
    btn('Compare','compare',()=>createEntry('claims',a,b),'button slim'))));
 }
 function notebookPage(){
  const all=entries(),{tab,filter,limit}=active;
  const [name,action,iconName,help]=views[tab];
  const list=all.filter(e=>e.kind===tab);
  const timed=['promises','predictions'].includes(tab);
  const due=e=>!e.decision&&daysLeft(e.due)<=0;
  const filtered=list.filter(e=>filter==='all'||(filter==='due'?due(e):filter==='open'?!e.decision:!!e.decision));
  if(timed)filtered.sort((a,b)=>Number(!!a.decision)-Number(!!b.decision)||a.due.localeCompare(b.due));
  const navigation=div('nb-nav',Object.entries(views).map(([key,[text,,glyph]])=>{
   const rows=all.filter(e=>e.kind===key);
   const count=['promises','predictions'].includes(key)?rows.filter(due).length:0;
   const n=btn([span('nb-tab-label',text),fill(),count?chip(count+' due',colors[3]):null,span('nb-count',rows.length)],
    glyph,()=>openNotebook(key),'nb-tab');
   n.setAttribute('aria-pressed',String(key===tab));return n;
  }));
  const add=btn(action,'plus',()=>createEntry(tab),'primary nb-add');
  add.disabled=!data.result.items.length||tab==='claims'&&data.result.items.length<2;
  const filterCtl=select([['all','All entries'],['open','Open'],...(timed?[['due','Due now']]:[]),['closed','Reviewed']],
   filter,v=>{active.filter=v;active.limit=20;render()});
  filterCtl.setAttribute('aria-label','Filter notebook entries');
  const controls=div('panel nb-inset',div('nb-toolbar',icon(iconName),title(name),fill(),
   list.length&&tab!=='hardware'?filterCtl:null,
   filtered.length?btn('Export CSV','download',()=>exportNotebook(filtered)):null,add),muted(help));
  const draw={claims:claimCard,promises:missionCard,predictions:predictionCard,hardware:timeline}[tab];
  const cards=filtered.slice(0,limit).map(draw);
  let empty=null;
  if(!cards.length){
   if(list.length)empty=blank('No entries for this filter','Try all entries.',menuLink('Show all',()=>openNotebook(tab)));
   else if(add.disabled)empty=blank('Waiting for coverage','Collect '+(tab==='claims'?'two stories':'a story')+' to start.',
    menuLink('Check sources',()=>navigate('sources')));
   else{
    const pool=tab==='hardware'?data.result.items.filter(isHardware):data.result.items;
    const candidates=(pool.length?pool:data.result.items).slice(0,4);
    empty=div('panel nb-inset',title('Start with an article',3),
     small('Choose a starting point below or use the Notebook menu on any headline.'),
     candidates.map(i=>div('nb-pick',evidence(i.story),btn('Use story','plus',()=>createEntry(tab,i.story),'button slim'))));
   }
  }
  return div('stack nb-page',navigation,controls,tab==='predictions'&&list.length?forecastPanel(list):null,
   tab==='claims'&&filter==='all'&&!list.length?suggestions(list):null,empty,cards,
   filtered.length>limit?btn('Show more','plus',()=>{active.limit+=20;render()},'button more'):null,
   tab==='claims'&&filter==='all'&&list.length?suggestions(list):null,
   small('Stored with this workspace · '+all.length+' / 250 entries · Follow-up checks use currently indexed articles.'));
 }
 Object.assign(window,{notebookPage,openNotebook,notebookActions,notebookButton});
})();
