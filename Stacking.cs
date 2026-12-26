using System;
using System.Drawing;
using System.Runtime.InteropServices;


namespace Momo {
    // Inspect only the windows ahead of our own. A topmost window is not
    // necessarily first within that group. Check this even with a still mouse.
    internal sealed class Stacking : IDisposable {
        const int GW_HWNDPREV=3, DWMWA_CLOAKED=14, GWL_EXSTYLE=-20;
        const int WS_EX_LAYERED=0x80000, WS_EX_TOPMOST=8;
        const int LWA_ALPHA=2;
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int left,top,right,bottom; }
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,int cmd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr hwnd,out uint key,out byte alpha,out int flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int value,int size);
        [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr hwnd,IntPtr region);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
        [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r,int x,int y);
        // These events are just wakeups. No injection, UI inspection or focus change.
        delegate void WindowEvent(IntPtr hook,uint kind,IntPtr target,int obj,int child,uint tid,uint when);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,
            IntPtr module,WindowEvent proc,uint process,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
        readonly WindowEvent onChange;
        readonly IntPtr[] hooks=new IntPtr[3];
        IntPtr notify,prevTarget;
        bool posted;
        const uint SkipOwnProcess=2;
        public const int Wake=0x8000+414;
        public Stacking(){onChange=Changed;}
        public void Start(IntPtr dest){
            notify=dest;
            // Foreground, menu open/close, top-level window show/hide.
            hooks[0]=SetWinEventHook(3,3,IntPtr.Zero,onChange,0,0,SkipOwnProcess);
            hooks[1]=SetWinEventHook(4,7,IntPtr.Zero,onChange,0,0,SkipOwnProcess);
            hooks[2]=SetWinEventHook(0x8002,0x8003,IntPtr.Zero,onChange,0,0,SkipOwnProcess);
        }
        void Changed(IntPtr hook,uint kind,IntPtr target,int obj,int child,uint tid,uint when){
            if(posted||notify==IntPtr.Zero||target==IntPtr.Zero)return;
            if(kind>=0x8000&&(obj!=0||child!=0||Win.GetAncestor(target,2)!=target))return;
            posted=PostMessage(notify,Wake,IntPtr.Zero,IntPtr.Zero);
        }
        public void Acknowledge(){posted=false;}
        public void Dispose(){
            notify=IntPtr.Zero;
            for(int i=0;i<hooks.Length;i++)if(hooks[i]!=IntPtr.Zero){
                UnhookWinEvent(hooks[i]);hooks[i]=IntPtr.Zero;
            }
            GC.KeepAlive(onChange);
        }
        public void Enter(Layer layer,IntPtr hit){
            if(prevTarget==hit)return;
            prevTarget=hit;
            layer.Raise();
        }
        static bool Cloaked(IntPtr h){
            int value;return DwmGetWindowAttribute(h,DWMWA_CLOAKED,out value,4)==0 && value!=0;
        }
        static bool InRegion(IntPtr w,int x,int y){
            IntPtr r=CreateRectRgn(0,0,1,1);
            if(r==IntPtr.Zero)return true;
            try { return GetWindowRgn(w,r)==0 || PtInRegion(r,x,y); }
            finally {Win.DeleteObject(r);}
        }
        static bool Covers(IntPtr h,Point p,Point middle){
            Bounds b;
            if(!IsWindowVisible(h)||IsIconic(h)||!GetWindowRect(h,out b))return false;
            var rect=Rectangle.FromLTRB(b.left,b.top,b.right,b.bottom);
            if((!rect.Contains(p)&&!rect.Contains(middle))||Cloaked(h))return false;
            if((GetWindowLong(h,GWL_EXSTYLE)&WS_EX_LAYERED)!=0){
                uint key;byte alpha;int flags;
                if(GetLayeredWindowAttributes(h,out key,out alpha,out flags)&&(flags&LWA_ALPHA)!=0&&alpha==0)return false;
            }
            return rect.Contains(p)&&InRegion(h,p.X-b.left,p.Y-b.top)
                ||rect.Contains(middle)&&InRegion(h,middle.X-b.left,middle.Y-b.top);
        }
        internal static IntPtr Above(IntPtr h,Point hot,Point center){
            IntPtr p=h;
            for(int n=0;n<128;n++){
                IntPtr q=GetWindow(p,GW_HWNDPREV);
                if(q==IntPtr.Zero||q==p||q==h)break;
                if(Covers(q,hot,center))return q;
                p=q;
            }
            return IntPtr.Zero;
        }
        public bool Front(Layer overlay,Point hot,Point center){
            IntPtr h=overlay.Handle;
            if(!IsWindowVisible(h)||IsIconic(h)||(GetWindowLong(h,GWL_EXSTYLE)&WS_EX_TOPMOST)==0){
                overlay.Raise();
                if(!IsWindowVisible(h)||IsIconic(h))return false;
            }
            if(Cloaked(h))return false;
            // Class names (including tray or Start hosts) are not evidence of
            // occlusion. Always try to keep the same animation HWND in front.
            if(Above(h,hot,center)==IntPtr.Zero)return true;
            overlay.Raise();
            return Above(h,hot,center)==IntPtr.Zero;
        }
    }
}
