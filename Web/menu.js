'use strict';
let releaseInfo={checking:false,installed:'',latest:null};
const projectLink=page=>send('projectLink',{page});
const externalButton=(text,page)=>btn(text,'external',()=>projectLink(page),'button slim');

function updatePanel(){
 if(data?.storeEdition)return small('Updates are provided by Microsoft Store.');
 const u=releaseInfo,checking=u.checking;
 const status=checking?'Checking GitHub…':u.error?'Couldn’t check for updates':
  u.available?'SignalWatch '+u.latest+' is available':!u.latest?'No update check yet':
  u.installed===u.latest?'You’re up to date':'Your build is newer than the published release';
 const text=u.error&&!checking?div('error',u.error):null;
 const check=btn(checking?'Checking…':'Check for updates','refresh',()=>send('checkUpdates'),
  u.available?'button':'primary');
 check.disabled=checking;
 const badges=[chip('Installed  '+u.installed,colors[1])];
 if(u.latest)badges.push(chip((u.error?'Last known  ':'Latest  ')+u.latest,colors[0]));
 const details=div('stack update-info',row(icon(checking?'refresh':u.error?'pulse':u.available?'download':u.latest?'check':'clock'),title(status,3)),
  text,div('wrap',badges),
  small('Last successful check · '+stamp(u.success)),u.error&&u.attempt?small('Last attempt · '+stamp(u.attempt)):null,
  !checking&&u.attempt&&data.config.updateChecks?small('Next automatic check · '+stamp(new Date(Date.parse(u.attempt)+day))):null,
  div('wrap',u.available?btn('Review release','external',()=>projectLink('update'),'primary'):null,check));
 details.setAttribute('role','status');
 return details;
}
function displayUpdate(m){
 releaseInfo=m;
 updateLink();
 if(m.show){
  modal(title('SignalWatch updates'),updatePanel(),el('hr'),
   muted('Checks use the official SignalWatch release on GitHub. Downloads and installation are always manual.'),
   row(menuLink('Update settings',()=>navigate('settings')),fill(),externalButton('Releases','releases')));
 }
 for(const panel of document.querySelectorAll('.update-info'))panel.replaceWith(updatePanel());
}
function showAbout(){
 modal(row(icon('logo',35),title('SignalWatch',1),chip('v'+releaseInfo.installed,colors[0])),
  muted('A desktop news monitor for technology, hardware and security.'),
  row(icon('tree'),span('',data.catalog.length+' topics in '+data.groups.length+' fields')),
  row(icon('sources'),span('',data.sources.filter(s=>s.enabled).length+' active feeds')),
  el('hr'),title('Jesse Lee Shelley · @ultros',3),
  muted(data.storeEdition?'© 2026. Microsoft Store terms apply. See the installed Store license.':'© 2026. Free to run unchanged, including at work. Modification, redistribution, resale and hosted services require paid written permission.'),
  div('wrap',externalButton('GitHub','project'),externalButton('License','license'),externalButton('Credits','notices')),
  el('hr'),updatePanel());
}
const shortcuts=[
 ['Add a feed','Ctrl+N'],['Scan now','F5'],['Find stories','Ctrl+K'],['My workspace','Ctrl+Shift+L'],['New user category','Ctrl+Shift+N'],['Context menu','Shift+F10'],
 ['Export stories to CSV','Ctrl+E'],['Back up the database','Ctrl+Shift+B'],
 ['Watch a term','Ctrl+Shift+W'],['Settings','Ctrl+,'],['Full screen','F11'],
 ['Move to another monitor','Ctrl+Shift+← / →'],['Quick start','F1'],['Keyboard shortcuts','Ctrl+/'],['Exit SignalWatch','Ctrl+Q']
];
function showGuide(){
 modal(title('Quick start'),
  title('1. Collect news',3),muted('Use Scan now to read enabled sources. Choose an interval under Settings. Minimize to keep monitoring in the tray. The gauge shows the highest story score in the past week.'),
  title('2. Follow topics',3),muted('Add a term under Edit. Select a map marker for mentions or expand the map to explore. Click a headline to see the source and score. Press F11 to switch between full screen and the desktop.'),
  title('3. Tune your results',3),muted('Rate stories to adjust local ranking. Mute a subject to silence its notifications without removing coverage.'),
  title('4. Organize coverage',3),muted('Right-click a story to add it to Favorites or a user category. Right-click a topic or selected text to link a keyword. My workspace shows your collections and the reasons articles match.'),
  title('5. Share a report',3),muted('Create a Top 5 infographic or export stories to CSV. Check source claims before sharing.'),
  title('6. Review new feeds',3),muted('Open Feed review to check new recommendations and failing sources. Approval runs a fresh check. Replacing a failing source pauses it and keeps your saved stories.'),
  div('wrap',btn('Keyboard shortcuts',null,showKeys),externalButton('Online guide','guide')));
}
function showKeys(){
 modal(title('Keyboard shortcuts'),div('keys',shortcuts.map(([name,key])=>row(name,fill(),el('kbd','',key)))),
  small('Press Alt and the first letter of a menu to open it. Use the arrow keys and Enter to choose a command.'));
}
function selectedText(){
 const field=document.activeElement;
 if(field instanceof HTMLInputElement)return field.value.slice(field.selectionStart,field.selectionEnd);
 return window.getSelection()?.toString()||'';
}
function editText(command,text){
 const field=document.activeElement;
 if(field instanceof HTMLInputElement){
  field.focus();
  if(command==='select')field.select();
  else if(command==='paste')document.execCommand('insertText',false,text);
  else if(command==='cut'){if(field.selectionStart!==field.selectionEnd&&selectedText()===text)document.execCommand('delete')}
  else if(command==='undo'||command==='redo')document.execCommand(command);
 }else if(command==='select'){
  window.getSelection().selectAllChildren(popup.open?popup:main);
 }else if(command==='cut')toast('Copied. Only input fields can be edited.');
 else toast('Click in a text field first.');
}
function handleMenu({command,text}){
 if(sharing)return;
 switch(command){
  case 'find':closeDialog();$('#search').focus();$('#search').select();break;
  case 'about':showAbout();break;
  case 'guide':showGuide();break;
  case 'keys':showKeys();break;
  case 'watch':case 'mute':askTerm(command);break;
  case 'source':addSource();break;
  case 'library':navigate('library');break;
  case 'category':editCategory();break;
  case 'backup':case 'restore':send(command);break;
  case 'export':
   exportStories(state.page==='library'?workspaceItems():['feed','saved','hardware'].includes(state.page)?filtered(state.filters):
    state.page==='overview'?filtered({view:state.tab}):data.result.items);break;
  case 'select':case 'cut':case 'paste':case 'undo':case 'redo':editText(command,text);break;
 }
}
window.addEventListener('keydown',e=>{
 if(!data)return;
 const key=e.key.toLowerCase();
 if(e.altKey&&!e.ctrlKey&&!e.shiftKey&&['f','e','v','t','h','a'].includes(key)){
  e.preventDefault();send('accessMenu',{key});return;
 }
 if(e.altKey)return;
 let command;
 if(e.ctrlKey){
  if(e.shiftKey)command=({b:'backup',w:'watch',l:'library',n:'category'})[key];
  else command=({n:'source',e:'export','/':'keys',',':'settings',q:'quit'})[key];
 }else if(e.key==='F1')command='guide';
 if(!command)return;
 e.preventDefault();
 if(e.repeat)return;
 if(command==='settings')navigate('settings');
 else if(command==='quit')send('quit');
 else handleMenu({command});
});
