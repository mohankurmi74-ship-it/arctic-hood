'use strict';
const $=s=>document.querySelector(s), main=$('main'), mini=$('#mini'), modal=$('#modal');
const paths={
  home:'M3 10L12 3L21 10V21H15V14H9V21H3Z',
  search:'M17 10A7 7 0 1 1 3 10A7 7 0 1 1 17 10M15 15L22 22',
  library:'M4 4V20M9 4V20M14 5L20 20',
  lyrics:'M4 4H20V16H9L5 20V16H4ZM8 9H16M8 12H13',
  queue:'M3 6H21M3 11H14M3 16H11M16 14.5A2 2 0 1 0 18.5 16.5A2 2 0 1 0 21 14.5',
  previous:'M12 6L3 12L12 18ZM21 6L12 12L21 18Z',
  next:'M3 6L12 12L3 18ZM12 6L21 12L12 18Z',
  pause:'M7 5H10V19H7ZM14 5H17V19H14Z',
  play:'M6 4V20L20 12Z',
  output:'M12 15L7 21H17ZM6 16A7 7 0 1 1 18 16M9 13A3.5 3.5 0 1 1 15 13',
  settings:'M3 7H8M12 7H21M3 17H13M17 17H21M8 4H12V10H8ZM13 14H17V20H13Z',
  heart:'M12 21L4 13C-2 6 7 0 12 7C17 0 26 6 20 13Z',
  music:'M9 17V5L20 3V15M9 17A3 3 0 1 0 3 17A3 3 0 1 0 9 17M20 15A3 3 0 1 0 14 15A3 3 0 1 0 20 15',
  download:'M12 3V16M6 10L12 16L18 10M4 18V21H20V18',
  more:'M5 12H5.5M12 12H12.5M19 12H19.5',
  back:'M15 5L8 12L15 19',
  down:'M6 9L12 15L18 9',
  refresh:'M20 11A8 8 0 1 0 18 18M20 4V11H13',
  shuffle:'M3 6C12 6 12 18 21 18L18 15M21 18L18 21M3 18Q7 18 10 14M14 10Q17 6 21 6L18 3M21 6L18 9',
  repeat:'M4 12V6H20L16 2M20 6L16 10M20 12V18H4L8 14M4 18L8 22',
  plus:'M12 4V20M4 12H20',
  full:'M3 9V3H9M15 3H21V9M21 15V21H15M9 21H3V15',
  clock:'M12 3A9 9 0 1 0 21 12A9 9 0 0 0 12 3M12 7V12L15 15',
  explore:'M12 3A9 9 0 1 0 21 12A9 9 0 0 0 12 3M15.6 8.4L13.3 13.3L8.4 15.6L10.7 10.7Z',
  share:'M4 12V19H20V12M12 3V15M8 7L12 3L16 7',
  sparkle:'M12 3L13.7 9.3L20 11L13.7 12.7L12 19L10.3 12.7L4 11L10.3 9.3Z',
  mood:'M12 3A9 9 0 1 0 21 12A9 9 0 0 0 12 3M8.5 14A4.5 4.5 0 0 0 15.5 14M9 9.5V10M15 9.5V10',
  volume_up:'M4 9V15H8L14 19V5L8 9ZM17.5 8.5A5 5 0 0 1 17.5 15.5M19.5 6A8.5 8.5 0 0 1 19.5 18',
  volume_off:'M4 9V15H8L14 19V5L8 9ZM17 9L22 15M22 9L17 15'
};

function icon(name,fill=false){
  const solid=fill||['previous','next','play','pause'].includes(name);
  return '<svg aria-hidden="true" viewBox="0 0 24 24" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" stroke-width="'+(name==='more'?4:solid?1.2:2)+'" fill="'+(solid?'currentColor':'none')+'"><path d="'+(paths[name]||paths.music)+'"/></svg>';
}
function el(tag,cls='',text=''){const e=document.createElement(tag);if(cls)e.className=cls;if(text)e.textContent=text;return e;}
function btn(label,fn,key,cls=''){
  const b=el('button',cls);b.type='button';b.setAttribute('aria-label',label);
  if(key)b.innerHTML=icon(key,false);else b.textContent=label;
  b.onclick=fn;return b;
}
function read(k,f){try{return JSON.parse(localStorage.getItem(k))??f}catch{return f}}
function save(k,v){try{localStorage.setItem(k,JSON.stringify(v))}catch{toast('Storage full. Remove old downloads or lyrics.')}}

const prefs=read('settings',{region:'IN',language:'en',style:0,size:27,speed:1,pitch:true,theme:0,animated:true,ambient:true,auto:true,awake:true,offset:0,layout:0,fontIdx:0,wifiQuality:'lossless',dataQuality:'high',moduleUrl:'',preferWordSync:true,disabledLyricProviders:[]});
if(prefs.auto===undefined)prefs.auto=true;
if(prefs.karaoke===undefined)prefs.karaoke=true;
if(prefs.ambient===undefined)prefs.ambient=true;
if(prefs.preferWordSync===undefined)prefs.preferWordSync=true;
if(!prefs.wifiQuality)prefs.wifiQuality='lossless';
if(!prefs.dataQuality)prefs.dataQuality=prefs.low?'low':'high';
if(!Array.isArray(prefs.disabledLyricProviders))prefs.disabledLyricProviders=[];
prefs.crossfade=Math.max(0,Math.min(12,Number(prefs.crossfade)||0));
if(prefs.style>=styles.length)prefs.style=0;

const ALL_LYRIC_PROVIDERS=[
  ['BiniLyrics','https://github.com/binimum'],
  ['lrc.red','https://lrc.red/'],
  ['BetterLyrics','https://github.com/better-lyrics/better-lyrics'],
  ['LyricsPlus','https://github.com/ibratabian17/YouLyPlus'],
  ['SimpMusic','https://github.com/maxrave-dev/SimpMusic'],
  ['Unison','https://unison.boidu.dev/'],
  ['Megalobiz','https://www.megalobiz.com/'],
  ['KuGou','https://www.kugou.com/'],
  ['LRCLIB','https://lrclib.net/'],
  ['Genius','https://genius.com/']
];
let sleepMode='';

let liked=read('liked',[]),historyList=read('history',[]),downloads=read('downloads',[]),lists=read('lists',[]),queue=read('queue',[]),index=read('index',0),origin=read('origin',''),now=queue[index];
let listenLog=read('listenLog',[]);
let playing=false,ready=false,position=0,duration=0,repeat=read('repeat',0),shuffle=false,original=[],seq=0,token=0,page=0,screen='Home',stack=[],args=[],busy=false,visitor,notice,loop=[],sleepAt=0,radio=[],lines=[],stage=false,frame,hold=0,active=-2,lyricsVersion=0;
let lastTick=0,lyricShift=0,homeFilter='All',libFilter='All',failedPosition=null,reconnecting=false;
let replayPeriod='month',exploreFilter='Playlists',suggestToken=0;
let outputDevice={name:'This phone',bt:false,kind:'speaker'};
let albumColors=null,albumColorId='',artScene=null,heroStateKey='';
const VerciFontNames=['System Sans','Georgia,serif','monospace','cursive'];
const VerciFontLabels=['Sans','Georgia','Mono','Script'];
const lyricsMemCache=new Map(),lyricsInFlight=new Map();

const streamCache=new Map();
async function resolveAudioStream(t,preferAndroid=false){
  const cacheKey=t.id+'|'+(prefs.low?'low':'hi');
  const cached=streamCache.get(cacheKey);
  if(cached&&Date.now()<cached.exp)return cached;
  const order=preferAndroid?[['player_android',ANDROID_UA],['player',IOS_UA]]:[['player',IOS_UA],['player_android',ANDROID_UA]];
  for(const [clientEp,ua] of order){
    try{
      const data=await json('https://www.youtube.com/youtubei/v1/player?alt=json',request(clientEp,{videoId:t.id,contentCheckOk:true,racyCheckOk:true},prefs.region,prefs.language,visitor));
      visitor=data.responseContext?.visitorData||visitor;
      const url=pickAudioFormat(data.streamingData,prefs.low);
      if(url){
        const entry={url,ua,exp:Date.now()+5400000};
        if(streamCache.size>30)streamCache.delete(streamCache.keys().next().value);
        streamCache.set(cacheKey,entry);
        return entry;
      }
    }catch{}
  }
  throw Error('No audio stream available for this track');
}

const audioRoot='https://api.audius.co/v1/tracks/';
function audiusSongs(result){
  return (result.data||[]).filter(t=>t.is_streamable&&!t.is_stream_gated&&!t.is_delete&&/^[a-zA-Z0-9]+$/.test(t.id)).map(t=>{
    const root=audioRoot+t.id+'/';
    return {id:'audius-'+t.id,kind:'song',source:'Audius',title:t.title,artist:t.user?.name||'Audius',
      cover:t.artwork?.['1000x1000']||t.artwork?.['480x480']||'',duration:t.duration,explicit:!!t.is_explicit,
      url:root+'stream?app_name=Sonora',downloadURL:t.is_downloadable&&!t.is_download_gated?root+'download?app_name=Sonora':null};
  }).filter(visible);
}

async function audioResults(n,query,full=false){
  const section=el('section'),info=el('p','','Loading Audius tracks...');section.append(info);main.append(section);
  try{
    const path=query?'search?query='+enc(query):'trending?time=week';
    const tracks=audiusSongs(await json(audioRoot+path+'&limit=20&app_name=Sonora'));
    if(n!==page)return;
    if(!tracks.length){if(full)info.textContent='No streamable tracks on Audius.';else section.remove();return}
    section.replaceChildren();
    if(full){main.append(el('h2','','Audius Songs'));rows(tracks,'Audius')}
    else{
      const r=el('div','rail');
      section.append(el('h2','',query?'More songs on Audius':'Audius highlights'),r);
      tracks.forEach((t,i)=>{
        const b=btn(t.title,()=>start(tracks,i,'Audius'),null,'card');
        b.replaceChildren(art(t),el('b','',t.title),el('small','',t.artist));r.append(b);
      });
    }
  }catch(e){if(full)info.textContent='Audius unavailable. '+e.message;else section.remove()}
}

function alternatives(t){go('Search',t.title.split(' (')[0],'Songs')}
function direct(){
  modal.hidden=false;
  const a=$('article'),input=el('input'),name=el('input');input.type='url';input.placeholder='https://.../song.mp3';name.placeholder='Song title';
  a.replaceChildren(el('h2','','Play an audio link'),el('p','','Use a direct HTTPS link to an audio file.'),input,name,btn('Play',()=>{
    try{
      const url=new URL(input.value.trim());if(url.protocol!=='https:'||url.username||url.password)throw Error();
      const id='link-'+Date.now(),title=name.value.trim()||decodeURIComponent(url.pathname.split('/').pop())||url.hostname;
      modal.hidden=true;start([{id,title,artist:url.hostname,kind:'song',url:url.href}],0,'Links');go('Player');
    }catch{toast('Enter a valid HTTPS audio link')}
  },null,'primary'));input.focus();
}

const pending=new Map(),progress=new Map(),enc=encodeURIComponent;
function toast(t){const a=$('aside');clearTimeout(notice);a.hidden=false;a.textContent=t;notice=setTimeout(()=>a.hidden=true,3200)}
let awaitingSeek=null,streamInfo=null;
function cmd(k,d=''){
  if(k==='seek'){d=Math.min(duration||Infinity,Math.max(0,Math.round(Number(d)||0)));awaitingSeek={target:d,until:Date.now()+6500};}
  Sonora.command(k,typeof d==='string'?d:JSON.stringify(d));
}
function call(k,data='',body=''){return new Promise((resolve,reject)=>{pending.set(++seq,{resolve,reject});Sonora.call(seq,k,data,body)})}
async function json(url,body){return JSON.parse(await call('fetch',url,body?JSON.stringify(body):''))}
// Search/browse responses are re-requested constantly (chips, back-navigation,
// Home redraws). A short in-memory TTL cache makes those instant and dedupes
// requests that are already in flight.
const apiCache=new Map();
const API_TTL=45000;
async function api(endpoint,body,region=prefs.region){
  const key=endpoint+'|'+region+'|'+JSON.stringify(body||{});
  let hit=apiCache.get(key);
  if(!hit||Date.now()-hit.at>API_TTL){
    hit={at:Date.now(),p:json('https://music.youtube.com/youtubei/v1/'+endpoint+'?alt=json',request(endpoint,body,region,prefs.language,visitor))};
    apiCache.set(key,hit);
    hit.p.then(data=>{hit.at=Date.now();visitor=data.responseContext?.visitorData||visitor;},
      ()=>{if(apiCache.get(key)===hit)apiCache.delete(key);});
  }
  return hit.p;
}

const studio=['Glass Tide','Night Platform','Sunday Window'].map((title,i)=>({title,id:'studio-'+i,artist:'Arctic hood Studio',kind:'song',studio:true}));
const online=t=>t&&!t.studio&&!t.url&&!t.id.startsWith('local-')&&!t.id.startsWith('ms-')&&!t.id.startsWith('sp-')&&!t.id.startsWith('mod::');
const saved=t=>t&&(t.studio||downloads.some(d=>d.id===t.id));
const isLiked=t=>t&&liked.some(d=>d.id===t.id);
const visible=t=>!prefs.clean||!t.explicit;
function persist(){
  save('queue',queue);save('index',index);save('origin',origin);
  if(queue.length){
    const s=0,e=queue.length;
    const next=step(queue,index,1,repeat,true);
    cmd('queueState',{queue:queue.slice(s,e),index:index-s,repeat,next:repeat===2?-1:next-s});
  }
}

// Every play start is appended to a local listening log. Replay (monthly / yearly)
// and the personalised Home rails are built from it. Nothing leaves the phone.
function recordListen(t){
  if(!t||!t.id)return;
  const at=Date.now(),last=listenLog[0];
  if(last&&last.id===t.id&&at-last.at<60000)return;
  listenLog.unshift({id:t.id,title:t.title||'',artist:t.artist||'',album:t.album||'',cover:t.cover||'',
    dur:Math.round(trackSeconds(t))||0,at});
  if(listenLog.length>2000)listenLog.length=2000;
  save('listenLog',listenLog);
}

// Warm the native stream resolver for the next few tracks while the current one
// plays (BitChord-style queue look-ahead), so Next, autoplay and queue jumps
// start immediately instead of waiting for a fresh resolve.
function prefetchNext(){
  const ticket=token,list=[];
  for(let i=index+1;i<queue.length&&list.length<2;i++){
    const t=queue[i];
    if(t&&online(t)&&t.id!==now?.id&&!saved(t))list.push(t);
  }
  list.forEach((t,i)=>setTimeout(()=>{if(ticket!==token||!queue.includes(t))return;try{cmd('prefetch',t)}catch{}},i*900));
}

function syncAlbumColors(t){
  if(!t){albumColors=fallbackAlbumColors('');return;}
  if(albumColorId===t.id&&albumColors)return;
  albumColorId=t.id;
  albumColors=fallbackAlbumColors(t.id||t.title||'');
  if(t.cover&&t.cover.startsWith('https://')){
    call('colors',t.cover).then(hex=>{
      if(!hex||now?.id!==t.id)return;
      const parts=hex.split(',');
      if(parts.length===2&&/^#[0-9a-f]{6}$/i.test(parts[0])){
        albumColors=parts;
        applyLiveTrackBackdrop();
      }
    }).catch(()=>{});
  }
}
function applyLiveTrackBackdrop(){
  if(screen==='Lyrics'&&albumColors&&window.SonoraLyricsStage){
    main.style.background=SonoraLyricsStage.buildBackdropGradient(albumColors[0],albumColors[1]);
  }
  const card=$('.spLyricsCard');
  if(card&&albumColors&&window.SonoraLyricsStage){
    card.style.background=SonoraLyricsStage.buildBackdropGradient(albumColors[0],albumColors[1]);
  }
}

// Status line under the player: only real states (preparing / saving / offline /
// stopped) are shown. Codec and quality badges are hidden on request.
function setStatus(text){
  const s=$('#saving');
  if(!s)return;
  s.textContent=text||'';
  s.hidden=!text;
}
function receive(key,a){
  const [id,x,y,z]=a;
  switch(key){
    case 'reply':{const p=pending.get(id);if(!p)return;pending.delete(id);if(y)p.reject(Error(y));else p.resolve(x);break}
    case 'stopped': failedPosition=null;reconnecting=false;awaitingSeek=null;++token;busy=ready=playing=false;lastTick=0;tick();updatePlayer();break;
    case 'streamInfo':
      if(now?.id===id){
        streamInfo=x;
        if($('#saving')&&!progress.has(id)&&!saved(now))setStatus('');
      }
      break;
    case 'spotifyAuth':
      toast(id?'Spotify connected':'Spotify disconnected');
      if(screen==='Spotify'||screen==='Library'||screen==='Settings')draw(true);
      break;
    case 'localPermission':
      if(screen==='LocalMusic')draw(true);
      break;
    case 'linked':
      if(id?.id){
        downloads=[id,...downloads.filter(x=>x.id!==id.id)];save('downloads',downloads);
        toast('Offline copy added');
        if(['Downloads','Library','Player'].includes(screen))draw(true);
      }
      break;
    case 'loadingAudio':
      if(now?.id===id&&$('#saving')&&!progress.has(id))setStatus(x===100?(saved(now)?'Offline audio':''):'Preparing audio '+x+'%');
      break;
    case 'reconnecting':
      if(now?.id!==id)return;
      reconnecting=true;playing=false;lastTick=0;
      // Keep the timeline at its last confirmed position. Details remain available under Playback tools.
      tick();break;
    case 'time':
      if(now?.id!==id)return;
      if(awaitingSeek){
        if(Math.abs(Number(x)-awaitingSeek.target)>1500&&Date.now()<awaitingSeek.until)return;
        awaitingSeek=null;
      }
      if(reconnecting){
        reconnecting=false;
        if(!progress.has(id))setStatus('');
      }
      if(failedPosition!==null){failedPosition=null;if(!modal.hidden&&modal.dataset.playbackError===id)modal.hidden=true;}
      
      if(!ready){
        busy=false;ready=true;
        historyList=[now,...historyList.filter(t=>t.id!==id)].slice(0,150);save('history',historyList);
        recordListen(now);
        updatePlayer();if(screen==='Player')renderLyricsPreviewCard();
      }
      const durationChanged=y>0&&Math.abs(duration-y)>1500;
      position=Math.max(0,x);duration=y>0?y:duration;playing=z;lastTick=Date.now();
      if(y>0&&listenLog[0]?.id===id&&!listenLog[0].dur){listenLog[0].dur=Math.round(y/1000);save('listenLog',listenLog);}
      if(durationChanged&&!lyricsInFlight.has(id)&&!cachedLyrics(now)&&read('lyricMeta'+id,{}).source==='lrclib'){
        lines=[];const ticket=token;
        if(screen==='Lyrics')showLines('');
        lyricsFor(now).then(v=>{if(ticket===token&&screen==='Lyrics')showLines(v)}).catch(()=>{});
      }
      tick();break;
    case 'next':move(1);break;
    case 'previous':move(-1);break;
    case 'ended':if(now?.id===id)move(1,true);break;
    case 'failed':
      if(now?.id===id){
        const resumePos=Number.isFinite(x)?Math.max(0,x):position;
        awaitingSeek=null;
        // Playback owns source changes. A new direct URL would just reopen the same WebView.
        const reason=typeof y==='string'?y:'playback error';
        failure('Playback stopped at '+clock(resumePos)+' ('+reason+')',resumePos);
        modal.dataset.playbackError=id;
      }break;
    case 'restore':restoreSettings(id);break;
    case 'error':toast(id);break;
    case 'progress':progress.set(id,x);if(id===now?.id)setStatus('Saving offline '+x+'%');break;
    case 'lyrics':save('lyricMeta'+id,{manual:true,version:2});save('lrc'+id,x);lyricsMemCache.set(id,x);if(now?.id===id){lyricsVersion++;showLines(x)}break;
    case 'device':outputDevice={name:id||'This phone',bt:!!x,kind:y||'speaker'};updateDeviceUi();break;
    case 'import':downloads.unshift({id,title:x||'Local audio',artist:y||'On this device',kind:'song'});save('downloads',downloads);if(screen==='Downloads'||screen==='Library')draw(true);else toast('Added to Downloads');break;
    case 'sleep': sleepAt=0;sleepMode='';toast('Sleep timer finished');if(screen==='Player')updatePlayer();break;
    case 'transition': {
      if(!Number.isInteger(id)||!queue[id]||queue[id].id!==x)return;
      index=id;play(0,true);break;
    }
    case 'back':back();break;
  }
}
window.receive=receive;

