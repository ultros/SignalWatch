'use strict';
// Strings are always text nodes. No data is interpreted as HTML.
const $=s=>document.querySelector(s);
function el(tag,cls,...children){
 const n=document.createElement(tag);
 if(cls)n.className=cls;
 n.append(...children.flat(Infinity).filter(v=>v!=null&&typeof v!=='boolean'));
 return n;
}
const div=(cls,...c)=>el('div',cls,...c),row=(...c)=>div('row',...c),stack=(...c)=>div('stack',...c);
const span=(cls,...c)=>el('span',cls,...c),muted=t=>span('muted',t),small=t=>span('small',t);
const title=(t,level=2)=>el('h'+level,'',t),fill=()=>div('fill'),label=t=>div('label',t);
function svg(tag,props,...children){
 const n=document.createElementNS('http://www.w3.org/2000/svg',tag);
 for(const [k,v] of Object.entries(props))n.setAttribute(k,v);
 n.append(...children.flat());return n;
}
const paths={
 logo:'M21.4 8.7A10 10 0 1 1 15.3 2.6 M17.7 11A5.8 5.8 0 1 1 13 6.3 M12 12L21 3 M12 11a1 1 0 1 0 .01 0',
 overview:'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z',
 feed:'M5 20a2 2 0 0 1-2-2V4h15v14a2 2 0 0 0 4 0V8h-4M5 20h15M7 8h7M7 12h7M7 16h4',
 pulse:'M2 12h5l3-8 4 16 3-8h5',
 tree:'M9 2h7v5H9z M12 7v5M5 17v-5h14v5 M2 17h6v5H2z M16 17h6v5h-6z',
 hardware:'M5 5h14v14H5z M9 9h6v6H9z M9 2v3m6-3v3M9 19v3m6-3v3M2 9h3m-3 6h3M19 9h3m-3 6h3',
 seo:'M4 21V10m5 11V6m5 15v-7m5 7V3',
 reports:'M5 3h10l4 4v14H5zM14 3v5h5M9 12h6M9 16h5',
 saved:'M6 3h12v18l-6-4-6 4z',
 alerts:'M18 9a6 6 0 0 0-12 0c0 7-3 7-3 8h18c0-1-3-1-3-8M10 20a2.5 2.5 0 0 0 4 0',
 sources:'M4 4a16 16 0 0 1 16 16M4 10a10 10 0 0 1 10 10M6 18a2 2 0 1 0 .01 0',
 settings:'M9 4l1-2h4l1 2 2 1 2-.5 2 3.5-1 2v4l1 2-2 3.5-2-.5-2 1-1 2h-4l-1-2-2-1-2 .5L3 16l1-2v-4L3 8l2-3.5 2 .5z M15.5 12a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0',
 globe:'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M2 12h20M12 2q-8 10 0 20q8-10 0-20',
 trend:'M3 17l6-6 4 4 8-9m-6 0h6v6',search:'M16 16l5 5M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 1 1 15 0',
 refresh:'M20 9A8.5 8.5 0 0 0 5 6L3 9m0-6v6h6M4 15a8.5 8.5 0 0 0 15 3l2-3m-6 0h6v6',
 arrow:'M4 12h16m-6-6 6 6-6 6',right:'M9 5l7 7-7 7',down:'M5 9l7 7 7-7',plus:'M5 12h14M12 5v14',close:'M5 5l14 14M5 19 19 5',
 full:'M3 9V3h6m6 0h6v6M3 15v6h6m6 0h6v-6',restore:'M5 7h12v12H5z M8 4h12v12',max:'M4 4h16v16H4z',min:'M5 12h14',
 database:'M3 6c0-5 18-5 18 0S3 11 3 6v12c0 5 18 5 18 0V6M3 12c0 5 18 5 18 0',
 download:'M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5',external:'M14 3h7v7m0-7L10 14M10 5H4v15h15v-6',
 check:'M4 12l5 5L20 6',shield:'M12 2L3 6v6q0 6 9 10 9-4 9-10V6z M8 12l3 3 5-6',
 mute:'M3 3l18 18M5 8l-1 6-2 3h15M8 5a6 6 0 0 1 10 4l1 5M10 20q2 3 4 0',
 watch:'M2 12q10-15 20 0-10 15-20 0M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
 clock:'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M12 6v6l4 2',
 up:'M3 10h4v10H3zM7 10c4-3 4-7 6-7s1 6 1 6h5q3 0 2 3l-2 7q0 1-2 1H7',
 priority:'M13 2L4 14h7l-1 8 10-13h-8z',
 exit:'M10 4H4v16h6M9 12h12l-5-5m5 5-5 5',trash:'M4 6h16M9 6V3h6v3M6 6l1 15h10l1-15M10 10v7m4-7v7',
 layers:'M2 7l10-5 10 5-10 5z M2 12l10 5 10-5M2 17l10 5 10-5',menu:'M4 6h16M4 12h16M4 18h16'
};
function icon(name,size=18){
 return svg('svg',{viewBox:'0 0 24 24',width:size,height:size,fill:'none',stroke:'currentColor',
 'stroke-width':name==='logo'?2.1:1.7,'stroke-linecap':'round','stroke-linejoin':'round','aria-hidden':'true'},
 svg('path',{d:paths[name]||paths.reports}));
}
function action(node,fn){node.onclick=fn;return node}
function hint(node,text){node.title=text;return node}
function btn(text,key,fn,cls='button'){
 const b=el('button',cls,key&&icon(key),text);
 b.type='button';return action(b,fn);
}
function tool(key,text,fn,cls=''){
 const b=btn('',key,fn,'tool '+cls);
 b.setAttribute('aria-label',text);return hint(b,text);
}
function select(options,value,fn){
 const s=el('select','',options.map(([v,t])=>new Option(t,v)));
 s.value=value;s.onchange=()=>fn(s.value);return s;
}
function input(placeholder='',value='',length=120){
 const i=el('input','');i.placeholder=placeholder;i.value=value;i.maxLength=length;
 i.setAttribute('aria-label',placeholder);return i;
}
function tabs(options,current,fn){
 return div('tabs',options.map(([v,t])=>btn(t,null,()=>fn(v),v===current?'selected':'')));
}
function send(op,fields={}){window.chrome.webview.postMessage({op,...fields})}
function color(node,c){node.style.setProperty('--tone',c);return node}
function chip(text,c){return color(span('chip',text),c)}
const colors=['#37d8bc','#72acff','#c09bff','#ffb667','#77d9fb','#f492ac','#a3dc83','#75c2ea','#f4d26a','#9daeff','#ea96db'];
const num=n=>Number(n).toLocaleString('en-US'),day=86400000;
function age(t){return Math.max(0,Date.now()-Date.parse(t))}
function ago(t){
 if(!t)return 'Never';
 const m=Math.floor(age(t)/60000);
 return m===0?'Just now':m<60?m+'m ago':m<1440?Math.floor(m/60)+'h ago':Math.floor(m/1440)+'d ago';
}
const stamp=t=>t?new Date(t).toLocaleString(undefined,{month:'short',day:'numeric',year:'numeric',hour:'2-digit',minute:'2-digit'}):'Never';
const escEq=(a,b)=>a.toLowerCase()===b.toLowerCase();
const has=(arr,v)=>arr.some(t=>escEq(t,v));
function blank(text,subtitle='',...actions){return div('empty',icon('logo',32),title(text,3),muted(subtitle),...actions)}
function menuLink(text,fn){return action(el('button','link',text,icon('arrow',15)),fn)}
function panelHead(key,name,...actions){return div('panel-head',icon(key,19),title(name),fill(),...actions)}
function exportCsv(rows){send('export',{rows:rows.map(r=>r.map(v=>String(v??'')))})}
function askTerm(mode){
 const field=input(mode==='mute'?'Phrase, topic or publisher':'Topic, product or keyword');
 const add=()=>{const t=field.value.trim();if(t){closeDialog();if(mode==='mute')changeMute(t,false);else send(mode,{term:t,add:true})}};
 field.onkeydown=e=>{if(e.key==='Enter')add()};
 modal(title(mode==='watch'?'Add to watchlist':'Mute related alerts'),
 muted(mode==='mute'?'Matching stories stay in the news feed.':'Matching stories will rank higher. Use a topic name to include all its keywords.'),
 field,btn(mode==='watch'?'Start watching':'Mute alerts',mode,add,'primary'));
 field.focus();
}
function watchButton(term){
 const on=has(data.config.watchTerms,term);
 return tool(on?'check':'plus',on?'Remove from watchlist':'Watch '+term,()=>send('watch',{term,add:!on}),on?'accent':'');
}
