/* Shared by the browser and the Android app. All routing is local. */
(function(root){
  'use strict';
  const apps = [
    ['YouTube','www.youtube.com','you tube|you too|u tube|youtube.com|www.youtube.com'],['WhatsApp','web.whatsapp.com','whats app|what s app|what sap|whats up'],
    ['Google','google.com','google search'],['Spotify','open.spotify.com'],['Maps','maps.google.com','google maps|map'],
    ['Gmail','mail.google.com','google mail|g mail'],['Instagram','instagram.com','insta'],['Facebook','facebook.com','face book'],
    ['Gemini','gemini.google.com'],['LinkedIn','linkedin.com','linked in'],
    ['Netflix','netflix.com'],['Prime Video','primevideo.com','amazon prime video'],['Amazon','amazon.com'],['Flipkart','flipkart.com'],
    ['Telegram','web.telegram.org'],['X','x.com','twitter'],['Reddit','reddit.com'],['Snapchat','web.snapchat.com','snap chat'],
    ['GitHub','github.com','git hub'],['Google Drive','drive.google.com','drive'],['Google Photos','photos.google.com','photos'],
    ['Calendar','calendar.google.com','google calendar'],['Google Meet','meet.google.com','meet'],['Teams','teams.microsoft.com','microsoft teams'],
    ['Outlook','outlook.live.com'],['Discord','discord.com'],['Zoom','zoom.us'],['Slack','slack.com'],
    ['Wikipedia','en.wikipedia.org'],['YouTube Music','music.youtube.com','you tube music'],['Play Store','play.google.com','google play store'],
    ['Calculator','','calc']
  ].map(([name,host,aliases])=>({name,url:host?'https://'+host+'/':'',aliases:aliases?aliases.split('|'):[]}));
  const key=s=>s.toLowerCase().normalize('NFKC').replace(/[^\p{L}\p{N}]+/gu,'');
  function match(name,list){
    const needle=key(name);
    if(!needle) return;
    return list.find(a=>key(a.name)===needle || a.aliases?.some(s=>key(s)===needle));
  }
  function appURL(raw){
    try{
      const u=new URL(raw.trim());
      if(u.protocol!=='https:' || u.username || u.password || !u.hostname.includes('.')) return '';
      return u.href;
    }catch{ return ''; }
  }
  function whatsapp(text,recipient=''){
    const digits=recipient.replace(/[\s()+.-]/g,'');
    if(recipient.trim() && (!/^[+]?[0-9 ()-]+$/.test(recipient.trim()) || !/^[1-9]\d{6,14}$/.test(digits))) return '';
    return 'https://wa.me/'+digits+'?text='+encodeURIComponent(text.trim());
  }
  // Split the instruction from the dictation before app matching or online
  // lookups. The text after "type" is data, even if it sounds like a command.
  const correction=/^(?:change|correct|replace) (?:that|(?:my |the )?(?:last )?draft) (?:to|with)[\s,:]+(.+)$/i;
  function pageCommand(phrase){
    const edit=phrase.match(correction);
    if(edit)return {type:'page',action:'correctDraft',text:edit[1].trim()};
    const field=phrase.match(/^(?:focus|select|click) (?:the )?(.+?) (?:and |then )(?:type|dictate|enter)[\s,:]+(.+)$/i);
    if(field)return {type:'page',action:'type',field:field[1],text:field[2].trim()};
    const line=phrase.replace(/[.!?]+$/,'').trim();
    const scroll=line.match(/^(?:scroll|move)(?: the page)? (?:to (?:the )?)?(up|down|top|bottom)$/i);
    if(scroll)return {type:'page',action:'scroll',text:scroll[1].toLowerCase()};
    if(/^(?:again|scroll again|a little more|a bit more|scroll more)$/i.test(line))return {type:'page',action:'scroll',text:'more'};
    const read=line.replace(/^(?:and|then)[,\s]+(?:please )?/i,'');
    if(/^(?:repeat (?:that|your answer)|say that again|read (?:out )?(?:the |my |your )?(?:last |latest )?(?:answer|reply|response)(?: aloud| out loud)?)$/i.test(read))
      return {type:'repeat'};
    if(/^read (?:out )?(?:the |my )?(?:last|latest) application$/i.test(read))return {type:'clarifyReply'};
    if(/^(?:what(?:'s|’s| is) on (?:this|the) (?:page|screen)|describe (?:this|the) page|page overview)$/i.test(read))return {type:'page',action:'overview'};
    if(/^read (?:this|the|current) (?:page|article|screen)(?: aloud| out loud)?$/i.test(read))return {type:'page',action:'readPage'};
    if(/^(?:continue reading|keep reading|read (?:the )?next (?:part|section))$/i.test(read))return {type:'page',action:'readMore'};
    const point=line.match(/^(?:highlight|point (?:at|to)) (?:the )?(.+)$/i);
    if(point)return {type:'page',action:'point',text:point[1]};
    const tab=line.match(/^(?:switch to |go to )?(?:the )?(next|previous) tab$/i);
    if(tab)return {type:'page',action:'switchTab',text:tab[1].toLowerCase()};
    const media=line.match(/^(pause|resume|play|mute|unmute) (?:the |this )?(?:video|audio|music|player)$/i);
    if(media)return {type:'page',action:'media',text:media[1].toLowerCase().replace('resume','play')};
    if(/^read (?:the |my )?(?:selected text|selection)(?: aloud)?$/i.test(line))return {type:'page',action:'readSelection'};
    if(/^(?:stop (?:page|tab) control|disconnect (?:this |the )?tab)$/i.test(line))return {type:'page',action:'disconnect'};
    if(/^(?:show|hide)(?: the)? numbers$/i.test(line))return {type:'page',action:/^show/i.test(line)?'show':'hide'};
    const target=line.match(/^(?:click|select|focus)(?: on)? (.+)$/i);
    if(target)return {type:'page',action:'select',text:target[1]};
    if(/^(?:type|dictate)$/i.test(line))return {type:'page',action:'type',text:''};
    const type=phrase.match(/^(?:type a reply saying|type|dictate|reply with)[\s,:]+([\s\S]+)$/i);
    if(type)return {type:'page',action:'type',text:type[1].trim()};
  }
  function draft(raw){
    let msg=raw.replace(/^(?:open\s+)?(?:send\s+|write\s+|compose\s+|type\s+)?(?:a\s+)?(?:new\s+)?(?:message\s+(?:on|in|via)\s+)?what[’']?s?\s*(?:app|sap)\b[\s,:-]*(?:and\s+)?/i,'');
    if (msg===raw){
      const suffix=raw.match(/^(?:send|write|type|message|text|say|share)\s+(.+?)\s+(?:in|on|via|using|to)\s+what[’']?s?\s*app[.!?]?$/i);
      if(!suffix) return null;
      msg=suffix[1];
    }
    msg=msg.replace(/^(?:send|write|type|compose|draft|say|text|dictate)\b\s*/i,'').replace(/^(?:a\s+)?(?:new\s+)?(?:message|text|chat|draft)\b[\s,:-]*/i,'');
    let recipient='',contact='';
    const who=msg.match(/^to\s+(.+?)(?:\s+(?:and\s+)?(?:say(?:ing)?|write|type|that\s+says|message|text|send)\s+|[:,]\s*|$)([\s\S]*)/i);
    if (who) {
      const num=who[1].match(/^([+\d][\d\s()-]{5,}\d)(?:\s+(.+))?$/);
      if(num) {recipient=num[1]; msg=who[2]||num[2]||'';}
      else {contact=who[1];msg=who[2];}
    }
    return {type:'draft',text:msg.replace(/^(?:saying|that says)\s+/i,'').trim(),recipient,contact};
  }
  // Speech services may return either digits or words for the same number.
  const numbers='zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen'.split(' ');
  const tens='twenty thirty forty fifty sixty seventy eighty ninety'.split(' ');
  function digits(text){
    return text.replace(/\b(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?\b/g,match=>{
      const [ten,unit]=match.split(/[ -]/);
      return String((tens.indexOf(ten)+2)*10+(unit?numbers.indexOf(unit):0));
    }).replace(/\b[a-z]+\b/g,w=>numbers.includes(w)?String(numbers.indexOf(w)):w);
  }
  const units=[
    ['distance',1,'m','meter','metre'],['distance',1000,'km','kilometer','kilometre'],
    ['distance',1609.344,'mi','mile'],['distance',.3048,'ft','foot','feet'],
    ['distance',.0254,'in','inch','inches'],['distance',.01,'cm','centimeter','centimetre'],
    ['weight',1,'kg','kilogram','kilo'],['weight',.001,'g','gram'],['weight',.45359237,'lb','pound'],
    ['time',1,'second'],['time',60,'minute'],['time',3600,'hour'],['time',86400,'day']
  ];
  function convert(line){
    const m=digits(line).match(/^(?:convert |what is |what's )?(-?\d+(?:\.\d+)?)\s*(?:degrees? )?([a-z]+) (?:to|in|into) (?:degrees? )?([a-z]+)$/);
    if(!m)return;
    const n=Number(m[1]),from=m[2],to=m[3];
    if(!Number.isFinite(n)||Math.abs(n)>1e12)return;
    const format=value=>Number(value.toFixed(5))+' '+to;
    if(/^(c|celsius)$/.test(from)&&/^(f|fahrenheit)$/.test(to))return format(n*1.8+32);
    if(/^(f|fahrenheit)$/.test(from)&&/^(c|celsius)$/.test(to))return format((n-32)/1.8);
    const lookup=unit=>units.find(row=>row.slice(2).some(name=>unit===name||unit===name+'s'));
    const a=lookup(from),b=lookup(to);
    if(a&&b&&a[0]===b[0])return format(n*a[1]/b[1]);
  }
  const zones={
    'Asia/Kolkata':['india','mumbai','delhi','new delhi','bengaluru','bangalore','kolkata','hyderabad','chennai'],
    'Europe/London':['london','uk'], 'America/New_York':['new york','new york city'],
    'America/Los_Angeles':['san francisco','los angeles'], 'America/Chicago':['chicago'],
    'Asia/Tokyo':['tokyo','japan'],'Asia/Dubai':['dubai'],'Asia/Singapore':['singapore'],
    'Europe/Paris':['paris'],'Australia/Sydney':['sydney'],'UTC':['utc','gmt']
  };
  // A small arithmetic grammar. No user-entered expression is executed as code.
  function calculate(input){
    const s=digits(input.toLowerCase()).replace(/−/g,'-').replace(/\b(?:times|multiplied by|into|x)\b|×/g,'*')
      .replace(/\bdivided by\b|÷/g,'/').replace(/\bplus\b/g,'+').replace(/\bminus\b/g,'-')
      .replace(/(\d+(?:\.\d+)?)\s*(?:percent|%)\s+of\s+/g,'$1/100*').trim();
    if(s.length>140||!/[+\-*/]/.test(s)||/[^\d+\-*/.()\s]/.test(s)) return;
    const tokens=s.match(/\d+(?:\.\d*)?|\.\d+|[^\s]/g);let i=0;
    function part(){
      const t=tokens[i++];
      if(t==='('){const v=expr();if(tokens[i++]!==')')throw Error();return v;}
      if(t==='-'||t==='+')return (t==='-'?-1:1)*part();
      if(!Number.isFinite(Number(t)))throw Error();
      return Number(t);
    }
    function product(){let v=part();while(['*','/'].includes(tokens[i]))v=tokens[i++]==='*'?v*part():v/part();return v;}
    function expr(){let v=product();while(['+','-'].includes(tokens[i]))v=tokens[i++]==='+'?v+product():v-product();return v;}
    try{const v=expr();if(i===tokens.length)return Number.isFinite(v)?String(Number(v.toPrecision(13))):'That has no finite answer.';}catch{}
  }
  function parse(input,extra=[],now=new Date()){
    const raw=input.trim();
    let phrase=raw.replace(/^(?:(?:hey|hi|hello|okay|ok)\b[,\s.!-]*)?(?:jarvis assistant|jarvis|jarvuis|jarves)\b[,\s.!:-]*/i,'')
      .replace(/^(?:hey|hi|hello)\b[,\s.!-]+(?=(?:open|launch|start|play|what|tell|show|search|send|write|type|whats|google|youtube)\b)/i,'')
      .replace(/^(?:(?:can|could|would|will) you\s+)?(?:please\s+)?/i,'');
    const plain=phrase.toLowerCase().replace(/[?.!,]+$/,'').trim().replace(/\s+please$/,'');
    const answer=text=>({type:'answer',text});
    if(/^(?:good morning|morning briefing|start my day)$/.test(plain))return {type:'briefing'};
    const memo=phrase.match(/^(?:take a note|make a note|remember that|note down)[, :]+(.+)$/i);
    if(memo)return {type:'note',text:memo[1].trim()};
    if(/^(?:read|show)(?: me)? (?:my |the )?(?:last |latest )?note$/.test(plain))return {type:'readNote'};
    if(/^(?:show|read|read out|what is on|what['’]s on) (?:my |the )?shopping list$|^shopping list$/.test(plain))return {type:'shopping'};
    const item=plain.match(/^(add|remove) (.+?) (to|from) (?:my |the )?shopping list$/);
    if(item&&(item[1]==='add')===(item[3]==='to'))return {type:'shopping',action:item[1],text:item[2].trim()};
    if(/^(?:answer (?:the )?call|(?:call|dial|find contact|show contact) .+)$/.test(plain))return {type:'androidPhone'};
    if(!plain || /^(hey|hi|hello|good (afternoon|evening))$/.test(plain))return answer('Hello! How can I help?');
    if (/^(stop|cancel|stop listening|go to sleep|turn off)$/.test(plain))return {type:'stop'};
    const opening=/^(?:(?:open|launch|start|go to|show me|load|find)\s+)(?:the\s+)?(.+?)(?:\s+app)?$/i.exec(plain);
    const target=opening?opening[1]:plain;
    if(/^(?:my |all )?apps$|^(app list|shortcuts)$/.test(target))return {type:'apps'};
    if(/^(?:help|commands|what can you do|show commands)$/.test(plain))return {type:'help'};
    if(/^(?:your |jarvis )?settings$/.test(target)&&!match(target,extra)?.native)return {type:'settings'};
    const appQuery=target.match(/^search (?:for )?(?:the )?(.+?)(?: app)?$/i);
    const appName=appQuery?appQuery[1]:target;
    const app=match(appName,extra)||match(appName,apps);
    if(app)return {type:'open',app};
    const prompt=pageCommand(phrase);
    if(prompt?.field||prompt?.action==='correctDraft')return prompt;
    const message=draft(phrase);if(message)return message;
    if(prompt)return prompt;
    if(/^(?:who are you|what(?:['’]s| is) your name)$/.test(plain))return answer('I’m JARVIS, your voice assistant.');
    if(/^(how are you|how are you doing)$/.test(plain))return answer('I’m ready to help. What would you like to do?');
    if(/^(thanks|thank you)( jarvis)?$/.test(plain))return answer('You’re welcome!');
    if(/^(good morning|good afternoon|good evening)$/.test(plain))return answer(phrase+'!');
    if(/^(?:tell me a joke|make me laugh|joke)$/.test(plain)){
      const jokes=['Why did the bicycle fall over? It was two tired.','What do clouds wear under their clothes? Thunderwear.','Why was the math book sad? It had too many problems.'];
      return answer(jokes[Math.floor(Math.random()*jokes.length)]);
    }
    if(/^(?:flip|toss) (?:a |the )?coin$/.test(plain))return answer(Math.random()<.5?'Heads':'Tails');
    if(/^(?:roll )?(?:a )?(?:die|dice)$/.test(plain))return answer('You rolled a '+(1+Math.floor(Math.random()*6))+'.');
    if(/^(?:cancel|stop|dismiss|clear) (?:my |the )?timer$/.test(plain))return {type:'cancelTimer'};
    const timer=plain.match(/^(?:set |start )?(?:a )?(?:timer (?:for )?)?(\d+|one|two|three|four|five|six|seven|eight|nine|ten|fifteen|twenty|thirty)[ -](seconds?|minutes?|hours?)(?: timer)?$/);
    if(timer&&plain.includes('timer')){
      const n=Number(timer[1])||({one:1,two:2,three:3,four:4,five:5,six:6,seven:7,eight:8,nine:9,ten:10,fifteen:15,twenty:20,thirty:30})[timer[1]];
      const unit=timer[2].replace(/s$/,'');
      const seconds=n*({second:1,minute:60,hour:3600})[unit];
      if(!seconds||seconds>86400)return answer('Choose a timer between one second and 24 hours.');
      return {type:'timer',seconds,text:n+' '+unit+(n===1?'':'s')};
    }
    const short=plain.replace(/^(?:tell me |show me )?(?:what(?:['’]s| is)? |give me |tell me |show me )?(?:the )?(?:current |local )?/,'')
      .replace(/ (?:please|right now|now|today)$/,'');
    if(/^(?:time|time is it|time it is|time is it in my city)$/.test(short))
      return answer(now.toLocaleTimeString('en-US',{hour:'numeric',minute:'2-digit'}));
    const place=short.match(/^time(?: is it)? in (.+)$/)?.[1];
    const timeZone=place&&Object.keys(zones).find(k=>zones[k].includes(place));
    if(timeZone)return answer(now.toLocaleTimeString('en-US',{timeZone,hour:'numeric',minute:'2-digit'})+' in '+place.replace(/\b\w/g,c=>c.toUpperCase()));
    const conversion=convert(plain);
    if(conversion!==undefined)return answer(conversion);
    if(/^(?:date|day|day is it|today['’]?s date|date is it|day is|day of the week is it)$/.test(short))
      return answer(now.toLocaleDateString('en-US',{weekday:'long',month:'long',day:'numeric',year:'numeric'}));
    const value=calculate(plain.replace(/^(?:calculate|what is|what's|solve|how much is)\s+/,''));
    if(value!==undefined)return answer(value);
    const search=(name,url)=>({type:'open',app:{name,url}});
    const site=phrase.match(/^(?:open|launch|go to) (you\s*tube|google|wikipedia|maps|google maps)[.,]? (?:and |then )?(?:search(?: for)?|look up|find) (.+)$/i);
    if(site){
      const map={youtube:['YouTube','https://www.youtube.com/results?search_query='],google:['Google','https://www.google.com/search?q='],wikipedia:['Wikipedia','https://en.wikipedia.org/wiki/Special:Search?search='],maps:['Maps','https://www.google.com/maps/search/?api=1&query=']};
      const [name,base]=map[key(site[1]).replace('googlemaps','maps')];
      return search(name,base+encodeURIComponent(site[2]));
    }
    if(/^(?:(?:what(?:['’]s| is) (?:the )?|show (?:me )?(?:the )?)?(?:weather|forecast)(?: (?:in|for) .{1,64}| today| tomorrow)?|(?:show (?:me )?)?(?:the )?(?:latest |today['’]s )?news)$/.test(plain))
      return search('Google','https://www.google.com/search?q='+encodeURIComponent(plain));
    let q=phrase.match(/^(?:search (?:on )?you\s*tube(?: for)?|you\s*tube(?: search)?|play) (.+?)(?: on youtube)?$/i);
    if(q)return search('YouTube','https://www.youtube.com/results?search_query='+encodeURIComponent(q[1]));
    q=phrase.match(/^(?:directions to|navigate to|(?:google )?maps(?: for)?) (.+)$/i);
    if(q)return search('Maps','https://www.google.com/maps/search/?api=1&query='+encodeURIComponent(q[1]));
    q=phrase.match(/^(?:search (?:on )?wikipedia(?: for)?|wikipedia) (.+)$/i);
    if(q)return search('Wikipedia','https://en.wikipedia.org/wiki/Special:Search?search='+encodeURIComponent(q[1]));
    q=phrase.match(/^(?:google|search(?: (?:on )?google)?(?: for)?|look up) (.+)$/i);
    if(q)return search('Google','https://www.google.com/search?q='+encodeURIComponent(q[1]));
    if(opening)return {type:'unknown',name:target};
    return {type:'question',text:phrase};
  }
  // Used only after an explicit instruction to type. Let complete,
  // unrelated commands run immediately, without a dictation delay.
  function isDictation(text){
    return correction.test(text)||/^(?:focus|select|click) .+ (?:and |then )(?:type|dictate|enter) |^(?:open|launch|go to) (?:you\s*tube|google|wikipedia|(?:google )?maps)[.,]? (?:and |then )?(?:search|look up|find) /i.test(text)||/^(?:type|dictate|reply with)[\s,:]+\S/i.test(text);
  }
  root.Jarvis={apps,parse,appURL,whatsapp,calculate,key,match,isDictation};
})(globalThis);
