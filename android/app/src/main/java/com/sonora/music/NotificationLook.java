package com.sonora.music;

import android.app.PendingIntent;
import android.content.Context;
import android.graphics.*;
import android.os.SystemClock;
import android.widget.RemoteViews;

final class NotificationLook {
    private static Bitmap lastArt, background, roundedSource, roundedCover;

    static int accent(Bitmap art){
        if(art==null)return Color.rgb(121,11,19);
        long r=0,g=0,b=0;int count=0;
        for(int y=0;y<art.getHeight();y+=Math.max(1,art.getHeight()/10))
            for(int x=0;x<art.getWidth();x+=Math.max(1,art.getWidth()/10)){
                int c=art.getPixel(x,y);r+=Color.red(c);g+=Color.green(c);b+=Color.blue(c);count++;
            }
        float[] hsv=new float[3];Color.colorToHSV(Color.rgb((int)(r/count),(int)(g/count),(int)(b/count)),hsv);
        hsv[1]=Math.min(.78f,Math.max(.22f,hsv[1]));hsv[2]=.26f;return Color.HSVToColor(hsv);
    }

    static int brightAccent(Bitmap art){
        if(art==null)return Color.rgb(225,84,96);
        int base=accent(art);
        float[] hsv=new float[3];Color.colorToHSV(base,hsv);
        hsv[1]=Math.min(.88f,Math.max(.35f,hsv[1]));
        hsv[2]=Math.max(.76f,hsv[2]);
        return Color.HSVToColor(hsv);
    }

