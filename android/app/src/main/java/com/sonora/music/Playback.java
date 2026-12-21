package com.sonora.music;

import android.app.*;
import android.bluetooth.*;
import android.content.*;
import android.content.pm.ServiceInfo;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.media.*;
import android.media.audiofx.*;
import android.media.session.*;
import android.net.*;
import android.net.wifi.WifiManager;
import android.os.*;
import android.webkit.*;
import android.telephony.TelephonyManager;
import android.telephony.PhoneStateListener;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;
import org.json.*;

public final class Playback extends Service {
    static Playback live;
    static MainActivity ui;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final ExecutorService artPool=Executors.newSingleThreadExecutor();
    private final ExecutorService ioPool=Executors.newCachedThreadPool();
    private final LocalStreamProxy proxy=new LocalStreamProxy();
    private MediaPlayer player, nextPlayer;
    private JSONObject nextTrack;
    private int nextIndex=-1, fadeStart=-1;
    private volatile int playTicket=0, nextResolveTicket=0;
    private boolean nextReady, sleepAfterTrack;
    private volatile long sleepAtElapsed=-1L;
    private volatile JSONArray silenceSpans=new JSONArray();
    private Future<?> silenceFuture, resolveFuture;
    private volatile String activeCodecBadge="";
    private final Runnable fadeClock=new Runnable(){
        @Override public void run(){
            if(!ready||webMode||player==null||!player.isPlaying())return;
            float sleepVol=sleepFadeVolume();
            if(nextReady&&nextPlayer!=null&&fadeLength()>0&&!sleepAfterTrack&&start<0){
                int position=player.getCurrentPosition();
                int remaining=player.getDuration()-position;
                if(fadeStart<0&&remaining>0&&remaining<=fadeLength()){
                    fadeStart=position;
                    nextPlayer.setVolume(0,0);
                    nextPlayer.start();
                    applySpeed(nextPlayer);
                }
                if(fadeStart>=0){
                    double progress=Math.min(1,Math.max(0,(position-fadeStart)/(double)Math.max(1,player.getDuration()-fadeStart)));
                    float outgoing=(float)Math.cos(progress*Math.PI/2)*sleepVol;
                    float incoming=(float)Math.sin(progress*Math.PI/2)*sleepVol;
                    player.setVolume(outgoing,outgoing);
                    nextPlayer.setVolume(incoming,incoming);
                    handler.postDelayed(this,35);
                    return;
                }
            }
            if(sleepVol<0.999f)try{player.setVolume(sleepVol,sleepVol);}catch(Exception ignored){}
            handler.postDelayed(this,sleepAtElapsed>0?200:35);
        }
    };

    private int fadeLength(){
        return Math.max(0,Math.min(12,options.optInt("crossfade",0)))*1000;
    }

    private void applySpeed(MediaPlayer media){
        try{
            float speed=(float)Math.max(.5,Math.min(2,options.optDouble("speed",1)));
            media.setPlaybackParams(media.getPlaybackParams().setSpeed(speed)
                .setPitch(options.optBoolean("pitch",true)?1:speed));
        }catch(IllegalStateException|IllegalArgumentException ignored){}
    }

    private void clearNext(){
        handler.removeCallbacks(fadeClock);
        if(nextPlayer==null)return;
        if(ready&&player!=null){
            try{player.setNextMediaPlayer(null);player.setVolume(1,1);}catch(IllegalStateException ignored){}
        }
        nextPlayer.release();nextPlayer=null;nextReady=false;fadeStart=-1;
    }

    private float sleepFadeVolume(){
        if(sleepAtElapsed<=0)return 1.0f;
        long rem=sleepAtElapsed-SystemClock.elapsedRealtime();
        if(rem>=30_000L)return 1.0f;
        if(rem<=0L)return 0.0f;
        return Math.max(0.0f,Math.min(1.0f,rem/30_000.0f));
    }

    private void refreshFade(){
        handler.removeCallbacks(fadeClock);
        if(ready&&wanted&&((fadeLength()>0&&nextReady)||sleepAtElapsed>0))handler.post(fadeClock);
    }

    private boolean isMeteredConnection(){
        try{
            ConnectivityManager cm=(ConnectivityManager)getSystemService(CONNECTIVITY_SERVICE);
            return cm!=null&&cm.isActiveNetworkMetered();
        }catch(Exception ignored){return false;}
    }

    private int qualityCeilingKbps(){
        boolean metered=isMeteredConnection();
        String key=metered?"dataQuality":"wifiQuality";
        String q=options.optString(key,options.optBoolean("low",false)?"low":(metered?"high":"lossless"));
        if("low".equalsIgnoreCase(q))return 85;
        if("medium".equalsIgnoreCase(q))return 140;
        if("high".equalsIgnoreCase(q))return 320;
        return Integer.MAX_VALUE;
    }

    private boolean allowsLosslessNow(){
        return qualityCeilingKbps()>=1000&&!options.optString("moduleUrl","").trim().isEmpty();
    }

    private String resolveStreamProxyUrl(JSONObject item,boolean allowWebFallback)throws Exception{
        String id=item.optString("id"),url=item.optString("url"),ua=item.optString("ua");
        if(id.matches("studio-[012]")||MainActivity.audio(this,id).isFile())return "";
        if(id.startsWith("ms-")||url.startsWith("content://")||MainActivity.remote(url)){
            if(MainActivity.remote(url)){
                Map<String,String> h=new LinkedHashMap<>();
                if(!ua.isEmpty())h.put("User-Agent",ua);
                return proxy.register(url,h,"audio/mp4",-1L);
            }
            return url;
        }
        String moduleUrl=options.optString("moduleUrl","").trim();
        String title=item.optString("title"),artist=item.optString("artist");
        int durSec=Math.max(0,item.optInt("duration",0));
        String qualityTier=allowsLosslessNow()?"LOSSLESS":(qualityCeilingKbps()<=85?"LOW":"HIGH");

        if(id.startsWith("mod::")){
            String[] pts=id.split("::",3);
            if(pts.length==3&&!moduleUrl.isEmpty()){
                YouTubeStreamResolver.Resolved r=ModuleEngine.resolveStream(moduleUrl,pts[1],pts[2],qualityTier);
                activeCodecBadge=r.codecLabel;
                return proxy.register(r.url,r.headers,r.mimeType,r.contentLength);
            }
        }

        if(!moduleUrl.isEmpty()&&allowsLosslessNow()){
            YouTubeStreamResolver.Resolved loss=ModuleEngine.matchAndResolve(moduleUrl,title,artist,durSec,"LOSSLESS");
            if(loss!=null){
                activeCodecBadge=loss.codecLabel;
                return proxy.register(loss.url,loss.headers,loss.mimeType,loss.contentLength);
            }
        }

        String videoId=id;
        if(id.startsWith("sp-")){
            videoId=findYouTubeMatchForSpotify(title,artist,durSec);
            if(videoId==null||videoId.isEmpty())throw new IOException("No match found on YouTube Music");
        }
        String region=options.optString("region","IN"),hl=options.optString("language","en");
        YouTubeStreamResolver.Resolved yt=YouTubeStreamResolver.resolve(videoId,qualityCeilingKbps(),false,region,hl);
        activeCodecBadge=yt.codecLabel;
        return proxy.register(yt.url,yt.headers,yt.mimeType,yt.contentLength);
    }

    private String findYouTubeMatchForSpotify(String title,String artist,int durSec)throws Exception{
        String q=(ModuleEngine.cleanSearchTitle(title)+" "+ModuleEngine.primaryArtist(artist)).trim();
        JSONObject client=new JSONObject().put("clientName","WEB_REMIX").put("clientVersion",PlayerClient.WEB_REMIX.clientVersion)
            .put("hl",options.optString("language","en")).put("gl",options.optString("region","IN"));
        JSONObject body=new JSONObject().put("context",new JSONObject().put("client",client).put("user",new JSONObject()))
            .put("query",q).put("params","EgWKAQIIAWoMEA4QChADEAQQCRAF");
        HttpURLConnection c=(HttpURLConnection)new URL("https://music.youtube.com/youtubei/v1/search?alt=json").openConnection();
        try{
            c.setRequestMethod("POST");c.setDoOutput(true);c.setConnectTimeout(6000);c.setReadTimeout(7000);
            c.setRequestProperty("Content-Type","application/json");
            c.setRequestProperty("User-Agent",PlayerClient.WEB_USER_AGENT);
            c.setRequestProperty("Origin","https://music.youtube.com");
            try(OutputStream o=c.getOutputStream()){o.write(body.toString().getBytes("UTF-8"));}
            if(c.getResponseCode()!=200)return null;
            ByteArrayOutputStream ms=new ByteArrayOutputStream();
            try(InputStream in=c.getInputStream()){byte[] b=new byte[16384];int n;while((n=in.read(b))!=-1)ms.write(b,0,n);}
            Matcher m=Pattern.compile("\"videoId\"\\s*:\\s*\"([A-Za-z0-9_-]{11})\"").matcher(ms.toString("UTF-8"));
            return m.find()?m.group(1):null;
        }finally{c.disconnect();}
    }

    private void prepareNext(){
        if(nextPlayer!=null||nextTrack==null||nextIndex<0||webMode||!ready||player==null||sleepAfterTrack||start>=0)return;
        final JSONObject candidateTrack=nextTrack;
        final String id=candidateTrack.optString("id");
        if(id.isEmpty()||id.equals(track.optString("id")))return;
        final int ticket=++nextResolveTicket;
        ioPool.execute(()->{
            try{
                String resolvedUri=resolveStreamProxyUrl(candidateTrack,false);
                handler.post(()->{
                    if(closing||ticket!=nextResolveTicket||webMode||!ready||player==null||nextPlayer!=null||sleepAfterTrack||start>=0)return;
                    if(candidateTrack!=nextTrack)return;
                    MediaPlayer candidate=new MediaPlayer();
                    nextPlayer=candidate;
                    configurePlayer(candidate);
                    candidate.setOnPreparedListener(m->{
                        if(m!=nextPlayer||closing){try{m.release();}catch(Exception ignored){}return;}
                        nextReady=true;
                        if(fadeLength()==0){
                            try{player.setNextMediaPlayer(candidate);}catch(IllegalStateException ignored){}
                        }else refreshFade();
                    });
                    candidate.setOnErrorListener((m,w,e)->{if(m==nextPlayer)clearNext();return true;});
                    try{
                        if(resolvedUri.startsWith("http://127.0.0.1"))candidate.setDataSource(resolvedUri);
                        else setNativeSource(candidate,id,candidateTrack.optString("url"),candidateTrack.optString("ua"));
                        candidate.prepareAsync();
                    }catch(Exception ex){clearNext();}
                });
            }catch(Exception ignored){}
        });
    }

