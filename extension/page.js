// Chrome runs this function in its isolated world, in one top-level document.
async function pageAction(action,text,field){
  const done=message=>({ok:true,message}),fail=message=>({ok:false,message});
  const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
  const state=globalThis.jarvisPageState??={};
  function clear(){
    state.overlay?.remove();state.overlay=null;state.choices=null;
    clearTimeout(state.timer);
    window.removeEventListener('scroll',clear,true);
    window.removeEventListener('resize',clear);
  }
  if(action==='detach'){
    state.clear?.();state.pointer?.cancel();delete globalThis.jarvisPageState;
    return done('Tab disconnected.');
  }
  if(action==='hide'){state.clear?.();state.pointer?.cancel();return done('Numbers hidden.')}
  if(location.protocol!=='https:'||window.top!==window)return fail('Choose a secure web page.');
  if(action==='connect')return done('Tab connected.');
  if(document.hidden)return fail('Return to the connected tab first.');
  if(state.url!==location.href){
    state.clear?.();state.pointer?.cancel();state.reading=state.draft=state.scroll=null;
    state.url=location.href;
  }
  if(action!=='scroll')state.scroll=null;
  const normalized=s=>s.toLowerCase().replace(/[^\p{L}\p{N}]+/gu,' ').trim();
  const label=el=>el.getAttribute('aria-label')||el.labels?.[0]?.innerText||el.placeholder||
    el.getAttribute('title')||el.innerText||'';
  function visible(el){
    if(!el?.isConnected||el.closest('[inert],[hidden],[aria-hidden="true"],[aria-disabled="true"]')||el.disabled)return false;
    const r=el.getBoundingClientRect(),s=getComputedStyle(el);
    if(!r.width||!r.height||s.visibility!=='visible'||s.opacity==='0')return false;
    const x=Math.max(0,r.left)+Math.min(r.right,innerWidth),y=Math.max(0,r.top)+Math.min(r.bottom,innerHeight);
    return el.contains(document.elementFromPoint(x/2,y/2));
  }
  const sensitive=el=>{
    const info=[el.type,el.id,el.name,el.autocomplete,el.getAttribute('aria-label'),el.placeholder,el.labels?.[0]?.innerText].join(' ');
    return /password|passcode|passphrase|pin\b|otp|one.?time|verification|security.?code|secret|token|api.?key|authentic|private.?key|recovery|credit|card.?number|cc-|cvv|cvc|bank|routing|account.?number|social.?security|ssn|payment|billing/i.test(info)||
      !!el.closest('form')?.querySelector('input[type=password],input[autocomplete=one-time-code],input[autocomplete^="cc-"]')||
      getComputedStyle(el).webkitTextSecurity&&getComputedStyle(el).webkitTextSecurity!=='none';
  };
  const editor=el=>visible(el)&&!el.readOnly&&!sensitive(el)&&(
    el.matches('textarea,input[type=text],input[type=search],input:not([type])')||
    (el.isContentEditable&&el.matches('[contenteditable]:not([contenteditable=false])')));
  const value=el=>el.isContentEditable?el.innerText:el.value;
  async function insert(el,previous=null){
    if(!text.trim()||text.length>2000||/[\x00-\x1f\x7f\u2028\u2029]/.test(text))return fail('Dictate one line at a time.');
    if(!editor(el))return fail('Choose a visible, ordinary text field first.');
    const unchanged=()=>previous?state.draft===previous&&value(el)===previous.value:!value(el).trim();
    if(!unchanged())return fail('There is already a draft. I left it untouched.');
    el.focus({preventScroll:true});
    if(document.hidden||document.activeElement!==el||!editor(el)||!unchanged())return fail('The text field changed. Please try again.');
    if(previous){
      if(el.isContentEditable){
        const range=document.createRange();range.selectNodeContents(el);
        const selection=window.getSelection();selection.removeAllRanges();selection.addRange(range);
      }else el.select();
      if(document.activeElement!==el||!unchanged())return fail('The draft changed. I left it untouched.');
    }
    // Only an actual text edit, never a synthetic Enter or a submit.
    const ok=document.execCommand('insertText',false,text);
    await wait(250);
    if(!ok||!el.isConnected||value(el).replace(/\u00a0/g,' ').trim()!==text.trim())
      return fail('I couldn’t verify the draft. Check the text box before trying again.');
    const draft=state.draft={el,value:value(el),when:Date.now()};
    const forget=()=>{if(state.draft===draft)state.draft=null;el.removeEventListener('input',forget);clearTimeout(expire)};
    const expire=setTimeout(forget,120000);
    el.addEventListener('input',forget,{once:true});
    return done(previous?'Draft corrected.':'Draft ready. Review it before sending.');
  }
  if(action==='type'){
    if(!field)return insert(document.activeElement);
    const name=normalized(field).replace(/ (field|box)$/,'');
    const matches=[...document.querySelectorAll('input,textarea,[contenteditable]')].filter(el=>
      name&&editor(el)&&normalized(label(el)).replace(/ (field|box)$/,'')===name);
    if(matches.length!==1)return fail('I need one matching text field. Say show numbers to choose one.');
    return insert(matches[0]);
  }
  if(action==='correctDraft'){
    const d=state.draft;
    if(!d||Date.now()-d.when>120000||d.el!==document.activeElement||value(d.el)!==d.value)
      return fail('I can only change my last unedited draft in the same box.');
    return insert(d.el,d);
  }
  const readable=el=>el?.isConnected&&!el.closest('form,input,textarea,select,button,nav,aside,[role="textbox"],[contenteditable],[hidden],[inert],[aria-hidden="true"]')&&el.getClientRects().length&&getComputedStyle(el).visibility==='visible';
  if(action==='readSelection'){
    const sel=window.getSelection();
    if(document.activeElement?.matches('input,textarea,[contenteditable]'))return fail('Select ordinary page text first.');
    if(!sel?.rangeCount||sel.isCollapsed||!readable(sel.anchorNode?.parentElement)||!readable(sel.focusNode?.parentElement))
      return fail('Select ordinary page text first.');
    const reading=sel.toString().trim();
    return reading?{ok:true,reading:reading.slice(0,760),more:reading.length>760}:fail('Select some text first.');
  }
  if(action==='overview'||action==='readPage'||action==='readMore'){
    const main=document.querySelector('main,[role=main],article')||document.body;
    const selector=action==='overview'?'h1,h2,h3':'h1,h2,h3,p,li,blockquote';
    const blocks=[...main.querySelectorAll(selector)].filter(el=>readable(el)&&!el.querySelector('input,textarea,[contenteditable],[role=textbox],'+selector));
    if(action==='overview'){
      const labels=blocks.slice(0,5).map(el=>el.innerText.trim()).filter(Boolean);
      return {ok:true,reading:[document.title||location.hostname,...new Set(labels)].join('. ').slice(0,580)};
    }
    const prev=action==='readMore'?state.reading:null;
    if(action==='readMore'&&(!prev||prev.main!==main||!blocks.includes(prev.node)||prev.node.innerText!==prev.check))
      return fail('Say read this page to start again.');
    let i=prev?blocks.indexOf(prev.node):0,offset=prev?.offset||0;
    let reading='';
    while(i<blocks.length&&reading.length<480){
      const body=blocks[i].innerText;
      let part=body.slice(offset,offset+560-reading.length);
      if(offset+part.length<body.length&&part.lastIndexOf(' ')>0)part=part.slice(0,part.lastIndexOf(' ')+1);
      reading+=part.trim()+'\n';offset+=part.length;
      if(offset>=body.length){i++;offset=0}
    }
    const node=blocks[i];
    state.reading=node?{main,node,offset,check:node.innerText}:null;
    return reading.trim()?{ok:true,reading:reading.trim(),more:!!node}:fail('Select the text you want me to read.');
  }
  if(action==='media'){
    const players=[...document.querySelectorAll('video,audio')].filter(p=>(p.currentSrc||p.srcObject)&&p.readyState&&
      (p.tagName==='AUDIO'?!p.paused||p.controls:p.getBoundingClientRect().bottom>0&&p.getBoundingClientRect().top<innerHeight&&readable(p)));
    if(players.length!==1)return fail('I need a single audio or video player on this page.');
    const player=players[0];
    if(text==='pause')player.pause();
    else if(text==='play'){try{await player.play()}catch{return fail('The browser needs you to press play first.')}}
    else if(text==='mute'||text==='unmute')player.muted=text==='mute';
    else return fail('Try pause video or resume video.');
    const confirmed={play:!player.paused,pause:player.paused,mute:player.muted,unmute:!player.muted};
    return confirmed[text]?done({play:'Playing.',pause:'Paused.',mute:'Muted.',unmute:'Sound on.'}[text]):fail('The player did not respond.');
  }
  if(action==='scroll'){
    state.clear?.();
    const prior=state.scroll;state.scroll=null;
    const repeat=text==='again'||text==='more';
    if(repeat){
      if(!prior||Date.now()-prior.when>30000)return fail('Say scroll up or scroll down first.');
      text=prior.direction;
    }
    const el=document.elementFromPoint(innerWidth/2,innerHeight/2);
    let area=el;
    while(area&&!(area.scrollHeight>area.clientHeight+2&&/auto|scroll/.test(getComputedStyle(area).overflowY)))area=area.parentElement;
    area=area||document.scrollingElement;
    if(repeat&&area!==prior.area)return fail('The scroll area changed. Say a direction.');
    const old=area.scrollTop;
    const distance=area.clientHeight*(repeat ? .34 : .77);
    const next={up:old-distance,down:old+distance,top:0,bottom:area.scrollHeight}[text];
    if(!Number.isFinite(next))return fail('Say scroll up or scroll down.');
    area.scrollTo({top:next,behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'instant':'smooth'});
    await wait(200);
    if(Math.abs(old-area.scrollTop)<=1)return fail('There’s no more to scroll in that direction.');
    if(text==='up'||text==='down')state.scroll={area,direction:text,when:Date.now()};
    return done('Scrolled '+text+'.');
  }
  const links='a[href]',controls='button,[role=button],[role=tab],summary';
  const eligible=el=>visible(el)&&(el.matches(links+','+controls)||editor(el));
  const choices=()=>[...document.querySelectorAll(links+','+controls+',input,textarea,[contenteditable]')].filter(eligible);
  if(action==='show'){
    state.clear?.();
    const items=choices().slice(0,50);
    if(!items.length)return fail('No visible controls found.');
    const layer=document.createElement('div');
    layer.style.cssText='position:fixed;inset:0;pointer-events:none;z-index:2147483647';
    layer.setAttribute('aria-hidden','true');
    const root=layer.attachShadow({mode:'closed'});
    state.choices=items.map((el,i)=>{
      const n=document.createElement('span'),r=el.getBoundingClientRect();
      n.textContent=String(i+1);
      n.style.cssText='position:absolute;background:#164dcb;color:white;border:1px solid white;border-radius:6px;padding:2px 6px;font:bold 13px/16px system-ui;box-shadow:0 1px 4px #0008';
      n.style.left=Math.min(innerWidth-32,Math.max(0,r.left-6))+'px';
      n.style.top=Math.min(innerHeight-22,Math.max(0,r.top-9))+'px';
      root.append(n);
      return {el,name:label(el),href:el.href};
    });
    document.documentElement.append(layer);
    state.overlay=layer;state.clear=clear;state.timer=setTimeout(clear,30000);
    window.addEventListener('scroll',clear,true);
    window.addEventListener('resize',clear);
    return done('Say click number, then the number you want.');
  }
  if(action!=='select'&&action!=='point')return fail('Unknown page command.');
  const name=normalized(text).replace(/^number /,'');
  const words='zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty'.split(' ');
  const number=/^\d+$/.test(name)?Number(name):words.indexOf(name);
  let el;
  if(number>=0){
    const item=state.choices?.[number-1];
    if(!item||!eligible(item.el)||item.href!==item.el.href||item.name!==label(item.el))return fail('Show numbers again. The page may have changed.');
    el=item.el;
  }else{
    const matches=choices().filter(item=>name&&normalized(label(item))===name);
    if(matches.length!==1)return fail('Say show numbers to choose a visible control.');
    el=matches[0];
  }
  state.pointer?.cancel();
  if(action==='point'){
    state.pointer=el.animate([{outline:'3px solid #16cbff',outlineOffset:'3px'},{outline:'3px solid #3176ff',outlineOffset:'3px'}],{duration:3500});
    return done('Highlighted on the page.');
  }
  state.clear?.();
  if(editor(el)){el.focus();return document.activeElement===el?done('Ready for dictation.'):fail('Click the message box first.')}
  // Never press a form button or follow an external, download, or action link.
  const danger=/send|submit|buy|pay|delete|remove|order|confirm|transfer|publish|subscribe|approve|sign.?out|log.?out|checkout|unsubscribe|save|purchase|accept|allow|install|share|post\b/i;
  const nav=el.matches(links)&&el.origin===location.origin&&!el.hasAttribute('download')&&!el.target;
  const menu=el.matches('summary,button[type=button][aria-expanded],[role=tab]')&&!el.closest('form');
  if((nav||menu)&&!danger.test(label(el)+' '+(el.href||''))&&!el.closest('form')){
    el.click();return done('Selected.');
  }
  el.focus();
  return done('I highlighted the control. Click it yourself to continue.');
}
