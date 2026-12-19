'use strict';
importScripts('page.js');

const assistant=chrome.runtime.getURL('index.html');
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const error=message=>({ok:false,message});
const selectTab=()=>error('Choose the JARVIS extension on the page you want to control.');
const allowed=new Set(['scroll','show','hide','select','point','type','correctDraft','readPage','readMore','overview','readSelection','media']);
const targetFor=({tabId,documentId})=>({tabId,documentIds:[documentId]});
const runInTab=async(target,action,text='',field='')=>{
  const [frame]=await chrome.scripting.executeScript({target,func:pageAction,args:[action,text,field]});
  if(!frame?.result)throw new Error('Page unavailable');
  return frame;
};
async function detach(){
  const {target}=await chrome.storage.session.get('target');
  if(!target)return;
  await chrome.storage.session.remove('target');
  await chrome.action.setBadgeText({tabId:target.tabId,text:''}).catch(()=>{});
  await runInTab(targetFor(target),'detach').catch(()=>{});
}
async function attach(tabId,documentId){
  await detach();
  await chrome.storage.session.set({target:{tabId,documentId}});
  await chrome.action.setBadgeText({tabId,text:'ON'});
}
async function assistantTab(tab){
  const [context]=await chrome.runtime.getContexts({contextTypes:['TAB'],documentUrls:[assistant],windowIds:[tab.windowId]});
  return context?.tabId;
}
async function openAssistant(tab){
  const existing=await assistantTab(tab);
  if(existing!==undefined)return chrome.tabs.update(existing,{active:true});
  return chrome.tabs.create({url:assistant,windowId:tab.windowId});
}
chrome.action.onClicked.addListener(async tab=>{
  if(!tab.url?.startsWith('https://')||tab.url.startsWith('https://jarvis-pavanxml.netlify.app/')){
    await openAssistant(tab);return;
  }
  const {target}=await chrome.storage.session.get('target');
  if(target?.tabId===tab.id){await detach();return}
  try{
    const frame=await runInTab({tabId:tab.id},'connect');
    if(!frame.result.ok)throw new Error('Unsupported page');
    await attach(tab.id,frame.documentId);
    if(await assistantTab(tab)===undefined)await openAssistant(tab);
  }catch{await chrome.action.setBadgeText({tabId:tab.id,text:'!'}).catch(()=>{})}
});
async function dropTarget(tabId){
  const {target}=await chrome.storage.session.get('target');
  if(target?.tabId===tabId)await detach();
}
chrome.tabs.onRemoved.addListener(dropTarget);
// Drop the connection on a new document, even on the same website.
chrome.tabs.onUpdated.addListener(async(id,change)=>{
  if(change.status!=='complete')return;
  const {target}=await chrome.storage.session.get('target');
  if(target?.tabId===id){
    try{await runInTab(targetFor(target),'connect')}
    catch{await dropTarget(id)}
  }
});

async function command({action,text='',field=''},sender){
  if(typeof field!=='string'||field.length>140)return error('Choose a shorter field name.');
  if(typeof text!=='string'||text.length>2000||/[\x00-\x1f\x7f\u2028\u2029]/.test(text))
    return error('Use one line of up to 2,000 characters.');
  if(action==='openSite'){
    const url=new URL(text);
    if(url.protocol!=='https:'||url.username||url.password||!url.hostname.includes('.'))return error('Choose a secure website.');
    await chrome.tabs.create({windowId:sender.tab.windowId,url:url.href,active:true});
    return {ok:true,message:'Opened in a new tab.'};
  }
  if(action==='switchTab'){
    if(!['previous','next'].includes(text))return error('Choose next or previous.');
    const tabs=await chrome.tabs.query({windowId:sender.tab.windowId});
    const index=tabs.findIndex(t=>t.active);
    if(index<0||tabs.length===1)return error('There is no other tab.');
    const next=tabs[(index+(text==='next'?1:-1)+tabs.length)%tabs.length];
    await chrome.tabs.update(next.id,{active:true});
    return {ok:true,message:'Switched tabs.'};
  }
  if(action==='disconnect'){await detach();return {ok:true,message:'Tab disconnected.'}}
  if(!allowed.has(action))return error('Unsupported command.');
  const {target}=await chrome.storage.session.get('target');
  if(!target)return selectTab();
  const current=await chrome.tabs.get(target.tabId);
  if(current.windowId!==sender.tab.windowId)return selectTab();
  if(!current.active){
    const source=await chrome.tabs.get(sender.tab.id);
    if(!source.active)return selectTab();
    await chrome.tabs.update(target.tabId,{active:true});
    await sleep(120);
  }
  return (await runInTab(targetFor(target),action,text,field)).result;
}
let working=false;
chrome.runtime.onMessage.addListener((msg,sender,reply)=>{
  if(!sender.tab||sender.frameId!==0||sender.id!==chrome.runtime.id)return;
  if(msg.action==='switch'&&sender.url==='https://jarvis-pavanxml.netlify.app/'){
    assistantTab(sender.tab).then(id=>id===undefined?
      chrome.tabs.update(sender.tab.id,{url:assistant}):chrome.tabs.update(id,{active:true}));
    return;
  }
  if(sender.url!==assistant)return;
  if(working){reply(error('Finish the current action first.'));return}
  working=true;
  command(msg,sender).then(reply,()=>reply(selectTab())).finally(()=>{working=false});
  return true;
});
