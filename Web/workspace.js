'use strict';
Object.assign(paths,{
 library:'M3 7V4h7l2 3h9v13H3V7zm0 3h18',
 star:'M12 2l3 6.6 7 .9-5.2 5 1.4 7-6.2-3.4-6.2 3.4 1.4-7-5.2-5 7-.9z',
 tag:'M3 4h9l10 10-8 8L3 12zm5 4v.1h.1V8z',
 more:'M5 11a1 1 0 1 1-.01 0M12 11a1 1 0 1 1-.01 0M19 11a1 1 0 1 1-.01 0',
 edit:'M4 16L17 3l4 4L8 20l-5 1zM14 6l4 4',
 copy:'M8 8h13v13H8zM3 16V3h13',
 link:'M9 15l6-6M8 10l-3 3a4.3 4.3 0 1 0 6 6l3-3M16 14l3-3a4.3 4.3 0 0 0-6-6l-3 3'
});
let library={categories:[],starredTerms:[]},categoryIndex=new Map(),keywordIndex=new Map();
const pendingEdits=new Map();
let editToken=0;
const libraryState={section:'favorites',term:'',filter:'all',query:'',sort:'top'};
const palette=['#49dfce','#77acff','#be9bff','#ffb769','#65d5ff','#fa8aaa','#9cda72','#ebd368'];
const tint=c=>palette[c.color]||palette[0];
const groupById=id=>library.categories.find(c=>c.id===id);
const currentCategory=()=>groupById(libraryState.section);
function indexWorkspace(){
 if(!data)return;
 const virtual=library.starredTerms.map((term,i)=>({id:-i-1,keywords:[term],included:[],excluded:[]}));
 categoryIndex=indexCategories(data.result.items,[...library.categories,...virtual]);
 keywordIndex=new Map(library.starredTerms.map((t,i)=>[t,categoryIndex.get(-i-1).items]));
 if(typeof libraryState.section==='number'&&!currentCategory())libraryState.section='favorites';
 if(libraryState.section==='keyword'&&!keywordIndex.has(libraryState.term))libraryState.section='favorites';
}
function editLibrary(action,details,done){
 const token=++editToken;
 pendingEdits.set(token,done);
 send('library',{action,id:0,token,...details});
}
function receiveWorkspace(m){
 const done=pendingEdits.get(m.token);pendingEdits.delete(m.token);
 if(m.error){toast(m.error);return}
 library=m.library;indexWorkspace();
 if(data){render();done?.(m.id)}
}
function openSection(section,term=''){
 Object.assign(libraryState,{section,term,query:'',filter:'all'});
 navigate('library');
}
function editCategory(category=null,attach=null){
 const field=input('Category name',category?.name||'',60);
 field.id='category-name';
 const swatches=div('swatches');
 let selected=category?.color??library.categories.length%palette.length;
 const names=['Teal','Blue','Violet','Orange','Sky','Rose','Green','Yellow'];
 function draw(){
  swatches.replaceChildren(...palette.map((c,i)=>{
   const choice=color(tool('check','Choose '+names[i],()=>{selected=i;draw();swatches.children[i].focus()},'swatch'),c);
   choice.setAttribute('aria-pressed',String(i===selected));return choice;
  }));
 }
 draw();
 function save(){
  const name=field.value.trim();
  if(!name){field.focus();return}
  if(library.categories.some(c=>c.id!==category?.id&&escEq(c.name,name))){toast('A category with that name already exists.');return}
  editLibrary('category',{id:category?.id||0,name,color:selected},id=>{
   closeDialog();
   if(attach)attach(groupById(id));
   else if(!category)openSection(id);
   else toast('Category updated');
  });
 }
 field.onkeydown=e=>{if(e.key==='Enter')save()};
 modal(title(category?'Edit category':'New user category'),field,label('Color'),swatches,
  muted('Add stories by hand or link keywords to include matching news automatically.'),
  row(fill(),btn('Cancel',null,closeDialog),btn(category?'Save changes':'Create category','check',save,'primary save-category')));
 field.focus();field.select();
}
function removeCategory(c){
 modal(title('Delete “'+c.name+'”?'),muted('This removes the category, its keyword links and assignments. Your stories, favorites and other categories will stay in place.'),
  row(fill(),btn('Cancel',null,closeDialog),btn('Delete category','trash',()=>editLibrary('delete',{id:c.id},()=>{
   closeDialog();toast('Category deleted');
  }),'button bad delete-category')));
}
function validKeyword(term){
 return !!term&&term.length<=120&&/[\p{L}\p{N}]/u.test(term)&&!/[\x00-\x1f]/.test(term);
}
function linkTerm(c,term,add=true){
 editLibrary('link',{id:c.id,term,add},()=>toast((add?'Linked to ':'Unlinked from ')+c.name));
}
function starKeyword(term,add){
 editLibrary('star',{term,add},()=>toast(add?'Added to favorite keywords':'Removed from favorite keywords'));
}
function askKeyword(c,initial=''){
 const field=input('Keyword or phrase',initial,120);
 field.id='rule-input';
 const save=()=>{
  const term=field.value.trim();
  if(!validKeyword(term)){toast('Enter a keyword or phrase with a letter or number.');field.focus();return}
  if(c?has(c.keywords,term):has(library.starredTerms,term)){toast('That keyword is already here.');return}
  closeDialog();
  if(c)linkTerm(c,term);else starKeyword(term,true);
 };
 field.onkeydown=e=>{if(e.key==='Enter')save()};
 const preview=small('');
 const update=()=>{
  const term=field.value.trim();
  if(!validKeyword(term)){preview.textContent='Matches whole words in headlines, summaries, publishers, fields and topics.';return}
  const n=indexCategories(data.result.items,[{id:1,keywords:[term],included:[],excluded:[]}]).get(1).items.length;
  preview.textContent=num(n)+(n===1?' current match':' current matches')+' · New stories will be checked on each scan.';
 };
 let wait;
 field.oninput=()=>{clearTimeout(wait);wait=setTimeout(update,200)};
 update();
 modal(title(c?'Link keyword':'Favorite a keyword'),c?row(color(span('dot'),tint(c)),title(c.name,3)):null,
  field,preview,row(fill(),btn('Cancel',null,closeDialog),btn(c?'Link keyword':'Add to favorites',c?'link':'star',save,'primary save-keyword')));
 field.focus();
}
function setMember(c,url,value){
 editLibrary('member',{id:c.id,url,value},()=>toast((value===1?'Added to ':value===-1?'Hidden from ':'Updated ')+c.name));
}
function categoryContains(c,url){
 const g=categoryIndex.get(c.id);
 return g.included.has(url)||(!g.excluded.has(url)&&g.matches.has(url));
}
function storyCategories(url){return library.categories.filter(c=>categoryContains(c,url))}
function folderChip(c){
 const b=color(btn(c.name,'library',()=>openSection(c.id),'folder-badge'),tint(c));
 return contextual(b,()=>categoryActions(c));
}
function storyFolders(item){
 return div('folder-line',btn('Add to category','library',e=>openContext(e,memberChoices(item)),'button slim'),
  storyCategories(item.story.url).map(folderChip));
}
function workspaceItems(){
 const {section,term,filter,query,sort}=libraryState;
 const cat=currentCategory(),g=cat&&categoryIndex.get(cat.id);
 let rows=data.result.items;
 if(cat){
  if(filter==='hidden')rows=rows.filter(i=>g.excluded.has(i.story.url));
  else if(filter==='manual')rows=g.items.filter(i=>g.included.has(i.story.url));
  else if(filter==='matched')rows=g.items.filter(i=>g.matches.has(i.story.url));
  else rows=g.items;
 }else if(section==='favorites')rows=rows.filter(i=>i.story.saved);
 else if(section==='keyword')rows=keywordIndex.get(term)||[];
 else if(section==='filed')rows=rows.filter(i=>library.categories.some(c=>categoryContains(c,i.story.url)));
 if(query){
  const words=query.trim().toLowerCase().split(/\s+/);
  rows=rows.filter(i=>{
   const text=[i.story.title,i.story.summary,i.story.publisher,...i.terms].join(' ').toLowerCase();
   return words.every(w=>text.includes(w));
  });
 }
 if(sort==='latest')rows=rows.slice().sort((a,b)=>Date.parse(b.story.published)-Date.parse(a.story.published));
 if(sort==='unread')rows=rows.filter(i=>!i.story.seen);
 return rows;
}
function libraryRail(){
 const {section,term}=libraryState,items=data.result.items;
 const entry=(name,key,n,ico,tone=consoleCyan)=>{
  const active=key===section&&(key!=='keyword'||name===term);
  const b=color(el('button','library-entry'+(active?' current':''),icon(ico,17),span('clip',name),fill(),span('num',num(n))),tone);
  return hint(action(b,()=>openSection(key,key==='keyword'?name:'')),name);
 };
 const cats=library.categories.map(c=>contextual(entry(c.name,c.id,categoryIndex.get(c.id).items.length,'library',tint(c)),
  ()=>categoryActions(c)));
 const terms=library.starredTerms.map(t=>keywordTarget(entry(t,'keyword',keywordIndex.get(t).length,'tag','#ffcd72'),t));
 const favorites=items.filter(i=>i.story.saved).length;
 const filed=new Set(library.categories.flatMap(c=>categoryIndex.get(c.id).items.map(i=>i.story.url))).size;
 const rail=div('panel library-rail',panelHead('library','My collections'),
  entry('Favorites','favorites',favorites,'star',amber),entry('Categorized','filed',filed,'layers'),
  entry('All stories','all',items.length,'feed'),
  div('rail-title',label('User categories'),fill(),tool('plus','New category',()=>editCategory(),'new-category')),
  cats.length?cats:btn('Create a category','plus',()=>editCategory(),'empty-link'),
  div('rail-title',label('Favorite keywords'),fill(),tool('plus','Favorite a keyword',()=>askKeyword(null))),
  terms.length?terms:btn('Add keyword','plus',()=>askKeyword(null),'empty-link'));
 return contextual(rail,()=>libraryActions());
}
function workspaceRow(i,c){
 const s=i.story,g=c&&categoryIndex.get(c.id),hidden=g?.excluded.has(s.url);
 const matches=g?.matches.get(s.url)||[];
 const reason=hidden?btn('Restore','refresh',()=>setMember(c,s.url,0),'button slim'):
  c?div('folder-line',g.included.has(s.url)?chip('Added manually',tint(c)):null,
   matches.map(t=>keywordTarget(btn(t,'tag',()=>navigate('feed',{query:t}),'matched-keyword'),t))):
  div('folder-line',storyCategories(s.url).map(folderChip));
 const headline=btn((s.revision?'['+s.revision+'] ':'')+s.title,null,()=>showStory(s.url),'library-headline');
 const node=div('library-story'+(s.seen?' seen':''),score(i),div('library-body',
  row(keywordTarget(span('byline clip',s.publisher),s.publisher),small('·'),small(ago(s.published))),
  headline,reason),div('library-tools',saveButton(s),storyOptions(i)));
 return storyTarget(node,i);
}
function workspaceStart(){
 const suggestions=data.result.trends.filter(t=>validKeyword(t.name)&&!has(library.starredTerms,t.name)).slice(0,3);
 return div('library-start',icon('star',34),title('Save your first story',1),
  muted('Use the star beside a headline to keep it in Favorites. Create a category to collect stories by subject, or favorite a keyword to follow it here.'),
  div('wrap',btn('Browse news','feed',()=>navigate('feed'),'primary'),btn('Create category','library',()=>editCategory())),
  suggestions.length?label('Favorite a trending keyword'):null,
  div('suggestions',suggestions.map(t=>keywordTarget(hint(action(el('button','suggestion',
   row(icon('plus',16),span('clip',t.name)),small(num(t.recent)+' stories · 7 days')),
    ()=>{starKeyword(t.name,true)}),'Favorite '+t.name),t.name))));
}
function workspacePage(){
 const c=currentCategory(),ls=libraryState;
 const term=ls.section==='keyword'?ls.term:null;
 const heading=c?.name||term||({all:'All stories',favorites:'Favorites',filed:'Categorized'})[ls.section];
 const rows=workspaceItems(),g=c&&categoryIndex.get(c.id);
 const filter=input('Search collection',ls.query);
 filter.type='search';filter.id='collection-search';
 function search(){
  ls.query=filter.value.trim();state.limit=50;render();
  const fresh=$('#collection-search');fresh.focus();fresh.setSelectionRange(fresh.value.length,fresh.value.length);
 }
 filter.onkeydown=e=>{if(e.key==='Enter')search()};
 filter.onsearch=search;
 const change=(key,value)=>{ls[key]=value;state.limit=50;render()};
 const links=c?div('rule-bar',c.keywords.map(t=>keywordTarget(div('linked-term',span('clip',t),
  tool('close','Unlink '+t,()=>linkTerm(c,t,false))),t)),
  btn('Link keyword','plus',()=>askKeyword(c),'button slim link-keyword')):null;
 const explain=c?'Any linked keyword adds matching stories here. Manually added stories stay until you remove them.':
  term?'Stories mentioning this favorite keyword. Link it to a category to combine it with other rules.':
  ls.section==='favorites'?'Star a story to save it here. Right-click any story to organize it.':
  ls.section==='filed'?'Stories in one or more user categories. Each story appears once.':
  'Right-click a story or use its actions menu to add it to a user category.';
 const info=div('collection-header',
  row(color(icon(c?'library':term?'tag':ls.section==='favorites'?'star':'layers',23),c?tint(c):amber),
   hint(title(heading,1),heading),fill(),term?btn('Link to category','link',e=>openContext(e,keywordChoices(term)),'button slim'):null,
   c?tool('more','Category actions',e=>openContext(e,categoryActions(c)),'category-actions'):null,
   btn('New category','plus',()=>editCategory(),'primary new-category')),
  muted(explain),links);
 if(c)contextual(info,()=>categoryActions(c));
 if(term)keywordTarget(info,term);
 const controls=div('collection-tools',span('result-count',num(rows.length)+(rows.length===1?' story':' stories')),
  c?select([['all','All in category'],['manual','Added manually'],['matched','Keyword matches'],['hidden','Hidden ('+g.excluded.size+')']],ls.filter,v=>change('filter',v)):null,
  fill(),el('label','collection-filter',filter,tool('search','Search collection',search)),
  select([['top','Top stories'],['latest','Latest first'],['unread','Unread only']],ls.sort,v=>change('sort',v)),
  tool('download','Export collection as CSV',()=>exportStories(rows)));
 const empty=ls.query||ls.sort==='unread'||c&&ls.filter!=='all'?
  blank('No matching stories','Try a different filter.',menuLink('Reset filters',()=>{ls.sort='top';openSection(ls.section,ls.term)})):
  ls.section==='favorites'?workspaceStart():blank(c?'Start collecting stories':'No stories here yet',
   c?'Link a keyword or right-click a story and choose Add to category.':'Use the star beside a headline or browse the latest coverage.',
   row(c?btn('Link a keyword','link',()=>askKeyword(c),'primary'):null,btn('Browse news','feed',()=>navigate('feed'))));
 const more=rows.length>state.limit?btn('Load more stories','plus',()=>{state.limit+=50;render()},'more button'):null;
 const panel=div('panel library-results',info,controls,rows.length?rows.slice(0,state.limit).map(i=>workspaceRow(i,c)):empty,more);
 return div('library-page',libraryRail(),panel);
}