    private void configurePlayer(MediaPlayer media){
        media.setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA)
            .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build());
        media.setWakeMode(this,PowerManager.PARTIAL_WAKE_LOCK);
        media.setOnCompletionListener(p->{if(p==player)completeTrack();});
        media.setOnSeekCompleteListener(p->{
            if(p==player&&ready&&!closing){
                emit("time",track.optString("id"),p.getCurrentPosition(),p.getDuration(),p.isPlaying());update();
            }
        });
    }

    private void setNativeSource(MediaPlayer media,String id,String url,String ua)throws IOException{
        if(id.matches("studio-[012]")){
            int[] recordings={R.raw.glass_tide,R.raw.night_platform,R.raw.sunday_window};
            try(android.content.res.AssetFileDescriptor file=getResources().openRawResourceFd(recordings[id.charAt(7)-'0'])){
                media.setDataSource(file.getFileDescriptor(),file.getStartOffset(),file.getLength());
            }
        }else if(MainActivity.audio(this,id).isFile()){
            media.setDataSource(MainActivity.audio(this,id).getAbsolutePath());
        }else if(url!=null&&(url.startsWith("http://127.0.0.1")||url.startsWith("content://"))){
            media.setDataSource(this,android.net.Uri.parse(url));
        }else{
            Map<String,String> headers=ua.isEmpty()?Collections.emptyMap():Collections.singletonMap("User-Agent",ua);
            media.setDataSource(this,android.net.Uri.parse(url),headers);
        }
    }

    private void stageFollowing(){
        int following=serviceIndex+1;
        if(following>=serviceQueue.length()&&serviceRepeat==1)following=0;
        nextTrack=serviceRepeat==2||following==serviceIndex?null:serviceQueue.optJSONObject(following);
        nextIndex=nextTrack==null?-1:following;
        prepareNext();
    }

    private void completeTrack(){
        if(sleepAfterTrack){
            sleepAfterTrack=false;
            command("pause","");emit("sleep");return;
        }
        if(!webMode&&nextReady&&nextPlayer!=null&&wanted){
            MediaPlayer previous=player;
            player=nextPlayer;nextPlayer=null;nextReady=false;fadeStart=-1;
            if(eq!=null){eq.release();eq=null;}
            if(dynamics!=null){dynamics.release();dynamics=null;}
            previous.release();
            player.setVolume(1,1);
            if(!player.isPlaying())player.start();
            player.setOnErrorListener((m,w,e)->{if(m==player)nativeError(w,e);return true;});
            track=nextTrack;serviceIndex=nextIndex;nextTrack=null;nextIndex=-1;
            start=end=-1;skip=new JSONArray();lastNativeUiMs=-2000;
            effects();
            String id=track.optString("id");
            fetchCoverAsync(id,track.optString("cover"));
            stageFollowing();
            emit("transition",serviceIndex,id);
            scheduleSilenceAnalysis();
            update();
            return;
        }
        // Keep advancing when the Activity is suspended or the second player isn't ready.
        if(wanted&&nextTrack!=null&&nextIndex>=0){
            try{
                JSONObject upcoming=new JSONObject(nextTrack.toString());
                upcoming.put("options",options).put("resumeAt",0);
                serviceIndex=nextIndex;
                String id=upcoming.getString("id");
                emit("transition",serviceIndex,id);
                playTrack(upcoming.toString());
                stageFollowing();
                return;
            }catch(JSONException ignored){}
        }
        if(wanted&&serviceRepeat==2){
            command("seek","0");command("start","");return;
        }
        wanted=false;update();
        emit("ended",track.optString("id"));
    }
    private MediaSession session;
    private AudioManager sound;
    private PowerManager.WakeLock wakeLock;
    private WifiManager.WifiLock wifiLock;
    private AudioDeviceCallback deviceCallback;
    private Equalizer eq;
    private DynamicsProcessing dynamics;
    private JSONObject track,options=new JSONObject();
    private int serviceRepeat;
    private JSONArray serviceQueue=new JSONArray();
    private int serviceIndex=-1;
    private Bitmap coverArt;
    private String coverTrackId="",deviceName="This phone",deviceType="speaker";
    private boolean deviceBt=false;
    private WebView webEngine;
    private boolean webMode,webPlaying,webEndedHandled;
    private String webTrackId="";
    private int webPosMs,webDurMs,lastSessionPosMs=-1;
    private boolean ready, resume, wanted;
    private boolean closing;
    private final StreamRecovery recovery=new StreamRecovery();
    private int pageSerial, startedPage=-1, committedPage=-1;
    private int resets,lastAdPos=-1,bufferAhead=-1,reconnectCount;
    private long firstProgressMs,lastInfoAt;
    private String interruption="";
    private boolean infoDue;
    private void publishInfo(){
        if(!webMode)return;
        long now=SystemClock.elapsedRealtime();
        if(!infoDue&&now-lastInfoAt<2000)return;
        lastInfoAt=now;infoDue=false;
        try{
            JSONObject data=new JSONObject().put("player",recovery.standard()?"YouTube":"YouTube Music")
                .put("bufferMs",bufferAhead).put("retries",reconnectCount)
                .put("startMs",firstProgressMs).put("reason",interruption);
            emit("streamInfo",webTrackId,data);
        }catch(JSONException ignored){}
    }
    private long seekIssuedAt,loadStarted;
    private boolean seekRetried,deferredForCall;
    private final Runnable watchdog=new Runnable(){
        public void run(){
            if(closing||!webMode)return;
            long now=SystemClock.elapsedRealtime();
            String reason=recovery.reason();
            switch(recovery.poll(now,wanted&&!webEndedHandled,ready)){
                case RESUME:
                    // Do not tear down a slow but still buffering connection.
                    if(pendingSeek<0)runWebJs("(function(){var v=window.__sonoraMedia&&window.__sonoraMedia();"+
                        "if(!v||v.seeking||window.__sonoraDesiredPaused)return;var p=document.getElementById('movie_player');"+
                        "if(p&&p.playVideo)p.playVideo();else if(v.paused)v.play().catch(function(){});})();");
                    break;
                case SWITCH:
                    reconnectCount++;interruption=reason;infoDue=true;bufferAhead=-1;publishInfo();
                    if(pendingSeek<0&&webPosMs>0)pendingSeek=webPosMs;
                    android.util.Log.w("SonoraWeb","SONORA_DIAG "+reason+" resume="+pendingSeek+" origin="+recovery.origin());
                    emit("reconnecting",webTrackId,Math.max(0,pendingSeek));
                    reloadWeb();
                    break;
                case FAIL:
                    interruption=reason;infoDue=true;publishInfo();
                    android.util.Log.e("SonoraWeb","SONORA_DIAG exhausted "+reason);
                    fail(reason);
                    return;
                default:break;
            }
            handler.postDelayed(this,1000);
        }
    };
    private void reloadWeb(){
        recovery.resetTimer(SystemClock.elapsedRealtime());
        pageSerial++;
        ready=webPlaying=false;seekIssuedAt=0;resets=0;lastAdPos=-1;
        // Silence the previous document while the new source is loading.
        runWebJs("window.__sonoraTrackId='';window.__sonoraDesiredPaused=true;var oldMedia=document.querySelector('video,audio');if(oldMedia){oldMedia.muted=true;oldMedia.pause();}");
        webEngine.loadUrl(recovery.url(android.net.Uri.encode(webTrackId),pendingSeek));
        update();
    }
    private int lastNativeUiMs=-2000;
    private int start=-1,end=-1,pendingSeek=-1;
    private JSONArray skip=new JSONArray();

    private final CallGate calls=new CallGate();
    private boolean phoneBusy,internalPause;
    private Runnable unregisterMode;
    @android.annotation.TargetApi(31)
    private void observeMode(){
        AudioManager.OnModeChangedListener listener=mode->checkCall();
        sound.addOnModeChangedListener(getMainExecutor(),listener);
        unregisterMode=()->sound.removeOnModeChangedListener(listener);
    }
    private TelephonyManager telephony;
    private PhoneStateListener phoneListener;
    private final Runnable endCall=()->{
        if(!closing&&!inCall()&&calls.exit()&&track!=null)command("start","");
    };
    private boolean inCall(){
        int mode=sound.getMode();
        return phoneBusy||mode==AudioManager.MODE_RINGTONE||mode==AudioManager.MODE_IN_CALL||
            mode==AudioManager.MODE_IN_COMMUNICATION||mode==4||mode==5||mode==6;
    }
    private void checkCall(){
        if(closing||track==null)return;
        if(inCall()){
            handler.removeCallbacks(finishCall);endingCall=false;
            if(calls.enter(wanted||resume)){
                internalPause=true;
                try{command("pause","");}finally{internalPause=false;}
            }
        }else if(calls.active&&!endingCall){
            endingCall=true;handler.postDelayed(finishCall,600);
        }
    }
    private boolean endingCall;
    private final Runnable finishCall=()->{endingCall=false;endCall.run();};
    private final Runnable monitorCall=new Runnable(){
        public void run(){
            if(closing||track==null)return;
            checkCall();
            if(wanted||calls.active||resume)handler.postDelayed(this,400);
        }
    };
    void watchPhone(){
        if(phoneListener!=null||closing||checkSelfPermission(android.Manifest.permission.READ_PHONE_STATE)!=android.content.pm.PackageManager.PERMISSION_GRANTED)return;
        telephony=(TelephonyManager)getSystemService(TELEPHONY_SERVICE);
        if(telephony==null)return;
        try{
            phoneListener=new PhoneStateListener(){
                @Override public void onCallStateChanged(int state,String ignored){
                    phoneBusy=state!=TelephonyManager.CALL_STATE_IDLE;
                    checkCall();
                    if(calls.active){handler.removeCallbacks(monitorCall);handler.postDelayed(monitorCall,400);}
                }
            };
            telephony.listen(phoneListener,PhoneStateListener.LISTEN_CALL_STATE);
        }catch(RuntimeException unavailable){phoneListener=null;}
    }
    private final AudioManager.OnAudioFocusChangeListener focus=change->{
        if(closing)return;
        checkCall();
        if(calls.active)return;
        if(change==AudioManager.AUDIOFOCUS_GAIN){if(resume)command("start","");resume=false;}
        else if(wanted){
            command("pause","");resume=change!=AudioManager.AUDIOFOCUS_LOSS;
        }
    };
    private final BroadcastReceiver noisy=new BroadcastReceiver(){
        public void onReceive(Context c,Intent i){command("pause","");}
    };
    private final Runnable timer=()->{command("pause","");emit("sleep");};
    private void emit(String key,Object... values){if(ui!=null)ui.send(key,values);}

    private boolean foregroundStarted;
    private final Runnable notifAnimTick=new Runnable(){
        public void run(){
            if(closing||track==null)return;
            boolean playing=ready&&(webMode?webPlaying:(player!=null&&player.isPlaying()));
            if(!playing)return;
            PowerManager pm=(PowerManager)getSystemService(POWER_SERVICE);
            if(pm==null||pm.isInteractive()){
                postNotificationOnly(playing,false);
                handler.postDelayed(this,1000);
            }else{
                handler.postDelayed(this,2500);
            }
        }
    };

    private final Runnable clock=new Runnable(){
        public void run(){
            if(!ready||player==null)return;
            int ms=player.getCurrentPosition();
            if(player.isPlaying()){
                if(start>=0&&end>start&&ms>=end)player.seekTo(start);
                for(int i=0;i<skip.length();i++){
                    JSONArray range=skip.optJSONArray(i);
                    if(range!=null&&ms>=range.optInt(0)&&ms<range.optInt(1)-100)player.seekTo(range.optInt(1));
                }
            }
            emit("time",track.optString("id"),ms,player.getDuration(),player.isPlaying());
            if(player.isPlaying()&&options.optBoolean("skipSilence")){
                JSONArray ss=silenceSpans;
                for(int i=0;i<ss.length();i++){
                    JSONArray r=ss.optJSONArray(i);
                    if(r!=null&&ms>=r.optInt(0)&&ms<r.optInt(1)-120){player.seekTo(r.optInt(1));break;}
                }
            }
            if(Math.abs(ms-lastNativeUiMs)>=2000){
                lastNativeUiMs=ms;update();return;
            }
            if(player.isPlaying())handler.postDelayed(this,120);
        }
    };

    @Override public IBinder onBind(Intent i){return null;}
    @Override public void onCreate(){
        super.onCreate(); live=this;
        PoTokenMinter.init(this);
        YouTubeCipherSolver.init(this);
        sound=(AudioManager)getSystemService(AUDIO_SERVICE);
        watchPhone();
        if(Build.VERSION.SDK_INT>=31)try{observeMode();}catch(RuntimeException ignored){}
        PowerManager pm=(PowerManager)getSystemService(POWER_SERVICE);
        if(pm!=null){
            wakeLock=pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK,"Sonora:Playback");
            wakeLock.setReferenceCounted(false);
        }
        WifiManager wm=(WifiManager)getApplicationContext().getSystemService(WIFI_SERVICE);
        if(wm!=null){
            int mode=Build.VERSION.SDK_INT>=29?WifiManager.WIFI_MODE_FULL_LOW_LATENCY:WifiManager.WIFI_MODE_FULL_HIGH_PERF;
            wifiLock=wm.createWifiLock(mode,"Sonora:Stream");
            wifiLock.setReferenceCounted(false);
        }
        if(Build.VERSION.SDK_INT>=26){
            NotificationChannel ch=new NotificationChannel("music","Playback",NotificationManager.IMPORTANCE_LOW);
            ch.setShowBadge(false);
            ch.setLockscreenVisibility(Notification.VISIBILITY_PUBLIC);
            getSystemService(NotificationManager.class).createNotificationChannel(ch);
        }
        session=new MediaSession(this,"Arctic hood");
        session.setCallback(new MediaSession.Callback(){
            public void onPlay(){command("start","");}
            public void onPause(){command("pause","");}
            public void onStop(){stopPlayback();}
            public void onSkipToNext(){handleSkip(1);}
            public void onSkipToPrevious(){handleSkip(-1);}
            public void onSeekTo(long pos){command("seek",String.valueOf(pos));}
        });
        session.setActive(true);
        deviceCallback=new AudioDeviceCallback(){
            @Override public void onAudioDevicesAdded(AudioDeviceInfo[] added){refreshOutputDevice(true);}
            @Override public void onAudioDevicesRemoved(AudioDeviceInfo[] removed){refreshOutputDevice(true);}
        };
        sound.registerAudioDeviceCallback(deviceCallback,handler);
        refreshOutputDevice(false);
        IntentFilter filter=new IntentFilter(AudioManager.ACTION_AUDIO_BECOMING_NOISY);
        if(Build.VERSION.SDK_INT>=33)registerReceiver(noisy,filter,RECEIVER_NOT_EXPORTED);else registerReceiver(noisy,filter);
    }

    private void updateLocks(boolean active){
        try{
            if(wakeLock!=null){if(active&&!wakeLock.isHeld())wakeLock.acquire(4*60*60*1000L);else if(!active&&wakeLock.isHeld())wakeLock.release();}
            if(wifiLock!=null){if(active&&!wifiLock.isHeld())wifiLock.acquire();else if(!active&&wifiLock.isHeld())wifiLock.release();}
        }catch(Exception ignored){}
    }

    private void refreshOutputDevice(boolean pushUpdate){
        if(closing)return;
        String bestName="This phone",bestType="speaker";boolean bt=false;
        try{
            AudioDeviceInfo[] outs=sound.getDevices(AudioManager.GET_DEVICES_OUTPUTS);
            AudioDeviceInfo wired=null,btDev=null;
            for(AudioDeviceInfo d:outs){
                int t=d.getType();
                if(t==AudioDeviceInfo.TYPE_BLUETOOTH_A2DP||t==26||t==27||t==30||t==AudioDeviceInfo.TYPE_HEARING_AID||t==AudioDeviceInfo.TYPE_BLUETOOTH_SCO){
                    if(btDev==null||t!=AudioDeviceInfo.TYPE_BLUETOOTH_SCO)btDev=d;
                }else if(t==AudioDeviceInfo.TYPE_WIRED_HEADSET||t==AudioDeviceInfo.TYPE_WIRED_HEADPHONES||t==AudioDeviceInfo.TYPE_USB_HEADSET||t==AudioDeviceInfo.TYPE_USB_DEVICE){
                    if(wired==null)wired=d;
                }
            }
            if(btDev!=null){
                bt=true;bestType="bluetooth";
                CharSequence pn=btDev.getProductName();
                String s=pn==null?"":pn.toString().trim();
                bestName=(!s.isEmpty()&&!s.equalsIgnoreCase("Android")&&!s.equalsIgnoreCase(Build.MODEL))?s:queryConnectedBtProfileName();
            }else if(wired!=null){
                bestType="wired";
                CharSequence pn=wired.getProductName();
                String s=pn==null?"":pn.toString().trim();
                bestName=(!s.isEmpty()&&!s.equalsIgnoreCase(Build.MODEL))?s:"Wired Headphones";
            }
        }catch(Exception ignored){}
        boolean changed=!bestName.equals(deviceName)||bt!=deviceBt||!bestType.equals(deviceType);
        deviceName=bestName;deviceBt=bt;deviceType=bestType;
        if(pushUpdate&&(changed||track!=null)){
            emit("device",deviceName,deviceBt,deviceType);
            if(track!=null)update();
        }
    }

    @SuppressWarnings("deprecation")
    private String queryConnectedBtProfileName(){
        try{
            BluetoothAdapter ad=BluetoothAdapter.getDefaultAdapter();
            if(ad!=null&&ad.isEnabled()){
                for(BluetoothDevice bd:ad.getBondedDevices()){
                    try{
                        java.lang.reflect.Method m=bd.getClass().getMethod("isConnected");
                        Object ok=m.invoke(bd);
                        if(Boolean.TRUE.equals(ok)&&bd.getName()!=null&&!bd.getName().isEmpty())return bd.getName();
                    }catch(Exception ignored){}
                }
            }
        }catch(Exception ignored){}
        return "Bluetooth Audio";
    }

    void sendCurrentDevice(){emit("device",deviceName,deviceBt,deviceType);}

    private PendingIntent action(String name){
        return PendingIntent.getService(this,name.hashCode(),new Intent(this,Playback.class).setAction(name),PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
    }

    private void handleSkip(int delta){
        if(ui!=null){emit(delta>0?"next":"previous");return;}
        // Background fallback if Android destroyed MainActivity while user listens with phone locked!
        if(serviceQueue.length()>0&&serviceIndex>=0){
            int nxt=(serviceIndex+delta+serviceQueue.length())%serviceQueue.length();
            JSONObject item=serviceQueue.optJSONObject(nxt);
            if(item!=null){
                serviceIndex=nxt;
                try{
                    item.put("options",options);item.put("resumeAt",0);
                    String nextJson=item.toString();
                    handler.post(()->playTrack(nextJson));
                }catch(Exception ignored){}
            }
        }
    }

    private static String upgradeCoverUrl(String url){
        if(url==null)return "";
        if(url.contains("googleusercontent.com")||url.contains("ggpht.com")){
            if(url.matches(".*=[sw]\\d+.*"))return url.replaceAll("=[sw]\\d+[^/?#]*","=w600-h600-l90-rj");
            return url+(url.contains("=")? "-":"=")+"w600-h600-l90-rj";
        }
        return url;
    }

    private static Bitmap downloadCoverBitmap(String rawUrl){
        String[] candidates;
        if(rawUrl.contains("i.ytimg.com/vi/")){
            String maxUrl=rawUrl.replaceAll("/(default|mqdefault|hqdefault|sddefault)(\\.jpg(?:\\?.*)?)","/maxresdefault$2");
            String sdUrl=rawUrl.replaceAll("/(default|mqdefault|hqdefault|maxresdefault)(\\.jpg(?:\\?.*)?)","/sddefault$2");
            String hqUrl=rawUrl.replaceAll("/(default|mqdefault|sddefault|maxresdefault)(\\.jpg(?:\\?.*)?)","/hqdefault$2");
            candidates=new String[]{maxUrl,sdUrl,hqUrl,rawUrl};
        }else{
            candidates=new String[]{upgradeCoverUrl(rawUrl)};
        }
        for(String candidate:candidates){
            HttpURLConnection c=null;
            try{
                c=(HttpURLConnection)new URL(candidate).openConnection();
                c.setConnectTimeout(5000);c.setReadTimeout(6000);c.setRequestProperty("User-Agent",MainActivity.WEB);
                if(c.getResponseCode()==200){
                    Bitmap bmp=BitmapFactory.decodeStream(c.getInputStream());
                    if(bmp!=null&&bmp.getWidth()>0&&bmp.getHeight()>0){
                        if(candidate.contains("i.ytimg.com")&&Math.abs((bmp.getWidth()/(float)bmp.getHeight())-(4f/3f))<0.12f){
                            int cropH=Math.round(bmp.getWidth()*9f/16f);
                            int top=Math.max(0,(bmp.getHeight()-cropH)/2);
                            Bitmap cropped=Bitmap.createBitmap(bmp,0,top,bmp.getWidth(),Math.min(cropH,bmp.getHeight()-top));
                            if(cropped!=bmp)bmp.recycle();
                            bmp=cropped;
                        }
                        if(bmp.getWidth()!=bmp.getHeight()){
                            int side=Math.min(bmp.getWidth(),bmp.getHeight());
                            int x=(bmp.getWidth()-side)/2,y=(bmp.getHeight()-side)/2;
                            Bitmap sq=Bitmap.createBitmap(bmp,x,y,side,side);
                            if(sq!=bmp)bmp.recycle();
                            bmp=sq;
                        }
                        return bmp.getWidth()>480||bmp.getHeight()>480?Bitmap.createScaledBitmap(bmp,480,480,true):bmp;
                    }
                }
            }catch(Exception ignored){}
            finally{if(c!=null)c.disconnect();}
        }
        return null;
    }

    private void fetchCoverAsync(String id,String coverUrl){
        if(coverUrl==null||!coverUrl.startsWith("https://")){coverArt=null;coverTrackId=id;return;}
        if(id.equals(coverTrackId)&&coverArt!=null)return;
        coverArt=null;coverTrackId=id;
        artPool.execute(()->{
            Bitmap thumb=downloadCoverBitmap(coverUrl);
            if(thumb!=null){
                handler.post(()->{
                    if(!closing&&track!=null&&id.equals(track.optString("id"))){coverArt=thumb;coverTrackId=id;update();}
                });
            }
        });
    }

    private void postNotificationOnly(boolean playing,boolean promoteForeground){
        if(closing||track==null)return;
        int curPos=ready?(webMode?webPosMs:(player!=null?player.getCurrentPosition():0)):(pendingSeek>0?pendingSeek:0);
        int curDur=ready?(webMode?webDurMs:(player!=null?player.getDuration():-1)):-1;
        String title=track.optString("title"),artist=track.optString("artist");
        Intent openUi=new Intent(this,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP|Intent.FLAG_ACTIVITY_CLEAR_TOP);
        Notification.Builder b=Build.VERSION.SDK_INT>=26?new Notification.Builder(this,"music"):new Notification.Builder(this);
        if(Build.VERSION.SDK_INT>=26)b.setColorized(true);
        b.setContentTitle(title)
            .setContentText(artist)
            .setSmallIcon(R.drawable.notification_music)
            .setVisibility(Notification.VISIBILITY_PUBLIC)
            .setColor(NotificationLook.accent(coverArt))
            .setOngoing(playing)
            .setDeleteIntent(action("dismiss"))
            .setShowWhen(false)
            .setContentIntent(PendingIntent.getActivity(this,0,openUi,PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT))
            .setStyle(new Notification.DecoratedCustomViewStyle())
            .setOnlyAlertOnce(true);
        b.setCustomContentView(NotificationLook.compact(this,coverArt,title,artist,playing,action("toggle"),action("next")));
        b.setCustomBigContentView(NotificationLook.expanded(this,coverArt,title,artist,deviceName,playing,curPos,curDur,
            action("previous"),action("toggle"),action("next"),action("stop")));
        session.setSessionActivity(PendingIntent.getActivity(this,0,openUi,PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT));
        Notification notif=b.build();
        if(promoteForeground||!foregroundStarted){
            foregroundStarted=true;
            if(Build.VERSION.SDK_INT>=29)startForeground(10,notif,ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK);
            else startForeground(10,notif);
        }else{
            NotificationManager nm=(NotificationManager)getSystemService(NOTIFICATION_SERVICE);
            if(nm!=null)nm.notify(10,notif);
        }
    }

    void update(){
        if(closing||track==null)return;
        boolean playing=ready&&(webMode?webPlaying:(player!=null&&player.isPlaying()));
        int curPos=ready?(webMode?webPosMs:(player!=null?player.getCurrentPosition():0)):(pendingSeek>0?pendingSeek:0);
        int curDur=ready?(webMode?webDurMs:(player!=null?player.getDuration():-1)):-1;
        updateLocks(playing||wanted);
        String title=track.optString("title"),artist=track.optString("artist"),album=track.optString("album");
        String deviceTag=(deviceBt?"🎧 ":deviceType.equals("wired")?"🎧 ":"🔊 ")+deviceName;
        MediaMetadata.Builder mb=new MediaMetadata.Builder()
            .putString(MediaMetadata.METADATA_KEY_TITLE,title)
            .putString(MediaMetadata.METADATA_KEY_ARTIST,artist)
            .putString(MediaMetadata.METADATA_KEY_DISPLAY_TITLE,title)
            .putString(MediaMetadata.METADATA_KEY_DISPLAY_SUBTITLE,artist)
            .putString(MediaMetadata.METADATA_KEY_ALBUM,album.isEmpty()?deviceTag:album)
            .putLong(MediaMetadata.METADATA_KEY_DURATION,curDur>0?curDur:-1);
        if(coverArt!=null&&track.optString("id").equals(coverTrackId))mb.putBitmap(MediaMetadata.METADATA_KEY_ALBUM_ART,coverArt);
        session.setMetadata(mb.build());
        session.setPlaybackState(new PlaybackState.Builder()
            .setActions(PlaybackState.ACTION_PLAY_PAUSE|PlaybackState.ACTION_PLAY|PlaybackState.ACTION_PAUSE|PlaybackState.ACTION_SKIP_TO_NEXT|PlaybackState.ACTION_SKIP_TO_PREVIOUS|PlaybackState.ACTION_SEEK_TO|PlaybackState.ACTION_STOP)
            .setState(!ready&&wanted?PlaybackState.STATE_BUFFERING:playing?PlaybackState.STATE_PLAYING:PlaybackState.STATE_PAUSED,curPos,playing?(float)options.optDouble("speed",1):0).build());
        postNotificationOnly(playing,true);
        handler.removeCallbacks(clock);if(ready&&!webMode)handler.postDelayed(clock,120);
        handler.removeCallbacks(notifAnimTick);if(playing)handler.postDelayed(notifAnimTick,1000);
    }

    private static final String WEB_ENGINE_JS=
        "(function(){" +
        "  try{window.onbeforeunload=null;Object.defineProperty(window,'onbeforeunload',{configurable:true,get:function(){return null;},set:function(){}});}catch(e){}" +
        "  if(window.__sonoraInstalled)return; window.__sonoraInstalled=true;" +
        "  window.__sonoraMedia=function(){return document.querySelector('#movie_player video.html5-main-video,#movie_player video,#movie_player audio')||document.querySelector('video,audio');};" +
        "  window.__sonoraDesiredPaused=!window.__sonoraTrackId; window.__sonoraRate=1.0; window.__sonoraKeepPitch=true;" +
        "  window.__sonoraEqBands=[0,0,0,0,0,0,0,0,0,0]; window.__sonoraNorm=false; window.__sonoraWasInAd=false; window.__sonoraEndedSent=false;" +
        "  window.__sonoraEnsureEq=function(v){" +
        "    if(!v||v.__sonoraEqAttached)return;" +
        "    var anyEq=window.__sonoraNorm;" +
        "    for(var i=0;i<10;i++){if(Math.abs(window.__sonoraEqBands[i]||0)>0.05){anyEq=true;break;}}" +
        "    if(!anyEq)return;" +
        "    try{var AC=window.AudioContext||window.webkitAudioContext;if(!AC)return;" +
        "      var ctx=window.__sonoraAudioCtx||new AC(); window.__sonoraAudioCtx=ctx;" +
        "      var src=ctx.createMediaElementSource(v); v.__sonoraEqAttached=true;" +
        "      var freqs=[31.25,62.5,125,250,500,1000,2000,4000,8000,16000],nodes=[],prev=src;" +
        "      for(var k=0;k<freqs.length;k++){var f=ctx.createBiquadFilter();f.type='peaking';f.frequency.value=freqs[k];f.Q.value=1.0;f.gain.value=window.__sonoraEqBands[k]||0;prev.connect(f);prev=f;nodes.push(f);}" +
        "      var comp=ctx.createDynamicsCompressor();comp.threshold.value=window.__sonoraNorm?-18:0;comp.ratio.value=window.__sonoraNorm?4:1;" +
        "      prev.connect(comp);comp.connect(ctx.destination);window.__sonoraEqNodes=nodes;window.__sonoraComp=comp;" +
        "    }catch(e){}" +
        "  };" +
        "  if(document.addEventListener)document.addEventListener('play',function(e){" +
        "    if(window.__sonoraDesiredPaused&&e.target&&e.target.pause)e.target.pause();},true);" +
        "  window.__sonoraCmd=function(cmd,val,extra){" +
        "    var v=window.__sonoraMedia(); var mp=document.getElementById('movie_player');" +
        "    if(cmd==='play'){window.__sonoraDesiredPaused=false;if(window.__sonoraAudioCtx&&window.__sonoraAudioCtx.state==='suspended')try{window.__sonoraAudioCtx.resume();}catch(e){} if(v)try{v.play().catch(function(){});}catch(e){} else if(mp&&mp.playVideo)try{mp.playVideo();}catch(e){}}" +
        "    else if(cmd==='pause'){window.__sonoraDesiredPaused=true;if(v)try{v.pause();}catch(e){} if(mp&&mp.pauseVideo)try{mp.pauseVideo();}catch(e){}}" +
        "    else if(cmd==='seek'){if(v&&isFinite(val)){try{if(mp&&mp.seekTo)mp.seekTo(val,true);else v.currentTime=val;}catch(e){try{v.currentTime=val;}catch(ignore){}}}}" +
        "    else if(cmd==='speed'){window.__sonoraRate=val||1.0;window.__sonoraKeepPitch=(extra!==false);if(v){v.playbackRate=window.__sonoraRate;try{v.preservesPitch=window.__sonoraKeepPitch;}catch(e){}}}" +
        "    else if(cmd==='eq'){window.__sonoraEqBands=val||[0,0,0,0,0,0,0,0,0,0];window.__sonoraNorm=!!extra;if(v)window.__sonoraEnsureEq(v);if(window.__sonoraEqNodes)for(var j=0;j<10;j++)window.__sonoraEqNodes[j].gain.value=window.__sonoraEqBands[j]||0;if(window.__sonoraComp){window.__sonoraComp.threshold.value=window.__sonoraNorm?-18:0;window.__sonoraComp.ratio.value=window.__sonoraNorm?4:1;}}" +
        "  };" +
        "  var lastMedia=null,lastId='',refill=0,prior=0,priorAt=0,gapAt=0;" +
        "  setInterval(function(){" +
        "    var v=window.__sonoraMedia(); if(!v)return; var mp=document.getElementById('movie_player');" +
        "    var now=Date.now(),id=window.__sonoraTrackId, ahead=-1, nextRange=-1;" +
        "    if(!id){if(window.__sonoraDesiredPaused&&!v.paused)v.pause();return;}" +
        "    if(lastMedia!==v||lastId!==id){lastMedia=v;lastId=id;refill=gapAt=0;prior=v.currentTime;priorAt=now;v.preload='auto';}" +
        "    try{for(var bi=0;v.buffered&&bi<v.buffered.length;bi++){var b=v.buffered.start(bi),e=v.buffered.end(bi);" +
        "      if(b<=v.currentTime&&e>v.currentTime)ahead=Math.round(1000*(e-v.currentTime));" +
        "      if(b>v.currentTime){nextRange=b;break;}}}catch(ignore){}" +
        "    var dlg=document.querySelector('ytmusic-you-there-renderer yt-button-renderer button, tp-yt-paper-dialog #confirm-button button');" +
        "    if(dlg)try{dlg.click();}catch(e){}" +
        "    var ad=!!document.querySelector('.ad-showing, .ad-interrupting');" +
        "    if(!ad&&mp&&mp.getVideoData){try{var actual=mp.getVideoData().video_id;" +
        "      if(actual&&actual!==id){v.muted=true;if(!v.paused)v.pause();return;}}catch(ignore){}}" +
        "    if(window.__sonoraDesiredPaused&&!v.paused)v.pause();" +
        "    if(window.__sonoraDesiredPaused&&ad)return;" +
        "    if(ad){" +
        "      window.__sonoraWasInAd=true; v.muted=true;" +
        "      var skip=document.querySelector('.ytp-skip-ad-button,.ytp-ad-skip-button,.ytp-ad-skip-button-modern,.ytp-ad-skip-button-slot button,button[id*=\"skip-button\"]');" +
        "      if(skip&&skip.offsetWidth&&!skip.disabled)try{skip.click();}catch(e){}" +
        "      if(v.paused&&v.readyState>=2&&now-(window.__lastPlay||0)>1000){window.__lastPlay=now;try{v.play().catch(function(){});}catch(e){}}" +
        "    }else{" +
        "      var target=window.__sonoraResumeMs||0, restoring=target>0&&Math.abs(v.currentTime*1000-target)>1500;" +
        "      if(!restoring&&!v.seeking)window.__sonoraResumeMs=0;" +
        "      if(v.muted!==restoring)v.muted=restoring;if(v.volume!==1.0)v.volume=1.0;" +
        "      var stuck=now-priorAt;if(Math.abs(prior-v.currentTime)>.01){priorAt=now;prior=v.currentTime;stuck=0;}" +
        "      if(window.__sonoraDesiredPaused||v.ended||v.seeking||restoring||v.error)refill=0;" +
        "      else if(!refill&&v.currentTime>0&&!v.paused&&stuck>=440&&v.readyState<3){" +
        "        if(nextRange>v.currentTime&&nextRange-v.currentTime<.18&&now-gapAt>4000){gapAt=now;v.currentTime=nextRange+.005;}" +
        "        else if(v.networkState===2&&ahead<350&&stuck<900)refill=now;" +
        "      }" +
        "      if(refill&&(ahead>=Math.min(1800,(v.duration-v.currentTime)*1000-50)||now-refill>=1400||v.readyState>=3)){refill=0;window.__lastPlay=0;}" +
        "      if(Math.abs(v.playbackRate-window.__sonoraRate)>0.02){v.playbackRate=window.__sonoraRate;try{v.preservesPitch=window.__sonoraKeepPitch;}catch(e){}}" +
        "      if(window.__sonoraWasInAd){window.__sonoraWasInAd=false;if(!window.__sonoraDesiredPaused){try{v.play().catch(function(){});}catch(e){} if(mp&&mp.playVideo)try{mp.playVideo();}catch(e){}}}" +
        "      if(!refill&&!window.__sonoraDesiredPaused&&v.paused&&!v.seeking&&!v.ended&&v.readyState>=1&&Date.now()-(window.__lastPlay||0)>1000){window.__lastPlay=Date.now();try{v.play().catch(function(){});}catch(e){}}" +
        "      if(window.__sonoraDesiredPaused&&!v.paused)try{v.pause();}catch(e){}" +
        "    }" +
        "    if(!ad&&v.addEventListener&&!v.__hoodEnd){v.__hoodEnd=true;v.addEventListener('ended',function(){" +
        "      if(v!==window.__sonoraMedia()||window.__sonoraDesiredPaused||document.querySelector('.ad-showing, .ad-interrupting'))return;" +
        "      var d=v.duration;if(d>5&&isFinite(d)&&v.currentTime>=d-1&&window.SonoraWebEngine&&window.__sonoraTrackId)" +
        "        SonoraWebEngine.report(window.__sonoraPage,window.__sonoraTrackId,Math.round(v.currentTime*1000),Math.round(d*1000),true,true,false,false,v.readyState,0,0);" +
        "    });}" +
        "    var ended=(!ad&&v.ended&&v.duration>5);" +
        "    if(!window.__sonoraDiagAt||Date.now()-window.__sonoraDiagAt>=5000){window.__sonoraDiagAt=Date.now();var be=v.buffered&&v.buffered.length?v.buffered.end(v.buffered.length-1):0;console.log('SONORA_DIAG pos='+v.currentTime+' dur='+v.duration+' paused='+v.paused+' ended='+v.ended+' err='+(v.error?v.error.code:0)+' ready='+v.readyState+' network='+v.networkState+' buffered='+be+' hidden='+document.hidden+' wanted='+!window.__sonoraDesiredPaused+' ad='+ad);}" +
        "    if(!ad&&window.__sonoraWasReady&&(!v.duration||v.error)){if(!window.__sonoraErrLogged){window.__sonoraErrLogged=true;var msg=(document.querySelector('#reason,.ytp-error-content-wrap-reason,ytmusic-you-there-renderer')||{}).innerText||'';if(msg&&!v.duration&&window.SonoraWebEngine)SonoraWebEngine.playerError(window.__sonoraPage,id);console.log('SONORA_DIAG err='+(v.error?v.error.code:0)+' st='+(mp&&mp.getPlayerState?mp.getPlayerState():-9)+' rs='+v.readyState+' ns='+v.networkState+' msg='+msg.slice(0,80));}}" +
        "    if(!ad&&v.duration>0&&!v.error){window.__sonoraWasReady=true;window.__sonoraErrLogged=false;}" +
        "    if(window.SonoraWebEngine&&window.__sonoraTrackId)SonoraWebEngine.report(window.__sonoraPage,window.__sonoraTrackId,isNaN(v.currentTime)?0:Math.round(v.currentTime*1000),isNaN(v.duration)?0:Math.round(v.duration*1000),!!v.paused,!!ended,!!ad,!!v.seeking,v.readyState,ahead,v.error?v.error.code:0);" +
        "  },130);" +
        "})();";

    void attachToHost(android.view.ViewGroup host){
        if(host==null)return;
        ensureWebEngine();
        if(webEngine.getParent() instanceof android.view.ViewGroup){
            if(webEngine.getParent()==host)return;
            ((android.view.ViewGroup)webEngine.getParent()).removeView(webEngine);
        }
        host.addView(webEngine,0,new android.view.ViewGroup.LayoutParams(320,180));
        webEngine.onResume();
    }

    void detachFromHost(android.view.ViewGroup host){
        if(webEngine!=null&&webEngine.getParent()==host&&host!=null){
            host.removeView(webEngine);
        }
    }

    private void ensureWebEngine(){
        if(webEngine!=null)return;
        WebView w=new WebView(getApplicationContext());
        w.setAlpha(0.01f);
        w.setFocusable(false);
        w.setClickable(false);
        WebSettings s=w.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setBlockNetworkImage(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        // Use the installed Chromium version for the desktop audio player.
        java.util.regex.Matcher version=java.util.regex.Pattern.compile("Chrome/[0-9.]+").matcher(s.getUserAgentString());
        if(version.find())s.setUserAgentString("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) "+version.group()+" Safari/537.36");
        android.webkit.CookieManager.getInstance().setAcceptCookie(true);
        android.webkit.CookieManager.getInstance().setCookie("https://.youtube.com","SOCS=CAI; path=/; domain=.youtube.com; Secure");
        android.webkit.CookieManager.getInstance().setCookie("https://music.youtube.com","SOCS=CAI; path=/; domain=.youtube.com; Secure");
        w.addJavascriptInterface(new WebAudioBridge(),"SonoraWebEngine");
        w.setWebChromeClient(new WebChromeClient(){
            @Override public boolean onConsoleMessage(ConsoleMessage m){
                if(m.message()!=null&&m.message().startsWith("SONORA_DIAG "))
                    android.util.Log.d("SonoraWeb","JS: "+m.message());
                return true;
            }
            @Override public void onPermissionRequest(PermissionRequest r){r.deny();}
        });
        w.setWebViewClient(new WebViewClient(){
            @Override public WebResourceResponse shouldInterceptRequest(WebView view,WebResourceRequest req){
                try{
                    android.net.Uri u=req.getUrl();
                    String h=u.getHost();
                    if(h!=null&&h.endsWith(".googlevideo.com")&&"/videoplayback".equals(u.getPath())){
                        String pot=u.getQueryParameter("pot");
                        if(pot!=null&&!pot.isEmpty())capturedPoToken=pot;
                        String mime=u.getQueryParameter("mime");
                        if("GET".equalsIgnoreCase(req.getMethod())&&u.getQueryParameter("ump")==null&&mime!=null&&mime.startsWith("audio/")&&!webTrackId.isEmpty()){
                            String clean=stripRangeQueryParams(u);
                            Map<String,String> hdrs=new LinkedHashMap<>(req.getRequestHeaders());
                            hdrs.remove("Range");hdrs.remove("range");
                            capturedWebAudio.put(webTrackId,new YouTubeStreamResolver.Resolved(clean,hdrs,130,mime,"Web Audio",0,YouTubeStreamResolver.parseClen(clean,-1L),"YouTube Web"));
                        }
                    }
                }catch(Exception ignored){}
                return null;
            }
            @Override public boolean shouldOverrideUrlLoading(WebView view,WebResourceRequest req){return false;}
            @Override public void onReceivedError(WebView view,WebResourceRequest req,WebResourceError error){
                if(req.isForMainFrame()&&matchesTrack(req.getUrl().toString()))
                    recovery.error("network "+error.getErrorCode());
            }
            @Override public void onReceivedHttpError(WebView view,WebResourceRequest req,WebResourceResponse res){
                String host=req.getUrl().getHost();
                if(req.isForMainFrame()&&matchesTrack(req.getUrl().toString()))
                    recovery.error("HTTP "+res.getStatusCode());
                else if(host!=null&&host.endsWith(".googlevideo.com"))
                    android.util.Log.w("SonoraWeb","SONORA_DIAG media HTTP "+res.getStatusCode()+" at="+webPosMs);
            }
            @Override public void onPageStarted(WebView view,String url,Bitmap fav){
                if(matchesTrack(url)&&!ready&&startedPage!=pageSerial){
                    startedPage=pageSerial;
                    recovery.resetTimer(SystemClock.elapsedRealtime());
                }
                android.util.Log.i("SonoraWeb","Started "+url);
            }
            @Override public void onPageCommitVisible(WebView view,String url){
                if(matchesTrack(url))injectWebBridge();
            }
            @Override public void onPageFinished(WebView view,String url){
                android.util.Log.i("SonoraWeb","Finished "+url);
                if(matchesTrack(url))injectWebBridge();
            }
        });
        w.onResume();
        webEngine=w;
        if(ui!=null&&ui.hostFrame!=null)attachToHost(ui.hostFrame);
    }

    static final Map<String,YouTubeStreamResolver.Resolved> capturedWebAudio=new ConcurrentHashMap<>();
    private static volatile String capturedPoToken="";

    static String getCapturedPoToken(){return capturedPoToken;}

    static YouTubeStreamResolver.Resolved getCapturedAudio(String videoId){
        return videoId==null?null:capturedWebAudio.get(videoId);
    }

    private static String stripRangeQueryParams(android.net.Uri u){
        android.net.Uri.Builder b=u.buildUpon().clearQuery();
        for(String k:u.getQueryParameterNames()){
            if("range".equals(k)||"rn".equals(k)||"rbuf".equals(k))continue;
            b.appendQueryParameter(k,u.getQueryParameter(k));
        }
        return b.build().toString();
    }

    static YouTubeStreamResolver.Resolved extractWebAudioForDownload(Context ctx,String videoId){
        YouTubeStreamResolver.Resolved already=getCapturedAudio(videoId);
        if(already!=null&&YouTubeStreamResolver.probeUrl(already.url,already.headers,already.contentLength))return already;
        CompletableFuture<YouTubeStreamResolver.Resolved> fut=new CompletableFuture<>();
        Handler mainH=new Handler(Looper.getMainLooper());
        final WebView[] holder={null};
        final String[] pagePot={""};
        mainH.post(()->{
            try{
                WebView w=new WebView(ctx.getApplicationContext());
                holder[0]=w;
                WebSettings s=w.getSettings();
                s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);s.setBlockNetworkImage(true);
                s.setMediaPlaybackRequiresUserGesture(false);
                android.webkit.CookieManager.getInstance().setAcceptCookie(true);
                w.setWebViewClient(new WebViewClient(){
                    @Override public WebResourceResponse shouldInterceptRequest(WebView view,WebResourceRequest req){
                        try{
                            android.net.Uri u=req.getUrl();
                            String h=u.getHost();
                            if(h!=null&&h.endsWith(".googlevideo.com")&&"/videoplayback".equals(u.getPath())){
                                String p=u.getQueryParameter("pot");
                                if(p!=null&&!p.isEmpty()){pagePot[0]=p;capturedPoToken=p;}
                                String mime=u.getQueryParameter("mime");
                                if("GET".equalsIgnoreCase(req.getMethod())&&u.getQueryParameter("ump")==null&&mime!=null&&mime.startsWith("audio/")&&!fut.isDone()){
                                    String clean=stripRangeQueryParams(u);
                                    Map<String,String> hdrs=new LinkedHashMap<>(req.getRequestHeaders());
                                    hdrs.remove("Range");hdrs.remove("range");
                                    YouTubeStreamResolver.Resolved r=new YouTubeStreamResolver.Resolved(clean,hdrs,130,mime,"Web Audio",0,YouTubeStreamResolver.parseClen(clean,-1L),"YouTube Web");
                                    capturedWebAudio.put(videoId,r);
                                    fut.complete(r);
                                }
                            }
                        }catch(Exception ignored){}
                        return null;
                    }
                    @Override public void onPageFinished(WebView view,String url){
                        view.evaluateJavascript("setInterval(function(){var v=document.querySelector('video,audio');if(v){v.muted=true;v.volume=0;if(v.paused)v.play().catch(function(){});}},350);",null);
                        view.evaluateJavascript("(function(){try{var pr=(window.ytInitialPlayerResponse)||(document.getElementById('movie_player')&&document.getElementById('movie_player').getPlayerResponse&&document.getElementById('movie_player').getPlayerResponse());if(pr&&pr.streamingData&&pr.streamingData.adaptiveFormats){for(var i=0;i<pr.streamingData.adaptiveFormats.length;i++){var f=pr.streamingData.adaptiveFormats[i];if(f&&f.mimeType&&f.mimeType.indexOf('audio/')===0&&(f.url||f.signatureCipher||f.cipher))return JSON.stringify({url:f.url||'',sc:f.signatureCipher||f.cipher||'',mime:f.mimeType});}}}catch(e){}return '';})()",res->{
                            if(res!=null&&res.length()>4&&!fut.isDone()){
                                try{
                                    String raw=new org.json.JSONTokener(res).nextValue().toString();
                                    if(raw.startsWith("{")){
                                        JSONObject o=new JSONObject(raw);
                                        String u=o.optString("url"),sc=o.optString("sc"),m=o.optString("mime","audio/mp4");
                                        if(u.isEmpty()&&!sc.isEmpty()){
                                            String sVal="",sp="sig",baseU="";
                                            for(String kv:sc.split("&")){
                                                int eq=kv.indexOf('=');if(eq<=0)continue;
                                                String k=java.net.URLDecoder.decode(kv.substring(0,eq),"UTF-8");
                                                String v=java.net.URLDecoder.decode(kv.substring(eq+1),"UTF-8");
                                                if("url".equals(k))baseU=v;else if("s".equals(k))sVal=v;else if("sp".equals(k))sp=v;
                                            }
                                            if(!baseU.isEmpty()){
                                                List<String> dec=YouTubeCipherSolver.decipher(Collections.singletonList(new YouTubeCipherSolver.CipherItem(baseU,sVal,sp)));
                                                u=dec.get(0);
                                            }
                                        }else if(!u.isEmpty()&&u.contains("n=")){
                                            u=YouTubeCipherSolver.decipher(Collections.singletonList(new YouTubeCipherSolver.CipherItem(u,"","sig"))).get(0);
                                        }
                                        String pot=pagePot[0].isEmpty()?capturedPoToken:pagePot[0];
                                        if(!u.isEmpty()&&!pot.isEmpty()&&!u.contains("&pot=")){
                                            u+=(u.contains("?")?"&":"?")+"pot="+java.net.URLEncoder.encode(pot,"UTF-8");
                                        }
                                        if(!u.isEmpty()){
                                            Map<String,String> h=PlayerClient.forStreamUrl(u).mediaHeaders();
                                            if(YouTubeStreamResolver.probeUrl(u,h,-1L)){
                                                YouTubeStreamResolver.Resolved r=new YouTubeStreamResolver.Resolved(u,h,130,m,"Web Audio",0,YouTubeStreamResolver.parseClen(u,-1L),"YouTube Web");
                                                capturedWebAudio.put(videoId,r);fut.complete(r);
                                            }
                                        }
                                    }
                                }catch(Exception ignored){}
                            }
                        });
                    }
                });
                w.loadUrl("https://m.youtube.com/watch?v="+android.net.Uri.encode(videoId));
            }catch(Exception e){fut.complete(null);}
        });
        try{return fut.get(12,TimeUnit.SECONDS);}catch(Exception ignored){return null;}
        finally{
            mainH.post(()->{
                if(holder[0]!=null)try{holder[0].stopLoading();holder[0].loadUrl("about:blank");holder[0].destroy();}catch(Exception ignored){}
            });
        }
    }

    private boolean matchesTrack(String url){
        if(!webMode||url==null||!url.startsWith(recovery.origin()+"/watch?"))return false;
        return webTrackId.equals(android.net.Uri.parse(url).getQueryParameter("v"));
    }

    private boolean warmedPage;
    void warmIfIdle(){
        // Initialize Chromium and warm music.youtube.com origin once so first stream starts faster.
        if(!closing&&track==null&&!webMode){
            ensureWebEngine();
            if(!warmedPage&&webEngine!=null){
                warmedPage=true;
                webEngine.loadUrl("https://music.youtube.com/");
            }
        }
    }

    private void injectWebBridge(){
        if(webEngine==null||webTrackId.isEmpty())return;
        // Multiple completion callbacks for the same page must not extend the timeout.
        if(!ready&&committedPage!=pageSerial){
            committedPage=pageSerial;
            recovery.resetTimer(SystemClock.elapsedRealtime());
        }
        String escaped=JSONObject.quote(webTrackId);
        webEngine.evaluateJavascript("if(location.origin==="+JSONObject.quote(recovery.origin())+
            "&&new URL(location.href).searchParams.get('v')==="+escaped+"){window.__sonoraPage="+pageSerial+
            ";window.__sonoraResumeMs="+Math.max(0,pendingSeek)+";window.__sonoraTrackId="+escaped+";"+WEB_ENGINE_JS+
            "window.__sonoraDesiredPaused="+(!wanted)+";}",null);
        runWebEffects();
    }

    private void runWebJs(String js){if(webEngine!=null)webEngine.evaluateJavascript(js,null);}

    private void seekWeb(int target){
        android.util.Log.i("SonoraWeb","SONORA_DIAG seek from="+webPosMs+" target="+target);
        pendingSeek=Math.max(0,webDurMs>0?Math.min(target,webDurMs):target);
        webEndedHandled=false;
        recovery.resetTimer(SystemClock.elapsedRealtime());
        issueSeek();
    }

    private void issueSeek(){
        seekIssuedAt=SystemClock.elapsedRealtime();seekRetried=false;
        runWebJs("window.__sonoraResumeMs="+pendingSeek+";if(window.__sonoraCmd)window.__sonoraCmd('seek',"+(pendingSeek/1000.0)+");");
    }

    private void runWebEffects(){
        if(webEngine==null)return;
        float speed=(float)options.optDouble("speed",1);
        boolean pitch=options.optBoolean("pitch",true);
        runWebJs("if(window.__sonoraCmd)window.__sonoraCmd('speed',"+speed+","+(pitch?"true":"false")+");");
        JSONArray bands=options.optJSONArray("bands");
        if(bands!=null){
            StringBuilder sb=new StringBuilder("[");
            for(int i=0;i<10;i++){if(i>0)sb.append(',');sb.append(bands.optDouble(i,0));}
            sb.append(']');
            runWebJs("if(window.__sonoraCmd)window.__sonoraCmd('eq',"+sb+","+(options.optBoolean("normalize")?"true":"false")+");");
        }
    }

    private final class WebAudioBridge {
        @JavascriptInterface public void playerError(int serial,String tid){
            handler.post(()->{
                if(serial==pageSerial&&webMode&&wanted&&ready&&!closing&&webTrackId.equals(tid))
                    recovery.error("player error");
            });
        }
        @JavascriptInterface public void diagnostic(String tid,String detail){
            android.util.Log.w("SonoraWeb","SONORA_DIAG tid="+tid+" "+detail);
        }
        @JavascriptInterface public void report(int serial,String tid,int posMs,int durMs,boolean paused,boolean ended,boolean ad,boolean seeking,int mediaReady,int aheadMs,int mediaError){
            handler.post(()->{
                if(serial!=pageSerial||closing||!webMode||track==null||!webTrackId.equals(tid))return;
                if(!wanted&&pendingSeek<0&&ready)return;
                if(!ad&&ended&&webDurMs>0&&posMs+3000<webDurMs&&pendingSeek<0){
                    recovery.error("early end");return;
                }
                if(!ad&&mediaError!=0){recovery.error("media "+mediaError);return;}
                if(ad){
                    if(posMs!=lastAdPos)recovery.resetTimer(SystemClock.elapsedRealtime());
                    lastAdPos=posMs;
                    return;
                }
                lastAdPos=-1;
                bufferAhead=aheadMs;
                if(aheadMs>0&&!seeking&&pendingSeek<0)
                    recovery.buffering(SystemClock.elapsedRealtime(),posMs+aheadMs);
                publishInfo();
                // Handle missing reports and valid-duration stalls with the same watchdog.
                if(durMs<=0)return;
                if(pendingSeek>durMs+1500L&&webDurMs>durMs+1500L){
                    recovery.error("incomplete duration");return;
                }
                if(pendingSeek>durMs)pendingSeek=durMs;
                if(pendingSeek<0&&ready&&!ended&&posMs+2500<webPosMs){
                    if(++resets>1){recovery.error("source reset");return;}
                    pendingSeek=webPosMs;seekIssuedAt=0;
                    android.util.Log.w("SonoraWeb","SONORA_DIAG backward reset pos="+posMs+" checkpoint="+webPosMs);
                }
                // Wait for actual media time to acknowledge a seek before updating lyrics.
                if(durMs>0&&pendingSeek>=0){
                    if(Math.abs((long)posMs-pendingSeek)<=(seekIssuedAt==0?300:1500)){
                        if(seeking&&!ended)return;
                        pendingSeek=-1;seekIssuedAt=0;
                    }else{
                        if(seekIssuedAt==0)issueSeek();
                        else if(!seeking&&!seekRetried&&SystemClock.elapsedRealtime()-seekIssuedAt>=1800){
                            seekRetried=true;
                            runWebJs("var v=window.__sonoraMedia&&window.__sonoraMedia();if(v&&!v.seeking)v.currentTime="+(pendingSeek/1000.0)+";");
                        }
                        return;
                    }
                }
                if(seeking&&!ended)return;
                if(posMs>webPosMs+10&&!paused&&mediaReady>=2){
                    recovery.advanced(SystemClock.elapsedRealtime());
                    resets=0;
                }else if(!ready)recovery.resetTimer(SystemClock.elapsedRealtime());
                boolean nowPlaying=wanted&&!paused&&!ended&&(mediaReady>=3||mediaReady==2&&posMs>webPosMs);
                boolean wasReady=ready;
                int safeDur=durMs>0?durMs:webDurMs;
                boolean stateChanged=(!ready&&durMs>0)||nowPlaying!=webPlaying||(durMs>0&&Math.abs(durMs-webDurMs)>2000);
                webPosMs=Math.max(0,posMs);
                if(durMs>0)webDurMs=durMs;
                if(durMs>0||posMs>0)ready=true;
                if(!wasReady&&ready&&loadStarted>0)android.util.Log.i("SonoraWeb","SONORA_DIAG metadataMs="+(SystemClock.elapsedRealtime()-loadStarted)+" tid="+tid+" pos="+posMs+" dur="+safeDur+" paused="+paused);
                if(nowPlaying&&posMs>0&&loadStarted>0){
                    firstProgressMs=SystemClock.elapsedRealtime()-loadStarted;
                    infoDue=true;publishInfo();
                    android.util.Log.i("SonoraWeb","SONORA_DIAG firstProgressMs="+(SystemClock.elapsedRealtime()-loadStarted));
                    loadStarted=0;
                }
                if(nowPlaying!=webPlaying)android.util.Log.i("SonoraWeb","PlayState tid="+tid+" playing="+nowPlaying+" pos="+posMs);
                if(nowPlaying){
                    if(start>=0&&end>start&&webPosMs>=end){seekWeb(start);return;}
                    for(int i=0;i<skip.length();i++){
                        JSONArray range=skip.optJSONArray(i);
                        if(range!=null&&webPosMs>=range.optInt(0)&&webPosMs<range.optInt(1)-100)
                            {seekWeb(range.optInt(1));return;}
                    }
                }
                webPlaying=nowPlaying;
                emit("time",tid,webPosMs,webDurMs,webPlaying);
                if(stateChanged){lastSessionPosMs=webPosMs;update();}
                else if(Math.abs(webPosMs-lastSessionPosMs)>=2000){
                    lastSessionPosMs=webPosMs;
                    update();
                }
                if(ended&&!webEndedHandled){
                    webEndedHandled=true;
                    completeTrack();
                }else if(!ended){
                    webEndedHandled=false;
                }
            });
        }
    }

    @Override public int onStartCommand(Intent intent,int flags,int id){
        if(intent==null){stopPlayback();return START_NOT_STICKY;}
        if(intent.getAction()!=null){
            String a=intent.getAction();
            if(a.equals("warm")){warmIfIdle();return START_NOT_STICKY;}
            if(a.equals("dismiss")||a.equals("stop")){stopPlayback();return START_NOT_STICKY;}
            if(closing||track==null){stopSelf();return START_NOT_STICKY;}
            if(a.equals("toggle"))command(a,"");
            else if(a.equals("next"))handleSkip(1);
            else if(a.equals("previous"))handleSkip(-1);
            else emit(a);
            return START_NOT_STICKY;
        }
        playTrack(intent.getStringExtra("track"));
        return START_NOT_STICKY;
    }

    void playTrack(String trackJson){
        if(trackJson==null)return;
        closing=false;
        boolean warm=webMode&&ready&&webEngine!=null&&!recovery.standard();
        if(warm)runWebJs("if(window.__sonoraCmd)window.__sonoraCmd('pause');window.__sonoraTrackId='';");
        release(warm);
        firstProgressMs=lastInfoAt=0;bufferAhead=-1;reconnectCount=0;interruption="";infoDue=true;
        resets=0;lastSessionPosMs=-1;seekIssuedAt=0;lastNativeUiMs=-2000;
        try{
            track=new JSONObject(trackJson);
            JSONObject queued=track.optJSONObject("queuedNext");
            nextTrack=queued==null?null:queued.optJSONObject("track");
            nextIndex=queued==null?-1:queued.optInt("index",-1);
            options=track.getJSONObject("options");wanted=true;resume=false;
            calls.exit();
            if(inCall()){calls.enter(true);wanted=false;}
            handler.removeCallbacks(monitorCall);handler.postDelayed(monitorCall,400);
            pendingSeek=track.optInt("resumeAt",-1);if(pendingSeek==0)pendingSeek=-1;
            String key=track.getString("id"),url=track.optString("url"),ua=track.optString("ua");
            fetchCoverAsync(key,track.optString("cover"));
            if(key.matches("studio-[012]")||MainActivity.audio(this,key).isFile()||key.startsWith("ms-")||url.startsWith("content://")||MainActivity.remote(url)){
                if(warm){webEngine.loadUrl("about:blank");}
                webMode=false;webTrackId="";
                activeCodecBadge=MainActivity.audio(this,key).isFile()?"Offline":key.startsWith("ms-")?"Local Audio":key.matches("studio-[012]")?"Studio WAV":"Direct Audio";
                update();
                MediaPlayer p=player=new MediaPlayer();
                configurePlayer(p);
                p.setOnErrorListener((m,w,e)->{if(m==player)nativeError(w,e);return true;});
                p.setOnPreparedListener(m->{
                    if(m!=player)return;
                    ready=true;
                    if(pendingSeek>0){p.seekTo(pendingSeek);pendingSeek=-1;}
                    emit("loadingAudio",key,100);
                    emitStreamInfo(key,activeCodecBadge,"Native");
                    if(wanted)command("start","");else update();
                    prepareNext();
                    scheduleSilenceAnalysis();
                });
                if(MainActivity.remote(url)){
                    final int tkt=++playTicket;
                    ioPool.execute(()->{
                        try{
                            Map<String,String> h=new LinkedHashMap<>();
                            if(!ua.isEmpty())h.put("User-Agent",ua);
                            String pUrl=proxy.register(url,h,"audio/mp4",-1L);
                            handler.post(()->{
                                if(closing||tkt!=playTicket||player!=p)return;
                                try{p.setDataSource(pUrl);p.prepareAsync();}catch(Exception ex){nativeError(-1,0);}
                            });
                        }catch(Exception ex){handler.post(()->{if(tkt==playTicket)nativeError(-1,0);});}
                    });
                }else{
                    setNativeSource(p,key,url,ua);
                    p.prepareAsync();
                }
                return;
            }

            webMode=false;webTrackId="";activeCodecBadge="Connecting...";
            update();
            final int tkt=++playTicket;
            final JSONObject curTrack=track;
            if(resolveFuture!=null)resolveFuture.cancel(true);
            // Never wait for the whole client cascade on a slow connection.
            if(key.matches("[A-Za-z0-9_-]{11}")&&(options.optString("moduleUrl","").trim().isEmpty()||!allowsLosslessNow())){
                handler.postDelayed(()->{
                    if(closing||tkt!=playTicket||track!=curTrack||ready||webMode)return;
                    ++playTicket;
                    if(resolveFuture!=null)resolveFuture.cancel(true);
                    if(player!=null){player.release();player=null;}
                    fallbackToWebEngine(key,warm);
                },1900);
            }
            resolveFuture=ioPool.submit(()->{
                try{
                    long t0=SystemClock.elapsedRealtime();
                    String resolvedUri=resolveStreamProxyUrl(curTrack,true);
                    long took=SystemClock.elapsedRealtime()-t0;
                    handler.post(()->{
                        if(closing||tkt!=playTicket||track!=curTrack)return;
                        try{
                            if(warm)webEngine.loadUrl("about:blank");
                            MediaPlayer p=player=new MediaPlayer();
                            configurePlayer(p);
                            p.setOnErrorListener((m,w,e)->{if(m==player)nativeError(w,e);return true;});
                            p.setOnPreparedListener(m->{
                                if(m!=player)return;
                                ready=true;
                                if(pendingSeek>0){p.seekTo(pendingSeek);pendingSeek=-1;}
                                emit("loadingAudio",key,100);
                                emitStreamInfo(key,activeCodecBadge,"BitChord Native ("+took+"ms)");
                                if(wanted)command("start","");else update();
                                prepareNext();
                                scheduleSilenceAnalysis();
                            });
                            p.setDataSource(resolvedUri);
                            p.prepareAsync();
                        }catch(Exception ex){if(player!=null){player.release();player=null;}fallbackToWebEngine(key,false);}
                    });
                }catch(Exception ex){
                    handler.post(()->{
                        if(closing||tkt!=playTicket||track!=curTrack)return;
                        if(key.startsWith("mod::")||key.startsWith("sp-"))fail(ex.getMessage()==null?"Stream unavailable":ex.getMessage());
                        else fallbackToWebEngine(key,warm);
                    });
                }
            });
        }catch(Exception e){if(track==null)fail();else nativeError(-1,0);}
    }

    private void nativeError(int what,int extra){
        if(track!=null&&track.optBoolean("youtubeFallback")&&!track.optString("url").isEmpty()){
            try{
                JSONObject fallback=new JSONObject(track.toString());
                int checkpoint=pendingSeek>=0?pendingSeek:Math.max(0,lastNativeUiMs);
                fallback.put("url","");fallback.put("resumeAt",checkpoint);
                android.util.Log.w("SonoraWeb","SONORA_DIAG native source failed at="+checkpoint+" media "+what+"/"+extra);
                playTrack(fallback.toString());
                return;
            }catch(JSONException ignored){}
        }
        fail("media "+what+"/"+extra);
    }

    private int failedAt;
    private void fail(){fail("playback error");}
    private void fail(String reason){
        int lastPos=webMode?webPosMs:Math.max(0,Math.max(lastNativeUiMs,pendingSeek));
        if(pendingSeek>=0)lastPos=pendingSeek;
        failedAt=lastPos;calls.cancel();
        emit("failed",track==null?"":track.optString("id"),lastPos,reason);
        release();wanted=false;pendingSeek=lastPos;update();
    }

    private void effects(){
        if(player==null)return;
        float speed=(float)options.optDouble("speed",1);
        try{
            if(player.isPlaying())player.setPlaybackParams(new PlaybackParams().setSpeed(speed).setPitch(options.optBoolean("pitch",true)?1:speed));
        }catch(Exception e){emit("error","Speed unavailable on this device");}
        try{
            JSONArray bands=options.optJSONArray("bands");
            if(bands!=null){
                if(eq==null)eq=new Equalizer(0,player.getAudioSessionId());
                short[] range=eq.getBandLevelRange();
                for(short i=0;i<eq.getNumberOfBands();i++){
                    double center=eq.getCenterFreq(i)/1000.0;
                    double band=Math.max(0,Math.min(9,Math.log(center/31.25)/Math.log(2)));
                    int low=(int)band, high=Math.min(low+1,9);
                    double gain=bands.optDouble(low,0)*(1-band+low)+bands.optDouble(high,0)*(band-low);
                    eq.setBandLevel(i,(short)Math.max(range[0],Math.min(range[1],Math.round(100*gain))));
                }
                eq.setEnabled(true);
            }
        }catch(Exception e){emit("error","Equalizer unavailable on this device");}
        if(Build.VERSION.SDK_INT>=28)try{
            if(options.optBoolean("normalize")&&dynamics==null)dynamics=new DynamicsProcessing(player.getAudioSessionId());
            if(dynamics!=null)dynamics.setEnabled(options.optBoolean("normalize"));
        }catch(Exception e){emit("error","Dynamics processing unavailable");}
    }

    void command(String cmd,String data){
        try{
            if(cmd.equals("stop")){stopPlayback();return;}
            if(closing)return;
            if(cmd.equals("queueState")){
                JSONObject qo=new JSONObject(data);
                serviceQueue=qo.optJSONArray("queue")!=null?qo.optJSONArray("queue"):new JSONArray();
                serviceRepeat=qo.optInt("repeat",0);
                serviceIndex=qo.optInt("index",-1);
                int requested=qo.optInt("next",-1);
                JSONObject candidate=serviceQueue.optJSONObject(requested);
                if(nextIndex!=requested||!Objects.equals(nextTrack==null?null:nextTrack.optString("id"),candidate==null?null:candidate.optString("id"))){
                    clearNext();nextIndex=requested;nextTrack=candidate;prepareNext();
                }
                return;
            }
            if(cmd.equals("prefetch")){
                if(sleepAfterTrack||closing)return;
                JSONObject p=new JSONObject(data);
                String pid=p.optString("id");
                if(pid.isEmpty()||(track!=null&&pid.equals(track.optString("id"))))return;
                // Warm the resolver cache only: registering proxy targets here would
                // evict the playing track's entry (the proxy caps at 24 targets).
                final String vid=pid;
                if(!vid.matches("[A-Za-z0-9_-]{11}"))return;
                ioPool.execute(()->{
                    try{
                        YouTubeStreamResolver.resolve(vid,qualityCeilingKbps(),false,
                            options.optString("region","IN"),options.optString("language","en"));
                    }catch(Exception ignored){}
                });
                return;
            }
            if(cmd.equals("sleep")){
                handler.removeCallbacks(timer);
                sleepAtElapsed=-1L;
                sleepAfterTrack=data.equals("track");
                if(sleepAfterTrack)clearNext();
                else{
                    long ms=Math.max(0,Math.min(720*60000L,Long.parseLong(data)));
                    if(ms>0){
                        sleepAtElapsed=SystemClock.elapsedRealtime()+ms;
                        handler.postDelayed(timer,ms);
                    }
                    refreshFade();
                    prepareNext();
                }
                return;
            }
            if(cmd.equals("skip")){skip=new JSONArray(data);return;}
            if(cmd.equals("options")){
                int previousFade=fadeLength();
                boolean previousSilence=options.optBoolean("skipSilence");
                options=new JSONObject(data);
                if(webMode)runWebEffects();
                else if(ready){
                    effects();
                    if(previousFade!=fadeLength()){clearNext();prepareNext();}
                    if(previousSilence!=options.optBoolean("skipSilence"))scheduleSilenceAnalysis();
                }
            }
            if(cmd.equals("toggle"))cmd=(wanted||calls.active||resume)?"pause":"start";
            if(cmd.equals("pause")&&!internalPause)calls.cancel();
            if(cmd.equals("start")){
                if(calls.active||inCall()){checkCall();return;}
                handler.removeCallbacks(monitorCall);handler.postDelayed(monitorCall,400);
            }
            if(cmd.equals("pause")||cmd.equals("start")){recovery.resetTimer(SystemClock.elapsedRealtime());wanted=cmd.equals("start");resume=false;}
            if(webMode){
                if(cmd.equals("start")){
                    if(deferredForCall){deferredForCall=false;reloadWeb();return;}
                    runWebJs("if(window.__sonoraCmd)window.__sonoraCmd('play');");webPlaying=true;runWebEffects();
                }else if(cmd.equals("pause")){
                    runWebJs("window.__sonoraDesiredPaused=true;if(window.__sonoraCmd)window.__sonoraCmd('pause');");webPlaying=false;
                    if(ready)emit("time",webTrackId,webPosMs,webDurMs,false);
                }else if(cmd.equals("seek")){
                    seekWeb(Integer.parseInt(data));
                }else if(cmd.equals("loop")){
                    JSONArray a=new JSONArray(data);start=a.optInt(0,-1);end=a.optInt(1,-1);
                }
                update();
                return;
            }
            if(!ready||player==null){
                if(cmd.equals("start")&&track!=null&&player==null){
                    track.put("resumeAt",failedAt);
                    playTrack(track.toString());
                }
                return;
            }
            switch(cmd){
                case "start":
                    if(sound.requestAudioFocus(focus,AudioManager.STREAM_MUSIC,AudioManager.AUDIOFOCUS_GAIN)==AudioManager.AUDIOFOCUS_REQUEST_GRANTED){player.start();effects();refreshFade();}
                    else {wanted=false;emit("error","Audio focus unavailable");}
                    break;
                case "pause":
                    if(player.isPlaying())player.pause();
                    if(fadeStart>=0){clearNext();prepareNext();}
                    break;
                case "seek":
                    if(fadeStart>=0){clearNext();prepareNext();}
                    player.seekTo(Integer.parseInt(data));
                    break;
                case "loop":JSONArray a=new JSONArray(data);start=a.optInt(0,-1);end=a.optInt(1,-1);clearNext();prepareNext();break;
            }
            update();
        }catch(Exception e){emit("error","Could not apply playback control");}
    }

    private int generation;
    private void switchWebTrack(String key){
        int ticket=generation;
        update();
        // Bind the clock only after the player confirms the requested recording.
        String js="(function(){window.__sonoraPage="+pageSerial+";var p=document.getElementById('movie_player'),id="+JSONObject.quote(key)+";"+
            "if(!p||!p.loadVideoById||!p.getVideoData||!p.getPresentingPlayerType||!window.__sonoraInstalled)return false;"+
            "var serial=window.__sonoraPage;window.__sonoraTrackId='';window.__sonoraDesiredPaused="+(!wanted)+";window.__sonoraResumeMs="+Math.max(0,pendingSeek)+";"+
            "try{var old=window.__sonoraMedia();if(old)old.muted=true;p.loadVideoById(id);var n=0,t=setInterval(function(){var v=window.__sonoraMedia();var vd=p.getVideoData?p.getVideoData():null;"+
            "if(serial!==window.__sonoraPage||++n>40){clearInterval(t);return;}if(vd&&vd.video_id===id&&v&&v.readyState>=1&&v.currentTime<4&&!v.ended){"+
            "clearInterval(t);window.__sonoraTrackId=id;if(!window.__sonoraResumeMs)v.muted=false;}},80);return true;}catch(e){return false;}})()";
        webEngine.evaluateJavascript(js,result->{
            if(ticket!=generation||closing||recovery.standard())return;
            if(!"true".equals(result)){reloadWeb();return;}
            runWebEffects();
            handler.postDelayed(()->{if(ticket==generation&&!closing&&!ready&&!recovery.standard())reloadWeb();},3500);
        });
    }

    private void release(){release(false);}
    private void release(boolean warm){
        clearNext();nextTrack=null;nextIndex=-1;cancelSilenceAnalysis();
        playTicket++;nextResolveTicket++;
        if(resolveFuture!=null){resolveFuture.cancel(true);resolveFuture=null;}
        generation++;pageSerial++;deferredForCall=false;handler.removeCallbacks(watchdog);
        handler.removeCallbacks(clock);handler.removeCallbacks(notifAnimTick);ready=false;start=end=-1;pendingSeek=-1;skip=new JSONArray();
        lastAdPos=-1;
        if(webMode&&webEngine!=null){webTrackId="";webPlaying=false;webMode=false;if(!warm){webEngine.loadUrl("about:blank");}}
        if(eq!=null){eq.release();eq=null;}
        if(dynamics!=null){dynamics.release();dynamics=null;}
        if(player!=null){player.release();player=null;}
    }

    private void stopPlayback(){
        if(closing)return;
        closing=true;wanted=false;resume=false;calls.exit();
        emit("stopped");
        release();handler.removeCallbacksAndMessages(null);updateLocks(false);
        if(session!=null){
            session.setPlaybackState(new PlaybackState.Builder().setState(PlaybackState.STATE_STOPPED,0,0).build());
            session.setActive(false);
        }
        sound.abandonAudioFocus(focus);
        foregroundStarted=false;
        stopForeground(true);
        NotificationManager nm=(NotificationManager)getSystemService(NOTIFICATION_SERVICE);
        if(nm!=null)nm.cancel(10);
        stopSelf();
    }

    private void fallbackToWebEngine(String key,boolean warm){
        if(closing||track==null)return;
        sound.abandonAudioFocus(focus);
        webMode=true;webTrackId=key;webPosMs=0;webDurMs=0;webPlaying=false;webEndedHandled=false;
        ensureWebEngine();
        webEngine.onResume();
        loadStarted=SystemClock.elapsedRealtime();recovery.start(loadStarted);
        handler.postDelayed(watchdog,1000);
        if(warm&&wanted)switchWebTrack(key);
        else if(wanted)reloadWeb();
        else{webEngine.loadUrl("about:blank");deferredForCall=true;update();}
    }

    private void emitStreamInfo(String tid,String codec,String playerName){
        try{
            JSONObject data=new JSONObject().put("player",playerName).put("codec",codec)
                .put("bufferMs",0).put("retries",reconnectCount).put("startMs",0).put("reason","");
            emit("streamInfo",tid,data);
        }catch(JSONException ignored){}
    }

    private void cancelSilenceAnalysis(){
        silenceSpans=new JSONArray();
        if(silenceFuture!=null){silenceFuture.cancel(true);silenceFuture=null;}
    }

    private void scheduleSilenceAnalysis(){
        cancelSilenceAnalysis();
        if(closing||webMode||track==null||!options.optBoolean("skipSilence"))return;
        final String id=track.optString("id"),url=track.optString("url");
        final File localFile=MainActivity.audio(this,id).isFile()?MainActivity.audio(this,id):null;
        final String contentUri=(url!=null&&url.startsWith("content://"))?url:null;
        if(localFile==null&&contentUri==null)return;
        silenceFuture=ioPool.submit(()->{
            JSONArray spans=SilenceSkipper.analyze(Playback.this,localFile,contentUri);
            handler.post(()->{if(!closing&&track!=null&&id.equals(track.optString("id")))silenceSpans=spans;});
        });
    }

    @Override public void onTaskRemoved(Intent rootIntent){
        if(!wanted)stopPlayback();
        super.onTaskRemoved(rootIntent);
    }

    @Override public void onDestroy(){
        stopPlayback();
        if(unregisterMode!=null)unregisterMode.run();
        if(phoneListener!=null)try{telephony.listen(phoneListener,PhoneStateListener.LISTEN_NONE);}catch(RuntimeException ignored){}
        live=null;release();updateLocks(false);
        proxy.shutdown();
        if(webEngine!=null){try{webEngine.destroy();}catch(Exception ignored){}webEngine=null;}
        if(deviceCallback!=null&&sound!=null)try{sound.unregisterAudioDeviceCallback(deviceCallback);}catch(Exception ignored){}
        artPool.shutdownNow();ioPool.shutdownNow();handler.removeCallbacksAndMessages(null);session.release();
        sound.abandonAudioFocus(focus);unregisterReceiver(noisy);stopForeground(true);super.onDestroy();
    }
}
