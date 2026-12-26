using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Media;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

[assembly: AssemblyTitle("墨墨 · 桌面小猫")]
[assembly: AssemblyProduct("Momo")]
[assembly: AssemblyVersion("1.3.4.0")]

namespace Momo {
    internal sealed class Options {
        public bool Orange, Rim=true, Sound=true, Shake=true, Volume=true, Near=true, Wheel=true, Busy=true;
        public bool Replace=true,Dot=true;
        public int Size=56, Rest=18;
        // Offset from the anatomical default in thousandths of displayed height.
        public int HotX,HotY,TurnSpeed=100,Sensitivity=50,Voice=0,Loudness=60;
        public void Sanitize(){
            HotX=Math.Max(-460,Math.Min(460,HotX));HotY=Math.Max(-765,Math.Min(305,HotY));
            TurnSpeed=Math.Max(40,Math.Min(200,TurnSpeed));Sensitivity=Math.Max(0,Math.Min(100,Sensitivity));
            Voice=Math.Max(0,Math.Min(Voices.Files.Length-1,Voice));Loudness=Math.Max(0,Math.Min(100,Loudness));
        }
        public static readonly int[] Sizes={36,44,56,72,92};
        public static readonly int[] Times={8,18,30,60,120};
        public static readonly string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MomoKitty","settings.txt");
        public void Load(){Load(PathName);}
        public void Load(string path){
            try {
                if(!File.Exists(path))return;
                foreach(string row in File.ReadAllLines(path)) {
                    string[] kv=row.Split('=');if(kv.Length!=2)continue;
                    int v; bool b=kv[1]=="1";
                    if(!int.TryParse(kv[1],out v))continue;
                    switch(kv[0]){
                        case "HotX":HotX=v;break;case "HotY":HotY=v;break;
                        case "TurnSpeed":TurnSpeed=v;break;case "Sensitivity":Sensitivity=v;break;
                        case "Voice":Voice=v;break;case "Loudness":Loudness=v;break;
                        case "Replace":Replace=b;break;case "Dot":Dot=b;break;
                        case "Orange":Orange=b;break;case "Rim":Rim=b;break;case "Sound":Sound=b;break;case "Shake":Shake=b;break;
                        case "Volume":Volume=b;break;case "Near":Near=b;break;case "Wheel":Wheel=b;break;case "Busy":Busy=b;break;
                        case "Size":if(int.TryParse(kv[1],out v)&&Array.IndexOf(Sizes,v)>=0)Size=v;break;
                        case "Rest":if(int.TryParse(kv[1],out v)&&Array.IndexOf(Times,v)>=0)Rest=v;break;
                    }
                }
            } catch(IOException){}catch(UnauthorizedAccessException){}
            Sanitize();
        }
        public bool Save(){return Save(PathName);}
        public bool Save(string path){
            try{
                Sanitize();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllLines(path,new[]{"HotX="+HotX,"HotY="+HotY,"TurnSpeed="+TurnSpeed,"Sensitivity="+Sensitivity,
                    "Voice="+Voice,"Loudness="+Loudness,"Orange="+Bit(Orange),"Rim="+Bit(Rim),"Sound="+Bit(Sound),"Shake="+Bit(Shake),"Volume="+Bit(Volume),
                    "Replace="+Bit(Replace),"Dot="+Bit(Dot),"Near="+Bit(Near),"Wheel="+Bit(Wheel),"Busy="+Bit(Busy),"Size="+Size,"Rest="+Rest});
                return true;
            }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
        static string Bit(bool b){return b?"1":"0";}
    }

