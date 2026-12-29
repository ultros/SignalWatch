// Offline feed review interactions. All source URLs and messages are synthetic.
const assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs'),path=require('node:path');
let mounted;
const descendants=n=>n instanceof Node?[n,...n.children.flatMap(descendants)]:[];
class Node {
 constructor(tag){
  this.tag=tag;this.children=[];this.attributes={};this.dataset={};this.value='';this.style={setProperty(){}};
  this.classList={toggle:()=>{}};
 }
 setAttribute(name,value){this.attributes[name]=String(value)}
 removeAttribute(name){delete this.attributes[name]}
 append(...children){this.children.push(...children)}
 replaceChildren(...children){this.children=children}
 get textContent(){return this.children.map(n=>n instanceof Node?n.textContent:String(n)).join('')}
 set textContent(v){this.children=[v]}
 get isConnected(){return descendants(mounted).includes(this)||descendants(popup).includes(this)}
 matches(s){return s.split(',').some(k=>k[0]==='.'?(this.className||'').split(' ').includes(k.slice(1)):
  k[0]==='#'?k.slice(1)===this.id:this.tag===k)}
 querySelectorAll(s){return this.children.flatMap(descendants).filter(n=>n.matches(s))}
 querySelector(s){return this.querySelectorAll(s)[0]}
 focus(){document.activeElement=this}
 click(){if(!this.disabled)this.onclick({})}
}
const document={createElement:t=>new Node(t),createElementNS:(_,t)=>new Node(t)};
const popup=new Node('dialog'),events=[],sent=[],toasts=[],routes=[];
const old={name:'Old source',url:'https://old.example/feed',enabled:true,group:'Research'};
const live={name:'Current feed',url:'https://current.example/feed',enabled:true,group:'Research'};
const ready={url:'https://demo.example/feed',origin:'https://demo.example/',name:'<script>untrusted</script>',
 group:'Research',quality:90,entries:4,latest:'2026-12-27',status:'ready',reason:'Good coverage',
 headlines:['First article','<img src=x onerror=alert(1)>'],checked:'2026-12-28'};
const earlier=['weak','duplicate','blocked','dismissed'].map((status,i)=>({...ready,status,quality:15,url:'https://demo.example/'+i,reason:status+' reason'}));
const failure={url:old.url,failures:4,since:'2026-12-15',last:'2026-12-28',dead:true,error:'No entries',
 suggestions:[{url:ready.url,name:ready.name,reason:'Same field',kind:'candidate'},{url:live.url,name:live.name,reason:'Similar',kind:'existing'}]};
const fixture={type:'feedReview',candidates:[ready,...earlier],failures:[failure],enabled:true,busy:false,processed:3,total:3,summary:'Completed'};
const context=vm.createContext({
 Option:class extends Node {constructor(text,value){super('option');this.textContent=text;this.value=value}},
 document,popup,URL,data:{sources:[old,live],config:{automatic:true}},sharing:false,state:{page:'feedReview'},progress:{active:false},
 chrome:{webview:{addEventListener:(_,fn)=>events.push(fn),postMessage:o=>sent.push(o)}},
 modal:(...children)=>{popup.open=true;popup.replaceChildren(...children)},closeDialog:()=>{popup.open=false;popup.replaceChildren()},
 toast:t=>toasts.push(t),navigate:(route,opts)=>routes.push({route,opts}),
 toggle:(on,fn)=>{const n=new Node('button');n.onclick=fn;return n},
 choice:(text,icon,run)=>({text,icon,run}),copyChoice:()=>({}),contextual:(n,fn)=>{n.context=fn;return n}
});
context.window=context;
for(const src of ['ui','feed-review']){
 vm.runInContext(fs.readFileSync(path.join(__dirname,'../../Web',src+'.js'),'utf8'),context,{filename:src+'.js'});
}
const dispatch=m=>events.forEach(fn=>fn({data:m}));
const find=s=>mounted.querySelector(s);
const tab=id=>mounted.querySelectorAll('.fr-tab').find(n=>n.dataset.frTab===id).click();
dispatch(fixture);mounted=context.feedReviewPage();
assert.equal(mounted.querySelectorAll('.fr-card').length,1);
assert.ok(mounted.textContent.includes(ready.url)&&mounted.textContent.includes(ready.origin));
find('.fr-run').click();assert.equal(sent.at(-1).action,'run');
find('.fr-auto').querySelector('button').click();assert.equal(sent.at(-1).enabled,false);
const search=find('.fr-search');
search.focus();search.value='missing';search.oninput();assert.equal(mounted.querySelectorAll('.fr-card').length,0);
dispatch({type:'feedReview',busy:true,processed:2,total:24});
assert.equal(find('.fr-track').value,2);assert.ok(find('.fr-run').disabled);
dispatch(fixture);
assert.ok(search===find('.fr-search')&&search===document.activeElement&&search.value==='missing');
find('.fr-clear').click();
find('.fr-preview').click();assert.ok(popup.open&&popup.textContent.includes('<img'));
assert.equal(popup.querySelectorAll('img,script,a').length,0);
popup.querySelector('.fr-approve').click();assert.ok(popup.querySelector('.fr-confirm'));
popup.querySelector('.fr-confirm').click();assert.equal(sent.at(-1).action,'approve');
assert.equal(sent.at(-1).url,ready.url);assert.ok(!sent.at(-1).replaceUrl);
find('.fr-dismiss').click();assert.equal(sent.at(-1).action,'dismiss');
tab('dismissed');find('.fr-undo').click();assert.equal(sent.at(-1).action,'undo');
tab('filtered');assert.equal(mounted.querySelectorAll('.fr-card').length,3);
assert.ok(!find('.fr-approve'));
find('.fr-kind').value='duplicate';find('.fr-kind').onchange();
assert.equal(mounted.querySelectorAll('.fr-card').length,1);assert.ok(mounted.textContent.includes('duplicate reason'));
find('.fr-recheck').click();assert.equal(sent.at(-1).action,'recheck');
tab('failures');assert.ok(mounted.textContent.includes('Likely dead'));
find('.fr-find').click();assert.equal(sent.at(-1).action,'find');
find('.fr-retry').click();assert.equal(sent.at(-1).op,'scanOne');
find('.fr-existing').click();assert.equal(routes.at(-1).opts.sourceSearch,live.name);
find('.fr-replace').click();assert.ok(popup.textContent.includes(old.url)&&popup.textContent.includes(ready.url));
popup.querySelector('.fr-confirm').click();assert.equal(sent.at(-1).replaceUrl,old.url);
find('.fr-replace').click();
dispatch({...fixture,candidates:earlier});
const before=sent.length;
popup.querySelector('.fr-confirm').click();assert.equal(sent.length,before);
assert.ok(toasts.at(-1).includes('changed'));
find('.fr-page').click();const url=popup.querySelector('#fr-url');
for(const invalid of ['http://example.test','https://a@publisher.test','https://publisher.test/path?token=abc','https://127.0.0.1/']){
 url.value=invalid;popup.querySelector('.fr-submit').click();assert.equal(sent.length,before);
}
url.value='https://news.example.test/';popup.querySelector('.fr-submit').click();
assert.equal(sent.at(-1).action,'page');assert.equal(sent.at(-1).url,url.value);
assert.ok(sent.every(m=>['feedReview','scanOne'].includes(m.op)));
console.log('Feed review UI checks passed for progress, focus, approval, replacement, filters, stale actions and safe previews.');
