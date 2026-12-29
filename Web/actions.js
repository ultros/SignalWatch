'use strict';
const choice=(text,icon,run,extra)=>({text,icon,run,...extra});
const submenu=(text,icon,items)=>({text,icon,items});
const copyChoice=(text,value)=>choice(text,'copy',()=>send('copyText',{text:value}));
function selectedPhrase(e){
 const selected=window.getSelection();
 if(!selected?.rangeCount||selected.isCollapsed)return '';
 const root=selected.getRangeAt(0).commonAncestorContainer;
 if(!(root.contains(e.target)||e.target.contains(root)))return '';
 return selected.toString().replace(/\s+/g,' ').trim();
}
function watchChoice(t){
 const on=has(data.config.watchTerms,t);
 return choice(on?'Remove from watchlist':'Add to watchlist','watch',()=>send('watch',{term:t,add:!on}));
}
function muteChoice(t){
 const off=has(data.config.muted,t);
 return choice(off?'Unmute related alerts':'Mute related alerts','mute',()=>changeMute(t,off));
}
function keywordChoices(t){
 return [{heading:'Link “'+t+'”'},...library.categories.map(c=>{
  const linked=has(c.keywords,t);
  return choice((linked?'Unlink from ':'')+c.name,'library',()=>linkTerm(c,t,!linked),{checked:linked});
 }),null,choice('New user category…','plus',()=>editCategory(null,c=>linkTerm(c,t)))];
}
function termActions(term){
 const starred=has(library.starredTerms,term);
 return [{heading:term},
  choice(starred?'Remove from favorite keywords':'Add to favorite keywords','star',()=>starKeyword(term,!starred)),
  submenu('Link keyword to category','link',keywordChoices(term)),
  choice('Find related stories','search',()=>navigate('feed',{query:term})),
  null,watchChoice(term),muteChoice(term),null,copyChoice('Copy keyword',term),
  choice('Open my workspace','library',()=>navigate('library'))];
}
function keywordTarget(node,t){
 if(!validKeyword(t))return node;
 return contextual(node,e=>{
  const text=selectedPhrase(e);
  return termActions(validKeyword(text)?text:t);
 });
}
function categoryActions(c){
 return [{heading:c.name},choice('Open category','library',()=>openSection(c.id)),
  choice('Link keyword…','link',()=>askKeyword(c)),
  choice('Rename or change color…','edit',()=>editCategory(c)),
  choice('Create Top 5 report','reports',()=>{
   Object.assign(reportOptions,{kind:'category',category:c.id,range:'0',query:'',name:''});
   navigate('reports');
  }),
  choice('Export stories to CSV…','download',()=>exportStories(categoryIndex.get(c.id).items)),
  null,choice('Delete category…','trash',()=>removeCategory(c),{danger:true})];
}
function memberChoices(item){
 const url=item.story.url;
 return [{heading:'User categories'},...library.categories.map(c=>{
  const g=categoryIndex.get(c.id),on=categoryContains(c,url);
  const matched=g.matches.has(url);
  if(on)return choice((matched?'Hide from ':'Remove from ')+c.name,'library',()=>setMember(c,url,matched?-1:0),{checked:true});
  return choice(c.name,'library',()=>setMember(c,url,1));
 }),null,choice('New user category…','plus',()=>editCategory(null,c=>setMember(c,url,1)))];
}
function storyActions(item,event){
 const s=item.story;
 const selected=event&&selectedPhrase(event);
 const terms=[...new Set([...item.terms,...item.topics,s.publisher])].filter(validKeyword);
 const attach=t=>submenu('Link “'+t+'”','link',keywordChoices(t));
 const rules=[...terms.map(attach),null,choice('Type a keyword…','edit',()=>customLink())];
 const related=terms.map(t=>submenu(t,'tag',termActions(t)));
 const vote=v=>send('vote',{url:s.url,value:s.vote===v?0:v});
 const current=state.page==='library'?currentCategory():null;
 const hidden=current&&categoryIndex.get(current.id).excluded.has(s.url);
 const removal=current&&categoryIndex.get(current.id).matches.has(s.url)?-1:0;
 const auto=library.categories.filter(c=>{
  const g=categoryIndex.get(c.id);
  return g.matches.has(s.url)&&!g.included.has(s.url)&&!g.excluded.has(s.url);
 });
 return [{heading:s.title},
  ...(selected?[copyChoice('Copy selection',selected),...(validKeyword(selected)?[attach(selected)]:[]),null]:[]),
  choice(s.saved?'Remove from favorites':'Add to favorites','star',()=>send('save',{url:s.url,value:+!s.saved})),
  submenu('Add to category','library',memberChoices(item)),
  ...(current?[choice(hidden?'Restore in this category':removal<0?'Hide from this category':'Remove from this category',
    hidden?'refresh':'min',()=>setMember(current,s.url,hidden?0:removal))]:[]),
  ...(auto.length?[submenu('Keep in category','check',auto.map(c=>choice(c.name,'library',()=>setMember(c,s.url,1))))]:[]),
  submenu('Link keyword to category','link',rules),
  null,choice('Read story','feed',()=>showStory(s.url)),
  submenu('Notebook','notebook',notebookActions(item)),
  choice('Explore story paths','tree',()=>openDiscovery('events',s.url)),
  choice('Open original source…','external',()=>send('open',{url:s.url})),
  choice(s.seen?'Mark as unread':'Mark as read','watch',()=>{
   if(popupStory===s.url)closeDialog();
   send('seen',{url:s.url,value:+!s.seen});
  }),
  submenu('Tune my feed','pulse',[
   choice(s.vote===1?'Clear positive rating':'More like this','up',()=>vote(1)),
   choice(s.vote===-1?'Clear negative rating':'Less like this','min',()=>vote(-1)),
   null,...related]),
  submenu('Mute or unmute alerts','alerts',terms.map(t=>{
   const muted=has(data.config.muted,t);
   return choice((muted?'Unmute ':'Mute ')+t,muted?'alerts':'mute',()=>changeMute(t,muted));
  })),
  null,copyChoice('Copy headline',s.title),copyChoice('Copy link',s.url)];
}
function customLink(){
 const field=input('Keyword or phrase','',120);
 const next=()=>{
  const t=field.value.trim();
  if(!validKeyword(t)){toast('Enter a keyword or phrase.');return}
  closeDialog();
  const choices=keywordChoices(t);
  modal(title('Link “'+t+'”'),muted('Select a category to add or remove this keyword.'),
   choices.filter(a=>a?.run).map(a=>btn(a.text,a.icon,()=>{closeDialog();a.run()},'button')));
 };
 field.onkeydown=e=>{if(e.key==='Enter')next()};
 modal(title('Link keyword to category'),field,btn('Choose category','right',next,'primary'));
 field.focus();
}
function storyTarget(node,item){node.storyUrl=item.story.url;return contextual(node,e=>storyActions(item,e))}
function storyAndKeyword(item,actions){
 return [...storyActions(item).slice(0,3),null,...actions];
}
function storyOptions(item){return tool('more','Story actions',e=>openContext(e,storyActions(item,e)),'story-options')}
function publisherActions(name){
 return [{heading:name},choice('Stories by this publisher','feed',()=>navigate('feed',{publisher:name})),
  ...termActions(name).slice(1)];
}
function sourceActions(s,remove){
 return [{heading:s.name},choice(s.enabled?'Pause this source':'Enable this source','sources',()=>send('toggle',{url:s.url})),
  ...(s.enabled?[choice('Check this feed now','refresh',()=>send('scanOne',{url:s.url}))]:[]),
  ...(s.enabled?[choice('Find related feeds','feedReview',()=>{navigate('feedReview');send('feedReview',{action:'find',url:s.url})})]:[]),
  choice('Open feed…','external',()=>send('open',{url:s.url})),copyChoice('Copy feed address',s.url),
  null,...termActions(s.name).slice(1,3),muteChoice(s.name),
  null,choice('Remove source…','trash',()=>remove(s),{danger:true})];
}
function libraryActions(){
 return [{heading:'My workspace'},
  choice('Open my workspace','library',()=>navigate('library')),
  choice('View favorites','star',()=>openSection('favorites')),
  choice('New user category…','plus',()=>editCategory()),
  choice('Favorite a keyword…','tag',()=>askKeyword(null)),
  choice('Link keyword to category…','link',customLink),
  ...(library.categories.length?[submenu('Open category','library',library.categories.map(c=>choice(c.name,'library',()=>openSection(c.id))))]:[])];
}
function pageActions(page){
 if(page==='library')return libraryActions();
 const actions={
  feed:choice('Find stories','search',()=>handleMenu({command:'find'})),
  sources:choice('Add feed…','plus',addSource),
  feedReview:choice('Discover new feeds','refresh',()=>{navigate('feedReview');send('feedReview',{action:'run'})}),
  alerts:choice('Mute a term…','mute',()=>askTerm('mute')),
  tree:choice('Watch a term…','watch',()=>askTerm('watch')),
  settings:choice('Check for updates…','refresh',()=>send('checkUpdates')),
  reports:choice('Create favorites report','star',()=>{Object.assign(reportOptions,{kind:'saved',query:'',range:'0',name:''});navigate('reports')})
 };
 return [{heading:names[page]},choice('Open '+names[page],page,()=>gotoPage(page)),actions[page],
  null,submenu('My workspace','library',libraryActions())];
}
function defaultContext(e){
 const field=e.target.closest?.('input,textarea');
 if(field){
  const text=field.selectionStart==null?'':field.value.slice(field.selectionStart,field.selectionEnd);
  const edit=(name,key)=>choice(name,'edit',()=>{field.focus();editText(key)});
  return [{heading:'Edit text'},edit('Undo','undo'),edit('Redo','redo'),null,
   ...(text?[copyChoice('Copy selection',text)]:[]),
   edit('Select all','select'),choice('Cut, copy or paste…','copy',()=>{field.focus();send('accessMenu',{key:'e'})}),
   ...(validKeyword(text)?[null,...termActions(text).slice(1,4)]:[])];
 }
 const t=selectedPhrase(e);
 if(t)return validKeyword(t)?termActions(t):[copyChoice('Copy selection',t),...libraryActions()];
 const panel=e.target.closest('.panel');
 if(panel?.matches('.source-panel'))return pageActions('sources');
 if(panel?.matches('.priority-panel,.activity-panel,.broadcast'))return pageActions('feed');
 if(panel?.matches('.fields-panel'))return pageActions('tree');
 if(panel?.matches('.momentum-panel'))return pageActions('trend');
 if(panel?.matches('.library-results')&&currentCategory())return categoryActions(currentCategory());
 const target=e.target.closest('button:not(:disabled)');
 const caption=target?.getAttribute('aria-label')||target?.innerText;
 return [...(caption?[choice(caption,'right',()=>target.click()),null]:[]),...libraryActions(),null,
  choice('Find stories','search',()=>handleMenu({command:'find'})),
  choice('Scan now','refresh',()=>send('scan')),
  choice('Settings','settings',()=>navigate('settings'))];
}