    // The toy is separate from the click-through companion. Only its painted pixels accept input.
    sealed class YarnWindow : Layer {
        public bool Grabbed;
        PointF paw;
        public Action HideRequest;
        double x,y,vx,vy,rotation,last,prevMove;
        float zoom;
        Point previous;
        public YarnWindow():base(false){Cursor=Cursors.Hand;}
        public void Place(Point p,double now){
            var r=Screen.FromPoint(p).WorkingArea; zoom=Win.Scale(p);
            x=Math.Min(r.Right-60*zoom,Math.Max(r.Left+46*zoom,p.X-100*zoom));
            y=Math.Min(r.Bottom-45*zoom,Math.Max(r.Top+46*zoom,p.Y-100*zoom));
            vx=vy=rotation=0; last=now; PaintBall();
        }
        void PaintBall(){
            int n=(int)Math.Ceiling(102*zoom);
            var g=Begin(n,n); Ink.Yarn(g,n/2,n/2,zoom*1.12f,rotation);
            Present((int)x-n/2,(int)y-n/2);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Right){if(HideRequest!=null)HideRequest();return;}
            if(e.Button!=MouseButtons.Left)return;
            Grabbed=Capture=true;paw=PointF.Empty;previous=Cursor.Position;prevMove=last;vx=vy=0;
        }
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)Grabbed=false;}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);ReleaseBall();}
        public void ReleaseBall(){Grabbed=false;Capture=false;}
        public void Tick(double now,Pose pose,float height) {
            double dt=Math.Min(.045,Math.Max(.001,now-last));last=now;
            if(Grabbed) {
                var p=Cursor.Position;
                if(!Win.Held(1)){ReleaseBall();return;}
                int dx=p.X-previous.X,dy=p.Y-previous.Y;
                PointF next=Cat.YarnReach(pose,height*zoom,20*zoom);
                previous=p;x+=dx+next.X-paw.X;y+=dy+next.Y-paw.Y;rotation+=dx/zoom*2.6;paw=next;
                vx=vx*.57+dx/dt*.43;vy=vy*.57+dy/dt*.43;
                if(dx!=0||dy!=0)prevMove=now;
                if(now-prevMove>.06)vx=vy=0;
                zoom=Win.Scale(p);
            } else {
                if(Math.Abs(vx)+Math.Abs(vy)<5)return;
                x+=vx*dt;y+=vy*dt;rotation+=vx*dt/zoom*2.6;vx*=Math.Exp(-4.5*dt);vy*=Math.Exp(-4.5*dt);
            }
            var area=Screen.FromPoint(new Point((int)x,(int)y)).WorkingArea;
            double r=23*zoom;
            if(x<area.Left+r||x>area.Right-r) {vx*=-.57;x=Math.Max(area.Left+r,Math.Min(area.Right-r,x));}
            if(y<area.Top+r||y>area.Bottom-r){vy*=-.57;y=Math.Max(area.Top+r,Math.Min(area.Bottom-r,y));}
            PaintBall();
        }
    }

    sealed class Companion : ApplicationContext {
        public Options Opt=new Options();
        public Motion Mouse=new Motion();
        public bool Paused,ToyOn,Unsaved;
        public readonly Icon Logo;
        public readonly bool Test;
        public double Now{get{return watch.Elapsed.TotalSeconds;}}
        public readonly Studio Panel;
        public readonly YarnWindow Toy=new YarnWindow();
        readonly Cat cat=new Cat();
        readonly Layer overlay=new Layer(true);
        readonly CursorVisibility visibility=new CursorVisibility();
        readonly Stacking stacking=new Stacking();
        readonly LiveCat live=new LiveCat();

        public bool Shortcut {get{return input.HasShortcut;}}
        public bool Replacing {get{return !Test&&!Paused&&Opt.Replace;}}
        Point lastHot;
        double nextMove;
        Point bodyOffset;
        bool cursorFrame;
        readonly Volume endpoint=new Volume();
        readonly MouseEvents input=new MouseEvents();
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly Timer loop=new Timer{Interval=15};
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly Voices voices=new Voices();
        readonly IntPtr hourglass=Win.LoadCursor(IntPtr.Zero,new IntPtr(32514));
        readonly IntPtr wait=Win.LoadCursor(IntPtr.Zero,new IntPtr(32650));
        double lastPaint=-1, lastSound=-2, lastVol=-2, lastPanel, nextScreen, lastPress=-1;
        Point painted;
        IntPtr monitor;
        Rectangle screen;
        float zoom=1;
        bool left,right,mid;
        double fx,fy;
        bool havePosition;

        readonly EventWaitHandle show;
        bool ending;
        public Companion(EventWaitHandle signal,bool test=false,bool startHidden=false) {
            Test=test;show=signal;
            if(!test)Opt.Load();
            Logo=Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            input.Button=OnButton;
            input.LocationChanged=TrackPointer;
            input.ToggleCursor=ToggleCursor;
            if(!test){
                input.EnableShortcut();
                input.StackChanged=StackChanged;
                stacking.Start(input.Handle);
            }
            tray=new NotifyIcon{Icon=Logo,Text="墨墨 · 桌面小猫",ContextMenuStrip=menu};
            tray.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)Open();};
            menu.Font=new Font("Microsoft YaHei UI",10);
            menu.ShowImageMargin=true;
            var open=menu.Items.Add("打开墨墨",null,delegate{Open();});
            open.Font=new Font(menu.Font,FontStyle.Bold);
            menu.Items.Add(new ToolStripSeparator());
            var pause=menu.Items.Add("暂停跟随",null,delegate{TogglePause();});
            var swap=(ToolStripMenuItem)menu.Items.Add("小猫指针",null,delegate{ToggleCursor();});
            if(input.HasShortcut)swap.ShortcutKeyDisplayString="Ctrl+Alt+M";
            var ball=(ToolStripMenuItem)menu.Items.Add("桌面毛线球",null,delegate{ToggleToy();});
            var orange=(ToolStripMenuItem)menu.Items.Add("切换橘猫",null,delegate{Opt.Orange=!Opt.Orange;Change();});
            var sound=(ToolStripMenuItem)menu.Items.Add("喵叫音效",null,delegate{Opt.Sound=!Opt.Sound;Change();if(Opt.Sound)Speak();});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("偏好设置",null,delegate{Open();Panel.Page(2);});
            menu.Items.Add("退出墨墨",null,delegate{ExitThread();});
            menu.Opening+=delegate{
                swap.Checked=Opt.Replace;
                pause.Text=Paused?"恢复跟随":"暂停跟随";ball.Checked=ToyOn;
                orange.Text=Opt.Orange?"换成黑猫":"换成橘猫";sound.Checked=Opt.Sound;
            };
            Toy.HideRequest=ToggleToy;
            Panel=new Studio(this);
            if(!test){tray.Visible=true;if(!startHidden)Open();}
            loop.Tick+=delegate {Tick();}; if(!test)loop.Start();
        }
        public void Open(){
            Panel.Show();Panel.WindowState=FormWindowState.Normal;Panel.Activate();Panel.BringToFront();}
        public void Change(){
            if(!Opt.Replace){live.Restore();visibility.Restore();cursorFrame=false;}
            if(!Opt.Sound||Opt.Loudness==0)voices.Stop();
            if(!Test)Unsaved=!Opt.Save();
            Panel.RefreshState();lastPaint=-1;
        }
        public void ToggleCursor(){
            Opt.Replace=!Opt.Replace;
            if(Opt.Replace && Paused)TogglePause();
            Change();
        }
        // Move the most recent bitmap between animation ticks, while keeping
        // the original hot spot. This also wakes up promptly after a nap.
        void TrackPointer(){
            if(!Replacing||!cursorFrame||ending||Now<nextMove)return;
            Point p=Cursor.Position;nextMove=Now+.004;
            if(!screen.Contains(p))return;
            overlay.MoveOnly(p.X-lastHot.X,p.Y-lastHot.Y);
        }
        public void TogglePause(){
            Paused=!Paused;
            if(Paused){live.Restore();visibility.Restore();cursorFrame=false;overlay.Conceal();Toy.Conceal();Toy.ReleaseBall();havePosition=false;}
            else {Mouse.Restart();if(ToyOn)Toy.Place(Cursor.Position,Now);}
            tray.Text=Paused?"墨墨 · 已暂停":"墨墨 · 桌面小猫";
            Panel.RefreshState();
        }
        public void ToggleToy(){
            if(Paused)TogglePause();
            ToyOn=!ToyOn;
            if(ToyOn){Toy.Place(Cursor.Position,Now);overlay.Raise();}
            else{Toy.ReleaseBall();Toy.Conceal();}
            Panel.RefreshState();
        }
        public void Speak(bool preview=false){
            if(Test || !preview && (!Opt.Sound||Now-lastSound<.95))return;
            lastSound=Now;
            try {voices.Play(Opt.Voice,Opt.Loudness);}catch(InvalidOperationException){}catch(IOException){}catch(System.TimeoutException){}
        }
        public void OnButton(int flags,int value){
            if(Paused)return;
            double t=Now;
            if((flags&0xC00)!=0&&Opt.Wheel){
                Mouse.Roll(value<0?-1:1,t);
                return;
            }
            if((flags&2)!=0)left=false;
            if((flags&8)!=0)right=false;
            if((flags&32)!=0)mid=false;
            if((flags&1)!=0)left=true;
            if((flags&4)!=0)right=true;
            if((flags&16)!=0)mid=true;
            if((flags&21)!=0){
                lastPress=t;
                Mouse.Press(mid||left&&right?Act.Both:left?Act.Left:Act.Right,Cursor.Position,t);
            }
            if(!(left||right||mid))Mouse.Release();
        }
        void Fallback(double now) {
            if(input.Enabled && !(left||right||mid))return;
            if(input.Enabled && now-lastPress<.10)return;
            bool l=Win.Held(1),r=Win.Held(2),m=Win.Held(4);
            if(l!=left)OnButton(l?1:2,0);
            if(r!=right)OnButton(r?4:8,0);
            if(m!=mid)OnButton(m?16:32,0);
        }
        void StackChanged(){
            stacking.Acknowledge();
            if(ending||Paused||!havePosition||live.Active)return;
            // Keep this outside the animation timer. In particular, an idle cat
            // must not wait for its next sleeping frame to recover its Z order.
            overlay.Raise();
        }
        public void Tick(){
            double t=Now;
            if(show!=null && show.WaitOne(0))Open();
            bool visible=Panel.Visible&&Panel.WindowState!=FormWindowState.Minimized;
            if(Paused&&!visible){loop.Interval=140;return;}
            Point mouse=Cursor.Position;
            IntPtr mon=Win.MonitorFromPoint(mouse,2);
            if(mon!=monitor||t>nextScreen){
                monitor=mon;zoom=Win.Scale(mouse);screen=Screen.FromPoint(mouse).Bounds;nextScreen=t+2;
            }
            var ci=new Win.Info{size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win.Info))};
            bool cursorKnown=Win.GetCursorInfo(ref ci);
            bool busy=Opt.Busy&&cursorKnown&&(ci.cursor==hourglass||ci.cursor==wait);
            if(!Paused){

                Fallback(t);
                if(Opt.Volume && endpoint.Changed(t)&&t-lastVol>.65){
                    lastVol=t;Mouse.Play(Act.Meow,t);Speak();
                }
                Mouse.TurnSpeed=Opt.TurnSpeed;Mouse.Sensitivity=Opt.Sensitivity;
                Mouse.RestSeconds=Opt.Rest;Mouse.Shake=Opt.Shake;Mouse.CatHeight=Opt.Size;
                Mouse.Update(mouse,t,zoom,busy,Toy.Grabbed||Panel.Dragging);
                if(ToyOn)Toy.Tick(t,Mouse.Current,Opt.Size);
            }
            bool replace=Replacing;
            IntPtr hit=Win.GetAncestor(Win.WindowFromPoint(mouse),2);

            bool overPanel=visible && Panel.Bounds.Contains(mouse) && hit==Panel.Handle;
            if(visible && t-lastPanel>=.024){ Panel.Step(t,mouse,overPanel);lastPanel=t; }
            double gap=t-Mouse.LastInput;
            bool active=gap<1.95||busy||Toy.Grabbed||visible&&overPanel;
            int ms=active?15:visible?28:gap>Opt.Rest+1?55:31;
            if(loop.Interval!=ms)loop.Interval=ms;
            if(Paused||(!replace && (overPanel&&!Toy.Grabbed||menu.Visible))||!cursorKnown||(ci.flags&1)==0){
                live.Restore();cursorFrame=false;visibility.Restore();
                overlay.Conceal();havePosition=false;return;
            }
            // Check stacking before any animation throttle, even while napping.
            bool relay=replace&&live.ComposedPanel(hit);
            stacking.Enter(overlay,hit);
            if(havePosition){
                var body=new Point(mouse.X+bodyOffset.X,mouse.Y+bodyOffset.Y);
                if(!relay && !stacking.Front(overlay,mouse,body))relay=replace;
            }
            double dt=Math.Min(.1,t-lastPaint);
            if(havePosition && relay==live.Active && painted==mouse && (relay||cursorFrame==replace) && dt<(active?.014:.042))return;
            float h=Opt.Size*zoom;

            if(replace && overPanel && !Panel.OnStage && !Panel.TurnTrial && !Toy.Grabbed)h=Math.Min(h,33*zoom);
            if(replace && menu.Visible)h=Math.Min(h,30*zoom);
            Pose frame=Mouse.Current;
            PointF feet=cat.FeetAt(frame,mouse,h,optX:Opt.HotX,optY:Opt.HotY);
            double tx=mouse.X+(Opt.Near?0:h*.61),ty=mouse.Y-(Opt.Near?3:6)*zoom;
            if(!replace && frame.Kind==Act.Drag){
                tx=feet.X-Math.Sin(frame.Angle)*h*.32;ty=feet.Y-h*.12;
            }
            if(replace){
                var layout=PointerFrame.Layout(mouse,screen,h,zoom,feet,frame.Kind==Act.Meow);
                // The extra surface is transparent and extends only right/down.
                // The cat uses the identical pose, size, origin and hot spot on both paths.
                Size surface=LiveCat.Surface(layout.Size,relay);
                Graphics canvas=overlay.Begin(surface.Width,surface.Height);
                bool editing=overPanel&&Panel.FinePointer(mouse);
                if(editing)PointerFrame.Crosshair(canvas,layout.Hotspot.X,layout.Hotspot.Y,zoom);
                else cat.Draw(canvas,frame,layout.Feet.X,layout.Feet.Y,h,Opt.Orange,Opt.Rim);
                if(!editing && Opt.Dot)PointerFrame.Mark(canvas,layout.Hotspot.X,layout.Hotspot.Y,zoom,t-lastPress);
                lastHot=layout.Hotspot;
                bodyOffset=editing?Point.Empty:new Point(layout.Feet.X-layout.Hotspot.X,layout.Feet.Y-layout.Hotspot.Y-(int)(h*.36f));
                if(relay && live.Present(ci.cursor,overlay,layout.Hotspot,t,active)){
                    visibility.Restore();
                    if(cursorFrame||!havePosition)overlay.Present(layout.Origin.X,layout.Origin.Y,0);
                    cursorFrame=false;havePosition=true;lastPaint=t;painted=mouse;
                    return;
                }
                bool visibleFrame=overlay.Present(layout.Origin.X,layout.Origin.Y);
                if(!havePosition && visibleFrame)overlay.Raise();
                if(!visibleFrame || !visibility.AfterFrame()){
                    live.Restore();visibility.Restore();Opt.Replace=false;cursorFrame=havePosition=false;
                    tray.ShowBalloonTip(3000,"墨墨","当前无法替代系统指针，已保留原指针。",ToolTipIcon.Info);
                    Panel.RefreshState();return;
                }
                live.Restore();cursorFrame=havePosition=true;painted=mouse;lastPaint=t;
                fx=mouse.X;fy=mouse.Y;return;
            }
            tx=Math.Max(screen.Left+h*.58,Math.Min(screen.Right-h*.58,tx));
            ty=Math.Max(screen.Top+h*(Mouse.Current.Kind==Act.Meow?1.36:1.06),Math.Min(screen.Bottom-h*.13,ty));
            if(!havePosition||Math.Abs(fx-tx)+Math.Abs(fy-ty)>h*2.4){fx=tx;fy=ty;}
            else {
                double k=1-Math.Exp(-dt*(Opt.Near?100:48));
                fx+=(tx-fx)*k;fy+=(ty-fy)*k;
            }
            int n=(int)Math.Ceiling(h*2.12),baseY=(int)(h*1.46);
            Graphics g=overlay.Begin(n,n);
            cat.Draw(g,frame,n/2,baseY,h,Opt.Orange,Opt.Rim);
            bodyOffset=new Point((int)Math.Round(fx)-mouse.X,(int)Math.Round(fy-h*.36f)-mouse.Y);
            overlay.Present((int)Math.Round(fx)-n/2,(int)Math.Round(fy)-baseY);
            painted=mouse;lastPaint=t;havePosition=true;
        }
        protected override void ExitThreadCore(){Clean();base.ExitThreadCore();}
        protected override void Dispose(bool disposing){if(disposing)Clean();base.Dispose(disposing);}
        void Clean(){
            if(ending)return;ending=true;
            stacking.Dispose();live.Dispose();visibility.Dispose();loop.Stop();loop.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();input.Dispose();
            endpoint.Dispose();overlay.Dispose();Toy.Dispose();Panel.Dispose();
            voices.Dispose();Logo.Dispose();
        }
    }

    static class Program {
        [STAThread] public static void Main(string[] args){

            if(args.Length>0 && args[0]=="--cursor-watch"){LiveCat.Watch(args);return;}
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\MomoKitty.4F5A.Show",out created)){
                if(!created){signal.Set();return;}
                using(var app=new Companion(signal,false,Array.IndexOf(args,"--tray")>=0)) Application.Run(app);
            }
        }
    }
}

