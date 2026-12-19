// Runs the shipped scripts against a small in-memory phone UI and a simulated native bridge.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const path=require('node:path'),root=path.join(__dirname,'app/src/main/assets');
const {parseLyrics,activeLine,step,items,shuffled,styles,pickAudioFormat,wordSweepStates}=require(root+'/core.js');
const lines=parseLyrics('[offset:100]\n[00:01.20][00:03.000]one\n[00:02.20]two');
assert.deepEqual(lines.map(x=>x.at),[1100,2100,2900]);
assert.deepEqual([1099,1100,2099,2100,2900,1200].map(ms=>activeLine(lines,ms)),[-1,0,0,1,2,0]);
assert.equal(parseLyrics('plain\ntext').length,2);
assert.equal(step(lines,2,1,0,true),-1);assert.equal(step(lines,2,1,1,true),0);assert.equal(step(lines,1,1,2,true),1);
assert.equal(step(lines,1,-1,2,false),0);
const audioUrl=pickAudioFormat({adaptiveFormats:[{mimeType:'video/mp4',url:'https://v'},{mimeType:'audio/mp4; codecs="mp4a.40.2"',bitrate:131102,url:'https://hi'},{mimeType:'audio/mp4; codecs="mp4a.40.5"',bitrate:50386,url:'https://lo'}]});
assert.equal(audioUrl,'https://hi');
assert.equal(pickAudioFormat({adaptiveFormats:[{mimeType:'audio/mp4',bitrate:131102,url:'https://hi'},{mimeType:'audio/mp4',bitrate:50386,url:'https://lo'}]},true),'https://lo');
const samples=[1,2,3].map(i=>({id:'local-'+i,kind:'song',title:'Title '+i,artist:'Artist '+i}));
assert.deepEqual(shuffled(samples,true).map(x=>x.id).sort(),samples.map(x=>x.id));
assert.equal(items(['a','b'].map(params=>({musicNavigationButtonRenderer:{buttonText:{runs:[{text:params}]},clickCommand:{browseEndpoint:{browseId:'FE_category',params}}}}))).length,2);
const noop=()=>{},context=new Proxy({},{get:()=>noop});
class Element{
 constructor(tag){this.tag=tag;this.children=[];this.style={setProperty:noop};this.classList={toggle:noop,add:noop,remove:noop};this.dataset={};this.clientWidth=360;this.clientHeight=600;this.isConnected=true}
 addEventListener(){}
 setAttribute(k,v){this[k]=v}
 get firstChild(){return this.children[0]}
 get lastChild(){return this.children.at(-1)}
 append(...children){this.children.push(...children)}
 appendChild(child){this.children.push(child);return child}
 prepend(...children){this.children.unshift(...children)}
 replaceChildren(...children){this.children=children}
 remove(){this.isConnected=false}
 focus(){}
 scrollTo(){}
 getContext(){return context}
 click(){this.onclick()}
 querySelector(q){return flatten(this).slice(1).find(x=>q==='.'+x.className||q==='#'+x.id)||null}
 set innerHTML(x){
   this.html=x;
   this.children=[...x.matchAll(/<([a-z]+)[^>]*class="([^"]+)"[^>]*>/g)].map(m=>Object.assign(new Element(m[1]),{className:m[2]}));
   if(x.includes('id="elapsed"'))this.children=['elapsed','duration'].map(id=>Object.assign(new Element('small'),{id}));
 }
}
const tags=['main','nav','#mini','#modal','article','aside','#prevpage','#settings','#reload','header'];
const nodes=Object.fromEntries(tags.map(x=>[x,new Element(x)]));
nodes.header.append(Object.assign(new Element('strong'),{textContent:''}));
function flatten(node){return node instanceof Element?[node,...node.children.flatMap(flatten)]:[]}
const document={body:new Element('body'),createElement:t=>new Element(t),createElementNS:(_,t)=>new Element(t),createDocumentFragment:()=>new Element('fragment'),
 querySelector:q=>q==='header strong'?nodes.header.children.at(-1):nodes[q]||flatten(nodes.main).find(x=>q==='#'+x.id||q==='.'+x.className),
 querySelectorAll:q=>[...flatten(nodes.main),...flatten(nodes['#mini'])].filter(x=>x.className?.split(' ').includes(q.slice(1))),addEventListener:noop};
