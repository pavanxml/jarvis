(() => {
'use strict';
const $=id=>document.getElementById(id), J=window.Jarvis;
const bridge=window.JarvisAndroid, modal=$('modal'),panel=$('panel');
const tabTools=location.protocol==='chrome-extension:'&&window.chrome?.runtime?.id?window.chrome.runtime:null;
let nextPrompt=false,lastReply='';
let tabJob;
const lite=bridge?.isLite?.()===true;
const canWake=!lite||bridge?.supportsWake?.()===true;
const store={
  get(k,d){try{return JSON.parse(localStorage.getItem('jarvis.'+k))??d}catch{return d}},
  put(k,v){try{localStorage.setItem('jarvis.'+k,JSON.stringify(v));return true}catch{return false}}
};
const languages={'en-IN':'English (India)','en-US':'English (US)','en-GB':'English (UK)','en-AU':'English (AU)'};
let sound=store.get('sound',true),lang=store.get('language','en-IN'),hands=false,repeatTimer,turn=0,dismiss=noop,installEvent,ai;
let shortcuts=store.get('shortcuts',[]).filter(a=>J.appURL(a.url));
const samples=['Open YouTube and search for piano lessons','Open Spotify','What’s the time?','WhatsApp, type I’m on my way','Open YouTube','Calculate 25 times 8','Directions to Mumbai','What is today’s date?','Open Google Maps','Search YouTube for jazz','Set a timer for five minutes','Tell me a joke','Flip a coin'];
let voicePanel=null,blockedApp='',inCall=false,appPaused=false;
let across=!bridge&&store.get('acrossTabs',false)===true;
let seen=!document.hidden,parked=false;
const listeners=!bridge&&window.BroadcastChannel?new window.BroadcastChannel('jarvis-microphone'):null;
const allowed=()=>!appPaused&&!inCall&&!parked&&(!document.hidden||(seen&&across&&hands&&!modal.open));
function claimListener(){
  if(!hands||document.hidden)return;
  seen=true;parked=false;listeners?.postMessage('claim');
}
function noop(){}
let audio,deadline=0,interval;
function unlockAudio(){
  if(!sound||bridge)return;
  try{audio??=new AudioContext();audio.resume().catch(noop)}catch{}
}
function cue(){
  if(!sound)return;
  if(bridge){bridge.chime?.();return}
  if(!audio||audio.state!=='running')return;
  const note=audio.createOscillator(),gain=audio.createGain(),t=audio.currentTime;
  note.frequency.setValueAtTime(680,t);note.frequency.linearRampToValueAtTime(1050,t+.09);
  gain.gain.setValueAtTime(0,t);gain.gain.linearRampToValueAtTime(.085,t+.018);
  gain.gain.linearRampToValueAtTime(0,t+.13);note.connect(gain);gain.connect(audio.destination);
  note.start(t);note.stop(t+.14);
}
function clearTimer(){
  clearInterval(interval);deadline=0;$('timer').hidden=true;
  try{sessionStorage.removeItem('jarvisTimer')}catch{}
}
function updateTimer(){
  if(!deadline)return;
  const left=Math.ceil((deadline-Date.now())/1000);
  if(left<=0){
    if(document.hidden)return;
    clearTimer();pause();cue();
    if(!modal.open)respond('Time’s up!');
    else{dismiss.pause?.();voice.speak('Time’s up!',()=>{status('Ready');controls()})}
    return;
  }
  $('timer').hidden=false;$('timer').replaceChildren('Timer · '+Math.floor(left/60)+':'+String(left%60).padStart(2,'0'),icon('close',15));
}
function startTimer(end){
  clearTimer();deadline=end;
  try{sessionStorage.setItem('jarvisTimer',String(end))}catch{}
  interval=setInterval(updateTimer,500);updateTimer();
}
function element(tag,text,cls){const e=document.createElement(tag);if(cls)e.className=cls;if(text)e.textContent=text;return e}
function button(text,fn,cls='pill',symbol){
  const b=element('button',text,cls);b.type='button';b.onclick=fn;if(symbol)b.prepend(icon(symbol,17));return b;
}
function link(text,url,cls='pill'){
  const a=element('a',text,cls);a.href=url;a.rel='noreferrer noopener';a.append(icon('arrow',17));
  if(bridge)a.onclick=e=>{e.preventDefault();bridge.visit(url)};
  else a.target='_blank';
  return a;
}
function field(title,node){
  const label=element('label',title);node.className='field';label.append(node);return label;
}
function status(text,mode='ready'){
  $('status').lastElementChild.textContent=text;document.body.dataset.mode=mode;
  if(!bridge)document.title=mode==='waiting'||mode==='listen'?'● JARVIS · Listening':
    tabTools?'JARVIS · '+text:'JARVIS Voice Assistant for Android and Web';
}
function show(title='How can I help?',detail='',actions=[]){
  $('title').textContent=title;
  $('title').className=title==='How can I help?'?'welcome':title.length>55?'long':title.length>22?'medium':'';
  $('title').scrollTop=0;
  $('detail').textContent=detail;$('detail').hidden=!detail;
  $('actions').replaceChildren(...actions);$('actions').hidden=!actions.length;
}
function defaultState(){status(hands?'Starting':(lite&&canWake?'Ready':'Mic off'),hands?'busy':'off');show('How can I help?',hands?'':!canWake?'Tap the microphone to speak a command.':lite?'Tap the orb to speak once or enable “Hey Jarvis” below.':'Open apps, set timers and take notes by voice.');controls()}
function controls(){
  $('sound').replaceChildren(icon(sound?'sound':'mute'));
  $('sound').title=sound?'Mute spoken replies':'Enable spoken replies';
  $('sound').setAttribute('aria-label',$('sound').title);
  const toggle=$('wakeToggle');
  toggle.setAttribute('aria-pressed',!canWake?voice.listening:hands);
  const option=$('across');
  option.hidden=!!bridge||!hands||parked;
  option.setAttribute('aria-pressed',across);
  option.textContent=across?'Across tabs · On':'Listen across tabs';
  const active=voice.listening||voice.speaking||wake.active||hands;
  const label=hands||voice.listening?'Stop listening':voice.speaking?'Stop speaking':!canWake?'Speak now':'Enable Hey Jarvis';
  toggle.replaceChildren(icon(active?'stop':!canWake?'mic':'wave',21),label);
  $('orb').title=active?'Stop':'Speak once';
  $('orb').setAttribute('aria-label',$('orb').title);
  toggle.hidden=!!$('actions').children.length&&document.body.dataset.mode==='warn';
}
function pause(){
  nextPrompt=false;
  bridge?.cancelReply?.();turn++;wake.stop();voice.stop();voice.silence();clearTimeout(repeatTimer);ai?.abort();ai=null;
}
function reset(){pause();blockedApp='';defaultState();schedule()}
function disableWake(){
  hands=false;parked=false;store.put('wake',false);
  if(!bridge){across=false;store.put('acrossTabs',false)}
  bridge?.endBackground?.();reset()
}
function canWait(){
  return tabJob!==turn&&hands&&allowed()&&(!modal.open||!!voicePanel)&&!wake.active&&!voice.listening&&!voice.speaking&&!ai;
}
function schedule(delay=250){
  if(!canWait())return;
  clearTimeout(repeatTimer);
  repeatTimer=setTimeout(()=>{
    if(!canWait())return;
    status('Starting wake word','busy');wake.start();
  },delay);
}
function showTranscript(text,awaitingPrompt=false){
  if(!voicePanel)show(awaitingPrompt?'What should I type?':text,'Listening…');
}
const wake=wakeController({
  bridge,language:()=>lang,allowed,
  onRetry(reason){
    if(voicePanel)voicePanel.textContent='Reconnecting to voice input…';
    status('Reconnecting','busy');
    show('Restarting voice input…',reason==='network'?'Waiting for the speech service.':'Waiting for the microphone. Keep just one JARVIS tab active.');
  },
  onReady(){
    status('Waiting for “Hey Jarvis”','waiting');
    const tip=bridge?'Say “Hey Jarvis” followed by a command.':'Say “Hey Jarvis” and an app name.';
    if(voicePanel)voicePanel.textContent=tip;
    if(blockedApp){blockedNotice();return}
    if(!$('actions').hidden||($('title').className==='long'&&bridge)||(lastReply&&$('title').textContent===lastReply))return;
    show('How can I help?');
    controls();
  },
  onListening(resuming=false){
    if(!resuming)cue();
    status('Listening','listen');show('Listening…');
    if(voicePanel)voicePanel.textContent='Listening…';
  },
  onPartial:showTranscript,
  onWake(cmd,cued){
    if(!hands||(modal.open&&!voicePanel)||!allowed())return;
    if(!cued)cue();
    if(voicePanel)closePanel();
    if(cmd){run(cmd);return}
    // Android uses a separate on-device wake detector.
    status('Listening','listen');show('Listening…');clearTimeout(repeatTimer);
    repeatTimer=setTimeout(()=>{if(hands&&!modal.open&&!document.hidden)voice.start()},220);
  },
  onFailure(reason){
    if(voicePanel)closePanel();
    const denied=['denied','not-allowed','service-not-allowed'].includes(reason);
    if(!bridge&&document.hidden&&!denied){
      parked=true;pause();status('Voice paused','warn');return;
    }
    if(bridge||denied)disableWake();
    else{hands=false;pause();controls()}
    status('Wake word paused','warn');
    const info=denied?(bridge?'Allow microphone access for JARVIS Lite, then retry.':'Allow microphone access in site settings, then retry.'):reason==='unsupported'?'Use a browser that supports voice input, such as Chrome.':reason==='network'?'The speech service couldn’t connect. Check your internet connection and try again.':'Close other JARVIS tabs or apps using the microphone, then resume.';
    show('Voice input paused',info,[button('Resume Hey Jarvis',enableWake,'primary','mic'),button('Settings',settings)]);controls();
  }
});
const voice=voiceController({
  bridge,language:()=>lang,sound:()=>sound,
  onListening(){status(hands?'Hey Jarvis · listening':'Listening','listen');show(nextPrompt?'What should I type?':'Listening…');controls()},
  onPartial:showTranscript,
  onSpeaking(){status('Speaking','speak');controls()},
  onText:t=>{
    if(!nextPrompt)return run(t);
    pause();
    if(/^(?:stop|cancel|never mind|nevermind)[.!?]?$/i.test(t)){reset();return}
    controlPage({action:'type',text:t});
  },
  onError(message,code){
    if(hands&&(code==='no-speech'||code==='no-match')){reset();return}
    disableWake();status('Mic off','warn');show(code==='no-speech'?'Try again':'Voice input paused',message,[button('Try again',()=>voice.start({command:true}),'pill','mic'),button('Settings',settings)]);controls();
  }
});
function respond(title,description='',actions=[],say=title){
  show(title,description,actions);
  const id=turn;
  function done(error){
    if(id!==turn)return;
    if(error&&!bridge)show(title,'Chrome stopped the audio. Choose Play again to retry.',[button('Play again',()=>{pause();respond(title,description,actions,say)},'primary','sound')]);
    status(hands?'Hands-free':'Ready');controls();schedule(350);
  }
  if(say)voice.speak(say,done);else done();
}
function begin(){
  if(inCall||appPaused)return;
  if(hands){disableWake();return}
  if(voice.listening||voice.speaking){reset();return}
  pause();voice.start({command:true});
}
function openPanel(title){
  if(modal.open) dismiss();
  voicePanel=null;dismiss=noop;reset();
  $('heading').textContent=title;panel.replaceChildren();panel.scrollTop=0;
  if(!modal.open)modal.showModal();
}
function closePanel(){
  if(!modal.open)return;
  if(voicePanel)wake.stop();
  voicePanel=null;dismiss();dismiss=noop;modal.close();schedule(100);
}
modal.oncancel=ev=>{ev.preventDefault();closePanel()};
modal.onclick=e=>{if(e.target===modal&&e.clientX!==0){const r=modal.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)closePanel()}};
$('close').onclick=closePanel;
function toggleSound(){
  sound=!sound;store.put('sound',sound);
  bridge?.preferences?.(lang,sound);
  if(!sound&&voice.speaking){voice.silence();status('Ready');schedule()}
  controls();
}
function toggleHands(){
  if(hands){disableWake();closePanel();return}
  openPanel('Hey Jarvis');
  panel.append(element('p',bridge?'Say “Hey Jarvis, open YouTube” or wait for the tone before speaking.':'Say “Hey Jarvis” followed by an app name.'),
    element('p',bridge?'Wake detection runs on this phone. After you wake JARVIS, your phone’s speech service may process commands online.':'Your mic stays on while listening. Chrome may send audio to its speech service, even before the wake phrase.'),
    element('p',bridge?'Choose where to listen. Say “Hey Jarvis, stop” to switch it off.':'Apps open in new tabs. Say “Hey Jarvis, stop” to turn listening off.'),
    button(bridge?'While JARVIS is open':'Enable Hey Jarvis',()=>{across=false;enableWake()},'primary','mic'));
  if(bridge)panel.append(button('Also listen in the background',backgroundPanel));
  else panel.append(button('Listen across tabs',acrossPanel));
}
function acrossPanel(){
  openPanel('Listen across tabs');
  panel.append(element('p','The mic stays on while you use other tabs or apps. Chrome may send audio to its speech service, even before the wake phrase.'),
    element('p','This choice is saved. Say “Hey Jarvis, stop” to turn it off. Keep this tab open.'),
    button('Enable across tabs',()=>{across=true;enableWake()},'primary','wave'));
}
function enableWake(){
  if(!canWake)return;
  unlockAudio();closePanel();pause();hands=true;store.put('wake',true);
  if(!bridge)store.put('acrossTabs',across);
  claimListener();defaultState();clearTimeout(repeatTimer);
  status('Starting wake word','busy');wake.start();
}
function backgroundPanel(){
  openPanel('Background listening');
  panel.append(element('p','Keep the mic on while using other apps. Listening pauses when locked or in a call. Android may process spoken commands online.'),
    element('p','Tap the notification to open an app. Use Stop to turn listening off.'),
    button('Start with notification',()=>{bridge.preferences(lang,sound);bridge.enableBackground()},'primary','mic'));
}
function reelPanel(){
  openPanel('Reel controls');
  const enabled=bridge.reelControlsEnabled();
  panel.append(element('p','Say “Hey Jarvis, next reel” or “Hey Jarvis, previous reel” while watching a short video in portrait mode.'),
    element('p','Android Accessibility lets JARVIS check the foreground app name and swipe once per request in Instagram, YouTube, Facebook or TikTok. It does not read, store or share screen contents. It can also scroll a normal feed in those apps.'),
    element('small','In Android Accessibility, select JARVIS reel controls to enable or disable it.'),
    button(enabled?'Manage reel controls':'Open Accessibility settings',()=>bridge.openReelSettings(),'primary'),
    bridge.backgroundEnabled()?element('p','Background listening is on. Switch to a reel to try it.'):button('Set up background listening',backgroundPanel),
    button('Back to settings',settings));
}
function lookupsPanel(){
  openPanel('Online answers');
  const on=bridge.onlineAnswers();
  panel.append(element('p','City names go to Open-Meteo. Encyclopedia topics go to Wikipedia. Your microphone audio and GPS location are not part of these requests.'),
    element('p','Try “Weather in Chennai tomorrow” or “What is gravity?” When connected, Gemini handles general questions instead.'),
    element('small','Weather by Open-Meteo, place data by GeoNames. Wikipedia summaries are available under CC BY-SA.'),
    button(on?'Turn off lookups':'Enable lookups',()=>{bridge.allowLookups(!on);settings()},'primary'),
    button('Back to settings',settings));
}
function geminiLabel(){
  if(bridge.personalGemini?.())return bridge.geminiEnabled()?'On':'Off';
  return bridge.geminiEnabled()?'On this session':'Connect';
}
function dashboard(){
  openPanel('Today');
  panelListening();
  const card=element('section','','day-card');
  const clock=element('strong'),day=element('div');
  const data=JSON.parse(bridge.dashboard());
  function update(){
    const now=new Date();
    clock.textContent=now.toLocaleTimeString(lang,{hour:'numeric',minute:'2-digit'});
    day.textContent=now.toLocaleDateString(lang,{weekday:'long',day:'numeric',month:'long'});
  }
  update();
  const refresh=setInterval(update,15000);
  dismiss=()=>clearInterval(refresh);
  card.append(clock,day);
  if(data.battery)card.append(element('small',data.battery));
  panel.append(card);
  const items=data.count||0;
  for(const [name,value] of [['Shopping list',items+(items===1?' item':' items')],['Background listening',bridge.backgroundEnabled()?'On':'Off'],['Home Assistant',data.connected?'Configured':'Off'],['Gemini',bridge.geminiEnabled()?geminiLabel():'Off']]){
    if(!canWake&&name==='Background listening')continue;
    const row=element('div',name,'between');row.append(element('span',value));panel.append(row);
  }
  panel.append(button('Command guide',guide),button('Settings',settings));
}
function skillGuide(){
  const groups=[
    ['Daily essentials','Show my dashboard','Good morning','What time is it?','What is my battery level?','Set a timer for five minutes','Remind me to stretch in ten minutes','Create a meeting tomorrow at 3 PM','Remember that my book is upstairs','Read my last note'],
    [lite?'Music':'Music & short videos','Change the song','Play the previous track','Pause music','Resume music','Play jazz radio','Play a science podcast',...(lite?[]:['Next reel','Move that reel','Previous reel'])],
    ['Questions & learning','What is gravity?','Ask Gemini why the sky is blue','Calculate twenty five times eight','Convert two cups to milliliters','How do I make chai?','Repeat that'],
    ['Around town','Weather in Chennai tomorrow','Show the latest news','Traffic to Mumbai','Directions to Mumbai'],
    ['Family & games','Quiz me','My answer is eight','Next question','Tell me a joke','Tell me a bedtime story','Flip a coin','Roll the dice'],
    ['Home & routines','Start my study routine','Good night','Turn on the light','Turn off the fan','Switch on the TV','Turn off the AC','Show my cameras'],
    [lite?'Shopping':'Contacts & shopping',...(lite?[]:['Call Alex','Find contact Alex','Answer call','Text Alex saying See you soon','WhatsApp to Alex saying See you soon']),'Add milk to my shopping list','Read my shopping list','Show my Amazon orders'],
    ['Phone & apps','Open YouTube','Open Spotify','Open contacts','Open my calendar','Open phone settings','Volume up','Stop listening']
  ];
  panel.append(element('small',!canWake?'Tap the microphone to speak. Some requests open another app for review.':'Start each request with “Hey Jarvis”. For longer questions, wait for the tone. Some requests open another app for review.'));
  for(const [title,...phrases] of groups){
    const section=element('details','','guide-group');
    section.append(element('summary',title));
    for(const phrase of phrases)section.append(element('div',phrase,'sample'));
    panel.append(section);
  }
}
function keyboardPanel(){
  openPanel('Voice keyboard');
  const info=element('p','Enable JARVIS Voice as an optional keyboard in Android settings. Select it in a chat, then turn on Hey Jarvis on the keyboard.');
  window.micInfo=ok=>info.textContent=ok?'Microphone ready. Enable JARVIS Voice in Android settings.':'Microphone access is needed for voice typing.';
  panel.append(info,element('p','Say “Hey Jarvis”, wait for Listening, dictate, then tap Insert. Check the text and send it yourself. Use Switch keyboard for normal typing.'),
     element('small','The keyboard doesn’t read your conversations. Voice typing uses the phone’s speech service and is disabled in protected fields.'),
     button('Allow microphone',()=>bridge.enableKeyboardVoice()),button('Keyboard settings',()=>bridge.keyboards()),button('Choose keyboard',()=>bridge.pick()));
}
function answeringPanel(){
  openPanel('Voice answering');
  const enabled=bridge.answering();
  panel.append(element('p','Say “Hey Jarvis, answer call” while your unlocked phone rings. You talk to the caller.'),
    element('p','Requires Phone access. Enable background listening to use it in other apps. Some phones require the Answer button.'),
    button(enabled?'Turn off':'Allow voice answering',()=>bridge.setAnswer(!enabled),'primary','mic'));
}
function settings(){
  openPanel('Assistant settings');
  const select=element('select');
  for(const [value,label] of Object.entries(languages))select.add(new Option(label,value,false,value===lang));
  select.onchange=()=>{lang=select.value;store.put('language',lang);bridge?.preferences?.(lang,sound);controls()};
  const soundRow=element('div','Spoken replies','between');
  const toggle=button(sound?'On':'Off',()=>{toggleSound();toggle.textContent=sound?'On':'Off'},'');
  soundRow.append(toggle);
  const aiInfo=element('small','Checking voice tools…');
  if(bridge){
    if(bridge.dashboard)panel.append(button('Today',dashboard));
    if(bridge.configureGemini)panel.append(
      button('Gemini · '+geminiLabel(),()=>bridge.configureGemini()),
      button('Online answers · '+(bridge.onlineAnswers()?'On':'Off'),lookupsPanel),
      ...(lite?[]:[button('Reel controls · '+(bridge.reelControlsEnabled()?'On':'Off'),reelPanel)]),
      button('Home Assistant',()=>bridge.configureHome()));
    if(!lite&&bridge.answering)panel.append(button('Voice answering · '+(bridge.answering()?'On':'Off'),answeringPanel,'pill','mic'));

    if(!lite)panel.append(button('Voice keyboard',keyboardPanel,'pill','mic'));

    if(canWake&&!bridge.backgroundEnabled?.())panel.append(button('Background listening',backgroundPanel));
    else if(canWake)panel.append(button('Stop background listening',()=>{bridge.endBackground();closePanel()}));
  }else if(!tabTools)panel.append(button('Installation options',installation,'pill','install'));
  else panel.append(button('Disconnect controlled tab',()=>{closePanel();run('disconnect tab')}));
  panel.append(field('Voice language',select),soundRow,...(!canWake?[]:[button(hands?'Turn off Hey Jarvis':'Enable Hey Jarvis',toggleHands,'pill','wave')]),
    button('Manage app shortcuts',()=>appsPanel(true),'pill','grid'),button('Command guide',guide,'pill','help'),
    element('br'),element('br'),aiInfo,element('small','Voice input may be processed by your speech provider.'));
  if(bridge?.personalGemini?.())aiInfo.textContent='Personal APK · Keep this file private. When Gemini is on, general questions are sent to Google as text.';
  else aiReady().then(ok=>aiInfo.textContent=ok?'On-device AI is ready for general questions.':'Voice commands available.');
}
function panelListening(){
  if(!canWake)return;
  const hint=element('p',hands?'Starting voice input…':'Enable “Hey Jarvis” to open apps by voice.');
  panel.append(hint);
  if(hands){voicePanel=hint;schedule(100)}
  else panel.append(button('Enable Hey Jarvis',toggleHands,'pill','wave'));
}
function guide(){
  openPanel('Command guide');
  panelListening();
  if(bridge?.configureGemini){skillGuide();return}
  const phone=bridge?['Call Alex','Find contact Alex','Answer call','Text Alex saying See you soon','Set an alarm for 7 AM','Remind me to stretch in ten minutes','Add milk to my shopping list','Read my shopping list','What is my battery level?','Volume up','Pause music','Next song','Weather in Chennai','Good morning','Remember that I parked on level two','Read my last note','Open my calendar','Open contacts','Open phone settings']:[];

  if(tabTools){
    panel.append(element('p','Choose the JARVIS extension on a page to control it. Use Listen across tabs to speak while viewing it. Review messages and send them yourself.'));
    for(const cmd of ['What’s on this page?','Read this page','Keep reading','Show numbers','Point to number two','Click number two','Scroll down','A little more','Focus Search and type train times','Change that to bus times','Pause video','Next tab','Read selected text','Repeat that','Disconnect tab'])panel.append(element('div','Hey Jarvis, '+cmd,'sample'));
  }else if(!bridge)panel.append(element('small','For reading and dictating in another tab, open Tab controls in the desktop Chrome extension.'));
  const web=bridge?[]:['Good morning','Add milk to my shopping list','Read my shopping list','Remove milk from my shopping list','Remember that I parked on level two','Read my last note','Weather in Chennai'];
  for(const s of [...phone,...samples,...web,'WhatsApp to Alex saying See you soon','Open calculator','Wikipedia solar system','Open all apps']){
    panel.append(element('div',bridge?s:'Hey Jarvis, '+s[0].toLowerCase()+s.slice(1),'sample'));
  }
}
function nativeApps(){
  if(!bridge)return [];
  try{return JSON.parse(bridge.launchers()).map(({name,id})=>({name,id,native:true}))}catch{return []}
}
function extras(){return [...nativeApps(),...shortcuts]}
function openLink(url){
  if(bridge){bridge.visit(url);return true}
  const address=J.appURL(url);
  if(!address)return false;
  let tab;
  try{
    // A noopener window.open returns null even on success. Detach the blank
    // tab before loading any external content so we can report a real block.
    tab=window.open('about:blank','_blank');
    if(!tab||tab.closed)return false;
    tab.opener=null;
    tab.location.replace(address);
    return true;
  }catch{try{tab?.close()}catch{}return false}
}
function blockedNotice(){
  show('New tab blocked','Allow pop-ups for JARVIS, then try again.');
  controls();
}
function launch(app){
  closePanel();reset();
  const {name,url}=app;
  if(app.native){
    bridge.launch(app.id);return;
  }
  if(!url){calculator();return}
  if(!J.appURL(url))return;
  if(tabTools)return controlPage({action:'openSite',text:url});
  status('Opening','busy');show('Opening '+name+'…');
  clearTimeout(repeatTimer);
  if(!openLink(url)){
    blockedApp=name;
    status('Browser permission','warn');blockedNotice();schedule(400);return;
  }
  status('Ready');controls();schedule(350);
  if(!hands){const id=turn;setTimeout(()=>{if(id===turn)defaultState()},1800)}
}
function appsPanel(manage=false,filter=''){
  openPanel(manage?'App shortcuts':'All apps');
  if(!manage)panelListening();
  const list=element('div',null,'list');
  const installed=nativeApps();
  function draw(){
    list.replaceChildren();
    const items=manage?shortcuts:[...installed,...shortcuts,...J.apps.filter(a=>!J.match(a.name,installed))];
    for(const a of items){
      const k=J.key(a.name);
      if(![a.name,...(a.aliases||[])].some(n=>J.key(n).includes(J.key(filter))))continue;
      const b=button(a.name,()=>{
        if(!manage)return launch(a);
        shortcuts=shortcuts.filter(s=>s!==a);store.put('shortcuts',shortcuts);draw();
      },'');
      b.prepend(Object.hasOwn(brands,k)?icon(k,24):element('i',a.name[0].toUpperCase(),'badge'));
      b.append(element('span',manage?'Remove':a.native?'Installed':a.url?'Web':'Tool'));list.append(b);
    }
    if(!list.childElementCount)list.append(element('p',manage?'No matching shortcuts.':'No match. Add a website shortcut to open it by name.'));
  }
  draw();
  if(manage)panel.append(element('p','Custom websites are kept on this device.'));
  panel.append(list,button('Add website shortcut',()=>newShortcut(filter),'pill'));
  if(manage)panel.append(button('View all apps',()=>appsPanel()));
}
function newShortcut(initial){
  openPanel('New shortcut');
  const name=element('input'),url=element('input'),err=element('p','','error');
  name.value=initial.slice(0,35);name.maxLength=35;name.placeholder='App name';url.type='url';url.placeholder='https://example.com';url.maxLength=1000;
  panel.append(field('Say this name',name),field('Website',url),err,button('Save shortcut',()=>{
    const address=J.appURL(url.value),label=name.value.trim();
    if(!J.key(label)||!address){err.textContent='Enter a name and a valid HTTPS website.';return}
    if(J.match(label,[...J.apps,...extras()])){err.textContent='This name is already in use.';return}
    const next=[...shortcuts,{name:label,url:address}];
    if(!store.put('shortcuts',next)){err.textContent='Device storage is unavailable.';return}
    shortcuts=next;appsPanel();
  },'primary'));
}

function calculator(){
  openPanel('Calculator');
  const eq=element('input'),result=element('p','Enter a calculation, such as 12 × 8.');
  eq.placeholder='12 × 8';eq.maxLength=140;
  eq.oninput=()=>{result.textContent=J.calculate(eq.value)??'Use +, −, ×, / or parentheses.'};
  panel.append(field('Expression',eq),result,button('Clear',()=>{eq.value='';eq.oninput();eq.focus()}));eq.focus();
}
function compose(d={}){
  openPanel('WhatsApp draft');
  const number=element('input'),body=element('textarea'),err=element('p','','error');
  number.type='tel';number.placeholder='Country code + number';number.value=d.recipient||'';number.maxLength=24;
  body.value=d.text||'';body.placeholder='Type or dictate your message';body.maxLength=1500;body.rows=4;
  const record=button('Dictate message',()=>{
    if(dictation.listening){dictation.stop();idle();return}
    err.textContent='';dictation.start();
  },'pill','mic');
  function idle(){record.replaceChildren(icon('mic',17),'Dictate message')}
  const dictation=voiceController({
    bridge,language:()=>lang,sound:()=>false,onListening:()=>record.replaceChildren(icon('stop',17),'Listening… Tap to stop'),
    onError:msg=>{idle();err.textContent=msg},onPartial:noop,onSpeaking:noop,
    onText:text=>{body.value=(body.value.trim()+' '+text).trim().slice(0,1500);idle()}
  });
  dismiss=()=>{dictation.stop();wireVoice()};
  dismiss.pause=()=>{dictation.stop();idle()};
  const go=button('Continue to WhatsApp',()=>{
    dictation.stop();idle();err.textContent='';
    if(!body.value.trim()){err.textContent='Add a message first.';body.focus();return}
    const href=J.whatsapp(body.value,number.value);
    if(!href){err.textContent='Include a full international number, or leave it blank to pick a chat.';number.focus();return}
    if(!openLink(href))err.textContent='Allow pop-ups for this site to open WhatsApp in a new tab.';
  },'primary','whatsapp');
  const copy=button('Copy message',async()=>{
    if(!body.value.trim()){err.textContent='Add a message first.';return}
    try{if(bridge)bridge.copy(body.value);else await navigator.clipboard.writeText(body.value);copy.textContent='Copied'}catch{body.focus();body.select();err.textContent='Select Copy on your device.'}
  });
  body.oninput=()=>copy.textContent='Copy message';
  panel.append(element('p',d.contact?'Choose '+d.contact+' in WhatsApp. Check the recipient and tap Send there.':'Leave the number blank to choose a chat. Review and send in WhatsApp.'),field('Phone number (optional)',number),field('Message',body),err,record,go,copy);
}
function wireVoice(){voice.bindNative()}
function reviewDraft(text,reason){
  openPanel('Dictated text');
  const box=element('textarea'),hint=element('p',reason);
  box.value=text;box.rows=5;
  const copy=button('Copy text',async()=>{
    if(!box.value.trim()){box.focus();return}
    try{
      if(bridge)bridge.copy(box.value);
      else await navigator.clipboard.writeText(box.value);
      hint.textContent='Copied.';
    }catch{box.focus();box.select();hint.textContent='Select and copy the text manually.'}
  },'primary');
  panel.append(hint,field('Draft',box),copy);
}
function repeatAnswer(){
  if(!lastReply)return respond('No JARVIS answer yet.','Try asking the time or a calculation.');
  respond(lastReply,'Last JARVIS answer');
}
async function controlPage({action,text='',field}){
  if(action==='type'&&!text){
    if(document.hidden)return respond('Say type followed by your text.');
    nextPrompt=true;voice.start({literal:true});return;
  }
  if(!tabTools){
    if(action==='type')return reviewDraft(text,'Review the text and copy it when ready.');
    respond('Tab controls required','Use the desktop JARVIS extension on the page you want to control.');return;
  }
  const id=turn;
  tabJob=id;
  status('Working','busy');show(action==='openSite'?'Opening website…':'Checking your tab…');
  let result;
  try{result=await tabTools.sendMessage({action,text,field})}catch{}
  if(tabJob===id)tabJob=undefined;
  if(id!==turn)return;
  if(result?.reading){
    // Never run words from a page as commands or send them to a model.
    const hint=result.more?(action==='readSelection'?'First part of the selection':'Say “Hey Jarvis, keep reading”'):'From the connected tab';
    return respond(result.reading,hint,[],result.reading);
  }
  const message=result?.message||'The tab didn’t respond. Select it with the JARVIS extension and try again.';
  respond(message);
}
async function aiReady(){
  try{return !bridge && !!window.LanguageModel && (await window.LanguageModel.availability())==='available'}catch{return false}
}
async function question(text){
  const id=turn;
  const options=[link('Search Google','https://www.google.com/search?q='+encodeURIComponent(text))];
  status('Thinking','busy');show('Checking…');
  if(await aiReady()&&id===turn){
    const controller=ai=new AbortController();
    let session;
    const timeout=setTimeout(()=>controller.abort(),18000);
    try{
      session=await window.LanguageModel.create({signal:controller.signal,initialPrompts:[{role:'system',content:'Answer concisely in plain English. Never claim to have taken actions. For current information, recommend a web search.'}]});
      const answer=await session.prompt(text,{signal:controller.signal});
      if(answer?.trim()&&id===turn){lastReply=answer.trim();respond(lastReply,'On-device AI · Check important details.',options,answer.slice(0,550));return}
    }catch{}finally{clearTimeout(timeout);session?.destroy();if(ai===controller)ai=null}
  }
  if(id!==turn)return;
  respond('I don’t have an answer for that yet.','Try a different question or choose Search Google.',options);
}
function shopping(cmd){
  const saved=store.get('shopping',[]);
  const items=Array.isArray(saved)?saved.filter(x=>typeof x==='string'):[];
  if(cmd.type==='briefing'){
    const now=new Date().toLocaleString(lang,{weekday:'long',month:'long',day:'numeric',hour:'numeric',minute:'2-digit'});
    return respond(now+'. You have '+items.length+(items.length===1?' item':' items')+' on your shopping list.');
  }
  if(!cmd.action)return respond(items.length?items.join(', '):'Your shopping list is empty.');
  if(!cmd.text||cmd.text.length>80)return respond('Try a shorter item name.');
  const index=items.indexOf(cmd.text),adding=cmd.action==='add';
  if(adding&&index>=0)return respond('Already on your list.');
  if(!adding&&index<0)return respond('That item isn’t on your list.');
  if(adding&&items.length>=40)return respond('Your shopping list is full.');
  if(adding)items.push(cmd.text);else items.splice(index,1);
  respond(store.put('shopping',items)?(adding?'Added ':'Removed ')+cmd.text+'.':'Couldn’t save your list on this device.');
}
function run(text){
  if(inCall||appPaused)return;
  pause();blockedApp='';controls();
  const extra=extras(), cmd=J.parse(text,extra);
  if(cmd.type==='clarifyReply'){
    const hint=hands?'Say “Hey Jarvis, read reply” or choose Read reply.':'Choose Read reply or tap the orb and say “Read reply”.';
    return respond('Read the latest reply?',hint,[button('Read reply',()=>{
      pause();repeatAnswer();
    },'primary','sound'),button('Cancel',reset)],'Did you mean read the latest reply?');
  }
  if(cmd.type==='repeat'&&!bridge)return repeatAnswer();
  if(cmd.type==='page'&&!(bridge&&cmd.action==='media'))return controlPage(cmd);
  if(bridge?.dashboard&&/^(?:hey[, ]+jarvis[, ]+)?(?:show|open) (?:my |the )?dashboard[.!?]?$/i.test(text.trim())){dashboard();return}
  if(bridge?.phoneCommand?.(text)||bridge?.deviceCommand?.(text)){
    status('JARVIS','busy');show('One moment…');
    const id=turn;
    setTimeout(()=>{if(id===turn&&!inCall&&!document.hidden)reset()},12500);
    return;
  }
  if(cmd.type==='repeat')return repeatAnswer();
  if(cmd.type==='page')return controlPage(cmd);
  if(cmd.app?.native&&extra.filter(a=>a.native&&J.key(a.name)===J.key(cmd.app.name)).length>1){
    appsPanel(false,cmd.app.name);return;
  }
  switch(cmd.type){
    case 'shopping':case 'briefing':shopping(cmd);break;
    case 'note':
      if(!cmd.text||cmd.text.length>260){respond('Try a shorter note.');break}
      respond(store.put('note',cmd.text)?'Note saved on this device.':'Couldn’t save your note on this device.');break;
    case 'readNote':respond(store.get('note','No saved note.'));break;
    case 'androidPhone':respond('Phone controls unavailable','Use your phone’s Contacts or Phone app.');break;
    case 'timer':
      if(deadline){respond('A timer is running.','Cancel it before starting another.');break}
      startTimer(Date.now()+cmd.seconds*1000);
      respond('Timer set for '+cmd.text+'.','Keep JARVIS open for the alert.');break;
    case 'cancelTimer':clearTimer();respond('Timer cancelled.');break;
    case 'stop': disableWake();break;
    case 'open': launch(cmd.app);break;
    case 'answer':lastReply=cmd.text;respond(cmd.text);break;
    case 'apps':appsPanel();break;
    case 'help':guide();break;
    case 'settings':settings();break;
    case 'draft':compose(cmd);break;
    case 'unknown':respond('App not found','I couldn’t match “'+cmd.name+'”. Choose an app or add a website shortcut.',[button('All apps',()=>appsPanel()),button('Add shortcut',()=>newShortcut(cmd.name))]);break;
    case 'question':question(cmd.text);break;
  }
}
let webInstalled=false;
function installation(){
  if(bridge)return;
  openPanel('Install JARVIS');
  const apple=/iPad|iPhone|iPod/.test(navigator.userAgent)||(navigator.platform==='MacIntel'&&navigator.maxTouchPoints>1);
  const android=/Android/i.test(navigator.userAgent);
  const web=element('section','','install-choice');
  web.append(element('h3','Web app'));
  if(webInstalled)web.append(element('p','You’re using the installed web app.'));
  else{
    web.append(element('p','Open websites, take notes and set timers by voice.'));
    const help=element('small',apple?'In Safari, tap Share, then Add to Home Screen.':android?'In Chrome, tap ⋮, then Add to Home screen and Install.':'In Chrome or Edge, choose Install in the address bar or browser menu.');
    help.hidden=true;
    const webButton=button('Install web app',async()=>{
      const event=installEvent;installEvent=null;
      if(event){
        try{await event.prompt();return}catch{}
      }
      help.hidden=false;webButton.hidden=true;
    },'primary','globe');
    web.append(webButton,help);
  }
  panel.append(web);
  if(android)panel.append(element('small','Android APK downloads are paused for review. Keep your phone’s security checks on.'));
}
if(!bridge){
  const standalone=matchMedia('(display-mode: standalone)');
  function checkInstall(){webInstalled=!!(tabTools||standalone.matches||navigator.standalone);$('install').hidden=webInstalled}
  checkInstall();standalone.addEventListener?.('change',checkInstall);
  window.addEventListener('beforeinstallprompt',e=>{e.preventDefault();installEvent=e});
  window.addEventListener('appinstalled',()=>{installEvent=null;webInstalled=true;$('install').hidden=true;closePanel()});
  if('serviceWorker' in navigator&&/^https?:$/.test(location.protocol))navigator.serviceWorker.register('./sw.js').catch(noop);
}else{
  $('install').hidden=true;
  window.jarvisUnavailable=()=>{reset();show('App unavailable','Check that the app is still installed.',[button('All apps',()=>appsPanel()),button('Try again',reset)])};
  window.jarvisBack=()=>{if(modal.open)closePanel();else if(voice.listening||voice.speaking)reset();else bridge.leave()};
  window.jarvisGeminiChanged=()=>{if(modal.open)settings()};
  window.jarvisResume=()=>{appPaused=false;if(modal.open&&$('heading').textContent==='Reel controls'){reelPanel();return}if(!inCall&&!modal.open)reset();else schedule(400)};
  window.jarvisInCall=busy=>{
    inCall=busy;pause();
    if(busy){
      if(modal.open)closePanel();
      status('Mic paused','off');show('Call in progress');
      $('wakeToggle').hidden=true;$('orb').disabled=true;
    }else{$('orb').disabled=false;reset()}
  };
  window.jarvisPhoneStatus=message=>{if(!inCall&&!document.hidden){
    pause();
    const options=[];
    if(message.includes('Connect Gemini')&&bridge.configureGemini)options.push(button('Gemini settings',settings));
    if(message.includes('online answers')&&bridge.onlineAnswers)options.push(button('Online answers',lookupsPanel));
    if(!lite&&message.includes('reel controls')&&bridge.reelControlsEnabled)options.push(button('Set up reels',reelPanel));
    respond(message,'',options);
  }};
  window.jarvisAnswerChanged=enabled=>{
    closePanel();reset();
    show(enabled?'Voice answering on':'Voice answering off',enabled?'Say “Hey Jarvis, answer call”.':'Phone permission is required to answer.');
  };
  window.jarvisBackgroundStarted=()=>{enableWake()};
  window.jarvisStopped=reason=>{
    disableWake();
    if(reason){closePanel();status('Mic off','warn');show('Listening paused',reason,[button('Settings',settings)])}
  };
}
$('timer').onclick=()=>run('cancel timer');
document.addEventListener('pointerdown',unlockAudio,{once:true});
$('orb').onclick=begin;
$('sound').onclick=toggleSound;
$('wakeToggle').onclick=()=>{if(!canWake||voice.listening||voice.speaking||hands)begin();else toggleHands()};
$('across').onclick=()=>{
  if(!across){acrossPanel();return}
  across=false;store.put('acrossTabs',false);controls();
};
$('settings').onclick=settings;
$('guide').onclick=guide;
$('install').onclick=installation;
$('apps').onclick=()=>appsPanel();
document.addEventListener('keydown',e=>{
  if(e.key==='Escape'&&!modal.open){disableWake()}
  if(e.code==='Space'&&e.target===document.body&&!modal.open&&!e.repeat){e.preventDefault();begin()}
});
function sleep(){
  if(modal.open){if(typeof dismiss.pause==='function')dismiss.pause()}
  // A tab opened by our own command can hide this UI before its reply arrives.
  // The microphone is already stopped while the command runs.
  if(tabJob===turn)return;
  if(hands||voice.listening)reset();
  else if(voice.speaking){voice.silence();status('Ready');controls()}
}
document.addEventListener('visibilitychange',()=>{
  if(document.hidden){
    if(!allowed())sleep();
    return;
  }
  claimListener();schedule(100);
});
// A second visible JARVIS tab takes over instead of racing for the same mic.
if(listeners)listeners.onmessage=e=>{
  if(e.data!=='claim'||!hands)return;
  parked=true;pause();status('Voice paused','off');
  show('Listening in another tab','Come back to this tab to resume here.');controls();
};
window.addEventListener('storage',event=>{
  if(event.key==='jarvis.wake'&&event.newValue==='false'&&hands){hands=false;parked=false;across=false;reset()}
  if(event.key==='jarvis.acrossTabs'&&event.newValue==='false'&&across){
    across=false;if(document.hidden)sleep();controls();
  }
});
window.addEventListener('pageshow',event=>{if(event.persisted){claimListener();if(!modal.open)reset()}schedule(100)});
window.addEventListener('pagehide',()=>{seen=false;parked=true;sleep();pause()});
if(bridge)window.jarvisPause=()=>{appPaused=true;sleep();pause()};
hands=canWake&&store.get('wake',false)===true;
claimListener();
defaultState();schedule(100);
try{const end=Number(sessionStorage.getItem('jarvisTimer'));if(end>Date.now())startTimer(end)}catch{}
})();
