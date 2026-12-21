'use strict';
const styles=['Kinetic Glow','Fisheye Lens','Codestyle','Constellation','Branches','Message Bubbles','3D Wall','Raindrop Glass','Neon Vinyl Stage','Liquid Wave','Comic Pop','Aurora Wind','Snowfall Frost','Thunderstorm Neon','Golden Sunset','Cherry Blossom Wind','Fireflies & Embers','Karaoke Spotlight','Typewriter Paper','Equalizer Bars','3D Album Cover','3D Lyrics Tracking','Ocean Waves & Mist','Meteor Shower','Matrix Rain','Receipt','Amber Trail'];
const filters={All:'',Songs:'EgWKAQIIAWoMEA4QChADEAQQCRAF',Videos:'EgWKAQIQAWoMEA4QChADEAQQCRAF',Albums:'EgWKAQIYAWoMEA4QChADEAQQCRAF',Artists:'EgWKAQIgAWoMEA4QChADEAQQCRAF',Playlists:'Eg-KAQwIABAAGAAgACgBMABqChAEEAMQCRAFEAo%3D'};
const IOS_UA='com.google.ios.youtube/21.26.4 (iPhone16,2; U; CPU iOS 18_3_2 like Mac OS X;)';
const ANDROID_UA='com.google.android.youtube/21.26.364 (Linux; U; Android 15; en_US; Pixel 9 Pro; Build/AP4A.250205.002; Cronet/132.0.6834.79) gzip';

function request(endpoint,body,region='IN',hl='en',visitorData){
  let client;
  if(endpoint==='timedLyrics'){
    client={clientName:'ANDROID_MUSIC',clientVersion:'7.21.50'};
  }else if(endpoint==='player'){
    client={clientName:'IOS',clientVersion:'20.03.02',deviceMake:'Apple',deviceModel:'iPhone16,2',osName:'iPhone',osVersion:'18.2.0.22C152'};
  }else if(endpoint==='player_android'){
    client={clientName:'ANDROID',clientVersion:'20.10.38',androidSdkVersion:34,osName:'Android',osVersion:'14'};
  }else{
    client={clientName:'WEB_REMIX',clientVersion:'1.'+new Date().toISOString().slice(0,10).replace(/-/g,'')+'.01.00'};
  }
  Object.assign(client,{hl});
  if(visitorData)client.visitorData=visitorData;
  if(region!=='ZZ')client.gl=region;
  return {context:{client,user:{}},...body};
}

