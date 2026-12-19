function wakePhrase(line){
  const m=line.trim().match(/^hey[\s,.:!?-]+(?:jarvis|jarvuis|jarves|jarvice|jar vis|jar vice|jar viz)\b[\s,.:!?-]*(.*)$/i);
  return m?m[1]:null;
}
// Chrome can split an app name into several *final* results. Use the same
// boundaries for a tap on the orb and for hands-free commands.
function commandBoundary(text){
  const words=text.trim().replace(/[\s,.:!?-]+$/,'').replace(/^(?:(?:can|could|would|will) you )?(?:please )?/i,'');
  if(!words||/^(?:open|start|launch|go to)(?: the)?(?: you| u)?$/i.test(words))return 'partial';
  if(/^(?:type|dictate)$/i.test(words))return 'prompt';
  if(/^(?:and|then|focus|select|click|point to|highlight|change that to|correct that to|(?:(?:and|then) )?read(?: out)?(?: the| my| this)?(?: last| latest)?)$/i.test(words))return 'partial';
  if(/^(?:focus|click|select) .+ (?:and|then) (?:type|dictate|enter)$/i.test(words))return 'field';
  if(/^(?:focus|click|select) .+ (?:and|then)$/i.test(words)||
     /^(?:open|launch|go to) (?:you\s*tube|google|wikipedia|(?:google )?maps)[.,]? (?:and|then)(?: search(?: for)?| look up| find)?$/i.test(words))return 'partial';
  if(window.Jarvis?.isDictation(words))return 'dictation';
  if(/^(?:focus|click|select) .+/i.test(words)||
    (window.chrome?.runtime?.id&&/^(?:open|launch|go to) (?:you\s*tube|google|wikipedia|(?:google )?maps)$/i.test(words)))return 'compound';
  return 'complete';
}
function wakeController({bridge,language,onReady,onWake,onFailure,onRetry=()=>{},onListening=()=>{},onPartial=()=>{},once=false,literal=false,allowed=()=>!document.hidden}){
  let token=0,recognition=null,active=false,again,watchdog,expiry,settle,continuation;
  function stop(){
    clearTimeout(again);clearTimeout(watchdog);clearTimeout(expiry);clearTimeout(settle);clearTimeout(continuation);++token;
    if(active&&bridge)bridge.stopWaiting();
    active=false;
    if(recognition){const rec=recognition;recognition=null;try{rec.abort()}catch{}}
  }
  function finish(id,reason,cmd='',cued=false){
    if(token!==id||!active)return;
    stop();
    if(!allowed())return;
    if(reason==='heard')onWake(cmd,cued);
    else onFailure(reason);
  }
  if(bridge)window.jarvisWake=(id,state,command='')=>{
    if(token!==id||!active)return;
    if(state==='ready')onReady();else finish(id,state,command);
  };
  function start(){
    if(active||!allowed())return;
    active=true;
    const id=++token;
    if(bridge){
      try{bridge.waitForHey(id)}catch{finish(id,'error')}
      return;
    }
    const Recognizer=window.SpeechRecognition||window.webkitSpeechRecognition;
    if(!Recognizer){finish(id,'unsupported');return}
    let failures=0,local=false,prefix='',pending=null,until=0;
    function expire(){
      if(id!==token||!active)return;
      clearTimeout(continuation);
      const waiting=pending!==null;
      prefix='';pending=null;
      if(once){finish(id,'no-match');return}
      if(waiting&&recognition&&allowed())onReady();
    }
    function limit(ms){
      clearTimeout(expiry);until=Date.now()+ms;
      expiry=setTimeout(expire,ms);
    }
    // Chrome can finalize the wake phrase and the request in different rows
    // or events. Keep the same microphone session until a command arrives.
    function accept(line){
      if(!line)return;
      if(Date.now()>=until&&(prefix||pending!==null)){expire();if(!active)return}
      const armed=pending!==null;
      let command=literal?null:wakePhrase(line);
      if(!armed&&command===null&&prefix)command=wakePhrase(prefix+' '+line);
      prefix='';
      if(!armed&&command===null){
        if(!literal&&/^hey[\s,.:!?-]*$/i.test(line)){prefix='hey';limit(2500);return}
        if(!once)return;
        command=line;
      }
      clearTimeout(continuation);
      const control=wakePhrase(line)??line;
      if((armed||literal)&&/^(?:stop|stop listening)[.!?]?$/i.test(control)){finish(id,'heard','stop',true);return}
      if((armed||literal)&&/^(?:cancel|never mind|nevermind)[.!?]?$/i.test(control)){
        if(once)finish(id,'heard','cancel');else expire();
        return;
      }
      const dictating=pending&&['prompt','field','dictation'].includes(commandBoundary(pending));
      if(command===null||dictating)command=(pending+' '+line).trim();
      const boundary=literal?'dictation':commandBoundary(command);
      if(boundary!=='complete'){
        // Chrome may finalize the first half of a sentence separately.
        // Preserve punctuation inside the draft, and wait for quiet before
        // sending the complete instruction to the extension exactly once.
        pending=boundary==='dictation'?command:command.replace(/[\s,.:!?-]+$/,'');
        if(!armed)onListening();
        if(pending)onPartial(pending,boundary==='prompt'||boundary==='field');
        // Incomplete commands never run on timeout. Reset the window after
        // each fragment, including "focus" / "search" / "and type".
        limit(8000);
        if(boundary==='partial'||boundary==='field')return;
        continuation=setTimeout(()=>{
          if(token===id&&active&&pending)finish(id,'heard',pending,true);
        },boundary==='dictation'?2100:boundary==='compound'?2600:6000);
        return;
      }
      finish(id,'heard',command,armed);
    }
    function retry(reason){
      if(id!==token||!active)return;
      clearTimeout(watchdog);clearTimeout(again);clearTimeout(settle);
      const prev=recognition;recognition=null;
      try{prev?.abort()}catch{}
      if(++failures>3){finish(id,reason);return}
      onRetry(reason);
      again=setTimeout(begin,650*2**(failures-1));
    }
    function begin(){
      if(id!==token||!active||!allowed())return;
      try{
        const rec=recognition=new Recognizer();
        const current=()=>rec===recognition&&id===token&&active;
        let started=Date.now();
        rec.lang=language();rec.continuous=true;rec.interimResults=true;
        if(local)rec.processLocally=true;
        watchdog=setTimeout(()=>{if(current())retry('busy')},10000);
        rec.onstart=()=>{if(current()){clearTimeout(watchdog);started=Date.now();if(pending===null)onReady();else onListening(true)}};
        rec.onspeechstart=()=>{
          if(!current()||pending===null)return;
          // The next word can start before Chrome supplies even an interim
          // transcript. Never open a tab over a continuing utterance.
          clearTimeout(continuation);clearTimeout(settle);limit(8000);
        };
        rec.onresult=e=>{
          if(!current()||!allowed())return;
          clearTimeout(settle);
          let interim='';
          for(let i=e.resultIndex;i<e.results.length&&current();i++){
            const row=e.results[i];
            if(!row[0])continue;
            if(row.isFinal===false){interim+=' '+row[0].transcript;continue}
            failures=0;accept(row[0].transcript.trim());
          }
          if(!current()||!interim.trim())return;
          // Some continuous recognizers delay finalization through silence.
          // Ask for a final result, never dispatch the interim transcript.
          const phrase=prefix+' '+interim;
          const draft=pending===null?(wakePhrase(phrase)??(once?interim.trim():null)):(pending+interim).trim();
          if(pending!==null){
            clearTimeout(continuation);limit(8000);
          }
          if(!draft)return;
          onPartial(draft);
          const boundary=literal?'dictation':commandBoundary(draft);
          if(boundary!=='complete'&&boundary!=='dictation')return;
          settle=setTimeout(()=>{
            if(!current()||!allowed())return;
            watchdog=setTimeout(()=>{if(current())retry('busy')},4000);
            try{rec.stop()}catch{retry('busy')}
          },boundary==='dictation'?2600:1450);
        };
        rec.onerror=e=>{
          if(!current())return;
          if(once&&e.error!=='no-speech'&&e.error!=='language-not-supported'){finish(id,e.error);return}
          if(e.error==='no-speech'){rec.onend();return}
          if(local&&e.error==='language-not-supported'){local=false;retry(e.error);return}
          if(['network','audio-capture','aborted','busy'].includes(e.error)){retry(e.error);return}
          finish(id,e.error);
        };
        rec.onend=()=>{
          if(!current())return;
          if(once&&pending===null&&!prefix){finish(id,'no-speech');return}
          if(Date.now()-started<1200&&pending===null){retry('busy');return}
          clearTimeout(watchdog);clearTimeout(settle);recognition=null;failures=0;
          again=setTimeout(begin,pending===null?250:80);
        };
        rec.start();
      }catch(e){if(e.name==='NotAllowedError')finish(id,'not-allowed');else retry('busy')}
    }
    // Use only a language pack already present on the device. Never initiate downloads.
    if(!once&&typeof Recognizer.available==='function'){
      let selected=false;
      const choose=value=>{
        if(selected||!active||id!==token)return;
        selected=true;clearTimeout(again);local=value==='available';begin();
      };
      again=setTimeout(()=>choose(null),800);
      try{Recognizer.available({langs:[language()],processLocally:true}).then(choose,()=>choose(null))}
      catch{choose(null)}
    }else begin();
  }
  return {start,stop,get active(){return active}};
}
