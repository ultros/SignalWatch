'use strict';
let protectionState={encrypted:false,working:false};
function protectionPanel(){
 const {info,working,error,encrypted}=protectionState;
 const request=action=>send('protection',{action});
 const command=(caption,key,action,primary=false)=>{
  const b=btn(caption,key,()=>request(action),primary?'primary slim':'button slim');
  b.disabled=!!working;
  return b;
 };
 const room=bytes=>bytes>=1073741824?(bytes/1073741824).toFixed(1)+' GiB':Math.ceil(bytes/1048576)+' MiB';
 const healthy=info&&info.freeBytes>=info.requiredBytes;
 const daily=info?toggle(info.enabled,()=>request(info.enabled?'disable':'enable'),'Daily recovery copies'):null;
 if(daily)daily.disabled=!!working;
 const node=div('panel padded stack recovery-panel',
  row(icon('shield'),title('Data protection'),fill(),chip(encrypted?'Encrypted':'Plaintext',encrypted?colors[0]:colors[3])),
  muted(encrypted?'The local database is encrypted for this Windows account. Save a password backup before moving computers.':
   'Encrypt the local database for this Windows account. You will save and test a password backup first.'),
  div('wrap',encrypted?null:command('Encrypt database…','shield','encrypt',true),
   command('Password backup…','download','portable')),
  div('setting',div('setting-text',title('Daily recovery copies',3),
   small('Keep seven Windows-protected copies on this device. Test every copy in an isolated database.')),fill(),daily),
  info?div('wrap',chip(info.count+' / 7 copies',colors[1]),
   chip(room(info.freeBytes)+' free',healthy?colors[0]:colors[3]),
   healthy?null:small('Allow '+room(info.requiredBytes)+' free for recovery.')):null,
  info?small(info.last?'Latest restore test · '+stamp(info.last):'No local recovery copies yet.'):null,
  working?small('Saving and testing a recovery copy…'):null,
  error?div('error',error):null,
  div('wrap',command('Back up and test','refresh','run'),info?.count?command('Restore copy…','database','restore'):null,
   command('Refresh','refresh','status')),
  small('Local copies require this Windows profile. Keep a separate password backup off this device.'));
 node.setAttribute('aria-live','polite');
 return node;
}
window.chrome.webview.addEventListener('message',event=>{
 const m=event.data;
 if(m.type!=='protection')return;
 protectionState=m;
 if(typeof data!=='undefined'&&data&&data.encrypted!==m.encrypted){
  data.encrypted=m.encrypted;
  if(state.page==='settings'){render();return}
 }
 const panel=$('.recovery-panel');
 if(panel)panel.replaceWith(protectionPanel());
});