const commands=[],store=new Map();
const ctx=vm.createContext({document,window:{},console,URL,setTimeout:noop,clearTimeout:noop,requestAnimationFrame:noop,cancelAnimationFrame:noop,matchMedia:()=>({matches:false}),Image:Element,localStorage:{removeItem:k=>store.delete(k),getItem:k=>store.get(k)||null,setItem:(k,v)=>store.set(k,v)},Sonora:{call:noop,command:(k,v)=>commands.push([k,v])},samples,assert});
const run=s=>vm.runInContext(s,ctx);
// A browser's window is its global object.
ctx.window=ctx;
for(const file of ['themes.js','core.js','lyricsStage.js','app.js'])vm.runInContext(fs.readFileSync(root+'/'+file,'utf8'),ctx,{filename:file});
run(String.raw`
assert.equal(themes.length,31);
assert.equal(Object.keys(presets).length,10);
start(studio,0,'After Hours');assert.equal(now.title,'Glass Tide');assert.ok(saved(now));assert.ok(!online(now));
receive('ended',[now.id]);assert.equal(now.title,'Night Platform');move(-1);assert.equal(now.title,'Glass Tide');
for(const p of ['Home','Library','Search','Player','Downloads','Queue','History','Liked Songs','Charts','Moods','Settings','Equalizer'])go(p);
go('Lyrics');
for(let i=0;i<styles.length;i++){
 prefs.style=i;draw();
 showLines('[00:00.00]one\n[00:01.01]two\n[00:03.03]three');
 receive('time',[now.id,1010,200000,true]);assert.equal(active,1);
 receive('time',[now.id,3030,200000,true]);assert.equal(active,2);
 receive('time',[now.id,12,200000,true]);assert.equal(active,0);
}
`);
console.log('PASS • audio-only format picking, all 27 lyric styles, 31 themes, Spotify layout & controls');
run("position=83000;duration=188000;cmd('seek',138000);receive('time',[now.id,105000,188000,true]);assert.equal(position,83000);receive('time',[now.id,138100,188000,true]);assert.equal(position,138100);cmd('seek',45000);receive('time',[now.id,138200,188000,true]);assert.equal(position,138100);receive('time',[now.id,45100,188000,true]);assert.equal(position,45100);scrubbing=true;releaseScrub();assert.equal(scrubbing,false);const typedTest=parseLyrics('[00:00.00]<00:00.00>Hello <00:02.00>world')[0];assert.equal(typedLyric(typedTest,5000,0),'');assert.ok(typedLyric(typedTest,5000,1000).length>0);assert.equal(typedLyric(typedTest,5000,0),'');receive('stopped',[]);assert.equal(playing,false);assert.equal(ready,false);");
console.log('PASS seek acknowledgement, stale callback rejection, canceled drag, typewriter rewind and stopped state');

run(`
const receiptTest=document.createElement('div');
const verse='तेरे साथ चलते चलते '.repeat(12).trim()+' aVeryLongUnbrokenWordThatMustWrap';
SonoraLyricsStage.renderDomHero(receiptTest,{style:25,lines:[{at:0,words:verse}],activeIdx:0,posMs:2000,durationMs:60000,now,accentHex:'#ffffff'});
assert.equal(receiptTest._wordNodes.map(n=>n.textContent).join(''),verse);
assert.ok(receiptTest.querySelector('.winRecViewport'));
duration=100000;cmd('seek',110000);assert.equal(awaitingSeek.target,100000);
cmd('seek',80000);cmd('seek',15000);receive('time',[now.id,80000,100000,true]);assert.ok(awaitingSeek);
receive('time',[now.id,15000,100000,true]);assert.equal(position,15000);
`);
console.log('PASS long Hindi receipt, duration limit, rapid forward/back seek');