function theme(){
  const t=themes[prefs.theme]||themes[0],s=document.body.style,bg=prefs.light?t.SolidLightHex:t.SolidDarkHex,fg=prefs.light?t.SolidDarkHex:t.SolidLightHex,accent=prefs.accent||t.AccentHex;
  function mix(a,b,k){return '#'+[1,3,5].map(i=>Math.round(parseInt(a.slice(i,i+2),16)*(1-k)+parseInt(b.slice(i,i+2),16)*k).toString(16).padStart(2,'0')).join('')}
  for(const [key,value] of Object.entries({bg,fg,accent,panel:mix(bg,accent,.24),card:mix(bg,accent,.13),elevated:mix(bg,accent,.30),muted:mix(bg,fg,.68),soft:fg+'1a',font:t.LyricFont+',serif',lyricFont:prefs.font||t.LyricFont+',serif',size:prefs.size+'px',lit:prefs.lit||fg,dim:prefs.dim||mix(bg,fg,.53),align:prefs.layout===1||t.CenterLyrics?'center':'left',glow:t.GlowActiveWords?accent:'transparent'}))s.setProperty('--'+key,value);
}

function sheet(title,choices){
  delete modal.dataset.playbackError;
  const a=$('article');a.replaceChildren(el('h2','',title));
  choices.forEach(([name,fn,key,selected])=>{const b=btn(name,()=>{modal.hidden=true;fn()},key,selected?'active':'');if(key)b.append(name);a.append(b)});
  modal.hidden=false;a.scrollTop=0;
}
modal.onclick=e=>{if(e.target===modal)modal.hidden=true};

function art(t,full=false){
  const a=el('div','art');a.innerHTML=icon('music');
  if(t?.cover?.startsWith('https://')){
    const img=new Image();img.loading=full?'eager':'lazy';img.decoding='async';img.alt='';
    let tries=0;
    img.onload=()=>{
      if(/i\.ytimg\.com/i.test(img.src)&&img.naturalWidth>0&&img.naturalHeight>0){
        const r=img.naturalWidth/img.naturalHeight;
        if(Math.abs(r-4/3)<0.12)img.classList.add('crop43');
        else if(full&&r>=1.5)img.classList.add('crop169');
      }
    };
    img.onerror=()=>{
      if(/i\.ytimg\.com\/vi\//i.test(img.src)&&tries<2){
        tries++;
        if(tries===1&&/\/maxresdefault/i.test(img.src)){img.src=img.src.replace(/\/maxresdefault/i,'/sddefault');return}
        img.src=img.src.replace(/\/(maxresdefault|sddefault)/i,'/hqdefault');
        return;
      }
      img.remove();
    };
    img.src=thumbUrl(t.cover,full);
    a.append(img);
  }
  return a;
}
function thumbUrl(url,full=false){
  return upgradeCover(url,full?1200:480);
}
function meta(t,fn,sub=t.artist){
  const b=btn(t.title,fn,null,'meta');
  const tit=el('b','',t.title);
  const subEl=el('small','');
  if(t.explicit){const e=el('span','badgeE','E');subEl.append(e);}
  subEl.append(sub||'Song');
  b.replaceChildren(tit,subEl);return b;
}
function heart(t){
  const b=btn(isLiked(t)?'Unlike':'Like',()=>{
    liked=isLiked(t)?liked.filter(x=>x.id!==t.id):[t,...liked];save('liked',liked);
    if(origin==='Liked Songs'){queue=queue.filter(x=>x.id===now?.id||isLiked(x));index=queue.findIndex(x=>x.id===now?.id);original=original.filter(x=>isLiked(x));persist()}
    draw(true);updatePlayer();
  },'heart',isLiked(t)?'liked':'');b.innerHTML=icon('heart',isLiked(t));return b;
}
function addList(t){
  sheet('Add to playlist',[['New playlist',()=>{modal.hidden=false;const a=$('article'),input=el('input');input.placeholder='Playlist name';a.replaceChildren(input,btn('Create',()=>{if(input.value.trim()){lists.push({title:input.value.trim(),tracks:t?[t]:[]});save('lists',lists);modal.hidden=true;go('Library')}}));input.focus()},'plus'],
  ...lists.map(l=>[l.title,()=>{if(t&&!l.tracks.some(x=>x.id===t.id))l.tracks.push(t);save('lists',lists);toast('Saved to '+l.title)}])]);
}
function menu(t,i=-1){
  const actions=[['Play next',()=>enqueue(t,true),'next'],['Add to queue',()=>enqueue(t,false),'queue'],['Add to playlist',()=>addList(t),'plus'],[isLiked(t)?'Remove from Liked Songs':'Save to Liked Songs',()=>heart(t).click(),'heart']];
  if(t.studio)actions.push(['After Hours',()=>go('After Hours'),'music']);
  else if(saved(t)){
    if(!t.id.startsWith('local-'))actions.push(['Save tagged copy to Music folder',()=>call('exportDownload',t.id).then(msg=>toast(msg||'Saved to Music/Sonora')).catch(e=>toast(e.message)),'download']);
    actions.push(['Remove offline copy',()=>sheet('Remove '+t.title+' from Downloads?',[['Remove',async()=>{
      await call('delete',t.id).catch(()=>{});downloads=downloads.filter(x=>x.id!==t.id);save('downloads',downloads);
      if(t.id.startsWith('local-')){
        liked=liked.filter(x=>x.id!==t.id);save('liked',liked);historyList=historyList.filter(x=>x.id!==t.id);save('history',historyList);
        lists.forEach(l=>l.tracks=l.tracks.filter(x=>x.id!==t.id));save('lists',lists);
        if(now?.id===t.id){cmd('stop');queue=[];now=null;index=0;go('Downloads')}
        else{queue=queue.filter(x=>x.id!==t.id);index=queue.indexOf(now)}persist();
      }draw(true);updatePlayer()}]])]);
  }
  else if(downloadable(t))actions.push(['Download offline (with tags)',()=>download(t),'download']);
  if(screen==='Queue'&&i!==index)actions.push(['Remove from queue',()=>{queue.splice(i,1);if(i<index)index--;persist();draw(true)}]);
  if(screen==='Playlist')actions.push(['Remove from playlist',()=>{args[0].tracks.splice(i,1);save('lists',lists);draw(true)}]);
  if(online(t))actions.push(['Start song radio',()=>start([t],0,'Radio'),'music'],['Share song',()=>cmd('invite','https://music.youtube.com/watch?v='+t.id)]);
  sheet(t.title,actions);
}
function enqueue(t,next){
  if(!now)return start([t],0,'Queue');
  if(origin==='Liked Songs'&&!isLiked(t))return toast('Like this song first');
  queue.splice(next?index+1:queue.length,0,t);if(shuffle)original.push(t);persist();toast('Added to queue');if(screen==='Queue')draw(true);
}

const downloadable=t=>t&&!t.id.startsWith('ms-')&&(t.source==='Audius'?!!t.downloadURL:!!t.url||online(t)||t.id.startsWith('mod::'));
function offlineOptions(t,reason){
  sheet(reason,[
    ['Use my audio file for this song',()=>cmd('linkAudio',t),'download'],
    ['Retry download',()=>download(t),'refresh'],
    ['Open Downloads',()=>go('Downloads'),'download']
  ]);
}
async function download(t,batch=false){
  if(saved(t)||progress.has(t.id))return;
  if(!downloadable(t)){if(!batch)toast('Stream-only track');return false;}
  progress.set(t.id,0);toast('Downloading '+t.title);
  try{
    let directUrl=t.downloadURL||t.url||'';
    let lrc='';
    try{lrc=cachedLyrics(t)||await lyricsFor(t);}catch{}
    const payload={
      url:directUrl,
      title:t.title||'',
      artist:t.artist||'',
      album:t.album||'',
      cover:t.cover||'',
      lyrics:lrc||'',
      moduleUrl:prefs.moduleUrl||'',
      region:prefs.region||'IN',
      lang:prefs.language||'en',
      duration:expectedSeconds(t)||0,
      maxKbps:prefs.low?85:9999
    };
    await call('save',t.id,JSON.stringify(payload));
    downloads=[t,...downloads.filter(x=>x.id!==t.id)];save('downloads',downloads);toast('Saved '+t.title+' offline');
    return true;
  }catch(e){
    streamCache.delete(t.id+'|'+(prefs.low?'low':'hi'));
    if(!batch)toast('Could not download '+t.title+' right now. Please try again.');
    return false;
  }
  finally{progress.delete(t.id);if(['Downloads','Player','Library','Search'].includes(screen))draw(true)}
}

function start(tracks,i,source){
  if(!tracks[i])return;
  if(source==='Search'&&prefs.auto&&online(tracks[i])&&!tracks.some(t=>t.autoplay)){tracks=[tracks[i]];i=0}
  origin=source;queue=tracks.slice();index=i;original=queue.slice();shuffle=false;play();
}
// Autoplay continuation (BitChord-style "queue keeps going"): anything except
// explicitly closed lists keeps pulling related songs into the queue.
const AUTOPLAY_EXEMPT=['Liked Songs','Downloads','History','After Hours'];
const MAX_QUEUED_AUTOPLAY=10;
function autoplayAllowed(){return prefs.auto&&!!now&&online(now)&&!AUTOPLAY_EXEMPT.includes(origin)}

// BitChord's QueueBuilder: radio/watch queues often repeat the same recording
// under audio + video ids, and lean on the seed artist. Dedupe on normalised
// title + shared artist, cap per-artist picks, and keep at most 10 AutoPlay
// tracks queued ahead of the current one.
function normTitle(raw){
  return String(raw||'').toLowerCase().split(' | ')[0]
    .replace(/\((?:official|lyric|lyrics|lyrical|audio|video|visuali[sz]er|full song|hd|4k)[^)]*\)/g,' ')
    .replace(/\(from[^)]*\)/g,' ')
    .replace(/\[[^\]]*\]/g,' ')
    .replace(/\b(?:official (?:video|audio|music video)|lyrical video|full video|4k video)\b/g,' ')
    .replace(/[^\p{L}\p{N}]+/gu,' ').replace(/\s+/g,' ').trim();
}
function artistSet(raw){
  return new Set(String(raw||'').toLowerCase().replace(/\s*-\s*topic\b/g,' ')
    .split(/[,&;]|\sfeat\.?\s|\sft\.?\s|\sft\s|\sx\s|\swith\s/i)
    .map(x=>x.replace(/[^\p{L}\p{N}]+/gu,' ').replace(/\s+/g,' ').trim()).filter(Boolean));
}
function sameRecording(a,b){
  if(a.id===b.id)return true;
  const ta=normTitle(a.title);
  if(!ta||ta!==normTitle(b.title))return false;
  const la=artistSet(a.artist),lb=artistSet(b.artist);
  if(!la.size||!lb.size)return true;
  for(const x of la)if(lb.has(x))return true;
  return false;
}
function pickAutoplay(existing,candidates,seed,limit=MAX_QUEUED_AUTOPLAY){
  const taken=existing.slice(),seedArtists=artistSet(seed?.artist),counts=new Map(),out=[];
  const pending=candidates.filter(Boolean);
  let last=seedArtists;
  while(pending.length&&out.length<limit){
    const i=pending.findIndex(t=>![...artistSet(t.artist)].some(a=>last.has(a)));
    const c=pending.splice(Math.max(0,i),1)[0];
    if(!c||c.kind!=='song'||!visible(c)||!/^[A-Za-z0-9_-]{11}$/.test(c.id||''))continue;
    if(taken.some(x=>sameRecording(x,c)))continue;
    const arts=[...artistSet(c.artist)].sort(),key=arts[0];
    if(key){
      const cap=arts.some(a=>seedArtists.has(a))?4:2;
      if((counts.get(key)||0)>=cap)continue;
      counts.set(key,(counts.get(key)||0)+1);
    }
    last=artistSet(c.artist);taken.push(c);out.push({...c,autoplay:true});
  }
  return out;
}
function autoCount(){let c=0;for(let i=index+1;i<queue.length;i++)if(queue[i].autoplay)c++;return c}
async function relatedSongs(t){
  const data=await nextData(t).catch(()=>null);
  const panel=first(data||{},'playlistPanelRenderer');
  const songs=items(panel?.contents||data);
  if(pickAutoplay(queue,songs,t,1).length)return songs;
  // A radio playlist can be empty or exhausted. Try the video's watch queue.
  const fallback=await api('next',{videoId:t.id,isAudioOnly:true,enablePersistentPlaylistPanel:true});
  return items(first(fallback,'playlistPanelRenderer')?.contents||fallback);
}
function topUpAutoplay(t,n=token){
  if(!t||!autoplayAllowed())return Promise.resolve(0);
  if(autoCount()>=MAX_QUEUED_AUTOPLAY)return Promise.resolve(0);
  return relatedSongs(t).then(songs=>{
    if(n!==token||now?.id!==t.id||!autoplayAllowed())return 0;
    const fresh=pickAutoplay(queue,songs,t,MAX_QUEUED_AUTOPLAY-autoCount());
    if(!fresh.length)return 0;
    queue.push(...fresh);
    persist();
    setTimeout(prefetchNext,100);
    if(screen==='Queue')draw(true);
    return fresh.length;
  }).catch(()=>0);
}

async function play(resumeAtMs=0,adopted=false){
  awaitingSeek=null;lyricShift=read('shift'+queue[index]?.id,0);
  const n=++token;now=queue[index];if(!now)return;
  streamInfo=null;
  const startAt=Math.max(0,Number(resumeAtMs)||0);
  if(modal.dataset.playbackError){modal.hidden=true;delete modal.dataset.playbackError;}
  failedPosition=null;reconnecting=false;
  position=startAt;if(!startAt)duration=0;playing=false;ready=false;busy=true;loop=[];radio=[];lines=[];lyricsVersion++;
  const t=now;
  try{
    if(!adopted){
      const next=repeat===2?-1:step(queue,index,1,repeat,true);
      cmd('play',{...t,url:saved(t)?'':(t.url||''),resumeAt:startAt,options:prefs,
        queuedNext:next>=0&&next!==index?{index:next,track:queue[next]}:null});
    }
  }
  catch(e){failure(e.message,startAt);return}
  if(!saved(t)&&t.url)setStatus('Preparing audio');
  persist();syncAlbumColors(now);updatePlayer();
  setTimeout(prefetchNext,350);
  if(['Queue','Lyrics','Player'].includes(screen))draw(true);
  const lrcPromise=lyricsFor(t).catch(()=>'');
  lrcPromise.then(v=>{
    if(n!==token||!v)return;
    if(screen==='Lyrics'&&!lines.length)showLines(v);
    if(screen==='Player')renderLyricsPreviewCard();
  });
  try{
    if(online(t)&&prefs.sponsor)skipAds(t,n);
    if(autoplayAllowed()) topUpAutoplay(t,n);
    else radio=[];
    const nxt=queue[index+1];
    if(nxt&&nxt.id!==t.id&&!lyricsMemCache.has(nxt.id)&&!read('lrc'+nxt.id,'')){
      setTimeout(()=>{if(n===token&&playing&&!reconnecting&&(saved(t)||streamInfo?.bufferMs>=6000))lyricsFor(nxt).catch(()=>{});},5000);
    }
  }catch(e){if(n===token)failure(e.message,startAt)}
}

function failure(message='Audio stream unavailable',resumePos=0){
  failedPosition=position=resumePos;lastTick=0;reconnecting=false;
  if(!progress.has(now.id))setStatus('Stopped at '+clock(position));
  busy=ready=playing=false;updatePlayer();
  const actions=[[resumePos?'Retry from '+clock(resumePos):'Retry',()=>play(resumePos),'refresh'],['Next song',()=>move(1),'next'],['Search another version',()=>alternatives(now),'search']];
  sheet(message,actions);
}
async function skipAds(t,n){
  try{const result=await json('https://sponsor.ajay.app/api/skipSegments?videoID='+enc(t.id)+'&categories='+enc('["sponsor","music_offtopic","intro","outro"]'));if(n===token&&prefs.sponsor)cmd('skip',result.map(x=>x.segment.map(v=>Math.round(v*1000))))}catch{}
}
function move(delta,auto=false){
  if(!now)return;
  if(auto&&repeat===2){cmd('seek',0);cmd('start');return}
  if(delta>0&&index===queue.length-1&&repeat!==1&&prefs.auto&&origin!=='Liked Songs'){
    if(radio.length){queue.push(...radio.splice(0));persist();}
    else if(autoplayAllowed()){
      // Suggestions had not arrived yet: fetch them now, then keep the queue going.
      const n=token;
      busy=true;updatePlayer();
      topUpAutoplay(now,n).then(()=>{
        if(n!==token)return;
        busy=false;
        if(!queue[index+1]){playing=false;tick();toast('No more suggestions');return}
        index++;play();
      });
      return;
    }
  }
  const j=step(queue,index,delta,repeat,auto);
  if(j<0){playing=false;cmd('pause');cmd('seek',0);tick();return}
  if(j===index&&ready){cmd('seek',0);cmd('start');return}
  index=j;play();
}
function toggle(){if(reconnecting||ready)cmd('toggle');else if(!busy)play(failedPosition??0)}

function toggleShuffle(){
  if(!shuffle){original=queue.slice();const tail=shuffled(queue.slice(index+1),prefs.smart);if(prefs.smart&&origin!=='Liked Songs'&&origin!=='Downloads'){for(let j=2;j<tail.length&&radio.length;j+=4)tail.splice(j,0,radio.shift())}queue=[...queue.slice(0,index+1),...tail]}
  else{const tail=queue.slice(index+1);queue=[...queue.slice(0,index+1),...tail.filter(t=>original.includes(t)).sort((a,b)=>original.indexOf(a)-original.indexOf(b))]}
  shuffle=!shuffle;persist();draw(true);
}
function updatePlayer(){
  mini.hidden=!now||screen==='Player'||screen==='Lyrics';
  document.body.classList.toggle('hasMini',!mini.hidden);
  if(!now)return;
  const miniArt=art(now);
  const miniMeta=meta(now,()=>go('Player'),busy?'Loading audio...':now.artist);
  miniArt.onclick=()=>go('Player');
  const toggleBtn=btn('Play or pause',toggle,'play','toggle miniCtrl');
  const nextBtn=btn('Next',()=>move(1),'next','miniCtrl');
  mini.replaceChildren(miniArt,miniMeta,toggleBtn,nextBtn);
  updateDeviceUi();tick();
}
{
  let mY=0,mX=0,mAt=0,mTrack=false;
  mini.addEventListener('touchstart',e=>{
    if(!e.touches||e.touches.length!==1||e.target?.closest?.('button'))return;
    mY=e.touches[0].clientY;mX=e.touches[0].clientX;mAt=Date.now();mTrack=true;
  },{passive:true});
  mini.addEventListener('touchend',e=>{
    if(!mTrack||!e.changedTouches?.length)return;mTrack=false;
    const dy=e.changedTouches[0].clientY-mY,dx=e.changedTouches[0].clientX-mX;
    if(dy<-32&&Math.abs(dy)>Math.abs(dx)&&Date.now()-mAt<450)go('Player');
  },{passive:true});
}
const clock=n=>Math.floor(n/60000)+':'+String(Math.floor(n/1000)%60).padStart(2,'0');
function tick(){
  document.body.classList.toggle('playing',playing);
  mini.style.setProperty('--bar',(duration?100*position/duration:0)+'%');
  document.querySelectorAll('.toggle').forEach(b=>{if(b.dataset.state!==String(playing)){b.dataset.state=playing;b.innerHTML=icon(playing?'pause':'play',true)}});
  if($('#seek')&&!scrubbing){
    $('#seek').max=duration||1;$('#seek').value=position;
    $('#elapsed').textContent=clock(position);
    $('#duration').textContent=clock(duration);
  }
  if($('#lyricSeek')&&!scrubbing){$('#lyricSeek').max=duration||1;$('#lyricSeek').value=position;$('#lyricClock').textContent=clock(position);$('#lyricEnd').textContent=clock(duration)}
  if(screen==='Lyrics')sync();
  if(screen==='Player')updateLyricsPreviewLine();
}

