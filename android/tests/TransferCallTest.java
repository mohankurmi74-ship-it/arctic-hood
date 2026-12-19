package com.sonora.music;

import java.io.*;
import java.net.*;
import java.nio.file.*;
import java.util.*;

public final class TransferCallTest {
    static void check(boolean b){if(!b)throw new AssertionError();}
    private static final class Response extends HttpURLConnection {
        int status,declared; byte[] data; String range;
        Response(int code,byte[] data,int declared,String range)throws Exception{
            super(new URL("https://example.invalid/track"));this.status=code;
            this.data=data;this.declared=declared;this.range=range;
        }
        public int getResponseCode(){return status;}
        public InputStream getInputStream(){return new ByteArrayInputStream(data);}
        public long getContentLengthLong(){return declared;}
        public String getHeaderField(String k){return k.equals("Content-Range")?range:null;}
        public String getContentType(){return "audio/mp4";}
        public void connect(){}public void disconnect(){}public boolean usingProxy(){return false;}
    }
    static Response chunk(byte[] data,int first,int end)throws Exception{
        return new Response(206,Arrays.copyOfRange(data,first,end),end-first,
            "bytes "+first+"-"+(end-1)+"/"+data.length);
    }
    static File part;
    static void transfer(boolean success,byte[] expected,Response... replies)throws Exception{
        Queue<Response> queue=new ArrayDeque<>(Arrays.asList(replies));
        try{
            AudioTransfer.copy(()->queue.remove(),true,"test",part,n->check(n>=0&&n<=99));
            check(success&&Arrays.equals(Files.readAllBytes(part.toPath()),expected));
        }catch(IOException ex){if(success)throw ex;}
    }
    public static void main(String[]args)throws Exception{
        CallGate g=new CallGate();
        check(g.enter(true));check(!g.enter(false));check(g.exit());check(!g.exit());
        check(!g.enter(false));check(!g.exit());
        check(g.enter(true));g.cancel();check(!g.exit());
        System.out.println("PASS incoming call -> answer -> hang up; repeated events; pre-paused; canceled resume");
        part=File.createTempFile("test-stream", ".part",new File("build/recovery"));
        try{
            byte[] studio=Files.readAllBytes(Paths.get("app/src/main/res/raw/glass_tide.wav"));
            transfer(true,studio,chunk(studio,0,524288),chunk(studio,524288,1048576),
                chunk(studio,1048576,1572864),chunk(studio,1572864,studio.length));
            try(javax.sound.sampled.AudioInputStream music=javax.sound.sampled.AudioSystem.getAudioInputStream(part)){
                long frames=music.getFrameLength();
                check(frames>0);
                byte[] buf=new byte[8192];long count=0;int read;
                while((read=music.read(buf))!=-1)count+=read;
                check(count==frames*music.getFormat().getFrameSize());
                System.out.println("PASS real WAV read to EOF, identical content, frames="+frames);
            }
            byte[] data=new byte[2979623];new Random(13).nextBytes(data);
            int block=524288;
            Response[] replies=new Response[6];
            for(int i=0;i<6;i++)replies[i]=chunk(data,i*block,Math.min(data.length,(i+1)*block));
            transfer(true,data,replies);
            check("bytes=1048576-1572863".equals(replies[2].getRequestProperty("Range")));
            transfer(true,data,chunk(data,0,block),new Response(200,data,data.length,null));
            transfer(true,data,new Response(200,Arrays.copyOf(data,12000),data.length,null),chunk(data,12000,data.length));
            transfer(false,data,chunk(data,0,block),chunk(data,0,block));
            transfer(false,data,chunk(data,0,block),chunk(data,block,2*block),new Response(403,null,0,null));
            transfer(false,data,new Response(206,data,data.length,null));
            transfer(true,data,new Response(503,null,0,null),new Response(200,data,data.length,null));
            System.out.println("PASS full file, range order, 1 MiB refusal, retry after short read and 503, ignored Range, invalid offset");
        }finally{part.delete();}
    }
}
