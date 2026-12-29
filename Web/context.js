'use strict';
// Registrations belong to UI nodes and disappear with them on the next render.
(() => {
 const factories=new WeakMap();
 let active;
 function contextual(node,factory){
  node.dataset.context='';
  factories.set(node,factory);
  return node;
 }
 function contextVisible(){return !!active?.menu.isConnected}
 function hideContext(restoreFocus=true){
  if(!active)return;
  const {menu,origin,selection}=active;
  active=null;
  menu.remove();
  if(restoreFocus&&origin?.isConnected){
   origin.focus({preventScroll:true});
   if(selection)origin.setSelectionRange(...selection);
  }
 }
 function place(){
  const {menu,x,y}=active;
  const {width,height}=menu.getBoundingClientRect();
  menu.style.left=Math.max(6,Math.min(x,innerWidth-width-6))+'px';
  menu.style.top=Math.max(6,Math.min(y,innerHeight-height-6))+'px';
 }
 function focusItem(button){
  const {menu}=active;
  button.focus({preventScroll:true});
  const box=button.getBoundingClientRect(),frame=menu.getBoundingClientRect();
  if(box.bottom>frame.bottom-6)menu.scrollTop+=box.bottom-frame.bottom+6;
  if(box.top<frame.top+6)menu.scrollTop-=frame.top+6-box.top;
 }
 function back(){
  if(active.levels.length===1)return;
  active.levels.pop();
  draw();
 }
 function draw(){
  const {menu,levels}=active,level=levels.at(-1);
  const fragment=document.createDocumentFragment();
  const choices=[];
  function addButton(item,isBack=false){
   const sub=Array.isArray(item.items);
   const checkable=typeof item.checked==='boolean';
   const text=String(item.text);
   const glyph=item.icon?icon(item.icon,16):span('');
   const next=sub?icon('right',15):item.checked?icon('check',16):null;
   const button=el('button','context-item',glyph,span('context-text',text),next);
   button.type='button';
   button.tabIndex=-1;
   button.title=text;
   button.disabled=!!item.disabled||(sub?!item.items.length:typeof item.run!=='function');
   button.classList.toggle('context-danger',!!item.danger);
   button.classList.toggle('context-back',isBack);
   button.setAttribute('role',checkable?'menuitemcheckbox':'menuitem');
   if(checkable)button.setAttribute('aria-checked',String(item.checked));
   if(sub)button.setAttribute('aria-haspopup','menu');
   if(!button.disabled)choices.push(button);
   button.onclick=event=>{
    event.stopPropagation();
    if(!active||menu!==active.menu||button.disabled)return;
    if(isBack){back();return}
    if(sub){
     level.index=choices.indexOf(button);
     levels.push({items:item.items,name:text,index:0});
     draw();
     return;
    }
    hideContext();
    item.run();
   };
   fragment.append(button);
  }
  if(levels.length>1){
   addButton({text:'Back',icon:'right',run:back},true);
   if(!level.items[0]?.heading)fragment.append(div('context-heading',level.name));
  }
  let gap=false;
  for(const item of level.items){
   if(!item){gap=!!fragment.lastChild;continue}
   if(gap){
    const rule=el('hr');rule.setAttribute('role','separator');fragment.append(rule);
    gap=false;
   }
   if(item.heading!=null){
    const heading=String(item.heading);
    fragment.append(hint(div('context-heading',heading),heading));
   }else addButton(item);
  }
  active.choices=choices;
  menu.setAttribute('aria-label',String(level.items[0]?.heading||level.name));
  menu.replaceChildren(fragment);
  menu.scrollTop=0;
  place();
  const first=levels.length>1&&choices.length>1?1:0;
  focusItem(choices[Math.max(first,level.index)]||menu);
 }
 function openContext(event,items){
  event.preventDefault();
  event.stopPropagation();
  hideContext(false);
  if(!items?.length)return;
  const anchor=event.currentTarget instanceof Element?event.currentTarget:event.target;
  const rect=anchor?.getBoundingClientRect?.()||{left:6,bottom:6};
  const atKey=event.type==='keydown'||(!event.clientX&&!event.clientY&&event.button!==2);
  const origin=event.target.closest?.('input,textarea,button,[tabindex]')||document.activeElement;
  const selection=origin?.selectionStart!=null?[origin.selectionStart,origin.selectionEnd,origin.selectionDirection]:null;
  const menu=div('context-menu');
  menu.setAttribute('role','menu');
  menu.tabIndex=-1;
  // Keep the menu inside the active dialog's focus scope. The popover layer escapes its scroll clip.
  if(menu.showPopover)menu.popover='manual';
  (document.querySelector('dialog[open]')||document.body).append(menu);
  menu.showPopover?.();
  active={menu,origin,selection,levels:[{items,name:'Actions',index:0}],
   x:atKey?rect.left:event.clientX,y:atKey?rect.bottom+3:event.clientY};
  menu.onmousedown=e=>{if(e.target.closest('button'))e.preventDefault()};
  menu.onclick=e=>e.stopPropagation();
  draw();
 }
 function invoke(event){
  event.preventDefault();
  event.stopPropagation();
  if(!data||sharing||active?.menu.contains(event.target))return;
  let items;
  if(!event.target.closest?.('input,textarea,[contenteditable]')){
   for(let n=event.target;n&&!items;n=n.parentElement)items=factories.get(n)?.(event);
  }
  openContext(event,items||defaultContext(event));
 }
 window.addEventListener('contextmenu',invoke,true);
 window.addEventListener('keydown',event=>{
  const key=event.key;
  if(key==='ContextMenu'||(event.shiftKey&&key==='F10')){
   invoke(event);return;
  }
  if(!contextVisible())return;
  if(key==='Tab'){hideContext();return}
  const {choices,levels}=active;
  const i=choices.indexOf(document.activeElement),current=choices[i];
  if(['ArrowUp','ArrowDown','ArrowLeft','ArrowRight','Home','End','Escape','Enter',' '].includes(key)){
   event.preventDefault();event.stopImmediatePropagation();
   if(key==='Escape'){hideContext();return}
   if(key==='ArrowLeft'){back();return}
   if(key==='ArrowRight'){if(current?.hasAttribute('aria-haspopup'))current.click();return}
   if(key==='Enter'||key===' '){if(!event.repeat)current?.click();return}
   if(!choices.length)return;
   const next=key==='Home'?0:key==='End'?choices.length-1:
    (i+(key==='ArrowDown'?1:-1)+choices.length)%choices.length;
   levels.at(-1).index=next;
   focusItem(choices[next]);
  }else if(event.altKey||event.ctrlKey||event.metaKey||/^F\d+$/.test(key)){
   hideContext();
  }
 },true);
 const outside=e=>{if(active&&!active.menu.contains(e.target))hideContext(false)};
 document.addEventListener('pointerdown',outside,true);
 document.addEventListener('focusin',outside,true);
 document.addEventListener('scroll',outside,true);
 window.addEventListener('resize',()=>hideContext(false));
 window.addEventListener('blur',()=>hideContext(false));
 function rowContext(tr){
  return contextual(tr,e=>factories.get(tr.querySelector('[data-context]'))?.(e));
 }
 Object.assign(window,{contextual,rowContext,openContext,hideContext,contextVisible});
})();
