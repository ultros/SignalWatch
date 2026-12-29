// Node, no network or dependencies. Synthetic reporting only.
const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const root=path.join(__dirname,'../../Web'),day=86400000,now=Date.now(),received=[],sent=[];
class Element {
 constructor(tag){this.tag=tag;this.children=[];this.attributes={};this.dataset={};this.style={setProperty(){}};this.isConnected=true}
 append(...nodes){this.children.push(...nodes)}
 replaceChildren(...nodes){this.children=nodes}
 setAttribute(k,v){this.attributes[k]=v}
 removeAttribute(k){delete this.attributes[k]}
 get childElementCount(){return this.children.length}
 get text(){return this.children.map(c=>c instanceof Element?c.text:c).join(' ')}
 focus(){}
}
const all=e=>e instanceof Element?[e,...e.children.flatMap(all)]:[];
const context=vm.createContext({URL,window:{chrome:{webview:{postMessage:m=>sent.push(m),addEventListener:(k,f)=>received.push(f)}}},
 document:{createElement:t=>new Element(t),createElementNS:(_,t)=>new Element(t),querySelector:()=>null},
 Option:function(){},saveButton:()=>null,storyOptions:()=>null,storyTarget:n=>n,keywordTarget:n=>n,groupColor:()=>'',navigate(){}});
for(const name of ['ui','charts','discovery']){
 const source=fs.readFileSync(path.join(root,name+'.js'),'utf8').replace('return {page,drill};','return {page,drill,inventory,pathsFor,gapsFor};');
 vm.runInContext(source,context);
}
const {inventory,pathsFor,gapsFor}=vm.runInContext('discovery',context);
const byTopic=new Map([['Displays','Hardware'],['Optics','Physics']]);
const item=(id,title,publisher,days,summary='',terms=['Displays','Optics'])=>({
 topics:terms,terms,score:55,story:{title,publisher,summary,published:new Date(now-days*day).toISOString(),
 collected:new Date(now-days*day).toISOString(),url:'https://'+publisher.toLowerCase()+'.example/'+id}
});
const items=[
 item(1,'When will Aurora bring flexible displays to homes?','Alpha',5),
 item(2,'When will Aurora bring flexible displays to homes? - Beta','Beta',4),
 item(3,'Aurora brings flexible displays to homes in 2030','Gamma',3,'Alpha covers this first.'),
 item(4,'The price of light','Delta',8),
 item(5,'The price of light','Delta',17)
];
const scope=(list=items,watch=[])=>inventory(list,byTopic,watch,now);
const dataset=scope();
assert.ok(dataset.pick);
assert.equal(dataset.pick.sources.length,2);
assert.equal(dataset.pick.term,scope().pick.term);
assert.equal(scope(items.slice(0,2)).pick,null);
assert.equal(scope(items,['Optics']).pick,null);
assert.equal(scope(items,['Hardware']).pick,null);
assert.equal(scope([items[0],{...items[2],story:{...items[2].story,seen:true}}]).pick,null);
assert.equal(dataset.bridges.length,1);
assert.equal(dataset.bridges[0].previous,1);
assert.equal(dataset.bridges[0].items.length,3);
assert.ok(dataset.bridges[0].rising);
assert.equal(scope(items.slice(0,2)).bridges[0].rising,false);
const events=pathsFor(items.slice().reverse());
const event=events.byUrl.get(items[0].story.url);
assert.equal(event.nodes.length,3);
assert.equal(event.nodes[0].index,1);
assert.equal(event.nodes[1].kind,'Matching headline');
assert.equal(event.nodes[2].kind,'Names earlier outlet');
assert.equal(event.nodes[2].parent.index,1);
const questions=gapsFor(dataset.month,dataset.topics);
assert.equal(questions[0].asked.length,2);
assert.equal(questions[0].matches[0].story.publisher,'Gamma');
assert.equal(questions[0].depth,1);
assert.ok(questions.some(g=>!g.asked.length&&!g.matches.length));
context.data={byTopic,config:{watchTerms:[]},catalog:[...byTopic.keys()].map(name=>({name})),
 result:{items,trends:[]},byUrl:new Map(items.map(i=>[i.story.url,i]))};
const open=tag=>vm.runInContext("openDiscovery('"+tag+"');discoveryPage()",context);
for(const name of ['daily','bridges','events','questions']){
 const page=open(name);
 assert.ok(page.text.length>100);
 for(const details of all(page).filter(n=>n.tag==='details')){details.open=true;details.ontoggle()}
 assert.ok(page.text.includes('Aurora'));
}
const replay=open('replay'),slider=all(replay).find(e=>e.type==='range');
assert.equal(sent.at(-1).kind,'replay');
slider.value='-1';slider.oninput();slider.onchange();
assert.ok(sent.at(-1).cutoff<now);
const dispatch=payload=>received.forEach(f=>f({data:{...sent.at(-1),type:'preview',...payload}}));
dispatch({token:0,error:'Stale response'});
assert.ok(!replay.text.includes('Stale response'));
dispatch({at:new Date().toISOString(),total:0,count:0,publishers:0});
assert.ok(replay.text.includes('No records'));
const preview=open('exclude');
assert.equal(sent.at(-1).publisher,'Delta');
dispatch({at:new Date().toISOString(),total:5,removed:2,lost:0,changed:0,rows:[],impact:[]});
assert.ok(preview.text.includes('Without Delta'));
console.log('Discovery checks passed for daily choices, convergence, story paths, questions, replay and publisher impact.');


// Structural checks only. The published directory was also tested with the live collector.
const directory=JSON.parse(fs.readFileSync(path.join(root,'feed-directory.json'),'utf8'));
const ranked=fs.readFileSync(path.join(root,'../docs/NEXT-100.md'),'utf8').split(/\r?\n/).filter(t=>/^\| \d+ \|/.test(t));
const guide=fs.readFileSync(path.join(root,'../docs/FEEDS.md'),'utf8');
const opml=fs.readFileSync(path.join(root,'../docs/SignalWatch.opml'),'utf8');
assert.equal(directory.length,208);
assert.equal((opml.match(/xmlUrl=/g)||[]).length,directory.length);
assert.equal(ranked.length,100);
assert.equal(directory.filter(s=>s.core).length,24);
assert.ok(directory.slice(-24).every(s=>s.core));
assert.equal(new Set(directory.map(s=>new URL(s.url).href)).size,directory.length);
assert.equal(new Set(directory.map(s=>s.name)).size,directory.length);
assert.equal(new Set(directory.map(s=>s.group)).size,11);
directory.forEach(({name,url,group,why},i)=>{
 const u=new URL(url);
 assert.ok(u.protocol==='https:'&&!u.username&&!u.password&&!u.hash);
 assert.ok(opml.includes('xmlUrl="'+url.replaceAll('&','&amp;')+'"'));
 assert.ok(guide.includes('['+name+']('+url+')'));
 assert.ok(name.length<=80&&group.length<=50&&why.length>20);
 if(i<100)assert.equal(ranked[i],'| '+(i+1)+' | ['+name+']('+url+') | '+group+' | '+why+' |');
});
console.log('The entire directory has distinct public HTTPS URLs and the first 100 match the ranking.');

