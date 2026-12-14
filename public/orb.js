(() => {
  const canvas=document.querySelector('#wave'), c=canvas.getContext('2d');
  if(!c)return;
  const tau=Math.PI*2, motion=matchMedia('(prefers-reduced-motion: reduce)');
  let w,h,r,time=0,previous=0,lastMode='',frame=0;
  let seed=878;
  function random(){seed=(seed*16807)%2147483647;return seed/2147483647}
  const dust=Array.from({length:700},()=>[random(),random(),random(),random()]);
  function resize(){
    const ratio=Math.min(devicePixelRatio||1,2);
    w=canvas.clientWidth;h=canvas.clientHeight;r=Math.min(w*.277,h*.333);
    canvas.width=w*ratio;canvas.height=h*ratio;
    c.setTransform(ratio,0,0,ratio,0,0);lastMode='';
  }
  new ResizeObserver(resize).observe(canvas);
  function circle(x,y,r){c.beginPath();c.arc(x,y,r,0,tau)}
  function paint(t,mode){
    const hot=mode==='listen'||mode==='busy', speaking=mode==='speak';
    c.clearRect(0,0,w,h);
    c.save();c.translate(w/2,h/2);
    const size=r*(1+Math.sin(t*1.5)*.015+(hot||speaking?.038:0));
    if(size<1){c.restore();return}
    c.scale(size,size);
    const edge=w/size/2;
    const aura=c.createRadialGradient(0,0,0,0,0,2.6);
    aura.addColorStop(0,'#1863ffc9');aura.addColorStop(.37,'#164dca78');aura.addColorStop(.48,'#11409c43');aura.addColorStop(1,'#0f388b00');
    c.fillStyle=aura;c.fillRect(-3,-2,6,4);
    // Tapered audio bars
    for(const sign of [-1,1]){
      const start=1.26, end=Math.min(4.5,edge+.2);
      for(let i=0,x=start;x<end;x+=Math.max(4.8/size,.042),i++){
        const u=(x-start)/(end-start),env=Math.pow(1-u,.98);
        const beat=.58+.36*Math.cos(i*.48-t*1.9)+.18*Math.sin(i*.24+t);
        const b=.009+env*(.1+.24*beat)*(.19+.81*dust[i][0])*(hot||speaking?1.65:.78);
        c.strokeStyle=sign===-1?'#54cfff':'#928aff';c.globalAlpha=(.18+.62*env)*Math.min(1,env*4);
        c.lineWidth=1.65/size;c.lineCap='round';c.beginPath();c.moveTo(sign*x,-b);c.lineTo(sign*x,b);c.stroke();
      }
    }
    for(let i=0;i<dust.length;i++){
      const [a,b,f,v]=dust[i],theta=a*tau+t*.023*(f+.1);
      const d=1.02+b*b*2.55;
      c.globalAlpha=(.15+.65*v)*(.7+.3*Math.cos(t*2+20*f))/d;
      c.fillStyle=i%3?'#6bbaff':'#c8c7ff';
      circle(Math.cos(theta)*d,Math.sin(theta)*d,(.25+.9*f)/size);c.fill();
    }
    c.globalAlpha=1;
    const rim=c.createLinearGradient(-1,-.35,1,.52);
    rim.addColorStop(0,'#42efff');rim.addColorStop(.35,'#268cff');rim.addColorStop(.6,'#394fff');rim.addColorStop(.91,'#a566ff');rim.addColorStop(1,'#dfadff');
    c.strokeStyle=rim;
    for(let k=0;k<2;k++){
      c.lineWidth=.75/size;c.globalAlpha=.22-k*.1;circle(0,0,1.10+.09*k);c.stroke();
    }
    for(let i=0;i<140;i++){
      const a=i/140*tau+t*.016;
      const x=Math.cos(a),y=Math.sin(a),d=i%7?1.13:1.16;
      c.globalAlpha=i%7?.24:.73;c.beginPath();c.moveTo(1.115*x,1.115*y);c.lineTo(d*x,d*y);c.stroke();
    }
    c.globalAlpha=1;
    const fill=c.createRadialGradient(-.05,-.18,.04,0,0,1.03);
    fill.addColorStop(0,'#040925');fill.addColorStop(.52,'#081346');fill.addColorStop(.82,'#0d2582');fill.addColorStop(1,'#214adb');
    c.fillStyle=fill;circle(0,0,.97);c.fill();
    c.globalCompositeOperation='lighter';
    for(let i=0;i<5;i++){
      c.globalAlpha=.08;c.lineWidth=.013*(i+1);circle(0,0,.962+.012*Math.cos(i+t));c.stroke();
    }
    c.fillStyle=rim;
    // Twisting ribbons on the sphere. The front and rear surfaces move independently.
    for(let j=0;j<3;j++){
      c.rotate(j===0?-.32:j===1?1.05:1.24);
      const n=j===0?54:32;
      for(let i=0;i<n;i++){
        const q=i/(n-1),lat=(q-.5)*Math.PI, yy=Math.sin(lat),xx=Math.cos(lat);
        c.lineWidth=(i%7===0?1.05:.68)/size;
        c.globalAlpha=(j?.24:.52)*(.64+.36*Math.sin(i*1.2+t*.5))+.055;
        c.beginPath();
        for(let k=0;k<=100;k++){
          const a=k*tau/100, x=Math.cos(a)*xx,z=Math.sin(a)*xx;
          const spin=.65*Math.sin(2.8*x+t*.59+j*1.8)+.38*Math.sin(3.2*yy+t*.73)+.38*Math.cos(t*.41);
          const y=yy*Math.cos(spin)+z*Math.sin(spin);
          const bloat=.958+.033*Math.sin(5*yy+4*x+t+j)+.024*Math.sin(z*5-x*3-t*.76);
          if(!k)c.moveTo(x*bloat,y*bloat);else c.lineTo(x*bloat,y*bloat);
        }
        c.stroke();
      }
    }
    c.globalAlpha=.55;
    for(let i=0;i<dust.length;i++){
      let [a,b,f]=dust[i], d=Math.sqrt(b)*.99;
      circle(Math.cos(a*tau+.08*t)*d,Math.sin(a*tau+.08*t)*d,(.24+.64*f)/size);c.fill();
    }
    c.restore();
  }
  function draw(now){
    const mode=document.body.dataset.mode||'ready';
    if(lastMode!==mode||(!motion.matches&&now-previous>=(mode==='ready'||mode==='off'||mode==='waiting'?50:32))){
      time+=Math.min(now-previous,80)*.001*(mode==='ready'||mode==='off'||mode==='waiting'?.7:1.7);
      previous=now;lastMode=mode;paint(motion.matches?1:time,mode);
    }
    frame=requestAnimationFrame(draw);
  }
  document.addEventListener('visibilitychange',()=>{cancelAnimationFrame(frame);if(!document.hidden)draw(performance.now())});
  resize();draw(performance.now());
})();
