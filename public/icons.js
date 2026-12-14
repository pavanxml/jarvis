const shapes={
 sound:'M11 4 5 9H2v6h3l6 5V4Zm4.5 4a6 6 0 0 1 0 8M18 4a10 10 0 0 1 0 16',
 mute:'M11 4 5 9H2v6h3l6 5V4Zm5 5 6 6m0-6-6 6',
 mic:'M9 5a3 3 0 0 1 6 0v7a3 3 0 0 1-6 0zM5 11v1a7 7 0 0 0 14 0v-1M12 19v3',
 stop:'M6 6h12v12H6z',
 wave:'M2 10v4m4-8v12m4-15v18m4-14v10m4-12v14m4-10v6',
 send:'M5 12h14m-6-6 6 6-6 6',
 grid:'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
 settings:'m9.4 4.3.8-2h3.6l.8 2 1.9.9 2.2-.7 2.5 2.8-1.1 2.2.4 1.6 1.6 1.5-1 3.6-2.3.3-1.4 1.5v2.2l-3.5 1.5-1.9-1.6h-1.7l-1.9 1-3.1-2 .3-2.3-1.1-1.6-2.3-.7-.3-3.7 2-1.2.8-1.7-.6-2.1 3-2.3 2 .9z M15.6 12a3.6 3.6 0 1 1-7.2 0 3.6 3.6 0 1 1 7.2 0',
 install:'M12 3v12m-5-5 5 5 5-5M4 15v4a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-4',
 close:'M6 6l12 12M18 6 6 18',
 shuffle:'M21 11A9 9 0 0 0 5 6L3 9m0-6v6h6M3 13a9 9 0 0 0 16 5l2-3m0 6v-6h-6',
 help:'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M9 9a3 3 0 1 1 4 2.8Q12 12.2 12 14m0 3h.01',
 globe:'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M2 12h20M12 2q-9 10 0 20 9-10 0-20',
 arrow:'M6 18 18 6M6 6h12v12'
};
const brands={
 youtube:'<rect width="24" height="17" rx="5" y="3.5" fill="#ff203c"/><path d="M10 8v8l7-4z" fill="white"/>',
 whatsapp:'<path fill="#24dc74" d="M12 1a10.9 10.9 0 1 1-5.3 20.5L1 23l1.5-5.6A10.9 10.9 0 0 1 12 1"/><path fill="#fff" d="M7.5 6.2c.3-.3 1.5-.4 1.7.2l1.1 2.5c.2.5-.5 1.1-1 1.7-.4.6 1.9 3.2 4 3.9.6.3 1.3-1.5 1.8-1.5.3 0 2 .8 2.7 1.2.8.4.1 2-.6 2.6-1 .9-2.6 1.2-5.9-.7-3.1-1.7-7.7-6.7-3.8-9.9"/>',
 google:'<path fill="#4285f4" d="M22.7 12.25q0-1.23-.2-2.25H12v4.3h6a5.25 5.25 0 0 1-2.25 3.4v2.8h3.64c2.1-1.96 3.31-4.76 3.31-8.25"/> <path fill="#34a853" d="M12 23c2.98 0 5.5-1 7.39-2.5l-3.64-2.8a6.7 6.7 0 0 1-10-3.5H2v2.9A11 11 0 0 0 12 23"/><path fill="#fbbc05" d="M5.75 14.2a7 7 0 0 1 0-4.4V6.9H2a11.4 11.4 0 0 0 0 10.2z"/><path fill="#ea4335" d="M12 1A11 11 0 0 0 2 6.9l3.75 2.9A6.65 6.65 0 0 1 12 5.4c1.7 0 3.25.6 4.4 1.7L19.6 4A10.93 10.93 0 0 0 12 1"/>',
 spotify:'<circle fill="#1ed760" cx="12" cy="12" r="11"/><path stroke="#101727" stroke-linecap="round" stroke-width="1.8" d="M5.5 8.5Q13 6 19 10 M6 12q6-2 12 1.5 M7 15.3q5-1.6 10 1.2" fill="none"/>'
};
function icon(id,size=21){
  const svg=document.createElementNS('http://www.w3.org/2000/svg','svg');
  svg.setAttribute('viewBox','0 0 24 24');svg.setAttribute('width',size);svg.setAttribute('height',size);
  svg.setAttribute('aria-hidden','true');
  svg.innerHTML=brands[id]||'<path stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" fill="none" d="'+shapes[id]+'"/>';
  return svg;
}
document.querySelectorAll('[data-icon]').forEach(e=>e.prepend(icon(e.dataset.icon,e.id==='hands'?24:19)));