let scrubbing=false;
function releaseScrub(){scrubbing=false;}
for(const event of ['pointerup','pointercancel','touchend','touchcancel','blur'])
  document.addEventListener(event,releaseScrub,true);
function deviceLabel(){
  const n=outputDevice.name||'This phone';
  return (outputDevice.bt?'🎧 Bluetooth · ':outputDevice.kind==='wired'?'🎧 ':'🔊 ')+n;
}
function updateDeviceUi(){
  const bar=$('#spDeviceBar');
  if(bar){
    bar.className='spDeviceBar'+(outputDevice.bt?' bt':'');
    bar.replaceChildren();
    if(outputDevice.bt){const dot=el('span','spDeviceDot');bar.append(dot);}
    bar.append(deviceLabel());
  }
  if(now&&!mini.hidden){
    const sm=mini.querySelector('.meta small');
    if(sm)sm.textContent=busy?'Loading audio...':(outputDevice.bt?('🎧 '+outputDevice.name):now.artist);
  }
}
function renderLyricsPreviewCard(){
  const card=$('.spLyricsCard');if(card&&now&&albumColors&&window.SonoraLyricsStage)card.style.background=SonoraLyricsStage.buildBackdropGradient(albumColors[0],albumColors[1]);
  updateLyricsPreviewLine();
}
function updateLyricsPreviewLine(){
  const curEl=$('.spLyricsPreview'),nxtEl=$('.spLyricsPreviewNext');if(!curEl||!now)return;
  if(!lines.length){
    const raw=cachedLyrics(now);
    if(raw)lines=parseLyrics(raw);
  }
  if(!lines.length){curEl.textContent='Tap to open live synced lyrics';if(nxtEl)nxtEl.textContent='';return;}
  const i=lines[0].at!=null?activeLine(lines,position+prefs.offset+lyricShift):0;
  if(i<0){curEl.textContent='Instrumental';if(nxtEl)nxtEl.textContent=lines[0].words;return;}
  curEl.textContent=lines[i]?.words||'• • •';
  if(nxtEl)nxtEl.textContent=lines[i+1]?.words||'';
}

function attachPlayerSwipeDown(p){
  let startY=0,startX=0,startAt=0,dragging=false,dy=0;
  const reset=()=>{
    dragging=false;dy=0;
    p.style.transition='transform .24s cubic-bezier(.22,1,.36,1),opacity .22s ease';
    p.style.transform='translateY(0)';p.style.opacity='1';
  };
  p.addEventListener('touchstart',e=>{
    if(!e.touches||e.touches.length!==1)return;
    if(e.target?.closest?.('input,button'))return;
    startY=e.touches[0].clientY;startX=e.touches[0].clientX;startAt=Date.now();dy=0;
    dragging=main.scrollTop<=2;
  },{passive:true});
  p.addEventListener('touchmove',e=>{
    if(!dragging||!e.touches?.length)return;
    const curY=e.touches[0].clientY-startY,curX=e.touches[0].clientX-startX;
    if(curY<0||Math.abs(curX)>Math.abs(curY)+16){if(dy===0)dragging=false;return}
    if(curY>8){
      dy=curY;
      p.style.transition='none';
      p.style.transform='translateY('+dy+'px)';
      p.style.opacity=String(Math.max(0.45,1-dy/620));
    }
  },{passive:true});
  p.addEventListener('touchend',()=>{
    if(!dragging)return;
    const fast=dy>42&&Date.now()-startAt<260;
    if(dy>96||fast){
      dragging=false;
      p.style.transition='transform .2s cubic-bezier(.3,0,.7,1),opacity .18s ease';
      p.style.transform='translateY(100vh)';p.style.opacity='0';
      setTimeout(()=>{if(screen==='Player')back()},170);
    }else reset();
  },{passive:true});
  p.addEventListener('touchcancel',reset,{passive:true});
}

function player(){
  syncAlbumColors(now);
  const p=el('div','player npPlayer');
  const backdrop=el('div','npBackdrop');
  if(now.cover?.startsWith('https://')){
    const bgImg=new Image();bgImg.className='npBlurImg';bgImg.alt='';
    bgImg.onerror=()=>bgImg.remove();
    bgImg.src=thumbUrl(now.cover,true);
    backdrop.append(bgImg);
  }
  const scrim=el('div','npBackdropScrim');backdrop.append(scrim);

  const top=el('div','spPlayerTop npHeader');
  const grab=el('span','npGrabber');
  const topTitle=el('small','',('Playing from '+(origin||'Arctic hood')));
  const downBtn=btn('Minimize to mini player',back,'down','npDownBtn');
  top.append(downBtn,el('div','npGrabWrap'),btn('More',()=>menu(now),'more','npTopMore'));
  top.children[1].append(grab,topTitle);

  const hero=el('div','npHero');
  const c=el('div','cover npCover');
  if(themes[prefs.theme].SpinningRecord)c.classList.add('spin');
  c.append(art(now,true));
  const stagePill=btn('Lyrics Stage',()=>go('Lyrics'),'music','npStagePill');
  stagePill.innerHTML=icon('music',true)+'<span>Lyrics Stage</span>';
  hero.append(c,stagePill);

  const body=el('div','npBody');
  const m=el('div','line npTitleRow');
  m.append(meta(now,()=>menu(now)),heart(now),btn('Queue',()=>go('Queue'),'queue'),btn('More',()=>menu(now),'more','npMoreBtn'));

  const s=el('input');s.type='range';s.id='seek';s.setAttribute('aria-label','Seek');
  s.oninput=()=>{scrubbing=true;$('#elapsed').textContent=clock(+s.value)};
  s.onchange=()=>{scrubbing=false;cmd('seek',+s.value)};s.onpointercancel=()=>scrubbing=false;
  const time=el('div','flex');time.innerHTML='<small id="elapsed"></small><small id="duration"></small>';

  const controls=el('div','flex controls');
  controls.append(
    btn('Shuffle',toggleShuffle,'shuffle',shuffle?'active':''),
    btn('Previous',()=>move(-1),'previous'),
    btn('Play or pause',toggle,'play','toggle primary'),
    btn('Next',()=>move(1),'next'),
    btn('Repeat',()=>{repeat=(repeat+1)%3;save('repeat',repeat);persist();draw(true);toast(['Repeat off','Repeat all','Repeat one'][repeat])},repeat===2?null:'repeat',repeat?'active':'')
  );
  if(repeat===2)controls.lastChild.textContent='↻ 1';

  const more=el('div','flex npOldMore');
  more.append(
    btn('Lyrics Stage',()=>go('Lyrics'),'lyrics'),
    btn('Sleep timer',openSleepSheet,'clock',sleepAt>Date.now()||sleepMode==='track'?'active':''),
    btn('Equalizer',()=>go('Equalizer'),'settings'),
    saved(now)?btn('Saved',()=>go('Downloads'),'download','active'):btn('Download',()=>download(now),'download'),
    btn('Tools',tools,'more')
  );

  const infoText=progress.has(now.id)?'Saving offline...':saved(now)?'Downloaded • Playing offline audio':'';
  const info=el('p','',infoText);info.id='saving';info.hidden=!infoText;info.style.textAlign='center';info.style.fontSize='12px';
  const devBar=el('div','spDeviceBar'+(outputDevice.bt?' bt':''));devBar.id='spDeviceBar';

  const lyrCard=el('div','spLyricsCard');
  lyrCard.onclick=()=>go('Lyrics');
  const lHead=el('div','spLyricsCardHead');
  lHead.append(el('span','','Lyrics • '+styles[prefs.style]),el('span','spLyricsPill','Open Stage ↗'));
  lyrCard.append(lHead,el('div','spLyricsPreview','Loading lyrics...'),el('div','spLyricsPreviewNext',''));

  body.append(m,s,time,controls,more,devBar,info,lyrCard);
  p.append(backdrop,top,hero,body);
  main.append(p);
  attachPlayerSwipeDown(p);
  updateDeviceUi();renderLyricsPreviewCard();tick();
}

function playbackInfo(){
  const info=streamInfo||{},m=read('lyricMeta'+now.id,{});
  const text=['Position '+clock(position)+' / '+clock(duration),
    'Player '+(info.player||(saved(now)?'Offline':'Connecting')),
    'Buffer '+(info.bufferMs>=0?(info.bufferMs/1000).toFixed(1)+' s':'Unknown'),
    'First progress '+(info.startMs>0?(info.startMs/1000).toFixed(1)+' s':'Pending'),
    'Reconnects '+(info.retries||0),'Last interruption '+(info.reason||'None'),
    'Lyrics '+(m.manual?'Imported':m.source||'Pending')+' / '+(prefs.offset+lyricShift)+' ms'];
  sheet('Playback details',[['Refresh',playbackInfo],['Close',()=>{}]]);
  const report=el('p','',text.join('\n'));report.style.whiteSpace='pre-line';report.style.lineHeight='1.7';
  $('article').children[0].after(report);
}
function sleepLabel(){
  if(sleepMode==='track')return 'After this track';
  if(sleepAt>Date.now()){
    const sec=Math.ceil((sleepAt-Date.now())/1000);
    return Math.floor(sec/60)+':'+String(sec%60).padStart(2,'0');
  }
  return 'Off';
}
function openSleepSheet(){
  sheet('Sleep timer ('+sleepLabel()+')',[
    ['Stop after this track',()=>{
      if(!now)return toast('Choose a track first');
      sleepAt=0;sleepMode='track';cmd('sleep','track');toast('Stops after this track');
    },'clock',sleepMode==='track'],
    ...[0,5,10,15,30,45,60,90].map(n=>[n?n+' minutes':'Off',()=>{
      sleepMode='';sleepAt=n?Date.now()+n*60000:0;cmd('sleep',n*60000);toast(n?'Sleep timer set ('+n+' min with fade)':'Sleep timer off');
    },null,n===0?!sleepAt&&sleepMode!=='track':false])
  ]);
}
function openSpeedSheet(){
  sheet('Playback speed ('+prefs.speed+'×)',[0.5,0.75,1,1.25,1.5,1.75,2].map(v=>[v+'×'+(v===1?' (Normal)':''),()=>{
    prefs.speed=v;save('settings',prefs);cmd('options',prefs);toast('Speed '+v+'×');
  },null,prefs.speed===v]));
}
function openCrossfadeSheet(){
  sheet('Crossfade ('+(prefs.crossfade?prefs.crossfade+'s':'Gapless')+')',[0,2,4,6,8,10,12].map(v=>[v?v+' seconds':'0s (Gapless)',()=>{
    prefs.crossfade=v;save('settings',prefs);cmd('options',prefs);toast(v?'Crossfade '+v+'s':'Gapless enabled');
  },null,prefs.crossfade===v]));
}
function tools(){
  sheet('Playback tools',[
    ['Playback speed ('+prefs.speed+'×)',openSpeedSheet],
    ['Crossfade ('+(prefs.crossfade?prefs.crossfade+'s':'Gapless')+')',openCrossfadeSheet],
    ['Skip silence: '+(prefs.skipSilence?'On':'Off'),()=>{prefs.skipSilence=!prefs.skipSilence;save('settings',prefs);cmd('options',prefs);toast('Skip silence '+(prefs.skipSilence?'enabled':'off'))}],
    ['Sleep timer ('+sleepLabel()+')',openSleepSheet,'clock'],
    ['Equalizer & Pitch',()=>go('Equalizer')],
    ['Playback details',playbackInfo],
    [loop.length===2?'Clear A-B loop':loop.length?'Set loop B end':'Set loop A start',()=>{if(loop.length===2)loop=[];else if(!loop.length||position>loop[0]+300)loop.push(position);else return toast('Pick a later end point');cmd('loop',loop);toast(['Loop cleared','Point A set','Loop active'][loop.length])}],
    ['Settings',()=>go('Settings')]
  ]);
}

function go(name,...params){
  if(stage&&name!=='Lyrics')stage=false;
  if(screen!==name)stack.push([screen,args,main.scrollTop]);
  if(stack.length>24)stack.shift();
  screen=name;args=params;if(name!=='Lyrics')stage=false;draw();
}
function back(){
  if(!modal.hidden){modal.hidden=true;return}
  if(stage){stage=false;draw();return}
  if(!stack.length)return cmd('exit');
  const top=stack.pop();screen=top[0];args=top[1];draw();main.scrollTop=top[2];
}

function rail(title,tracks,source=screen){
  if(!tracks.length)return;
  const r=el('div','rail'),songs=tracks.filter(t=>t.kind==='song');
  for(const t of tracks.slice(0,20)){
    const b=btn(t.title,()=>t.kind==='song'?start(songs,songs.indexOf(t),source):go('Detail',t),null,'card '+t.kind);
    b.replaceChildren(art(t),el('b','',t.title),el('small','',t.artist));r.append(b);
  }
  main.append(el('h2','',title),r);
}

function rows(tracks,source=screen,numbered=false){
  if(!tracks.length){main.append(el('p','','No songs here yet.'));return}
  const list=el('div');
  if(source!=='Queue'&&source!=='Search'&&source!=='Continue'&&tracks.length>1){
    const actions=el('div','rail');
    actions.append(btn('Play all',()=>start(tracks,0,source),null,'primary'),btn('Shuffle',()=>start(shuffled(tracks,prefs.smart),0,source),null,'chip'));
    if(source!=='Downloads'&&source!=='After Hours'&&tracks.some(downloadable))actions.append(btn('Download all',async()=>{let failed=0;for(const t of tracks.filter(downloadable))if(!saved(t)&&!await download(t,true))failed++;if(failed)toast(failed+' tracks unavailable offline')},null,'chip'));
    main.append(actions);
  }
  tracks.forEach((t,i)=>{
    const isSong=t.kind==='song'||!t.kind;
    const isCur=isSong&&(source==='Queue'?i===index:t.id===now?.id);
    const row=el('div','row'+(isCur?' current':''));
    const select=()=>{if(!isSong)return go('Detail',t);if(source==='Queue'){index=i;play()}else start(tracks.filter(x=>x.kind==='song'||!x.kind),tracks.filter(x=>x.kind==='song'||!x.kind).indexOf(t),source)};
    const cover=art(t);cover.onclick=select;
    if(numbered)row.append(el('span','rankNo',String(i+1)));
    const sub=isSong?((saved(t)?'↓ ':'')+(t.artist||'')+(t.album?' • '+t.album:'')+(t.durText?' • '+t.durText:'')):(t.artist||t.kind);
    const act=el('div','rowActions');
    if(isSong)act.append(heart(t));
    act.append(btn('Options',()=>menu(t,i),'more'));
    row.append(cover,meta(t,select,sub),act);
    list.append(row);
  });
  main.append(list);
}

function renderSpotifyHomeQuickGrid(songs){
  const g=el('div','spQuickGrid');
  const likedTile=el('button','spQuickTile likedTile');
  likedTile.onclick=()=>liked.length?start(liked,0,'Liked Songs'):go('Liked Songs');
  const lh=el('div','art');lh.innerHTML=icon('heart',true);
  likedTile.append(lh,el('span','','Liked Songs'));
  g.append(likedTile);

  const picks=[];const seen=new Set();
  for(const item of [...historyList,...songs,...studio]){
    if(picks.length>=5)break;
    if(!item||seen.has(item.id))continue;seen.add(item.id);picks.push(item);
  }
  picks.forEach((t,idx)=>{
    const tile=el('button','spQuickTile');
    tile.onclick=()=>start(picks,idx,'Home');
    tile.append(art(t),el('span','',t.title));
    g.append(tile);
  });
  const f=$('.spFilters');
  if(f&&f.parentNode===main&&f.nextSibling)main.insertBefore(g,f.nextSibling);
  else main.append(g);
}

const cache=new Map();
async function catalog(n,title,endpoint,body,region,force=false){
  const key=JSON.stringify([endpoint,body,region,prefs.region,prefs.language]);
  const msg=el('p','','Loading '+title+'...');main.append(msg);
  try{
    let result=cache.get(key);
    if(!result||force){
      const data=await api(endpoint,body,region);
      const groups=findAll(data,'musicCarouselShelfRenderer').map(r=>({title:txt(first(r.header,'title')),tracks:items(r.contents)}));
      result={all:items(data),groups};cache.set(key,result);if(cache.size>25)cache.delete(cache.keys().next().value);
    }
    if(n!==page)return;
    const all=result.all.filter(visible),songs=all.filter(t=>t.kind==='song');
    if(!all.length)throw Error('No results found');
    msg.remove();
    if(title==='Home'){
      if(homeFilter==='All'||homeFilter==='Music'){
        const oldG=$('.spQuickGrid');
        if(oldG)oldG.remove();
        renderSpotifyHomeQuickGrid(songs);
        if(songs.length)rail('Quick picks',songs,'Home');
      }
      if(homeFilter==='All'||homeFilter==='Mixes'){
        for(const kind of ['artist','album','playlist'])rail({artist:'Suggested artists',album:'Albums for you',playlist:'Made for you'}[kind],all.filter(t=>t.kind===kind&&!/mix(es)?\b/i.test(t.title)));
      }
      if(songs.length){main.append(el('h2','','Popular songs'));rows(songs.slice(0,8),'Home',true);}
    }else if(title==='Trending worldwide'){
      if(songs.length)rail(title,songs,title);
      else{
        const chart=all.find(x=>x.kind==='playlist'&&/global|world/i.test(x.title))||all.find(x=>x.kind==='playlist');
        if(!chart)return rail('Global charts',all,title);
        if(!result.global)result.global=items(await api('browse',{browseId:chart.id},'ZZ'));
        if(n===page){const top=result.global.filter(x=>x.kind==='song'&&visible(x));rail(top.length?title:'Global charts',top.length?top:[chart],title)}
      }
    }else if(title==='Search'){
      // SPOTIFY SEARCH: ALWAYS show Songs FIRST at the very top! Never put albums above songs.
      const type=args[1]||'Songs';
      if(songs.length&&(type==='Songs'||type==='All')){
        main.append(el('h2','','Songs'));
        rows(songs,'Search');
      }
      if(type!=='Songs'){
        for(const kind of ['artist','playlist','album']){
          if(type==='All'||type.toLowerCase().startsWith(kind)){
            const matched=all.filter(t=>t.kind===kind);
            if(matched.length)rail({artist:'Artists',album:'Albums',playlist:'Playlists'}[kind],matched);
          }
        }
      }
      if(!songs.length&&type==='Songs'){
        main.append(el('p','','No song matches found.'));
      }
    }else{
      for(const group of result.groups)if(group.title&&group.tracks.some(t=>t.kind!=='song'))rail(group.title,group.tracks.filter(visible));
      if(!result.groups.length){const browse=all.filter(t=>t.kind!=='song');for(let i=0;i<browse.length;i+=15)rail(i?'More':'Explore',browse.slice(i,i+15));}
      if(songs.length){main.append(el('h2','','Songs'));rows(songs,title)}
    }
  }catch(e){if(n===page){if(!msg.isConnected)main.append(msg);msg.textContent=title+' - '+e.message;msg.append(btn('Retry',()=>draw(false,true),'refresh'))}}
}