function pickAudioFormat(streamingData,lowData=false){
  if(!streamingData)return null;
  const adaptive=(streamingData.adaptiveFormats||[]).filter(f=>f&&f.url&&/^audio\//i.test(f.mimeType||''));
  const mp4=adaptive.filter(f=>/^audio\/mp4/i.test(f.mimeType||''));
  const pool=mp4.length?mp4:adaptive;
  if(pool.length){
    pool.sort((a,b)=>(b.bitrate||0)-(a.bitrate||0));
    if(lowData){
      const saver=pool.filter(f=>(f.bitrate||0)<=85000);
      if(saver.length)return saver[0].url;
      return pool[pool.length-1].url;
    }
    return pool[0].url;
  }
  const formats=(streamingData.formats||[]).filter(f=>f&&f.url);
  return formats[0]?.url||null;
}

function findAll(root,key,output=[]){
  if(root && typeof root==='object'){
    if(root[key]!=null)output.push(root[key]);
    else for(const value of Object.values(root))findAll(value,key,output);
  }
  return output;
}
const first=(obj,key)=>findAll(obj,key)[0], txt=x=>x?.runs?.map(r=>r.text).join('')||x?.simpleText||'';

function items(root){
  const result=new Map();
  function walk(x){
    if(!x||typeof x!=='object')return;
    const r=x.musicResponsiveListItemRenderer||x.musicTwoRowItemRenderer||x.playlistPanelVideoRenderer||x.musicNavigationButtonRenderer||x.musicMultiRowListItemRenderer||x.musicCardShelfRenderer;
    if(!r){Object.values(x).forEach(walk);return}
    const cols=(r.flexColumns||[]).map(c=>c.musicResponsiveListItemFlexColumnRenderer?.text);
    const head=r.title||cols[0]||r.buttonText, title=txt(head);
    const sub=txt(r.subtitle||r.longBylineText||cols[1]);
    const third=cols[2]?txt(cols[2]):'';
    const nav=r.navigationEndpoint||head?.runs?.[0]?.navigationEndpoint||r.clickCommand;
    const browse=nav?.browseEndpoint, play=nav?.watchEndpoint;
    const video=r.videoId||r.playlistItemData?.videoId||play?.videoId||(!browse&&first(r,'watchEndpoint')?.videoId);
    const id=video||browse?.browseId||nav?.watchPlaylistEndpoint?.playlistId;
    if(!title||!id)return;
    const kind=video?'song':id.startsWith('UC')?'artist':id.startsWith('MPRE')?'album':id.startsWith('FE')&&browse?.params?'mood':'playlist';
    const art=first(r.thumbnail||r.thumbnailRenderer,'thumbnails')||[];
    const rawCover=art.reduce((best,t)=>(!best||(t.width||0)>(best.width||0))?t:best,null)?.url||'';
    const cover=upgradeCover(rawCover,720);
    const parts=sub.split(/\s*[\u2022\u00b7\u0007\ufffd]\s*/).filter(s=>s&&!/^(song|video|album|single|artist|playlist|EP)$/i.test(s));
    const lengthText=txt(r.lengthText||r.fixedColumns?.[0]?.musicResponsiveListItemFixedColumnRenderer?.text);
    const durToken=[lengthText,...parts].find(s=>/^\d{1,2}:\d{2}(:\d{2})?$/.test(s))||'';
    const nonDur=parts.filter(s=>s!==durToken);
    const artist=nonDur[0]||kind;
    const album=nonDur[1]||third||'';
    result.set(kind==='mood'?id+browse.params:id,{id,title,artist,album,durText:durToken,kind,cover,params:browse?.params,explicit:!!first(r,'musicInlineBadgeRenderer')&&!!findAll(r,'iconType').includes('MUSIC_EXPLICIT_BADGE')});
  }
  walk(root);
  return [...result.values()];
}

function upgradeCover(url,size=600){
  if(!url||typeof url!=='string')return '';
  try{
    if(/googleusercontent\.com|ggpht\.com/i.test(url)){
      if(/=[sw]\d+/i.test(url))return url.replace(/=[sw]\d+[^/?#]*/i,'=w'+size+'-h'+size+'-l90-rj');
      return url+(url.includes('=')?'-':'=')+'w'+size+'-h'+size+'-l90-rj';
    }
    if(/i\.ytimg\.com\/vi\//i.test(url)&&size>=720){
      return url.replace(/\/(default|mqdefault|hqdefault|sddefault)(\.jpg(?:\?.*)?)$/i,'/maxresdefault$2');
    }
  }catch{}
  return url;
}

function trackSeconds(t){
  if(Number(t.duration)>0)return Number(t.duration);
  return /^\d{1,2}:\d{2}(:\d{2})?$/.test(t.durText||'')?t.durText.split(':').reduce((n,v)=>n*60+Number(v),0):0;
}

function timedText(rows){
  if(!Array.isArray(rows)||!rows.length)return '';
  const lines=rows.filter(r=>r?.lyricLine?.trim());
  const stamps=lines.map(r=>Number(r.cueRange?.startTimeMilliseconds??NaN));
  if(stamps.some((ms,i)=>!Number.isFinite(ms)||ms<0||(i&&ms<stamps[i-1]))||!(stamps.at(-1)>0))
    return lines.map(r=>r.lyricLine).join('\n');
  return lines.map((r,i)=>'['+Math.floor(stamps[i]/60000)+':'+(stamps[i]%60000/1000).toFixed(3)+']'+r.lyricLine).join('\n');
}

function parseLyrics(source){
  const lines=source.replace(/\r/g,'').split('\n'), timed=[];
  const offset=Number(source.match(/\[offset:([+-]?\d+)\]/i)?.[1]||0);
  for(const raw of lines){
    const stamp=/\[(\d+):(\d+(?:[.:]\d+)?)\]/g;
    const words=raw.replace(stamp,'').replace(/<\d+:\d+(\.\d+)?>/g,'').trim();
    if(!words)continue;
    let m;
    const cues=[];
    const parts=raw.replace(stamp,'').split(/<(\d+):(\d+(?:\.\d+)?)>/);
    for(let i=1;i+2<parts.length;i+=3){
      const text=parts[i+2];
      if(text)cues.push({at:Math.round((Number(parts[i])*60+Number(parts[i+1]))*1000)-offset,text});
    }
    while((m=stamp.exec(raw))){
      const at=Math.max(0,Math.round((+m[1]*60+Number(m[2].replace(':','.')))*1000)-offset);
      const line={at,words};
      if(cues.length&&parts[0].trim()==='')line.cues=cues;
      timed.push(line);
    }
  }
  return timed.length?timed.sort((a,b)=>a.at-b.at):lines.map(x=>x.trim()).filter(x=>x&&!/^\[.*\]$/.test(x)).map(words=>({words}));
}

function activeLine(lines,ms){
  let l=0,r=lines.length;
  while(l<r){let mid=(l+r)>>1;if(lines[mid].at<=ms)l=mid+1;else r=mid}
  return l-1;
}

function estimatedVocalSpan(line,nextAt){
  const end=nextAt!=null&&nextAt>line.at?nextAt:line.at+4000;
  const span=end-line.at;
  return (span>9500?6500:Math.max(400,span))*0.88;
}

function wordCues(line,next){
  if(line.cues)return line.cues;
  if(line.at==null)return [];
  const tokens=line.words.match(/\S+\s*/g)||[];
  const span=Math.min(9000,estimatedVocalSpan(line,next));
  return tokens.map((text,i)=>({text,at:line.at+span*i/Math.max(1,tokens.length)}));
}

function wordSweepStates(line,nextAt,posMs){
  if(!line)return {tokens:[],sweeps:[]};
  if(line.cues&&line.cues.length){
    const tokens=line.cues.map(c=>c.text);
    const sweeps=line.cues.map((c,i)=>{
      const endMs=i+1<line.cues.length?line.cues[i+1].at:(c.at+420);
      const dur=Math.max(140,endMs-c.at);
      return Math.max(0,Math.min(1,(posMs-c.at)/dur));
    });
    return {tokens,sweeps};
  }
  const split=(line.words||'').trim().split(/\s+/).filter(Boolean);
  if(!split.length)return {tokens:[],sweeps:[]};
  const tokens=split.map((w,i)=>i<split.length-1?w+' ':w);
  const start=line.at||0;
  const span=estimatedVocalSpan(line,nextAt);
  const wordSpan=Math.max(60,span/tokens.length);
  const sweeps=tokens.map((_,i)=>Math.max(0,Math.min(1,(posMs-(start+i*wordSpan))/wordSpan)));
  return {tokens,sweeps};
}

function fallbackAlbumColors(id=''){
  const palette=[['#3CE0A1','#17463A'],['#1ED760','#0F4C3A'],['#FF5E8E','#6B1D3B'],['#A56BFF','#3F1F6B'],['#FF8A4C','#6E2D12'],['#4DA3FF','#1A396B']];
  let h=0;
  for(let i=0;i<id.length;i++)h=(h*31+id.charCodeAt(i))>>>0;
  return palette[h%palette.length];
}

function typedLyric(line,nextAt,posMs){
  if(!line||line.at==null)return '';
  const sw=wordSweepStates(line,nextAt,posMs);
  return sw.tokens.map((word,i)=>{
    const chars=typeof Intl!=='undefined'&&Intl.Segmenter
      ? Array.from(new Intl.Segmenter(undefined,{granularity:'grapheme'}).segment(word),x=>x.segment)
      : Array.from(word);
    return chars.slice(0,Math.floor(chars.length*sw.sweeps[i]+0.0001)).join('');
  }).join('');
}

function step(queue,index,delta,repeat,auto){
  if(!queue.length)return -1;
  if(auto&&repeat===2)return index;
  const next=index+delta;
  if(next<0)return repeat===1?queue.length-1:0;
  if(next>=queue.length)return repeat===1?0:-1;
  return next;
}

function shuffled(queue,smart){
  const pool=queue.slice(),out=[];
  while(pool.length){
    let choices=smart?pool.filter(t=>t.artist!==out[out.length-1]?.artist):pool;
    if(!choices.length)choices=pool;
    const track=choices[Math.floor(Math.random()*choices.length)];
    out.push(pool.splice(pool.indexOf(track),1)[0]);
  }
  return out;
}

if(typeof module!=='undefined')module.exports={request,pickAudioFormat,findAll,first,items,upgradeCover,parseLyrics,activeLine,wordCues,wordSweepStates,fallbackAlbumColors,step,shuffled,styles,filters,IOS_UA,ANDROID_UA};
