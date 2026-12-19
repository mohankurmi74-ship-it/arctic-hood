// Offline renderer for the silent, seamless Amber Trail video. Run tools/RenderWalk.ps1 with Windows PowerShell.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;

public class RenderWalk
{
    const int W=1152,H=648,F=680, N=576;
    const double SunX=-.077,SunY=.225;
    static int[] sky=new int[W*H];
    int[] rgb=new int[W*H];
    float[] depth=new float[W*H];
    double cx,cy,horizon,travel;
    Random rng;
    static double Sat(double t){return t<0?0:t>1?1:t;}
    static int Rgb(double r,double g,double b){return ((int)Math.Min(255,Math.Max(0,r))<<16)|((int)Math.Min(255,Math.Max(0,g))<<8)|(int)Math.Min(255,Math.Max(0,b));}
    static int Mix(int a,int b,double t){return Rgb((a>>16)*(1-t)+(b>>16)*t,((a>>8)&255)*(1-t)+((b>>8)&255)*t,(a&255)*(1-t)+(b&255)*t);}
    static int Light(int a,double t){return Rgb((a>>16)*t,((a>>8)&255)*t,(a&255)*t);}
    static int Glow(int a,double t){return Rgb((a>>16)+t,((a>>8)&255)+t*.55,(a&255)+t*.24);}
    static double Hash(int x,int y){
        uint v=unchecked((uint)(x*374761393+y*668265263)); v=(v^(v>>13))*1274126177u;
        return ((v^(v>>16))&65535)/65535.0;
    }
    static double Noise(double x,double y){
        int i=(int)Math.Floor(x),j=(int)Math.Floor(y);x-=i;y-=j;
        x*=x*(3-2*x);y*=y*(3-2*y);
        return ((1-x)*Hash(i,j)+x*Hash(i+1,j))*(1-y)+((1-x)*Hash(i,j+1)+x*Hash(i+1,j+1))*y;
    }
    static void Sky(){
        for(int i=0;i<W;i++)for(int j=0;j<H;j++){
            double x=(i-W*.5)/F,y=(H*.47-j)/F;
            double d=Math.Sqrt((x-SunX)*(x-SunX)+(y-SunY)*(y-SunY));
            int c=Mix(0xffb56b,0x763c63,Sat(y*1.9));
            double cloud=Noise(x*4,y*20+x*4)*.56+Noise(x*13,y*54+x*10)*.27+Noise(x*35,y*120)*.17;
            c=Mix(c,0xffbd8c,Sat((cloud-.32)*2.2));
            c=Glow(c,130*Math.Exp(-d*5));
            if(Math.Abs(x-SunX)<.044&&Math.Abs(y-SunY)<.044)c=0xfffee2;
            double u=Math.Floor(i/4.0)*4/F-W*.5/F;
            for(int k=0;k<3;k++){
                double ridge=.03+(.37-.078*k)*Math.Max(0,1-Math.Abs(u-.39+k*.075)*2.8)+.21*Math.Max(0,1-Math.Abs(u+.68)*3.9);
                ridge+=.10*Noise(u*14,10+k)+.036*Noise(u*60,52+k)-k*.018;
                if(y<Math.Floor(ridge*145)/145){
                    double light=Noise(u*16+y*10,5+k)*.55+Noise(Math.Floor(i/4.0)*.19,Math.Floor(j/4.0)*.19)*.27+(ridge-y)*.27;
                    int baseColor=k==0?0x964f5c:k==1?0x65384c:0x39293e;
                    c=Mix(baseColor,0xff9c58,light*.48);
                    if(ridge>.29+.08*light&&y>.27+light*.095&&k==0)c=Mix(0xffd3ad,0x95677c,light);
                }
            }
            sky[j*W+i]=Glow(c,95*Math.Exp(-d*6));
        }
    }
    void Span(int row,int a,int b,float z,int color){
        if(row<0||row>=H||a>=W||b<=0)return;
        int end=row*W+Math.Min(W,b);
        for(int p=row*W+Math.Max(0,a);p<end;p++)if(z<depth[p]){depth[p]=z;rgb[p]=color;}
    }
    int X(double x,double z){return (int)Math.Round(W*.5+(x-cx)*F/z);}
    int Y(double y,double z){return (int)Math.Round(horizon+(cy-y)*F/z);}
    void Box(double x,double y,double z,double w,double h,double l,int color){
        double far=z+l;
        if(far<.3||z>52||Math.Abs(x-cx)>far*.88+w)return;
        z=Math.Max(z,.3);
        int a=X(x,z),b=X(x+w,z),top=Y(y+h,z),bot=Y(y,z);
        double fog=Sat((z-4)/55);
        color=Mix(color,0x593942,Sat((z-43)/8));
        int front=Mix(color,0xc47761,fog*.83);
        for(int j=Math.Max(0,top);j<Math.Min(H,bot);j++)Span(j,a,b,(float)z,front);
        double sy=y+h<cy?y+h:y;
        int yy=Y(sy,z),yy2=Y(sy,far);
        int lid=Mix(sy<cy?Glow(Light(color,1.34),17):Light(color,.64),0xd98969,fog*.84);
        if(y>cy||y+h<cy)for(int j=Math.Max(0,Math.Min(yy,yy2));j<Math.Min(H,Math.Max(yy,yy2));j++){
            double dz=Math.Max(z,Math.Min(far,(cy-sy)*F/(j+.5-horizon)));
            Span(j,X(x,dz),X(x+w,dz),(float)dz,lid);
        }
        if(x<=cx&&x+w>=cx)return;
        double side=x>cx?x:x+w;
        int xa=X(side,z),xb=X(side,far);
        int shade=Mix(x>cx?Glow(Light(color,1.18),10):Light(color,.72),0xbc7161,fog*.83);
        for(int i=Math.Max(0,Math.Min(xa,xb));i<Math.Min(W,Math.Max(xa,xb));i++){
            double dz=Math.Max(z,Math.Min(far,(side-cx)*F/(i+.5-W*.5)));
            int end=Math.Min(H,Y(y,dz));
            for(int j=Math.Max(0,Y(y+h,dz));j<end;j++){int p=j*W+i;if(depth[p]>dz){depth[p]=(float)dz;rgb[p]=shade;}}
        }
    }
    void Pine(double x,double y,double z,double s){
        Box(x-.21*s,y,z,.42*s,6.1*s,.42*s,0x361f2b);
        int tint=Mix(0x112129,0x28342d,rng.NextDouble());
        for(int k=0;k<6;k++){
            int r=new[]{3,2,3,1,2,0}[k];
            double cell=.46*s;
            for(int i=-r;i<=r;i++)for(int j=-r;j<=r;j++){
                double n=rng.NextDouble();
                if(Math.Abs(i)+Math.Abs(j)>r+1||n<.065&&r>0)continue;
                int leaf=Light(tint,.64+.7*n);
                if(i<0&&j>=0&&n>.55) leaf=Glow(leaf,30);
                Box(x+(i-.5)*cell,y+(1.8+k*.87)*s,z+j*cell,cell,(.58+n*.39)*s,cell,leaf);
            }
        }
    }
    void World(){
        for(int q=(int)travel-3;q<travel+52;q++){
            int tile=(q+72)%36;
            double z=q-travel;
            foreach(int side in new int[]{-1,1}){
                rng=new Random(711+tile*83+side*37);
                for(int b=0;b<13;b++){
                    double x=side>0?3+b:-4-b;
                    double level=.15+Math.Floor(Noise(b*.24,Math.Cos(tile*Math.PI/18)*1.5+side*5)*b*.46)*.75;
                    if(side<0&&b>1&&tile>4&&tile<28)continue;
                    Box(x,level-2.5,z,1,2.5,1,Light(0x323a24,.65+.45*rng.NextDouble()));
                    if(b==0||b==1){
                        for(int f=0;f<9;f++){
                            double fx=x+rng.NextDouble(),fz=z+rng.NextDouble(),size=rng.NextDouble();
                            Box(fx,level,fz,.075,.11+size*.28,.08,size>.5?0x455227:0x677337);
                            if(size>.929)Box(fx-.04,level+.35,fz,.16,.12,.14,f%2==0?0xe69549:0xe8b9a3);
                        }
                    }
                    if(b>0&&tile%3==0&&b%3==1&&(side>0||b>1||tile%12==0)&&rng.NextDouble()<.71)
                        Pine(x+.5,level,z,.55+.86*rng.NextDouble());
                }
                if((tile+(side==1?0:6))%12==0){
                    double px=side*2.88;
                    Box(px-.14,0,z,.28,1.15,.28,0x38222a);
                    Box(px-.24,1.13,z-.1,.48,.09,.48,0x271924);
                    Box(px-.15,1.22,z,.30,.40,.30,0xffe68e);
                    Box(px-.23,1.62,z-.08,.46,.12,.46,0x402432);
                    Box(px-.11,1.74,z+.04,.22,.10,.22,0x37232b);
                }
            }
        }
    }
    void Paint(int frame){
        double sec=frame/24.0;
        travel=sec*1.5;
        cx=.065*Math.Sin(sec*Math.PI*1.75);
        cy=1.65+.028*Math.Sin(sec*Math.PI*3.5);
        horizon=H*.47+2*Math.Sin(sec*Math.PI*.5);
        for(int p=0;p<rgb.Length;p++){depth[p]=1000;rgb[p]=sky[Math.Max(0,Math.Min(H-1,p/W-(int)Math.Round(horizon-H*.47)))*W+p%W];}
        World();
        for(int j=0;j<H;j++)for(int i=0;i<W;i++){
            int p=j*W+i;
            double u=(i-W*.5)/F,v=(j-horizon)/F;
            double dist=(u-SunX)*(u-SunX)+(v+SunY)*(v+SunY);
            rgb[p]=Glow(rgb[p],88*Math.Exp(-dist*22)+46*Math.Exp(-dist*4));
            if(v<=0)continue;
            double z=cy/v,x=cx+u*z;
            if(z>=depth[p])continue;
            if(z>51){rgb[p]=0x9c6054;continue;}
            double wz=z+travel;
            int tx=(int)Math.Floor(x),tz=(int)Math.Floor(wz),ty=(tz+72)%36;
            double fx=x-tx,fz=wz-tz;
            double speckle=Hash((int)Math.Floor(x*16),(int)Math.Floor((wz%36)*16));
            int reflection=rgb[Math.Max(0,(int)(horizon-v*F+speckle*5))*W+i];
            double light=Math.Exp(-Math.Abs(u-SunX)*10);
            if(Math.Abs(x)>3){
                rgb[p]=Glow(Mix(0x613952,reflection,.5),light*(35+speckle*80));
                continue;
            }
            double sun=light*(.6+.4*speckle);
            double wet=Hash(tx,ty);
            int tile=Mix(0x382736,0x805054,wet*.62);
            tile=Light(tile,.82+.19*speckle);
            tile=Mix(tile,reflection,.17+.17*wet);
            double lamp=Math.Abs(((wz+(x>0?0:6)+6)%12)-6);
            tile=Glow(tile,144*sun+110*Math.Exp(-lamp*lamp*.72-(3-Math.Abs(x))*.9));
            if(fx<.014||fz<.018)tile=Light(tile,.38);
            else if(fx<.024||fz<.036)tile=Glow(tile,10+44*sun);
            rgb[p]=Mix(tile,0x9c6054,Sat((z-14)/37));
        }
        for(int q=-1;q<24;q++){
            double z=q-travel%12+.15;
            if(z<1||q%6!=0)continue;
            double x=q%12==0?2.88:-2.88;
            int px=X(x,z),py=Y(1.42,z),r=(int)(F*.95/z);
            for(int j=Math.Max(0,py-r);j<Math.Min(H,py+r);j++)for(int i=Math.Max(0,px-r);i<Math.Min(W,px+r);i++){
                double d=((i-px)*(i-px)+(j-py)*(j-py))/(double)(r*r);
                rgb[j*W+i]=Glow(rgb[j*W+i],130*Math.Exp(-d*8));
            }
        }
        for(int j=0;j<H;j++)for(int i=0;i<W;i++){
            double u=(i-W*.5)/W,v=(j-H*.5)/H;
            int p=j*W+i;
            rgb[p]=Light(rgb[p],1-.72*(u*u+v*v));
        }
    }
    static ImageCodecInfo jpeg=Array.Find(ImageCodecInfo.GetImageEncoders(),c=>c.MimeType=="image/jpeg");
    byte[] Frame(int n){
        Paint(n);
        using(Bitmap bmp=new Bitmap(W,H,PixelFormat.Format32bppRgb))
        using(var stream=new MemoryStream())
        using(var parms=new EncoderParameters(1)){
            BitmapData data=bmp.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,bmp.PixelFormat);
            Marshal.Copy(rgb,0,data.Scan0,rgb.Length);bmp.UnlockBits(data);
            parms.Param[0]=new EncoderParameter(Encoder.Quality,91L);
            bmp.Save(stream,jpeg,parms);
            return stream.ToArray();
        }
    }
    public static void Render(string[] args){
        Sky();
        if(args.Length>1){File.WriteAllBytes(args[0],new RenderWalk().Frame(int.Parse(args[1])));return;}
        using(var w=new BinaryWriter(File.Create(args[0]))){
            Action<string> tag=s=>w.Write(System.Text.Encoding.ASCII.GetBytes(s));
            Action<int[]> ints=values=>{foreach(int a in values)w.Write(a);};
            tag("RIFF");w.Write(0);tag("AVI LIST");w.Write(192);tag("hdrlavih");w.Write(56);
            ints(new[]{41667,W*H*24,0,16,N,0,1,W*H,W,H,0,0,0,0});
            tag("LIST");w.Write(116);tag("strlstrh");w.Write(56);tag("vidsMJPG");
            ints(new[]{0,0,0,1,24,0,N,W*H,-1,0,0,(H<<16)|W});
            tag("strf");w.Write(40);ints(new[]{40,W,H,24*65536+1});tag("MJPG");
            ints(new[]{W*H*3,0,0,0,0});
            tag("LIST");w.Write(0);tag("movi");
            int[] offsets=new int[N],sizes=new int[N];
            for(int start=0;start<N;start+=12){
                var batch=new byte[12][];
                Parallel.For(0,12,new ParallelOptions{MaxDegreeOfParallelism=3},k=>batch[k]=new RenderWalk().Frame(start+k));
                for(int k=0;k<12;k++){
                    offsets[start+k]=(int)w.BaseStream.Position-220;
                    sizes[start+k]=batch[k].Length;tag("00dc");w.Write(batch[k].Length);w.Write(batch[k]);
                    if(batch[k].Length%2!=0)w.Write((byte)0);
                }
                if(start%96==0)Console.WriteLine(start);
            }
            int end=(int)w.BaseStream.Position;
            tag("idx1");w.Write(N*16);
            for(int i=0;i<N;i++){tag("00dc");w.Write(16);w.Write(offsets[i]);w.Write(sizes[i]);}
            w.BaseStream.Position=4;w.Write((int)w.BaseStream.Length-8);
            w.BaseStream.Position=216;w.Write(end-220);
        }
    }
}
