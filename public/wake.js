function wakePhrase(line){
  const m=line.trim().match(/^hey[\s,.:!?-]+(?:jarvis|jarvuis|jarves|jarvice|jar vis|jar vice|jar viz)\b[\s,.:!?-]*(.*)$/i);
  return m?m[1]:null;
}
function wakeController({bridge,language,onReady,onWake,onFailure,onRetry=()=>{},onListening=()=>{},allowed=()=>!document.hidden}){
  let token=0,recognition=null,active=false,again,watchdog,expiry,settle;
  function stop(){
    clearTimeout(again);clearTimeout(watchdog);clearTimeout(expiry);clearTimeout(settle);++token;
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
      const waiting=pending!==null;
      prefix='';pending=null;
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
      if(Date.now()>=until&&(prefix||pending!==null))expire();
      const armed=pending!==null;
      let command=wakePhrase(line);
      if(!armed&&command===null&&prefix)command=wakePhrase(prefix+' '+line);
      prefix='';
      if(!armed&&command===null){
        if(/^hey[\s,.:!?-]*$/i.test(line)){prefix='hey';limit(1800)}
        return;
      }
      if(command===null)command=(pending+' '+line).trim();
      if(!command||/^(?:open|start|launch)(?: you| u)?[.,!?]?$/i.test(command)){
        pending=command.replace(/[.,!?]$/,'');
        if(!armed){limit(8000);onListening()}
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
          const draft=pending===null?wakePhrase(phrase):(pending+interim).trim();
          if(!draft||/^(open|start|launch)( you| u)?[.,!?]?$/i.test(draft))return;
          settle=setTimeout(()=>{
            if(!current()||!allowed())return;
            watchdog=setTimeout(()=>{if(current())retry('busy')},4000);
            try{rec.stop()}catch{retry('busy')}
          },1450);
        };
        rec.onerror=e=>{
          if(!current())return;
          if(e.error==='no-speech'){rec.onend();return}
          if(local&&e.error==='language-not-supported'){local=false;retry(e.error);return}
          if(['network','audio-capture','aborted','busy'].includes(e.error)){retry(e.error);return}
          finish(id,e.error);
        };
        rec.onend=()=>{
          if(!current())return;
          if(Date.now()-started<1200&&pending===null){retry('busy');return}
          clearTimeout(watchdog);clearTimeout(settle);recognition=null;failures=0;
          again=setTimeout(begin,pending===null?250:80);
        };
        rec.start();
      }catch(e){if(e.name==='NotAllowedError')finish(id,'not-allowed');else retry('busy')}
    }
    // Use only a language pack already present on the device. Never initiate downloads.
    if(typeof Recognizer.available==='function'){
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