function search(n){
  const wrap=el('div','spSearchWrap'),form=el('form','spSearchBox'),input=el('input'),
    clear=btn('Clear search',()=>{input.value='';args=[];draw()},null,'clearBtn'),
    suggest=el('div','suggestBox'),types=el('div','spFilters'),submitBtn=el('button');
  const iconSpan=name=>{const s=el('span');s.innerHTML=icon(name);return s};
  clear.textContent='×';clear.hidden=!args[0];
  input.type='search';input.placeholder='What do you want to play?';input.value=args[0]||'';
  input.setAttribute('enterkeyhint','search');input.autocomplete='off';input.spellcheck=false;
  submitBtn.type='submit';submitBtn.hidden=true;submitBtn.setAttribute('aria-label','Search');
  suggest.hidden=true;

  async function submit(q,type=args[1]||'Songs'){
    q=String(q||'').trim();
    if(!q)return;
    const yt=/^(?:https?:\/\/)?(?:www\.|m\.)?(?:music\.)?youtube\.com\/watch\?(?:[^ ]*?v=)([\w-]{11})|^(?:https?:\/\/)?youtu\.be\/([\w-]{11})/i.exec(q);
    const sp=/^https:\/\/open\.spotify\.com\/(?:intl-[a-z]+\/)?track\/[\w]+/.exec(q);
    if(yt||sp){
      try{
        const url=yt?'https://www.youtube.com/watch?v='+(yt[1]||yt[2]):q;
        const info=await json('https://www.youtube.com/oembed?url='+enc(url)+'&format=json');
        if(!info.title)throw Error();
        q=info.title;type='Songs';
      }catch{return toast('Enter a song title to search')}
    }
    suggest.hidden=true;
    save('queries',[q,...read('queries',[]).filter(x=>x!==q)].slice(0,12));
    args=[q,type];draw();
  }
  form.onsubmit=e=>{e.preventDefault();submit(input.value)};
  let timer;
  input.oninput=()=>{
    clearTimeout(timer);
    const q=input.value.trim();
    clear.hidden=!q;
    suggest.replaceChildren();
    suggest.hidden=true;
    if(!q)return;
    const mem=read('queries',[]).filter(x=>x.toLowerCase().includes(q.toLowerCase())).slice(0,3);
    const recentRow=m=>{
      const sr=btn(m,()=>submit(m,'Songs'),null,'suggestRow');
      const ic=iconSpan('clock');
      const t=el('div','suggestTxt');t.append(el('b','',m),el('small','','Recent search'));
      sr.replaceChildren(ic,t);
      return sr;
    };
    mem.forEach(m=>suggest.append(recentRow(m)));
    suggest.hidden=!suggest.children.length;
    if(q.length<2)return;
    // Searching… row so the box never looks stuck, then live playable songs.
    const loading=el('div','suggestLoading');
    loading.append(el('small','','Searching “'+q+'”…'));
    suggest.append(loading);suggest.hidden=false;
    const token=++suggestToken;
    timer=setTimeout(async()=>{
      let sData=null,songSearch=null;
      try{
        [sData,songSearch]=await Promise.all([
          api('music/get_search_suggestions',{input:q}).catch(()=>null),
          api('search',{query:q,params:filters.Songs}).catch(()=>null)
        ]);
      }catch{}
      if(token!==suggestToken||input.value.trim()!==q||page!==n)return;
      suggest.replaceChildren();
      const liveSongs=songSearch?items(songSearch).filter(x=>x.kind==='song'&&visible(x)).slice(0,5):[];
      liveSongs.forEach((t,i)=>{
        const sr=btn(t.title,()=>start(liveSongs,i,'Search'),null,'suggestRow');
        const txtBox=el('div','suggestTxt');txtBox.append(el('b','',t.title),el('small','','Song • '+t.artist));
        sr.replaceChildren(art(t),txtBox);suggest.append(sr);
      });
      const textSugs=sData?findAll(sData,'searchSuggestionRenderer').slice(0,4):[];
      textSugs.forEach(r=>{
        const v=txt(r.suggestion);
        if(!v)return;
        const sr=btn(v,()=>submit(v,'Songs'),null,'suggestRow');
        const txtBox=el('div','suggestTxt');txtBox.append(el('b','',v),el('small','','Search songs'));
        sr.replaceChildren(iconSpan('search'),txtBox);suggest.append(sr);
      });
      if(!liveSongs.length&&!textSugs.length)mem.forEach(m=>suggest.append(recentRow(m)));
      suggest.hidden=!suggest.children.length;
    },300);
  };
  form.append(iconSpan('search'),input,clear,submitBtn);
  wrap.append(form,suggest);

  // Spotify Search filter chips: SONGS first & default!
  ['Songs','All','Artists','Albums','Playlists','Hi-Res','Audius'].forEach(k=>types.append(btn(k,()=>submit(input.value||args[0]||'',k),null,'chip '+(k===(args[1]||'Songs')?'chosen':''))));
  main.append(wrap);
  if(args[0]){
    main.append(types);
    const type=args[1]||'Songs';
    main.append(el('p','resultLine',type+' results for “'+args[0]+'”'));
    if(type==='Audius')audioResults(n,args[0],true);
    else if(type==='Hi-Res')moduleSearchResults(n,args[0]);
    else catalog(n,'Search','search',{query:args[0],params:filters[type]||undefined});
    if(type==='All')audioResults(n,args[0],false);
  }else{
    input.focus();
    const rec=read('queries',[]);
    if(rec.length){
      const head=el('div','spSectionHead'),box=el('div','spSectionTitles'),acts=el('div','spSectionActions');
      box.append(el('h2','','Recent searches'));
      acts.append(btn('Clear',()=>{save('queries',[]);draw();toast('Search history cleared')},null,'chip'));
      head.append(box,acts);main.append(head);
      rec.forEach(q=>{
        const line=el('div','suggestRow recentRow');
        const goBtn=btn(q,()=>submit(q,'Songs'),null,'suggestRow grow');
        const t=el('div','suggestTxt');t.append(el('b','',q));
        goBtn.replaceChildren(iconSpan('clock'),t);
        const del=btn('Remove '+q,()=>{save('queries',read('queries',[]).filter(x=>x!==q));draw()},null,'suggestDel');
        del.textContent='×';
        line.append(goBtn,del);main.append(line);
      });
    }
    main.append(el('h2','','Browse all'));
    const bg=el('div','browseGrid');
    [['Explore','#4A1F5C','explore',()=>go('Explore')],['Charts','#790B13','music',()=>go('Charts')],['Moods & Genres','#1F4E5F','library',()=>go('Moods')],['Replay','#274E3B','sparkle',()=>go('Replay')],['After Hours','#5C2D4A','music',()=>go('After Hours')],['Offline Downloads','#274E3B','download',()=>go('Downloads')]].forEach(([label,col,ic,fn])=>{
      const card=el('button','browseCard');card.style.background=`linear-gradient(135deg,${col},#1a090c)`;
      card.innerHTML=icon(ic);card.prepend(el('span','',label));card.onclick=fn;bg.append(card);
    });
    main.append(bg);
  }
}

function greeting(){const h=new Date().getHours();return h<12?'Good morning':h<18?'Good afternoon':'Good evening'}

function updateHeader(){
  document.body.classList.toggle('inLyrics',screen==='Lyrics');
  document.body.classList.toggle('inPlayer',screen==='Player');
  const h=$('header');if(!h)return;
  const strong=$('header strong');
  if(screen==='Home'){
    strong.textContent=greeting();
    $('#prevpage').hidden=true;
  }else{
    strong.textContent=(screen==='Detail'||screen==='Playlist'||screen==='SpotifyPlaylist')?(args[0]?.title||screen)
      :screen==='ExploreDetail'?(args[0]?.name||'Explore')
      :screen==='LocalMusic'?'Local Music':screen;
    $('#prevpage').hidden=!stack.length;
  }
  $('#reload').hidden=!['Home','Charts','Detail','Moods','Search','Explore','ExploreDetail'].includes(screen);
}

// =========================================================================
// WINDOWS-IDENTICAL LYRICS WINDOW
// =========================================================================
function renderLyricsView(){
  syncAlbumColors(now);
  main.className='lyricPage'+(stage?' stageOnly':'');
  if(albumColors&&window.SonoraLyricsStage){
    main.style.background=SonoraLyricsStage.buildBackdropGradient(albumColors[0],albumColors[1]);
  }
  if(!now){
    main.append(el('h1','','Lyrics'),el('p','','Play any song to launch the live lyrics stage.'));
    return;
  }

  const bgCanvas=el('canvas');bgCanvas.id='bgBackdrop';
  const shell=el('div','winLyricsShell');

  // 1. Windows Header Row (42x42 cover + title + artist + badge + close)
  const topRow=el('div','winTopRow');
  const metaBox=el('div','winTrackMeta');
  const titleEl=el('b','',now.title);
  const subEl=el('small','',now.artist+'  •  Finding lyrics...');subEl.id='lyricBadge';
  metaBox.append(titleEl,subEl);
  const closeBtn=btn('Close lyrics',back,null,'winCloseBtn');closeBtn.textContent='×';
  topRow.append(art(now),metaBox,closeBtn);

  // 2. Windows Control Strip (-0.25s, +0.00s, +0.25s, Font, Ambient, Stage View, Tools)
  const ctrlStrip=el('div','winActionStrip');
  const offLabel=el('span','winOffsetLabel',(prefs.offset+lyricShift>=0?'+':'')+((prefs.offset+lyricShift)/1000).toFixed(2)+'s');offLabel.id='winOffsetLbl';
  const shiftMs=delta=>{lyricShift+=delta;save('shift'+now.id,lyricShift);offLabel.textContent=(prefs.offset+lyricShift>=0?'+':'')+((prefs.offset+lyricShift)/1000).toFixed(2)+'s';heroStateKey='';sync(true)};
  const fontBtn=btn('Font: '+VerciFontLabels[prefs.fontIdx||0],()=>{
    prefs.fontIdx=((prefs.fontIdx||0)+1)%VerciFontNames.length;
    prefs.font=prefs.fontIdx===0?'':VerciFontNames[prefs.fontIdx];
    save('settings',prefs);theme();applyLyricsUiState();
  },null,'winCtrlPill');
  const ambBtn=btn('Ambient',()=>{prefs.ambient=!prefs.ambient;save('settings',prefs);applyLyricsUiState()},null,'winCtrlPill'+(prefs.ambient?' on':''));
  const stgBtn=btn(stage?'Split View':'Stage View',()=>{stage=!stage;applyLyricsUiState()},null,'winCtrlPill'+(stage?' on':''));
  ctrlStrip.append(btn('-0.25s',()=>shiftMs(-250),null,'winCtrlPill'),offLabel,btn('+0.25s',()=>shiftMs(250),null,'winCtrlPill'),btn('Share',shareLyricsSheet,'share','winCtrlPill'),fontBtn,ambBtn,stgBtn,btn('Tools',lyricTools,null,'winCtrlPill'));

  // 3. Windows Horizontal Style Selector Pill Strip (all 27 styles — instant in-place switching, zero reload)
  const styleStrip=el('div','winStyleStrip');
  const styleButtons=[];
  styles.forEach((name,i)=>{
    const pill=btn(name,()=>{
      if(prefs.style===i)return;
      prefs.style=i;save('settings',prefs);
      applyLyricsUiState(pill);
    },null,'winStylePill'+(i===prefs.style?' sel':''));
    styleStrip.append(pill);styleButtons.push(pill);
    if(i===prefs.style&&pill.scrollIntoView)setTimeout(()=>pill.scrollIntoView({inline:'center',block:'nearest'}),10);
  });

  // 4. Windows Hero Stage Frame (with optional 3D cover slot in landscape + 960x420 Canvas or DOM Hero)
  const heroRow=el('div','winHeroRow');
  const coverSlot=el('div','winCoverSlot');coverSlot.id='coverSlot';
  const heroFrame=el('div','winHeroFrame');heroFrame.id='heroFrame';
  const heroCanvas=el('canvas');heroCanvas.id='heroCanvas';
  const heroDom=el('div');heroDom.id='heroDom';
  heroFrame.append(heroCanvas,heroDom);
  heroRow.append(coverSlot,heroFrame);

  function applyLyricsUiState(clickedPill){
    main.className='lyricPage'+(stage?' stageOnly':'');
    fontBtn.textContent='Font: '+VerciFontLabels[prefs.fontIdx||0];
    ambBtn.classList.toggle('on',!!prefs.ambient);
    stgBtn.textContent=stage?'Split View':'Stage View';
    stgBtn.classList.toggle('on',!!stage);
    styleButtons.forEach((b,idx)=>b.classList.toggle('sel',idx===prefs.style));
    if(clickedPill&&clickedPill.scrollIntoView)clickedPill.scrollIntoView({inline:'center',block:'nearest',behavior:'smooth'});
    const st=window.SonoraLyricsStage;
    const isOrigCover=!stage&&st&&st.isOriginal(prefs.style)&&prefs.style!==3;
    coverSlot.className='winCoverSlot'+(isOrigCover?' on':'');
    coverSlot.hidden=!isOrigCover;
    const isTrans=st&&(st.isWeather(prefs.style)||st.isScene(prefs.style)||prefs.style===26);
    heroFrame.className='winHeroFrame'+(isTrans?' transparent':'')+(prefs.style===25?' receiptFrame':'');
    const useCanvas=!!(st&&(st.isScene(prefs.style)||prefs.style===26));
    heroCanvas.hidden=!useCanvas;heroDom.hidden=useCanvas;
    heroStateKey='';coverSlot.dataset.k='';
    const msLive=Math.max(0,position+prefs.offset+lyricShift);
    const cur=lines.length&&lines[0].at!=null?activeLine(lines,msLive):Math.max(0,active);
    updateHeroDom(cur,msLive);
  }

  // 5. Windows Interactive Scrubber Timeline
  const timeline=el('div','winTimeline');
  const lClock=el('span','','0:00');lClock.id='lyricClock';
  const lSeek=el('input');lSeek.type='range';lSeek.min=0;lSeek.max=duration||1;lSeek.value=position||0;lSeek.id='lyricSeek';lSeek.setAttribute('aria-label','Seek lyrics');
  lSeek.oninput=()=>{scrubbing=true;lClock.textContent=clock(+lSeek.value)};
  lSeek.onchange=()=>{scrubbing=false;cmd('seek',+lSeek.value)};
  lSeek.onpointercancel=()=>scrubbing=false;
  const lEnd=el('span','','0:00');lEnd.id='lyricEnd';
  timeline.append(lClock,lSeek,lEnd);

  // 6. Windows Scrollable Synced Lyrics List below Hero Stage
  const syncedList=el('div','winSyncedList');syncedList.id='words';
  const pinHold=(ms=8000)=>{hold=Math.max(hold,Date.now()+ms);};
  syncedList.addEventListener('touchstart',()=>{syncedList._touching=true;pinHold(8000);},{passive:true});
  syncedList.addEventListener('touchmove',()=>{syncedList._touching=true;pinHold(8000);},{passive:true});
  syncedList.addEventListener('touchend',()=>{syncedList._touching=false;pinHold(6000);},{passive:true});
  syncedList.addEventListener('touchcancel',()=>{syncedList._touching=false;pinHold(4000);},{passive:true});
  syncedList.addEventListener('pointerdown',()=>{pinHold(8000);},{passive:true});
  syncedList.addEventListener('wheel',()=>{pinHold(8000);},{passive:true});
  // Programmatic smooth scrolling can last longer than 480 ms. Only user gestures suspend tracking.
  let ty0=0,tx0=0,heroDrag=false;
  heroRow.addEventListener('touchstart',e=>{const t=e.touches?.[0];if(!t)return;ty0=t.clientY;tx0=t.clientX;heroDrag=false;},{passive:true});
  heroRow.addEventListener('touchmove',e=>{
    if(syncedList.clientHeight<=20)return;
    const t=e.touches?.[0];if(!t)return;
    const dy=ty0-t.clientY,dx=Math.abs(tx0-t.clientX);
    if(!heroDrag&&Math.abs(dy)>8&&Math.abs(dy)>dx*1.2)heroDrag=true;
    if(heroDrag){pinHold(8000);syncedList.scrollTop+=dy;ty0=t.clientY;}
  },{passive:true});
  heroRow.addEventListener('wheel',e=>{
    if(syncedList.clientHeight<=20)return;
    pinHold(8000);syncedList.scrollTop+=e.deltaY;
  },{passive:true});
  shell.append(topRow,ctrlStrip,styleStrip,heroRow,timeline,syncedList);
  main.append(bgCanvas,shell);

  artScene=window.SonoraLyricsStage?SonoraLyricsStage.ArtboardScene(heroCanvas):null;
  heroStateKey='';active=-2;hold=0;
  applyLyricsUiState();
  const cached=cachedLyrics(now);
  if(cached){
    showLines(cached);
  }else{
    syncedList.append(el('p','','Looking for synced lyrics...'));
    const ver=++lyricsVersion;
    lyricsFor(now).catch(()=>'').then(v=>{if(ver===lyricsVersion&&screen==='Lyrics')showLines(v)});
  }
  startLyricsLoop(bgCanvas);
  tick();
}

function startLyricsLoop(bgCanvas){
  cancelAnimationFrame(frame);
  const matrixBuf=window.SonoraLyricsStage?SonoraLyricsStage.ensureMatrixTiles():null;
  const c=bgCanvas.getContext('2d');
  let lastPaint=-100,lastHeroPaint=-100,pausedPainted=false,lastBgSig='';
  function stepFrame(ms){
    if(!bgCanvas.isConnected||screen!=='Lyrics')return;
    frame=requestAnimationFrame(stepFrame);
    if(!playing&&pausedPainted&&ms-lastPaint<350)return;
    const isScrolling=$('#words')?._touching;
    const minInterval=isScrolling?32:16;
    if(ms-lastPaint<minInterval&&lastPaint>=0)return;
    lastPaint=ms;
    pausedPainted=!playing;
    const stage=window.SonoraLyricsStage;
    const st=prefs.style;
    const needBg=Boolean(stage&&(prefs.ambient||stage.isWeather(st)||st>=24));
    if(needBg){
      const cw=Math.max(180,Math.round((bgCanvas.clientWidth||360)*0.5));
      const ch=Math.max(300,Math.round((bgCanvas.clientHeight||640)*0.5));
      if(bgCanvas.width!==cw)bgCanvas.width=cw;
      if(bgCanvas.height!==ch)bgCanvas.height=ch;
      lastBgSig=st+':'+cw+':'+ch;
    }else if(lastBgSig!=='off'){
      if(c)c.clearRect(0,0,bgCanvas.width,bgCanvas.height);
      lastBgSig='off';
    }
    const accentHex=(albumColors&&albumColors[0])||themes[prefs.theme].AccentHex;
    const delta=playing&&lastTick&&!awaitingSeek?Math.min(450,Math.max(0,Date.now()-lastTick))*prefs.speed:0;
    const liveMs=position+delta;
    if(needBg&&c){
      stage.paintFullBackdrop(c,bgCanvas.width,bgCanvas.height,st,ms/1000,accentHex,prefs.ambient,matrixBuf);
    }
    if(playing&&lines.length)sync(false,delta);
    if(artScene&&stage&&(stage.isScene(st)||st===26)){
      if(!isScrolling||ms-lastHeroPaint>=45){
        lastHeroPaint=ms;
        const heroCanvas=$('#heroCanvas');
        if(heroCanvas&&!heroCanvas.hidden){
          const curPos=liveMs+prefs.offset+lyricShift;
          const curLine=lines.length&&lines[0].at!=null?activeLine(lines,curPos):-1;
          artScene.paint({
            style:st,posMs:Math.max(0,curPos),wallClockSec:ms/1000,durationMs:duration,lines,activeIdx:curLine,
            now,prefs,accentHex,fontName:VerciFontNames[prefs.fontIdx||0],animated:prefs.animated,matrixBuf
          });
        }
      }
    }
  }
  frame=requestAnimationFrame(stepFrame);
}

/* =========================================================================
 * HOME "FOR YOU": Top Picks, More Like This, Find Your Mood, Continue Playing
 * ========================================================================= */
function sectionHead(title,sub,actions){
  const h=el('div','spSectionHead'),box=el('div','spSectionTitles');
  box.append(el('h2','',title));
  if(sub)box.append(el('small','',sub));
  h.append(box);
  if(actions&&actions.length){
    const a=el('div','spSectionActions');
    actions.forEach(b=>a.append(b));
    h.append(a);
  }
  return h;
}

