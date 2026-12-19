const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const java='app/src/main/java/com/sonora/music/';
process.chdir(__dirname);
const source=fs.readFileSync(java+'Playback.java','utf8');
function section(a,b){
 const i=source.indexOf(a),j=source.indexOf(b,i);
 assert(i>=0&&j>i,a);
 return source.slice(i,j);
}
const injected=[...section('private static final String WEB_ENGINE_JS=', 'void attachToHost').matchAll(/"(?:[^"\\]|\\.)*"/g)].map(m=>JSON.parse(m[0])).join('');
for(const hostname of ['music.youtube.com','www.youtube.com']){
 let interval,output;
 const media={currentTime:59,duration:169,paused:false,volume:1,playbackRate:1,readyState:4};
 let now=20000;
 const ctx={Date:{now:()=>now},location:{hostname},document:{querySelector:q=>q.includes('main-video')?media:null,getElementById:()=>null},console:{log(){}},setInterval:fn=>interval=fn,SonoraWebEngine:{report:(...a)=>output=a},__sonoraPage:4,__sonoraTrackId:'song'};
 ctx.window=ctx;
 vm.runInNewContext(injected,ctx);interval();
 assert.deepEqual(output,[4,'song',59000,169000,false,false,false,false,4,-1,0]);
 media.pause=()=>{media.paused=true};media.play=()=>{media.paused=false;return Promise.resolve()};
 media.networkState=2;media.readyState=2;
 let end=59.05;media.buffered={length:1,start:()=>0,end:()=>end};
 now+=500;interval();assert.equal(media.paused,false);assert.equal(output.at(-2),50);
 now+=200;end=61.2;interval();assert.equal(media.paused,false);
 now+=500;media.buffered={length:1,start:()=>59.08,end:()=>61};
 interval();assert.ok(Math.abs(media.currentTime-59.085)<.001);
 ctx.__sonoraResumeMs=95000;interval();assert.equal(media.muted,true);
 media.currentTime=95;interval();assert.equal(media.muted,false);
 ctx.__sonoraCmd('pause');now+=7000;interval();assert.equal(media.paused,true);
 const previous=output;
 ctx.document.getElementById=()=>({getVideoData:()=>({video_id:'other'})});
 interval();assert.equal(media.muted,true);assert.equal(output,previous);
 ctx.document.getElementById=()=>null;
 media.error={code:2};interval();assert.equal(output.at(-1),2);
 media.error=null;ctx.__sonoraDesiredPaused=false;media.paused=true;
 ctx.document.querySelector=q=>q.includes('main-video')?media:q.includes('.ad-showing')?{}:q.includes('skip-button')?{offsetWidth:0}:null;
 now+=2000;interval();assert.equal(media.paused,false);
 ctx.__sonoraCmd('pause');now+=2000;interval();assert.equal(media.paused,true);
 let fault;ctx.SonoraWebEngine.playerError=(...a)=>fault=a;
 ctx.document.querySelector=q=>q.includes('main-video')?media:q.includes('#reason')?{innerText:'Player error'}:null;
 ctx.__sonoraDesiredPaused=false;interval();media.duration=NaN;media.readyState=0;interval();assert.deepEqual(fault,[4,'song']);
}
console.log('PASS both injected clocks, 0:59 and media error reports');
// Compile the production watchdog and clock acceptance code with stand-ins for Android services.
const host=`package com.sonora.music;
class CheckRecovery {
 static class JSONObject { JSONObject put(String k,Object v)throws JSONException{return this;} }
 static class JSONException extends Exception {}
 static class SystemClock{static long time=1000;static long elapsedRealtime(){return time;}}
 static class android{
  static class util{static class Log{static void w(String a,String b){}static void e(String a,String b){}static void i(String a,String b){}}}
  static class net{static class Uri{static String encode(String s){return s;}}}
 }
 boolean webHostReady,ready=true,wanted=true,closing,webMode=true,webEndedHandled,failed,webPlaying=true;
 int pendingSeek=-1,webPosMs=59000,webDurMs=169000,requests,reloads;
 String webTrackId="song",track="song",url;
 CheckRecovery handler=this,webEngine=this;
 void postDelayed(Runnable a,long b){}
 void emit(String k,Object...args){}
 void runWebJs(String s){requests++;}void fail(String reason){failed=true;}
 void loadUrl(String u){url=u;reloads++;}
 void update(){}
 ${section('private final StreamRecovery recovery=', 'private int lastNativeUiMs')}
 ${section('private void seekWeb','private void runWebEffects')}
 void report(int serial,int posMs,boolean ended,int mediaError){
 String tid="song";boolean ad=false,seeking=false,paused=false;int mediaReady=4,durMs=169000,aheadMs=-1;
 ${section('if(serial!=pageSerial','boolean stateChanged=(!ready')}
 webPosMs=posMs;ready=true;
 }
 static void check(boolean b){if(!b)throw new AssertionError();}
 public static void main(String[] a){
 StreamRecovery slow=new StreamRecovery();slow.start(1000);slow.buffering(8000,90000);
 check(slow.poll(8100,true,true)!=StreamRecovery.Action.SWITCH);
 check(slow.poll(11500,true,true)==StreamRecovery.Action.SWITCH);
 CheckRecovery g=new CheckRecovery();g.recovery.start(1000);
 SystemClock.time=4200;g.watchdog.run();check(g.requests==1&&g.reloads==0);
 SystemClock.time=9100;g.watchdog.run();check(g.pendingSeek==59000&&g.url.equals("https://www.youtube.com/watch?v=song&t=59s"));
 g.report(0,169000,true,0);check(!g.ready&&g.pendingSeek==59000);
 g.report(1,0,false,0);check(g.pendingSeek==59000&&g.requests==3);
 for(int i=59;i<=169;i++){SystemClock.time+=1000;g.report(1,i*1000,i==169,0);g.watchdog.run();}
 check(g.webPosMs==169000&&g.reloads==1&&!g.failed);
 g=new CheckRecovery();g.recovery.start(SystemClock.time);g.wanted=false;
 SystemClock.time+=60000;g.watchdog.run();check(g.reloads==0);
 g.wanted=true;g.seekWeb(95000);g.report(0,59000,false,2);g.watchdog.run();check(g.reloads==0);SystemClock.time+=2500;g.watchdog.run();
 check(g.pendingSeek==95000&&g.url.endsWith("t=95s"));
 g.report(1,0,false,2);g.watchdog.run();g.report(2,0,false,2);g.watchdog.run();
 check(g.failed&&g.reloads==2);
 g=new CheckRecovery();g.report(0,59000,true,0);g.watchdog.run();check(g.reloads==0);g.watchdog.run();check(g.pendingSeek==59000);
 g=new CheckRecovery();g.recovery.start(SystemClock.time);
 g.report(0,59000,false,2);g.watchdog.run();SystemClock.time+=500;
 g.report(0,59500,false,0);g.watchdog.run();check(g.reloads==0&&g.webPosMs==59500);
 g.wanted=false;g.report(0,60100,false,0);check(g.webPosMs==59500);
 System.out.println("PASS simulated stall 0:59 to 2:49, stale callbacks, pause, seek, early end and bounded retry");
 }
}`;
fs.mkdirSync('build/recovery',{recursive:true});
fs.writeFileSync('build/recovery/CheckRecovery.java',host);
const {execFileSync}=require('node:child_process'),bin=process.env.JAVA_HOME+'/bin/';
execFileSync(bin+'javac',['-d','build/recovery',java+'StreamRecovery.java','build/recovery/CheckRecovery.java'],{stdio:'inherit'});
execFileSync(bin+'java',['-cp','build/recovery','com.sonora.music.CheckRecovery'],{stdio:'inherit'});