    private static Bitmap roundedCoverBitmap(Bitmap art){
        if(art==null)return null;
        if(roundedCover!=null&&roundedSource==art)return roundedCover;
        roundedSource=art;
        int sz=144;
        Bitmap out=Bitmap.createBitmap(sz,sz,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(out);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
        RectF rect=new RectF(0,0,sz,sz);
        c.drawRoundRect(rect,20,20,p);
        p.setXfermode(new PorterDuffXfermode(PorterDuff.Mode.SRC_IN));
        c.drawBitmap(art,null,rect,p);
        p.setXfermode(null);
        p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(1.6f);p.setColor(0x38ffffff);
        c.drawRoundRect(new RectF(1,1,sz-1,sz-1),19,19,p);
        return roundedCover=out;
    }

    private static Bitmap backdrop(Bitmap art){
        if(background!=null&&lastArt==art)return background;
        lastArt=art;
        Bitmap back=Bitmap.createBitmap(320,144,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(back);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
        RectF panel=new RectF(1,1,319,143);
        int deep=accent(art);
        int glow=brightAccent(art);
        p.setColor(deep);c.drawRoundRect(panel,18,18,p);
        if(art!=null){
            Bitmap soft=Bitmap.createScaledBitmap(art,16,16,true);
            p.setXfermode(new PorterDuffXfermode(PorterDuff.Mode.SRC_ATOP));
            p.setAlpha(145);c.drawBitmap(soft,null,panel,p);p.setAlpha(255);
            p.setXfermode(null);
        }
        Paint orb=new Paint(Paint.ANTI_ALIAS_FLAG);
        orb.setShader(new RadialGradient(56,42,140,new int[]{ (glow&0x00ffffff)|0x66000000, 0x00000000 },null,Shader.TileMode.CLAMP));
        c.drawRoundRect(panel,18,18,orb);

        p.setShader(new LinearGradient(0,0,320,144,new int[]{0x7a100c18,0xa6151020,0xdc090810},null,Shader.TileMode.CLAMP));
        c.drawRoundRect(panel,18,18,p);p.setShader(null);
        p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(1.2f);p.setColor(0x4affffff);
        c.drawRoundRect(panel,18,18,p);
        return background=back;
    }

    private static Bitmap eqBars(boolean playing,int glowColor,double phase){
        Bitmap b=Bitmap.createBitmap(64,44,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(b);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        float[] heights=new float[4];
        for(int i=0;i<4;i++){
            double h=playing?(.30+.64*Math.abs(Math.sin(phase*1.7+i*1.15))):0.20;
            heights[i]=(float)h;
        }
        float bw=9f,gap=6f,startX=4f;
        for(int i=0;i<4;i++){
            float bh=Math.max(8f,heights[i]*36f);
            float left=startX+i*(bw+gap);
            float top=40f-bh;
            p.setShader(new LinearGradient(left,top,left,40f,Color.WHITE,glowColor,Shader.TileMode.CLAMP));
            c.drawRoundRect(new RectF(left,top,left+bw,40f),4.5f,4.5f,p);
        }
        return b;
    }

    static RemoteViews compact(Context context,Bitmap art,String title,String artist,boolean playing,PendingIntent toggle,PendingIntent next){
        RemoteViews v=new RemoteViews(context.getPackageName(),R.layout.music_notification_compact);
        Bitmap rounded=roundedCoverBitmap(art);
        if(rounded!=null)v.setImageViewBitmap(R.id.compact_cover,rounded);
        else v.setImageViewResource(R.id.compact_cover,R.mipmap.arctic_hood);
        v.setTextViewText(R.id.compact_title,title);v.setTextViewText(R.id.compact_artist,artist);
        double phase=(SystemClock.uptimeMillis()%100000L)/260.0;
        v.setImageViewBitmap(R.id.compact_eq,eqBars(playing,brightAccent(art),phase));
        v.setImageViewResource(R.id.compact_play,playing?R.drawable.ah_pause:R.drawable.ah_play);
        v.setOnClickPendingIntent(R.id.compact_play,toggle);v.setOnClickPendingIntent(R.id.compact_next,next);
        return v;
    }

    static RemoteViews expanded(Context context,Bitmap art,String title,String artist,String device,boolean playing,long pos,long duration,
                                PendingIntent previous,PendingIntent toggle,PendingIntent next,PendingIntent stop){
        RemoteViews view=new RemoteViews(context.getPackageName(),R.layout.music_notification);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        int glow=brightAccent(art);
        view.setImageViewBitmap(R.id.notification_background,backdrop(art));
        Bitmap rounded=roundedCoverBitmap(art);
        if(rounded!=null)view.setImageViewBitmap(R.id.notification_cover,rounded);
        else view.setImageViewResource(R.id.notification_cover,R.mipmap.arctic_hood);
        view.setTextViewText(R.id.notification_title,title);
        view.setTextViewText(R.id.notification_artist,artist);
        view.setTextViewText(R.id.notification_device,device);
        double phase=(SystemClock.uptimeMillis()%100000L)/260.0;
        view.setImageViewBitmap(R.id.notification_eq,eqBars(playing,glow,phase));
        view.setImageViewResource(R.id.notification_play,playing?R.drawable.ah_pause:R.drawable.ah_play);
        view.setOnClickPendingIntent(R.id.notification_previous,previous);
        view.setOnClickPendingIntent(R.id.notification_play,toggle);
        view.setOnClickPendingIntent(R.id.notification_next,next);
        view.setOnClickPendingIntent(R.id.notification_close,stop);

        Bitmap wave=Bitmap.createBitmap(380,24,Bitmap.Config.ARGB_8888);
        Canvas wc=new Canvas(wave);
        double fraction=duration>0?Math.min(1,Math.max(0,pos/(double)duration)):0;
        float splitX=(float)(8+364*fraction);

        // Unplayed track rail
        p.setStyle(Paint.Style.STROKE);p.setStrokeCap(Paint.Cap.ROUND);
        p.setStrokeWidth(2.2f);p.setColor(0x4dffffff);
        wc.drawLine(splitX,12,372,12,p);

        // Soft glowing played wave + crisp foreground wave
        wc.save();wc.clipRect(8,0,splitX,24);
        Path wavePath=new Path();
        double amp=playing?4.2:1.5;
        for(int x=8;x<=372;x+=3){
            float y=12+(float)(Math.sin(x*0.13-phase*2.1)*amp*Math.sin(Math.min(1,(x-8)/18.0)*Math.PI/2));
            if(x==8)wavePath.moveTo(x,y);else wavePath.lineTo(x,y);
        }
        p.setStrokeWidth(4.8f);p.setColor((glow&0x00ffffff)|0x55000000);
        wc.drawPath(wavePath,p);
        p.setStrokeWidth(2.4f);p.setColor(Color.WHITE);
        wc.drawPath(wavePath,p);
        wc.restore();

        // Glowing playhead thumb
        p.setStyle(Paint.Style.FILL);
        p.setColor((glow&0x00ffffff)|0x66000000);wc.drawCircle(splitX,12,6.2f,p);
        p.setColor(Color.WHITE);wc.drawCircle(splitX,12,3.6f,p);

        view.setImageViewBitmap(R.id.notification_wave,wave);
        view.setTextViewText(R.id.notification_time,format(pos)+"   /   "+format(duration));
        return view;
    }
    private static String format(long ms){long s=Math.max(0,ms)/1000;return s/60+":"+String.format(java.util.Locale.ROOT,"%02d",s%60);}
}