function tallCard(t,onClick){
  const b=el('button','card tallCard');b.type='button';b.setAttribute('aria-label',t.title||'');
  const foot=el('div','tallFoot');
  foot.append(el('b','',t.title||''),el('small','',t.artist||''));
  b.append(art(t),foot);b.onclick=onClick;return b;
}

// Ranked from listening history, liked songs, playlists and the current queue.
function topPickTracks(limit=10){
  const score=new Map();
  const add=(t,w)=>{if(!t||!t.id)return;const prev=score.get(t.id);score.set(t.id,{t,w:(prev?prev.w:0)+w})};
  historyList.forEach((t,i)=>add(t,Math.max(1,14-i)));
  liked.forEach(t=>add(t,24));
  lists.forEach(l=>(l.tracks||[]).forEach(t=>add(t,7)));
  queue.forEach(t=>add(t,4));
  return [...score.values()].filter(x=>x.t.kind==='song'||!x.t.kind).sort((a,b)=>b.w-a.w).map(x=>x.t).slice(0,limit);
}

function renderTopPicks(){
  const picks=topPickTracks();
  if(picks.length<3)return;
  const r=el('div','rail');
  picks.forEach((t,i)=>r.append(tallCard(t,()=>start(picks,i,'Top Picks'))));
  main.append(sectionHead('Top Picks for You','Made from what you play most',
    [btn('Shuffle',()=>start(shuffled(picks,prefs.smart),0,'Top Picks'),'shuffle','chip')]),r);
}

const MOODS=[
  {name:'Chill',tag:'Slow it down',q:'chill songs',c:'#1F4E5F'},
  {name:'Commute',tag:'For the road',q:'commute songs',c:'#5C2D4A'},
  {name:'Energize',tag:'Turn it up',q:'energy booster songs',c:'#7A3B12'},
  {name:'Party',tag:'Bring the crowd',q:'party songs',c:'#6B1D3B'},
  {name:'Wedding',tag:'Shaadi season',q:'wedding songs',c:'#3F1F6B'},
  {name:'Focus',tag:'Zone in',q:'focus instrumental music',c:'#17463A'},
  {name:'Workout',tag:'Push harder',q:'workout songs',c:'#6E2D12'},
  {name:'Sleep',tag:'Wind down',q:'sleep music',c:'#1A396B'},
  {name:'Romance',tag:'Feel the love',q:'romantic songs',c:'#790B13'},
  {name:'Sad',tag:'Feel it out',q:'sad songs',c:'#2b1520'},
  {name:'Festival',tag:'Celebrate loud',q:'festival songs',c:'#6E5A12'},
  {name:'Rainy Day',tag:'Monsoon mood',q:'rain songs',c:'#243B55'}
];

function renderMoods(){
  const g=el('div','moodGrid');
  MOODS.forEach(m=>{
    const b=el('button','moodTile');b.type='button';b.setAttribute('aria-label',m.name);
    b.style.setProperty('background','linear-gradient(150deg,'+m.c+' 10%,#120406 95%)');
    const txt=el('div','moodTxt');
    txt.append(el('b','',m.name),el('small','',m.tag));
    b.append(txt);b.onclick=()=>go('ExploreDetail',m);
    g.append(b);
  });
  main.append(sectionHead('Find Your Mood','Pick a vibe and we build the mix',[]),g);
}

// The screenshot list: recently played, ready to continue with autoplay picks.
function renderContinuePlaying(){
  const recent=historyList.filter(t=>t&&(t.kind==='song'||!t.kind)&&t.id!==now?.id).slice(0,5);
  if(!recent.length)return;
  main.append(sectionHead('Continue Playing','From AutoPlay',[
    btn('Play',()=>start(recent,0,'Continue Playing'),'play','chip'),
    btn('Shuffle',()=>start(shuffled(recent,prefs.smart),0,'Continue Playing'),'shuffle','chip')
  ]));
  rows(recent,'Continue');
}

function renderTopArtists(){
  const counts=new Map();
  listenLog.forEach(e=>{
    const k=(e.artist||'').trim();
    if(!k||/^(song|playlist|album|artist|mood)$/i.test(k))return;
    const prev=counts.get(k);
    counts.set(k,{name:k,count:(prev?prev.count:0)+1,cover:prev?.cover||(e.cover||'')});
  });
  const top=[...counts.values()].sort((a,b)=>b.count-a.count).slice(0,10);
  if(top.length<2)return;
  const r=el('div','rail');
  top.forEach(a=>{
    const b=btn(a.name,()=>go('Search',a.name,'Songs'),null,'card artist');
    b.replaceChildren(art({cover:a.cover}),el('b','',a.name),el('small','',a.count+' plays'));
    r.append(b);
  });
  main.append(sectionHead('Top Artists For You','Who you kept coming back to',[]),r);
}

// Suggestions shaped by the track that is playing right now (or the last one).
function renderMoreLike(n,host){
  const seed=now||historyList[0];
  if(!seed||!online(seed)){host.remove();return;}
  const head=sectionHead('More like '+seed.title,'Because you are listening to this',[]);
  host.replaceChildren(head,el('p','loadingLine','Finding songs that sound like this…'));
  nextData(seed).then(data=>{
    if(n!==page||!host.isConnected)return;
    const seen=new Set(),songs=[];
    for(const t of items(data)){
      if(t.kind!=='song'||!visible(t)||t.id===seed.id||seen.has(t.id))continue;
      seen.add(t.id);songs.push(t);
      if(songs.length>=12)break;
    }
    if(!songs.length){host.remove();return;}
    const r=el('div','rail');
    songs.forEach((t,i)=>{
      const b=btn(t.title,()=>start(songs,i,'Radio'),null,'card');
      b.replaceChildren(art(t),el('b','',t.title),el('small','',t.artist||''));
      r.append(b);
    });
    host.replaceChildren(head,r);
  }).catch(()=>{if(host.isConnected)host.remove()});
}

function renderHomePersonal(n){
  renderSpotifyHomeQuickGrid([]);
  renderTopPicks();
  const moreHost=el('div','railWrap');
  main.append(moreHost);
  renderMoreLike(n,moreHost);
  renderMoods();
  renderContinuePlaying();
  renderTopArtists();
}

/* =========================================================================
 * EXPLORE: mood & moment categories that open straight into a mix
 * ========================================================================= */
const EXPLORE_CATS=MOODS.concat([
  {name:'Charts',tag:'Top charts worldwide',q:'',c:'#790B13',open:()=>go('Charts')},
  {name:'Moods & Genres',tag:'Browse the full shelf',q:'',c:'#1F4E5F',open:()=>go('Moods')},
  {name:'New Releases',tag:'Fresh this week',q:'new music this week',c:'#274E3B'},
  {name:'Top Playlists',tag:'Hand-picked mixes',q:'best playlists',c:'#4A1F5C'},
  {name:'Hits Today',tag:'What everyone plays',q:'top hits today',c:'#6B1D3B'},
  {name:'Desi Hits',tag:'Bollywood & more',q:'bollywood top songs',c:'#6E2D12'}
]);

function renderExplore(){
  main.append(sectionHead('Explore','Chill, commute, energize, party, wedding and more',
    [btn('Surprise me',()=>explorePlay(MOODS[Math.floor(Math.random()*MOODS.length)]),'shuffle','primary')]));
  const g=el('div','exploreGrid');
  EXPLORE_CATS.forEach(cat=>{
    const card=el('button','exploreCard');card.type='button';
    card.style.setProperty('background','linear-gradient(155deg,'+cat.c+' 8%,#120406 92%)');
    card.innerHTML=icon('explore');
    const txt=el('div','exploreTxt');
    txt.append(el('b','',cat.name),el('small','',cat.tag));
    card.append(txt);
    card.onclick=()=>cat.open?cat.open():go('ExploreDetail',cat);
    g.append(card);
  });
  main.append(g);
}

async function explorePlay(cat){
  toast('Building a '+cat.name+' mix…');
  try{
    const data=await api('search',{query:cat.q||cat.name,params:filters.Songs});
    const songs=items(data).filter(t=>t.kind==='song'&&visible(t));
    if(!songs.length)return toast('No songs found for '+cat.name);
    start(shuffled(songs,prefs.smart),0,cat.name);
  }catch{toast('Could not start the mix. Check your connection.')}
}

async function exploreDetail(n,cat){
  main.append(el('h1','',cat.name),el('p','',cat.tag));
  const acts=el('div','rail');
  acts.append(btn('Play mix',()=>explorePlay(cat),'play','primary'),btn('Shuffle',()=>explorePlay(cat),'shuffle','chip'));
  main.append(acts);
  const chips=el('div','spFilters');
  ['Playlists','Songs','Artists','Albums'].forEach(k=>chips.append(
    btn(k,()=>{exploreFilter=k;draw()},null,'chip'+(exploreFilter===k?' chosen':''))));
  main.append(chips);
  const loading=el('p','loadingLine','Finding '+cat.name.toLowerCase()+'…');
  main.append(loading);
  let data;
  try{data=await api('search',{query:cat.q||cat.name,params:filters[exploreFilter]||undefined});}
  catch(e){
    if(n===page){
      loading.textContent='Could not load '+cat.name+'. '+((e&&e.message)||'Check your connection.');
      loading.append(btn('Retry',()=>draw(false,true),'refresh','chip'));
    }
    return;
  }
  if(n!==page)return;
  loading.remove();
  const all=items(data).filter(visible);
  if(!all.length){main.append(el('p','','Nothing here yet. Try another category.'));return;}
  const kind=exploreFilter.toLowerCase().replace(/s$/,'');
  const rest=all.filter(t=>t.kind===kind),songs=all.filter(t=>t.kind==='song');
  if(rest.length)rail(exploreFilter,rest,cat.name);
  if(songs.length){main.append(el('h2','','Songs'));rows(songs,'Explore');}
  else if(exploreFilter==='Songs')main.append(el('p','','No songs found. Try another category.'));
}

/* =========================================================================
 * REPLAY: a Wrapped-style recap with a monthly and a yearly view
 * ========================================================================= */
function replaySince(period){
  if(period==='all')return 0;
  const d=new Date();
  if(period==='year')return new Date(d.getFullYear(),0,1).getTime();
  if(period==='week'){
    const dow=(d.getDay()+6)%7; // week starts Monday
    return new Date(d.getFullYear(),d.getMonth(),d.getDate()-dow).getTime();
  }
  return new Date(d.getFullYear(),d.getMonth(),1).getTime();
}
function bump(map,key,make){const prev=map.get(key);if(prev)prev.count++;else map.set(key,Object.assign({count:1},make));}
function periodLabel(p){return p==='week'?'This week':p==='month'?'This month':p==='year'?'This year':'All time'}

function replayStats(period){
  const from=replaySince(period);
  let entries=listenLog.filter(e=>e.at>=from);
  if(!entries.length&&period==='all'&&historyList.length){
    entries=historyList.map((t,i)=>({id:t.id,title:t.title||'',artist:t.artist||'',album:t.album||'',cover:t.cover||'',dur:Math.round(trackSeconds(t))||180,at:Date.now()-i*3600000}));
  }
  const songs=new Map(),artists=new Map(),albums=new Map(),hours=new Array(24).fill(0),days=new Map();
  let minutes=0;
  entries.forEach(e=>{
    const durMin=(Number(e.dur)||180)/60;
    minutes+=durMin;
    const sk=(e.id||'')+'|'+(e.title||'');
    const prevS=songs.get(sk);
    if(prevS){prevS.count++;prevS.minutes+=durMin;}
    else songs.set(sk,{count:1,minutes:durMin,id:e.id,title:e.title||'Unknown song',artist:e.artist||'',album:e.album||'',cover:e.cover||''});

    if(e.artist){
      const prevA=artists.get(e.artist);
      if(prevA){prevA.count++;prevA.minutes+=durMin;}
      else artists.set(e.artist,{count:1,minutes:durMin,name:e.artist,cover:e.cover||''});
    }
    if(e.album){
      const ak=e.album+'|'+e.artist;
      const prevAlb=albums.get(ak);
      if(prevAlb){prevAlb.count++;prevAlb.minutes+=durMin;}
      else albums.set(ak,{count:1,minutes:durMin,name:e.album,artist:e.artist||'',cover:e.cover||''});
    }
    const dt=new Date(e.at);
    hours[dt.getHours()]++;
    const dk=dt.getFullYear()+'-'+String(dt.getMonth()+1).padStart(2,'0')+'-'+String(dt.getDate()).padStart(2,'0');
    const pd=days.get(dk);
    if(pd){pd.count++;pd.minutes+=durMin;}
    else days.set(dk,{key:dk,date:dt,count:1,minutes:durMin});
  });
  const top=m=>[...m.values()].sort((a,b)=>b.count-a.count||b.minutes-a.minutes);
  let hour=0;hours.forEach((v,i)=>{if(v>hours[hour])hour=i});
  const dayList=[...days.values()].sort((a,b)=>b.minutes-a.minutes||b.count-a.count);
  const biggestDay=dayList[0]||null;
  const sounds=inferReplaySounds(entries);
  const buckets=buildReplayBuckets(period,entries);
  return {entries,minutes:Math.round(minutes),plays:entries.length,songs:top(songs),
    artists:top(artists),albums:top(albums),hour,unique:songs.size,artistCount:artists.size,
    days,biggestDay,sounds,buckets};
}

function inferReplaySounds(entries){
  const scores=new Map();
  const add=(k,v=1)=>scores.set(k,(scores.get(k)||0)+v);
  entries.forEach(e=>{
    const txt=((e.title||'')+' '+(e.artist||'')+' '+(e.album||'')).toLowerCase();
    const hr=new Date(e.at).getHours();
    if(/[\u0900-\u097f]/.test(txt)||/arijit|pritam|shreya|atif|mithoon|vishal|neha|badshah|diljit|ap dhillon|karan aujla|sidhu|javed|mohit|sonu|jubin|armaan|darshan|sachin|jigar|anirudh|tanishk|kalank|janam|dhurandhar/.test(txt)){
      add('Bollywood',2);add('Hindi',1.5);
    }
    if(/punjabi|diljit|ap dhillon|karan aujla|sidhu|shubh|talwiinder|ammy/.test(txt))add('Punjabi',2);
    if(/weeknd|olivia dean|sza|frank ocean|daniel caesar|khalid|ravyn|giveon|summer walker|brent|r&b/.test(txt))add('R&B',2.2);
    if(/sabrina|taylor|dua lipa|ariana|billie|charli|olivia rodrigo|justin|katy|pop|espresso|stay/.test(txt))add('Pop',2);
    if(/lana del rey|tame impala|arctic|clairo|cigarettes|phoebe|mitski|indie|lofi|lo-fi|chill|glass tide|after hours/.test(txt))add('Indie',1.8);
    if(/drake|kendrick|travis|kanye|eminem|metro|21 savage|hip.?hop|rap/.test(txt))add('Hip-Hop',2);
    if(/aya nakamura|afro|reggaeton|latin|bad bunny|french/.test(txt))add('Global Hits',1.8);
    if(hr>=22||hr<4)add('Late Night',0.7);
    else if(hr>=5&&hr<11)add('Morning Mix',0.5);
    else add('Daily Vibe',0.35);
  });
  const defaults=['Pop','R&B','Indie','Hindi','Bollywood','Chill'];
  for(const d of defaults)if(!scores.has(d))scores.set(d,0.1);
  return [...scores.entries()].sort((a,b)=>b[1]-a[1]).slice(0,5).map(x=>x[0]);
}

function buildReplayBuckets(period,entries){
  const map=new Map();
  const MONTHS=['JAN','FEB','MAR','APR','MAY','JUN','JUL','AUG','SEP','OCT','NOV','DEC'];
  const DAYS=['SUN','MON','TUE','WED','THU','FRI','SAT'];
  entries.forEach(e=>{
    const d=new Date(e.at);
    let key,order;
    if(period==='week'){
      order=(d.getDay()+6)%7;
      key=DAYS[d.getDay()];
    }else if(period==='month'){
      const wk=Math.ceil(d.getDate()/7);
      order=wk;
      key='WK '+wk;
    }else{
      order=d.getFullYear()*12+d.getMonth();
      key=MONTHS[d.getMonth()];
    }
    let b=map.get(key);
    if(!b){b={label:key,order,songs:new Map()};map.set(key,b);}
    const sk=(e.id||'')+'|'+(e.title||'');
    const prev=b.songs.get(sk);
    if(prev)prev.count++;
    else b.songs.set(sk,{count:1,title:e.title||'Unknown',artist:e.artist||'',cover:e.cover||'',id:e.id});
  });
  return [...map.values()].sort((a,b)=>a.order-b.order).map(b=>{
    const top=[...b.songs.values()].sort((x,y)=>y.count-x.count)[0];
    return {label:b.label,song:top};
  }).filter(x=>x.song);
}

function shareReplay(s){
  const text=['My Arctic hood Replay — '+periodLabel(replayPeriod),
    s.minutes+' minutes with music • '+s.plays+' plays • '+s.unique+' songs',
    'Top songs: '+s.songs.slice(0,5).map(x=>x.title+' — '+x.artist).join(', '),
    'Top artists: '+s.artists.slice(0,5).map(x=>x.name).join(', '),
    'Built privately from my listening history.'].join('\n');
  cmd('invite',text);
}

function animateStoryCount(node,target){
  if(!node||typeof requestAnimationFrame!=='function'){if(node)node.textContent=String(target);return;}
  const start=performance.now(),dur=680;
  function stepC(t){
    if(!node.isConnected)return;
    const p=Math.min(1,(t-start)/dur);
    const eased=1-Math.pow(1-p,3);
    node.textContent=String(Math.round(target*eased));
    if(p<1)requestAnimationFrame(stepC);
  }
  requestAnimationFrame(stepC);
}

