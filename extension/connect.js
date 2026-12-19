// The hosted app can open the packaged voice UI, but cannot issue privileged
// commands, inspect other tabs, or obtain their text.
const tools=document.querySelector('footer .tools');
if(tools&&location.pathname==='/'){
  const button=document.createElement('button');
  button.type='button';
  button.textContent='Tab controls';
  button.title='Switch to JARVIS with Chrome tab controls';
  button.addEventListener('click',event=>{
    if(event.isTrusted)chrome.runtime.sendMessage({action:'switch'});
  });
  tools.append(button);
}
