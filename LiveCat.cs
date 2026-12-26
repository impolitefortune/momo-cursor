using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Momo {
    // When Windows composites a flyout above ordinary topmost windows,
    // use the pointer path for the current frame. Only borrow the current
    // standard role. No theme files, registry writes or elevated access.
    internal sealed class LiveCat : IDisposable {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int capacity);
        IntPtr lastHost;
        bool composed;
        // At 150% DPI the tested adapter routed ordinary cursor images through a
        // separate display plane. Above 256px it used desktop composition. This
        // does not change the painted area, hotspot, display settings or scale.
        // The actual composition path is a driver decision.
        internal static Size Surface(Size frame,bool relay){
            if(!relay)return frame;
            const int minimum=272;
            return new Size(Math.Max(minimum,frame.Width),Math.Max(minimum,frame.Height));
        }
        public bool ComposedPanel(IntPtr hwnd){
            if(lastHost==hwnd)return composed;
            lastHost=hwnd;
            var name=new System.Text.StringBuilder(128);
            if(hwnd==IntPtr.Zero || GetClassName(hwnd,name,128)==0)return composed=false;
            // These flyouts were observed above the app visually even when
            // GetWindow reported the opposite. The tray overflow stays animated
            // on our normal HWND; never force it down the alternate path.
            string c=name.ToString();
            return composed=c=="ControlCenterWindow"||c=="Windows.UI.Core.CoreWindow";
        }
        [DllImport("user32.dll")] internal static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")] static extern IntPtr CopyImage(IntPtr h,int type,int width,int height,int flags);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cursor,int role);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SystemParametersInfo(int action,int param,IntPtr data,int flags);
        static readonly int[] Roles={32512,32649,32513,32650,32514,32515,32516,32642,32643,32644,32645,32646,32648};
        int role;
        double nextFrame;
        IntPtr original;
        Process guard;
        EventWaitHandle dirty,ready;
        bool closed;
        public bool Active{get{return role!=0;}}
        static bool Reload(){return SystemParametersInfo(0x57,0,IntPtr.Zero,0);} // SPI_SETCURSORS
        static int Role(IntPtr h){
            if(h!=IntPtr.Zero)foreach(int id in Roles)if(Win.LoadCursor(IntPtr.Zero,new IntPtr(id))==h)return id;
            return 0;
        }
        public bool Present(IntPtr current,Layer source,Point hot,double now,bool active){
            int id=Role(current);
            if(closed||id==0){Restore();return false;}
            if(guard!=null&&guard.HasExited){if(!Restore())return false;Disconnect();}
            if(role!=id && (!Restore()||!GuardReady()))return false;
            if(role==id && now<nextFrame)return true;
            var frame=source.ExportCursor(hot);
            if(frame==IntPtr.Zero)return Active;
            if(role==0){
                original=CopyImage(current,2,0,0,0);
                if(original==IntPtr.Zero){DestroyCursor(frame);return false;}
                dirty.Set();
            }
            // Ownership of the rendered frame passes to Windows. Keep a single
            // copy of the original over the entire sequence, not one per frame.
            if(!SetSystemCursor(frame,id)){
                if(role==0){DestroyCursor(original);original=IntPtr.Zero;dirty.Reset();}
                return Active;
            }
            role=id;nextFrame=now+(active?.023:.064);
            return true;
        }
        public bool Restore(){
            if(!Active)return true;
            bool ok=original!=IntPtr.Zero&&SetSystemCursor(original,role);
            original=IntPtr.Zero;
            if(!ok&&!Reload())return false;
            role=0;nextFrame=0;dirty.Reset();return true;
        }
        // The companion and its cleanup helper are the same portable EXE.
        // Start the helper lazily. A killed process cannot run a finally block.
        bool GuardReady(){
            if(guard!=null)return !guard.HasExited&&ready.WaitOne(0);
            try{
                string id=Guid.NewGuid().ToString("N");
                string key=@"Local\MomoCursor."+id;
                dirty=new EventWaitHandle(false,EventResetMode.ManualReset,key);
                ready=new EventWaitHandle(false,EventResetMode.ManualReset,key+".ready");
                using(var parent=Process.GetCurrentProcess()){
                    var start=new ProcessStartInfo(Application.ExecutablePath,"--cursor-watch "+parent.Id+" "+id);
                    start.UseShellExecute=false;start.CreateNoWindow=true;start.WindowStyle=ProcessWindowStyle.Hidden;
                    guard=Process.Start(start);
                }
                return ready.WaitOne(150)&&!guard.HasExited;
            }catch(System.ComponentModel.Win32Exception){Disconnect();return false;}
             catch(InvalidOperationException){Disconnect();return false;}
        }
        internal static void Watch(string[] args){
            int pid;Guid id;
            if(args.Length!=3||!int.TryParse(args[1],out pid)||!Guid.TryParseExact(args[2],"N",out id))return;
            string key=@"Local\MomoCursor."+id.ToString("N");
            try{
                using(var p=Process.GetProcessById(pid))
                using(var flag=EventWaitHandle.OpenExisting(key))
                using(var started=EventWaitHandle.OpenExisting(key+".ready")){
                    if(!String.Equals(p.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
                    started.Set();
                    p.WaitForExit();
                    if(flag.WaitOne(0))Reload();
                }
            }catch(ArgumentException){}catch(InvalidOperationException){}
             catch(WaitHandleCannotBeOpenedException){}catch(System.ComponentModel.Win32Exception){}
        }
        void Disconnect(){
            if(guard!=null)guard.Dispose();
            if(ready!=null)ready.Dispose();
            if(dirty!=null)dirty.Dispose();
            guard=null;dirty=ready=null;
        }
        public void Dispose(){if(closed)return;closed=true;Restore();Disconnect();}
    }
}
