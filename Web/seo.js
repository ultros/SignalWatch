'use strict';
// All aggregates are computed from the same associated articles shown in the evidence drawer.
function topicEvidence(topic){
 const groups=new Map(),profiles=new Map(),questions=[];
 for(const item of data.result.items){
  const s=item.story,elapsed=age(s.published);
  if(elapsed>=14*day||topic&&!has(item.terms,topic))continue;
  const current=elapsed<7*day;
  for(const term of new Set(item.terms)){
   const key=term.toLowerCase();
   if(!groups.has(key))groups.set(key,{items:[],previous:0,publishers:new Set(),profiles:new Set()});
   const g=groups.get(key);
   if(!current){g.previous++;continue}
   g.items.push(item);
   g.publishers.add(s.publisher);
   for(const p of s.profiles)g.profiles.add(p);
  }
  if(!current)continue;
  if(s.title.includes('?'))questions.push(item);
  for(const url of new Set(s.profiles)){
   if(!profiles.has(url)){
    const p=new URL(url);
    profiles.set(url,{url,platform:p.hostname,handle:p.pathname.split('/').filter(Boolean).at(-1)||p.hostname,
     publishers:new Set(),terms:new Map(),items:[]});
   }
   const g=profiles.get(url);
   g.publishers.add(s.publisher);g.items.push(item);
   for(const t of item.terms)g.terms.set(t,(g.terms.get(t)||0)+1);
  }
 }
 const list=[];
 for(const t of data.result.trends){
  const group=groups.get(t.name.toLowerCase());
  if(group?.items.length)list.push({...group,name:t.name,score:t.score,recent:group.items.length});
 }
 if(topic)list.sort((a,b)=>b.recent-a.recent||b.publishers.size-a.publishers.size);
 return {list,profiles,questions};
}

function evidenceDrawer(name,items,profile=''){
 const publishers=new Set(),related=new Map();
 for(const i of items){
  publishers.add(i.story.publisher);
  for(const t of i.terms)if(t!==name&&t!==state.seoTopic)related.set(t,(related.get(t)||0)+1);
 }
 const topics=[...related].sort((a,b)=>b[1]-a[1]).slice(0,6);
 const byDate=items.slice().sort((a,b)=>Date.parse(b.story.published)-Date.parse(a.story.published));
 const sample=byDate.slice(0,20);
 const summary=items.length+' stories  ·  '+publishers.size+' publishers  ·  Last 7 days';
 const focus=state.seoTopic&&state.seoTopic!==name?'Also mentions '+state.seoTopic:'';
 const brief=[name,profile,focus,summary,topics.map(([t,n])=>t+' ('+n+')').join('  ·  '),
  ...sample.map(({story:s})=>s.title+'\n'+s.publisher+'  ·  '+stamp(s.published)+'\n'+s.url)].filter(Boolean).join('\n\n');
 const list=stack(),more=btn('More sources','plus',load);
 let offset=0;
 function load(){
  const page=byDate.slice(offset,offset+20);
  list.append(...page.map(i=>storyTarget(div('evidence-story',btn(i.story.title,null,()=>showStory(i.story.url),'text-btn'),
   div('small',i.story.publisher+'  ·  '+stamp(i.story.published))),i)));
  offset+=page.length;more.hidden=offset>=byDate.length;
 }
 load();
 const counts=buckets(items,7);
 modal(label('Coverage evidence'),title(name,1),focus?muted(focus):null,
  profile?btn(profile,'external',()=>send('open',{url:profile}),'text-btn'):null,
  row(small(summary),fill(),hint(spark(counts,colors[0],true),'Daily totals, oldest first · '+counts.join(', '))),
  profile?muted('These stories or their publisher pages linked this account. The account may belong to a publisher.'):null,
  topics.length?div('wrap',topics.map(([t,n])=>keywordTarget(btn(t+'  ·  '+n,null,()=>{
   state.seoTopic=t;state.seo='keywords';navigate('seo');
  },'button slim'),t))):null,
  row(btn('Copy brief','copy',()=>send('copyText',{text:brief.slice(0,65536)})),
   btn('Export evidence','download',()=>exportCsv([['Subject','Profile','Topic filter','Publisher','Date','Headline','URL'],
    ...byDate.map(({story:s})=>[name,profile,state.seoTopic||'',s.publisher,s.published,s.title,s.url])]))),
  small('The brief includes up to 20 recent stories. The CSV includes every match.'),
  el('hr'),list,more);
 popup.className='drawer evidence';popup.scrollTop=0;
}

