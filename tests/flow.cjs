const test=require('node:test'), assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
function rig({native=false,lite=false,handsFree=false,enabled=false,blocked=false,userAgent='',standalone=false,companion,clipboard}={}){
  let order=0;const tabs=[];
  const timers=new Map(), actions=[], fields={}, dynamic=[], storage=new Map(), events={}, recognizers=[];
  if(enabled)storage.set('jarvis.wake','true');
  const el=(tag='')=>{
    const item={tag,children:[],textContent:'',value:'',hidden:false,attributes:{},open:false,
      setAttribute(k,v){this.attributes[k]=v},replaceChildren(...args){this.children=args},append(...args){this.children.push(...args)},
      prepend(...args){this.children.unshift(...args)},get childElementCount(){return this.children.length},
      focus(){doc.activeElement=this;this.onfocus?.()},blur(){doc.activeElement=null;this.onblur?.()},add(){},
      showModal(){this.open=true},close(){this.open=false}};
    dynamic.push(item);return item;
  };
  const doc={body:{dataset:{}},hidden:false,getElementById:id=>fields[id]??=el(),
    addEventListener:(s,f)=>events[s]=f,querySelectorAll:()=>[],createElement:el,createElementNS:(_,s)=>el(s)
  };
  doc.getElementById('lang').lastChild=el();doc.getElementById('status').lastElementChild=el();
  const env={document:doc,URL,Option:class{},location:{protocol:'file:'},navigator:{userAgent},matchMedia:()=>({matches:standalone,addEventListener(){}}),
    localStorage:{getItem:k=>storage.get(k),setItem:(k,v)=>storage.set(k,v)},window:{addEventListener:(s,f)=>events[s]=f,
      location:{assign(){assert.fail('Must keep the assistant tab open')}},
      open(start,target){
        if(blocked)return null;
        const tab={start,target,opener:env.window,location:{replace(url){assert.equal(tab.opener,null);actions.push(url)}}};
        tabs.push(tab);return tab;
      },
      SpeechRecognition:class{
        start(){recognizers.push(this);this.onstart?.()}
        abort(){this.aborted=true}
        stop(){this.onend?.()}
        say(s){this.onresult({resultIndex:0,results:[[{transcript:s}]]})}
      }},
    setInterval:()=>1,clearInterval:()=>{},setTimeout:(f,delay=0)=>{timers.set(++order,{f,delay});return order},clearTimeout:id=>timers.delete(id)};
  if(companion){
    env.location.protocol='chrome-extension:';
    env.window.chrome={runtime:{id:'test',sendMessage:companion}};
  }
  if(clipboard)env.navigator.clipboard=clipboard;
  if(native)env.window.JarvisAndroid={
    copy:text=>actions.push(['copy',text]),
    isLite:()=>lite,supportsWake:()=>handsFree,waitForHey:id=>actions.push(['wake',id]),listen:id=>actions.push(['command',id]),cancelListen(){},stopWaiting(){},
    launchers:()=>JSON.stringify([{name:'Camera',id:'camera-id'},{name:'WhatsApp',id:'whatsapp-id'}]),
    launch:id=>actions.push(id),visit:url=>actions.push(url),silence(){}
  };
  env.globalThis=env.window;
  vm.createContext(env);
  for(const file of ['commands','icons','voice','wake','app'])vm.runInContext(fs.readFileSync('public/'+file+'.js','utf8'),env);
  const tick=(ms=Infinity)=>{for(const [i,{f,delay}] of Array.from(timers))if(delay<=ms&&timers.delete(i))f()};
  function visibility(hidden){doc.hidden=hidden;events.visibilitychange()}
  function speak(s){fields.orb.onclick();recognizers.at(-1).say(s)}
  const named=name=>dynamic.filter(n=>n.textContent===name).at(-1);
  return {actions,tabs,fields,tick,visibility,speak,events,named,dynamic,recognizers,storage,win:env.window};
}
test('Web leaves dictation local and copies only after review',async()=>{
  let copied;
  const r=rig({clipboard:{writeText:async text=>{copied=text}}});
  r.speak('Hey Jarvis, type Could you explain C++ & SQL?');
  r.tick(2200);
  assert.equal(copied,undefined);
  assert.equal(r.fields.heading.textContent,'Dictated text');
  await r.named('Copy text').onclick();
  assert.equal(copied,'Could you explain C++ & SQL?');
  assert.deepEqual(r.actions,[]);
  assert(!Array.from(r.storage.values()).join('').includes('SQL'));
});
test('Blocked clipboard keeps an editable draft',async()=>{
  const r=rig({clipboard:{writeText:async()=>{throw Error('blocked')}}});
  r.speak('type Happy Birthday!');r.tick(2200);
  const box=r.dynamic.find(e=>e.tag==='textarea');box.select=()=>{};
  await r.named('Copy text').onclick();
  assert.equal(box.value,'Happy Birthday!');
  assert.deepEqual(r.actions,[]);
});
test('A prompt may follow separately and is never run as another command',async()=>{
  const sent=[],r=rig({companion:async cmd=>{sent.push(cmd);return {ok:true,message:'Draft ready.'}}});
  r.speak('Type');r.tick(6100);
  assert.equal(r.fields.title.textContent,'What should I type?');
  r.recognizers.at(-1).say('Open YouTube');
  r.tick(2200);
  await new Promise(setImmediate);
  assert.equal(sent.length,1);assert.equal(sent[0].action,'type');assert.equal(sent[0].text,'Open YouTube');
  assert.deepEqual(r.actions,[]);
  r.speak('Type');r.tick(6100);r.recognizers.at(-1).say('Cancel');assert.equal(sent.length,1);
});
test('JARVIS speaks and repeats its own answer without contacting any tab',async()=>{
  const sent=[],r=rig({enabled:true,companion:async cmd=>{sent.push(cmd)}});
  r.tick();r.recognizers.at(-1).say('Hey Jarvis calculate twenty five times eight');
  assert.equal(r.fields.title.textContent,'200');
  r.tick();r.recognizers.at(-1).say('Hey Jarvis read the latest reply');
  assert.equal(r.fields.title.textContent,'200');assert.deepEqual(sent,[]);assert.deepEqual(r.actions,[]);
  r.tick();const last=r.recognizers.at(-1);last.say('Hey Jarvis open');last.say('stop');r.tick();
  assert.equal(sent.length,0);assert.equal(r.storage.get('jarvis.wake'),'false');
});
test('Unknown questions stay on JARVIS until an explicit search',async()=>{
  const r=rig();r.speak('Tell me why clouds are white');await new Promise(setImmediate);
  assert.deepEqual(r.actions,[]);assert.ok(r.named('Search Google'));
  assert.equal(r.fields.actions.children.length,1);
});
test('A slow site name and a follow-up search open one tab with the entire query',()=>{
  const messages=[];
  const r=rig({enabled:true,companion:async cmd=>{messages.push(cmd);return {ok:true,message:'Opened.'}}});
  r.tick();const mic=r.recognizers.at(-1);
  mic.say('Hey Jarvis open');r.tick(3500);
  mic.say('You');r.tick(1500);
  mic.say('Tube');r.tick(1200);assert.equal(messages.length,0);
  mic.say('and search for');r.tick(3000);
  mic.say('jazz');r.tick(1700);mic.say('and blues');r.tick(2200);
  assert.equal(messages.length,1);
  assert.equal(messages[0].action,'openSite');
  assert.equal(messages[0].text,'https://www.youtube.com/results?search_query=jazz%20and%20blues');
});
test('Commands after a named field dictation prefix stay literal',()=>{
  const sent=[],r=rig({enabled:true,companion:async cmd=>{sent.push(cmd);return {ok:true}}});
  r.tick();const mic=r.recognizers.at(-1);
  mic.say('Hey Jarvis focus Message and type');mic.say('Hey Jarvis open Maps');r.tick(2200);
  assert.equal(sent[0].action,'type');assert.equal(sent[0].field,'Message');
  assert.equal(sent[0].text,'Hey Jarvis open Maps');assert.equal(sent.length,1);
});
for(const enabled of [false,true]){
  const mode=enabled?'wake word':'orb';
  const setup=()=>{
    const sent=[],r=rig({enabled,companion:async cmd=>{sent.push(cmd);return {ok:true,message:'Done'}}});
    if(enabled)r.tick();else r.fields.orb.onclick();
    const rec=r.recognizers.at(-1);
    const first=text=>rec.say((enabled?'Hey Jarvis, ':'')+text);
    return {r,rec,sent,first};
  };
  test(mode+' joins a slow field command across a speech restart',()=>{
    const {r,rec,sent,first}=setup();
    first('Focus.');r.tick(4500);
    assert.equal(r.fields.title.textContent,'Focus');assert.equal(sent.length,0);
    rec.onend();r.tick(100);
    const next=r.recognizers.at(-1);
    assert.notEqual(rec,next);
    next.say('Search');r.tick(1200);next.onspeechstart();r.tick(3000);
    assert.equal(sent.length,0);
    next.say('and type');r.tick(4500);assert.equal(sent.length,0);
    next.say('Train times');r.tick(2200);
    assert.equal(sent.length,1);assert.equal(sent[0].text,'Train times');
    assert.equal(sent[0].field,'Search');assert.equal(sent[0].action,'type');assert.deepEqual(r.actions,[]);
  });
  test(mode+' focuses a field once after a pause without dictation',()=>{
    const {r,rec,sent,first}=setup();
    first('focus');rec.say('Search');r.tick(1100);assert.equal(sent.length,0);
    r.tick(2700);rec.say('and type stale text');
    assert.equal(sent.length,1);assert.equal(sent[0].action,'select');assert.equal(sent[0].text,'Search');
  });
  test(mode+' handles multiple finals in one event and ignores earlier rows',()=>{
    const {r,rec,sent}=setup();
    rec.onresult({resultIndex:1,results:['Open Maps',enabled?'Hey Jarvis focus':'Focus','Search','and type Hello'].map(transcript=>[{transcript}])});
    r.tick(2200);
    assert.equal(sent.length,1);assert.equal(sent[0].text,'Hello');
  });
  test(mode+' keeps the rest of the prompt when Chrome finalizes the sentence in pieces',()=>{
    const {r,rec,sent,first}=setup();
    first('Type Reply with exactly');
    r.tick(1800);assert.equal(sent.length,0);
    rec.onspeechstart();r.tick(2300);assert.equal(sent.length,0);
    rec.say('Jarvis is ready.');
    r.tick(1800);assert.equal(sent.length,0);
    r.tick(2200);assert.equal(sent.length,1);
    assert.equal(sent[0].text,'Reply with exactly Jarvis is ready.');
    rec.say('and unrelated text');r.tick(2300);assert.equal(sent.length,1);
  });
  test(mode+' preserves punctuation across results and aborts a pending draft on cancel',()=>{
    const {r,rec,sent,first}=setup();
    first('Type');
    rec.say('First sentence.');rec.say('Second sentence!');
    r.tick(2200);assert.equal(sent[0].text,'First sentence. Second sentence!');
    const other=setup();
    other.first('Type unfinished');
    other.rec.say('Hey Jarvis cancel');other.r.tick(2200);
    assert.equal(other.sent.length,0);
  });
  test(mode+' never inserts a partial draft on tab hide or an unfinalized continuation',()=>{
    for(const hide of [false,true]){
      const {r,rec,sent,first}=setup();
      first('Type two');
      if(hide)r.visibility(true);
      else rec.onresult({resultIndex:0,results:[Object.assign([{transcript:'words'}],{isFinal:false})]});
      r.tick(2300);assert.equal(sent.length,0);
    }
  });
  test(mode+' keeps the microphone open for incomplete interim words and expires an unfinished request',()=>{
    const {r,rec,sent,first}=setup();
    let stops=0;rec.stop=()=>{stops++};
    for(const word of ['Open','Open You','Focus','Focus Search','Focus Search and type']){
      const row=Object.assign([{transcript:(enabled?'Hey Jarvis ':'')+word}],{isFinal:false});
      rec.onresult({resultIndex:0,results:[row]});r.tick(2000);
    }
    assert.equal(stops,0);first('open');r.tick(8000);rec.say('Google');r.tick();
    assert.equal(sent.length,0);assert.deepEqual(r.actions,[]);
  });
  test(mode+' understands split readback and asks before reading a misheard command',()=>{
    const {r,rec,sent,first}=setup();
    first('And read the latest');rec.say('application.');
    assert.equal(sent.length,0);assert.equal(r.fields.title.textContent,'Read the latest reply?');
    assert.equal(r.named('Search Google'),undefined);
    r.named('Read reply').onclick();
    assert.equal(sent.length,0);assert.equal(r.fields.title.textContent,'No JARVIS answer yet.');
    const second=setup();
    second.first('And read the latest');second.rec.say('reply.');
    assert.equal(second.sent.length,0);assert.equal(second.r.fields.title.textContent,'No JARVIS answer yet.');
  });
}
test('a delayed prompt stays literal through several final speech results',()=>{
  const sent=[],r=rig({companion:async cmd=>{sent.push(cmd);return {ok:true,message:'Done'}}});
  r.speak('Type');r.tick(6100);
  assert.equal(r.recognizers.length,2);
  const followup=r.recognizers.at(-1);
  followup.say('Hey Jarvis');followup.say('open YouTube');
  r.tick(2200);
  assert.equal(sent.length,1);assert.equal(sent[0].text,'Hey Jarvis open YouTube');
  assert.deepEqual(r.actions,[]);
});
test('Android foreground dictation is reviewed locally',()=>{
  const r=rig({native:true,lite:true});
  r.fields.orb.onclick();
  const id=r.actions.at(-1)[1];
  r.win.jarvisVoice(id,'','Type Help me with Java');
  assert.equal(r.fields.heading.textContent,'Dictated text');
  assert.equal(r.dynamic.find(e=>e.tag==='textarea').value,'Help me with Java');
});
test('Android offers a web installation without a sideload',async()=>{
 const r=rig({userAgent:'Android Chrome'});let prompts=0;
 r.events.beforeinstallprompt({preventDefault(){},async prompt(){prompts++}});
 r.fields.install.onclick();
 assert.equal(r.fields.panel.children[0].children[0].textContent,'Web app');
 assert.ok(!r.dynamic.some(node=>node.download));
 assert.equal(prompts,0);
 await r.named('Install web app').onclick();assert.equal(prompts,1);
 r.events.appinstalled();assert.ok(r.fields.install.hidden);assert.equal(r.fields.modal.open,false);
});
test('Installed browser app never suggests a blocked installer',()=>{
 const r=rig({standalone:true});assert.ok(r.fields.install.hidden);
 r.fields.settings.onclick();r.named('Installation options').onclick();
 assert.ok(!r.named('Download Android APK'));assert.equal(r.named('Install web app'),undefined);
 assert.ok(rig({native:true}).fields.install.hidden);
});
test('Desktop and iOS give web installation first with browser-specific guidance',async()=>{
 for(const userAgent of ['Chrome','iPhone']){
   const r=rig({userAgent});r.fields.install.onclick();
   const web=r.fields.panel.children[0];
   assert.equal(web.children[0].textContent,'Web app');
   const help=web.children.at(-1);assert.ok(help.hidden);
   await r.named('Install web app').onclick();assert.equal(help.hidden,false);
   assert.match(help.textContent,userAgent==='iPhone'?/Safari/:/Chrome/);
 }
});
test('Voice notes stay local, and phone commands point to Android without launching a search',()=>{
 const r=rig();r.speak('Remember that my car is upstairs');r.speak('Read my last note');
 assert.equal(r.fields.title.textContent,'my car is upstairs');r.speak('Answer call');
 assert.equal(r.fields.title.textContent,'Phone controls unavailable');assert.deepEqual(r.actions,[]);
});
test('Web shopping list and briefing track additions and removals',()=>{
 const r=rig();r.speak('Add milk to my shopping list');r.speak('Add milk to my shopping list');
 r.speak('Read my shopping list');assert.equal(r.fields.title.textContent,'milk');
 r.speak('Good morning');assert.match(r.fields.title.textContent,/1 item on your shopping list/);
 r.speak('Remove milk from my shopping list');r.speak('Read my shopping list');
 assert.equal(r.fields.title.textContent,'Your shopping list is empty.');
});
test('default off, one consent, silence, wake, time, rearm, hide, resume, switch off',()=>{
 const r=rig();r.tick();assert.equal(r.recognizers.length,0);
 r.fields.wakeToggle.onclick();assert.ok(r.fields.modal.open);r.named('Enable Hey Jarvis').onclick();r.tick();
 const one=r.recognizers.at(-1);assert.ok(one.continuous);
 one.say('Open Google');assert.deepEqual(r.actions,[]);
 one.say('Hey Jarvis');const two=r.recognizers.at(-1);assert.equal(two,one);assert.equal(r.fields.title.textContent,'Listening…');
 two.say('What time is it?');assert.match(r.fields.title.textContent,/\d+:\d+/);
 r.tick();const three=r.recognizers.at(-1);assert.ok(three.continuous);
 r.visibility(true);assert.ok(three.aborted);r.visibility(false);r.tick();const four=r.recognizers.at(-1);assert.notEqual(four,three);
 four.say('Hey Jarvis, stop');r.tick();assert.equal(r.storage.get('jarvis.wake'),'false');assert.ok(four.aborted);
});
test('Android: one wake per command and installed app foreground handoff',()=>{
 let r=rig({native:true,enabled:true});r.tick();const [event,id]=r.actions.at(-1);assert.equal(event,'wake');
 r.win.jarvisWake(id,'ready');r.win.jarvisWake(id,'heard');r.tick();
 const [what,seq]=r.actions.at(-1);assert.equal(what,'command');r.win.jarvisVoice(seq,'','camera');
 assert.equal(r.actions.at(-1),'camera-id');r.visibility(true);r.tick();assert.equal(r.actions.at(-1),'camera-id');
 r.visibility(false);r.tick();assert.equal(r.actions.at(-1)[0],'wake');
});
test('Draft only opens external link on explicit click, not on wake or dictation',()=>{
 const r=rig({enabled:true});r.tick();r.recognizers.at(-1).say('Hey Jarvis WhatsApp to John saying See you!');
 assert.equal(r.fields.heading.textContent,'WhatsApp draft');assert.deepEqual(r.actions,[]);
 const draft=r.dynamic.find(n=>n.tag==='textarea');assert.equal(draft.value,'See you!');
 r.named('Dictate message').onclick();r.recognizers.at(-1).say('Open Google');assert.equal(draft.value,'See you! Open Google');assert.equal(r.actions.length,0);
 r.named('Continue to WhatsApp').onclick();assert.equal(r.actions[0],'https://wa.me/?text=See%20you!%20Open%20Google');
 r.fields.close.onclick();r.tick();assert.ok(r.recognizers.at(-1).continuous);
});
test('Browser denied permission and navigation errors both show recovery controls',()=>{
 const r=rig({blocked:true,enabled:true});r.tick();r.recognizers.at(-1).onerror({error:'not-allowed'});
 assert.match(r.fields.detail.textContent,/Allow microphone/);
 r.speak('Hey open YouTube');assert.equal(r.fields.actions.hidden,true);
 assert.equal(r.fields.title.textContent,'New tab blocked');
 assert.match(r.fields.detail.textContent,/Allow pop-ups/);
});
test('Wake opens an isolated new tab without links or a Done step',()=>{
 const r=rig({enabled:true});r.tick();r.recognizers.at(-1).say('Hey Jarvis, open YouTube');
 assert.equal(r.actions[0],'https://www.youtube.com/');assert.equal(r.fields.actions.hidden,true);
 assert.equal(r.named('Done'),undefined);
 assert.equal(r.tabs.length,1);assert.equal(r.tabs[0].target,'_blank');assert.equal(r.tabs[0].opener,null);
 const w=rig();w.speak('WhatsApp');assert.equal(w.actions[0],'https://web.whatsapp.com/');assert.equal(w.fields.modal.open,false);
});
test('spaced Open You Tube after standalone wake immediately navigates with no buttons',()=>{
 const r=rig({enabled:true});r.tick();r.recognizers.at(-1).say('Hey Jarvis');
 r.recognizers.at(-1).say('Open You Tube.');
 assert.deepEqual(r.actions,['https://www.youtube.com/']);assert.equal(r.fields.actions.children.length,0);
 r.tick();assert.equal(r.named('Done'),undefined);assert.equal(r.named('Open YouTube'),undefined);
});
test('a temporary network error re-arms speech without losing consent',()=>{
 const r=rig({enabled:true});r.tick();const a=r.recognizers.at(-1);
 a.onerror({error:'network'});a.onend();r.tick();
 assert.notEqual(a,r.recognizers.at(-1));assert.equal(r.storage.get('jarvis.wake'),'true');
 r.recognizers.at(-1).say('Hey Jarvis, open YouTube');assert.deepEqual(r.actions,['https://www.youtube.com/']);
});
test('Voice timer starts, shows countdown and can be cancelled',()=>{
 const r=rig();r.speak('set a timer for five minutes');assert.equal(r.fields.timer.hidden,false);
 r.speak('cancel timer');assert.equal(r.fields.timer.hidden,true);
});
test('native keyboard instructions and help are reachable',()=>{
 const r=rig({native:true});r.fields.settings.onclick();r.named('Voice keyboard').onclick();
 assert.equal(r.fields.heading.textContent,'Voice keyboard');
 r.fields.close.onclick();r.fields.guide.onclick();assert.equal(r.fields.heading.textContent,'Command guide');
});
test('visible window blur and focus leave the active microphone alone',()=>{
 const r=rig({enabled:true});r.tick();const rec=r.recognizers[0];
 r.events.blur?.();r.events.focus?.();r.tick();
 assert.equal(r.recognizers.length,1);assert.ok(!rec.aborted);
 assert.match(r.fields.status.lastElementChild.textContent,/Waiting for/);
 rec.say('Hey Jarvis open you tube');assert.deepEqual(r.actions,['https://www.youtube.com/']);
});
test('two new finals in the same event launch once, skipping earlier results and stale callbacks',()=>{
 const r=rig({enabled:true});r.tick();const rec=r.recognizers[0];
 const rows=['Hey Jarvis, open Google','Hey, Jarvis.',' Open You Tube!'].map(transcript=>[{transcript}]);
 rec.onresult({resultIndex:1,results:rows});rec.say('open maps');rec.onend();r.tick();
 assert.deepEqual(r.actions,['https://www.youtube.com/']);
});
for(const parts of [
 ['Hey Jarvis','open YouTube'],['Hey','Jarvis open YouTube'],['Hey Jarvis open','YouTube'],
 ['Hey Jarvis','open','You','Tube'],['Hey Jarvis open you','tube'],['Hey Jarvis! Open YouTube.com.'],
 ['Hey Jarvis, find You Tube'],['Hey Jarvis, search for YouTube app']
])test('voice launch '+parts.join(' / '),()=>{
 const r=rig({enabled:true});r.tick();const rec=r.recognizers[0];
 for(const part of parts)rec.say(part);
 assert.deepEqual(r.actions,['https://www.youtube.com/']);
 assert.equal(r.fields.actions.children.length,0);
});
test('a recognizer ending after the wake word resumes without a second wake word',()=>{
 const r=rig({enabled:true});r.tick();const rec=r.recognizers[0];
 rec.say('hey jarvis');rec.onend();r.tick(150);assert.equal(r.recognizers.length,2);
 rec.say('open maps');r.recognizers[1].say('open youtube');
 assert.deepEqual(r.actions,['https://www.youtube.com/']);
});
test('expired, hidden and disabled commands cannot open apps',()=>{
 const r=rig({enabled:true});r.tick();const rec=r.recognizers[0];
 rec.say('Hey Jarvis');r.tick(8000);rec.say('Open YouTube');
 assert.match(r.fields.status.lastElementChild.textContent,/Waiting for/);
 rec.say('Hey Jarvis');r.visibility(true);rec.say('Open YouTube');r.visibility(false);r.tick();
 const next=r.recognizers.at(-1);next.say('Open YouTube');next.say('Hey Jarvis');
 r.fields.wakeToggle.onclick();next.say('Open YouTube');r.tick();
 assert.deepEqual(r.actions,[]);assert.equal(r.storage.get('jarvis.wake'),'false');
});
test('voice search from All apps and the guide needs no keyboard',()=>{
 for(const source of ['apps','guide']){
  const r=rig({enabled:true});r.tick();r.fields[source].onclick();r.tick();
  assert.equal(r.fields.modal.open,true);
  assert.ok(!r.dynamic.some(n=>n.tag==='input'));
  r.recognizers.at(-1).say('Hey Jarvis open YouTube');
  assert.deepEqual(r.actions,['https://www.youtube.com/']);assert.equal(r.fields.modal.open,false);
 }
 const html=fs.readFileSync('public/index.html','utf8');
 assert.doesNotMatch(html,/<input|Type a command|typed commands/);
});
test('a spoken video search opens results directly and preserves the query',()=>{
 const r=rig({enabled:true});r.tick();r.recognizers[0].say('Hey Jarvis search You Tube for jazz & blues');
 assert.deepEqual(r.actions,['https://www.youtube.com/results?search_query=jazz%20%26%20blues']);
});
test('popup block leaves JARVIS open, explains the permission and resumes hands-free',()=>{
 const r=rig({enabled:true,blocked:true});r.tick();r.recognizers[0].say('hey jarvis open YouTube');r.tick();
 assert.equal(r.fields.title.textContent,'New tab blocked');assert.match(r.fields.detail.textContent,/Allow pop-ups/);
 assert.deepEqual(r.actions,[]);assert.equal(r.tabs.length,0);assert.equal(r.recognizers.length,2);
 r.recognizers[1].say('hey jarvis stop');assert.equal(r.storage.get('jarvis.wake'),'false');
});
test('a stable interim can request finalization but only a final command launches',()=>{
 const r=rig({enabled:true});r.tick();const rec=r.recognizers[0];let stops=0;
 rec.stop=()=>{stops++};
 const partial=text=>{const row=[{transcript:text}];row.isFinal=false;rec.onresult({resultIndex:0,results:[row]})};
 partial('hey jarvis open');r.tick(2000);assert.equal(stops,0);
 partial('hey jarvis open YouTube');r.tick(2000);assert.equal(stops,1);
 assert.deepEqual(r.actions,[]);rec.say('hey jarvis open YouTube music');
 assert.deepEqual(r.actions,['https://music.youtube.com/']);
});
test('a new tab hiding JARVIS stops recognition until the user returns',()=>{
 const r=rig({enabled:true});r.tick();r.recognizers[0].say('hey jarvis open YouTube');
 r.visibility(true);r.tick();assert.equal(r.recognizers.length,1);
 r.visibility(false);r.tick();assert.equal(r.recognizers.length,2);
 r.recognizers[1].say('hey jarvis open google');assert.equal(r.tabs.length,2);
});
test('background voice requires opt-in, stays active across tabs and stops by voice',()=>{
 const r=rig({enabled:true});r.tick();r.fields.across.onclick();
 assert.equal(r.fields.heading.textContent,'Listen across tabs');
 r.named('Enable across tabs').onclick();r.tick();
 const mic=r.recognizers.at(-1);r.visibility(true);
 assert.ok(!mic.aborted);mic.say('Hey Jarvis open YouTube');
 assert.deepEqual(r.actions,['https://www.youtube.com/']);assert.equal(r.tabs[0].target,'_blank');
 r.tick();const again=r.recognizers.at(-1);assert.notEqual(again,mic);
 again.say('hey jarvis');again.say('stop');r.tick();
 assert.equal(r.storage.get('jarvis.wake'),'false');assert.equal(r.storage.get('jarvis.acrossTabs'),'false');
 assert.ok(again.aborted);
});
test('background opt-out and leaving the page both prevent stale audio commands',()=>{
 for(const action of ['disable','leave']){
  const r=rig();r.fields.wakeToggle.onclick();r.named('Listen across tabs').onclick();
  r.named('Enable across tabs').onclick();const mic=r.recognizers.at(-1);
  if(action==='disable')r.fields.across.onclick();
  r.visibility(true);if(action==='leave')r.events.pagehide();
  r.tick();assert.ok(mic.aborted);mic.say('Hey Jarvis open YouTube');
  assert.deepEqual(r.actions,[]);assert.equal(r.recognizers.at(-1),mic);
 }
});
test('Android one-breath app command needs no second microphone session',()=>{
 const r=rig({native:true,enabled:true});r.tick();const id=r.actions[0][1];
 r.win.jarvisWake(id,'heard','open you tube');
 assert.deepEqual(r.actions,[['wake',id],'https://www.youtube.com/']);
});
test('Android routes calls to native review, keeps contact details out of URLs and pauses while talking',()=>{
 const r=rig({native:true,enabled:true});const api=r.win.JarvisAndroid;
 const received=[];
 api.phoneCommand=s=>{received.push(s);return true};
 r.tick();let id=r.actions.at(-1)[1];r.win.jarvisWake(id,'heard','call alex');
 assert.deepEqual(received,['call alex']);assert.equal(r.actions.length,1);
 r.win.jarvisPause();r.tick();assert.equal(r.actions.length,1);
 r.win.jarvisResume();r.tick();assert.equal(r.actions.length,2);
 id=r.actions.at(-1)[1];r.win.jarvisWake(id,'heard','answer call');
 r.win.jarvisInCall(true);r.tick();r.tick();assert.equal(r.actions.length,2);
 assert.equal(r.fields.title.textContent,'Call in progress');
 assert.equal(r.fields.orb.disabled,true);
 r.win.jarvisInCall(false);r.tick();assert.equal(r.fields.orb.disabled,false);
 assert.equal(r.actions.length,3);assert.deepEqual(received,['call alex','answer call']);
});
test('Android preferences expose voice answering only after setup and show the phone permission choice',()=>{
 const r=rig({native:true});let requested=false;
 r.win.JarvisAndroid.answering=()=>false;r.win.JarvisAndroid.setAnswer=value=>{requested=value};
 r.fields.settings.onclick();r.named('Voice answering · Off').onclick();
 assert.equal(requested,false);r.named('Allow voice answering').onclick();assert.equal(requested,true);
 r.win.jarvisAnswerChanged(false);assert.equal(r.fields.title.textContent,'Voice answering off');
});
test('Phone and media commands remain on the Android bridge, other requests still launch installed apps',()=>{
 const r=rig({native:true,enabled:true});const calls=[];
 r.win.JarvisAndroid.phoneCommand=()=>false;r.win.JarvisAndroid.deviceCommand=s=>{calls.push(s);return s==='volume down'};
 r.tick();r.win.jarvisWake(r.actions[0][1],'heard','volume down');
 r.win.jarvisPhoneStatus('Media volume 40%.');assert.equal(r.fields.title.textContent,'Media volume 40%.');
 r.tick();r.win.jarvisWake(r.actions.at(-1)[1],'heard','open Camera');
 assert.equal(r.actions.at(-1),'camera-id');assert.deepEqual(calls,['volume down','open Camera']);
});
test('Android setup asks before going to Accessibility or enabling lookups',()=>{
 const r=rig({native:true});
 let enabled=false,online=false;
 Object.assign(r.win.JarvisAndroid,{
   configureGemini(){r.actions.push('gemini dialog')},geminiEnabled:()=>false,
   openReelSettings(){r.actions.push('Android settings')},reelControlsEnabled:()=>enabled,
   onlineAnswers:()=>online,allowLookups:v=>online=v,backgroundEnabled:()=>false
 });
 r.fields.settings.onclick();
 r.named('Reel controls · Off').onclick();
 assert.equal(r.fields.heading.textContent,'Reel controls');
 assert.deepEqual(r.actions,[]);
 r.named('Open Accessibility settings').onclick();
 assert.deepEqual(r.actions,['Android settings']);
 enabled=true;r.win.jarvisResume();assert.ok(r.named('Manage reel controls'));
 r.named('Back to settings').onclick();
 r.named('Online answers · Off').onclick();
 assert.equal(online,false);r.named('Enable lookups').onclick();
 assert.equal(online,true);r.named('Online answers · On').onclick();
 r.named('Turn off lookups').onclick();assert.equal(online,false);
 r.named('Gemini · Connect').onclick();assert.equal(r.actions.at(-1),'gemini dialog');
 r.named('Command guide').onclick();
 for(const example of ['Change the song','Move that reel','Tell me a bedtime story','Ask Gemini why the sky is blue','Show my Amazon orders'])assert.ok(r.named(example));
});
test('Android sends one wake command exactly once and ignores late output when paused',()=>{
 const r=rig({native:true,enabled:true});r.tick();
 const id=r.actions.at(-1)[1];
 r.win.JarvisAndroid.deviceCommand=s=>{r.actions.push(s);return true};
 r.win.jarvisWake(id,'heard','change the song');
 r.win.jarvisWake(id,'heard','change the song');
 assert.equal(r.actions.filter(e=>e==='change the song').length,1);
 r.visibility(true);
 r.win.jarvisPhoneStatus('stale reply');
 assert.notEqual(r.fields.title.textContent,'stale reply');
});
test('Android dashboard shows local status and leaves personal items private',()=>{
 const r=rig({native:true,enabled:true});r.tick();
 Object.assign(r.win.JarvisAndroid,{dashboard:()=>JSON.stringify({count:2,connected:false,battery:'Battery at 80%.'}),backgroundEnabled:()=>true,geminiEnabled:()=>false});
 const id=r.actions.at(-1)[1];r.win.jarvisWake(id,'heard','show my dashboard');
 assert.equal(r.fields.heading.textContent,'Today');assert.ok(r.named('2 items'));assert.ok(r.named('Battery at 80%.'));
 r.fields.close.onclick();assert.equal(r.fields.modal.open,false);
});
test('personal Android build uses Gemini on launch and never asks to type a key',()=>{
 const r=rig({native:true});let active=true;
 Object.assign(r.win.JarvisAndroid,{
   configureGemini(){active=!active;r.win.jarvisGeminiChanged()},
   personalGemini:()=>true,geminiEnabled:()=>active,onlineAnswers:()=>false,
   reelControlsEnabled:()=>false,backgroundEnabled:()=>false
 });
 r.fields.settings.onclick();
 assert.equal(r.named('Gemini · Connect'),undefined);
 r.named('Gemini · On').onclick();
 assert.equal(active,false);
 r.named('Gemini · Off').onclick();
 assert.equal(active,true);
 assert.ok(r.named('Gemini · On'));
 assert.equal(r.dynamic.some(n=>n.type==='password'),false);
});

