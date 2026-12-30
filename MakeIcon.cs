using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using TVHotkeys;

static class MakeIcon {
    static void Main(string[] args) {
        int[] sizes={16,24,32,48,64,128,256};
        using(var ico=new BinaryWriter(File.Create(args[0]))) {
            ico.Write((short)0);
            ico.Write((short)1);
            ico.Write((short)sizes.Length);
            int offset=6+sizes.Length*16;
            foreach(int size in sizes) using(var bmp=new Bitmap(size,size))
            using(var png=new MemoryStream()) {
                using(var g=Graphics.FromImage(bmp)) Theme.Mark(g,0,0,size);
                bmp.Save(png,ImageFormat.Png);
                ico.Write((byte)size);
                ico.Write((byte)size);
                ico.Write((short)0);
                ico.Write((short)1);
                ico.Write((short)32);
                ico.Write((int)png.Length);
                ico.Write(offset);
                long entry=ico.BaseStream.Position;
                ico.BaseStream.Position=offset;
                png.WriteTo(ico.BaseStream);
                offset+=(int)png.Length;
                ico.BaseStream.Position=entry;
            }
        }
    }
}