run(`
start([{id:'exampleSong',title:'Test',artist:'Audio',kind:'song'}],0,'Search');
receive('time',[now.id,59000,169000,true]);
receive('reconnecting',[now.id,59000]);
assert.equal(playing,false);assert.equal(position,59000);
receive('time',[now.id,60050,169000,true]);
assert.equal(position,60050);assert.equal(playing,true);assert.equal(reconnecting,false);
receive('failed',['old-song',5000,'media 2']);assert.equal(playing,true);
receive('failed',[now.id,59000,'media 2']);assert.equal(failedPosition,59000);
assert.equal(modal.hidden,false);
modal.hidden=true;toggle();
`);
assert.equal(JSON.parse(commands.filter(([key])=>key==='play').at(-1)[1]).resumeAt,59000);
console.log('PASS 0:59 reconnect, stale failure and manual resume');

run(`
const remixTest={id:'kugYXtEpMeM',title:'Love Me Not (feat. Rex Orange County)',artist:'Ravyn Lenae',durText:'3:09'};
assert.equal(trackSeconds(remixTest),189);
const candidates=[195,213,188].map(duration=>({artistName:'Ravyn Lenae',trackName:remixTest.title,duration,syncedLyrics:'timed'}));
assert.equal(pickRecording(candidates,remixTest,189).duration,188);
assert.equal(pickRecording(candidates,{...remixTest,title:'Love Me Not'},189),null);
assert.equal(timedText([{lyricLine:'plain'}]),'plain');
save('lrc'+remixTest.id,'old');save('lyricMeta'+remixTest.id,{version:2});
assert.equal(cachedLyrics(remixTest),'');
save('lyricMeta'+remixTest.id,{manual:true,version:2});assert.equal(cachedLyrics(remixTest),'old');
`);
console.log('PASS version selection, cache migration, imported lyrics and absent cue ranges');
if(process.argv.includes('--live-lyrics')){
  ctx.fetch=fetch;
  run(`json=async (url,body)=>{
    const res=await fetch(url,{method:body?'POST':'GET',headers:{'Content-Type':'application/json','Origin':'https://music.youtube.com'},body:body?JSON.stringify(body):undefined});
    if(!res.ok)throw Error('HTTP '+res.status);
    return res.json();
  };`);
  run(`(async()=>{
    for(const [t,firstAt] of [[remixTest,16160],[{...remixTest,title:'Love Me Not',id:'HfpR4tAmI7E',durText:'3:33'},16700]]){
      localStorage.removeItem('lrc'+t.id);localStorage.removeItem('lyricMeta'+t.id);
      const rows=parseLyrics(await lyricsFor(t));
      const meta=read('lyricMeta'+t.id,{});
      console.log('Live timing',t.id,meta.source,rows.length,rows.slice(0,3).map(l=>l.at));
      assert.equal(meta.source,'youtube');
      assert.ok(rows.some(r=>r.at===firstAt));assert.ok(rows.at(-1).at>150000);
      assert.equal(activeLine(rows,firstAt-1)+1,activeLine(rows,firstAt));
      assert.ok(cachedLyrics(t));
    }
  })()`).catch(e=>{console.error(e);process.exitCode=1});
}

