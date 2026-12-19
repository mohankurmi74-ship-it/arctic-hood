package com.sonora.music;

import android.app.PendingIntent;
import android.content.Context;
import android.graphics.*;
import android.widget.RemoteViews;

final class NotificationLook {
    static RemoteViews compact(Context context,Bitmap art,String title,String artist,boolean playing,PendingIntent toggle,PendingIntent next){
        RemoteViews v=new RemoteViews(context.getPackageName(),R.layout.music_notification_compact);
        if(art!=null)v.setImageViewBitmap(R.id.compact_cover,art);
        else v.setImageViewResource(R.id.compact_cover,R.mipmap.arctic_hood);
        v.setTextViewText(R.id.compact_title,title);v.setTextViewText(R.id.compact_artist,artist);
        v.setImageViewResource(R.id.compact_play,playing?R.drawable.ah_pause:R.drawable.ah_play);
        v.setOnClickPendingIntent(R.id.compact_play,toggle);v.setOnClickPendingIntent(R.id.compact_next,next);
        return v;
    }
    static int accent(Bitmap art){
        if(art==null)return Color.rgb(121,11,19);
        long r=0,g=0,b=0;int count=0;
        for(int y=0;y<art.getHeight();y+=Math.max(1,art.getHeight()/10))
            for(int x=0;x<art.getWidth();x+=Math.max(1,art.getWidth()/10)){
                int c=art.getPixel(x,y);r+=Color.red(c);g+=Color.green(c);b+=Color.blue(c);count++;
            }
        float[] hsv=new float[3];Color.colorToHSV(Color.rgb((int)(r/count),(int)(g/count),(int)(b/count)),hsv);
        hsv[1]=Math.min(.75f,hsv[1]);hsv[2]=.23f;return Color.HSVToColor(hsv);
    }
    private static Bitmap lastArt,background;
    private static Bitmap backdrop(Bitmap art){
        if(background!=null&&lastArt==art)return background;
        lastArt=art;
        Bitmap back=Bitmap.createBitmap(480,210,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(back);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
        RectF panel=new RectF(1,1,479,209);
        p.setColor(accent(art));c.drawRoundRect(panel,23,23,p);
        if(art!=null){
            Bitmap tiny=Bitmap.createScaledBitmap(art,12,12,true);
            p.setXfermode(new PorterDuffXfermode(PorterDuff.Mode.SRC_ATOP));
            p.setAlpha(124);c.drawBitmap(tiny,null,panel,p);p.setAlpha(255);
            p.setXfermode(null);
        }
        p.setShader(new LinearGradient(0,0,480,210,new int[]{0x89120e1a,0x99161120,0xd4080711},null,Shader.TileMode.CLAMP));
        c.drawRoundRect(panel,23,23,p);p.setShader(null);
        p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(1.5f);p.setColor(0x44ffffff);
        c.drawRoundRect(panel,23,23,p);
        return background=back;
    }

    static RemoteViews expanded(Context context,Bitmap art,String title,String artist,String device,boolean playing,long pos,long duration,
                                PendingIntent previous,PendingIntent toggle,PendingIntent next,PendingIntent stop){
        RemoteViews view=new RemoteViews(context.getPackageName(),R.layout.music_notification);
        Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        view.setImageViewBitmap(R.id.notification_background,backdrop(art));
        if(art!=null)view.setImageViewBitmap(R.id.notification_cover,art);
        else view.setImageViewResource(R.id.notification_cover,R.mipmap.arctic_hood);
        view.setTextViewText(R.id.notification_title,title);
        view.setTextViewText(R.id.notification_artist,artist);
        view.setTextViewText(R.id.notification_device,device);
        view.setImageViewResource(R.id.notification_play,playing?R.drawable.ah_pause:R.drawable.ah_play);
        view.setOnClickPendingIntent(R.id.notification_previous,previous);
        view.setOnClickPendingIntent(R.id.notification_play,toggle);
        view.setOnClickPendingIntent(R.id.notification_next,next);
        view.setOnClickPendingIntent(R.id.notification_close,stop);
        Bitmap wave=Bitmap.createBitmap(720,32,Bitmap.Config.ARGB_8888);
        Canvas wc=new Canvas(wave);p.setStrokeWidth(3);p.setStyle(Paint.Style.STROKE);
        double fraction=duration>0?Math.min(1,Math.max(0,pos/(double)duration)):0;
        for(int i=0;i<2;i++){
            wc.save();wc.clipRect(i==0?0:(float)(720*fraction),0,i==0?(float)(720*fraction):720,32);
            p.setColor(i==0?Color.WHITE:0x55ffffff);
            Path path=new Path();
            for(int x=0;x<=720;x+=3){
                float y=i==0?16+(float)(Math.sin((x-720*fraction)*.08)*6):16;
                if(x==0)path.moveTo(x,y);else path.lineTo(x,y);
            }
            wc.drawPath(path,p);wc.restore();
        }
        p.setStyle(Paint.Style.FILL);p.setColor(Color.WHITE);wc.drawCircle((float)(720*fraction),16,5,p);
        view.setImageViewBitmap(R.id.notification_wave,wave);
        view.setTextViewText(R.id.notification_time,format(pos)+"   /   "+format(duration));
        return view;
    }
    private static String format(long ms){long s=Math.max(0,ms)/1000;return s/60+":"+String.format(java.util.Locale.ROOT,"%02d",s%60);}
}
