using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Momo {
    internal static class Win {
        [StructLayout(LayoutKind.Sequential)] internal struct RawDevice {
            public ushort page,usage; public uint flags; public IntPtr hwnd;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct Info {
            public int size, flags; public IntPtr cursor; public Point position;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct BitmapHeader {
            public int size,width,height; public ushort planes,bpp;
            public int compression,bytes,xppm,yppm,used,important;
        }
        [StructLayout(LayoutKind.Sequential,Pack=1)] internal struct Blend { public byte op,flags,alpha,format; }
        [DllImport("user32.dll")] internal static extern bool GetCursorInfo(ref Info info);
        [DllImport("user32.dll")] internal static extern IntPtr LoadCursor(IntPtr instance,IntPtr id);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr h,int flags);
        [DllImport("user32.dll")] internal static extern bool RegisterRawInputDevices(RawDevice[] devices,uint count,uint size);
        [DllImport("user32.dll")] internal static extern uint GetRawInputData(IntPtr h,uint what,IntPtr data,ref uint n,uint header);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int command);
        [DllImport("user32.dll")] internal static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,ref Point pos,ref Size size,IntPtr src,ref Point start,uint key,ref Blend blend,int flags);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapHeader header,int usage,out IntPtr bits,IntPtr section,int offset);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point p,int flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
        [DllImport("user32.dll")] internal static extern int GetDpiForWindow(IntPtr h);
        public static float Scale(Point p){
            uint x,y;
            try { if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0) return x/96f; } catch(EntryPointNotFoundException){}
            return 1;
        }
        public static bool Held(int k){return GetAsyncKeyState(k)<0;}
    }

    // Only register the mouse usage, with no hooks and without suppressing ordinary mouse messages.
    sealed class MouseEvents : NativeWindow,IDisposable {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint mod,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
        public Action<int,int> Button;
        public Action ToggleCursor,LocationChanged,StackChanged;
        public bool HasShortcut {get;private set;}
        public void EnableShortcut(){
            // Ctrl+Alt+M, without auto-repeat. No global keyboard hook.
            HasShortcut=RegisterHotKey(Handle,101,0x4003,0x4D);
        }
        public readonly bool Enabled;
        IntPtr mem;
        readonly uint header=(uint)(8+2*IntPtr.Size);
        public MouseEvents() {
            CreateHandle(new CreateParams{Parent=new IntPtr(-3),Caption="Momo.Mouse"});
            mem=Marshal.AllocHGlobal(128);
            var d=new Win.RawDevice{page=1,usage=2,flags=0x100,hwnd=Handle};
            Enabled=Win.RegisterRawInputDevices(new[]{d},1,(uint)Marshal.SizeOf(d));
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==Stacking.Wake){
                if(StackChanged!=null)StackChanged();
                return;
            }
            if(m.Msg==0x0312 && m.WParam.ToInt32()==101 && HasShortcut && ToggleCursor!=null){
                ToggleCursor();return;
            }
            if(m.Msg==0xFF && mem!=IntPtr.Zero && Button!=null){
                uint size=128;
                uint actual=Win.GetRawInputData(m.LParam,0x10000003,mem,ref size,header);
                if(actual<=128 && actual>=header+8 && Marshal.ReadInt32(mem)==0){
                    int flags=Marshal.ReadInt16(mem,(int)header+4);
                    if(flags!=0)Button(flags,Marshal.ReadInt16(mem,(int)header+6));
                    if(LocationChanged!=null)LocationChanged();
                }
            }
            base.WndProc(ref m);
        }
        public void Dispose(){
            if(HasShortcut)UnregisterHotKey(Handle,101);
            var d=new Win.RawDevice{page=1,usage=2,flags=1};
            if(Enabled) Win.RegisterRawInputDevices(new[]{d},1,(uint)Marshal.SizeOf(d));
            DestroyHandle(); Marshal.FreeHGlobal(mem);mem=IntPtr.Zero;
        }
    }

    // A top-down DIB is shared with GDI+. Reallocate only on actual size changes.
    class Layer : Form {
        readonly bool through;
        [StructLayout(LayoutKind.Sequential)]
        struct CursorBitmap {
            public int isIcon,x,y;
            public IntPtr mask,color;
        }
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref CursorBitmap info);
        [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int width,int height,uint planes,uint bits,byte[] data);
        IntPtr dc,dib,previous,mask;
        Bitmap bitmap;
        Graphics canvas;
        bool shown;
        public Layer(bool pass) {
            through=pass;
            FormBorderStyle=FormBorderStyle.None; AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual; ShowInTaskbar=false; TopMost=true;
            Text=pass?"墨墨 · 鼠标伙伴":"墨墨 · 毛线球";
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {var cp=base.CreateParams;cp.ExStyle|=0x80000|0x08000000|0x80|(through?0x20:0);return cp;}
        }
        protected override void WndProc(ref Message m){
            if(through && m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            base.WndProc(ref m);
        }
        void Free(){
            if(dc==IntPtr.Zero)return;
            if(canvas!=null)canvas.Dispose(); if(bitmap!=null)bitmap.Dispose();
            Win.SelectObject(dc,previous);Win.DeleteObject(dib);Win.DeleteDC(dc);dc=IntPtr.Zero;
            if(mask!=IntPtr.Zero){Win.DeleteObject(mask);mask=IntPtr.Zero;}
            bitmap=null;canvas=null;
        }
        protected override void Dispose(bool disposing){ if(disposing) Free();base.Dispose(disposing); }
        public Graphics Begin(int w,int h) {
            if(bitmap==null||w!=bitmap.Width||h!=bitmap.Height){
                Free();
                var header=new Win.BitmapHeader{size=40,width=w,height=-h,planes=1,bpp=32};
                IntPtr bits;
                dc=Win.CreateCompatibleDC(IntPtr.Zero); dib=Win.CreateDIBSection(dc,ref header,0,out bits,IntPtr.Zero,0);
                previous=Win.SelectObject(dc,dib);
                bitmap=new Bitmap(w,h,w*4,PixelFormat.Format32bppPArgb,bits);
                canvas=Graphics.FromImage(bitmap);
                Ink.Set(canvas);
            }
            canvas.ResetTransform(); canvas.Clear(Color.Transparent);return canvas;
        }
        // Hand off this exact premultiplied frame and the user's true hot spot.
        // CreateIconIndirect copies the bitmap. No disk frames or screen captures.
        internal IntPtr ExportCursor(Point hot) {
            if(bitmap==null||hot.X<0||hot.Y<0||hot.X>=bitmap.Width||hot.Y>=bitmap.Height)return IntPtr.Zero;
            if(mask==IntPtr.Zero){
                int bytes=((bitmap.Width+15)/16)*2*bitmap.Height;
                mask=CreateBitmap(bitmap.Width,bitmap.Height,1,1,new byte[bytes]);
                if(mask==IntPtr.Zero)return IntPtr.Zero;
            }
            canvas.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            var info=new CursorBitmap{x=hot.X,y=hot.Y,mask=mask,color=dib};
            Win.SelectObject(dc,previous);
            try{return CreateIconIndirect(ref info);}
            finally{Win.SelectObject(dc,dib);}
        }
        public bool Present(int x,int y,byte opacity=255){
            canvas.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            var pos=new Point(x,y);var size=bitmap.Size;var start=Point.Empty;
            var blend=new Win.Blend{alpha=opacity,format=1};
            if(!IsHandleCreated){ Location=pos;ClientSize=size; CreateHandle(); }
            bool ok=Win.UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref start,0,ref blend,2);
            if(!shown){Win.ShowWindow(Handle,8);shown=true;Raise();}
            return ok;
        }
        public void MoveOnly(int x,int y){
            if(shown)Win.SetWindowPos(Handle,IntPtr.Zero,x,y,0,0,0x15);
        }
        public void Raise(){if(shown){
            if(WindowState==FormWindowState.Minimized)Win.ShowWindow(Handle,4);
            // TOPMOST, no activation or owner reordering. Recover after Show Desktop.
            Win.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x253);
        }}
        public void Conceal(){if(shown){Win.ShowWindow(Handle,0);shown=false;}}
    }

    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        void EnumAudioEndpoints();
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        [PreserveSig] int Activate(ref Guid iid,int flags,IntPtr parm,[MarshalAs(UnmanagedType.IUnknown)]out object result);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpoint {
        void RegisterControlChangeNotify();void UnregisterControlChangeNotify();void GetChannelCount();
        void SetMasterVolumeLevel();void SetMasterVolumeLevelScalar();void GetMasterVolumeLevel();
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        void SetChannelVolumeLevel();void SetChannelVolumeLevelScalar();void GetChannelVolumeLevel();void GetChannelVolumeLevelScalar();void SetMute();
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    // Only the default playback endpoint's level and mute state are read.
    sealed class Volume : IDisposable {
        IDevices devices; IEndpoint endpoint;
        double next,reopen;
        float last=-1;bool muted;
        public bool Available{get{return endpoint!=null && last>=0;}}
        static void Drop(object o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
        void Connect(){
            if(devices==null)devices=(IDevices)new DeviceEnumerator();
            IDevice d=null;object e=null;
            try {
                if(devices.GetDefaultAudioEndpoint(0,1,out d)<0)return;
                Guid iid=typeof(IEndpoint).GUID;
                if(d.Activate(ref iid,23,IntPtr.Zero,out e)>=0) {
                    var fresh=(IEndpoint)e;
                    Drop(endpoint);endpoint=fresh;
                }
            } finally{Drop(d);}
        }
        public bool Changed(double now) {
            if(now<next)return false;
            next=now+.16;
            try {
                if(now>=reopen){reopen=now+4;Connect();}
                if(endpoint==null)return false;
                float v; bool m;
                if(endpoint.GetMasterVolumeLevelScalar(out v)<0||endpoint.GetMute(out m)<0){
                    Drop(endpoint);endpoint=null;last=-1;reopen=now+.6;return false;
                }
                bool delta=last>=0 && (Math.Abs(v-last)>.0001||m!=muted);
                last=v;muted=m;return delta;
            } catch(COMException){Dispose();reopen=now+5;return false;}
            catch(InvalidCastException){Dispose();reopen=now+5;return false;}
        }
        public void Dispose(){Drop(endpoint);Drop(devices);devices=null;endpoint=null;last=-1;}
    }
}