function openReplayStory(period=replayPeriod){
  const s=replayStats(period);
  if(!s.plays)return toast('Play a few songs first to unlock your Replay Story');
  const prevOverlay=$('#replayStory');
  if(prevOverlay)prevOverlay.remove();

  const yr=String(new Date().getFullYear());
  const shortYr=yr.slice(-2);
  const scopeTag=period==='week'?'Weekly Replay':period==='month'?'Monthly Replay':period==='year'?('Replay '+shortYr):'All-Time Replay';
  const scopeNoun=period==='week'?'week':period==='month'?'month':period==='year'?'year':'journey';
  const coverMosaic=s.songs.concat(s.albums).map(x=>x.cover).filter(Boolean);
  const topArtist=s.artists[0],topSong=s.songs[0],topAlbum=s.albums[0];

  const slides=[
    {bg:'linear-gradient(165deg,#253330 0%,#141a18 55%,#1d1d22 100%)',build:()=>{
      const wrap=el('div','rsSlideBody rsIntro');
      wrap.append(el('h2','rsH1','Your '+(period==='year'?yr:periodLabel(period))+' in Arctic hood'));
      const stage=el('div','rsMosaicWrap');
      const grid=el('div','rsMosaicGrid');
      for(let i=0;i<12;i++){
        const tile=el('div','rsMosaicTile');
        const c=coverMosaic[i%Math.max(1,coverMosaic.length)]||'';
        if(c){const im=new Image();im.src=thumbUrl(c,false);im.alt='';tile.append(im);}
        grid.append(tile);
      }
      const centerText=period==='year'?yr:period==='month'?new Date().toLocaleString('en',{month:'short'}).toUpperCase():period==='week'?'WEEK':'ALL';
      const heroNum=el('div','rsGiantYear',centerText);
      const dots=el('div','rsConfetti');
      for(let i=0;i<14;i++)dots.append(el('i'));
      stage.append(grid,dots,heroNum);
      wrap.append(stage,el('p','rsFoot',"Let's look back at what you played."));
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#4f4523 0%,#262010 58%,#16130b 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','This '+scopeNoun+' you listened for'));
      const center=el('div','rsOrbCenter');
      center.append(el('div','rsOrbitArc r1'),el('div','rsOrbitArc r2'));
      const stat=el('div','rsBigMetric');
      const num=el('b','rsCountNum','0');animateStoryCount(num,s.minutes);
      stat.append(num,el('span','rsMetricLabel','minutes'));
      center.append(stat);
      const hrs=s.minutes>=60?Math.round(s.minutes/60)+' hours':s.minutes+' minutes';
      wrap.append(center,el('p','rsFoot',"That's "+hrs+' of music.'));
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#3e3529 0%,#231e18 60%,#15120e 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','This '+scopeNoun+' you explored'));
      const list=el('div','rsExploreStack');
      [[s.unique,'songs',true],[s.artistCount,'artists',false],[s.albums.length,'albums',false]].forEach(([val,lbl,gold],idx)=>{
        const row=el('div','rsBigRow'+(gold?' gold':''));row.style.animationDelay=(idx*110)+'ms';
        const nb=el('b','','0');animateStoryCount(nb,val);
        row.append(nb,el('span','',lbl));list.append(row);
      });
      wrap.append(list);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#27325c 0%,#161d38 58%,#0e1121 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','Your top artist this '+scopeNoun+' was...'));
      const ringBox=el('div','rsSpotlight');
      ringBox.append(el('div','rsOrbitArc r1'),el('div','rsOrbitArc r2'));
      const av=art({cover:topArtist?.cover||topSong?.cover||''},true);av.classList.add('rsAvatar');
      ringBox.append(av);
      const foot=el('div','rsRevealMeta');
      const mins=Math.max(1,Math.round(topArtist?.minutes||s.minutes));
      foot.append(el('b','rsRevealTitle',topArtist?.name||'Arctic hood Listener'),
        el('small','rsRevealSub',mins+' minutes together  •  '+(topArtist?.count||s.plays)+' plays'));
      wrap.append(ringBox,foot);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#36254e 0%,#1f1530 60%,#120d1c 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','Your top artists'));
      const list=el('div','rsRankList');
      s.artists.slice(0,5).forEach((a,i)=>{
        const row=el('div','rsRankRow');row.style.animationDelay=(i*90)+'ms';
        const rk=el('span','rsRankNo'+(i===0?' hl':''),String(i+1));
        const av=art({cover:a.cover});av.classList.add('rsCircleThumb');
        row.append(rk,av,el('b','rsRankName',a.name));
        list.append(row);
      });
      wrap.append(list);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#4c2b59 0%,#2d1836 60%,#180e1f 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','And your song of the '+scopeNoun+'...'));
      const ringBox=el('div','rsSpotlight sq');
      ringBox.append(el('div','rsOrbitArc r1'));
      const dots=el('div','rsConfetti');for(let i=0;i<10;i++)dots.append(el('i'));
      const cov=art(topSong||{cover:''},true);cov.classList.add('rsSquareHero');
      ringBox.append(dots,cov);
      const foot=el('div','rsRevealMeta');
      foot.append(el('b','rsRevealTitle',topSong?.title||'Glass Tide'),
        el('span','rsRevealArtist',topSong?.artist||'Arctic hood'),
        el('small','rsRevealSub','Played '+(topSong?.count||1)+' times'));
      wrap.append(ringBox,foot);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#12472f 0%,#0f2920 55%,#2b1725 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1',s.songs.length>1?'The rest of your top songs':'Your top song'));
      const list=el('div','rsRankList');
      const slice=s.songs.length>1?s.songs.slice(1,5):s.songs.slice(0,1);
      slice.forEach((t,idx)=>{
        const num=s.songs.length>1?idx+2:1;
        const row=el('div','rsRankRow');row.style.animationDelay=(idx*90)+'ms';
        const rk=el('span','rsRankNo'+(num===2?' pink':''),String(num));
        const cov=art(t);cov.classList.add('rsSqThumb');
        const txt=el('div','rsRankTxt');txt.append(el('b','',t.title),el('small','',t.artist));
        row.append(rk,cov,txt);list.append(row);
      });
      wrap.append(list);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#472e4c 0%,#26182c 58%,#16101c 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','Albums you lived in'));
      const list=el('div','rsRankList');
      const itemsList=s.albums.length?s.albums.slice(0,5):s.songs.slice(0,5).map(x=>({name:x.album||x.title,artist:x.artist,cover:x.cover}));
      itemsList.forEach((al,i)=>{
        const row=el('div','rsRankRow');row.style.animationDelay=(i*90)+'ms';
        const rk=el('span','rsRankNo'+(i===0?' hl':''),String(i+1));
        const cov=art({cover:al.cover});cov.classList.add('rsSqThumb');
        const txt=el('div','rsRankTxt');txt.append(el('b','',al.name),el('small','',al.artist));
        row.append(rk,cov,txt);list.append(row);
      });
      wrap.append(list);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#4a107c 0%,#2d0d4e 58%,#1b0832 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','Your biggest day was'));
      const bd=s.biggestDay||{date:new Date(),minutes:s.minutes,count:s.plays};
      const dateStr=bd.date.toLocaleDateString('en-US',{day:'numeric',month:'long'});
      wrap.append(el('div','rsBigDate',dateStr));
      const grid=el('div','rsHeatGrid');
      const months=['J','F','M','A','M','J','J','A','S','O','N','D'];
      const peakM=bd.date.getMonth(),peakD=bd.date.getDate();
      const maxMin=Math.max(1,bd.minutes);
      for(let m=0;m<12;m++){
        const row=el('div','rsHeatRow');
        row.append(el('span','rsHeatLbl',months[m]));
        const cells=el('div','rsHeatCells');
        const yrNow=bd.date.getFullYear();
        for(let d=1;d<=31;d++){
          const c=el('i','rsHeatCell');
          const key=yrNow+'-'+String(m+1).padStart(2,'0')+'-'+String(d).padStart(2,'0');
          const info=s.days.get(key);
          if(m===peakM&&d===peakD)c.classList.add('peak');
          else if(info){
            c.classList.add(info.minutes/maxMin>0.45?'hi':'mid');
          }
          cells.append(c);
        }
        row.append(cells);grid.append(row);
      }
      wrap.append(grid,el('p','rsFoot',Math.max(1,Math.round(bd.minutes))+' minutes of music in one day'));
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#3e4332 0%,#262a1f 58%,#171912 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      wrap.append(el('h2','rsH1','Your sound this '+scopeNoun));
      const list=el('div','rsSoundStack');
      s.sounds.forEach((snd,i)=>{
        const row=el('div','rsSoundRow'+(i===0?' top':''));row.style.animationDelay=(i*95)+'ms';
        row.append(el('span','',String(i+1)),el('b','',snd));
        list.append(row);
      });
      wrap.append(list);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#2e2e2a 0%,#1f1f1d 60%,#141413 100%)',build:()=>{
      const wrap=el('div','rsSlideBody');
      const ttl=period==='week'?'Your week, day by day':period==='month'?'Your month, week by week':'Your year, month by month';
      wrap.append(el('h2','rsH1',ttl));
      const rail=el('div','rsTimelineRail');
      const list=s.buckets.length?s.buckets:[{label:period==='week'?'TODAY':'NOW',song:topSong}];
      list.forEach((b,i)=>{
        const card=el('div','rsTimeCard');card.style.animationDelay=(i*90)+'ms';
        card.append(el('span','rsTimeLbl',b.label));
        const cov=art(b.song||{cover:''});cov.classList.add('rsTimeArt');
        card.append(cov,el('b','rsTimeSong',b.song?.title||'Glass Tide'));
        rail.append(card);
      });
      wrap.append(rail);
      return wrap;
    }},
    {bg:'linear-gradient(165deg,#263345 0%,#1a222f 58%,#10151d 100%)',build:()=>{
      const wrap=el('div','rsSlideBody rsSummary');
      const topHead=el('div','rsSumHead');
      const av=art({cover:topArtist?.cover||topSong?.cover||''});av.classList.add('rsSumAvatar');
      topHead.append(av,el('div','rsSumTitle','Your '+(period==='year'?yr:periodLabel(period))));
      const cols=el('div','rsSumCols');
      const c1=el('div','rsSumCol'),c2=el('div','rsSumCol');
      c1.append(el('small','rsSumSub','Top artists'));
      s.artists.slice(0,5).forEach((a,i)=>{const it=el('div','rsSumItem');it.append(el('i','n',String(i+1)),el('b','',a.name));c1.append(it);});
      c2.append(el('small','rsSumSub','Top songs'));
      s.songs.slice(0,5).forEach((t,i)=>{const it=el('div','rsSumItem');it.append(el('i','n',String(i+1)),el('b','',t.title));c2.append(it);});
      cols.append(c1,c2);
      const foot=el('div','rsSumFoot');
      const f1=el('div'),f2=el('div');
      f1.append(el('small','','Minutes listened'),el('b','',String(s.minutes)));
      f2.append(el('small','','Top genre'),el('b','',s.sounds[0]||'Pop'));
      foot.append(f1,f2);
      wrap.append(topHead,cols,foot);
      return wrap;
    }}
  ];

  // Build fullscreen Story overlay
  const ov=el('div','rsOverlay');ov.id='replayStory';
  const progRow=el('div','rsProgRow');
  const bars=slides.map(()=>{const b=el('span','rsProgSeg'),fill=el('i');b.append(fill);progRow.append(b);return fill;});

  const topMeta=el('div','rsTopBar');
  const periodSwitch=el('div','rsPeriodTabs');
  [['week','Weekly'],['month','Monthly'],['year','Yearly']].forEach(([pk,pl])=>{
    const pb=btn(pl,()=>{closeStory();replayPeriod=pk;draw();openReplayStory(pk);},null,'rsPeriodTab'+(period===pk?' on':''));
    periodSwitch.append(pb);
  });
  const brand=el('div','rsBrand');brand.innerHTML='<span class="rsTag">'+scopeTag+'</span><b>Arctic hood</b>';

  let muted=!playing;
  const soundBtn=btn('Toggle Replay Soundtrack',()=>{
    muted=!muted;
    soundBtn.innerHTML=icon(muted?'volume_off':'volume_up',false);
    if(!muted){
      if(!playing&&topSong&&topSong.id)start([topSong],0,'Replay');
      else if(!playing&&now)cmd('start');
    }else if(playing)cmd('pause');
  },muted?'volume_off':'volume_up','rsIconBtn');
  const closeBtn=btn('Close story',()=>closeStory(),null,'rsIconBtn');closeBtn.textContent='×';
  topMeta.append(brand,soundBtn,closeBtn);

  const stage=el('div','rsStage');
  const shareBtn=btn('Share Replay',()=>shareReplay(s),'share','rsShareBtn');

  ov.append(progRow,topMeta,periodSwitch,stage,shareBtn);
  document.body.append(ov);

  let cur=0,elapsed=0,lastTs=0,paused=false,rafId=0,closed=false;
  const SLIDE_MS=5600;

  function renderSlide(idx){
    cur=idx;elapsed=0;lastTs=typeof performance!=='undefined'?performance.now():Date.now();
    ov.style.background=slides[idx].bg;
    bars.forEach((f,i)=>{f.style.width=i<idx?'100%':'0%';});
    stage.replaceChildren(slides[idx].build());
  }

  function closeStory(){
    if(closed)return;
    closed=true;
    if(rafId&&typeof cancelAnimationFrame==='function')cancelAnimationFrame(rafId);
    ov.remove();
  }

  function stepStory(ts){
    if(closed||!ov.isConnected)return;
    if(!paused){
      elapsed+=Math.min(120,Math.max(0,ts-lastTs));
      const pct=Math.min(100,(elapsed/SLIDE_MS)*100);
      bars[cur].style.width=pct+'%';
      if(elapsed>=SLIDE_MS){
        if(cur<slides.length-1)renderSlide(cur+1);
        else{closeStory();return;}
      }
    }
    lastTs=ts;
    if(typeof requestAnimationFrame==='function')rafId=requestAnimationFrame(stepStory);
  }

  // Instagram Story touch interactions: tap left/right, hold to pause, swipe left/right/down
  let tX=0,tY=0,tAt=0;
  stage.addEventListener('touchstart',e=>{
    if(!e.touches?.length)return;
    tX=e.touches[0].clientX;tY=e.touches[0].clientY;tAt=Date.now();
    paused=true;
  },{passive:true});
  stage.addEventListener('touchend',e=>{
    paused=false;lastTs=typeof performance!=='undefined'?performance.now():Date.now();
    if(!e.changedTouches?.length)return;
    const dx=e.changedTouches[0].clientX-tX,dy=e.changedTouches[0].clientY-tY,dt=Date.now()-tAt;
    if(dy>95&&Math.abs(dy)>Math.abs(dx)){closeStory();return;}
    if(Math.abs(dx)>52&&Math.abs(dx)>Math.abs(dy)){
      if(dx<0){if(cur<slides.length-1)renderSlide(cur+1);else closeStory();}
      else if(cur>0)renderSlide(cur-1);else renderSlide(0);
      return;
    }
    if(dt<260&&Math.abs(dx)<20&&Math.abs(dy)<20){
      const w=ov.clientWidth||360;
      if(tX<w*0.34){if(cur>0)renderSlide(cur-1);else renderSlide(0);}
      else{if(cur<slides.length-1)renderSlide(cur+1);else closeStory();}
    }
  },{passive:true});
  stage.onclick=e=>{
    if(e.pointerType==='touch')return;
    const w=ov.clientWidth||360;
    if(e.clientX<w*0.34){if(cur>0)renderSlide(cur-1);else renderSlide(0);}
    else{if(cur<slides.length-1)renderSlide(cur+1);else closeStory();}
  };

  renderSlide(0);
  if(typeof requestAnimationFrame==='function')rafId=requestAnimationFrame(stepStory);
}

function renderReplay(){
  main.append(el('h1','','Your Replay'));
  const chips=el('div','spFilters');
  [['week','Weekly'],['month','Monthly'],['year','Yearly'],['all','All time']].forEach(([k,label])=>
    chips.append(btn(label,()=>{replayPeriod=k;draw()},null,'chip'+(replayPeriod===k?' chosen':''))));
  main.append(chips);
  const s=replayStats(replayPeriod);
  if(!s.plays){
    main.append(el('p','','Listen a little more and Arctic hood will turn your history into a Replay.'),
      btn('Play something now',()=>start(shuffled(historyList.length?historyList:studio,prefs.smart),0,'Replay'),null,'primary'));
    return;
  }

  // Animated Instagram-Story Launch Banner
  const storyBanner=el('button','rsLaunchCard');storyBanner.type='button';
  storyBanner.onclick=()=>openReplayStory(replayPeriod);
  const sbLeft=el('div','rsLaunchText');
  sbLeft.append(el('span','rsLaunchPill',periodLabel(replayPeriod).toUpperCase()+' STORY'),
    el('b','','Watch Your Replay Story'),
    el('small','',s.minutes+' min · '+s.plays+' plays · Tap for animated story'));
  const sbCovers=el('div','rsLaunchCovers');
  s.songs.slice(0,3).forEach(t=>{const ca=art(t);sbCovers.append(ca);});
  storyBanner.append(sbLeft,sbCovers);
  main.append(storyBanner);

  const tracks=s.songs.slice(0,10).map(e=>({id:e.id,title:e.title,artist:e.artist,album:e.album,cover:e.cover,kind:'song'}));
  const headActions=[];
  if(tracks.length)headActions.push(btn('Play your replay',()=>start(tracks,0,'Replay'),'play','primary'));
  headActions.push(btn('Share',()=>shareReplay(s),'share','chip'));
  main.append(sectionHead(replayPeriod==='week'?'Your week so far':replayPeriod==='month'?'Your month so far':replayPeriod==='year'?'Your year so far':'Your listening so far',
    'Built privately from your listening history on this device',
    headActions));
  // Credit cards: minutes, top song, top artist, top album.
  const topSong=s.songs[0],topArtist=s.artists[0],topAlbum=s.albums[0];
  const cards=[[String(s.minutes),'minutes listened',s.plays+' plays · '+periodLabel(replayPeriod).toLowerCase()]];
  if(topSong)cards.push([topSong.title,'Top song',(topSong.artist||'')+' · played '+topSong.count+'×']);
  if(topArtist)cards.push([topArtist.name,'Top artist',topArtist.count+' play'+(topArtist.count===1?'':'s')]);
  if(topAlbum)cards.push([topAlbum.name,'Top album',topAlbum.artist||(topAlbum.count+' plays')]);
  const grid=el('div','statGrid');
  cards.forEach(([v,l,sub])=>{
    const c=el('div','statCard');c.append(el('b','',v),el('small','',l+(sub?' • '+sub:'')));grid.append(c);
  });
  main.append(grid);

  if(tracks.length){
    main.append(sectionHead('Top songs','',[]));
    const list=el('div');
    tracks.forEach((t,i)=>{
      const entry=s.songs[i],row=el('div','row');
      row.append(el('span','rankNo',String(i+1)));
      const select=()=>start(tracks,i,'Replay');
      const cover=art(t);cover.onclick=select;
      row.append(cover,meta(t,select,(t.artist||'')+' • played '+entry.count+'×'));
      const act=el('div','rowActions');
      act.append(heart(t),btn('Options',()=>menu(t,i),'more'));
      row.append(act);
      list.append(row);
    });
    main.append(list);
  }
  const simple=(entries,kind,fn,title)=>{
    if(!entries.length)return;
    main.append(sectionHead(title,'',[]));
    const list=el('div');
    entries.slice(0,8).forEach((e,i)=>{
      const row=el('div','row');
      row.append(el('span','rankNo',String(i+1)),art({cover:e.cover}),meta({title:e.name,kind},()=>fn(e),e.count+' play'+(e.count===1?'':'s')));
      list.append(row);
    });
    main.append(list);
  };
  simple(s.artists,'artist',e=>go('Search',e.name,'Songs'),'Top artists');
  simple(s.albums,'album',e=>go('Search',e.name,'Albums'),'Top albums');
  const hour=s.hour%12||12,ampm=s.hour<12?'AM':'PM';
  main.append(sectionHead('Your habits','',[]),
    el('p','',s.plays+' plays across '+s.artistCount+' artists, '+s.unique+' songs and '+s.albums.length+' albums, mostly around '+hour+' '+ampm+'.'));
}

/* =========================================================================
 * SHARE LYRICS: an Instagram / WhatsApp card plus plain text
 * ========================================================================= */
