using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace Momo {
    // No cursor resources or registry values are replaced. The system still selects
    // the native cursor for hit testing; only its on-screen image is suppressed.
    internal sealed class CursorVisibility : IDisposable {
        [DllImport("Magnification.dll")] static extern bool MagInitialize();
        [DllImport("Magnification.dll")] static extern bool MagShowSystemCursor(bool show);
        [DllImport("Magnification.dll")] static extern bool MagUninitialize();

        readonly object sync=new object();
        readonly Timer watchdog;
        bool initialized,hidden,closed;
        int lastFrame;
        public CursorVisibility(){watchdog=new Timer(Check,null,250,250);}
        public void Restore(){
            lock(sync){
                if(hidden && MagShowSystemCursor(true))hidden=false;
            }
        }
        void Check(object unused) {
            lock(sync) {
                if(!closed && hidden && unchecked(Environment.TickCount-lastFrame)>950) Restore();
            }
        }
        // Called only after a successful UpdateLayeredWindow. A failed desktop
        // redraw must never leave the user without a working pointer.
        public bool AfterFrame(){
            lock(sync){
                if(closed)return false;
                lastFrame=Environment.TickCount;
                if(hidden)return true;
                try {
                    if(!initialized)initialized=MagInitialize();
                    if(initialized)hidden=MagShowSystemCursor(false);
                    return hidden;
                } catch(DllNotFoundException){return false;}
                  catch(EntryPointNotFoundException){return false;}
                  catch(BadImageFormatException){return false;}
            }
        }
        public void Dispose(){
            lock(sync){
                if(closed)return;
                closed=true;
                watchdog.Dispose();
                Restore();
                if(initialized)MagUninitialize();
                initialized=false;
            }
        }
    }

    // The point of contact is always in physical monitor coordinates. Animation,
    // window-edge adjustments and a grabbed toy move the body but not the point.
    internal struct PointerFrame {
        public Point Origin,Hotspot,Feet;
        public Size Size;
        
        public static PointerFrame Layout(Point mouse,Rectangle screen,float height,float dpi,
            PointF feet,bool meow){
            // Ease into the screen margins instead of jumping to the other side
            // of the pointer as it crosses the title bar or a monitor boundary.
            float half=height*.46f,top=height*(meow?1.31f:.94f);
            int cx=(int)Math.Round(Math.Max(screen.Left+half,Math.Min(screen.Right-half,feet.X)));
            int cy=(int)Math.Round(Math.Max(screen.Top+top,Math.Min(screen.Bottom-height*.06f,feet.Y)));
            int r=(int)Math.Ceiling(height*1.02),up=(int)Math.Ceiling(height*1.46);
            int margin=(int)Math.Ceiling(dpi*6);
            int left=Math.Min(cx-r,mouse.X-margin),right=Math.Max(cx+r,mouse.X+margin+1);
            int y0=Math.Min(cy-up,mouse.Y-margin),bottom=Math.Max(cy+(int)Math.Ceiling(height*.37),mouse.Y+margin+1);
            return new PointerFrame{
                Origin=new Point(left,y0), Size=new Size(right-left,bottom-y0),
                Hotspot=new Point(mouse.X-left,mouse.Y-y0),Feet=new Point(cx-left,cy-y0)
            };
        }
        public static void Crosshair(Graphics g,float x,float y,float zoom){
            using(var white=new Pen(Color.White,3*zoom))using(var ink=new Pen(Ink.Dark,1.35f*zoom)){
                foreach(var pen in new[]{white,ink})foreach(int dir in new[]{-1,1}){
                    g.DrawLine(pen,x+3*zoom*dir,y,x+9*zoom*dir,y);
                    g.DrawLine(pen,x,y+3*zoom*dir,x,y+9*zoom*dir);
                }
            }
            Ink.Oval(g,Color.White,x,y,1.65*zoom,1.65*zoom);
            Ink.Oval(g,Ink.Dark,x,y,.85*zoom,.85*zoom);
        }
        public static void Mark(Graphics g,float x,float y,float zoom,double sincePress=1) {
            if(sincePress>=0 && sincePress<.18){
                float u=(float)(sincePress/.18);
                float radius=zoom*(3+7*u);
                using(var halo=new Pen(Color.FromArgb((int)(200*(1-u)),224,147,21),1.25f*zoom))
                    g.DrawEllipse(halo,x-radius,y-radius,2*radius,2*radius);
            }
            Ink.Oval(g,Color.White,x,y,3.05*zoom,3.05*zoom);
            Ink.Oval(g,Ink.Dark,x,y,2.38*zoom,2.38*zoom);
            Ink.Oval(g,Ink.Gold,x,y,1.32*zoom,1.32*zoom);
        }
    }
}
