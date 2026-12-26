using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using Momo;
class Checks {
 static void Check(bool b,string s){if(!b)throw new Exception(s); Console.WriteLine("PASS "+s);}
 static void ScreenShot(Studio panel,string file){
   using(var bmp=new Bitmap(panel.Width,panel.Height)){
     panel.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
     bmp.Clone(new Rectangle(panel.PointToScreen(Point.Empty).X-panel.Left,panel.PointToScreen(Point.Empty).Y-panel.Top,panel.ClientSize.Width,panel.ClientSize.Height),PixelFormat.Format32bppArgb).Save("bin/"+file+".png",ImageFormat.Png);
   }
 }
 static void SendMouse(Studio panel,string method,int x,int y,int n=1,MouseButtons btn=MouseButtons.Left){
   float z=panel.ClientSize.Width/(float)Studio.W;
   typeof(Studio).GetMethod("OnMouse"+method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel,new object[]{new MouseEventArgs(btn,n,(int)(x*z),(int)(y*z),0)});
 }
 static void Click(Studio p,int x,int y,int n=1){SendMouse(p,"Down",x,y,n);SendMouse(p,"Up",x,y,n);}
 [STAThread] public static void Main(){
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var events=new MouseEvents())using(var v=new Volume())using(var layer=new Layer(true)){
     Check(events.Enabled,"Win32 raw mouse registration"); v.Changed(.5); Console.WriteLine("Volume endpoint: "+v.Available);
     var g=layer.Begin(200,200);new Cat().Draw(g,Pose.Demo(Act.Idle,.7),90,145,80,false,true);
     Check(layer.Present(-16000,-16000),"Win32 layered window");
     Check((Style(layer.Handle,-20)&0x8080020)==0x8080020,"No activation + layered + click through");
     var stack=new Stacking();var point=new Point(-15910,-15910);
     using(var cover=new Layer(true)){
       var focused=Win.GetForegroundWindow();
       cover.Begin(160,160).Clear(Color.LightBlue);
       Check(cover.Present(-15995,-15995),"overlapping popup created");
       cover.Raise();
       Check(Stacking.Above(layer.Handle,point,point)==cover.Handle,"popup initially above stationary cat");
       Check(stack.Front(layer,point,point)&&Stacking.Above(cover.Handle,point,point)==layer.Handle,"recover topmost on first check");
       Check(Win.GetForegroundWindow()==focused,"promote without stealing focus");
       cover.Raise();cover.Conceal();
       Check(Stacking.Above(layer.Handle,point,point)==IntPtr.Zero,"ignore hidden windows");
       cover.Present(-15500,-15500);
       Check(Stacking.Above(layer.Handle,point,point)==IntPtr.Zero,"ignore nonoverlapping windows");
     }
     using(var challenger=new Layer(true)){
        challenger.Begin(140,140).Clear(Color.Coral);
        challenger.Present(-15995,-15995);
        for(int i=0;i<120;i++){
            challenger.Raise();
            if(!stack.Front(layer,point,point)||Stacking.Above(challenger.Handle,point,point)!=layer.Handle)
                throw new Exception("animation lost at contest "+i);
        }
        Check(true,"120 successive reorders with the same animation window");
     }
     var motion=new Cat();
     for(int j=0;j<120;j++){
        var pose=new Pose(Act.Walk,j/30.0,j*.14,j*.47);
        var pos=new Point(500,450);
        var feet=motion.FeetAt(pose,pos,84);
        var layout=PointerFrame.Layout(pos,new Rectangle(0,0,1200,900),84,1.5f,feet,false);
        Size surface=LiveCat.Surface(layout.Size,true);
        if(surface.Width<272||surface.Height<272||LiveCat.Surface(layout.Size,false)!=layout.Size)throw new Exception("surface");
        var canvas=layer.Begin(surface.Width,surface.Height);
        motion.Draw(canvas,pose,layout.Feet.X,layout.Feet.Y,84,false,true);
        var image=layer.ExportCursor(layout.Hotspot);
        if(image==IntPtr.Zero||!LiveCat.DestroyCursor(image))throw new Exception("animated image failed "+j);
     }
     Check(true,"120 live frames rendered with variable hot spots (local handles only)");
     stack.Dispose();
     layer.Conceal();
   }
   int count=0;
   foreach(float dpi in new[]{1f,1.25f,1.5f,2f})foreach(int size in Options.Sizes)
    foreach(var display in new[]{new Rectangle(0,0,2560,1600),new Rectangle(-1920,-180,1920,1080)})
     foreach(int col in new[]{0,1,40,320,display.Width-1})foreach(int row in new[]{0,39,180,display.Height-1}){
       var pos=new Point(display.Left+col,display.Top+row);
       var frame=PointerFrame.Layout(pos,display,size*dpi,dpi,new PointF(pos.X,pos.Y-7),true);
       if(!new Rectangle(Point.Empty,frame.Size).Contains(frame.Hotspot)||
           pos.X!=frame.Origin.X+frame.Hotspot.X||pos.Y!=frame.Origin.Y+frame.Hotspot.Y)throw new Exception("Contact point moved");
       count++;
     }
   Check(count==800,"800 hot spots across monitor edges and scales");
   int stance=0,swing=0;
   foreach(double run in new[]{0,.25,.5,.75,1})for(int leg=0;leg<4;leg++){
     for(int k=1;k<300;k++){
       var last=PawStep.At((k-1)*Math.PI*2/300,leg,run);
       var now=PawStep.At(k*Math.PI*2/300,leg,run);
       if(now.Planted&&last.Planted){
         // The world-space toe must hold while the torso moves.
         if(Math.Abs(now.Forward-last.Forward+PawStep.Length(run)/300)>.00001||now.Height!=0)throw new Exception("foot slid backwards");
         stance++;
       } else if(!now.Planted&&!last.Planted){
         if(now.Forward<last.Forward||now.Height<0)throw new Exception("wrong swing direction");
         swing++;
       }
     }
   }
   Check(stance>2000&&swing>2000,"paw contact "+stance+" and forward swing "+swing);
   var gait=new Motion();gait.Update(Point.Empty,0,1,false,false);
   Pose heading=gait.Current;double maxYaw=0;
   for(int j=1;j<=20;j++)heading=gait.Update(new Point(j*4,0),j*.016,1,false,false);
   Check(Math.Sin(heading.Angle)>.99,"nose points right");
   bool intermediate=false,lead=false;
   for(int j=1;j<=21;j++){
     double previous=heading.Angle;
     heading=gait.Update(new Point(80-4*j,0),.32+j*.016,1,false,false);
     double arc=heading.Angle-previous;
     maxYaw=Math.Max(maxYaw,Math.Abs(Math.Atan2(Math.Sin(arc),Math.Cos(arc))));
     if(Math.Abs(Math.Sin(heading.Angle))<.25)intermediate=true;
     if(heading.Look<-.16&&heading.Rear>.12&&heading.Tail>heading.Rear)lead=true;
   }
   Check(Math.Sin(heading.Angle)<-.98&&intermediate&&lead&&maxYaw<.36,"articulated reversal below 21 degrees per 16 ms");
   double frozen=heading.Phase;
   for(int j=1;j<=15;j++)heading=gait.Update(new Point(-4,0),.656+j*.016,1,false,false);
   Check(heading.Kind==Act.Idle&&heading.Phase==frozen,"feet stop with mouse");
   for(int k=0;k<16;k++){
      double direction=k*Math.PI/8;
      var drag=new Motion();drag.Update(Point.Empty,0,1,false,false);
      drag.Press(Act.Left,Point.Empty,.01);Point q=Point.Empty;
      for(int j=1;j<=42;j++){
          q=new Point((int)Math.Round(8*j*Math.Sin(direction)),(int)Math.Round(8*j*Math.Cos(direction)));
          heading=drag.Update(q,j/60.0,1,false,false);
      }
      if(heading.Kind!=Act.Drag||Math.Cos(heading.Angle-direction)<.995)throw new Exception("drag misaligned "+k);
      for(int j=43;j<=104;j++)heading=drag.Update(q,j/60.0,1,false,false);
      if(Math.Cos(heading.Angle-direction)<.99)throw new Exception("stationary drag reset "+k);
   }
   Check(true,"16 drag headings retained when still");
   var circle=new Motion();circle.Update(Point.Empty,0,1,false,false);circle.Press(Act.Left,Point.Empty,.01);
   double lastAngle=.25,sum=0;
   for(int j=1;j<=480;j++){
      double rad=j*Math.PI/120;
      Point q=new Point((int)(150*(1-Math.Cos(rad))),(int)(150*Math.Sin(rad)));
      heading=circle.Update(q,j/60.0,1,false,false);
      double a=heading.Angle-lastAngle;
      double delta=Math.Atan2(Math.Sin(a),Math.Cos(a));sum+=delta;lastAngle=heading.Angle;
      if(Math.Abs(delta)>.34)throw new Exception("turn jumped");
   }
   Check(sum>11.7&&heading.Kind==Act.Drag,"two uninterrupted full turns without wrap or false dizziness");
   using(var mat=new Bitmap(200,170))using(var ctx=Graphics.FromImage(mat)){
     Ink.Set(ctx);var actor=new Cat();int contact=0;
     for(int k=0;k<32;k++){
        double yaw=k*Math.PI/16;
        var frame=new Pose(Act.Walk,0,yaw,1);
        var origin=actor.FeetAt(frame,new PointF(100,96),70);
        ctx.Clear(Color.Transparent);actor.Draw(ctx,frame,origin.X,origin.Y,70);
        if(mat.GetPixel(100,96).A<230||origin.Y<109||origin.Y>121)throw new Exception("chest anchor missed "+k);
     }
     Check(true,"chest hot spot on body in 32 directions");
     for(int k=0;k<228;k++){
        var f=Pose.Demo(Act.Fall,(k%114)/60.0);
        if(k>=114)f.Dir=-1;
        ctx.Clear(Color.Transparent);actor.Draw(ctx,f,100,128,100);
        bool touches=false;
        for(int i=25;i<=176&&!touches;i++)for(int j=127;j<=130;j++)if(mat.GetPixel(i,j).A>180){touches=true;break;}
        if(touches)contact++;
     }
     Check(contact==228,"ground contact in "+contact+"/228 fall frames");
   }
   gait.Press(Act.Left,new Point(-8,0),1.2);
   Check(gait.Update(new Point(-8,0),1.92,1,false,false).Kind==Act.Left,"long hold is not a drag");
   Check(gait.Update(new Point(12,0),1.94,1,false,false).Kind==Act.Drag,"drag past threshold");
   gait.Release();
   Check(gait.Update(new Point(18,0),1.96,1,false,false).Kind!=Act.Left,"no extra swat after drag");
   var m=new Motion();Point p=new Point(500,300);
   m.Update(p,0,1,false,false);
   var states=new[]{Act.Idle,Act.Stretch,Act.Sit,Act.Lie,Act.Sleep};
   double[] times={.23,4.5,7,13,19};
   for(int i=0;i<5;i++)Check(m.Update(p,times[i],1,false,false).Kind==states[i],"rest "+states[i]);
   p.X+=5;Check(m.Update(p,19.1,1,false,false).Kind==Act.Wake,"wake on motion");
   m.Restart();m.Update(p,20,1,false,false);
   p.X+=4;Check(m.Update(p,20.025,1,false,false).Kind==Act.Walk,"walk");
   p.X+=180;Check(m.Update(p,20.045,1,false,false).Kind==Act.Run,"run");
   foreach(var a in new[]{Act.Left,Act.Right,Act.Both}){
      m.Press(a,p,21);m.Release();Check(m.Update(p,21.1,1,false,false).Kind==a,"tap "+a);
   }
   m.Press(Act.Left,p,22);p.X+=35;Check(m.Update(p,22.02,1,false,false).Kind==Act.Drag,"drag");m.Release();
   m.Roll(-1,23);Check(m.Update(p,23.1,1,false,false).Kind==Act.Roll,"wheel");
   Check(m.Update(p,24,1,true,false).Kind==Act.Load,"busy cursor");
   foreach(int length in new[]{29,132}){
      m=new Motion();p=Point.Empty; m.Update(p,0,1.5,false,false);
      for(int i=1;i<=6;i++){p.X=(i%2)*length*2;m.Update(p,i*.09,1.5,false,false);}
      Check(m.Current.Kind==(length>50?Act.Fall:Act.Purr),"shake "+length);
   }
   var fast=new Motion{TurnSpeed=200};var slow=new Motion{TurnSpeed=40};
   var keen=new Motion{Sensitivity=100};var steady=new Motion{Sensitivity=0};
   foreach(var test in new[]{fast,slow,keen,steady})test.Update(Point.Empty,0,1,false,false);
   for(int j=1;j<=5;j++){
      foreach(var test in new[]{fast,slow})test.Update(new Point(4*j,0),j/60.0,1,false,false);
      foreach(var test in new[]{keen,steady})test.Update(new Point(j,0),j/60.0,1,false,false);
   }
   Check(fast.Current.Angle>slow.Current.Angle+.48,"faster pivot at 2x than at 0.4x");
   Check(keen.Current.Angle>steady.Current.Angle+.5,"ignore fine jitter only at low sensitivity");
   using(var c=new Companion(null,true)){
     var panel=c.Panel;panel.CreateControl();IntPtr h=panel.Handle;
     Console.WriteLine("Canvas pixels "+panel.ClientSize);
     ScreenShot(panel,"play");Click(panel,707,142,2);ScreenShot(panel,"note");
     Click(panel,400,32);ScreenShot(panel,"gallery");
     Click(panel,508,31);ScreenShot(panel,"settings");
     Check(c.Opt.Replace&&c.Opt.Dot,"cat is the default pointer");
     SendMouse(panel,"Down",179,284);SendMouse(panel,"Move",153,223);
     ScreenShot(panel,"adjusting");SendMouse(panel,"Up",153,223);
     Check(c.Opt.HotX<-100&&c.Opt.HotY<-300,"drag gold dot to left ear");
     var idle=Pose.Demo(Act.Idle,1);
     foreach(int size in Options.Sizes){
        var anchor=new Cat().FeetAt(idle,PointF.Empty,size,c.Opt.HotX,c.Opt.HotY);
        if(Math.Abs(172-177*anchor.X/size-153)>1||Math.Abs(322-177*anchor.Y/size-223)>1)throw new Exception("preview and click position diverge");
     }
     Check(true,"hot spot matches all five sizes");
     Click(panel,257,107);Check(c.Opt.HotX==0&&c.Opt.HotY==0,"reset hotspot only");
     Click(panel,160,245);Check(c.Opt.HotX<0&&c.Opt.HotY<0,"click to position");
     SendMouse(panel,"Down",361,303);SendMouse(panel,"Move",765,303);SendMouse(panel,"Up",765,303);
     Check(c.Opt.TurnSpeed==200,"turn slider");
     Click(panel,361,400);Check(c.Opt.Sensitivity==0,"sensitivity slider");
     Click(panel,650,216);Check(!c.Opt.Dot,"disable dot");
     Click(panel,417,216);Check(!c.Opt.Replace,"switch to standard pointer");
     ScreenShot(panel,"classic");
     c.ToggleCursor();Check(c.Opt.Replace,"switch back to cat");
     Click(panel,230,416);Check(c.Opt.Orange,"select orange cat");
     Click(panel,568,105);ScreenShot(panel,"sounds");
     Click(panel,658,303);Check(!c.Opt.Volume,"volume option");
     for(int j=0;j<4;j++){Click(panel,393+106*j,411);Check(c.Opt.Voice==j,"voice selection "+j);}
     Click(panel,563,500);Check(c.Opt.Loudness==50,"independent sound level");
     string file=Path.GetFullPath("bin/preferences-test.txt");
     Check(c.Opt.Save(file),"save tuning");
     var readback=new Options(); readback.Load(file);
     Check(readback.HotX==c.Opt.HotX&&readback.HotY==c.Opt.HotY&&readback.TurnSpeed==200&&readback.Sensitivity==0&&readback.Loudness==50&&readback.Voice==3,"reload tuning");
     File.WriteAllText(file,"Size=72\nRest=60\nOrange=1\nSound=0");
     readback=new Options();readback.Load(file);
     Check(!readback.Sound&&readback.Rest==60&&readback.Size==72&&readback.Orange&&readback.Sensitivity==50&&readback.TurnSpeed==100&&readback.HotX==0&&readback.Voice==0,"v1.2 preference migration");
     c.Opt=new Options();
     c.TogglePause();Check(c.Paused,"pause");c.TogglePause();Check(!c.Paused,"resume");
     panel.Page(0);panel.Step(4,Point.Empty,false);
     for(int i=0;i<12;i++){panel.Preview(i);panel.Step(4.4+i,Point.Empty,false);if(i==0)ScreenShot(panel,"preview");}
     Check(c.Opt.Orange,"12th interaction");
     for(int j=0;j<4;j++){
        byte[] raw=Voices.Wave(j,100),scaled=Voices.Wave(j,60),muted=Voices.Wave(j,0);
        long peak=0;
        for(int q=44;q<raw.Length;q+=2){
          int value=BitConverter.ToInt16(raw,q);
          peak=Math.Max(peak,Math.Abs(value));
          if(BitConverter.ToInt16(muted,q)!=0||Math.Abs(value*.6-BitConverter.ToInt16(scaled,q))>.51)throw new Exception("level scaling");
        }
        using(var player=new System.Media.SoundPlayer(new MemoryStream(scaled)))player.Load();
        Check(peak>3000&&peak<32000,"valid embedded voice and PCM attenuation "+Voices.Files[j]);
     }
   }
   using(var b=new Bitmap(240,240,PixelFormat.Format32bppPArgb))using(var g=Graphics.FromImage(b)){
     var cat=new Cat();Ink.Set(g);
     var w=Stopwatch.StartNew();int f=0;
     foreach(Act a in Enum.GetValues(typeof(Act))){
       for(int i=0;i<60;i++){
         g.Clear(Color.Transparent);cat.Draw(g,Pose.Demo(a,i*Pose.Length[(int)a]/60),120,170,90,i%2==0,true,i%7==0);f++;
       }
     }
     Console.WriteLine("Rendered "+f+" frames, "+w.ElapsedMilliseconds+" ms");
   }
   Console.WriteLine("OK");
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int Style(IntPtr h,int n);
}

