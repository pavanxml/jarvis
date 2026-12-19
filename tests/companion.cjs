// Local Chromium profile with a loopback page. Simulate the toolbar gesture
// only in this test copy, where the host permission is loopback only.
const assert=require('node:assert/strict');
const http=require('node:http'),fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const {chromium}=require(process.env.PLAYWRIGHT_CORE||'playwright-core');
const release=process.env.JARVIS_COMPANION_DIR||require('../package-chrome.cjs');
const fixture=`<!doctype html><html><head><title>Planning</title></head><body style="min-height:3200px">
<div contenteditable="true" class="ProseMirror" role="textbox" aria-label="Message"><p><br></p></div>
<button type="submit" onclick="document.title='sent'">Send</button>
<input type="password" aria-label="Password">
<button aria-expanded="false" type="button" onclick="this.setAttribute('aria-expanded','true')">Options</button>
<input aria-label="Search"><input aria-label="Already filled" value="Keep this text">
<main><h1>Today</h1><p>Open YouTube</p><p hidden>Do not read this.</p><h2>Next week</h2>
<form><p>Never read private form data.</p></form></main></body></html>`;
let loaded=0,requests=[],context;
const server=http.createServer((req,res)=>{
  requests.push(req.url);
  res.setHeader('Content-Type','text/html; charset=utf-8');
  if(req.url==='/jarvis/')return res.end('<footer><div class="tools"></div></footer>');
  if(req.url!=='/'){res.writeHead(404);return res.end()}
  loaded++;
  res.end(fixture);
});
(async()=>{
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const origin='http://127.0.0.1:'+server.address().port;
  const folder=fs.mkdtempSync(path.join(os.tmpdir(),'jarvis-companion-'));
  fs.cpSync(release,folder,{recursive:true});
  for(const name of ['worker.js','manifest.json','page.js','connect.js']){
    const file=path.join(folder,name);
    const base=name==='manifest.json'?'http://127.0.0.1':origin;
    fs.writeFileSync(file,fs.readFileSync(file,'utf8')
      .replace('"manifest_version": 3,','"manifest_version": 3, "host_permissions":["http://127.0.0.1/*"],')
      .replace("chrome.action.onClicked.addListener(async tab=>{","chrome.action.onClicked.addListener(globalThis.testClick=async tab=>{")
      .replace("tab.url?.startsWith('https://')","tab.url?.startsWith('"+origin+"')")
      .replaceAll('https://jarvis-pavanxml.netlify.app',base+'/jarvis')
      .replace("location.protocol!=='https:'","location.origin!=="+JSON.stringify(origin))
      .replace("location.pathname==='/'","location.pathname==='/jarvis/'"));
  }
  context=await chromium.launchPersistentContext('',{
    channel:'chromium',headless:true,
    args:['--disable-extensions-except='+folder,'--load-extension='+folder,'--disable-gpu','--disable-background-networking','--disk-cache-size=1048576','--disable-component-update']
  });
  try{
    console.log('Chromium started');
    context.setDefaultTimeout(60000);
    const worker=context.serviceWorkers()[0]||await context.waitForEvent('serviceworker');
    const home=new URL('index.html',worker.url()).href;
    const ui=await context.newPage();
    ui.on('pageerror',e=>{throw e});
    // Simulate recognition results and collect calls to the speech output.
    // Keep the extension's real wake, parser, worker and page scripts.
    await ui.addInitScript(()=>{
      window.SpeechRecognition=class {
        start(){window.testRecognizer=this;this.onstart?.()}
        stop(){}
        abort(){this.aborted=true}
      };
      window.spoken=[];
      Object.defineProperty(window,'speechSynthesis',{value:{
        cancel(){},
        speak(utterance){window.spoken.push(utterance.text);setTimeout(()=>utterance.onend?.(),10)}
      }});
    });
    await ui.goto(origin+'/jarvis/');
    await ui.getByText('Tab controls').click();
    await ui.waitForURL(home,{waitUntil:'domcontentloaded'});
    await ui.waitForSelector('#wakeToggle');
    console.log('JARVIS companion opened');
    assert.equal(await ui.evaluate(async()=>(await chrome.runtime.getContexts({contextTypes:['TAB'],documentUrls:[chrome.runtime.getURL('index.html')]})).length),1);
    const say=async phrase=>{
      await ui.waitForFunction(()=>window.testRecognizer?.continuous&&!window.testRecognizer.aborted);
      await ui.evaluate(transcript=>window.testRecognizer.onresult({
        resultIndex:0,results:[Object.assign([{transcript}],{isFinal:true})]
      }),phrase);
    };
    const cmd=(action,text='')=>ui.evaluate(msg=>chrome.runtime.sendMessage(msg),{action,text});
    assert.equal((await cmd('scroll','down')).ok,false);
    assert.deepEqual(await ui.evaluate(()=>chrome.runtime.getManifest().host_permissions),['http://127.0.0.1/*']);
    await ui.locator('#wakeToggle').click();
    await ui.getByRole('button',{name:'Listen across tabs',exact:true}).click();
    await ui.getByRole('button',{name:'Enable across tabs',exact:true}).click();
    const hear=phrase=>ui.waitForFunction(s=>window.spoken.includes(s),phrase,{timeout:12000}).catch(async error=>{
      console.log('Expected',phrase,'observed',await ui.evaluate(()=>[window.spoken.slice(-2),document.querySelector('#title').innerText]));
      throw error;
    });
    await say('Hey Jarvis, calculate twenty five times eight');
    await hear('200');
    await say('Hey Jarvis repeat that');
    await ui.waitForFunction(()=>window.spoken.length===2);
    assert.deepEqual(await ui.evaluate(()=>window.spoken),['200','200']);
    assert.equal(loaded,0);
    const target=await context.newPage();
    await target.goto(origin+'/');
    await target.bringToFront();
    const connect=()=>worker.evaluate(async url=>{
      const [tab]=await chrome.tabs.query({active:true,currentWindow:true});
      if(tab.url!==url)throw Error('Fixture must be selected');
      await globalThis.testClick(tab);
    },origin+'/');
    await connect();
    await say('Hey Jarvis, focus');
    await new Promise(resolve=>setTimeout(resolve,2100));
    // Keep speech timing independent of cross-process automation latency.
    await ui.evaluate(async()=>{
      const mic=window.testRecognizer;
      for(const [delay,transcript] of [[0,'Message'],[1100,'and type'],[0,'Meet at the station'],[1300,'at five today.']]){
        await new Promise(resolve=>setTimeout(resolve,delay));
        if(mic.aborted)throw Error('Stopped before the full command arrived');
        mic.onspeechstart();
        mic.onresult({resultIndex:0,results:[Object.assign([{transcript}],{isFinal:true})]});
      }
    });
    await hear('Draft ready. Review it before sending.');
    assert.equal(await target.locator('.ProseMirror').innerText(),'Meet at the station at five today.');
    assert.equal((await cmd('type','do not overwrite')).ok,false);
    await say('Hey Jarvis change that to Meet at six.');
    await hear('Draft corrected.');
    assert.equal(await target.locator('.ProseMirror').innerText(),'Meet at six.');
    await target.locator('.ProseMirror').fill('My own edit');
    assert.equal((await cmd('correctDraft','do not overwrite')).ok,false);
    assert.equal(await target.locator('.ProseMirror').innerText(),'My own edit');
    assert.equal((await cmd('select','Password')).ok,false);
    await say('Hey Jarvis focus Password and type secret');
    await hear('I need one matching text field. Say show numbers to choose one.');
    assert.equal(await target.locator('[type=password]').inputValue(),'');
    await say('Hey Jarvis focus Already filled and type replacement');
    await hear('There is already a draft. I left it untouched.');
    assert.equal(await target.locator('[aria-label="Already filled"]').inputValue(),'Keep this text');
    assert.equal((await cmd('show')).ok,true);
    assert.equal((await cmd('point','number three')).ok,true);
    assert.equal(await target.getByText('Options').getAttribute('aria-expanded'),'false');
    assert.equal((await cmd('select','number three')).ok,true);
    assert.equal(await target.getByText('Options').getAttribute('aria-expanded'),'true');
    await cmd('select','Send');
    assert.equal(await target.title(),'Planning');
    console.log('PASS split dictation, guarded corrections, passwords, guide, menu, no automatic Send.');
    await say('Hey Jarvis, what is on this page?');
    await hear('Planning. Today. Next week');
    await say('Hey Jarvis, read this page');
    await hear('Today\nOpen YouTube\nNext week');
    assert.equal(context.pages().length,3);
    const full=await target.evaluate(()=>{
      const main=document.querySelector('main');
      main.textContent='';
      const p=document.createElement('p');
      p.textContent='The meeting is at five. '.repeat(44)+'End of the report.';
      main.append(p);return p.innerText;
    });
    const start=await ui.evaluate(()=>window.spoken.length);
    await say('Hey Jarvis read this page');
    await say('Hey Jarvis keep reading');
    await ui.waitForFunction(()=>window.spoken.at(-1)?.endsWith('End of the report.'),null,{timeout:12000});
    assert.equal(await ui.evaluate(n=>window.spoken.slice(n).join(' ').replace(/\s+/g,' '),start),full);
    assert.equal((await cmd('readMore')).ok,false);
    assert.equal((await cmd('media','pause')).ok,false);
    // Exercise live DOM media events on a local silent player only.
    await target.evaluate(async()=>{
      const audio=document.createElement('audio');
      const ctx=new AudioContext();
      audio.controls=true;
      audio.srcObject=ctx.createMediaStreamDestination().stream;
      document.body.append(audio);
      await audio.play();
    });
    assert.equal((await cmd('media','pause')).ok,true);
    assert.equal(await target.locator('audio').evaluate(el=>el.paused),true);
    assert.equal((await cmd('media','mute')).ok,true);
    assert.equal(await target.locator('audio').evaluate(el=>el.muted),true);
    assert.equal((await cmd('media','play')).ok,true);
    assert.equal(await target.locator('audio').evaluate(el=>el.paused),false);
    assert.equal((await cmd('scroll','more')).ok,false);
    await say('Hey Jarvis scroll down');
    await hear('Scrolled down.');
    const pos=await target.evaluate(()=>scrollY);
    await say('Hey Jarvis a little more');
    await target.waitForFunction(y=>scrollY>y+80,pos,{timeout:7000});
    await ui.waitForFunction(()=>window.spoken.filter(t=>t==='Scrolled down.').length===2);
    await say('Hey Jarvis previous tab');
    await hear('Switched tabs.');
    await ui.waitForFunction(()=>!document.hidden);
    await say('Hey Jarvis next tab');
    await target.waitForFunction(()=>!document.hidden);
    assert.equal((await cmd('disconnect')).ok,true);
    assert.equal((await cmd('readPage')).ok,false);
    assert.equal((await cmd('type','two\nlines')).ok,false);
    assert.equal((await cmd('openSite','javascript:alert(1)')).ok,false);
    assert.equal(loaded,1);
    assert(!requests.some(url=>url.includes('Meet')||url.includes('station')));
    console.log('PASS JARVIS answers, repeat, page reading and continuation, scroll, follow-up, tabs, disconnect.');
  }finally{await context.close()}
})().catch(error=>{console.error(error);process.exitCode=1}).finally(()=>server.close());
