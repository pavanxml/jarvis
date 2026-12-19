// Offline browser regression. Never use the system clipboard or a real
// microphone and never navigate to the actual recipient.
const {chromium}=require(process.env.PLAYWRIGHT_CORE||'playwright-core');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const assert=require('node:assert/strict');
(async()=>{
  const browser=await chromium.launch({headless:true,args:['--disable-gpu']});
  try{
    const folder=process.argv[2]||'public';
    const home=pathToFileURL(path.resolve(folder,'index.html')).href;
    for(const [width,height] of [[1366,720],[360,640],[390,844]]){
      const page=await browser.newPage({viewport:{width,height},reducedMotion:'reduce'});
      await page.addInitScript(()=>{
        window.SpeechRecognition=class{
          start(){window.rec=this}
          stop(){}
          abort(){}
        };
        Object.defineProperty(navigator,'clipboard',{value:{writeText:async s=>{window.copied=s}}});
        window.open=()=>({location:{replace:url=>{window.destination=url}}});
      });
      await page.goto(home);
      await page.locator('#sound').click();
      await page.locator('#orb').click();
      const say=text=>page.evaluate(s=>window.rec.onresult({results:[[{transcript:s}]],resultIndex:0}),text);
      await say('Hey Jarvis, type Explain how to grow flowers!');
      await page.getByText('Dictated text',{exact:true}).waitFor();
      assert(!await page.evaluate(()=>window.copied||window.destination));
      await page.getByText('Copy text',{exact:true}).click();
      assert.deepEqual(await page.evaluate(()=>[window.copied,!!window.destination]),['Explain how to grow flowers!',false]);
      assert.equal(await page.locator('textarea').inputValue(),'Explain how to grow flowers!');
      assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth&&document.querySelector('#modal').getBoundingClientRect().right<=innerWidth));
      await page.locator('#close').click();
      await page.locator('#orb').click();
      await say('What is 12 times 4');
      await page.getByText('48',{exact:true}).waitFor();
      await page.locator('#orb').click();
      await say('Read the last reply');
      await page.getByText('Last JARVIS answer',{exact:true}).waitFor();
      console.log('PASS '+width+'x'+height+' web draft, review and reply');
      await page.close();
    }
  }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
