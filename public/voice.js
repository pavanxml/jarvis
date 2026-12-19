function voiceController({bridge,language,sound,onText,onError,onListening,onSpeaking,onPartial}){
  const Recognizer=window.SpeechRecognition||window.webkitSpeechRecognition;
  let current=null, speechId=0, speechTimer, speaking=false, lastSpeechDone=null;
  const messages={
    'not-allowed':'Allow microphone access for JARVIS in settings, then try again.',
    'service-not-allowed':'Voice input is blocked on this device. Try Chrome.',
    'audio-capture':'Check that a microphone is connected and available, then try again.',
    'no-speech':'No speech detected. Choose Try again and speak when Listening appears.',
    'no-match':'I couldn’t understand that. Try again or check Voice language in Settings.',
    'network':'Voice recognition couldn’t connect. Check your connection, then try again.',
    'language-not-supported':'Try a different voice language in Settings.',
    'busy':'The microphone is busy. Try again in a moment.',
    'unsupported':'Speech recognition isn’t available here. Try Chrome.',
    'aborted':'Listening stopped. Tap the mic to try again.'
  };
  function stop(){
    const item=current;
    if(!item)return;
    current=null;clearTimeout(item.timer);
    try{if(bridge)bridge.cancelListen();else item.rec?.abort()}catch{}
  }
  function finish(id,error,text){
    if(!current||id!==current.id)return;
    clearTimeout(current.timer);current=null;
    if(!text?.trim())onError(messages[error]||messages['no-speech'],error);
    else onText(text.trim());
  }
  let sequence=0;
  function start({command=false,literal=false}={}){
    if(current||document.hidden)return;
    silence();
    const id=++sequence;
    const item=current={id};
    onListening();
    item.timer=setTimeout(()=>{if(current===item){stop();onError(messages['no-speech'],'no-speech')}},25000);
    if(bridge){
      try{bridge.listen(id,language())}catch{finish(id,'unsupported')}
      return;
    }
    if(!Recognizer){finish(id,'unsupported');return}
    // A single command may span several Chrome speech segments. Plain
    // dictation (including a prompt requested by JARVIS) remains literal.
    if(command||literal){
      const listener=wakeController({
        once:true,literal,language,onPartial,onReady:()=>{},
        onWake:text=>finish(id,null,text),onFailure:error=>finish(id,error)
      });
      item.rec={abort:listener.stop};
      listener.start();
      return;
    }
    try{
      const rec=item.rec=new Recognizer();
      rec.lang=language();rec.continuous=false;rec.interimResults=true;rec.maxAlternatives=1;
      rec.onresult=e=>{
        if(current!==item)return;
        const row=e.results[e.resultIndex];
        if(!row?.[0])return;
        if(row.isFinal===false){onPartial(row[0].transcript);return}
        finish(id,null,row[0].transcript);
        try{rec.stop()}catch{}
      };
      rec.onerror=e=>finish(id,e.error);
      rec.onend=()=>finish(id,'no-speech');
      rec.start();
    }catch(e){finish(id,e.name==='NotAllowedError'?'not-allowed':'busy')}
  }
  function silence(){
    ++speechId;lastSpeechDone=null;clearTimeout(speechTimer);
    if(speaking){
      speaking=false;
      if(bridge)bridge.silence();else window.speechSynthesis?.cancel();
    }
  }
  function spoken(id,error){
    if(id!==speechId||!speaking)return;
    clearTimeout(speechTimer);speaking=false;
    const next=lastSpeechDone;lastSpeechDone=null;
    next?.(error);
  }
  function speak(text,done){
    silence();
    if(!sound()||(!bridge&&(!window.speechSynthesis||!window.SpeechSynthesisUtterance))){done?.();return}
    const id=speechId;
    speaking=true;lastSpeechDone=done;onSpeaking();
    speechTimer=setTimeout(()=>{if(speechId===id){silence();done?.('timeout')}},Math.min(95000,5500+text.length*120));
    try{
      if(bridge){bridge.speak(id,text,language());return}
      // Short, sequential utterances avoid losing the end of a long answer.
      // A cancelled utterance must never start the next one.
      let remaining=text.trim();
      function next(){
        if(id!==speechId||!speaking)return;
        if(!remaining){spoken(id);return}
        const head=remaining.slice(0,160);
        let end=head.length;
        if(remaining.length>end){
          const sentence=Math.max(head.lastIndexOf('. '),head.lastIndexOf('? '),head.lastIndexOf('! '));
          if(sentence>40)end=sentence+1;
          else if(head.lastIndexOf(' ')>0)end=head.lastIndexOf(' ');
        }
        try{
          const u=new SpeechSynthesisUtterance(remaining.slice(0,end));
          remaining=remaining.slice(end).trimStart();
          u.lang=language();u.rate=1;
          u.onend=next;u.onerror=()=>spoken(id,'playback');
          window.speechSynthesis.speak(u);
        }catch{spoken(id,'playback')}
      }
      next();
    }catch{spoken(id,'playback')}
  }
  function bindNative(){
    if(!bridge)return;
    window.jarvisVoice=(id,error,text)=>finish(id,error,text);
    window.jarvisSpoken=spoken;
  }
  bindNative();
  return {start,stop,speak,silence,bindNative,get listening(){return !!current},get speaking(){return speaking}};
}
