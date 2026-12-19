package com.sonora.music;

import java.io.*;
import java.net.*;
import java.util.*;
import java.util.regex.*;

/** Writes only to a temporary file. The caller checks decodability before publishing it. */
final class AudioTransfer {
    interface Progress { void report(int percent); }
    interface Open { HttpURLConnection connect() throws IOException; }
    private static final Pattern RANGE=Pattern.compile("bytes (\\d+)-(\\d+)/(\\d+)",Pattern.CASE_INSENSITIVE);
    private static final long LIMIT=256L*1024*1024;
    private static final class Invalid extends IOException { Invalid(String message){super(message);} }

    static void fetch(String url,String agent,File part,Progress progress)throws IOException{
        Map<String,String> h=new LinkedHashMap<>();
        if(agent!=null&&!agent.isEmpty())h.put("User-Agent",agent);
        fetch(url,h,part,progress);
    }

    static void fetch(String url,Map<String,String> headers,File part,Progress progress)throws IOException{
        URL remote=new URL(url);
        if(!"https".equals(remote.getProtocol())||remote.getUserInfo()!=null)throw new Invalid("Invalid audio address");
        copy(()->(HttpURLConnection)remote.openConnection(),remote.getHost().endsWith(".googlevideo.com"),headers,part,progress);
    }

    static void copy(Open open,boolean ranged,Map<String,String> headers,File part,Progress progress)throws IOException{
        long total=-1,pos=0;
        int retries=0,last=-1;
        String etag=null;
        byte[] buf=new byte[65536];
        try(RandomAccessFile out=new RandomAccessFile(part,"rw")){
            out.setLength(0);
            while(total<0||pos<total){
                if(Thread.currentThread().isInterrupted())throw new InterruptedIOException();
                HttpURLConnection c=open.connect();
                try{
                    c.setConnectTimeout(9000);c.setReadTimeout(16000);
                    c.setRequestProperty("Accept-Encoding","identity");
                    if(headers!=null)for(Map.Entry<String,String> e:headers.entrySet())c.setRequestProperty(e.getKey(),e.getValue());
                    if(ranged||pos>0){
                        long end=pos+524287;
                        if(total>=0)end=Math.min(end,total-1);
                        c.setRequestProperty("Range","bytes="+pos+"-"+(ranged?Long.toString(end):""));
                        if(etag!=null)c.setRequestProperty("If-Range",etag);
                    }
                    int status=c.getResponseCode();
                    if(status==403||status==401)throw new Invalid("Source denied download ("+status+")");
                    if(status>=500||status==408)throw new IOException("Server "+status);
                    if(status!=200&&status!=206)throw new Invalid("Download HTTP "+status);
                    String type=c.getContentType();
                    if(type!=null&&(type.startsWith("text/")||type.contains("json")))throw new Invalid("Not an audio file");
                    String tag=c.getHeaderField("ETag");
                    long end;
                    if(status==206){
                        Matcher m=RANGE.matcher(String.valueOf(c.getHeaderField("Content-Range")));
                        if(!m.matches())throw new Invalid("Missing byte range");
                        long start=Long.parseLong(m.group(1)),size=Long.parseLong(m.group(3));
                        end=Long.parseLong(m.group(2))+1;
                        if(start!=pos||end<=start||end>size||(total>0&&size!=total)||
                           (etag!=null&&tag!=null&&!tag.equals(etag)))throw new Invalid("Audio changed during download");
                        total=size;
                    }else{
                        // A server ignoring Range returned the entire file. Never append it to an old prefix.
                        out.setLength(0);pos=0;total=c.getContentLengthLong();end=total;
                    }
                    if(tag!=null&&!tag.startsWith("W/"))etag=tag;
                    if(total>LIMIT)throw new Invalid("Audio exceeds 256 MB");
                    out.seek(pos);
                    try(InputStream in=c.getInputStream()){
                        int n;
                        while((n=in.read(buf))!=-1){
                            if(Thread.currentThread().isInterrupted())throw new InterruptedIOException();
                            if(pos+n>LIMIT||(end>=0&&pos+n>end))throw new Invalid("Unexpected audio length");
                            out.write(buf,0,n);pos+=n;
                            int pct=total>0?(int)(pos*99/total):0;
                            if(pct>=last+4){progress.report(pct);last=pct;}
                        }
                    }
                    if(end>=0&&pos!=end)throw new EOFException("Incomplete response");
                    if(total<0)total=pos;
                    if(total==0)throw new Invalid("Empty audio");
                }catch(Invalid ex){throw ex;}
                catch(IOException ex){
                    if(++retries>2||Thread.currentThread().isInterrupted())throw ex;
                }finally{c.disconnect();}
            }
            if(pos!=total||out.length()!=total)throw new IOException("Incomplete audio");
        }
    }
}
