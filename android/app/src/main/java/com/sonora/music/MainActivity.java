package com.sonora.music;

import android.app.*;
import android.content.*;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Color;
import android.media.MediaMetadataRetriever;
import android.net.Uri;
import android.os.*;
import android.view.*;
import android.webkit.*;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

public final class MainActivity extends Activity {
    private WebView ui;
    android.widget.FrameLayout hostFrame;
    private final ExecutorService pool=Executors.newFixedThreadPool(6);
    private final Set<String> saving=ConcurrentHashMap.newKeySet();
    private final Map<String,String> colorCache=new ConcurrentHashMap<>();
    private int picker;
    private String lyricId,linkTrack;
    private String backup;
    private static final String BASE="https://music.youtube.com";
    static final String IOS=PlayerClient.IOS.userAgent;
    static final String ANDROID_YT=PlayerClient.ANDROID.userAgent;
    static final String WEB=PlayerClient.WEB_USER_AGENT;

    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ModuleEngine.init(this);
        SpotifyBridge.init(this);
        PoTokenMinter.init(this);
        YouTubeCipherSolver.init(this);
        ui=new WebView(this);
        ui.setBackgroundColor(Color.rgb(18,4,6));
        android.widget.FrameLayout frame=hostFrame=new android.widget.FrameLayout(this);
        frame.setBackgroundColor(Color.rgb(18,4,6));
        frame.addView(ui,new android.widget.FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT,ViewGroup.LayoutParams.MATCH_PARENT));
        setContentView(frame);
        if(Build.VERSION.SDK_INT>=21){
            getWindow().setStatusBarColor(Color.rgb(18,4,6));
            getWindow().setNavigationBarColor(Color.rgb(18,4,6));
        }
        frame.setOnApplyWindowInsetsListener((v,i)->{
            if(Build.VERSION.SDK_INT>=30){
                android.graphics.Insets ins=i.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
                v.setPadding(ins.left,ins.top,ins.right,ins.bottom);
                return WindowInsets.CONSUMED;
            }
            v.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());
            return i.consumeSystemWindowInsets();
        });
        frame.requestApplyInsets();
        WebSettings s=ui.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        ui.setWebViewClient(new WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest req){return true;}
            @Override public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest req){
                Uri uri=req.getUrl();
                if("sonora.invalid".equals(uri.getHost())){
                    String path=uri.getLastPathSegment();
                    try{
                        if("logo.webp".equals(path))return new WebResourceResponse("image/webp",null,getAssets().open(path));
                        if("trail.bin".equals(path))return new WebResourceResponse("application/octet-stream",null,getAssets().open(path));
                        if(path!=null&&!path.equals("embed.html")&&path.matches("[a-zA-Z0-9_-]+\\.(html|css|js)"))
                            return new WebResourceResponse(path.endsWith("js")?"application/javascript":path.endsWith("css")?"text/css":"text/html","UTF-8",getAssets().open(path));
                    }catch(IOException ignored){}
                    return new WebResourceResponse("text/plain","UTF-8",null);
                }
                return null;
            }
        });
        ui.addJavascriptInterface(new Bridge(),"Sonora");
        ui.loadUrl("https://sonora.invalid/index.html");
        setVolumeControlStream(android.media.AudioManager.STREAM_MUSIC);
        requestMediaPermissions();
    }

    private void requestMediaPermissions(){
        List<String> ask=new ArrayList<>();
        if(getPackageManager().hasSystemFeature("android.hardware.telephony")&&
            checkSelfPermission(android.Manifest.permission.READ_PHONE_STATE)!=android.content.pm.PackageManager.PERMISSION_GRANTED&&
            !getPreferences(MODE_PRIVATE).getBoolean("askedCallState",false)){
            ask.add(android.Manifest.permission.READ_PHONE_STATE);
            getPreferences(MODE_PRIVATE).edit().putBoolean("askedCallState",true).apply();
        }
        if(Build.VERSION.SDK_INT>=31&&checkSelfPermission(android.Manifest.permission.BLUETOOTH_CONNECT)!=android.content.pm.PackageManager.PERMISSION_GRANTED)
            ask.add(android.Manifest.permission.BLUETOOTH_CONNECT);
        if(Build.VERSION.SDK_INT>=33&&checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS)!=android.content.pm.PackageManager.PERMISSION_GRANTED)
            ask.add(android.Manifest.permission.POST_NOTIFICATIONS);
        if(!ask.isEmpty())requestPermissions(ask.toArray(new String[0]),77);
    }

    @Override public void onRequestPermissionsResult(int code,String[] names,int[] grants){
        super.onRequestPermissionsResult(code,names,grants);
        if(code==77&&Playback.live!=null)Playback.live.watchPhone();
        if(code==78)send("localPermission",LocalMediaScanner.hasPermission(this));
    }

    private void emitCurrentDeviceFallback(){
        String name="This phone",kind="speaker";boolean bt=false;
        try{
            android.media.AudioManager am=(android.media.AudioManager)getSystemService(AUDIO_SERVICE);
            for(android.media.AudioDeviceInfo d:am.getDevices(android.media.AudioManager.GET_DEVICES_OUTPUTS)){
                int t=d.getType();
                if(t==android.media.AudioDeviceInfo.TYPE_BLUETOOTH_A2DP||t==26||t==27||t==30||t==android.media.AudioDeviceInfo.TYPE_HEARING_AID){
                    bt=true;kind="bluetooth";
                    CharSequence pn=d.getProductName();
                    name=(pn!=null&&!pn.toString().trim().isEmpty())?pn.toString().trim():"Bluetooth Audio";
                    break;
                }else if(t==android.media.AudioDeviceInfo.TYPE_WIRED_HEADSET||t==android.media.AudioDeviceInfo.TYPE_WIRED_HEADPHONES||t==android.media.AudioDeviceInfo.TYPE_USB_HEADSET){
                    kind="wired";
                    CharSequence pn=d.getProductName();
                    name=(pn!=null&&!pn.toString().trim().isEmpty())?pn.toString().trim():"Wired Headphones";
                }
            }
        }catch(Exception ignored){}
        send("device",name,bt,kind);
    }

    void send(String event,Object... args){
        JSONArray a=new JSONArray();
        for(Object x:args)a.put(x);
        runOnUiThread(()->{if(ui!=null)ui.evaluateJavascript("window.receive && receive("+JSONObject.quote(event)+","+a+")",null);});
    }

    private String read(InputStream in,int max)throws IOException{
        try(InputStream src=in;ByteArrayOutputStream out=new ByteArrayOutputStream()){
            byte[] buf=new byte[16384]; int n;
            while((n=src.read(buf))!=-1){
                if(out.size()+n>max)throw new IOException("Response too large");
                out.write(buf,0,n);
            }
            return out.toString("UTF-8");
        }
    }

    private String fetch(String url,String body)throws Exception{
        URI u=new URI(url);
        if(!"https".equals(u.getScheme())||!Arrays.asList("music.youtube.com","www.youtube.com","lrclib.net","sponsor.ajay.app","translate.googleapis.com","music.163.com","open.spotify.com","api.audius.co").contains(u.getHost()))
            throw new IOException("Unknown service");
        HttpURLConnection c=(HttpURLConnection)u.toURL().openConnection();
        try{
            c.setConnectTimeout(9000); c.setReadTimeout(14000);
            boolean isPlayer=url.contains("/v1/player");
            boolean isAndroid=isPlayer&&body.contains("\"ANDROID\"");
            c.setRequestProperty("User-Agent",isPlayer?(isAndroid?ANDROID_YT:IOS):url.contains("lrclib.net")?"Sonora/2.2 (Android)":WEB);
            if(!body.isEmpty()){
                c.setDoOutput(true);
                c.setRequestProperty("Content-Type","application/json");
                c.setRequestProperty("Origin",isPlayer?"https://www.youtube.com":BASE);
                c.setRequestProperty("Cookie","SOCS=CAI");
                try{
                    JSONObject ctx=new JSONObject(body).optJSONObject("context");
                    JSONObject cli=ctx==null?null:ctx.optJSONObject("client");
                    String visitor=cli==null?"":cli.optString("visitorData");
                    if(!visitor.isEmpty())c.setRequestProperty("X-Goog-Visitor-Id",visitor);
                }catch(Exception ignored){}
                try(OutputStream out=c.getOutputStream()){out.write(body.getBytes("UTF-8"));}
            }
            if(c.getResponseCode()!=200)throw new IOException("Service returned "+c.getResponseCode());
            return read(c.getInputStream(),16000000);
        }finally{c.disconnect();}
    }

    private String extractAlbumColors(String url)throws Exception{
        if(!remote(url))return "";
        String cached=colorCache.get(url);
        if(cached!=null)return cached;
        HttpURLConnection c=(HttpURLConnection)new URL(url).openConnection();
        try{
            c.setConnectTimeout(6000); c.setReadTimeout(7000);
            c.setRequestProperty("User-Agent",WEB);
            if(c.getResponseCode()!=200)return "";
            ByteArrayOutputStream ms=new ByteArrayOutputStream();
            try(InputStream in=c.getInputStream()){
                byte[] buf=new byte[16384]; int n;
                while((n=in.read(buf))!=-1){
                    if(ms.size()+n>2500000)break;
                    ms.write(buf,0,n);
                }
            }
            byte[] raw=ms.toByteArray();
            BitmapFactory.Options bounds=new BitmapFactory.Options();
            bounds.inJustDecodeBounds=true;
            BitmapFactory.decodeByteArray(raw,0,raw.length,bounds);
            BitmapFactory.Options opts=new BitmapFactory.Options();
            opts.inSampleSize=Math.max(1,Math.max(bounds.outWidth,bounds.outHeight)/48);
            Bitmap bmp=BitmapFactory.decodeByteArray(raw,0,raw.length,opts);
            if(bmp==null)return "";
            Bitmap scaled=Bitmap.createScaledBitmap(bmp,36,36,true);
            if(scaled!=bmp)bmp.recycle();
            int[] px=new int[36*36];
            scaled.getPixels(px,0,36,0,0,36,36);
            scaled.recycle();
            long rSum=0,gSum=0,bSum=0,count=0,rVivid=0,gVivid=0,bVivid=0,vCount=0;
            for(int argb:px){
                int a=(argb>>>24)&0xff; if(a<128)continue;
                int r=(argb>>16)&0xff,g=(argb>>8)&0xff,b=argb&0xff;
                rSum+=r;gSum+=g;bSum+=b;count++;
                int maxC=Math.max(r,Math.max(g,b)),minC=Math.min(r,Math.min(g,b));
                if(maxC-minC>35&&maxC>55){rVivid+=r;gVivid+=g;bVivid+=b;vCount++;}
            }
            int pr=60,pg=224,pb=161;
            if(vCount>0){pr=(int)(rVivid/vCount);pg=(int)(gVivid/vCount);pb=(int)(bVivid/vCount);}
            else if(count>0){pr=(int)(rSum/count);pg=(int)(gSum/count);pb=(int)(bSum/count);}
            int dr=Math.max(18,(int)(pr*0.42)),dg=Math.max(18,(int)(pg*0.42)),db=Math.max(22,(int)(pb*0.48));
            String hex=String.format(Locale.US,"#%02X%02X%02X,#%02X%02X%02X",pr,pg,pb,dr,dg,db);
            if(colorCache.size()>80)colorCache.clear();
            colorCache.put(url,hex);
            return hex;
        }finally{c.disconnect();}
    }

    static boolean valid(String id){return id!=null&&!id.isEmpty()&&!id.contains("..")&&id.matches("[A-Za-z0-9._:-]{1,128}");}
    static File audio(Context c,String id){
        if(!valid(id))throw new IllegalArgumentException();
        return new File(c.getFilesDir(),id+".audio");
    }
    static boolean remote(String url){
        Uri u=Uri.parse(url);
        return "https".equals(u.getScheme())&&u.getHost()!=null&&u.getUserInfo()==null;
    }

    private void save(String id,InputStream src,long size)throws Exception{
        File dest=audio(this,id),part=new File(dest+".part");
        try{
            try(InputStream in=src;FileOutputStream out=new FileOutputStream(part)){
                int n,prev=-1;long count=0;
                byte[] buf=new byte[65536];
                while((n=in.read(buf))!=-1){
                    count+=n;out.write(buf,0,n);
                    if(size>0&&count*100/size>=prev+5){prev=(int)(count*100/size);send("progress",id,prev);}
                }
                if(count==0||size>0&&count!=size)throw new IOException("Incomplete audio");
            }
            validateAudio(part);
            if(!part.renameTo(dest))throw new IOException("Could not save song");
        }finally{part.delete();}
    }

    private void download(String id,String payload)throws Exception{
        String url=payload,ua=WEB,title="",artist="",album="",cover="",lyrics="",moduleUrl="",mime="",region="IN",lang="en";
        int dur=0,maxKbps=Integer.MAX_VALUE;
        Map<String,String> headers=new LinkedHashMap<>();
        if(payload!=null&&payload.startsWith("{")){
            JSONObject obj=new JSONObject(payload);
            url=obj.optString("url");
            if(!obj.optString("ua").isEmpty())ua=obj.optString("ua");
            title=obj.optString("title");artist=obj.optString("artist");album=obj.optString("album");
            cover=obj.optString("cover");lyrics=obj.optString("lyrics");
            moduleUrl=obj.optString("moduleUrl");mime=obj.optString("mime");
            region=obj.optString("region","IN");lang=obj.optString("lang","en");
            dur=obj.optInt("duration",0);maxKbps=obj.optInt("maxKbps",Integer.MAX_VALUE);
            JSONObject hdr=obj.optJSONObject("headers");
            if(hdr!=null){Iterator<String> k=hdr.keys();while(k.hasNext()){String key=k.next();headers.put(key,hdr.optString(key));}}
        }
        if(url.isEmpty()&&!valid(id))throw new IOException("Invalid track ID");
        if(url.isEmpty()){
            if(!moduleUrl.isEmpty()&&maxKbps>=1000){
                if(id.startsWith("mod::")){
                    String[] pts=id.split("::",3);
                    if(pts.length==3){
                        YouTubeStreamResolver.Resolved r=ModuleEngine.resolveStream(moduleUrl,pts[1],pts[2],"LOSSLESS");
                        url=r.url;headers.putAll(r.headers);mime=r.mimeType;
                    }
                }else{
                    YouTubeStreamResolver.Resolved loss=ModuleEngine.matchAndResolve(moduleUrl,title,artist,dur,"LOSSLESS");
                    if(loss!=null){url=loss.url;headers.putAll(loss.headers);mime=loss.mimeType;}
                }
            }
            if(url.isEmpty()&&!id.startsWith("sp-")&&!id.startsWith("mod::")){
                YouTubeStreamResolver.Resolved cap=Playback.getCapturedAudio(id);
                if(cap!=null&&YouTubeStreamResolver.probeUrl(cap.url,cap.headers,cap.contentLength)){
                    url=cap.url;headers.putAll(cap.headers);mime=cap.mimeType;
                }
                if(url.isEmpty()){
                    try{
                        YouTubeStreamResolver.Resolved yt=YouTubeStreamResolver.resolve(id,maxKbps,false,region,lang);
                        url=yt.url;headers.putAll(yt.headers);mime=yt.mimeType;
                    }catch(Exception firstErr){
                        YouTubeStreamResolver.Resolved webCap=Playback.extractWebAudioForDownload(MainActivity.this,id);
                        if(webCap!=null){
                            url=webCap.url;headers.putAll(webCap.headers);mime=webCap.mimeType;
                        }else{
                            throw new IOException("Could not fetch audio for download");
                        }
                    }
                }
            }
        }
        if(headers.isEmpty()&&!ua.isEmpty())headers.put("User-Agent",ua);
        if(!remote(url)||!valid(id)||!saving.add(id))throw new IOException("Download unavailable or already running");
        File dest=audio(this,id),part=new File(dest+".part");
        try{
            AudioTransfer.fetch(url,headers,part,pct->send("progress",id,pct));
            validateAudio(part);
            String ext=MediaMetadataTagger.detectExtension(part,mime);
            byte[] jpeg=MediaMetadataTagger.fetchScaledCover(cover);
            if(!title.isEmpty()||!artist.isEmpty()||!lyrics.isEmpty()||jpeg!=null){
                MediaMetadataTagger.embed(part,ext,title,artist,album,lyrics,jpeg);
            }
            if(!part.renameTo(dest))throw new IOException("Could not save audio");
            try(FileOutputStream mf=new FileOutputStream(new File(getFilesDir(),id+".meta"))){
                JSONObject meta=new JSONObject().put("ext",ext).put("title",title).put("artist",artist).put("album",album);
                mf.write(meta.toString().getBytes("UTF-8"));
            }catch(Exception ignored){}
            send("progress",id,100);
        }finally{part.delete();saving.remove(id);}
    }

    private String exportDownloadToMusic(String id)throws Exception{
        if(!valid(id))throw new IOException("Invalid track ID");
        File src=audio(this,id);
        if(!src.isFile())throw new IOException("Offline file not found");
        String ext="m4a",title=id,artist="",album="";
        File mf=new File(getFilesDir(),id+".meta");
        if(mf.isFile()){
            try{
                JSONObject m=new JSONObject(read(new FileInputStream(mf),65536));
                ext=m.optString("ext","m4a");title=m.optString("title",id);
                artist=m.optString("artist");album=m.optString("album");
            }catch(Exception ignored){}
        }else ext=MediaMetadataTagger.detectExtension(src,"");
        String cleanName=((artist.isEmpty()?"":artist+" - ")+title).replaceAll("[\\\\/:*?\"<>|]","_").trim();
        if(cleanName.isEmpty())cleanName=id;
        String fileName=cleanName+"."+ext;
        String mime="flac".equals(ext)?"audio/flac":"webm".equals(ext)?"audio/webm":"audio/mp4";
        if(Build.VERSION.SDK_INT>=29){
            ContentValues cv=new ContentValues();
            cv.put(android.provider.MediaStore.Audio.Media.DISPLAY_NAME,fileName);
            cv.put(android.provider.MediaStore.Audio.Media.MIME_TYPE,mime);
            cv.put(android.provider.MediaStore.Audio.Media.RELATIVE_PATH,Environment.DIRECTORY_MUSIC+"/Sonora");
            if(!title.isEmpty())cv.put(android.provider.MediaStore.Audio.Media.TITLE,title);
            if(!artist.isEmpty())cv.put(android.provider.MediaStore.Audio.Media.ARTIST,artist);
            if(!album.isEmpty())cv.put(android.provider.MediaStore.Audio.Media.ALBUM,album);
            Uri uri=getContentResolver().insert(android.provider.MediaStore.Audio.Media.EXTERNAL_CONTENT_URI,cv);
            if(uri==null)throw new IOException("Could not create file in Music/Sonora");
            try(InputStream in=new FileInputStream(src);OutputStream out=getContentResolver().openOutputStream(uri,"wt")){
                byte[] buf=new byte[32768];int n;while((n=in.read(buf))!=-1)out.write(buf,0,n);
            }
            return "Saved to Music/Sonora/"+fileName;
        }
        File dir=new File(Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_MUSIC),"Sonora");
        if(!dir.exists())dir.mkdirs();
        File outF=new File(dir,fileName);
        try(InputStream in=new FileInputStream(src);OutputStream out=new FileOutputStream(outF)){
            byte[] buf=new byte[32768];int n;while((n=in.read(buf))!=-1)out.write(buf,0,n);
        }
        return "Saved to Music/Sonora/"+fileName;
    }

    static void validateAudio(File file)throws IOException{
        MediaMetadataRetriever check=new MediaMetadataRetriever();
        try{
            check.setDataSource(file.getAbsolutePath());
            if(!"yes".equals(check.extractMetadata(MediaMetadataRetriever.METADATA_KEY_HAS_AUDIO)))
                throw new IOException("No playable audio");
        }catch(RuntimeException bad){throw new IOException("Unsupported audio",bad);}
        finally{check.release();}
    }

    // Decodes the JS-rendered lyrics card and hands it to the system share sheet
    // (Instagram, WhatsApp, ...) through a small in-app ContentProvider.
    private String shareImage(String payload)throws Exception{
        JSONObject q=new JSONObject(payload);
        String b64=q.optString("data",""),mime=q.optString("mime","image/jpeg"),name=q.optString("name","arctic-hood-lyrics.jpg");
        int cut=b64.indexOf("base64,");
        if(cut>=0)b64=b64.substring(cut+7);
        byte[] bytes=android.util.Base64.decode(b64,android.util.Base64.DEFAULT);
        if(bytes.length==0)throw new IOException("Empty image");
        File dir=new File(getCacheDir(),"share");
        if(!dir.exists()&&!dir.mkdirs())throw new IOException("Cache unavailable");
        File file=new File(dir,name.replaceAll("[^A-Za-z0-9._-]","_"));
        try(OutputStream out=new FileOutputStream(file)){out.write(bytes);}
        Uri uri=ShareProvider.uriFor(file);
        Intent send=new Intent(Intent.ACTION_SEND).setType(mime);
        send.putExtra(Intent.EXTRA_STREAM,uri);
        String text=q.optString("text","");
        if(!text.isEmpty())send.putExtra(Intent.EXTRA_TEXT,text);
        send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
        runOnUiThread(()->{
            try{startActivity(Intent.createChooser(send,"Share lyrics"));}
            catch(Exception e){send("error","No share target available");}
        });
        return "Choose Instagram or WhatsApp";
    }

    public final class Bridge {
        @JavascriptInterface public void call(int seq,String action,String data,String body){
            pool.execute(()->{
                try{
                    String value="";
                    if(action.equals("fetch"))value=fetch(data,body);
                    else if(action.equals("colors"))value=extractAlbumColors(data);
                    else if(action.equals("save"))download(data,body);
                    else if(action.equals("exportDownload"))value=exportDownloadToMusic(data);
                    else if(action.equals("delete")){
                        if(!audio(MainActivity.this,data).delete())throw new IOException("Missing file");
                        new File(getFilesDir(),data+".meta").delete();
                    }else if(action.equals("files")){
                        JSONArray files=new JSONArray();
                        for(String f:getFilesDir().list())if(f.endsWith(".audio"))files.put(f.substring(0,f.length()-6));
                        value=files.toString();
                    }else if(action.equals("localMusic")){
                        value=new JSONObject()
                            .put("granted",LocalMediaScanner.hasPermission(MainActivity.this))
                            .put("tracks",LocalMediaScanner.scan(MainActivity.this)).toString();
                    }else if(action.equals("spotifyStatus")){
                        value=new JSONObject().put("connected",SpotifyBridge.isConnected(MainActivity.this)).toString();
                    }else if(action.equals("spotifyPlaylists")){
                        value=SpotifyBridge.playlists().toString();
                    }else if(action.equals("spotifyTracks")){
                        value=SpotifyBridge.tracks(data).toString();
                    }else if(action.equals("moduleHealth")){
                        value=ModuleEngine.healthJson(data);
                    }else if(action.equals("moduleSearch")){
                        JSONObject q=new JSONObject(body);
                        value=ModuleEngine.search(q.optString("indexUrl"),q.optString("query"),q.optInt("limit",25)).toString();
                    }else if(action.equals("lyricsAll")){
                        JSONObject q=new JSONObject(body);
                        Set<String> disabled=new HashSet<>();
                        JSONArray da=q.optJSONArray("disabled");
                        if(da!=null)for(int i=0;i<da.length();i++)disabled.add(da.optString(i));
                        value=LyricsEngine.fetch(
                            q.optString("videoId"),q.optString("title"),q.optString("artist"),q.optString("album"),
                            q.optLong("durationMs",0),q.optString("isrc"),q.optString("provider"),
                            q.optBoolean("preferWordSync",true),disabled
                        ).toString();
                    }else if(action.equals("shareImage"))value=shareImage(data);
                    send("reply",seq,value,null);
                }catch(Exception e){send("reply",seq,null,e.getMessage()==null?"Could not load audio":e.getMessage());}
            });
        }
        @JavascriptInterface public void command(String cmd,String data){
            runOnUiThread(()->{
                if(cmd.equals("ready")){Playback.ui=MainActivity.this;if(Playback.live!=null){Playback.live.attachToHost(hostFrame);Playback.live.update();Playback.live.sendCurrentDevice();Playback.live.warmIfIdle();}else{emitCurrentDeviceFallback();try{startService(new Intent(MainActivity.this,Playback.class).setAction("warm"));}catch(Exception ignored){}}}
                else if(cmd.equals("awake"))ui.setKeepScreenOn(data.equals("true"));
                else if(cmd.equals("exit"))moveTaskToBack(true);
                else if(cmd.equals("external")&&valid(data)){
                    try{startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse(BASE+"/watch?v="+data)));}
                    catch(ActivityNotFoundException e){send("error","No browser available");}
                }
                else if(cmd.equals("invite")){
                    startActivity(Intent.createChooser(new Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT,data),"Share song"));
                }else if(cmd.equals("export")){
                    backup=data;
                    startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("application/json").putExtra(Intent.EXTRA_TITLE,"sonora-settings.json"),13);
                }else if(cmd.equals("restore")){
                    startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*"),14);
                }else if(cmd.equals("linkAudio")){
                    linkTrack=data;
                    startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("audio/*"),15);
                }else if(cmd.equals("spotifyLogin")){
                    SpotifyBridge.showLoginDialog(MainActivity.this,()->send("spotifyAuth",true));
                }else if(cmd.equals("spotifyLogout")){
                    SpotifyBridge.disconnect(MainActivity.this);
                    send("spotifyAuth",false);
                }else if(cmd.equals("requestAudioPermission")){
                    String perm=Build.VERSION.SDK_INT>=33?android.Manifest.permission.READ_MEDIA_AUDIO:android.Manifest.permission.READ_EXTERNAL_STORAGE;
                    if(LocalMediaScanner.hasPermission(MainActivity.this))send("localPermission",true);
                    else requestPermissions(new String[]{perm},78);
                }else if(cmd.equals("import")||cmd.equals("lrc")){
                    picker=cmd.equals("lrc")?12:11; lyricId=data;
                    Intent open=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE);
                    open.setType(picker==11?"audio/*":"*/*");open.putExtra(Intent.EXTRA_ALLOW_MULTIPLE,picker==11);
                    startActivityForResult(open,picker);
                }else if(cmd.equals("play")){
                    if(Playback.live!=null){
                        Playback.live.playTrack(data);
                    }else{
                        Intent i=new Intent(MainActivity.this,Playback.class).putExtra("track",data);
                        try{
                            if(Build.VERSION.SDK_INT>=26)startForegroundService(i);
                            else startService(i);
                        }catch(Exception ex){
                            try{startService(i);}catch(Exception ignored){send("error","Tap Play in app to start audio");}
                        }
                    }
                }else if(Playback.live!=null)Playback.live.command(cmd,data);
            });
        }
    }

    @Override protected void onActivityResult(int code,int result,Intent data){
        super.onActivityResult(code,result,data);
        if(result!=RESULT_OK||data==null)return;
        String bound=code==15?linkTrack:lyricId;
        pool.execute(()->{
            ClipData clips=data.getClipData();
            for(int i=0;i<(clips==null?1:clips.getItemCount());i++){
                Uri u=clips==null?data.getData():clips.getItemAt(i).getUri();
                try{
                    if(code==13){
                        try(OutputStream out=getContentResolver().openOutputStream(u,"wt")){out.write(backup.getBytes("UTF-8"));}
                        send("error","Settings exported");return;
                    }
                    if(code==14){send("restore",read(getContentResolver().openInputStream(u),500000));return;}
                    if(code==12){send("lyrics",bound,read(getContentResolver().openInputStream(u),500000));continue;}
                    if(code==15){
                        JSONObject selected=new JSONObject(bound);
                        String key=selected.getString("id");
                        if(!valid(key)||!saving.add(key))throw new IOException("Invalid or busy track");
                        try{
                            save(key,getContentResolver().openInputStream(u),-1);
                            send("linked",selected);
                        }finally{saving.remove(key);}
                        continue;
                    }
                    String id="local-"+UUID.randomUUID();
                    save(id,getContentResolver().openInputStream(u),-1);
                    MediaMetadataRetriever m=new MediaMetadataRetriever();
                    try{
                        m.setDataSource(audio(this,id).getAbsolutePath());
                        String title=m.extractMetadata(7),artist=m.extractMetadata(2);
                        if(title==null)try(android.database.Cursor cursor=getContentResolver().query(u,null,null,null,null)){
                            if(cursor!=null&&cursor.moveToFirst())title=cursor.getString(cursor.getColumnIndexOrThrow("_display_name"));
                        }
                        send("import",id,title,artist);
                    }finally{m.release();}
                }catch(Exception e){send("error","This file could not be imported");}
            }
        });
    }

    @Override public void onBackPressed(){send("back");}
    @Override protected void onDestroy(){
        if(Playback.live!=null)Playback.live.detachFromHost(hostFrame);
        if(Playback.ui==this)Playback.ui=null;
        pool.shutdownNow();ui.destroy();ui=null;super.onDestroy();
    }
}
