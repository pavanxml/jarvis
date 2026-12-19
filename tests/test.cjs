const test=require("node:test"),assert=require("node:assert/strict"),fs=require('node:fs'),vm=require('node:vm');
const code=f=>fs.readFileSync('public/'+f,'utf8');
require('../public/commands.js');
const J=global.Jarvis;
const now=new Date(2026,11,14,15,2);
for (const [q,want] of Object.entries({
  'what time is it?':'3:02 PM','What is the time?':'3:02 PM','Time now':'3:02 PM',
  'Hey, Jarvis! What’s the time?':'3:02 PM','Tell me the current time':'3:02 PM',
  'what day is it today':'Monday, December 14, 2026','what is today’s date?':'Monday, December 14, 2026',
  'date':'Monday, December 14, 2026','Hey open YouTube':'YouTube','Hey Jarvis, open Google Maps':'Maps',
  'Hello, open Google':'Google','open WhatsApp':'WhatsApp','whats app':'WhatsApp','You Tube':'YouTube',
  'Launch Spotify please':'Spotify','open calculator':'Calculator','2 + 3 times 4':'14','what is 13 times 21':'273',
  'calculate (7 + 5) / 2':'6','20 percent of 50':'10','123 divided by 0':'That has no finite answer.',
  'stop listening':'stop','show commands':'help','what is the time in Mumbai?':now.toLocaleTimeString('en-US',{timeZone:'Asia/Kolkata',hour:'numeric',minute:'2-digit'})+' in Mumbai',
  'convert ten kilometers to meters':'10000 meters','convert 32 fahrenheit to celsius':'0 celsius',
  'convert 3 hours to minutes':'180 minutes','convert 5 meters to grams':'question',
  'what is twenty five times eight':'200','what is ninety-nine minus seven':'92',
  'open unicorn':'unknown','open all apps':'apps','hey jarvis settings':'settings','hello':'Hello! How can I help?',
  'what is the date?':'Monday, December 14, 2026'
})){
 test(q,()=>{let a=J.parse(q,[],now);assert.equal(a.app?.name|| (a.type==='answer'?a.text:a.type),want)});
}
test('installed apps take precedence over websites',()=>{
 const extra=[{name:'Camera',native:true},{name:'YouTube',native:true}];
 for(const q of ['camera','open Camera','launch You Tube','hey Jarvis open YouTube'])assert.ok(J.parse(q,extra).app.native)
});
test('every built in shortcut opens by name',()=>{for(const app of J.apps)assert.equal(J.parse(app.name).app?.name,app.name)});
for(const [query,expected,person,num] of [
 ['WhatsApp to Alex saying Hi 💙','Hi 💙','Alex',''],['Open WhatsApp and type Hello there!', 'Hello there!','',''],
 ['send a WhatsApp message to Alex saying See you soon','See you soon','Alex',''],
 ['Type hello on WhatsApp','hello','',''],['WhatsApp, type I’m on my way','I’m on my way','',''],
 ['WhatsApp to +1 202 555 0148 saying Hello & bye','Hello & bye','', '+1 202 555 0148'],
 ['WhatsApp to Alex saying open YouTube','open YouTube','Alex','']
])test(query,()=>assert.deepEqual(J.parse(query),{type:'draft',text:expected,contact:person,recipient:num}));
test('no app launches from free text',()=>assert.equal(J.parse('do not open YouTube').type,'question'));
test('URLs preserve text and prevent unsafe schemes',()=>{
  assert.equal(J.whatsapp('Hi & #1','+1 202 555 0148'),'https://wa.me/12025550148?text=Hi%20%26%20%231');
  assert.equal(J.whatsapp('Hey'),'https://wa.me/?text=Hey');
  for(const val of ['not a number','123','0012345678'])assert.equal(J.whatsapp('Hi',val),'');
  for(const val of ['http://unsafe.invalid','javascript:alert(0)','file:///secret','https://a:b@x.org','intent://foo'])assert.equal(J.appURL(val),'');
  assert.ok(J.appURL('https://example.org'));
  assert.equal(new URL(J.parse('search cats & dogs').app.url).searchParams.get('q'),'cats & dogs');
});
function simulated(native=false){
 const events=[],requests=[],timers=new Map(),bridge=native?{waitForHey(n){events.push(['waiting',n])},stopWaiting(){},listen(n){events.push(['listen',n])},cancelListen(){}}:undefined;
 let next=0;
 const env={document:{hidden:false},setTimeout(f){timers.set(++next,f);return next},clearTimeout(i){timers.delete(i)},window:{
   SpeechRecognition:class {
    start(){requests.push(this);this.onstart?.()}
    abort(){this.aborted=true}
    stop(){this.onend?.()}
    say(text,final=true){const row=[{transcript:text}];row.isFinal=final;this.onresult({results:[row],resultIndex:0})}
   }
 }};
 vm.runInNewContext(code('voice.js')+'\n'+code('wake.js'),env);
 const voice=env.voiceController({bridge,language:()=> 'en-IN',sound:()=>false,onListening:()=>{},onText:t=>events.push(t),onError:(msg,code)=>events.push(code),onPartial:()=>{}});
 const wake=env.wakeController({bridge,language:()=> 'en-IN',onReady:()=>{},onWake:s=>events.push('wake:'+s),onFailure:s=>events.push(s)});
 const tick=()=>{for(const [i,f] of Array.from(timers)){timers.delete(i);f()}};
 return {env,requests,events,voice,wake,tick};
}
test('unrelated speech and partial results cannot activate web commands',()=>{
 const {wake,events,requests}=simulated();wake.start();
 const r=requests[0]; r.say('Hey Jarvis open Maps',false);
 for(const s of ['hey','please say Hey Jarvis','jarvis','open Google','hey John','call Jane'])r.say(s);
 assert.equal(events.length,0);r.say('Hey Jarvis, open YouTube');r.say('Hey Jarvis, open maps');
 assert.deepEqual(events,['wake:open YouTube']);assert.equal(wake.active,false);
});
test('wake listener re-arms after silence, stops on hide or permission failure',()=>{
 const {wake,events,requests,tick,env}=simulated();wake.start();
 requests[0].onerror({error:'no-speech'});requests[0].onend();tick();
 assert.equal(requests.length,2);requests[1].say('hey jarvis');assert.deepEqual(events,[]);requests[1].say('Open YouTube');assert.deepEqual(events,['wake:Open YouTube']);
 wake.start();requests[2].onerror({error:'not-allowed'});tick();assert.equal(wake.active,false);
 env.document.hidden=true;wake.start();assert.equal(requests.length,3);
});
test('android bridge only accepts current wake/voice callbacks',()=>{
 const {wake,events,voice,env}=simulated(true);
 wake.start();let id=events.at(-1)[1];wake.stop();env.window.jarvisWake(id,'heard');assert.equal(events.length,1);
 wake.start();id=events.at(-1)[1];env.window.jarvisWake(id,'heard');assert.equal(events.at(-1),'wake:');
 voice.start();id=events.at(-1)[1];env.window.jarvisVoice(id,'','YouTube');assert.equal(events.at(-1),'YouTube');assert.equal(voice.listening,false)
});
for (const error of ['no-speech','network','not-allowed','audio-capture','aborted','service-not-allowed']){
 test('reset after '+error,()=>{
 const {requests,voice,events}=simulated();voice.start();requests[0].onerror({error});requests[0].onend();assert.deepEqual(events,[error]);assert.equal(voice.listening,false);
 voice.start();requests[1].say('what is the time');assert.equal(events.at(-1),'what is the time')
 })}