run(`
go('Explore');go('Replay');
`);
console.log('PASS explore and replay screens open without a history');
run(`
const seed=(id,title,artist,album,dur,at)=>({id,title,artist,album,cover:'https://img.example/'+id+'.jpg',dur,at});
const stamp=Date.now();
listenLog=[seed('vid00000001','Song One','Artist A','Album X',200,stamp-1000),
  seed('vid00000001','Song One','Artist A','Album X',200,stamp-2000),
  seed('vid00000002','Song Two','Artist B','Album Y',180,stamp-3000),
  seed('vid00000003','Song Three','Artist A','Album X',240,stamp-4000)];
historyList=listenLog.map(e=>({id:e.id,title:e.title,artist:e.artist,album:e.album,cover:e.cover,kind:'song'}));
save('listenLog',listenLog);save('history',historyList);
homeFilter='All';
const st=replayStats('month');
assert.equal(st.plays,4);
assert.equal(st.minutes,14);
assert.equal(st.songs[0].title,'Song One');
assert.equal(st.songs[0].count,2);
assert.equal(st.artistCount,2);
const older=seed('vid00000009','Old Song','Artist Z','Album A',60,stamp-400*24*3600*1000);
listenLog=[...listenLog,older];
assert.equal(replayStats('year').plays,4);
assert.equal(replayStats('all').plays,5);
replayPeriod='month';
go('Home');
assert.equal(document.querySelectorAll('.moodTile').length,12,'Find Your Mood tiles');
assert.ok(document.querySelectorAll('.tallCard').length>=3,'Top Picks cards');
assert.ok(document.querySelectorAll('.row').length>=3,'Continue Playing rows');
assert.ok(document.querySelector('.railWrap'),'More like this placeholder');
go('Explore');
assert.equal(document.querySelectorAll('.exploreCard').length,EXPLORE_CATS.length,'Explore categories');
replayPeriod='month';
go('Replay');
assert.equal(document.querySelectorAll('.statCard').length,4,'Replay stat cards');
assert.ok(document.querySelectorAll('.rankNo').length>=3,'Replay ranked songs');
replayPeriod='year';draw();
assert.equal(document.querySelectorAll('.statCard').length,4,'yearly Replay');
replayPeriod='week';draw();
assert.equal(document.querySelectorAll('.statCard').length,4,'weekly Replay');
replayPeriod='month';
`);
console.log('PASS replay stats, top picks, moods, continue playing and explore grid');
run(`
save('queries',['arijit singh','lofi beats']);
go('Search');
assert.equal(document.querySelector('.suggestBox').hidden,true,'suggestions start hidden');
const form=document.querySelector('.spSearchBox'),inp=form.children[1];
inp.value='ari';inp.oninput();
assert.equal(document.querySelector('.suggestBox').hidden,false,'searching row shows');
assert.equal(document.querySelector('.suggestBox').children.length,2,'recent + searching rows');
inp.value='';inp.oninput();
assert.equal(document.querySelector('.suggestBox').hidden,true,'empty query hides the box');
go('ExploreDetail',EXPLORE_CATS[0]);
`);
assert.equal(nodes.nav.children.length,6,'Home, Search, Explore, Library, Lyrics, Queue');
console.log('PASS search suggestion states and the six-tab navigation');
run(`
start([{id:'abcdefghijk',title:'Share Me',artist:'Someone',kind:'song'}],0,'Search');
go('Lyrics');
showLines('[00:00.00]first line\\n[00:05.00]second line\\n[00:10.00]third line\\n[00:15.00]fourth line');
assert.equal(lyricExcerpt(now).length,4,'four lyric lines for the card');
shareLyricsText();
`);
const sent=commands.filter(c=>c[0]==='invite').pop();
assert.ok(sent[1].includes('Share Me'),'shares the title');
assert.ok(sent[1].includes('first line'),'shares the lyrics');
assert.ok(sent[1].includes('Shared from Arctic hood'),'signed by the app');
console.log('PASS lyrics sharing text');

