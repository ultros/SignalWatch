'use strict';
// Discovery only uses the existing local index and native, read-only ranking previews.
const discovery = (() => {
 const sections = [
  ['daily','Daily pick','priority'],['bridges','Convergence','layers'],['events','Story paths','tree'],
  ['questions','Answer gaps','seo'],['replay','Replay','clock'],['exclude','Publisher impact','sources']
 ];
 paths.discovery='M12 2a10 10 0 1 0 .01 0 M16.5 7.5l-3 6-6 3 3-6z';
 const options={tab:'daily',anchor:'',offset:0,term:'',publisher:'',question:'all',bridge:'all'};
 const stop=new Set(('the and for our with who from are his they has was how will when what why where should have says '+
  'its now after amid your their their this into gets these could new report reports unveils announces reveals '+
  'warns finds first more than over year next about under change does through may it you best latest here').split(' '));
 const norm=s=>String(s).normalize('NFKC').toLowerCase();
 const words=s=>norm(s).match(/[\p{L}\p{N}]+/gu)||[];
 const publisherKey=s=>norm(s.publisher.trim());
 function headline(s){
  const text=norm(s.title.trim()),credit=publisherKey(s);
  const prefix=credit&&text.endsWith(credit)?text.slice(0,-credit.length).trimEnd():'';
  return words(/[-–—|]$/.test(prefix)?prefix:text).join(' ');
 }
 function sourceKey(s){
  try{return new URL(s.url).hostname.replace(/^www\./,'')}
  catch{return publisherKey(s)}
 }
 const frequent=(map,key)=>map.set(key,(map.get(key)||0)+1);
 const diversity=items=>{
  const domains=new Set(),pubs=new Set(),titles=new Set(),selected=[];
  for(const i of items){
   const s=i.story,p=publisherKey(s),d=sourceKey(s),t=headline(s);
   if(!t||titles.has(t)||domains.has(d)||pubs.has(p))continue;
   titles.add(t);domains.add(d);pubs.add(p);selected.push(i);
  }
  return selected;
 };
 const chronological=(a,b)=>Date.parse(a.story.published)-Date.parse(b.story.published)||
  Date.parse(a.story.collected)-Date.parse(b.story.collected)||a.story.url.localeCompare(b.story.url);
 function inventory(items,byTopic,watchTerms,now){
  const watched=new Set(watchTerms.map(norm)),familiar=new Set(),topics=new Map(),pairs=new Map(),month=[];
  for(const item of items){
   const s=item.story,elapsed=now-Date.parse(s.published);
   if(elapsed<0||!Number.isFinite(elapsed))continue;
   const keys=[...new Set(item.topics.filter(t=>byTopic.has(t)))].slice(0,10);
   if(s.saved||s.vote||s.seen)for(const t of keys)familiar.add(t);
   if(elapsed>=30*day)continue;
   month.push(item);
   if(elapsed>=14*day)continue;
   const current=elapsed<7*day;
   const subscribed=watched.has(publisherKey(s))||item.terms.some(t=>watched.has(norm(t)))||
    keys.some(t=>watched.has(norm(byTopic.get(t))));
   for(const [j,t] of keys.entries()){
    if(!topics.has(t))topics.set(t,{term:t,field:byTopic.get(t),items:[],previous:0,outside:[]});
    const topic=topics.get(t);
    if(current){topic.items.push(item);if(!subscribed)topic.outside.push(item)}
    else topic.previous++;
    for(const u of keys.slice(j+1)){
     if(byTopic.get(t)===byTopic.get(u))continue;
     const [a,b]=[t,u].sort(),id=a+'\0'+b;
     if(!pairs.has(id))pairs.set(id,{a,b,items:[],previous:0});
     const pair=pairs.get(id);
     if(current)pair.items.push(item);else pair.previous++;
    }
   }
  }
  const candidates=[];
  for(const t of topics.values()){
   if(familiar.has(t.term)||watched.has(norm(t.term)))continue;
   const sources=diversity(t.outside);
   if(sources.length>=2)candidates.push({...t,sources});
  }
  candidates.sort((a,b)=>b.sources.length-a.sources.length||a.term.localeCompare(b.term));
  const bridges=[];
  for(const p of pairs.values()){
   if(!p.items.length)continue;
   p.sources=diversity(p.items);
   p.rising=p.sources.length>=2&&p.items.length>p.previous;
   // Penalize common pairs. A recently shared phrase across several outlets ranks first.
   const weight=p.sources.length/Math.sqrt(topics.get(p.a).items.length*topics.get(p.b).items.length);
   p.weight=weight+(p.rising?5:0)+(p.previous===0?2:0)+Math.min(5,p.sources.length);
   bridges.push(p);
  }
  bridges.sort((a,b)=>b.weight-a.weight||a.a.localeCompare(b.a)||a.b.localeCompare(b.b));
  const d=new Date(now);
  const serial=Math.floor(Date.UTC(d.getFullYear(),d.getMonth(),d.getDate())/day);
  const pick=candidates.length?candidates[serial%Math.min(5,candidates.length)]:null;
  return {pick,bridges,topics,month};
 }

 // Greedy headline clustering, ordered by publication time. Bounded token postings
 // avoid comparing every story with every other story in large local indexes.
 function pathsFor(items){
  const events=[],exact=new Map(),posting=new Map(),byUrl=new Map();
  for(const item of items.slice().sort(chronological)){
   const s=item.story,key=headline(s);
   const tokens=new Set(key.split(' ').filter(t=>t.length>=3&&!stop.has(t)).slice(0,28));
   const at=Date.parse(s.published);
   let parent=exact.get(key);
   if(parent&&at-parent.at>7*day)parent=null;
   let similarity=parent?1:0;
   if(!parent){
    const refs=new Map();
    for(const token of tokens){
     const list=posting.get(token);
     if(list)for(const node of list)
      if(at-node.at<=7*day)frequent(refs,node);
    }
    for(const [node,n] of refs){
     if(n<3)continue;
     const overlap=n/(tokens.size+node.tokens.size-n);
     if(overlap<.34&&!(n>=4&&n>=.75*Math.min(tokens.size,node.tokens.size)))continue;
     // Require a link to the first report too, so long chains cannot drift to unrelated events.
     if(node.parent){
      let shared=0;
      for(const t of node.group.first.tokens)if(tokens.has(t))shared++;
      if(shared<2)continue;
     }
     if(overlap>similarity){parent=node;similarity=overlap}
    }
   }
   const group=parent?.group||{nodes:[],publishers:new Set()};
   let kind='First published here',explanation='Earliest publication date in this group.';
   if(parent){
    const content=' '+words(s.title+' '+s.summary).join(' ')+' ';
    const source=group.nodes.slice(0,30).find(n=>{
     const name=words(n.item.story.publisher).join(' ');
     return name.length>=4&&publisherKey(s)!==publisherKey(n.item.story)&&content.includes(' '+name+' ');
    });
    if(key===parent.key){
     kind='Matching headline';explanation='The normalized headline matches an earlier one.';
    }else if(source){
     parent=source;kind='Names earlier outlet';explanation='The headline or summary mentions this earlier publisher.';
    }else if(similarity>=.72){
     kind='Possible copy';explanation='Most headline terms match this earlier article.';
    }else if(group.publishers.has(publisherKey(s))){
     kind='Follow-up';explanation='Related headline from a publisher already in this group.';
    }else{
     kind='Separate coverage';explanation='A different outlet uses a related but distinct headline. Check its sources.';
    }
   }
   const node={item,key,tokens,at,group,parent,kind,explanation,index:group.nodes.length+1};
   if(!parent){group.first=node;events.push(group)}
   group.nodes.push(node);group.publishers.add(publisherKey(s));byUrl.set(s.url,group);
   if(key&&similarity<1)exact.set(key,node);
   if(similarity===1)continue;
   for(const t of tokens){
    if(!posting.has(t))posting.set(t,[]);
    const list=posting.get(t);list.push(node);if(list.length>40)list.shift();
   }
  }
  const multi=events.filter(e=>e.nodes.length>1).sort((a,b)=>b.publishers.size-a.publishers.size||
   b.nodes.length-a.nodes.length||b.nodes.at(-1).at-a.nodes.at(-1).at);
  return {multi,byUrl};
 }

 const intents=[
  ['Timing',/\b(when|date|timeline|deadline|how soon|how long)\b/i,
   /\b(jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may [0-9]+|jun(?:e)?|jul(?:y)?|aug(?:ust)?|sep(?:tember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?|20[0-9]{2}|Q[1-4]|next (week|month|year))\b/i,
   'a date or time window','What dates or milestones are reported for '],
  ['Cost',/\b(how much|price|cost|pricing|budget|funding)\b/i,
   /(?:[$£€]\s*\d|\b\d[\d,.]*\s*(?:million |billion )?(?:usd|dollars?|euros?|pounds?)\b)/i,
   'a price or budget','What does coverage say about the cost of '],
  ['Explanation',/\b(why|how|cause|reason)\b/i,
   /\b(because|due to|driven by|caused by|results? from|explains?|in response to)\b/i,
   'a cause or explanation','What is driving recent coverage of '],
  ['Evidence',/.*/,/\b(study|studies|data from|results?|measured|testing|reviewed|survey|findings|demonstrated|published in|analysis of)\b/i,
   'a study, test or measurement','What evidence supports recent claims about ']
 ];
 function gapsFor(month,topics){
  const byTerm=new Map(),questions=new Map();
  for(const item of month){
   const terms=[...new Set(item.terms)].slice(0,12);
   for(const t of terms){
    if(!byTerm.has(t))byTerm.set(t,[]);
    byTerm.get(t).push(item);
   }
   if(!item.story.title.includes('?'))continue;
   const term=terms.find(t=>topics.has(t))||terms[0];
   const intent=intents.find(x=>x[1].test(item.story.title));
   const id=(term||headline(item.story))+'\0'+intent[0];
   if(!questions.has(id))questions.set(id,{term,intent,asked:[],q:item.story.title});
   questions.get(id).asked.push(item);
  }
  // Topic-level prompts are always labelled separately from real headline questions.
  for(const t of [...topics.values()].filter(t=>t.items.length>=2).sort((a,b)=>b.items.length-a.items.length).slice(0,12)){
   const history=byTerm.get(t.term)||[];
   const intent=intents.find(x=>!history.some(i=>x[2].test(i.story.summary+' '+i.story.title)));
   if(!intent)continue;
   const id=t.term+'\0'+intent[0];
   if(!questions.has(id))questions.set(id,{term:t.term,intent,asked:[],q:intent[4]+t.term+'?'});
  }
  const gaps=[...questions.values()];
  for(const g of gaps){
   const articles=g.term?byTerm.get(g.term)||[]:[];
   const asked=new Set(g.asked);
   g.matches=articles.filter(i=>!asked.has(i)&&g.intent[2].test(i.story.summary+' '+i.story.title));
   g.pubs=[...new Set(g.matches.map(i=>i.story.publisher))];
   g.depth=Math.min(2,diversity(g.matches).length);
   const evidence=new Set(g.matches);
   g.examples=articles.filter(i=>!asked.has(i)&&!evidence.has(i)).slice(0,4);
  }
  return gaps.sort((a,b)=>b.asked.length-a.asked.length||a.depth-b.depth||b.examples.length-a.examples.length);
 }

 let cached,cacheInput,cacheDay,cacheWatch;
 function index(){
  const now=Date.now(),date=new Date(now).toDateString(),watch=JSON.stringify(data.config.watchTerms);
  if(cacheInput!==data||cacheDay!==date||cacheWatch!==watch){
   cached=inventory(data.result.items,data.byTopic,data.config.watchTerms,now);
   cacheInput=data;cacheDay=date;cacheWatch=watch;
  }
  return cached;
 }
 const count=(n,noun)=>num(n)+' '+(n===1?noun:noun==='story'?'stories':noun+'s');
 const metrics=(...parts)=>div('disc-stats',parts.map(([v,l])=>div('disc-stat',el('strong','',String(v)),small(l))));
 const heading=(labelText,text,detail,...actions)=>div('panel disc-heading',
  div('disc-intro',label(labelText),title(text),muted(detail)),div('disc-flex',...actions));
 const panel=(...children)=>div('panel padded stack',...children);
 function article(item,annotation){
  const s=item.story;
  return storyTarget(div('disc-story',div('disc-story-body',
   row(hint(small(s.publisher+' · '+ago(s.published)),stamp(s.published)),annotation||null),
   btn(s.title,null,()=>showStory(s.url),'text-btn')),saveButton(s),storyOptions(item)),item);
 }
 function samples(items,limit=5){
  const result=div('disc-samples'),more=btn('Show more','plus',append,'button slim');
  let offset=0;
  function append(){
   result.append(...items.slice(offset,offset+limit).map(i=>article(i)));
   offset+=limit;more.hidden=items.length<=offset;
  }
  append();
  return div('disc-samples',result,more);
 }
 function topicLink(term){
  return keywordTarget(btn(term,null,()=>navigate('feed',{term,range:7}),'text-btn'),term);
 }
 function drill(tab,url){
  const i=sections.findIndex(s=>s[0]===tab);
  options.tab=i<0?'daily':tab;options.anchor=url||'';
  navigate('discovery');
  document.querySelector('.disc-nav [aria-pressed="true"]')?.focus({preventScroll:true});
 }
 function daily(){
  const dataset=index(),pick=dataset.pick;
  const shortcuts=[
   ['bridges','Convergence',count(dataset.bridges.filter(p=>p.rising).length,'rising pair')],
   ['events','Story paths','Find matching reports and trace earlier coverage'],
   ['questions','Answer gaps','Compare real questions and supporting evidence'],
   ['replay','Replay','Rebuild the rankings for a past date'],
   ['exclude','Publisher impact','Recalculate the feed without one publisher']
  ];
  const nearby=panel(title('Explore the index'),div('disc-jumps',shortcuts.map(([tab,name,hint])=>
   action(el('button','disc-jump',icon(sections.find(s=>s[0]===tab)[2]),div('disc-jump-copy',title(name,3),small(hint)),icon('right')),()=>drill(tab)))),
   small('Story paths and answer gaps cover the past 30 days. Topic pairs compare two consecutive weeks.'));
  const info=pick?div('stack',
   div('panel padded stack disc-feature',
    div('disc-flex',label('Daily pick'),fill(),chip(pick.field,groupColor(pick.field))),
    keywordTarget(title(pick.term,1),pick.term),
    muted('Outside your watches. No indexed stories on this topic have been read, rated or saved. Each featured source has a distinct headline, outlet and website.'),
    div('disc-feature-stats',metrics([pick.outside.length,'Stories this week'],[pick.sources.length,'Distinct sources']),
     hint(spark(buckets(pick.outside,7),colors[0],true),'Daily mentions · '+buckets(pick.outside,7).join(', '))),
    div('disc-flex',btn('Explore topic','feed',()=>navigate('feed',{term:pick.term,range:7}),'primary'),
     btn('Start watching','watch',()=>send('watch',{term:pick.term,add:true})),
     btn('Replay topic','clock',()=>{options.term=pick.term;drill('replay')}))),
   panel(row(title('Compare sources'),fill(),small('Last 7 days')),samples(pick.sources),small('Different publishers can still rely on the same original reporting.'))):
   panel(blank('Waiting for a fresh topic','The daily pick needs two distinct headlines from different publisher websites outside your watches and reading history.',
    menuLink('Explore topic pairs',()=>drill('bridges'))));
  return div('disc-split',info,nearby);
 }

 function bridgeCard(p){
  function edge(t){
   const group=data.byTopic.get(t);
   return div('disc-pair-end',small(group),topicLink(t));
  }
  const detail=el('details','disc-details',el('summary','',icon('down',15),'See '+count(p.items.length,'story')));
  detail.ontoggle=()=>{if(detail.open&&detail.childElementCount===1)detail.append(samples(p.items))};
  const tag=p.rising?(p.previous?'Growing':'New this week'):p.sources.length<2?'Limited evidence':'Seen before';
  return panel(div('disc-flex',chip(tag,p.rising?colors[0]:colors[3]),fill(),small(count(p.sources.length,'distinct source'))),
   div('disc-pair',edge(p.a),icon('link',23),edge(p.b)),
   div('disc-flex',small('Prior week  '+p.previous),icon('right',13),small('This week  '+p.items.length),
     fill(),hint(spark(buckets(p.items,7),colors[0],true),'Daily totals · '+buckets(p.items,7).join(', '))),
   detail);
 }
 function collection(list,builder,size,empty){
  if(!list.length)return panel(blank(empty,'Try a broader filter or collect more stories.'));
  const rows=div('disc-grid'),more=btn('Show more','plus',append,'button slim');
  let offset=0;
  function append(){
   rows.append(...list.slice(offset,offset+size).map(builder));offset+=size;more.hidden=offset>=list.length;
  }
  append();return stack(rows,more);
 }
 function filter(items,key,accessible){
  const selector=select(items,options[key],v=>{options[key]=v;render();document.getElementById('disc-'+key)?.focus()});
  selector.id='disc-'+key;selector.setAttribute('aria-label',accessible);return selector;
 }
 function bridges(){
  const all=index().bridges;
  const pairs=all.filter(p=>options.bridge==='all'||(options.bridge==='new'?p.rising&&p.previous===0:p.rising));
  return stack(heading('Cross-field coverage',count(pairs.length,'topic pair'),
   'Rising pairs appeared together more often this week with distinct headlines on two or more publisher sites. New means absent in the preceding week of your index.',
   filter([['all','All pairs'],['rising','Rising only'],['new','New and rising']],'bridge','Filter topic pairs'),
   pairs.length?btn('CSV','download',()=>exportCsv([['Topic','Topic','This week','Prior week','Distinct sources','Rising'],
    ...pairs.map(p=>[p.a,p.b,p.items.length,p.previous,p.sources.length,p.rising])])):null),
   collection(pairs,bridgeCard,12,'No matching topic pairs'));
 }

 function eventCard(group,open,anchor){
  const root=group.first.item,rows=group.nodes;
  const detail=el('details','panel disc-event',el('summary','',
   icon('tree'),div('disc-story-body',title(root.story.title,3),
   small(count(rows.length,'article')+'  ·  '+count(group.publishers.size,'publisher')+'  ·  '+stamp(root.story.published))),
   icon('down')));
  function build(){
   if(detail.childElementCount>1)return;
   const map=div('disc-path'),buttons=[];
   const more=btn('Load more reports','plus',append,'button slim');
   function append(){
    for(const node of rows.slice(buttons.length,buttons.length+25)){
     const s=node.item.story;
     const from=node.parent;
     const indicator=el('span','disc-node',String(node.index));
     const tag=chip(node.kind,from?(node.kind==='Separate coverage'?colors[1]:colors[3]):colors[0]);
     const parentJump=from?btn('From #'+from.index,'up',()=>{
      buttons[from.index-1].scrollIntoView({block:'nearest'});buttons[from.index-1].focus({preventScroll:true});
     },'link'):null;
     const name=btn(s.title,null,()=>showStory(s.url),'text-btn');
     const tile=div('disc-story-body',div('disc-flex',tag,parentJump,fill(),small(stamp(s.published))),
      name,small(s.publisher+'  ·  '+node.explanation));
     const branch=storyTarget(div('disc-branch'+(s.url===anchor?' disc-anchor':''),indicator,tile,storyOptions(node.item)),node.item);
     buttons.push(name);map.append(branch);
    }
    more.hidden=buttons.length>=rows.length;
   }
   append();
   const share=btn('Export path','download',()=>exportCsv([['Node','Related node','Relationship','Publisher','Published','Collected','Title','URL'],
    ...rows.map(n=>[n.index,n.parent?.index,n.kind,n.item.story.publisher,n.item.story.published,n.item.story.collected,n.item.story.title,n.item.story.url])]),'button slim');
   const jump=anchor&&rows.some(n=>n.item.story.url===anchor)?btn('Selected article','aim',()=>{
    const number=rows.findIndex(n=>n.item.story.url===anchor);
    while(number>=buttons.length)append();
    buttons[number].focus();
   },'button slim'):null;
   detail.append(div('disc-flow',div('disc-flex',small('Earliest publication first'),fill(),jump,share),map,more));
  }
  detail.ontoggle=()=>{if(detail.open)build()};
  if(open){detail.open=true;build()}
  return detail;
 }
 function events(){
  const dataset=index();
  const groups=dataset.paths??=pathsFor(dataset.month);
  const focus=options.anchor;
  let relevant=groups.byUrl.get(focus);
  if(!relevant&&focus&&data.byUrl.has(focus)){
   const picked=data.byUrl.get(focus),center=Date.parse(picked.story.published);
   const nearby=data.result.items.filter(i=>Math.abs(Date.parse(i.story.published)-center)<=7*day);
   relevant=pathsFor(nearby).byUrl.get(focus);
  }
  const rows=relevant?[relevant]:groups.multi;
  const description=relevant&&relevant.nodes.length===1?'No similar headlines were found around this report.':
   'Links use shared headline wording and publisher mentions. The earliest report in your index may differ from the original. Separate coverage still needs source verification.';
  const intro=heading(relevant?'Selected article':'Last 30 days',relevant?'Story path':count(rows.length,'story path'),description,
   focus?btn('All paths','tree',()=>drill('events')):null);
  if(!rows.length)return stack(intro,panel(blank('No matching reports','Open Story paths from a headline’s menu to inspect a specific article.')));
  const list=div('stack'),more=btn('Show more paths','plus',append,'button slim');
  let offset=0;
  function append(){
   rows.slice(offset,offset+20).forEach((g,j)=>list.append(eventCard(g,j+offset===0,focus)));
   offset+=20;more.hidden=rows.length<=offset;
  }
  append();return stack(intro,list,more);
 }

 function questionCard(g){
  const topic=g.term?keywordTarget(chip(g.term,colors[1]),g.term):null;
  const message=g.depth===0?'No supporting match found':g.depth===1?'One distinct source':'Multiple source leads';
  const text=g.depth===0?'Check for '+g.intent[3]+(g.term?' in coverage of this topic.':' and add a topic to your watchlist.'):
   'These articles mention '+g.intent[3]+'. Check whether '+(g.depth===1?'another publisher can confirm it.':'they support the same answer.');
  const details=el('details','disc-details',
   el('summary','',icon('down',15),'Review evidence'));
  details.ontoggle=()=>{
   if(!details.open||details.childElementCount>1)return;
   details.append(stack(g.asked.length?[label('Headline questions'),samples(g.asked,3)]:null,
    g.matches.length?[label('Potential supporting articles'),samples(g.matches,3)]:null,
    g.examples.length?[label('Other topic coverage'),samples(g.examples,3)]:null,
    g.term?menuLink('Find more stories',()=>navigate('feed',{term:g.term,range:30})):null));
  };
  return panel(div('disc-flex',label(g.asked.length===0?'Suggested prompt':count(g.asked.length,'question')),fill(),topic),
   title(g.q,3),div('disc-flex',chip(g.intent[0],colors[2]),chip(message,g.depth===2?colors[0]:colors[3])),
   muted(text),g.pubs.length?small(g.pubs.slice(0,4).join(' · ')):null,details);
 }
 function questions(){
  const dataset=index();
  const all=dataset.gaps??=gapsFor(dataset.month,dataset.topics);
  const filtered=all.filter(g=>options.question==='all'||(options.question==='headlines'?g.asked.length:
   options.question==='repeated'?g.asked.length>1:g.depth<2));
  const csv=()=>exportCsv([['Question or prompt','Origin','Topic','Looking for','Headline count','Possible sources','Evidence URLs'],
   ...filtered.map(g=>[g.q,g.asked.length?'Headline':'Suggested',g.term,g.intent[3],g.asked.length,
    g.pubs.join(' | '),g.matches.slice(0,10).map(i=>i.story.url).join(' | ')])]);
  return stack(heading('SEO & AEO  ·  Last 30 days',count(filtered.length,'research question'),
   'Headline questions are grouped by topic and intent. Suggested prompts highlight missing details. Matches use clues in headlines and summaries and need review.',
   filter([['all','All questions'],['headlines','From headlines'],['repeated','Recurring questions'],['thin','Fewer than two sources']],
    'question','Filter research questions'),filtered.length?btn('CSV','download',csv):null),
   collection(filtered,questionCard,12,'No questions in this view'));
 }

 let pending=0,lastPreview;
 function previewStory(entry){
  const other=data.byUrl.get(entry.url);
  modal(label('Historical record'),title(entry.title,2),small(entry.publisher+'  ·  '+stamp(entry.published)),
   muted('Collected '+stamp(entry.collected)),div('article-text',entry.summary||'The feed provided no summary.'),
   div('disc-flex',entry.terms.map(t=>chip(t,colors[1]))),
   row(btn('Copy link','copy',()=>send('copyText',{text:entry.url})),fill(),
    other?btn('Open current version','feed',()=>showStory(entry.url),'primary'):null));
 }
 function previewLine(entry,history,first=false){
  const delta=entry.previous-entry.rank;
  const annotation=history?(first?'Collected '+stamp(entry.collected):stamp(entry.published)):
   'Rank '+entry.previous+' → '+entry.rank+'  ·  Score '+entry.previousScore+' → '+entry.score;
  const button=btn(entry.title,null,()=>history?previewStory(entry):showStory(entry.url),'text-btn');
  const line=div('disc-story',chip(history?'Score '+entry.score:'#'+entry.rank,history||delta>=0?colors[0]:colors[3]),
   div('disc-story-body',button,small(entry.publisher+'  ·  '+annotation)));
  const live=data.byUrl.get(entry.url);
  return !history&&live?storyTarget(line,live):line;
 }
 function historical(m){
  const intro=panel(div('disc-flex',title(m.topic||'All topics'),fill(),small('As of '+stamp(m.at))),
   metrics([m.total,'In the index'],[m.count,'In this view'],[m.publishers,'Publishers']));
  if(!m.count)return stack(intro,panel(blank('No records in this view',
   m.total?'Try all topics or a later date.':'Stories appear on the day SignalWatch first collected them. Move the slider closer to today.')));
  const recent=panel(title('Ranked at the cutoff'),small('Top '+m.rows.length+' · Historical summaries open separately from current stories.'),
   div('disc-samples',m.rows.map(e=>previewLine(e,true))));
  const sources=panel(title('First sources collected'),small('First matching article from each of up to six publishers.'),
   div('disc-samples',m.first.map(e=>previewLine(e,true,true))));
  const topics=m.trends.length?panel(title('Momentum then'),m.trends.map(t=>
   div('disc-flex',btn(t.name,null,()=>{options.term=t.name;render()},'text-btn'),fill(),
    small(t.previous+' → '+t.recent),chip(t.emerging?'Rising':'Score '+t.score,t.emerging?colors[0]:colors[1])))):null;
  return stack(intro,div('disc-split',recent,stack(sources,topics)));
 }
 function impact(m){
  const summary=panel(div('disc-flex',title('Without '+m.publisher),fill(),small('Calculated '+stamp(m.at))),
   metrics([m.removed,'Excluded'],[m.total-m.removed,'Retained'],[m.changed,'Changed topics'],[m.lost,'No longer rising']));
  const topics=panel(title('Topic changes'),small('Up to 50 changes. Previous weekly count and simulated weekly count.'),
   !m.impact.length?muted('No weekly topic totals or scores changed.'):m.impact.map(t=>div('disc-impact',
    topicLink(t.name),span('num',t.recent+' → '+t.after),small(
     !t.after?'Disappears':t.emerging&&!t.rising?'Stops rising':!t.emerging&&t.rising?'Starts rising':'Score '+t.score+' → '+t.afterScore))));
  const stories=panel(title('Simulated ranking'),small('Select a title to return to its live details.'),
   m.rows.length?div('disc-samples',m.rows.map(e=>previewLine(e,false))):muted('All stories come from the excluded publisher.'));
  return stack(summary,div('disc-split',stories,topics));
 }
 function cutoff(){
  const date=new Date();
  if(options.offset){
   date.setDate(date.getDate()-options.offset);
   date.setHours(23,59,59,999);
  }
  return date;
 }
 function preview(){
  const history=options.tab==='replay';
  const box=div('disc-preview');
  box.setAttribute('aria-live','polite');
  let selected,rangeText,range;
  const dateText=()=>options.offset?cutoff().toLocaleDateString(undefined,{year:'numeric',month:'short',day:'numeric'}):'Now';
  const run=()=>{
   const token=++pending;
   lastPreview={token,box};
   box.removeAttribute('data-done');box.setAttribute('aria-busy','true');
   box.replaceChildren(panel(muted('Rebuilding the ranking from local records…')));
   const payload=history?{cutoff:cutoff().getTime(),topic:options.term}:{publisher:options.publisher};
   send('preview',{kind:history?'replay':'exclude',token,...payload});
  };
  if(history){
   const terms=[...new Set([...data.catalog.map(t=>t.name),...data.result.trends.map(t=>t.name),options.term])].filter(t=>t&&t.length<=120);
   selected=select([['','All topics'],...terms.sort((a,b)=>a.localeCompare(b)).map(t=>[t,t])],options.term,v=>{options.term=v;run()});
   selected.setAttribute('aria-label','Filter historical coverage');
   rangeText=el('strong','disc-date',dateText());
   range=el('input','disc-range');
   range.type='range';range.min='-119';range.max='0';range.step='1';range.value=String(-options.offset);
   range.setAttribute('aria-label','Replay date');range.setAttribute('aria-valuetext',dateText());
   range.oninput=()=>{
    options.offset=-Number(range.value);
    rangeText.textContent=dateText();range.setAttribute('aria-valuetext',dateText());
    box.replaceChildren(panel(muted('Release the slider to load this date.')));
   };
   range.onchange=run;
  }else{
   const pubs=new Map();
   for(const i of data.result.items)frequent(pubs,i.story.publisher);
   if(!pubs.size)return panel(blank('Waiting for publishers','Scan a feed to compare the effect of removing a publisher.'));
   const sorted=[...pubs].sort((a,b)=>b[1]-a[1]||a[0].localeCompare(b[0]));
   if(!pubs.has(options.publisher))options.publisher=sorted[0][0];
   selected=select(sorted.map(([p,n])=>[p,p+' · '+n]),options.publisher,v=>{options.publisher=v;run()});
   selected.setAttribute('aria-label','Publisher to exclude');
  }
  const intro=history?heading('Historical replay','What was visible then?',
   'Rebuild rankings from retained stories published and collected by the end of a local day. Today uses the current time. Current votes and watches are ignored.',
   selected,tool('refresh','Refresh preview',run)):
   heading('Publisher impact','Remove one publisher temporarily',
    'Compare two rankings at the same instant using your current watchlist. This preview makes no changes to feeds, alerts or saved preferences.',
    selected,tool('refresh','Refresh preview',run));
  const slider=history?div('panel disc-slider',rangeText,small('119 days ago'),range,small('Today')):null;
  run();
  return stack(intro,slider,box);
 }
 window.chrome.webview.addEventListener('message',e=>{
  const m=e.data;
  if(m.type!=='preview'||m.token!==lastPreview?.token)return;
  const box=lastPreview.box;
  if(!box.isConnected){lastPreview=null;return}
  box.replaceChildren(m.error?panel(muted(m.error)):m.kind==='replay'?historical(m):impact(m));
  box.setAttribute('aria-busy','false');box.dataset.done='true';
  lastPreview=null;
 });

 function page(){
  const navigation=div('disc-nav',sections.map(([tag,text,key])=>{
   const active=options.tab===tag;
   const paid=data.plus===false&&['replay','exclude'].includes(tag);
   const button=btn(text+(paid?' · Plus':''),key,()=>drill(tag),active?'disc-button active':'disc-button');
   button.setAttribute('aria-pressed',String(active));
   return button;
  }));
  navigation.setAttribute('role','group');navigation.setAttribute('aria-label','Discovery views');
  const views={daily,bridges,events,questions,replay:preview,exclude:preview};
  const locked=data.plus===false&&['replay','exclude'].includes(options.tab);
  return div('discovery-page stack',navigation,locked?plusPanel(options.tab):views[options.tab]());
 }
 return {page,drill};
})();
function discoveryPage(){return discovery.page()}
function openDiscovery(tab='daily',url){discovery.drill(tab,url)}