test('hung recognition times out and discards stale data',()=>{
 const {requests,voice,events,tick}=simulated();voice.start();voice.start();assert.equal(requests.length,1);tick();
 requests[0].say('open google');assert.deepEqual(events,['no-speech']);assert.equal(voice.listening,false)
});
test('unsupported voice is recoverable with no exception',()=>{
 const env={document:{hidden:false},window:{},setTimeout,clearTimeout};vm.runInNewContext(code('voice.js'),env);
 let error;env.voiceController({onListening:()=>{},onError:(msg,reason)=>error=reason}).start();assert.equal(error,'unsupported')
});
test('all client scripts and offline assets exist',()=>{
 const manifest=JSON.parse(code('manifest.webmanifest'));
 for(const f of manifest.icons)assert.ok(code(f.src).length>100);
 const context={self:{addEventListener(){}},URL};vm.runInNewContext(code('sw.js')+'\nthis.cached=files;',context);
 assert.ok(!context.cached.some(path=>path.endsWith('.apk')));
 for(const src of context.cached.filter(s=>s!=='./'))assert.ok(fs.statSync('public/'+src).size>0,src);
 for(const [,src] of code('index.html').matchAll(/script defer src="([^"]+)"/g)){assert.ok(context.cached.includes(src));new vm.Script(code(src))}
});
test('Google can crawl the canonical homepage and the site has no unreviewed APK links',()=>{
 const root='https://jarvis-pavanxml.netlify.app/';
 assert.ok(code('index.html').includes('rel="canonical" href="'+root+'"'));
 assert.ok(code('robots.txt').includes('Sitemap: '+root+'sitemap.xml'));
 assert.ok(code('sitemap.xml').includes('<loc>'+root+'</loc>'));
 assert.ok(code('index.html').includes('name="google-site-verification"'));
 for(const file of ['_headers','index.html','app.js'])assert.doesNotMatch(code(file),/\.apk\b/i);
});
