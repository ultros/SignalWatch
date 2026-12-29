// Exercise the real notebook UI using synthetic, offline stories.
const assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs'),path=require('node:path');
class Node {
 constructor(tag){this.tag=tag;this.children=[];this.attributes={};this.dataset={};this.style={setProperty(){}};this.value=''}
 setAttribute(key,value){this.attributes[key]=value}
 append(...parts){this.children.push(...parts);if(this.tag==='select'&&this.children.length)this.value=this.children[0].value}
 replaceChildren(...parts){this.children=[];this.append(...parts)}
 focus(){}
 select(){}
 checkValidity(){return this.value!==''&&Number.isInteger(+this.value)&&+this.value>=+this.min&&+this.value<=+this.max}
 click(){if(!this.disabled)this.onclick({})}
 get text(){return this.children.map(n=>n instanceof Node?n.text:n).join('')}
 get isConnected(){return popup.open&&all(popup).includes(this)}
 querySelector(s){return all(this).find(n=>s[0]==='.'?(n.className||'').split(' ').includes(s.slice(1)):
   s[0]==='#'?n.id===s.slice(1):n.tag===s)}
}
class Option extends Node {constructor(text,value){super('option');this.append(text);this.value=value}}
const all=n=>n instanceof Node?[n,...n.children.flatMap(all)]:[];
const button=(n,text)=>{const node=all(n).find(b=>b.tag==='button'&&(b.text===text||b.attributes['aria-label']===text));
 assert.ok(node,'Missing button '+text);return node};
const days=n=>new Date(Date.now()+n*86400000).toISOString();
const date=n=>days(n).slice(0,10);
const article=(id,title,offset)=>({story:{url:'https://example.test/'+id,title,summary:'A summary of the published claim',
 publisher:'Journal '+id,published:days(offset),topic:'Solar power'},terms:['Solar power'],topics:['Solar power']});
const a=article(1,'Riverdale solar panels deliver 15 MW',-40);
const b=article(2,'Riverdale solar panels deliver 25 MW',-20);
const c=article(3,'Delivery of Riverdale panels confirmed',0);
const items=[a,b,c];
const data={config:{notebook:[]},result:{items},byUrl:new Map(items.map(i=>[i.story.url,i]))};
const popup=new Node('dialog'),messages=[],toasts=[],stories=[],events=[];
let page;
const context=vm.createContext({
 data,popup,Option,document:{createElement:tag=>new Node(tag),createElementNS:(_,tag)=>new Node(tag)},
 choice:(text,icon,run)=>({text,icon,run}),submenu:(text,icon,items)=>({text,icon,items}),copyChoice:text=>({text}),
 isHardware:()=>true,storyTarget:n=>n,contextual:(n,f)=>{n.menu=f;return n},
 chrome:{webview:{postMessage:o=>messages.push(o),addEventListener:(kind,fn)=>events.push(fn)}},
 toast:text=>toasts.push(text),showStory:url=>stories.push(url),
 modal:(...body)=>{popup.replaceChildren(...body);popup.open=true},closeDialog:()=>{popup.open=false},
 navigate:route=>{if(route==='notebook'){popup.open=false;page=context.notebookPage()}},render:()=>{page=context.notebookPage()}
});
context.window=context;
for(const name of ['ui','notebook']){
 const script=fs.readFileSync(path.join(__dirname,'../../Web',name+'.js'),'utf8');
 vm.runInContext(script,context,{filename:name+'.js'});
}
const open=tab=>context.openNotebook(tab);
const submit=()=>popup.querySelector('.nb-submit').click();
const ack=(error)=>events[0]({data:{type:'notebookDone',token:messages.at(-1).token,error}});
const root={id:'demo',created:days(-10),title:'Solar rollout',source:a.story,decision:'',steps:[]};