function lyricExcerpt(t){
  const parsed=(lines.length&&now?.id===t.id)?lines:parseLyrics(cachedLyrics(t)||'');
  if(!parsed.length)return [];
  let start=0;
  if(now?.id===t.id&&parsed[0].at!=null){
    const i=activeLine(parsed,Math.max(0,position+prefs.offset+lyricShift));
    start=Math.max(0,Math.min(Math.max(0,parsed.length-4),i-1));
  }
  return parsed.slice(start,start+4).map(l=>l.words).filter(Boolean);
}
function shareLyricsText(){
  const t=now,ex=lyricExcerpt(t);
  const text=[ex.join('\n'),'',t.title+' — '+t.artist,'Shared from Arctic hood'].filter(Boolean).join('\n');
  cmd('invite',text);
}
function shareLyricsSheet(){
  if(!now)return toast('Play a song first');
  sheet('Share lyrics',[
    ['Share lyrics card (Instagram / WhatsApp)',()=>shareLyricsCard(),'share'],
    ['Share lyrics as text',()=>shareLyricsText(),'lyrics'],
    ['Share song link',()=>cmd('invite','https://music.youtube.com/watch?v='+now.id),'share']
  ]);
}
function loadImage(url,cors){
  return new Promise((res,rej)=>{
    if(!url)return rej(Error('no artwork'));
    const img=new Image();
    if(cors)img.crossOrigin='anonymous';
    img.onload=()=>res(img);img.onerror=()=>rej(Error('artwork blocked'));
    img.src=url;
  });
}
function wrapCanvasText(ctx,text,maxW){
  const words=String(text||'').split(/\s+/).filter(Boolean),out=[];let line='';
  for(const w of words){
    const test=line?line+' '+w:w;
    if(ctx.measureText(test).width>maxW&&line){out.push(line);line=w}
    else line=test;
  }
  if(line)out.push(line);
  return out;
}
async function lyricsCardImage(t){
  const W=1080,H=1920;
  const cv=el('canvas');cv.width=W;cv.height=H;
  const ctx=cv.getContext&&cv.getContext('2d');
  if(!ctx||typeof cv.toDataURL!=='function')throw Error('Canvas unavailable');
  const colors=(albumColorId===t.id&&albumColors)||fallbackAlbumColors(t.id||t.title||'');
  const bg=ctx.createLinearGradient(0,0,W,H);
  bg.addColorStop(0,colors[1]);bg.addColorStop(.58,'#120406');bg.addColorStop(1,colors[0]);
  ctx.fillStyle=bg;ctx.fillRect(0,0,W,H);
  const size=760,x=(W-size)/2,y=250;
  let drawn=false;
  try{
    const img=await loadImage(t.cover,true);
    ctx.save();ctx.beginPath();ctx.rect(x,y,size,size);ctx.clip();
    ctx.drawImage(img,x,y,size,size);
    ctx.fillStyle='rgba(0,0,0,0.20)';ctx.fillRect(x,y,size,size);
    ctx.restore();drawn=true;
  }catch{}
  if(!drawn){
    const g=ctx.createLinearGradient(x,y,x+size,y+size);
    g.addColorStop(0,colors[0]);g.addColorStop(1,colors[1]);
    ctx.fillStyle=g;ctx.fillRect(x,y,size,size);
    ctx.fillStyle='rgba(255,255,255,.86)';
    ctx.font='700 230px system-ui, sans-serif';ctx.textAlign='center';
    ctx.fillText('♪',W/2,y+size/2+80);
  }
  ctx.textAlign='center';
  ctx.fillStyle='#fff0dc';
  ctx.font='700 62px system-ui, sans-serif';
  const titleLines=wrapCanvasText(ctx,t.title,920).slice(0,2);
  let ty=1150;
  titleLines.forEach(l=>{ctx.fillText(l,W/2,ty);ty+=76});
  ctx.fillStyle='#c5a7a2';
  ctx.font='500 40px system-ui, sans-serif';
  ctx.fillText(String(t.artist||'').slice(0,52),W/2,ty+44);
  const words=lyricExcerpt(t);
  ctx.fillStyle='#ffffff';
  ctx.font='italic 600 52px Georgia, serif';
  let ly=ty+190;
  words.slice(0,4).forEach(line=>{
    wrapCanvasText(ctx,'“'+line+'”',940).slice(0,2).forEach(l=>{ctx.fillText(l,W/2,ly);ly+=70});
    ly+=14;
  });
  ctx.fillStyle='rgba(255,240,220,.74)';
  ctx.font='600 34px system-ui, sans-serif';
  ctx.fillText('Shared from Arctic hood',W/2,H-90);
  ctx.textAlign='left';
  return cv.toDataURL('image/jpeg',0.92);
}
async function shareLyricsCard(){
  const t=now;
  try{
    const data=await lyricsCardImage(t);
    const msg=await call('shareImage',JSON.stringify({name:'arctic-hood-lyrics.jpg',mime:'image/jpeg',data,
      text:t.title+' — '+t.artist+'\n'+lyricExcerpt(t).join('\n')+'\nShared from Arctic hood'}));
    toast(msg||'Share sheet opened');
  }catch(e){toast('Could not share the card. Try sharing as text.')}
}

/* =========================================================================
 * QUEUE: BitChord-style sections — Now playing / Next in queue / AutoPlay
 * ========================================================================= */
function renderQueueScreen(){
  main.append(el('h1','','Play Queue'));
  const pills=el('div','spFilters');
  pills.append(
    btn('Shuffle',toggleShuffle,null,'chip'+(shuffle?' chosen':'')),
    btn('Repeat',()=>{repeat=(repeat+1)%3;save('repeat',repeat);persist();draw(true);toast(['Repeat off','Repeat all','Repeat one'][repeat])},null,'chip'+(repeat?' chosen':'')),
    btn('AutoPlay',()=>{prefs.auto=!prefs.auto;save('settings',prefs);if(!prefs.auto){queue=queue.filter((t,i)=>i<=index||!t.autoplay);persist()}if(prefs.auto&&now)topUpAutoplay(now,token);draw(true);toast(prefs.auto?'AutoPlay on - the queue keeps going':'AutoPlay off')},null,'chip'+(prefs.auto?' chosen':''))
  );
  main.append(pills);
  if(!queue.length){main.append(el('p','','No songs here yet.'));return}
  if(index<0||index>=queue.length)index=0;
  const rowFor=(t,i)=>{
    const row=el('div','row'+(i===index?' current':''));
    const select=()=>{index=i;play()};
    const cover=art(t);cover.onclick=select;
    const sub=(saved(t)?'↓ ':'')+(t.artist||'')+(t.durText?' • '+t.durText:'');
    const act=el('div','rowActions');
    act.append(heart(t),btn('Options',()=>menu(t,i),'more'));
    row.append(cover,meta(t,select,sub),act);
    return row;
  };
  const section=(title,sub,entries,actions)=>{
    main.append(sectionHead(title,sub,actions||[]));
    const list=el('div');
    entries.forEach(([t,i])=>list.append(rowFor(t,i)));
    main.append(list);
  };
  const clear=btn('Clear',()=>{
    queue=[queue[index]];index=0;original=queue.slice();shuffle=false;radio=[];persist();draw(true);toast('Queue cleared');
  },null,'chip');
  section('Now playing',origin?'From '+origin:'',[[queue[index],index]]);
  const after=[];for(let i=index+1;i<queue.length;i++)after.push([queue[i],i]);
  const autoAt=after.findIndex(e=>e[0].autoplay);
  const user=autoAt<0?after:after.slice(0,autoAt);
  const auto=autoAt<0?[]:after.slice(autoAt);
  if(user.length)section('Next in queue',user.length+' song'+(user.length===1?'':'s'),user,[clear]);
  else main.append(sectionHead('Next in queue',auto.length?'AutoPlay takes over below':'Nothing queued yet',[clear]));
  if(auto.length)section('AutoPlay','Picked for you — the queue keeps going',auto);
}

function draw(keep=false,force=false){
  const n=++page,scroll=keep?main.scrollTop:0;
  if(screen!=='Lyrics'){lines=[];lyricsVersion++}
  cancelAnimationFrame(frame);scrubbing=false;theme();main.replaceChildren();main.className='';main.style.background='';
  cmd('awake',!!(prefs.always||screen==='Lyrics'&&prefs.awake));
  updateHeader();
  $('nav').replaceChildren();
  for(const [name,tabIcon] of [['Home','home'],['Explore','explore'],['Lyrics','lyrics'],['Library','library'],['Search','search']]){
    const b=btn(name,()=>go(name),tabIcon,screen===name?'on':'');b.append(name);$('nav').append(b);
  }
  updatePlayer();
  switch(screen){
    case 'Home':{
      const fRow=el('div','spFilters');
      ['All','Music','Mixes'].forEach(f=>fRow.append(btn(f,()=>{homeFilter=f;draw()},null,'chip'+(homeFilter===f?' chosen':''))));
      fRow.append(btn('Replay',()=>go('Replay'),'sparkle','chip'));
      main.append(fRow);
      if(homeFilter!=='Mixes')renderHomePersonal(n);
      else renderSpotifyHomeQuickGrid([]);
      if(homeFilter==='All'||homeFilter==='Music')audioResults(n,'');
      catalog(n,'Trending worldwide','browse',{browseId:'FEmusic_charts',formData:{selectedValues:['ZZ']}},'ZZ',force);
      catalog(n,'Home','browse',{browseId:'FEmusic_home'},undefined,force);
      break;
    }
    case 'Library':{
      main.append(el('h1','','Your Library'));
      const fRow=el('div','spFilters');
      ['All','Playlists','Downloads','History'].forEach(f=>fRow.append(btn(f,()=>{libFilter=f;draw()},null,'chip'+(libFilter===f?' chosen':''))));
      main.append(fRow);
      if(libFilter==='All'||libFilter==='Downloads'||libFilter==='History'){
        const acts=el('div','rail');
        acts.append(btn('New playlist',()=>addList(),null,'primary'),btn('Import audio',()=>cmd('import'),null,'chip'),btn('Audio URL',direct,null,'chip'));
        main.append(acts);
      }
      if(libFilter==='All'||libFilter==='Playlists'){
        const spRow=el('div','row');const sph=el('div','art');sph.style.background='linear-gradient(135deg,#1DB954,#14532d)';sph.innerHTML=icon('music',true);
        spRow.append(sph,meta({title:'Spotify Library',kind:'playlist'},()=>go('Spotify'),'Playlists & Liked Songs'));main.append(spRow);
        const locRow=el('div','row');const loch=el('div','art');loch.style.background='linear-gradient(135deg,#5C2D4A,#2a1115)';loch.innerHTML=icon('music');
        locRow.append(loch,meta({title:'Local Music',kind:'playlist'},()=>go('LocalMusic'),'Audio files on this phone'));main.append(locRow);
        const lRow=el('div','row');const lh=el('div','art');lh.style.background='linear-gradient(135deg,#790B13,#FFF0DC)';lh.innerHTML=icon('heart',true);
        lRow.append(lh,meta({title:'Liked Songs',kind:'playlist'},()=>go('Liked Songs'),liked.length+' songs'));main.append(lRow);
        const dRow=el('div','row');const dh=el('div','art');dh.innerHTML=icon('download',true);
        dRow.append(dh,meta({title:'Downloads',kind:'playlist'},()=>go('Downloads'),(downloads.length+studio.length)+' offline tracks'));main.append(dRow);
        const hRow=el('div','row');const hh=el('div','art');hh.innerHTML=icon('clock');
        hRow.append(hh,meta({title:'Listening History',kind:'playlist'},()=>go('History'),historyList.length+' songs'));main.append(hRow);
        const rRow=el('div','row');const rh=el('div','art');rh.innerHTML=icon('sparkle');
        rRow.append(rh,meta({title:'Replay',kind:'playlist'},()=>go('Replay'),(listenLog.length||historyList.length)+' plays logged • Monthly & yearly'));main.append(rRow);
        const aRow=el('div','row');const ah=el('div','art');ah.innerHTML=icon('music');
        aRow.append(ah,meta({title:'After Hours (Bundled)',kind:'playlist'},()=>go('After Hours'),'Arctic hood Studio instrumentals'));main.append(aRow);
        lists.forEach(l=>{const pRow=el('div','row');pRow.append(art(l.tracks[0]),meta({title:l.title,kind:'playlist'},()=>go('Playlist',l),l.tracks.length+' songs'));main.append(pRow);});
      }
      if(libFilter==='Downloads'){rows(downloads.concat(studio),'Downloads');}
      if(libFilter==='History'){rows(historyList,'History');}
      break;
    }
    case 'Playlist':main.append(el('h1','',args[0].title));rows(args[0].tracks);break;
    case 'After Hours':main.append(el('h1','','After Hours'),el('p','','Arctic hood Studio • Built-in offline recordings'));rows(studio);break;
    case 'Downloads':
      main.append(el('h1','','Offline Downloads'),btn('Import audio files',()=>cmd('import'),null,'chip'),btn('Find downloadable songs',()=>go('Downloadable'),null,'chip'));
      rows(downloads.concat(studio),'Downloads');break;
    case 'Downloadable':{
      main.append(el('h1','','Available offline on Audius'));
      const loading=el('p','','Checking download availability…');main.append(loading);
      json(audioRoot+'trending?time=week&limit=50&app_name=Sonora').then(data=>{
        if(n!==page)return;
        const songs=audiusSongs(data).filter(t=>t.downloadURL);
        if(!songs.length){loading.textContent='No downloadable tracks found.';return;}
        loading.remove();rows(songs,'Audius');
      }).catch(()=>{loading.textContent='Could not load songs. Check your connection.'});break;
    }
    case 'Liked Songs':main.append(el('h1','','Liked Songs'));rows(liked,'Liked Songs');break;
    case 'History':main.append(el('h1','','Listening History'));rows(historyList,'History');break;
    case 'Queue':renderQueueScreen();break;
    case 'Player':if(now)player();else main.append(el('p','','Choose a song first.'));break;
    case 'Search':main.append(el('h1','','Search'));search(n);break;
    case 'Explore':main.append(el('h1','','Explore'));renderExplore();break;
    case 'ExploreDetail':exploreDetail(n,args[0]);break;
    case 'Replay':renderReplay();break;
    case 'Charts':main.append(el('h1','','Charts'));catalog(n,screen,'browse',{browseId:'FEmusic_charts',formData:{selectedValues:[prefs.region]}},prefs.region,force);break;
    case 'Moods':main.append(el('h1','','Moods & Genres'));catalog(n,screen,'browse',{browseId:'FEmusic_moods_and_genres'},undefined,force);break;
    case 'Detail':{const t=args[0];main.append(el('h1','',t.title));catalog(n,screen,'browse',{browseId:t.id.startsWith('PL')?'VL'+t.id:t.id,params:t.params},undefined,force);break}
    case 'LocalMusic':renderLocalMusicScreen(n);break;
    case 'Spotify':renderSpotifyScreen(n);break;
    case 'SpotifyPlaylist':renderSpotifyPlaylistScreen(n,args[0]);break;
    case 'Lyrics':renderLyricsView();break;
    case 'Settings':main.append(el('h1','','Settings'));settings();break;
    case 'Equalizer':main.append(el('h1','','Equalizer'));equalizer();break;
  }
  main.scrollTop=scroll;
}

function field(label,key,options,type='checkbox',cb){
  const l=el('label','',label),input=el(options?'select':'input');
  if(options){
    options.forEach(o=>{const opt=el('option','',Array.isArray(o)?o[1]:o);opt.value=Array.isArray(o)?o[0]:o;input.append(opt)});
    input.value=prefs[key]??options[0];
  }else{input.type=type;if(type==='checkbox')input.checked=!!prefs[key];else input.value=prefs[key]??'#ffffff'}
  input.onchange=()=>{
    prefs[key]=input.type==='checkbox'?input.checked:typeof prefs[key]==='number'?Number(input.value):input.value;
    if(cb)cb(input);save('settings',prefs);theme();cmd('options',prefs);
    if(key==='sponsor'&&now&&online(now)){if(!prefs.sponsor)cmd('skip',[]);else if(now)skipAds(now,token)}
    if(key==='always')cmd('awake',prefs.always);
  };l.append(input);main.append(l);return input;
}