test('Lite opens apps by tap-to-speak and never arms the wake service',()=>{
 const r=rig({native:true,lite:true,enabled:true});r.tick();
 assert.equal(r.fields.wakeToggle.children.at(-1),'Speak now');
 r.fields.wakeToggle.onclick();const [mode,id]=r.actions.at(-1);assert.equal(mode,'command');
 r.win.jarvisVoice(id,'','open camera');r.tick();assert.ok(r.actions.includes('camera-id'));
 r.fields.settings.onclick();
 for(const label of ['Enable Hey Jarvis','Voice keyboard','Background listening'])assert.equal(r.named(label),undefined);
 r.fields.close.onclick();r.tick();assert.ok(!r.actions.some(a=>a[0]==='wake'));
});
test('Lite voice build waits for consent, then opens an app from the wake phrase',()=>{
 const r=rig({native:true,lite:true,handsFree:true});r.tick();
 assert.equal(r.fields.status.lastElementChild.textContent,'Ready');assert.deepEqual(r.actions,[]);
 r.fields.wakeToggle.onclick();assert.deepEqual(r.actions,[]);r.named('While JARVIS is open').onclick();r.tick();
 const [kind,id]=r.actions.at(-1);assert.equal(kind,'wake');
 r.win.jarvisWake(id,'ready');r.win.jarvisWake(id,'heard','open Camera');r.tick();
 assert.ok(r.actions.includes('camera-id'));
});
test('Lite voice errors distinguish silence, recognition failure and denied permission',()=>{
 for(const [error,pattern] of [['no-speech',/No speech detected/],['no-match',/Voice language/],['not-allowed',/microphone access/i]]){
  const r=rig({native:true,lite:true,handsFree:true});r.tick();r.fields.orb.onclick();
  const [kind,id]=r.actions.at(-1);assert.equal(kind,'command');r.win.jarvisVoice(id,error,'');
  assert.match(r.fields.detail.textContent,pattern);r.tick();assert.equal(r.actions.length,1);
 }
});