open('claims');
assert.match(page.text,/Possible comparisons/);
button(page,'Compare').click();
assert.ok(popup.open);
submit();
assert.equal(messages.at(-1).kind,'claims');
assert.equal(messages.at(-1).source,b.story.url);
assert.equal(messages.at(-1).second,a.story.url);
assert.equal(messages.at(-1).claim,b.story.title);
ack('Synthetic validation error');
assert.ok(popup.open&&!popup.querySelector('.nb-submit').disabled);
submit();
data.config.notebook=[{...root,kind:'claims',second:b.story,claim:'15 MW <img src=x>',counterclaim:'25 MW'}];
ack();
assert.ok(page.querySelector('.nb-card'));
assert.ok(!page.querySelector('img'));
assert.ok(page.text.includes('<img src=x>'));
assert.equal(all(page).filter(n=>n.tag==='mark').length,2);
button(page,a.story.title).click();assert.equal(stories.at(-1),a.story.url);
button(page,'Resolve comparison').click();submit();
assert.ok(toasts.at(-1).includes('resolution'));
popup.querySelector('textarea').value='Different reporting periods';
submit();
assert.equal(messages.at(-1).decision,'resolved');
assert.equal(messages.at(-1).evidence,'');
data.config.notebook=[{...data.config.notebook[0],reviewed:days(0),decision:'resolved',result:'Different reporting periods'}];
ack();
assert.match(page.text,/Different reporting periods/);
button(page,'Reopen').click();submit();
assert.equal(messages.at(-1).action,'reopen');

data.config.notebook=[{...root,kind:'promises',term:'Riverdale panels',due:date(-5)}];
open('promises');
assert.match(page.text,/2 possible follow-ups/);
assert.ok(!page.text.includes('no follow-up since due date'));
button(page,'Record outcome').click();
assert.equal(popup.querySelector('.nb-picker').value,c.story.url);
data.config.notebook[0].term='unrelated keyword';open('promises');
assert.ok(page.text.includes('no follow-up since due date'));
assert.ok(page.text.includes('No matching later articles'));

data.config.notebook=[];open('predictions');
page.querySelector('.nb-add').click();
assert.equal(popup.querySelector('#nb-probability').value,'60');
popup.querySelector('#nb-title').value='Will the project launch?';
popup.querySelector('#nb-probability').value='101';
submit();assert.ok(toasts.at(-1).includes('percentage'));
popup.querySelector('#nb-probability').value='80';submit();
assert.equal(messages.at(-1).probability,80);
assert.equal(messages.at(-1).source,a.story.url);
const forecast={...root,kind:'predictions',probability:80,due:date(-1),reviewed:days(0)};
data.config.notebook=[{...forecast,decision:'yes'},{...forecast,decision:'no',probability:20},
 {...forecast,decision:'void'},{...forecast,decision:''}];
ack();
assert.match(page.text,/2 scored/);
assert.match(page.text,/0\.040/);
assert.match(page.text,/Solar power/);
button(page,'Export CSV').click();
const exported=messages.at(-1).rows;assert.equal(exported.length,5);
assert.ok(exported.every(r=>r.length===exported[0].length));

const prior={date:date(-10),source:a.story,stage:'prototype',note:'First prototype'};
const later={date:date(-5),source:b.story,stage:'review',note:'Reviewed in the field'};
data.config.notebook=[{...root,kind:'hardware',steps:[later,prior]}];open('hardware');
assert.ok(page.text.indexOf(prior.note)<page.text.indexOf(later.note));
button(page,'Edit milestone').click();submit();
assert.equal(messages.at(-1).at,1);
assert.equal(messages.at(-1).source,a.story.url);
ack();
button(page,'Add milestone').click();
popup.querySelector('textarea').value='Retail launch';submit();
assert.equal(messages.at(-1).at,-1);
assert.equal(messages.at(-1).action,'step');
assert.equal(messages.at(-1).note,'Retail launch');
const choices=context.notebookActions(c);
assert.equal(choices.filter(x=>x?.run).length,5);
choices.find(x=>x?.items).items[0].run();submit();
assert.equal(messages.at(-1).source,c.story.url);
console.log('Notebook UI checks passed for comparisons, due dates, coverage, scoring, source attribution, timeline editing and CSV.');