const windowsFields={region:'RegionCode',language:'LanguageCode',style:'LyricsStyle',offset:'LyricsOffsetMs',layout:'LyricsViewMode',ambient:'AmbientAlbumColors',awake:'LyricsKeepAwake',romanize:'LyricsRomanize',netease:'NetEaseLyricsEnabled',animated:'AnimatedBackground',smart:'SmartShuffle',sponsor:'SponsorBlockEnabled',clean:'HideExplicit',always:'KeepScreenOn',speed:'PlaybackSpeed',pitch:'PreservePitch',normalize:'VolumeNormalize',accent:'CustomAccentHex',bands:'EqBands',lit:'LyricsPrimaryColor',dim:'LyricsSecondaryColor'};
function exported(){
  const data={ActiveThemeId:themes[prefs.theme].Id,DarkMode:!prefs.light,LyricsTranslate:!!prefs.translation,LyricsTranslateLang:prefs.translation||'en',android:prefs};
  for(const [key,name] of Object.entries(windowsFields))if(prefs[key]!=null)data[name]=prefs[key];
  return data;
}
function restoreSettings(raw){
  try{
    const data=JSON.parse(raw.replace(/^\uFEFF/,''));if(!data.ActiveThemeId&&!data.RegionCode)throw Error();
    const patch={theme:Math.max(0,themes.findIndex(t=>t.Id===data.ActiveThemeId)),light:data.DarkMode===false};
    for(const [key,name] of Object.entries(windowsFields)){
      const v=data[name];if(v==null)continue;
      if(['accent','lit','dim'].includes(key)){if(/^#[0-9a-f]{6}$/i.test(v))patch[key]=v}
      else if(key==='bands'){if(Array.isArray(v)&&v.length===10&&v.every(x=>Number.isFinite(x)&&Math.abs(x)<=15))patch.bands=v}
      else if(key==='language'||key==='region'){if(/^[a-z]{2}$/i.test(v))patch[key]=v}
      else if(key==='speed'){if(v>=.5&&v<=2)patch.speed=+v}
      else if(key==='offset'){if(Number.isInteger(v))patch.offset=v}
      else if(key==='style'||key==='layout'){if(Number.isInteger(v)&&v>=0&&v<(key==='style'?styles.length:3))patch[key]=v}
      else if(typeof v==='boolean')patch[key]=v;
    }
    sheet('Apply Windows settings?',[[themes[patch.theme].Name+' - Apply',()=>{Object.assign(prefs,patch);save('settings',prefs);cmd('options',prefs);draw()}],['Cancel',()=>{}]]);
  }catch{toast('Select a valid Arctic hood settings JSON file')}
}
function settings(){
  field('Windows theme','theme',themes.map((t,i)=>[i,t.Name]),'',()=>delete prefs.accent);
  field('Light mode','light');field('Accent color','accent',null,'color');
  field('Region','region',['IN','ZZ','US','GB','JP','KR','DE','BR','CA','FR','AU','ES','MX','ID','IT','PK','AE']);
  field('Language','language',['en','hi','mr','bn','ta','te','es','de','fr','ja','ko']);
  main.append(el('h2','','Lyrics & Stage'));
  field('Lyric style','style',styles.map((s,i)=>[i,s]));
  field('Size','size',[18,22,25,27,30,34,38,42]);
  field('Offset (ms)','offset',null,'number');field('Word highlighting','karaoke');field('Animated backdrop','animated');field('Ambient album aura','ambient');field('Keep lyrics awake','awake');
  field('Translate to','translation',[['','Off'],'en','hi','mr','bn','ta','te','fr','es','de','ja','ko']);
  field('Romanize','romanize');field('NetEase fallback','netease');
  main.append(el('h2','','Playback'));
  field('Speed','speed',[.5,.75,1,1.25,1.5,1.75,2]);
  field('Crossfade (seconds)','crossfade',Array.from({length:13},(_,i)=>[i,i?String(i):'0 (gapless)']));
  field('Skip silence','skipSilence');field('Keep pitch','pitch');field('Wi-Fi quality','wifiQuality',[['lossless','Lossless (FLAC/ALAC)'],['high','High (Best YTM)'],['medium','Medium'],['low','Low (85 kbps)']]);field('Mobile data quality','dataQuality',[['lossless','Lossless (FLAC/ALAC)'],['high','High (Best YTM)'],['medium','Medium'],['low','Low (Data Saver)']]);field('Data saver (low kbps audio)','low');field('Smart shuffle','smart');field('Continue with radio','auto');field('Hide explicit','clean');field('SponsorBlock','sponsor');field('Keep screen awake','always');
  main.append(el('h2','','Hi-Res Lossless Module Source'));
  const modRow=el('label','','Module Index URL (FLAC/ALAC)');const modIn=el('input');modIn.type='url';modIn.placeholder='https://.../index.json';modIn.value=prefs.moduleUrl||'';
  modIn.onchange=()=>{prefs.moduleUrl=modIn.value.trim();save('settings',prefs);cmd('options',prefs);};modRow.append(modIn);main.append(modRow);
  const modBtns=el('div','rail');
  modBtns.append(btn('Test module source',async()=>{
    const u=(modIn.value||prefs.moduleUrl||'').trim();if(!u)return toast('Enter a module index URL first');
    try{const res=JSON.parse(await call('moduleHealth',u));toast('Module source OK ('+res.count+' modules)');}catch(e){toast('Module error: '+e.message)}
  },null,'primary'),btn('Clear module URL',()=>{modIn.value='';prefs.moduleUrl='';save('settings',prefs);cmd('options',prefs);toast('Module cleared')},null,'chip'));
  main.append(modBtns);
  main.append(el('h2','','Spotify Account'));
  const spAct=el('div','rail');
  call('spotifyStatus').then(raw=>{
    const st=JSON.parse(raw);if(n!==page&&screen!=='Settings')return;
    spAct.replaceChildren(st.connected?btn('Disconnect Spotify',()=>cmd('spotifyLogout'),null,'chip'):btn('Connect Spotify account',()=>cmd('spotifyLogin'),null,'primary'));
  }).catch(()=>{spAct.replaceChildren(btn('Connect Spotify account',()=>cmd('spotifyLogin'),null,'primary'));});
  main.append(spAct);
  main.append(el('h2','','Word-Synced Lyrics Providers'));
  field('Prefer word/syllable-synced lyrics','preferWordSync');
  ALL_LYRIC_PROVIDERS.forEach(([pname])=>{
    const enabled=!prefs.disabledLyricProviders.includes(pname);
    const lbl=el('label','',pname);const cb=el('input');cb.type='checkbox';cb.checked=enabled;
    cb.onchange=()=>{
      if(cb.checked)prefs.disabledLyricProviders=prefs.disabledLyricProviders.filter(x=>x!==pname);
      else if(!prefs.disabledLyricProviders.includes(pname))prefs.disabledLyricProviders.push(pname);
      save('settings',prefs);
    };
    lbl.append(cb);main.append(lbl);
  });
  const cred=el('small','','Providers: lrc.red, BiniLyrics, BetterLyrics, LyricsPlus, SimpMusic, Unison, Megalobiz, KuGou, LRCLIB & Genius.');cred.style.display='block';cred.style.margin='6px 0 12px';main.append(cred);
  main.append(btn('Equalizer',()=>go('Equalizer'),null,'chip'),el('h2','','Settings transfer'),btn('Export JSON',()=>cmd('export',exported()),null,'chip'),btn('Import JSON',()=>cmd('restore'),null,'chip'),btn('Clear search history',()=>{save('queries',[]);toast('Search history cleared')},null,'chip'));
}
function equalizer(){
  if(prefs.bands?.length!==10)prefs.bands=presets.Flat.slice();const r=el('div','rail');
  for(const [name,values] of Object.entries(presets))r.append(btn(name,()=>{prefs.bands=values.slice();save('settings',prefs);cmd('options',prefs);draw()},null,'chip'));
  main.append(r);
  ['31 Hz','62 Hz','125 Hz','250 Hz','500 Hz','1 kHz','2 kHz','4 kHz','8 kHz','16 kHz'].forEach((f,i)=>{
    const s=el('input'),l=el('label','',f),db=el('small','',prefs.bands[i]+' dB');s.type='range';s.min=-12;s.max=12;s.step=.5;s.value=prefs.bands[i];s.oninput=()=>{db.textContent=s.value+' dB'};s.onchange=()=>{prefs.bands[i]=+s.value;save('settings',prefs);cmd('options',prefs)};l.append(s,db);main.append(l)});
  field('Dynamics processing','normalize');
}

const nextCache=new Map();
function nextData(t){
  if(!nextCache.has(t.id)){
    if(nextCache.size>3)nextCache.delete(nextCache.keys().next().value);
    nextCache.set(t.id,api('next',{videoId:t.id,playlistId:'RDAMVM'+t.id,isAudioOnly:true,enablePersistentPlaylistPanel:true,tunerSettingValue:'AUTOMIX_SETTING_NORMAL'}).catch(e=>{nextCache.delete(t.id);throw e}));
  }
  return nextCache.get(t.id);
}
async function youtubeLyrics(t){
  if(!online(t))return '';
  const next=await nextData(t);
  const id=findAll(next,'browseId').find(v=>v.startsWith('MPLY'))||first(findAll(next,'tabRenderer')[1],'browseId');
  if(!id)return '';
  const body=request('timedLyrics',{browseId:id},prefs.region,prefs.language,visitor);
  const data=await json('https://music.youtube.com/youtubei/v1/browse?alt=json',body);
  return timedText(first(data,'timedLyricsData'))||txt(first(data,'musicDescriptionShelfRenderer')?.description);
}

function expectedSeconds(t){
  return now?.id===t.id&&duration>0?duration/1000:trackSeconds(t);
}
function cachedLyrics(t){
  const meta=read('lyricMeta'+t.id,{}),expected=expectedSeconds(t);
  if(meta.manual)return read('lrc'+t.id,'');
  if(meta.version!==3)return '';
  if(meta.source!=='youtube'&&expected&&(!meta.duration||Math.abs(meta.duration-expected)>1.5))return '';
  return lyricsMemCache.get(t.id)||read('lrc'+t.id,'');
}
function pickRecording(lib,t,expected){
  const norm=x=>(x||'').toLowerCase().replace(/\((?:official|lyrics?|audio|video|hd)[^)]*\)/g,'').replace(/[^\p{L}\p{N}]/gu,'');
  const mainArtist=x=>norm((x||'').split(/,|;| & | feat\.? /i)[0]);
  if(!Array.isArray(lib))return null;
  const ranked=lib.filter(x=>norm(x.trackName)===norm(t.title)&&mainArtist(x.artistName)===mainArtist(t.artist)
    &&(!expected||x.duration>0&&Math.abs(x.duration-expected)<=1.5))
    .sort((a,b)=>Math.abs(a.duration-expected)-Math.abs(b.duration-expected)
      ||Number(norm(b.albumName)===norm(t.album))-Number(norm(a.albumName)===norm(t.album)));
  return ranked.find(x=>x.syncedLyrics)||ranked[0]||null;
}
async function moduleSearchResults(n,query){
  if(!prefs.moduleUrl){main.append(el('p','','No Hi-Res module source configured yet.'),btn('Configure in Settings',()=>go('Settings'),null,'primary'));return;}
  const loading=el('p','','Searching Hi-Res module source...');main.append(loading);
  try{
    const list=JSON.parse(await call('moduleSearch','',JSON.stringify({indexUrl:prefs.moduleUrl,query,limit:25})));
    if(n!==page)return;
    loading.remove();
    if(!list.length){main.append(el('p','','No lossless matches found.'));return;}
    main.append(el('h2','','Hi-Res Lossless Results'));
    rows(list,'Hi-Res');
  }catch(e){if(n===page)loading.textContent='Module search error: '+e.message;}
}

async function renderLocalMusicScreen(n){
  main.append(el('h1','','Local Music'));
  const loading=el('p','','Scanning device audio...');main.append(loading);
  try{
    const res=JSON.parse(await call('localMusic'));
    if(n!==page)return;
    loading.remove();
    if(!res.granted){
      main.append(el('p','','Grant audio storage access to integrate your local FLAC, M4A & MP3 library.'),
        btn('Allow Audio Library Access',()=>cmd('requestAudioPermission'),null,'primary'),
        btn('Import individual files',()=>cmd('import'),null,'chip'));
      return;
    }
    const tracks=res.tracks||[];
    if(!tracks.length){main.append(el('p','','No music files found on device.'),btn('Import audio files',()=>cmd('import'),null,'chip'));return;}
    main.append(el('p','',tracks.length+' local tracks found'));
    rows(tracks,'Local Music');
  }catch(e){if(n===page)loading.textContent='Could not scan device music: '+e.message;}
}

async function renderSpotifyScreen(n){
  main.append(el('h1','','Spotify'));
  const loading=el('p','','Checking Spotify session...');main.append(loading);
  try{
    const st=JSON.parse(await call('spotifyStatus'));
    if(n!==page)return;
    if(!st.connected){
      loading.remove();
      main.append(el('p','','Connect your Spotify account to stream your playlists and Liked Songs directly.'),
        btn('Connect Spotify Account',()=>cmd('spotifyLogin'),null,'primary'));
      return;
    }
    loading.textContent='Loading your Spotify playlists & Liked Songs...';
    const pls=JSON.parse(await call('spotifyPlaylists'));
    if(n!==page)return;
    loading.remove();
    const headBtns=el('div','rail');
    headBtns.append(btn('Refresh',()=>draw(false,true),'refresh','chip'),btn('Disconnect',()=>cmd('spotifyLogout'),null,'chip'));
    main.append(headBtns);
    pls.forEach(p=>{
      const r=el('div','row');
      r.append(art(p),meta(p,()=>go('SpotifyPlaylist',p),p.id==='liked'?'Your Liked Songs':'Playlist • '+p.artist));
      main.append(r);
    });
  }catch(e){
    if(n!==page)return;
    loading.textContent=e.message||'Spotify unavailable';
    main.append(btn('Reconnect Spotify',()=>cmd('spotifyLogin'),null,'primary'));
  }
}

async function renderSpotifyPlaylistScreen(n,pl){
  main.append(el('h1','',pl?.title||'Spotify Playlist'));
  const loading=el('p','','Loading Spotify tracks...');main.append(loading);
  try{
    const tracks=JSON.parse(await call('spotifyTracks',pl?.id||'liked'));
    if(n!==page)return;
    loading.remove();
    if(!tracks.length){main.append(el('p','','No tracks in this playlist.'));return;}
    rows(tracks,pl?.title||'Spotify');
  }catch(e){if(n===page)loading.textContent='Spotify error: '+e.message;}
}

async function lyricsFor(t,forcedProvider=''){
  if(!t)return '';
  const id=t.id,key='lrc'+id,metaKey='lyricMeta'+id;
  if(!forcedProvider){
    const cached=cachedLyrics(t);
    if(cached)return cached;
  }
  if(t.studio)return 'Instrumental';
  if(!forcedProvider&&lyricsInFlight.has(id))return lyricsInFlight.get(id);
  const task=(async()=>{
    let value='',source='plain',dur=expectedSeconds(t),wordSynced=false;
    try{
      const payload={
        videoId:t.id||'',
        title:t.title||'',
        artist:t.artist||'',
        album:t.album||'',
        durationMs:Math.round((expectedSeconds(t)||0)*1000),
        isrc:t.isrc||'',
        provider:forcedProvider||'',
        preferWordSync:prefs.preferWordSync!==false,
        disabled:prefs.disabledLyricProviders||[]
      };
      const res=JSON.parse(await call('lyricsAll','',JSON.stringify(payload)));
      if(res&&res.lrc){value=res.lrc;source=res.provider||'Lyrics';wordSynced=!!res.wordSynced;}
    }catch{}
    if(!value&&(!forcedProvider||forcedProvider==='YouTube Music')&&online(t)){
      const yt=await youtubeLyrics(t).catch(()=>'');
      if(yt){value=yt;source='YouTube Music';}
    }
    if(!forcedProvider&&read(metaKey,{}).manual)return read(key,'');
    if(value){
      if(lyricsMemCache.size>40)lyricsMemCache.delete(lyricsMemCache.keys().next().value);
      lyricsMemCache.set(id,value);save(key,value);
      save(metaKey,{version:3,source,wordSynced,duration:dur});
    }
    return value||'';
  })();
  if(!forcedProvider){
    const wrapped=task.finally(()=>lyricsInFlight.delete(id));
    lyricsInFlight.set(id,wrapped);
    return wrapped;
  }
  return task;
}

function lyricTools(){
  const t=now;
  const adjust=ms=>{lyricShift=ms?lyricShift+ms:0;save('shift'+t.id,lyricShift);const lbl=$('#winOffsetLbl');if(lbl)lbl.textContent=(prefs.offset+lyricShift>=0?'+':'')+((prefs.offset+lyricShift)/1000).toFixed(2)+'s';toast('Lyrics offset '+(prefs.offset+lyricShift)+' ms');sync(true)};
  const switchProvider=()=>sheet('Switch lyrics provider',[
    ['Auto (All 10 providers)',()=>{lyricsMemCache.delete(t.id);localStorage.removeItem('lrc'+t.id);localStorage.removeItem('lyricMeta'+t.id);draw()}],
    ...ALL_LYRIC_PROVIDERS.map(([pname])=>[pname,async()=>{
      toast('Fetching from '+pname+'...');
      const v=await lyricsFor(t,pname).catch(()=>'');
      if(now?.id===t.id&&screen==='Lyrics'){
        if(v)showLines(v);else toast(pname+' had no lyrics for this track');
      }
    }]),
    ['YouTube Music',async()=>{
      const v=await lyricsFor(t,'YouTube Music').catch(()=>'');
      if(now?.id===t.id&&screen==='Lyrics'){if(v)showLines(v);else toast('YouTube Music had no lyrics');}
    }]
  ]);
  sheet('Lyrics Tools',[['Share lyrics (Instagram / WhatsApp)',shareLyricsSheet,'share'],['Switch lyrics provider',switchProvider],['Show 0.25s earlier',()=>adjust(250)],['Show 0.25s later',()=>adjust(-250)],['Reset offset',()=>adjust(0)],['Import LRC file',()=>cmd('lrc',t.id)],['Refetch lyrics',()=>{lyricsMemCache.delete(t.id);localStorage.removeItem('lrc'+t.id);localStorage.removeItem('lyricMeta'+t.id);draw()}],['Lyrics settings',()=>go('Settings')]]);
}

async function translate(rows,version){
  const lang=prefs.translation||'en';
  for(let i=0;i<rows.length;i+=8){
    if(version!==lyricsVersion||screen!=='Lyrics')return;
    const batch=rows.slice(i,i+8),query=batch.map(l=>l.words).join('\n');
    try{
      const data=await json('https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl='+enc(lang)+'&dt=t'+(prefs.romanize?'&dt=rm':'')+'&q='+enc(query));
      for(const column of [0,3]){
        if(column===0&&!prefs.translation||column===3&&!prefs.romanize)continue;
        const out=data[0].map(x=>x[column]||'').join('').trim().split('\n');
        if(out.length===batch.length)out.forEach((s,j)=>batch[j].txtNode?.append(el('small','winSyncSub',s)));
      }
    }catch{return}
  }
}

function showLines(value){
  const host=$('#words');if(!host)return;
  host.replaceChildren();lines=parseLyrics(value||'');active=-2;lyricShift=read('shift'+now.id,0);
  const badge=$('#lyricBadge');
  const meta=read('lyricMeta'+now.id,{});
  const prov=meta.manual?'Imported':(meta.source||'');
  const syncLbl=!lines.length?'No lyrics':meta.wordSynced?'Word-Synced':lines[0].at!=null?'Synced Lyrics':'Plain Lyrics';
  if(badge)badge.textContent=now.artist+'  •  '+syncLbl+(prov?' ('+prov+')':'');
  if(!lines.length){
    host.append(el('p','','No synced lyrics found for this recording.'),btn('Import LRC / Text',()=>cmd('lrc',now.id),null,'chip'));
    updateHeroDom(-1,-1);return;
  }
  const frag=document.createDocumentFragment();
  lines.forEach((line,i)=>{
    const row=el('button','winSyncRow');
    row.onclick=()=>{hold=0;if(line.at!=null)cmd('seek',Math.max(0,line.at-prefs.offset-lyricShift));else highlight(i)};
    const stamp=el('span','winSyncStamp',line.at!=null?clock(line.at):'•••');
    const txtWrap=el('div','winSyncTxt');
    if(prefs.karaoke&&line.at!=null){
      line.tokens=wordCues(line,lines[i+1]?.at);
      for(const cue of line.tokens){cue.node=el('span','',cue.text);txtWrap.append(cue.node)}
    }else txtWrap.textContent=line.words;
    line.node=row;line.txtNode=txtWrap;
    row.append(stamp,txtWrap);frag.append(row);
  });
  host.append(frag);
  if(lines[0].at==null)highlight(0);else sync(true);
  if(prefs.translation||prefs.romanize)translate(lines,lyricsVersion);
}

function updateHeroDom(curLine,posMs){
  const heroDom=$('#heroDom'),coverSlot=$('#coverSlot');
  if(!heroDom||!window.SonoraLyricsStage)return;
  const accentHex=(albumColors&&albumColors[0])||themes[prefs.theme].AccentHex;
  const nextAt=curLine>=0?lines[curLine+1]?.at:null;
  const curObj=curLine>=0?lines[curLine]:null;
  const sw=curObj?wordSweepStates(curObj,nextAt,posMs):{tokens:[]};
  let curWord=-1;
  if(curObj&&sw.sweeps)for(let i=0;i<sw.sweeps.length;i++)if(sw.sweeps[i]>0)curWord=i;
  if(coverSlot&&!coverSlot.hidden){
    const cKey=now.id+'|'+curLine+'|'+curWord;
    if(coverSlot.dataset.k!==cKey){
      coverSlot.dataset.k=cKey;
      coverSlot.replaceChildren(SonoraLyricsStage.build3DCoverCard(now,lines,curLine,curWord,sw.tokens,accentHex,true,null,posMs,duration));
    }
  }
  if(SonoraLyricsStage.isScene(prefs.style)||prefs.style===26)return;
  const key=prefs.style+'|'+curLine+'|'+curWord+'|'+lines.length+'|'+accentHex+'|'+(prefs.fontIdx||0);
  if(heroStateKey===key&&prefs.style!==25)return;
  const isNewLine=heroStateKey.split('|')[1]!==String(curLine);
  heroStateKey=key;
  SonoraLyricsStage.renderDomHero(heroDom,{
    style:prefs.style,lines,activeIdx:curLine,posMs,durationMs:duration,now,accentHex,
    fontName:VerciFontNames[prefs.fontIdx||0],animated:prefs.animated,isNewLine,isNewWord:true
  });
}

function highlight(i,instant){
  const host=$('#words');if(!host)return;
  if(active>=0&&lines[active]?.node)lines[active].node.classList.remove('active');
  active=i;
  lines.forEach((ln,idx)=>{
    if(!ln.node)return;
    ln.node.classList.toggle('past',idx<i);
    ln.node.classList.toggle('active',idx===i);
  });
  const b=lines[i]?.node;
  if(b&&Date.now()>hold&&!host._touching){
    const targetTop=Math.max(0,b.offsetTop-host.clientHeight*0.35);
    if(Math.abs(host.scrollTop-targetTop)>6){
      host.scrollTo({top:targetTop,behavior:instant?'auto':'smooth'});
    }
  }
}

function sync(force=false,advance=0){
  if(!now||!lines.length||screen!=='Lyrics')return;
  const ms=Math.max(0,position+advance+prefs.offset+lyricShift);
  const current=lines[0].at!=null?activeLine(lines,ms):Math.max(0,active);
  if(!force&&current===active&&advance>0&&Date.now()-(sync._lastDomMs||0)<20)return;
  sync._lastDomMs=Date.now();
  if(current>=0&&lines[current]?.tokens){
    const sw=wordSweepStates(lines[current],lines[current+1]?.at,ms);
    const accentHex=(albumColors&&albumColors[0])||'#ffde8a';
    const toks=lines[current].tokens;
    for(let wi=0;wi<toks.length;wi++){
      const cue=toks[wi];if(!cue.node)continue;
      const p=sw.sweeps?sw.sweeps[wi]:0;
      const col=p>=0.98?'#ffffff':p>0.02?accentHex:'rgba(255,255,255,0.58)';
      if(cue._c!==col){cue._c=col;cue.node.style.color=col;}
    }
  }
  updateHeroDom(current,ms);
  if(hold&&Date.now()>hold&&!$('#words')?._touching){hold=0;force=true;}
  if(current!==active||force){
    highlight(current,force);
  }
}

$('#prevpage').innerHTML=icon('back');$('#prevpage').onclick=back;
$('#settings').innerHTML=icon('settings');$('#settings').onclick=()=>go('Settings');
$('#reload').innerHTML=icon('refresh');$('#reload').onclick=()=>{cache.clear();draw(false,true)};
const av=btn('Profile',()=>go('Settings'),null,'avatarBadge');av.textContent='AK';$('header').prepend(av);

document.addEventListener('keydown',e=>{
  if(e.target.matches('input,select'))return;
  if(e.key==='Escape')back();
  if(e.key===' '&&now){e.preventDefault();toggle()}
  if(e.key==='ArrowLeft'||e.key==='ArrowRight')cmd('seek',Math.max(0,position+(e.key==='ArrowLeft'?-5000:5000)));
});
cmd('ready');draw();
call('files').then(raw=>{
  const ids=JSON.parse(raw);downloads=downloads.filter(x=>ids.includes(x.id));save('downloads',downloads);
  if(screen==='Downloads'||screen==='Library')draw(true);
});
