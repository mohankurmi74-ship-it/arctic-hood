import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.*;
import javax.imageio.ImageIO;
import java.nio.file.*;

class PackTrail {
    static final int COUNT=576;
    public static void main(String[] args)throws Exception{
        ImageIO.setUseCache(false);
        File dest=new File("app/src/main/assets/trail.bin");
        File temp=new File("build/trail.new");
        try(RandomAccessFile avi=new RandomAccessFile("../Assets/AmberTrail.avi","r");
            DataOutputStream pack=new DataOutputStream(new BufferedOutputStream(new FileOutputStream(temp)))){
            long index=avi.length()-COUNT*16;
            for(int i=0;i<COUNT;i++){
                avi.seek(index+16*i+8);
                int offset=Integer.reverseBytes(avi.readInt())+228;
                byte[] jpeg=new byte[Integer.reverseBytes(avi.readInt())];
                avi.seek(offset);avi.readFully(jpeg);
                BufferedImage src=ImageIO.read(new ByteArrayInputStream(jpeg));
                BufferedImage scaled=new BufferedImage(576,324,BufferedImage.TYPE_INT_RGB);
                Graphics2D g=scaled.createGraphics();
                g.setRenderingHint(RenderingHints.KEY_INTERPOLATION,RenderingHints.VALUE_INTERPOLATION_BILINEAR);
                g.drawImage(src,0,0,576,324,null);g.dispose();
                ByteArrayOutputStream out=new ByteArrayOutputStream();
                ImageIO.write(scaled,"jpg",out);
                pack.writeInt(out.size());out.writeTo(pack);
            }
        }
        Files.move(temp.toPath(),dest.toPath(),StandardCopyOption.REPLACE_EXISTING);
        System.out.println(COUNT+" frames, "+dest.length()+" bytes");
    }
}
