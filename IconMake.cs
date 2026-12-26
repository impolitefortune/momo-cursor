using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using Momo;
class IconMake {
 public static void Draw(Graphics g,float x,float y,float size) {
   GraphicsState s=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/64,size/64);
   using(var path=new GraphicsPath()) {
     path.AddBezier(4,33,4,23,3,5,8,4);
     path.AddBezier(8,4,12,3,19,12,23,15);
     path.AddBezier(23,15,29,14,35,14,41,15);
     path.AddBezier(41,15,48,9,54,2,57,4);
     path.AddBezier(57,4,61,7,60,25,60,34);
     path.AddBezier(60,34,63,52,49,60,32,60);
     path.AddBezier(32,60,12,60,1,50,4,33);
     path.CloseFigure();
     using(var pen=new Pen(Color.White,4){LineJoin=LineJoin.Round})g.DrawPath(pen,path);
     using(var b=new SolidBrush(Color.FromArgb(11,14,16)))g.FillPath(b,path);
   }
   foreach(int i in new[]{20,44}){
     Ink.Oval(g,Ink.Gold,i,35,9,9.5); Ink.Oval(g,Ink.Dark,i+1,35,6.1,6.7);Ink.Oval(g,Color.White,i-1,32,1.7,1.7);
   }
   Ink.Oval(g,Color.FromArgb(250,148,114),32,43,2.5,2);
   g.Restore(s);
 }
 public static void Main(){
   int[] sizes={16,24,32,48,64,128,256};
   using(var f=new BinaryWriter(File.Create("Momo.ico"))){
     f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
     int offset=6+sizes.Length*16;
     foreach(int n in sizes) {
       using(var b=new Bitmap(n,n))using(var g=Graphics.FromImage(b))using(var mem=new MemoryStream()){
         Ink.Set(g);Draw(g,0,0,n);b.Save(mem,ImageFormat.Png);
         f.Write((byte)n);f.Write((byte)n);f.Write((short)0);f.Write((short)1);f.Write((short)32);
         f.Write((int)mem.Length);f.Write(offset);
         long pos=f.BaseStream.Position; f.BaseStream.Position=offset;f.Write(mem.ToArray());offset+=(int)mem.Length;
         f.BaseStream.Position=pos;
       }
     }
   }
 }
}
