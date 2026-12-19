'use strict';
(function(){
const EmojiMap={
  you:'👤',youre:'👤',"you're":'👤',someone:'👤',baby:'👤',babe:'👤',girl:'👤',boy:'👤',
  star:'✨',stars:'✨',shine:'✨',shining:'✨',magic:'✨',spark:'✨',glow:'✨',light:'✨',lights:'✨',
  plane:'✈️',fly:'✈️',flying:'✈️',jet:'✈️',flight:'✈️',wings:'✈️',soar:'✈️',
  love:'❤️',loving:'❤️',loved:'❤️',heart:'❤️',hearts:'❤️',adore:'❤️',forever:'❤️',
  broken:'💔',ache:'💔',hurt:'💔',hurts:'💔',pain:'💔',miss:'💔',missing:'💔',alone:'💔',lonely:'💔',
  kiss:'💋',lips:'💋',touch:'💋',hold:'💋',
  fire:'🔥',burn:'🔥',burning:'🔥',flame:'🔥',flames:'🔥',hot:'🔥',heat:'🔥',wild:'🔥',
  night:'🌙',tonight:'🌙',midnight:'🌙',moon:'🌙',dark:'🌙',sleep:'🌙',shadow:'🌙',shadows:'🌙',
  sun:'☀️',sunlight:'☀️',sunny:'☀️',morning:'☀️',dawn:'☀️',daylight:'☀️',summer:'☀️',
  sky:'☁️',skies:'☁️',cloud:'☁️',clouds:'☁️',heaven:'☁️',
  thunder:'⚡',lightning:'⚡',storm:'⚡',electric:'⚡',shock:'⚡',flash:'⚡',
  town:'📍',city:'📍',london:'📍',tokyo:'📍',paris:'📍',world:'📍',home:'📍',street:'📍',roads:'📍',road:'📍',
  car:'🚗',drive:'🚗',driving:'🚗',ride:'🚗',speed:'🚗',fast:'🚗',highway:'🚗',
  music:'🎵',song:'🎵',sing:'🎵',singing:'🎵',dance:'🎵',dancing:'🎵',beat:'🎵',rhythm:'🎵',vibe:'🎵',
  rain:'💧',raining:'💧',tears:'💧',tear:'💧',cry:'💧',crying:'💧',water:'💧',ocean:'💧',sea:'💧',waves:'💧',wave:'💧',
  cold:'❄️',ice:'❄️',frozen:'❄️',freeze:'❄️',snow:'❄️',winter:'❄️',
  time:'⏳',clock:'⏳',wait:'⏳',waiting:'⏳',late:'⏳',slow:'⏳',
  eyes:'👀',eye:'👀',look:'👀',see:'👀',stare:'👀',
  dream:'💭',dreams:'💭',dreaming:'💭',fantasy:'💭',mind:'💭',head:'💭',
  king:'👑',queen:'👑',crown:'👑',royal:'👑',win:'👑',gold:'👑',golden:'👑',
  money:'💎',cash:'💎',rich:'💎',diamond:'💎',diamonds:'💎',
  rose:'🌹',flower:'🌹',flowers:'🌹',bloom:'🌹',petals:'🌹',
  tree:'🌿',trees:'🌿',forest:'🌿',woods:'🌿',leaf:'🌿',leaves:'🌿',branch:'🌿',branches:'🌿',
  angel:'🕊️',heavenly:'🕊️',bless:'🕊️',grace:'🕊️',pray:'🕊️',
  devil:'😈',demon:'😈',sin:'😈',crazy:'😈',danger:'😈',dangerous:'😈',
  ghost:'👻',haunt:'👻',fade:'👻',fading:'👻',gone:'👻',
  smile:'😊',laugh:'😊',happy:'😊',joy:'😊',good:'😊',
  hands:'🙌',hand:'🙌',high:'🙌',up:'🙌',
  wine:'🥂',drink:'🥂',drunk:'🥂',glass:'🥂',party:'🥂',club:'🥂'
};

function wordEmoji(raw){
  if(!raw)return null;
  const k=raw.trim().replace(/^[\s,.'"!?():;]+|[\s,.'"!?():;]+$/g,'').toLowerCase();
  return EmojiMap[k]||null;
}
function decorateLine(text){
  let count=0;
  return (text||'').trim().split(/\s+/).filter(Boolean).map(tok=>{
    const em=count<3?wordEmoji(tok):null;
    if(em){count++;return tok+' '+em;}
    return tok;
  }).join(' ');
}
const Highlights=[
  '#b2ff5d','#85fff5','#6cf6ca','#f7d594','#e9ff9d','#ffed95','#ff703e','#81eaff',
  '#ff83a9','#6af7f4','#ffdd28','#86ffe1','#a4ebff','#e2afff','#ffdc84','#ffb3ce',
  '#ffcc56','#ffda93','#a93024','#a8ff4d','#ffffff','#8dfbff','#84f9ff','#b5ceff','#43ff96'
];
const SkyTop=[
  '#0a0b15','#040513','#11141f','#070b23','#061c1c','#171833','#241323','#071126',
  '#1b0b20','#051334','#ff6545','#050c21','#112942','#0a061c','#302151','#251331',
  '#061817','#100c16','#fff8e4','#070912','#000000','#0c1024','#06233c','#0c1029','#010907'
];
const SkyBot=[
  '#251e45','#151134','#191e30','#24294f','#10473a','#383458','#4f1e2a','#132a47',
  '#401739','#123979','#ffaf30','#15384a','#305273','#301754','#ec6c58','#603754',
  '#20392d','#352437','#f1dfbc','#12162b','#000000','#222044','#12777f','#352550','#042116'
];

const isWeather=s=>s===3||s===7||s===11||s===12||s===13||s===14||s===15||s===16||s===22||s===23||s===24;
const isOriginal=s=>s===0||(s>=2&&s<=5);
// Styles 3 (Constellation) & 4 (Branches) moved to smooth 60fps canvas for zero-blink botanical & orbital motion!
const isScene=s=>s===1||s===3||s===4||s===8||s===9||s===11||s===12||(s>=15&&s<=17)||s===19||(s>=21&&s<=24);
function noise(i){const a=Math.sin(i*79.173+3.2)*43851.967;return a-Math.floor(a)}
function unit(v){return Math.max(0,Math.min(1,v))}
function ease3(v){return 1-Math.pow(1-unit(v),3)}
function rRect(c,x,y,w,h,r){
  if(c.roundRect){c.beginPath();c.roundRect(x,y,w,h,r);return;}
  r=Math.min(r,w/2,h/2);c.beginPath();c.moveTo(x+r,y);c.arcTo(x+w,y,x+w,y+h,r);c.arcTo(x+w,y+h,x,y+h,r);c.arcTo(x,y+h,x,y,r);c.arcTo(x,y,x+w,y,r);c.closePath();
}
function hexToRgb(h){const n=parseInt((h||'#3ce0a1').replace('#',''),16);return [(n>>16)&255,(n>>8)&255,n&255]}
function rgbStr(r,g,b,a=1){return a>=1?`rgb(${r|0},${g|0},${b|0})`:`rgba(${r|0},${g|0},${b|0},${a})`}
function fmtStamp(ms){const s=Math.max(0,Math.floor((ms||0)/1000));return String(Math.floor(s/60)).padStart(2,'0')+':'+String(s%60).padStart(2,'0')}

function drawStarPath(c,x,y,r){
  const d=r*0.26;
  c.beginPath();
  c.moveTo(x,y-r*1.26);c.lineTo(x+d,y-d);c.lineTo(x+r,y);c.lineTo(x+d,y+d);
  c.lineTo(x,y+r*1.26);c.lineTo(x-d,y+d);c.lineTo(x-r,y);c.lineTo(x-d,y-d);
  c.closePath();
}

// Pre-baked 64x64 radial glow sprites cached by hex color -> eliminates GPU gradient allocation lag!
const glowSprites=new Map();
function getGlowSprite(hex){
  const k=(hex||'#ffffff').toLowerCase();
  if(glowSprites.has(k))return glowSprites.get(k);
  if(typeof document==='undefined')return null;
  const cv=document.createElement('canvas');cv.width=64;cv.height=64;
  if(!cv.getContext)return null;
  const g=cv.getContext('2d'),[r,gv,b]=hexToRgb(k);
  const gr=g.createRadialGradient(32,32,0,32,32,32);
  gr.addColorStop(0,rgbStr(r,gv,b,1));
  gr.addColorStop(0.28,rgbStr(r,gv,b,0.52));
  gr.addColorStop(1,rgbStr(r,gv,b,0));
  g.fillStyle=gr;g.fillRect(0,0,64,64);
  if(glowSprites.size>40)glowSprites.clear();
  glowSprites.set(k,cv);
  return cv;
}
function drawGlow(c,x,y,rx,ry,col,alpha){
  if(alpha<=0.01)return;
  const sp=getGlowSprite(col);
  if(sp){
    c.save();c.globalAlpha*=unit(alpha);c.drawImage(sp,x-rx,y-ry,rx*2,ry*2);c.restore();
    return;
  }
  const [r,g,b]=hexToRgb(col);
  c.save();c.translate(x,y);c.scale(rx,ry);
  c.fillStyle=rgbStr(r,g,b,alpha*0.4);c.beginPath();c.arc(0,0,1,0,Math.PI*2);c.fill();c.restore();
}

function buildBackdropGradient(primaryHex,deepHex){
  const [pr,pg,pb]=hexToRgb(primaryHex||'#3ce0a1');
  const [dr,dg,db]=hexToRgb(deepHex||'#17463a');
  const top=`rgb(${Math.max(24,Math.min(145,Math.round(pr*0.58)))},${Math.max(22,Math.min(145,Math.round(pg*0.58)))},${Math.max(28,Math.min(155,Math.round(pb*0.58)))})`;
  const bot=`rgb(${Math.max(12,Math.min(70,Math.round(dr*0.65)))},${Math.max(12,Math.min(70,Math.round(dg*0.65)))},${Math.max(16,Math.min(80,Math.round(db*0.65)))})`;
  return `linear-gradient(115deg, ${top}, ${bot})`;
}

// Matrix rain precomputed offscreen tiles for zero-lag 60fps tiling
let matrixTiles=null;
function ensureMatrixTiles(){
  if(matrixTiles||typeof document==='undefined')return matrixTiles;
  const alpha='0123456789ABCDEF<>/$%+*';
  matrixTiles=[0,1,2].map(layer=>{
    const cv=document.createElement('canvas');
    cv.width=576;cv.height=576;
    if(!cv.getContext)return cv;
    const g=cv.getContext('2d');
    g.font=`bold ${14+layer}px monospace`;
    for(let x=layer*24;x<576;x+=72){
      const y=Math.floor(noise(x*13+layer*97)*576);
      for(let n=0;n<2;n++){
        const len=7+Math.floor(noise(x+n*31+layer)*8);
        for(let j=0;j<len;j++){
          const fade=(len-j)/len;
          g.fillStyle=j===0?'rgba(168,255,213,0.74)':`rgba(15,239,124,${(0.68*fade).toFixed(2)})`;
          const ch=alpha[Math.floor(noise(x*7+j*19+n*53+layer*11)*alpha.length)];
          const top=(y+576+288*n-19*j)%576;
          g.fillText(ch,x,top);
          if(top+18>576)g.fillText(ch,x,top-576);
        }
      }
    }
    return cv;
  });
  return matrixTiles;
}

const trailState={film:null,offsets:[],decoding:false,bitmap:null,shown:-1,loading:false,phrases:null,phrasesKey:''};
function loadTrail(notify){
  if(trailState.film||trailState.loading||typeof fetch!=='function'||typeof createImageBitmap!=='function')return;
  trailState.loading=true;
  fetch('trail.bin').then(r=>r.arrayBuffer()).then(data=>{
    const view=new DataView(data),offs=[];
    for(let p=0;p<data.byteLength;){const l=view.getUint32(p);offs.push([p+4,l]);p+=l+4;}
    if(offs.length===576){trailState.offsets=offs;trailState.film=data;}
  }).catch(()=>{if(notify)notify('Amber Trail unavailable')}).finally(()=>{trailState.loading=false;});
}

function buildTrailPhrases(lines,durationMs){
  const out=[],durS=(durationMs||240000)/1000;
  for(let i=0;i<lines.length;i++){
    const l=lines[i];if(!l||!l.words||l.at==null)continue;
    const start=l.at/1000;
    let end=i+1<lines.length&&lines[i+1].at!=null?lines[i+1].at/1000:durS;
    if(end<=start)end=start+4;
    const tokens=(l.words||'').trim().split(/\s+/).filter(Boolean);if(!tokens.length)continue;
    const when=tokens.map((_,j)=>l.cues&&l.cues[j]?l.cues[j].at/1000:start+(end-start)*0.9*j/tokens.length);
    let first=0;
    while(first<tokens.length){
      let stop=first+1,size=tokens[first].length;
      while(stop<tokens.length&&(size+1+tokens[stop].length<=26||when[stop]<=when[first]+0.12))size+=1+tokens[stop++].length;
      const pWords=tokens.slice(first,stop),pStarts=when.slice(first,stop);
      let split=0;
      if(size>13&&pWords.length>1){
        let best=999,left=0;
        for(let j=1;j<pWords.length;j++){left+=pWords[j-1].length+1;const d=Math.abs(2*left-size-1);if(d<best){best=d;split=j;}}
      }
      out.push({start:first===0?start:when[first],end:stop<tokens.length?when[stop]:end,words:pWords,starts:pStarts,split});
      first=stop;
    }
  }
  return out;
}

// Render Fullscreen Weather / Scene Backdrop Canvas (blazing 60fps via sprite blitting)
function paintFullBackdrop(c,w,h,style,tSec,accentHex,ambientEnabled,matrixBuf){
  c.clearRect(0,0,w,h);
  if(ambientEnabled&&style!==24&&style!==25&&style!==26){
    const ox1=w*(0.24+0.14*Math.sin(tSec*0.42)),oy1=h*(0.28+0.16*Math.cos(tSec*0.33));
    const ox2=w*(0.76+0.14*Math.cos(tSec*0.37)),oy2=h*(0.72+0.16*Math.sin(tSec*0.45));
    drawGlow(c,ox1,oy1,w*0.42,h*0.36,accentHex||'#790B13',0.22);
    drawGlow(c,ox2,oy2,w*0.38,h*0.34,'#ff6080',0.14);
  }

  if(style===7){ // Pouring Raindrop Glass
    const bg=c.createLinearGradient(0,0,0,h);bg.addColorStop(0,'rgba(8,17,32,0.88)');bg.addColorStop(1,'rgba(5,10,20,0.94)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);
    c.lineCap='round';
    for(let r=0;r<54;r++){
      const heavy=r%3===0,cyc=heavy?(0.68+(r%4)*0.08):(0.98+(r%4)*0.11);
      const p=((tSec+r*0.173)%cyc)/cyc,len=heavy?(34+(r%3)*14):(16+(r%3)*8);
      const x=((r*47)%(w+100))-45*p,y=-len-10+p*(h+len+60);
      c.strokeStyle=heavy?'rgba(165,226,255,0.60)':'rgba(165,226,255,0.28)';c.lineWidth=heavy?2:1;
      c.beginPath();c.moveTo(x,y);c.lineTo(x-(heavy?12:7),y+len);c.stroke();
    }
    for(let d=0;d<12;d++){
      const dx=35+((d*97)%Math.max(80,w-70));
      c.strokeStyle='rgba(200,235,255,0.08)';c.lineWidth=1.1;c.beginPath();c.moveTo(dx+4,0);c.lineTo(dx+4,h);c.stroke();
      const cyc=4.2+(d%4)*0.85,p=((tSec+d*0.431)%cyc)/cyc;
      c.fillStyle='rgba(220,248,255,0.58)';c.beginPath();c.ellipse(dx+4,-15+p*(h+30),4.2,5.8,0,0,Math.PI*2);c.fill();
    }
    for(let s=0;s<10;s++){
      const sx=45+((s*119)%Math.max(100,w-90)),sy=h-24-(s%3)*14,cyc=0.95+(s%3)*0.18,p=((tSec+s*0.29)%cyc)/cyc,sc=0.25+p*1.75;
      c.strokeStyle=`rgba(175,235,255,${(0.75*(1-p)).toFixed(2)})`;c.lineWidth=1.2;c.beginPath();c.ellipse(sx,sy,17*sc,5*sc,0,0,Math.PI*2);c.stroke();
    }
  }else if(style===11){ // Aurora Wind + Arctic Pine Silhouette + Breeze Mist
    const bg=c.createLinearGradient(0,0,w*0.25,h);bg.addColorStop(0,'rgba(5,18,28,0.90)');bg.addColorStop(1,'rgba(16,10,34,0.94)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);
    for(let st=0;st<24;st++){
      const sx=24+(st*137)%Math.max(80,w-48),sy=18+(st*79)%Math.max(60,h*0.65);
      c.fillStyle=`rgba(255,255,255,${(0.2+0.65*(0.5+0.5*Math.sin(tSec*2+st))).toFixed(2)})`;
      drawStarPath(c,sx,sy,st%3===0?3.2:1.9);c.fill();
    }
    const cols=[['rgba(70,248,182,0.32)','rgba(155,115,255,0.26)'],['rgba(48,212,245,0.26)','rgba(95,245,195,0.24)'],['rgba(175,110,255,0.22)','rgba(65,210,255,0.20)']];
    for(let cur=0;cur<3;cur++){
      const dy=Math.sin(tSec*(0.9-cur*0.15)+cur*1.2)*22,baseY=h*(0.34+cur*0.16)+dy;
      const gr=c.createLinearGradient(0,0,w,0);gr.addColorStop(0,cols[cur][0]);gr.addColorStop(1,cols[cur][1]);
      c.strokeStyle=gr;c.lineWidth=52+cur*18;
      c.beginPath();c.moveTo(-60,baseY+40);c.bezierCurveTo(w*0.28,baseY-120+cur*35,w*0.66,baseY+130-cur*30,w+60,baseY-25);c.stroke();
    }
    c.strokeStyle='rgba(145,252,220,0.22)';c.lineWidth=1.6;c.lineCap='round';
    for(let wm=0;wm<12;wm++){
      const cyc=2.4+(wm%4)*0.5,p=((tSec+wm*0.317)%cyc)/cyc,wx=((wm*113)%Math.max(100,w-140))-90+260*p,wy=24+(wm*43)%Math.max(60,h*0.7);
      c.beginPath();c.moveTo(wx,wy);c.lineTo(wx+85+(wm%3)*30,wy-8);c.stroke();
    }
  }else if(style===12){ // Snowfall Frost
    const bg=c.createLinearGradient(0,0,0,h);bg.addColorStop(0,'rgba(14,28,52,0.90)');bg.addColorStop(1,'rgba(8,16,32,0.94)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);
    for(let f=0;f<52;f++){
      const near=f%3===0,sz=near?(3.2+(f%3)):(1.3+(f%2)*0.7),cyc=near?(3.4+(f%4)*0.48):(5.2+(f%4)*0.65),p=((tSec+f*0.241)%cyc)/cyc;
      const fx=((f*53)%Math.max(80,w-24))+Math.sin(tSec*(2.1+(f%3)*0.3)+f)*28,fy=-18+p*(h+36);
      c.fillStyle=near?'rgba(240,248,255,0.88)':'rgba(240,248,255,0.49)';
      c.beginPath();c.arc(fx,fy,sz,0,Math.PI*2);c.fill();
    }
  }else if(style===13){ // Thunderstorm Neon
    const bg=c.createLinearGradient(0,0,w*0.1,h);bg.addColorStop(0,'rgba(16,10,32,0.92)');bg.addColorStop(1,'rgba(7,6,18,0.96)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);
    const cycle=tSec%3.6,flashOp=cycle<0.12?0.05+(cycle/0.12)*0.87:(cycle<0.42?0.92-((cycle-0.12)/0.3)*0.80:0.05);
    if(flashOp>0.06)drawGlow(c,w*0.5,h*0.35,w*0.65,h*0.55,'#af8cff',0.38*flashOp);
    [w*0.16,w*0.84].forEach((bx,b)=>{
      const bc=(tSec+b*1.75)%3.6,bop=bc<0.08?0.98:(bc<0.36?0.98-((bc-0.08)/0.28)*0.86:0.04);
      if(bop>0.05){
        c.strokeStyle=`rgba(234,218,255,${bop.toFixed(2)})`;c.lineWidth=3;c.lineJoin='round';
        c.beginPath();c.moveTo(bx,0);c.lineTo(bx-28,h*0.18);c.lineTo(bx+16,h*0.21);c.lineTo(bx-36,h*0.45);c.lineTo(bx+12,h*0.49);c.lineTo(bx-24,h*0.78);c.stroke();
      }
    });
    for(let r=0;r<42;r++){
      const cyc=0.54+(r%4)*0.075,p=((tSec+r*0.149)%cyc)/cyc,rx=((r*49)%(w+100))-68*p,ry=-34+p*(h+60);
      c.strokeStyle='rgba(195,175,255,0.42)';c.lineWidth=1.4;c.beginPath();c.moveTo(rx,ry);c.lineTo(rx-18,ry+34);c.stroke();
    }
  }else if(style===14){ // Golden Sunset
    const bg=c.createLinearGradient(0,0,0,h);bg.addColorStop(0,'rgba(42,14,34,0.91)');bg.addColorStop(0.65,'rgba(175,74,42,0.93)');bg.addColorStop(1,'rgba(232,148,66,0.95)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);
    const sz=Math.min(w,h)*0.48;drawGlow(c,w*0.5,h-sz*0.05,sz*0.55,sz*0.55,'#ffe694',0.62);
    c.save();c.translate(w*0.5,h-sz*0.05);c.rotate(tSec*0.17);c.globalAlpha=0.16;
    for(let ray=0;ray<8;ray++){
      c.save();c.rotate(ray*Math.PI/4);c.fillStyle='rgba(255,236,170,0.45)';
      c.beginPath();c.moveTo(0,0);c.lineTo(-sz*0.14,-sz*1.1);c.lineTo(sz*0.14,-sz*1.1);c.closePath();c.fill();c.restore();
    }
    c.restore();
    for(let cl=0;cl<6;cl++){
      const cw=200+(cl%3)*70,ch=32+(cl%2)*12,cx=((cl*165)%Math.max(200,w-180))+Math.sin(tSec*(0.5+cl*0.08)+cl)*80,cy=36+(cl%4)*(h*0.14);
      c.fillStyle='rgba(255,224,200,0.16)';rRect(c,cx,cy,cw,ch,16);c.fill();
    }
  }else if(style===15){ // Cherry Blossom Wind
    const bg=c.createLinearGradient(0,0,w*0.2,h);bg.addColorStop(0,'rgba(24,15,36,0.90)');bg.addColorStop(1,'rgba(48,22,54,0.94)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);drawGlow(c,w*0.5,h*0.39,w*0.5,h*0.39,'#e5719e',0.32);
    for(let p=0;p<36;p++){
      const near=p%3===0,cyc=near?(4.2+(p%4)*0.55):(6.0+(p%4)*0.7),frac=((tSec+p*0.271)%cyc)/cyc;
      const x=((p*57)%Math.max(100,w-20))-40+180*frac,y=((p*0.61803%1)*h+frac*(h+40))%(h+40)-20,sc=near?1.15:0.78;
      c.save();c.translate(x,y);c.rotate(Math.sin(tSec*2.5+p)*0.55);c.scale(sc,sc);
      c.fillStyle=`rgba(255,${172+(p%3)*20},${206+(p%2)*22},${near?0.86:0.53})`;
      c.beginPath();c.moveTo(0,0);c.bezierCurveTo(5,-6,13,-4,15,1);c.bezierCurveTo(11,6,4,5,0,0);c.fill();c.restore();
    }
  }else if(style===16){ // Fireflies & Embers + Forest Silhouettes (exact Windows depth!)
    const bg=c.createLinearGradient(0,0,0,h);bg.addColorStop(0,'rgba(10,18,16,0.92)');bg.addColorStop(1,'rgba(6,10,9,0.96)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);drawGlow(c,w*0.5,h*0.75,w*0.7,h*0.5,'#306d4e',0.40);
    for(let lvl=0;lvl<2;lvl++){
      c.fillStyle=lvl===0?'rgba(3,26,26,0.42)':'rgba(3,14,17,0.62)';
      for(let n=0;n<38;n++){
        const tx=w*n/37,high=h*(0.06+0.14*(0.5+0.5*Math.sin(n*45+lvl))+0.21*Math.pow(Math.abs(tx/w-0.5)*2,3))*(1-lvl*0.32);
        for(let j=0;j<3;j++){
          const ty=h-high+j*high*0.22,tr=w*(0.011+0.005*j);
          c.beginPath();c.moveTo(tx,ty);c.lineTo(tx-tr,ty+high*0.46);c.lineTo(tx+tr,ty+high*0.46);c.closePath();c.fill();
        }
      }
    }
    for(let e=0;e<42;e++){
      const big=e%4===0,sz=big?16.5:6.5,cyc=4.2+(e%5)*0.85,p=((tSec+e*0.313)%cyc)/cyc;
      const ex=((e*63)%Math.max(80,w-30))+Math.sin(tSec*(1.4+(e%3)*0.3)+e)*26,ey=(h+12)-p*(h+36);
      const op=0.16+0.80*(0.5+0.5*Math.sin(tSec*(2.4+(e%4)*0.4)+e));
      drawGlow(c,ex,ey,sz,sz,'#ffd752',op*0.85);
      c.fillStyle=`rgba(255,241,143,${op.toFixed(2)})`;c.beginPath();c.arc(ex,ey,big?2.4:1.4,0,Math.PI*2);c.fill();
    }
  }else if(style===3){ // Cosmos Backdrop for Constellation
    const bg=c.createLinearGradient(0,0,w*0.3,h);bg.addColorStop(0,'rgba(5,8,22,0.92)');bg.addColorStop(1,'rgba(14,10,32,0.95)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);drawGlow(c,w*0.39,h*0.36,w*0.35,h*0.35,accentHex||'#768dff',0.20);
    for(let st=0;st<36;st++){
      const sx=20+(st*131)%Math.max(80,w-40),sy=16+(st*79)%Math.max(60,h-32);
      c.fillStyle=`rgba(255,255,255,${(0.18+0.72*(0.5+0.5*Math.sin(tSec*(1.8+(st%5)*0.35)+st*0.9))).toFixed(2)})`;
      drawStarPath(c,sx,sy,st%4===0?3.8:2.1);c.fill();
    }
  }else if(style===22){ // Ocean Waves & Mist
    const bg=c.createLinearGradient(0,0,0,h);bg.addColorStop(0,'rgba(8,22,38,0.90)');bg.addColorStop(1,'rgba(6,48,64,0.94)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);drawGlow(c,w*0.78+48,h*0.12+48,54,54,'#dcf5ff',0.58);
    for(let wv=0;wv<3;wv++){
      const dx=Math.sin(tSec*(1.1-wv*0.15)+wv)*55,baseY=h*(0.64+wv*0.11);
      c.save();c.globalAlpha=0.42;c.strokeStyle=`rgba(95,228,245,${(0.56-wv*0.1).toFixed(2)})`;c.lineWidth=18+wv*14;
      c.beginPath();c.moveTo(-120+dx,baseY);c.bezierCurveTo(w*0.25+dx,baseY-36,w*0.65+dx,baseY+38,w+140+dx,baseY-12);c.stroke();c.restore();
    }
  }else if(style===23){ // Meteor Shower
    const bg=c.createLinearGradient(0,0,w*0.3,h);bg.addColorStop(0,'rgba(6,8,24,0.93)');bg.addColorStop(1,'rgba(16,10,38,0.95)');
    c.fillStyle=bg;c.fillRect(0,0,w,h);drawGlow(c,w*0.41,h*0.72,w*0.71,h*0.48,'#513e8b',0.42);
    for(let st=0;st<56;st++){
      c.fillStyle=`rgba(235,245,255,${(0.39+(st%3)*0.19).toFixed(2)})`;
      drawStarPath(c,24+(st*119)%Math.max(80,w-48),20+(st*73)%Math.max(60,h-40),st%4===0?3:1.7);c.fill();
    }
    for(let mt=0;mt<12;mt++){
      const cyc=1.5+(mt%4)*0.32,p=((tSec+mt*0.31)%cyc)/cyc,mx=(mt*0.618%1)*w*1.38+120-p*(w*0.55+120),my=-60+p*(h*1.15+60);
      const gr=c.createLinearGradient(mx,my,mx-68,my+48);gr.addColorStop(0,'rgba(140,225,255,0)');gr.addColorStop(1,`rgba(255,255,255,${(0.95*(1-p)).toFixed(2)})`);
      c.strokeStyle=gr;c.lineWidth=mt%3===0?2.6:1.7;c.lineCap='round';c.beginPath();c.moveTo(mx,my);c.lineTo(mx-68,my+48);c.stroke();
    }
  }else if(style===24){ // Matrix Rain
    c.fillStyle='#000000';c.fillRect(0,0,w,h);
    const tiles=matrixBuf||ensureMatrixTiles();
    if(tiles){[0,1,2].forEach(layer=>{const tile=tiles[layer],yOff=(tSec*(576/(10-layer*2.4)))%576;for(let x=0;x<w;x+=576)for(let y=yOff-576;y<h;y+=576)c.drawImage(tile,x,y);});}
    drawGlow(c,w*0.5,h*0.5,w*0.55,h*0.55,'#010a07',0.65);
  }else if(style===25){
    c.fillStyle='#020203';c.fillRect(0,0,w,h);
  }
}

// 960x420 Artboard Lyrics Scene Engine (includes Constellation 3 & Branches 4 for ZERO-BLINK 60fps sway!)
function ArtboardScene(canvas){
  const W=960,H=420;
  let words=[],cacheKey='',still=null,stillKey='';
  const artImg=typeof Image!=='undefined'?new Image():null;
  let artUrlLoaded='';

  function layoutWords(c,lineObj,nextLine,durationMs,style,fontSize,fontName){
    const text=(lineObj&&lineObj.words||'').trim();
    const nextAt=nextLine&&nextLine.at!=null?nextLine.at:null;
    const key=style+'|'+text+'|'+(lineObj?lineObj.at:0)+'|'+nextAt+'|'+fontSize+'|'+fontName;
    if(key===cacheKey)return;
    cacheKey=key;words=[];
    if(!text)return;
    const parts=text.split(/\s+/).filter(Boolean);
    const start=(lineObj.at||0)/1000;
    let finish=nextAt!=null?nextAt/1000:(durationMs||240000)/1000;
    if(finish<=start)finish=start+4;
    let family='sans-serif',italic=false,upper=false,weight='700',em=84,cx=480,cy=207,span=830,blockH=218,leftAlign=false;
    switch(style){
      case 1: family='sans-serif';blockH=160;span=755;break;
      case 8: cx=651;span=510;leftAlign=true;em=75;blockH=198;break;
      case 9: italic=true;family='Georgia,serif';break;
      case 11: family='Georgia,serif';italic=true;cy=195;break;
      case 12: family='Georgia,serif';upper=true;weight='500';span=714;break;
      case 15: family='Georgia,serif';weight='500';italic=true;span=678;break;
      case 16: family='Georgia,serif';cy=204;span=748;break;
      case 17: family='sans-serif';weight='900';cy=190;blockH=185;break;
      case 19: upper=true;family='sans-serif';cy=162;blockH=180;break;
      case 21: family='sans-serif';weight='900';cx=602;span=608;blockH=180;break;
      case 22: family='Georgia,serif';italic=true;cy=176;blockH=174;break;
      case 23: family='sans-serif';weight='300';upper=true;break;
      case 24: family='monospace';upper=true;break;
    }
    if(fontName&&fontName!=='System Sans')family=fontName;
    c.font=`${italic?'italic ':''}${weight} ${em}px ${family}`;
    const len=finish-start>9.5?6.5:finish-start,gap=em*0.245;
    let total=0;
    for(let i=0;i<parts.length;i++){
      const wStr=upper?parts[i].toUpperCase():parts[i],w=Math.max(c.measureText(wStr).width,8);
      const when=lineObj.cues&&lineObj.cues[i]?lineObj.cues[i].at/1000:start+len*0.88*i/parts.length;
      const wStart=Math.max(i===0?start:words[i-1].start,Math.min(finish,when));
      if(i>0)words[i-1].end=wStart;
      words.push({raw:parts[i],text:wStr,w,h:em*1.04,start:wStart,end:finish,x:0,y:0});
      total+=w+gap;
    }
    words[words.length-1].end=Math.min(finish,words[words.length-1].start+len/words.length);
    const zoom=Math.min(1.44,Math.max(0.68,Math.pow((fontSize||27)/27,0.55)));
    let rows=Math.min(words.length,Math.min(4,Math.max(1,Math.ceil((total-gap)*zoom/(span*1.12)))));
    if(rows>2&&blockH<190)rows=2;
    if(rows>3)rows=3;
    const widths=[],breaks=[];let remain=total,widest=1,k=0;
    for(let r=0;r<rows;r++){
      const ideal=remain/(rows-r);let wRow=0;
      do{wRow+=words[k++].w+gap;}while(k<words.length-(rows-r-1)&&(r===rows-1||wRow+(words[k].w+gap)*0.5<ideal));
      remain-=wRow;widths.push(wRow-gap);breaks.push(k);widest=Math.max(widest,wRow-gap);
    }
    const pitch=em*1.12,scale=Math.min(zoom,Math.min(span/widest,blockH/(pitch*rows))),step=pitch*scale;
    k=0;
    for(let r=0;r<rows;r++){
      let x=cx-(leftAlign?span:widths[r]*scale)*0.5;
      for(;k<breaks[r];k++){
        const wd=words[k];wd.w*=scale;wd.h*=scale;wd.em=em*scale;
        wd.font=`${italic?'italic ':''}${weight} ${wd.em.toFixed(1)}px ${family}`;
        wd.x=x+wd.w*0.5;wd.y=cy+(r-(rows-1)*0.5)*step;x+=wd.w+gap*scale;
      }
    }
    words._meta={cx,span,start,finish};
  }

  function paint(state){
    const c=canvas.getContext('2d');if(!c)return;
    const dpr=typeof window!=='undefined'&&window.devicePixelRatio?Math.min(2,window.devicePixelRatio):1;
    const rw=canvas.clientWidth||480,rh=canvas.clientHeight||210;
    if(canvas.width!==Math.round(rw*dpr)||canvas.height!==Math.round(rh*dpr)){
      canvas.width=Math.round(rw*dpr);canvas.height=Math.round(rh*dpr);
    }
    c.save();c.scale(canvas.width/W,canvas.height/H);
    c.clearRect(0,0,W,H);

    const {style,posMs,durationMs,lines,activeIdx,now,prefs,accentHex,fontName,animated,wallClockSec}=state;
    const t=posMs/1000,animSec=animated?(wallClockSec??t):0;
    if(now&&now.cover&&artImg&&artUrlLoaded!==now.cover){artUrlLoaded=now.cover;artImg.src=now.cover;}

    // Style 26: Exact Amber Trail 24fps
    if(style===26){
      loadTrail();const ts=trailState,frameIdx=Math.floor(Math.max(0,posMs)*24/1000)%576;
      if(ts.film&&!ts.decoding&&frameIdx!==ts.shown&&ts.offsets[frameIdx]){
        const [st,sz]=ts.offsets[frameIdx];ts.decoding=true;
        createImageBitmap(new Blob([new Uint8Array(ts.film,st,sz)],{type:'image/jpeg'})).then(img=>{if(ts.bitmap?.close)ts.bitmap.close();ts.bitmap=img;ts.shown=frameIdx;}).catch(()=>{ts.film=null;}).finally(()=>{ts.decoding=false;});
      }
      if(ts.bitmap){const sc=Math.max(W/576,H/324);c.drawImage(ts.bitmap,(W-576*sc)/2,(H-324*sc)/2,576*sc,324*sc);}
      else{const bg=c.createLinearGradient(0,0,0,H);bg.addColorStop(0,'#211022');bg.addColorStop(1,'#140812');c.fillStyle=bg;c.fillRect(0,0,W,H);}
      const sec=frameIdx/24,cx=0.065*Math.sin(sec*Math.PI*1.75),cy=1.65+0.028*Math.sin(sec*Math.PI*3.5),scF=Math.max(W/1152,H/648),horizon=H*0.5+scF*(-0.03*648+2*Math.sin(sec*Math.PI*0.5)),focal=680*scF;
      for(let i=0;i<39;i++){
        const z=2.6+(((i*7.71+36-sec*1.5)%18)+18)%18,px=W*0.5+(1.12+(i%8)*0.31+0.13*Math.sin(sec*Math.PI*0.5+i))*(i%2===0?1:-1)*focal/z-cx*focal/z,py=horizon+(0.86*Math.cos(i*1.77)+0.21*Math.sin(sec*Math.PI*0.25+i))*focal/z,side=Math.max(0.8,0.031*focal/z);
        c.fillStyle=`rgba(255,244,209,${(0.72*unit((z-2.6)/3)*unit((20.6-z)/4)).toFixed(2)})`;c.fillRect(px,py,side,side);
      }
      const pKey=lines.length+'|'+(lines[0]?.words||'')+'|'+durationMs;
      if(!ts.phrases||ts.phrasesKey!==pKey){ts.phrases=buildTrailPhrases(lines,durationMs);ts.phrasesKey=pKey;}
      let pAct=-1;for(let i=0;i<ts.phrases.length&&ts.phrases[i].start<=t;i++)pAct=i;
      for(let i=Math.min(ts.phrases.length-1,pAct+1);i>=Math.max(0,pAct-1);i--){
        const p=ts.phrases[i],age=t-p.start,rem=p.end-t;if(age<-0.95||rem<-0.52)continue;
        let hi=-1;while(hi+1<p.starts.length&&p.starts[hi+1]<=t)hi++;
        const side=i%2===0?-1:1,depth=Math.max(4.4,5.8+Math.min(1.5,4.2/Math.max(0.1,p.end-p.start))*rem),k=focal/depth,baseline=horizon+Math.min(H*0.32,cy*k);
        let op=unit((age+0.95)*2)*unit((rem+0.52)*2)*(age<0?0.65+0.35*unit(1+age*3):1);if(i<pAct)op*=unit(1-(t-ts.phrases[pAct].start)*3);if(op<=0.02)continue;
        const em=Math.max(14,Math.min(46,k*0.42));c.font=`bold ${em.toFixed(1)}px monospace`;c.textBaseline='bottom';c.textAlign='left';
        const line1=p.split>0?p.words.slice(0,p.split).join(' '):p.words.join(' '),line2=p.split>0?p.words.slice(p.split).join(' '):'';
        const sw=Math.max(c.measureText(line1).width,line2?c.measureText(line2).width:0),px=W*0.5+side*Math.max(sw*0.5+W*0.02,Math.min(1.7*k,W*0.46-sw*0.5))-cx*k;
        const drawPhrase=(yOff,sh)=>{const dr=(tx,ry,idxS)=>{const wR=c.measureText(tx).width;let curX=-wR*0.5;tx.split(' ').forEach((rw,wi)=>{const gi=idxS+wi;c.fillStyle=sh?'rgba(43,12,8,0.72)':(gi===hi?'#fffbe7':gi<hi?'#fff4d1':'#ffbf79');c.fillText(rw,curX,ry);curX+=c.measureText(rw+' ').width;});};dr(line1,line2?-em*1.12+yOff:yOff,0);if(line2)dr(line2,yOff,p.split);};
        c.save();c.globalAlpha=op;c.translate(px,baseline);c.transform(1,side*0.14,0,1,0,0);
        for(let b=0;b<6;b++){c.save();c.globalAlpha=op*(0.20-0.03*b);c.translate(Math.sin(sec*Math.PI+b*2.7)*b*1.6,b*4);c.scale(1,-0.52);drawPhrase(0,false);c.restore();}
        drawPhrase(2,true);drawPhrase(0,false);c.restore();
      }
      c.restore();return;
    }

    if(!lines||!lines.length||activeIdx<0||!lines[activeIdx]){
      // Animated Windows 3-dots even while waiting / instrumental break!
      for(let i=0;i<3;i++){
        const op=0.32+0.68*(0.5+0.5*Math.sin(animSec*4-i*0.9));
        drawGlow(c,440+i*40,210,22,22,accentHex||'#ffffff',op*0.6);
        c.fillStyle=`rgba(255,255,255,${op.toFixed(2)})`;c.beginPath();c.arc(440+i*40,210,7.5,0,Math.PI*2);c.fill();
      }
      c.restore();return;
    }

    const lineObj=lines[activeIdx],nextObj=lines[activeIdx+1],prevObj=lines[activeIdx-1];
    layoutWords(c,lineObj,nextObj,durationMs,style,prefs?.size||27,fontName);
    const meta=words._meta||{cx:480,span:830,start:0,finish:4};
    const light=Highlights[style]||accentHex||'#ffffff';
    let wIdx=-1;for(let i=0;i<words.length&&words[i].start<=t;i++)wIdx=i;

    // STYLE 3: Exact Windows OriginalLyrics.Constellation on 60fps Canvas (ZERO reset/blink!)
    if(style===3){
      const first=Math.max(0,Math.min(words.length-5,wIdx-2));
      const count=Math.min(5,words.length-first);
      const hotWd=words[Math.max(0,wIdx)];
      const popScale=hotWd?1+(1-ease3((t-hotWd.start)/0.21))*-0.14:1;

      // Left Focus Panel (Continuous rotating dashed orbital halo + pulsing diamond star + bold current word)
      c.save();c.translate(128,155);
      c.save();c.rotate(animSec*0.785); // 45 deg/sec continuous!
      const [ar,ag,ab]=hexToRgb(accentHex||'#768dff');
      c.fillStyle=rgbStr(ar,ag,ab,0.22);c.beginPath();c.arc(0,0,46,0,Math.PI*2);c.fill();
      c.strokeStyle='rgba(255,255,255,0.68)';c.lineWidth=2.2;c.setLineDash([7,5]);
      c.beginPath();c.arc(0,0,46,0,Math.PI*2);c.stroke();c.setLineDash([]);
      c.restore();
      const sBeat=0.92+0.28*(0.5+0.5*Math.sin(animSec*3.3));
      drawGlow(c,0,0,38,38,accentHex||'#768dff',0.65);
      c.fillStyle='#ffffff';drawStarPath(c,0,0,22*sBeat);c.fill();
      c.save();c.translate(0,82);c.scale(popScale,popScale);
      c.font='800 38px Georgia,serif';c.textAlign='center';c.textBaseline='middle';
      drawGlow(c,0,0,90,26,accentHex||'#768dff',0.45);
      c.fillStyle='#ffffff';c.fillText(hotWd?hotWd.raw:'',0,0,225);c.restore();
      c.restore();

      // Right Constellation Sky (14 twinkling background stars + 5 floating wave nodes + luminous connecting lines)
      const skyX=260,skyW=W-290;
      for(let i=0;i<14;i++){
        const sx=skyX+20+(i*113+activeIdx*37)%Math.max(140,skyW-30),sy=28+(i*67)%364;
        c.fillStyle=`rgba(255,255,255,${(0.2+0.65*(0.5+0.5*Math.sin(animSec*(1.9+i%4*0.4)+i))).toFixed(2)})`;
        drawStarPath(c,sx,sy,i%3===0?4.5:2.5);c.fill();
      }
      if(count>0){
        const pts=[],step=count>1?(skyW-140)/(count-1):0;
        for(let i=0;i<count;i++){
          const bx=skyX+70+(count>1?step*i:(skyW-140)*0.5);
          const by=H*(i%2===0?0.33:0.67)+Math.sin((first+i)*1.6+activeIdx)*18+Math.sin(animSec*1.8+i*0.9)*6;
          pts.push([bx,Math.max(66,Math.min(H-66,by))]);
        }
        for(let i=0;i<count-1;i++){
          const done=first+i<wIdx;
          c.strokeStyle=`rgba(255,255,255,${done?0.95:0.52})`;c.lineWidth=done?2.6:1.4;
          c.beginPath();c.moveTo(pts[i][0],pts[i][1]);c.lineTo(pts[i+1][0],pts[i+1][1]);c.stroke();
        }
        if(count>=4){
          c.strokeStyle='rgba(255,255,255,0.28)';c.lineWidth=1.1;
          c.beginPath();c.moveTo(pts[0][0],pts[0][1]);c.lineTo(pts[2][0],pts[2][1]);c.stroke();
        }
        for(let i=0;i<count;i++){
          const j=first+i,hot=j===wIdx,sung=j<=wIdx,above=i%2===0;
          const [px,py]=pts[i];
          if(hot)drawGlow(c,px,py,34,34,accentHex||'#ffe28c',0.75);
          c.fillStyle=hot?(accentHex||'#ffe28c'):sung?'#ffffff':'rgba(255,255,255,0.7)';
          drawStarPath(c,px,py,hot?15+2.5*Math.sin(animSec*4.5):sung?9.5:6);c.fill();
          c.font=`${hot?'800 30':'600 24'}px Georgia,serif`;c.textAlign='center';c.textBaseline='middle';
          c.fillStyle=hot?'#ffffff':sung?'rgba(255,255,255,0.92)':'rgba(255,255,255,0.62)';
          c.fillText(words[j].raw,px,py+(above?-36:36),165);
        }
      }
      c.restore();return;
    }

    // STYLE 4: Exact Windows OriginalLyrics.Branches (Zero-Blink smooth Upar-Niche Swaying Tree & Leaves!)
    if(style===4){
      const first=Math.max(0,Math.min(words.length-5,wIdx-2));
      const count=Math.min(5,words.length-first);
      // Smooth continuous vertical bob + breeze sway around (0.06*W, 0.58*H) — matches Windows Oscillate!
      const swayPhase=animSec*1.42;
      const swayAngle=Math.sin(swayPhase)*2.5;
      const swayX=Math.sin(swayPhase)*7.5;
      const swayY=Math.sin(swayPhase*1.25)*8.5;

      c.save();
      c.translate(W*0.06+swayX,H*0.58+swayY);
      c.rotate(swayAngle*Math.PI/180);
      c.translate(-W*0.06,-H*0.58);

      const span=W-170,step=count>1?span/(count-1):0,leftY=H*0.64,rightY=H*0.42;
      const stemGr=c.createLinearGradient(16,0,W-40,0);stemGr.addColorStop(0,'#8a6244');stemGr.addColorStop(1,'#5c9266');
      c.lineCap='round';
      c.strokeStyle=stemGr;c.lineWidth=8;
      c.beginPath();c.moveTo(16,leftY);c.bezierCurveTo(W*0.28,leftY-44,W*0.62,rightY+40,W-40,rightY);c.stroke();
      c.strokeStyle='rgba(224,198,166,0.38)';c.lineWidth=2;
      c.beginPath();c.moveTo(16,leftY-2);c.bezierCurveTo(W*0.28,leftY-46,W*0.62,rightY+38,W-40,rightY-2);c.stroke();

      const drawLeaf=(lx,ly,baseAng,amp,spd,fill)=>{
        const ang=(baseAng+Math.sin(animSec*spd)*amp)*Math.PI/180;
        c.save();c.translate(lx,ly);c.rotate(ang);c.fillStyle=fill;
        c.beginPath();c.moveTo(0,0);c.bezierCurveTo(6,-9,18,-9,24,0);c.bezierCurveTo(18,9,6,9,0,0);c.fill();c.restore();
      };

      for(let i=0;i<count;i++){
        const j=first+i,hot=j===wIdx,sung=j<=wIdx,above=i%2===0;
        const frac=count>1?i/(count-1):0.5;
        const x=92+(count>1?step*i:span*0.5);
        const y=leftY+(rightY-leftY)*frac-Math.sin(frac*Math.PI)*18;
        const tipX=x+54,tipY=above?H*0.22+(i%2)*14:H*0.78-(i%2)*14;

        c.strokeStyle=sung?'#92e6a4':'rgba(122,172,128,0.52)';c.lineWidth=hot?4.2:sung?3:2;
        c.beginPath();c.moveTo(x-22,y);c.quadraticCurveTo(x+22,y+(above?-44:44),tipX,tipY);c.stroke();

        drawLeaf((x+tipX)*0.52,(y+tipY)*0.52,above?-48:42,hot?16:9,2.8+i*0.3,hot?'rgba(134,236,158,0.92)':sung?'rgba(102,186,124,0.70)':'rgba(102,186,124,0.35)');
        drawLeaf(tipX-12,tipY+(above?4:-4),above?-14:14,hot?18:11,3.2+i*0.4,hot?'rgba(182,250,188,0.88)':sung?'rgba(88,162,112,0.58)':'rgba(88,162,112,0.28)');

        // Floating Leaf-Pill word tag (smooth scale pop, ZERO blink!)
        const txt=words[j].raw;
        const em=hot?26:21;
        const pScale=hot?1-(1-ease3((t-words[j].start)/0.21))*0.14:1;
        c.font=`${hot?'800':'600'} ${em}px sans-serif`;
        const pw=Math.min(185,c.measureText(txt).width+28),ph=40;
        const px=Math.max(85,Math.min(W-95,tipX)),py=above?Math.max(40,tipY-26):Math.min(H-40,tipY+26);
        c.save();c.translate(px,py);c.scale(pScale,pScale);
        if(hot)drawGlow(c,0,0,pw*0.65,ph*0.95,'#86ec9e',0.65);
        c.fillStyle=hot?'rgba(126,224,154,0.92)':sung?'rgba(22,34,28,0.72)':'rgba(22,34,28,0.36)';
        c.strokeStyle=hot?'#ffffff':sung?'rgba(160,235,175,0.68)':'rgba(160,235,175,0.28)';
        c.lineWidth=hot?2:1.2;
        rRect(c,-pw*0.5,-ph*0.5,pw,ph,20);c.fill();c.stroke();
        c.fillStyle=hot?'#0a180e':sung?'#ffffff':'rgba(255,255,255,0.62)';
        c.textAlign='center';c.textBaseline='middle';c.fillText(txt,0,1,pw-18);
        c.restore();
      }
      c.restore();c.restore();return;
    }

    // 1. Standard Artboard Scenes (1, 8, 9, 11, 12, 15, 16, 17, 19, 21, 22, 23, 24)
    const hot=words[Math.max(0,wIdx)];
    const sweep=hot?unit((t-hot.start)/Math.max(0.07,hot.end-hot.start)):0;
    const progress=words.length?(wIdx<0?0:(wIdx+sweep)/words.length):0;
    const pulse=animated&&hot?Math.sin(Math.PI*unit((t-hot.start)/0.38)):0;
    const enter=animated?1-ease3((t-meta.start)/0.41):0;

    rRect(c,0,0,W,H,24);c.clip();
    if(!isWeather(style)){
      const sKey=style+'|'+accentHex;
      if(!still||stillKey!==sKey){
        stillKey=sKey;still=document.createElement('canvas');still.width=W;still.height=H;
        const sc=still.getContext('2d'),bg=sc.createLinearGradient(0,0,0,H);
        bg.addColorStop(0,SkyTop[style]||'#0a0b15');bg.addColorStop(1,SkyBot[style]||'#251e45');
        sc.fillStyle=bg;sc.fillRect(0,0,W,H);
        if(style===8||style===21){
          drawGlow(sc,140,150,495,380,accentHex||'#3ce0a1',0.27);
          drawGlow(sc,826,385,640,281,style===8?'#ff405b':'#8a52ff',0.53);
        }
        if(style===11||style===23||style===16){
          for(let i=0;i<170;i++){
            const sx=noise(i)*W,sy=noise(411+i)*H;sc.fillStyle='rgba(255,255,255,0.52)';sc.beginPath();sc.arc(sx,sy,noise(721+i)*1.6,0,Math.PI*2);sc.fill();
            if(i%18===0){sc.fillStyle=light;drawStarPath(sc,sx,sy,4);sc.fill();}
          }
        }
        if(style===16||style===11){
          for(let n=0;n<2;n++)for(let i=0;i<62;i++){
            const x=i*16,y=385+40*n-noise(i+153*n)*(style===16?125:65)-Math.pow(Math.abs(i-30)/30,3)*176;
            sc.fillStyle=n===0?'rgba(14,39,48,0.91)':'rgba(5,21,29,0.91)';
            for(let j=0;j<4;j++){const r=11+j*5;sc.beginPath();sc.moveTo(x,y+j*21);sc.lineTo(x-r,y+49+j*24);sc.lineTo(x+r,y+49+j*24);sc.closePath();sc.fill();}
            sc.fillRect(x-3,y+50,6,330);
          }
        }
      }
      if(still)c.drawImage(still,0,0);
    }

    if(style===1){
      drawGlow(c,480,210,275,219,'#5037ce',0.55);
      c.fillStyle='rgba(15,36,66,0.55)';c.beginPath();c.arc(480,210,192,0,Math.PI*2);c.fill();
      for(let j=0;j<12;j++){c.strokeStyle=j<4?`rgba(105,231,255,${(0.37/(j*0.25+1)).toFixed(2)})`:`rgba(201,144,255,${(0.37/(j*0.25+1)).toFixed(2)})`;c.lineWidth=1.6;c.beginPath();c.arc(480,210,191-j*1.4,0,Math.PI*2);c.stroke();}
      drawGlow(c,408,79,112,59,'#b0efff',0.35);
      for(let i=0;i<3;i++){
        c.save();c.translate(480,210);c.rotate((-15+i*14+6*Math.sin(animSec*0.4))*Math.PI/180);
        const rx=390-i*14,ry=76+i*21,u=animSec*(0.33+i*0.17)+i*2.4;
        c.strokeStyle=light;c.globalAlpha=0.36;c.lineWidth=1;c.beginPath();c.ellipse(0,0,rx,ry,0,0,Math.PI*2);c.stroke();
        const sx=rx*Math.cos(u),sy=ry*Math.sin(u);
        c.globalAlpha=1;drawGlow(c,sx,sy,27,27,light,0.69);c.fillStyle='#ffffff';drawStarPath(c,sx,sy,9);c.fill();c.restore();
      }
    }else if(style===8){
      drawGlow(c,204,210,223,205,light,0.28);c.fillStyle='#080815';c.beginPath();c.arc(192,210,170,0,Math.PI*2);c.fill();
      for(let i=0;i<27;i++){c.strokeStyle=`rgba(255,255,255,${i%4===0?0.25:0.10})`;c.lineWidth=1;c.beginPath();c.arc(192,210,167-i*4,0,Math.PI*2);c.stroke();}
      c.save();c.translate(192,210);c.rotate((27*animSec)*Math.PI/180);
      for(let j=0;j<2;j++){c.save();c.rotate(j*Math.PI);c.fillStyle='rgba(184,196,248,0.14)';c.beginPath();c.moveTo(0,0);c.lineTo(-62,-154);c.lineTo(-6,-166);c.closePath();c.fill();c.fillStyle='rgba(255,201,237,0.23)';c.beginPath();c.moveTo(0,0);c.lineTo(3,-166);c.lineTo(19,-165);c.closePath();c.fill();c.restore();}
      c.fillStyle=light;c.beginPath();c.arc(0,0,60,0,Math.PI*2);c.fill();
      if(artImg?.complete&&artImg.naturalWidth){c.save();c.beginPath();c.arc(0,0,56,0,Math.PI*2);c.clip();c.drawImage(artImg,-56,-56,112,112);c.restore();}
      c.fillStyle='#090b12';c.beginPath();c.arc(0,0,7,0,Math.PI*2);c.fill();c.restore();
      c.strokeStyle='rgba(255,255,255,0.78)';c.lineWidth=6;c.lineCap='round';c.lineJoin='round';
      c.beginPath();c.moveTo(318,47);c.lineTo(323,163);c.lineTo(289,212);c.stroke();
      c.save();c.translate(289,212);c.rotate(32*Math.PI/180);c.fillStyle=light;rRect(c,-10,-17,20,35,3);c.fill();c.restore();
      c.fillStyle='rgba(255,255,255,0.53)';c.font='600 22px sans-serif';c.textAlign='left';c.textBaseline='middle';
      if(prevObj?.words)c.fillText(prevObj.words,396,60,518);
      c.fillStyle='rgba(255,255,255,0.68)';if(nextObj?.words)c.fillText(nextObj.words,396,356,518);
    }else if(style===9||style===22||style===11){
      for(let j=0;j<18;j++){
        c.strokeStyle=j<9?light:(style===11?'#7c8dff':'#51acff');c.globalAlpha=style===11?0.065:0.34;c.lineWidth=style===11?19:1.6;c.beginPath();
        const base=style===11?88:style===9?244:316;
        for(let i=0;i<50;i++){const x=i*20,y=base+Math.sin(i*0.17+animSec+j*0.123)*(style===9?80:42)+j*5+Math.cos(i*0.31-animSec*0.78)*18;if(i===0)c.moveTo(x,y);else c.lineTo(x,y);}
        c.stroke();
      }
      c.globalAlpha=1;if(style===11)drawGlow(c,420,141,505,141,light,0.20);
      if(style===9)for(let i=0;i<18;i++){c.strokeStyle=light;c.globalAlpha=0.36;c.lineWidth=1.7;c.beginPath();c.arc(noise(i)*960,420-((animSec*28+noise(i+10)*465)%465),noise(i+43)*12+3,0,Math.PI*2);c.stroke();}
      c.globalAlpha=1;
    }else if(style===12){
      for(let j=0;j<6;j++){c.save();c.translate(480,210);c.rotate((60*j+animSec*3)*Math.PI/180);c.strokeStyle=light;c.globalAlpha=0.3;c.lineWidth=2;c.beginPath();c.moveTo(0,0);c.lineTo(0,-195);c.stroke();for(let i=0;i<3;i++)for(const s of [-1,1]){c.beginPath();c.moveTo(0,-150+i*32);c.lineTo(s*(32+i*18),-181+i*21);c.stroke();}c.restore();}
      c.globalAlpha=1;
    }else if(style===15){
      if(nextObj?.words){c.fillStyle='rgba(255,240,218,0.71)';c.font='600 22px Georgia,serif';c.textAlign='center';c.textBaseline='middle';c.fillText(nextObj.words,480,348,600);}
    }else if(style===17){
      for(let j=0;j<3;j++){
        const x=144+j*336,end=320+j*160+92*Math.sin(animSec+j);c.fillStyle='rgba(255,223,171,0.085)';
        c.beginPath();c.moveTo(x-6,0);c.lineTo(x+6,0);c.lineTo(end+173,360);c.lineTo(end-173,360);c.closePath();c.fill();
        drawGlow(c,x,0,113,100,light,0.64);drawGlow(c,end,360,231,40,light,0.19);
      }
      c.strokeStyle='rgba(255,255,255,0.32)';c.lineWidth=1.5;c.beginPath();c.moveTo(218,341);c.lineTo(742,341);c.stroke();
      c.fillStyle=light;c.beginPath();c.arc(218+progress*524,341-16*pulse,6,0,Math.PI*2);c.fill();
    }else if(style===19){
      for(let i=0;i<68;i++){
        const u=i/67,x=45+i*13,amp=0.28+0.55*Math.abs(Math.sin(animSec*3+i*0.51)*Math.cos(i*0.11-animSec)),bh=12+Math.min(1,amp*(0.72+0.5*pulse))*88;
        c.fillStyle=u<=progress?light:'#a395ff';c.globalAlpha=0.92;rRect(c,x,360-bh,8,bh,4);c.fill();
        c.globalAlpha=0.20;rRect(c,x,367,8,bh*0.4,4);c.fill();
      }
      c.globalAlpha=1;
    }else if(style===21){
      for(let i=0;i<10;i++){const z=Math.pow(((i+animSec*0.66)%10)/10,2);c.strokeStyle=light;c.globalAlpha=0.12+0.36*z;c.lineWidth=1+z;rRect(c,571-620*z,210-320*z,1240*z,640*z,14);c.stroke();}
      c.globalAlpha=1;c.save();c.translate(143,206);c.rotate((-8+3*Math.sin(animSec))*Math.PI/180);
      c.fillStyle=light;c.globalAlpha=0.77;rRect(c,-105,-102,210,210,9);c.fill();c.globalAlpha=1;
      if(artImg?.complete&&artImg.naturalWidth){c.save();rRect(c,-105,-106,208,208,8);c.clip();c.drawImage(artImg,-105,-106,208,208);c.restore();}
      c.restore();c.fillStyle='rgba(255,255,255,0.46)';c.font='600 22px sans-serif';c.textAlign='center';c.textBaseline='middle';
      if(prevObj?.words)c.fillText(prevObj.words,580,54,485);c.fillStyle='rgba(255,255,255,0.68)';if(nextObj?.words)c.fillText(nextObj.words,580,358,485);
    }else if(style===24){
      drawGlow(c,480,211,641,187,'#000000',0.89);
    }

    c.globalAlpha=1-0.24*enter;
    for(let i=0;i<words.length;i++){
      const wd=words[i],isHot=i===wIdx,isPast=i<wIdx;
      let x=wd.x,y=wd.y,dx=(x-meta.cx)/meta.span,k=1,ky=1,angle=0;
      const drift=animated?t:0,rise=animated?1-ease3((t-meta.start-0.09*i/words.length)/0.34):0;
      if(style===1){ky=1.13-1.26*dx*dx;y+=99*dx*dx-10;angle=dx*14;}
      else if(style===12){y-=rise*18;}
      else if(style===9||style===11||style===22){y+=Math.sin(4*dx+drift*2)*10;angle=Math.cos(4*dx+drift*2)*3;}
      else if(style===21){k=1-0.24*rise;x=meta.cx+(x-meta.cx)*k;y=207+(y-207)*k;}
      else if(style===24){y+=Math.sin(i*87)*rise*26;}
      else{y+=rise*19;}
      if(isHot)y-=pulse*Math.min(6,wd.h*0.06);

      c.save();c.translate(x,y);c.rotate(angle*Math.PI/180);c.scale(k,k*ky);
      c.font=wd.font;c.textAlign='center';c.textBaseline='middle';
      if(style===24){c.fillStyle='rgba(0,136,84,0.82)';c.fillText(wd.text,3,1);}
      if(style===22){c.save();c.translate(Math.sin(drift+i)*4,(292-y)*1.39);c.scale(1,-0.39);const [lr,lg,lb]=hexToRgb(light);c.fillStyle=rgbStr(lr,lg,lb,0.17);c.fillText(wd.text,0,0);c.restore();}
      if(isHot)drawGlow(c,0,2,wd.w*0.84+18,wd.h*0.86,light,0.13+0.08*pulse);

      if(isHot){
        c.fillStyle='#ffffff';c.fillText(wd.text,0,0);
        const limit=-wd.w*0.5+wd.w*unit(0.15+sweep*1.15);
        c.save();c.beginPath();c.rect(-wd.w*0.5-6,-wd.h*0.6,limit+wd.w*0.5+6,wd.h*1.2);c.clip();
        c.fillStyle=light;c.fillText(wd.text,0,0);c.restore();
        if(style===15||style===16){const hw=wd.w*0.5,zy=wd.h*0.5+Math.min(8,wd.h*0.07);c.strokeStyle=light;c.lineWidth=3;c.beginPath();c.moveTo(-hw,zy);c.quadraticCurveTo((limit-hw)/2,zy-3,limit,zy+1);c.stroke();c.fillStyle=light;drawStarPath(c,limit,zy,5+pulse*2);c.fill();}
        if(style===24){c.fillStyle=light;c.fillRect(limit+2,-wd.h*0.42,3,wd.h*0.84);}
        if(style===23||style===12){c.fillStyle=light;drawStarPath(c,limit,-wd.h*0.48,7+pulse*4);c.fill();}
      }else{c.fillStyle=isPast?'#ffffff':'rgba(255,255,255,0.61)';c.fillText(wd.text,0,0);}
      c.restore();
    }
    c.restore();
  }
  return {paint};
}

// =========================================================================
// WINDOWS-IDENTICAL DOM HERO RENDERER (styles 0, 2, 5, 6, 7, 10, 13, 14, 18, 20, 25)
// Matches OriginalLyrics.cs + ClassicLyrics.cs + Lyrics.cs 1:1 with ZERO blinking!
// =========================================================================
function updateDomWord(host,activeWord,accentHex,style){
  const list=host._wordNodes;if(!list)return;
  if(host._lastWord===activeWord)return;
  host._lastWord=activeWord;
  const spot=Highlights[style]||accentHex||'#ffffff';
  list.forEach((node,i)=>{
    const isHot=i===activeWord,isPast=i<activeWord;
    if(style===0){
      const hi=accentHex||'#ffffff';
      node.className='winKineticWord'+(isHot?' hot':isPast?' sung':'');
      node.style.background=isHot?hi:'transparent';
      node.style.color=isHot?'#000000':isPast?'#ffffff':'rgba(255,255,255,0.44)';
    }else if(style===2){
      node.style.color=isHot?(accentHex||'#6cf6c5'):isPast?'#ffffff':'rgba(255,255,255,0.48)';
      node.style.textShadow=isHot?`0 0 10px ${accentHex||'#6cf6c5'}`:'none';
    }else if(style===5){
      node.className=isHot?'winMsgWordHot':isPast?'winMsgWordSung':'winMsgWordWait';
    }else if(style===6||style===10){
      node.className='winComicTile'+(style===10?' comic':'')+(isHot?' hot':isPast?' past':'');
      node.style.background=isHot?spot:(style===10?'#ffffff':'#1c1e2b');
      node.style.color=(isHot||style===10)?'#000000':'#ffffff';
      node.style.opacity=(isHot||isPast)?'1':'0.73';
    }else if(style===18){
      node.className=isHot?'hot':isPast?'sung':'';
    }else if(style===20){
      node.style.color=isHot?'#ffffff':isPast?'rgba(255,255,255,0.88)':'rgba(255,255,255,0.45)';
      node.style.textShadow=isHot?`0 0 12px ${accentHex||'#fff'}`:'none';
      node.style.fontWeight=isHot?'900':'700';
    }else if(style===25){
      node.className=isHot?'winRecWordHot':isPast?'winRecWordDone':'winRecWordWait';
    }else{
      node.className='winWeatherWord'+(isHot?' hot':isPast?' sung':'');
      node.style.color=isHot?spot:isPast?'#ffffff':'rgba(255,255,255,0.65)';
    }
  });
}

function makeBubbleTailSvg(right,fillColor){
  const svg=document.createElementNS('http://www.w3.org/2000/svg','svg');
  svg.setAttribute('viewBox','0 0 12 11');
  svg.setAttribute('width','12');svg.setAttribute('height','11');
  svg.setAttribute('class','winMsgTail '+(right?'right':'left'));
  const path=document.createElementNS('http://www.w3.org/2000/svg','path');
  path.setAttribute('d',right?'M 0,0 Q 5,8 12,10 Q 3,11 0,8 Z':'M 12,0 Q 7,8 0,10 Q 9,11 12,8 Z');
  path.setAttribute('fill',fillColor);
  svg.appendChild(path);
  return svg;
}


// Keep the paper and carriage mounted. Only ink and caret move with the audio clock.
function renderTypewriter(host,state){
  const {lines,activeIdx,posMs,now}=state;
  const key='typewriter|'+(now?.id||'');
  if(host._typeKey!==key||!host._typeInk?.isConnected){
    host.replaceChildren();
    const body=document.createElement('div');body.className='pinkTypewriter';
    const sheet=document.createElement('div');sheet.className='pinkTypePaper';
    const ink=document.createElement('div');ink.className='pinkTypeInk';
    const prior=document.createElement('span');prior.className='pinkTypePrior';
    const current=document.createElement('span');
    const cursor=document.createElement('span');cursor.className='pinkTypeCaret';cursor.textContent='▏';
    ink.append(prior,current,cursor);sheet.append(ink);
    const rail=document.createElement('div');rail.className='pinkTypeRail';
    const carriage=document.createElement('div');carriage.className='pinkTypeCarriage';
    const hammer=document.createElement('div');hammer.className='pinkTypeHammer';
    const lamps=document.createElement('div');lamps.className='pinkTypeLamps';
    for(let i=0;i<3;i++){const lamp=document.createElement('i');lamps.append(lamp)}
    carriage.append(hammer,lamps);rail.append(carriage);
    const base=document.createElement('div');base.className='pinkTypeBase';
    body.append(sheet,rail,base);host.append(body);
    host._typeKey=key;host._typeInk=ink;host._typePrior=prior;host._typeCurrent=current;
    host._typeCaret=cursor;host._typeCarriage=carriage;host._typeBody=body;
  }
  const prior=lines.slice(Math.max(0,activeIdx-2),activeIdx).map(l=>l.words).join('\n');
  const typed=typedLyric(lines[activeIdx],lines[activeIdx+1]?.at,posMs);
  if(host._typePrior.textContent!==prior)host._typePrior.textContent=prior+(prior?'\n':'');
  if(host._typeCurrent.textContent!==typed){
    host._typeCurrent.textContent=typed;
    const x=host._typeCaret.offsetLeft+host._typeInk.offsetLeft;
    const w=host._typeBody.clientWidth||360;
    host._typeCarriage.style.left=Math.max(30,Math.min(w-46,x))+'px';
    host._typeBody.classList.toggle('strike',typed.length%2===1);
  }
}
function renderDomHero(host,state){
  const {style,lines,activeIdx,posMs,durationMs,now,accentHex}=state;
  const line=lines&&lines[activeIdx];
  if(!lines||!lines.length||activeIdx<0||!line){
    if(host._lineKey!=='dots'){
      host._lineKey='dots';host._wordNodes=null;
      const dots=document.createElement('div');dots.className='winDots';
      for(let i=0;i<3;i++){const d=document.createElement('span');d.style.animationDelay=(-i*0.18)+'s';dots.append(d)}
      host.replaceChildren(dots);
    }
    return;
  }

  if(style===18){renderTypewriter(host,state);return;}
  const nextAt=lines[activeIdx+1]?.at;
  const words=(line.words||'').trim().split(/\s+/).filter(Boolean);
  let activeWord=-1;
  if(line.cues&&line.cues.length){for(let i=0;i<line.cues.length;i++)if(line.cues[i].at<=posMs)activeWord=i;}
  else if(words.length){
    const end=nextAt&&nextAt>line.at?nextAt:line.at+4000;
    const span=(end-line.at>9500?6500:Math.max(400,end-line.at))*0.88;
    activeWord=Math.min(words.length-1,Math.max(0,Math.floor(Math.min(0.999,Math.max(0,posMs-line.at)/span)*words.length)));
  }

  const lineKey=style+'|'+line.words+'|'+activeIdx+'|'+lines.length+'|'+(now?now.id:'')+'|'+accentHex;
  if(host._lineKey===lineKey){
    updateDomWord(host,activeWord,accentHex,style);

    return;
  }

  host._lineKey=lineKey;host._lastWord=-99;host._wordNodes=[];host._recWindow=null;
  host.replaceChildren();
  const prevText=activeIdx>0?lines[activeIdx-1].words:'';
  const nextText=activeIdx+1<lines.length?lines[activeIdx+1].words:'';

  // Style 25: Exact Windows Thermal Receipt Printer (index+1 top, active middle highlighted #deebb1, past bottom, downward paper feed)
  if(style===25){
    const wrap=document.createElement('div');wrap.className='winReceiptWrap';
    wrap.innerHTML='<div class="winSlot"><div class="winSlotBar"><span class="winLed"></span></div></div>';
    const paper=document.createElement('div');paper.className='winPaper';
    const songTitle=(now&&now.title?now.title:'ARCTIC HOOD').toUpperCase();
    paper.innerHTML='<div class="winRecHead">ARCTIC HOOD  /  LYRICS</div><div class="winRecTitle"></div>';
    paper.querySelector('.winRecTitle').textContent=now&&now.title?now.title:'NOW PLAYING';
    const mask=document.createElement('div');mask.className='winRecViewport';
    const win=document.createElement('div');win.className='winRecWindow';
    // Ordered top->bottom like Canvas.SetTop(line, (index - i) * 45): [index+1, index, index-1]
    const idxs=[activeIdx+1,activeIdx,activeIdx-1];
    idxs.forEach(idx=>{
      const row=document.createElement('div');
      if(idx<0||idx>=lines.length){row.className='winRecRow empty';win.append(row);return;}
      const ln=lines[idx],isAct=idx===activeIdx;
      row.className='winRecRow'+(isAct?' active':'');
      const no=document.createElement('span');no.className='winRecNo';no.textContent=String(idx+1).padStart(2,'0')+'x';
      const mid=document.createElement('div');mid.className='winRecMid';
      const txtEl=document.createElement('div');txtEl.className='winRecText';
      if(isAct){
        words.forEach((wd,wi)=>{const sp=document.createElement('span');sp.textContent=wd+(wi<words.length-1?' ':'');host._wordNodes.push(sp);txtEl.append(sp);});
      }else txtEl.textContent=ln.words;
      const leader=document.createElement('div');leader.className='winRecLeader';
      mid.append(txtEl,leader);
      const tm=document.createElement('span');tm.className='winRecTime';tm.textContent=fmtStamp(ln.at);
      row.append(no,mid,tm);win.append(row);
    });
    mask.append(win);
    const durS=Math.max(0,Math.floor((durationMs||posMs||0)/1000));
    const foot=document.createElement('div');foot.className='winRecTotal';
    const ftL=document.createElement('span');ftL.textContent='TOTAL '+songTitle.slice(0,20);
    const ftR=document.createElement('span');ftR.textContent='$'+String(Math.floor(durS/60)).padStart(2,'0')+'.'+String(durS%60).padStart(2,'0');
    foot.append(ftL,ftR);
    const bar=document.createElement('div');bar.className='barcode';
    const tear=document.createElement('div');tear.className='winRecTear';
    paper.append(mask,foot,bar,tear);wrap.append(paper);host.append(wrap);
    // Center measured rows. Long verses can scroll without moving the entire lyrics page.
    const current=win.children[1];
    mask.scrollTop=Math.max(0,current.offsetTop-Math.max(0,(mask.clientHeight-current.offsetHeight)/2));
    if(state.animated&&win.animate)win.animate([{transform:'translateY(-12px)'},{transform:'translateY(0)'}],{duration:200,easing:'ease-out'});
    updateDomWord(host,activeWord,accentHex,style);return;
  }

  // Style 20: 3D Album Cover Stage (fanned sleeves + tilted card)
  if(style===20){
    const stage=document.createElement('div');stage.className='win3DStage';
    for(const dir of [-1,1]){
      const bgSleeve=document.createElement('div');bgSleeve.className='win3DBackSleeve '+(dir<0?'left':'right');
      bgSleeve.style.background=`linear-gradient(120deg, ${accentHex||'#790B13'}, #120406)`;stage.append(bgSleeve);
    }
    const card=build3DCoverCard(now,lines,activeIdx,activeWord,words,accentHex,false,host._wordNodes,posMs,durationMs);
    stage.append(card);host.append(stage);updateDomWord(host,activeWord,accentHex,style);return;
  }

  // Style 5: Exact Windows OriginalLyrics.Messages() — alternating Right<->Left chat bubbles with tail & horizontal entrance ONLY on new line!
  if(style===5){
    const right=activeIdx%2===0;
    const chat=document.createElement('div');chat.className='winMsgWrap';
    if(prevText){
      const prWrap=document.createElement('div');prWrap.className='winMsgRow '+(!right?'right':'left');
      const pr=document.createElement('div');pr.className='winMsgBubble prior '+(!right?'right':'left');
      pr.innerHTML='<div class="winMsgText"></div><div class="winMsgSub"></div>';
      pr.querySelector('.winMsgText').textContent=decorateLine(prevText);
      const subText=now&&now.artist?(now.artist+(now.album?' — '+now.album:'')):'Arctic hood Live Lyrics';
      pr.querySelector('.winMsgSub').textContent='📍 '+subText;
      prWrap.append(pr,makeBubbleTailSvg(!right,'rgba(36,36,44,0.92)'));
      chat.append(prWrap);
    }
    const curWrap=document.createElement('div');curWrap.className='winMsgRow '+(right?'right':'left');
    const cur=document.createElement('div');cur.className='winMsgBubble live '+(right?'right':'left');
    let eCount=0;
    words.forEach((wd,i)=>{
      const em=eCount<2?wordEmoji(wd):null;if(em)eCount++;
      const sp=document.createElement('span');sp.textContent=(em?wd+' '+em:wd)+(i<words.length-1?' ':'');
      host._wordNodes.push(sp);cur.append(sp);
    });
    curWrap.append(cur,makeBubbleTailSvg(right,right?'#0a78f8':'#5226b9'));
    // Smooth GPU slide ONLY once per new line from Right->Left or Left->Right matching Windows Entrance(right ? 38 : -38, 12)!
    if(curWrap.animate){
      curWrap.animate([
        {opacity:0.22,transform:`translate3d(${right?42:-42}px,12px,0) scale(0.91)`},
        {opacity:1,transform:'translate3d(0,0,0) scale(1)'}
      ],{duration:260,easing:'cubic-bezier(0.22, 1, 0.36, 1)',fill:'none'});
    }
    chat.append(curWrap);host.append(chat);updateDomWord(host,activeWord,accentHex,style);return;
  }

  // Style 2: Exact Windows OriginalLyrics.Code() (// prev, > words _, /* next: ... */)
  if(style===2){
    const card=document.createElement('div');card.className='winCodeCard';
    card.style.borderColor=(accentHex||'#3ce0a1')+'66';
    if(prevText){const p=document.createElement('div');p.className='winCodeDim';p.textContent='// '+prevText;card.append(p);}
    const row=document.createElement('div');row.className='winCodeActive';
    const st=document.createElement('span');st.style.color=accentHex||'#6cf6c5';st.textContent='> ';row.append(st);
    words.forEach((wd,i)=>{const sp=document.createElement('span');sp.textContent=wd+(i<words.length-1?' ':'');host._wordNodes.push(sp);row.append(sp);});
    const cur=document.createElement('span');cur.className='winCodeCursor';cur.textContent='_';row.append(cur);
    card.append(row);
    if(nextText){const nx=document.createElement('div');nx.className='winCodeNext';nx.textContent='/* next: '+nextText+' */';card.append(nx);}
    host.append(card);updateDomWord(host,activeWord,accentHex,style);return;
  }

  // Styles 0 (Kinetic Glow), 6 (3D Wall), 7 (Raindrop), 10 (Comic Pop), 13 (Thunderstorm), 14 (Golden Sunset)
  const stack=document.createElement('div');stack.className='winPosterStack'+(style===6?' winWallTilt':'');
  if(prevText){const p=document.createElement('div');p.className='winCtxLine';p.textContent=prevText;stack.append(p);}
  const wrap=document.createElement('div');wrap.className='winWordsWrap';
  let eCount=0;
  words.forEach((wd,i)=>{
    const em=(style===0)&&eCount<2?wordEmoji(wd):null;if(em)eCount++;
    const label=style===10?wd.toUpperCase()+(em?' '+em:''):(em?wd+' '+em:wd);
    const tile=document.createElement('span');tile.textContent=label;
    if(style===0&&i===0&&words.length>2)tile.style.fontStyle='italic';
    if(style===10)tile.style.transform=`rotate(${i%2===0?-5:4}deg)`;
    host._wordNodes.push(tile);wrap.append(tile);
  });
  stack.append(wrap);
  if(nextText){const nx=document.createElement('div');nx.className='winCtxLine';nx.textContent=nextText;stack.append(nx);}
  if(stack.animate){
    stack.animate([{opacity:0.6,transform:style===6?'perspective(480px) skew(-8deg,-5deg) translateY(9px)':'translateY(9px)'},{opacity:1,transform:style===6?'perspective(480px) skew(-8deg,-5deg) translateY(0)':'translateY(0)'}],{duration:220,easing:'cubic-bezier(0.22,1,0.36,1)'});
  }
  host.append(stack);
  updateDomWord(host,activeWord,accentHex,style);
}

function build3DCoverCard(track,lines,activeIdx,activeWord,words,accentHex,compactBadge,outNodes,posMs,durationMs){
  const card=document.createElement('div');card.className='win3DCoverCard';
  card.style.borderColor=accentHex||'#ffffff66';
  card.style.boxShadow=`0 14px 36px ${accentHex||'#790B13'}66`;
  const img=document.createElement('img');if(track&&track.cover)img.src=track.cover;img.alt='';
  const sheen=document.createElement('div');sheen.className='win3DSheen';
  const scrim=document.createElement('div');scrim.className='win3DScrim';
  const badge=document.createElement('div');badge.className='win3DEdition';
  badge.textContent=compactBadge?'◈ 3D COVER LYRICS':('SONORA  /  '+String(Math.max(1,activeIdx+1)).padStart(2,'0'));
  const ov=document.createElement('div');ov.className='win3DOverlay';
  if(activeIdx>0&&lines[activeIdx-1]){
    const p=document.createElement('div');p.className='win3DPrev';p.textContent=lines[activeIdx-1].words||'';ov.append(p);
  }
  const cur=document.createElement('div');cur.className='win3DCur';
  (words||[]).forEach((wd,wi)=>{
    const sp=document.createElement('span');sp.textContent=wd+' ';
    sp.style.color=wi===activeWord?'#ffffff':wi<activeWord?'rgba(255,255,255,0.88)':'rgba(255,255,255,0.45)';
    if(wi===activeWord){sp.style.textShadow=`0 0 12px ${accentHex||'#fff'}`;sp.style.fontWeight='900';}
    if(outNodes)outNodes.push(sp);
    cur.append(sp);
  });
  ov.append(cur);
  const progWrap=document.createElement('div');progWrap.className='win3DProg';
  const progFill=document.createElement('div');progFill.className='win3DProgFill';
  const frac=(durationMs>1000)?Math.max(0.04,Math.min(1,(posMs||0)/durationMs)):0.25;
  progFill.style.width=Math.round(frac*100)+'%';progFill.style.background=accentHex||'#fff';
  progWrap.append(progFill);ov.append(progWrap);
  card.append(img,sheen,scrim,badge,ov);return card;
}

window.SonoraLyricsStage={
  isWeather,isOriginal,isScene,buildBackdropGradient,paintFullBackdrop,ArtboardScene,renderDomHero,build3DCoverCard,ensureMatrixTiles,loadTrail
};
})();