function seoPage(){
 const tab=state.seo,selected=state.seoTopic||'';
 const {list,profiles,questions}=topicEvidence(selected);
 const topicMenu=select([['','All topics'],...data.result.trends.map(t=>[t.name,t.name])],
   selected,v=>{state.seoTopic=v;render()});
 topicMenu.setAttribute('aria-label','Filter evidence by topic');
 const evidence=(t,label=t.recent+'')=>keywordTarget(btn(label,'right',()=>evidenceDrawer(t.name,t.items),'link evidence-button'),t.name);
 let head,rows,csv,help;
 if(tab==='social'){
  help='Public profiles linked by publishers or feed entries. Click a story count to review associations. Ownership and audience size are unverified.';
  head=['Public account','Network','Linked by','Top related topic','Stories'];
  const accounts=[...profiles.values()].sort((a,b)=>b.items.length-a.items.length).map(p=>({...p,
    pubs:[...p.publishers].join(', '),topic:[...p.terms].sort((a,b)=>b[1]-a[1])[0]?.[0]}));
  rows=accounts.map(p=>[contextual(hint(btn(p.handle,'external',()=>send('open',{url:p.url}),'text-btn'),p.url),
    ()=>[{heading:p.handle},choice('Review coverage','feed',()=>evidenceDrawer(p.handle,p.items,p.url)),
     choice('Open public profile…','external',()=>send('open',{url:p.url})),copyChoice('Copy profile link',p.url),
     ...(p.topic?[null,...termActions(p.topic)]:[])]),
    p.platform,p.pubs,p.topic?termLink(p.topic):'—',
    btn(String(p.items.length),'right',()=>evidenceDrawer(p.handle,p.items,p.url),'link evidence-button')]);
  csv=[[...head,'URL'],...accounts.map(p=>[p.handle,p.platform,p.pubs,p.topic,p.items.length,p.url])];
 }else if(tab==='answers'){
  help='Real headline questions and research prompts based on coverage. Click a prompt to inspect sources before writing an answer.';
  head=['Question','Origin','Publisher or topic','Evidence'];
  const suggestions=list.slice(0,20).map(t=>({q:selected&&selected!==t.name?
    'How does '+t.name+' relate to '+selected+'?':!t.previous?'Why is '+t.name+' in the news?':
    t.publishers.size>1?'What are different publishers reporting about '+t.name+'?':'What changed this week in '+t.name+'?',t}));
  rows=[...questions.map(i=>[storyTarget(btn(i.story.title,null,()=>showStory(i.story.url),'text-btn'),i),chip('Headline',colors[0]),
   i.story.publisher,ago(i.story.published)]),...suggestions.map(({q,t})=>[
    keywordTarget(btn(q,null,()=>evidenceDrawer(t.name,t.items),'text-btn'),t.name),chip('Suggested',colors[2]),t.name,evidence(t)])];
  csv=[head,...questions.map(i=>[i.story.title,'Headline',i.story.publisher,i.story.url]),
   ...suggestions.map(({q,t})=>[q,'Suggested',t.name,t.items.slice(0,5).map(i=>i.story.url).join(' | ')])];
 }else{
  help=(selected?'Only stories mentioning '+selected+' count here. Growth compares the same combination last week.':
   'Keywords ranked by coverage momentum. Search volume, traffic and AI citations are outside this data.')+
   ' Click a story count to see sources and copy a brief.';
  head=['Keyword or phrase','Stories','Growth','Publishers','Accounts',...(selected?[]:['Score']),'Watch'];
  rows=list.map(t=>[termLink(t.name),evidence(t),delta(t),t.publishers.size,t.profiles.size,...(selected?[]:[t.score]),watchButton(t.name)]);
  csv=[['Keyword','Filter','7 days','Prior 7 days','Publishers','Profile links',...(selected?[]:['Momentum'])],
    ...list.map(t=>[t.name,selected,t.recent,t.previous,[...t.publishers].join(' | '),[...t.profiles].join(' | '),...(selected?[]:[t.score])])];
 }
 return stack(div('panel padded stack',div('controls plain',
   tabs([['keywords','Keywords · '+list.length],['answers','AEO questions'],['social','Social accounts · '+profiles.size]],
    tab,v=>{state.seo=v;render()}),fill(),small('Last 7 days'),topicMenu,btn('Export CSV','download',()=>exportCsv(csv))),
   muted(help)),div('panel',rows.length?grid(head,rows):blank('No coverage yet','Refresh your sources to collect more articles.')));
}