run(`
// Codec/quality badge must stay hidden; only real states show.
start([{id:'abcdefghijk',title:'Share Me',artist:'Someone',kind:'song'}],0,'Search');
go('Player');
assert.equal($('#saving').hidden,true,'status line starts hidden');
receive('streamInfo',[now.id,{codec:'AAC 129 kbps',player:'BitChord Native (4ms)'}]);
assert.equal($('#saving').textContent,'','codec badge text is not shown');
assert.equal($('#saving').hidden,true,'codec badge stays hidden');
receive('loadingAudio',[now.id,50]);
assert.equal($('#saving').hidden,false,'loading status shows');
assert.ok($('#saving').textContent.includes('Preparing'),'loading text shown');
// Autoplay continuation works from every new shelf origin.
prefs.auto=true;origin='Top Picks';
assert.equal(autoplayAllowed(),true,'autoplay allowed from Top Picks');
origin='Continue Playing';
assert.equal(autoplayAllowed(),true,'autoplay allowed from Continue Playing');
origin='Liked Songs';
assert.equal(autoplayAllowed(),false,'autoplay exempt for Liked Songs');
origin='Search';
// BitChord-style queue sections.
start([{id:'abcdefghijk',title:'Queue Seed',artist:'A',kind:'song'},
  {id:'hijklmnopqr',title:'Second',artist:'B',kind:'song'},
  {id:'pqrstuvwxyz1',title:'Auto One',artist:'C',kind:'song',autoplay:true}],0,'Search');
go('Queue');
assert.equal(document.querySelectorAll('.row').length,3,'queue shows now + next + autoplay rows');
assert.equal(document.querySelectorAll('.current').length,1,'one current row');
const qHeads=document.querySelectorAll('.spSectionHead');
assert.ok(qHeads.length>=3,'queue section headings');
const headTexts=qHeads.map(h=>(h.children[0]&&h.children[0].children[0]||{}).textContent);
assert.ok(headTexts.includes('Now playing'),'Now playing section');
assert.ok(headTexts.includes('Next in queue'),'Next in queue section');
assert.ok(headTexts.includes('AutoPlay'),'AutoPlay section');
`);
console.log('PASS hidden codec badge, autoplay origins and queue sections');

run(`
const eligible=audiusSongs({data:[{id:'S123',title:'Audio',is_streamable:true,is_downloadable:true,user:{name:'Test'}},
  {id:'S124',title:'Stream only',is_streamable:true,is_downloadable:true,is_download_gated:true,user:{name:'Test'}}]});
assert.ok(downloadable(eligible[0]));assert.equal(downloadable(eligible[1]),false);
const linkedSong={id:'S125',title:'My file',artist:'Test',kind:'song'};
receive('linked',[linkedSong]);receive('linked',[linkedSong]);
assert.equal(downloads.filter(d=>d.id===linkedSong.id).length,1);
assert.ok(saved(linkedSong));
go('Downloads');go('Downloadable');
`);
console.log('PASS offline attachment, eligibility and download screens');
run(`(async()=>{
  prefs.auto=true;repeat=0;
  const seed={id:'seed0000001',artist:'A',title:'Seed',kind:'song'};
  const other={...seed,id:'other000001',title:'Unrelated result'};
  const panel=(...tracks)=>({playlistPanelRenderer:{contents:tracks.map(t=>({playlistPanelVideoRenderer:{
    videoId:t.id,title:{simpleText:t.title},longBylineText:{simpleText:t.artist}
  }}))}});
  let resolveRadio;
  const pendingRadio=new Promise(resolve=>resolveRadio=resolve);
  nextData=()=>pendingRadio;
  start([other,seed],1,'Search');
  assert.equal(queue.length,1);
  receive('ended',[seed.id]);
  resolveRadio(panel(seed,{...seed,id:'seed0000002',title:'Seed (Official Video)'},
    {...seed,id:'song0000001',title:'Same artist'},
    {...seed,id:'song0000002',artist:'B',title:'Related'}));
  for(let i=0;i<12;i++)await Promise.resolve();
  assert.equal(now.id,'song0000002');
  assert.equal(queue.length,3);
  receive('transition',[2,'song0000001']);
  assert.equal(now.id,'song0000001');
  receive('ended',['song0000002']);
  assert.equal(now.id,'song0000001');
  start([other,seed],0,'Liked Songs');
  assert.equal(queue.length,2);
  assert.equal(autoplayAllowed(),false);
  console.log('PASS delayed radio, search isolation, artist rotation, duplicate removal, transition and Liked Songs');
})()`).catch(e=>{console.error(e);process.exitCode=1});
