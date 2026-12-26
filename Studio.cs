using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Momo {
    // One logical canvas, scaled as a unit at each monitor's DPI.
    sealed class Studio : Form {
        public bool Dragging {get{return drag==1;}}
        public bool OnStage {get{return inside && !preview;}}
        public bool TurnTrial{get{return page==2 && prefs==0 && new RectangleF(351,461,424,77).Contains(pointer);}}
        PointF paw;
        public const int W=800,H=614;
        sealed class Hit {
            public RectangleF Bounds;public string Text;public Action Click;
            public Hit(RectangleF r,string s,Action a){Bounds=r;Text=s;Click=a;}
        }
        readonly Companion app;
        Options opt{get{return app.Opt;}}
        readonly Cat cat=new Cat();
        readonly List<Hit> hits=new List<Hit>();
        readonly ContextMenuStrip fileMenu=new ContextMenuStrip();
        readonly Dictionary<int,Bitmap> thumbs=new Dictionary<int,Bitmap>();
        readonly string[] labels={"移动","左键","右键","中键","拖毛线球","加载中","滚轮","调节音量","轻轻晃动","用力晃动","休息","换成橘猫"};
        readonly Act[] map={Act.Walk,Act.Left,Act.Right,Act.Both,Act.Drag,Act.Load,Act.Roll,Act.Meow,Act.Purr,Act.Fall,Act.Sleep,Act.Idle};
        readonly RectangleF field=new RectangleF(22,77,756,266);
        static readonly Color White=Color.White,InkBlack=Ink.Dark,Muted=Ink.Grey,Sun=Ink.Gold;
        static readonly Color Base=Color.FromArgb(252,253,249),Mint=Color.FromArgb(234,240,231),Badge=Color.FromArgb(219,230,219),Teal=Color.FromArgb(36,107,83);
        Graphics g;
        float scale=1;
        int page,focus=-1,hover=-1,pressed=-1,chosen,action=-1,drag;
        double last,time,playTime,previewAt,angle,noticeUntil;
        bool playing=true,bones,inside,preview,showNote;
        string notice="";
        PointF pointer=new PointF(-1,-1),ball=new PointF(235,258),paper=new PointF(707,142),note=new PointF(456,119);
        PointF prevPointer,vel;
        readonly List<PointF> copies=new List<PointF>();
        int fileIndex=-1;
        float speed=1;
        bool scaling;
        public Studio(Companion c){
            app=c;
            Text="墨墨 · 桌面小猫";Icon=app.Logo;
            BackColor=Base; AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;
            KeyPreview=true;
            Adjust(Win.Scale(System.Windows.Forms.Cursor.Position),Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea);
            fileMenu.Font=new Font("Microsoft YaHei UI",10);
            fileMenu.Items.Add("打开",null,delegate{OpenFile();});
            fileMenu.Items.Add("制作副本",null,delegate{Duplicate();});
            fileMenu.Items.Add(new ToolStripSeparator());
            fileMenu.Items.Add("整理文件",null,delegate{ResetProps();});
        }
        void Adjust(float dpi,Rectangle area){
            if(scaling)return;
            scaling=true;scale=Math.Min(dpi,Math.Min((area.Width-36f)/W,(area.Height-76f)/H));
            scale=Math.Max(.55f,scale);
            ClientSize=new Size((int)Math.Round(W*scale),(int)Math.Round(H*scale));
            DropThumbs();scaling=false;
        }
        protected override void WndProc(ref Message m){
            base.WndProc(ref m);
            if(m.Msg==0x02E0&&!scaling) Adjust((m.WParam.ToInt32()&65535)/96f,Screen.FromHandle(Handle).WorkingArea);
        }
        void DropThumbs(){foreach(var b in thumbs.Values)b.Dispose();thumbs.Clear();}
        protected override void Dispose(bool disposing) {if(disposing){DropThumbs();fileMenu.Dispose();}base.Dispose(disposing);}
        protected override void OnFormClosing(FormClosingEventArgs e){
            base.OnFormClosing(e);
            if(e.CloseReason==CloseReason.WindowsShutDown || e.CloseReason==CloseReason.ApplicationExitCall)return;
            e.Cancel=true;Hide();
        }
        protected override void OnVisibleChanged(EventArgs e){
            base.OnVisibleChanged(e);
            if(!Visible){trialActive=false;CommitEdit();drag=0;Capture=false;inside=false;preview=false;hover=pressed=-1;DropThumbs();}
        }
        public void RefreshState(){Invalidate();}
        public void Page(int i) {
            CommitEdit();trialActive=false;editFocus=0;page=i;focus=hover=pressed=-1;drag=0;Capture=false;preview=false;action=-1;
            if(page==1)playTime=0;
            Invalidate();
        }
        void Flash(string msg){notice=msg;noticeUntil=time+2.6;}
        void ResetProps(){paper=new PointF(707,142);copies.Clear();ball=new PointF(235,258);vel=PointF.Empty;showNote=false;}
        void OpenFile(){showNote=true;note=new PointF(432,116);Invalidate();}
        void Duplicate(){
            if(copies.Count>=5){Flash("最多可以保留 5 个副本");return;}
            copies.Add(new PointF(93+copies.Count*80,165)); Invalidate();
        }
        int FileAt(PointF p) {
            for(int i=copies.Count-1;i>=-1;i--){
                var f=i<0?paper:copies[i];
                if(Math.Abs(f.X-p.X)<37 && p.Y>=f.Y-29 && p.Y<f.Y+48)return i;
            }
            return -2;
        }
        bool AtBall(PointF p){return Math.Pow(p.X-ball.X,2)+Math.Pow(p.Y-ball.Y,2)<625;}
        bool OnNote(PointF p){return showNote && new RectangleF(note.X,note.Y,226,163).Contains(p);}
        public void Step(double t,Point pt,bool over) {
            double dt=Math.Min(.08,Math.Max(0,t-last));last=time=t;
            if(over) {
                Point local=PointToClient(pt);pointer=new PointF(local.X/scale,local.Y/scale);
            }
            inside=over&&field.Contains(pointer)&&page==0;
            bool trial=over && TurnTrial && !app.Replacing && !app.Paused;
            if(trialActive||trial)Invalidate();trialActive=trial;
            if(page==1 && playing)playTime=(playTime+dt*speed)%Pose.Length[chosen];
            if(preview && time-previewAt>Math.Max(1.25,Pose.Length[(int)map[action]])){preview=false;action=-1;}
            if(drag==1){
                PointF next=Cat.YarnReach(app.Mouse.Current,app.Test?82:opt.Size,21);
                ball.X=Clamp(ball.X+next.X-paw.X,48,750);
                ball.Y=Clamp(ball.Y+next.Y-paw.Y,104,316);
                paw=next;
                vel.X*=.69f;vel.Y*=.69f;
            }
            if(drag!=1 && Math.Abs(vel.X)+Math.Abs(vel.Y)>.05){
                float d=(float)(dt*50);
                ball.X+=vel.X*d;ball.Y+=vel.Y*d;
                angle+=vel.X*d*2.6;
                float decay=(float)Math.Exp(-dt*4.6);
                vel.X*=decay;vel.Y*=decay;
                if(ball.X<48||ball.X>750){vel.X*=-.52f;ball.X=Clamp(ball.X,48,750);}
                if(ball.Y<104||ball.Y>316){vel.Y*=-.52f;ball.Y=Clamp(ball.Y,104,316);}
            }
            if(page==0 || page==1 && playing || time<noticeUntil+.2)Invalidate();
        }
        static float Clamp(float x,float low,float high){return Math.Max(low,Math.Min(high,x));}
        public void Preview(int i){
            if(i==11){opt.Orange=!opt.Orange;app.Change();preview=false;action=-1;return;}
            action=i;previewAt=time;preview=true;
            if(i==7)app.Speak();
        }
        void Pick(int i){chosen=i;playTime=0;playing=true;if(i==(int)Act.Meow)app.Speak();}
        // Draw and hit-test against the same rectangles.
        bool HitBox(float x,float y,float w,float h,string text,Action fn) {
            int i=hits.Count;
            hits.Add(new Hit(new RectangleF(x,y,w,h),text,fn));
            if(i==focus) Ink.Rect(g,Color.Transparent,x-2,y-2,w+4,h+4,12,Teal,2);
            return i==hover||i==pressed;
        }
        void Button(float x,float y,float w,float h,string caption,Action click,int mode=0,float size=14) {
            bool hot=HitBox(x,y,w,h,caption,click);
            Color bg=mode==1?Sun:mode==2?InkBlack:mode==3?White:Color.Transparent;
            if(hot)bg=mode==2?Teal:mode==1?Color.FromArgb(255,194,47):Badge;
            if(bg.A>0)Ink.Rect(g,bg,x,y,w,h,Math.Min(h/2,13));
            Ink.Text(g,caption,size,mode==2?White:InkBlack,x+w/2,y+h/2-.5f,mode!=0);
        }
        void WriteLeft(string s,float size,float x,float y,Color color,bool bold=false){Ink.Text(g,s,size,color,x,y,bold,StringAlignment.Near);}
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e); g=e.Graphics;g.Clear(Base); Ink.Set(g);g.ScaleTransform(scale,scale);
            hits.Clear();Header();
            if(page==0)Playground();else if(page==1)Gallery();else Settings();
            Footer();
            if(time<noticeUntil) {
                Ink.Rect(g,InkBlack,213,515,374,38,18);
                Ink.Text(g,notice,14,White,400,534,true);
            }
            g=null;
        }
        void Header(){
            IconMake.Draw(g,24,16,37);WriteLeft("墨墨",22,70,35,InkBlack,true);
            Ink.Rect(g,Color.FromArgb(233,238,231),237,13,326,44,19);
            string[] names={"试玩场","动作图鉴","偏好设置"};
            for(int i=0;i<3;i++){
                int k=i;
                Button(241+i*106,17,106,36,names[i],delegate{Page(k);},page==i?3:0);
            }
            Button(655,14,122,42,"回到桌面  ↗",delegate{Hide();},1);
        }
        void Footer(){
            using(var pen=new Pen(Ink.Line,1))g.DrawLine(pen,23,557,777,557);
            Ink.Oval(g,app.Paused?Color.DarkOrange:Teal,35,585,4.5,4.5);
            WriteLeft(app.Paused?"跟随已暂停":opt.Replace?"小猫指针":"桌面跟随中",13,48,585,InkBlack,true);
            WriteLeft(app.Unsaved?"偏好未能保存，本次运行仍然有效":(app.Shortcut||app.Test?"Ctrl + Alt + M 切换系统指针，关闭窗口可收进托盘。":"右键托盘图标可切换指针，关闭窗口可收进托盘。"),13,142,585,Muted);
            Button(583,567,100,36,app.Paused?"恢复跟随":"暂停跟随",app.TogglePause);
            Button(691,567,85,36,"退出",delegate{app.ExitThread();});
        }
        void FileIcon(PointF p,int index) {
            var old=g.Save();g.TranslateTransform(p.X,p.Y);
            Ink.Rect(g,Color.FromArgb(12,20,36,21),-18,-21,38,49,4);
            using(var path=new GraphicsPath()){
                path.AddPolygon(new[]{new PointF(-18,-24),new PointF(6,-24),new PointF(18,-12),new PointF(18,24),new PointF(-18,24)});
                using(var b=new SolidBrush(Color.White))g.FillPath(b,path);
                using(var pen=new Pen(Ink.Line,1))g.DrawPath(pen,path);
            }
            using(var pen=new Pen(Ink.Line,1.5f)){
                g.DrawLines(pen,new[]{new PointF(6,-24),new PointF(6,-12),new PointF(18,-12)});
                for(int i=0;i<3;i++)g.DrawLine(pen,-12,-6+i*4,11,-6+i*4);
            }
            Ink.Text(g,"TXT",9.5f,Muted,0,13,true);
            if(drag==2 && index==fileIndex) Ink.Rect(g,Teal,-39,27,78,20,4);
            Ink.Text(g,index<0?"meow.txt":"副本 "+(index+1)+".txt",12,drag==2&&index==fileIndex?White:InkBlack,0,37);
            g.Restore(old);
        }
        void Note(){
            var old=g.Save();g.TranslateTransform(note.X,note.Y);
            for(int j=1;j<=7;j++)Ink.Rect(g,Color.FromArgb(5,17,31,21),-j,4-j*.5f,226+2*j,165+2*j,11);
            Ink.Rect(g,White,0,0,226,163,9,Ink.Line);
            Ink.Rect(g,Base,1,1,224,27,8);
            Ink.Oval(g,Color.FromArgb(245,110,98),15,14,5,5);
            Ink.Text(g,"meow.txt",12,InkBlack,113,14,true);
            WriteLeft("meow",14,15,46,InkBlack,true); WriteLeft("meow meow",14,15,66,InkBlack);
            WriteLeft("今日计划",12,15,96,Muted,true);
            WriteLeft("1.  睡个好觉      2.  抓毛线球",13,15,119,InkBlack);
            WriteLeft("3.  再睡一觉",13,15,142,InkBlack);
            g.Restore(old);
        }
        void Thumb(Act a,bool orange,float x,float y,float h,bool ballIcon=false) {
            int key=(int)a+(orange?32:0)+(ballIcon?64:0);
            Bitmap b;
            if(!thumbs.TryGetValue(key,out b)){
                float z=scale*1.1f;
                int n=(int)Math.Ceiling(120*z);
                b=new Bitmap(n,n);thumbs.Add(key,b);
                using(var q=Graphics.FromImage(b)){
                    Ink.Set(q);q.ScaleTransform(n/120f,n/120f);
                    double t=a==Act.Fall||a==Act.Sleep||a==Act.Lie||a==Act.Sit?1:a==Act.Roll?.22:a==Act.Purr?.56:.35;
                    Pose p=Pose.Demo(a,t);
                    if(a==Act.Walk)p.Phase=1.03;
                    cat.Draw(q,p,60,92,65,orange,false);
                    if(ballIcon)Ink.Yarn(q,28,87,.47f,0);
                }
            }
            float k=h/65;
            g.DrawImage(b,x-60*k,y-92*k,120*k,120*k);
        }
        void Tile(float x,float top,float w,float h,Act a,string label,bool on,int i,Action click,bool ballIcon=false,bool toggle=false) {
            bool hot=HitBox(x,top,w,h,label,click);
            if(hot)Ink.Rect(g,Mint,x,top,w,h,14);
            float cx=x+w/2,baseline=top+h-31;
            if(on){
                Ink.Oval(g,Sun,cx,baseline-1,w*.29,6);
                Ink.Oval(g,Sun,cx-7,baseline+1,w*.23,5);
            }
            Thumb(a,toggle?!opt.Orange:opt.Orange,cx,baseline,on?48:45,ballIcon);
            Ink.Text(g,label,13.5f,on?InkBlack:Muted,cx,top+h-13,on);
        }
        int Index(Act a){
            if(a==Act.Run)return 0;if(a==Act.Sit||a==Act.Lie||a==Act.Wake||a==Act.Stretch)return 10;
            if(a==Act.Idle)return -1;
            return Array.IndexOf(map,a);
        }
        void Playground(){
            Ink.Rect(g,Mint,22,77,756,266,20);
            var save=g.Save();
            using(var clip=Ink.Box(22,77,756,266,20))g.SetClip(clip,CombineMode.Intersect);
            using(var brush=new SolidBrush(Color.FromArgb(23,67,97,72))){
                for(int i=0;i<30;i++)for(int j=0;j<10;j++)g.FillEllipse(brush,40+i*25,96+j*25,1.6f,1.6f);
            }
            WriteLeft("拖动毛线球，或双击右侧的文件",13,42,101,Muted);
            FileIcon(paper,-1); for(int i=0;i<copies.Count;i++)FileIcon(copies[i],i);
            if(showNote)Note();
            Pose state=Pose.Demo(Act.Idle,time);
            float x=400,y=260,h=110;
            int on=-1;
            if(preview) {
                double t=time-previewAt;
                var kind=map[action];
                state=Pose.Demo(kind,t);
                if(kind==Act.Walk){
                    // Match the preview's displacement to support-leg travel.
                    double walk=Math.Min(.91,t),dash=Math.Max(0,t-.91);
                    double cycles=walk*1.95+dash*3.1;
                    double dist=(walk*1.95*PawStep.Length(0)+dash*3.1*PawStep.Length(1))*h/70;
                    x=(float)(544-dist);
                    state=new Pose(dash>0?Act.Run:Act.Walk,t,-Math.PI/2,cycles*2*Math.PI);
                }
                if(kind==Act.Drag) {
                    h=82;
                    var reach=Cat.YarnReach(state,h,21);
                    var origin=cat.FeetAt(state,new PointF(ball.X-reach.X,ball.Y-reach.Y),h);
                    x=Clamp(origin.X,75,722);y=Clamp(origin.Y,162,333);
                }
                on=action;
            } else if(!app.Paused && (inside||drag>0)){
                state=app.Mouse.Current;h=app.Test?82:opt.Size;
                var feet=cat.FeetAt(state,pointer,h,opt.HotX,opt.HotY);
                x=Clamp(feet.X,22+.5f*h,778-.5f*h);y=Clamp(feet.Y,77+1.02f*h,343-.13f*h);
                on=Index(state.Kind);
            } else if(!app.Paused && app.Mouse.Current.Kind==Act.Meow && time-app.Mouse.LastInput<1.2){
                state=app.Mouse.Current;on=7;
            }
            Ink.Yarn(g,ball.X,ball.Y,1.18f,angle);
            if(!app.Replacing || !OnStage){
                cat.Draw(g,state,x,y,h,opt.Orange,false);
                if(inside && app.Test && opt.Replace && opt.Dot)PointerFrame.Mark(g,pointer.X,pointer.Y,1);
            }
            
            g.Restore(save);
            for(int i=0;i<12;i++){
                int k=i;
                Tile(29+i%6*124,355+i/6*99,122,91,map[i],i==11&&opt.Orange?"换成黑猫":labels[i],i==on,i,delegate{Preview(k);},i==4,i==11);
            }
        }

        void Seek(float x){playTime=Clamp((x-188)/290,0,1)*Pose.Length[chosen];playing=false;}
        void Gallery(){
            Ink.Rect(g,Mint,22,77,756,224,20);
            WriteLeft(Pose.Names[chosen],20,47,107,InkBlack,true);
            WriteLeft((chosen+1).ToString("00")+" / 17",13,48,134,Muted);
            Button(647,92,113,34,bones?"隐藏骨骼":"显示骨骼",delegate{bones=!bones;},bones?2:3,13);
            cat.Draw(g,Pose.Demo((Act)chosen,playTime),400,259,128,opt.Orange,false,bones);
            Button(29,309,79,36,playing?"暂停":"播放",delegate{playing=!playing;},2,13);
            Button(114,309,59,36,"重播",delegate{playTime=0;playing=true;},0,13);
            float pct=(float)(playTime/Pose.Length[chosen]);
            HitBox(182,309,304,36,"动作进度",delegate{playing=false;playTime=(playTime+.05)%Pose.Length[chosen];});
            Ink.Rect(g,Ink.Line,188,325,290,5,2);
            Ink.Rect(g,Teal,188,325,Math.Max(1,290*pct),5,2);
            Ink.Oval(g,InkBlack,188+290*pct,327,6,6);
            WriteLeft(playTime.ToString("0.00")+" s",13,494,327,Muted);
            for(int i=0;i<3;i++){
                float rate=new[]{.25f,.5f,1f}[i];
                Button(574+i*67,309,64,36,rate.ToString("0.##")+"×",delegate{speed=rate;},rate==speed?1:0,13);
            }
            for(int i=0;i<17;i++){
                int k=i;
                Tile(25+i%9*83+(i>=9?42:0),355+i/9*99,81,91,(Act)i,Pose.Names[i],chosen==i,i,delegate{Pick(k);},i==16);
            }
        }
        void OptionsRow(float y,string title,int[] list,int active,Action<int> set,string unit){
            WriteLeft(title,14,358,y,InkBlack,true);
            for(int i=0;i<list.Length;i++) {
                int val=list[i];
                Button(449+i*66,y-18,63,36,val+unit,delegate{set(val);app.Change();},val==active?1:0,13);
            }
        }
        void Toggle(float x,float y,string caption,bool on,Action fn){
            bool hot=HitBox(x,y-21,193,42,caption,delegate{fn();app.Change();});
            if(hot) Ink.Rect(g,Mint,x,y-21,193,42,13);
            WriteLeft(caption,14,x+6,y,InkBlack);
            Ink.Rect(g,on?Teal:Color.FromArgb(135,146,142),x+144,y-11,40,22,11);
            Ink.Oval(g,White,x+(on?173:155),y,8,8);
        }
        // Preferences: use a fixed, enlarged pose so the target cannot move
        // under the user's hand during adjustment.
        const float previewSize=177,previewX=172,previewBase=322;
        const float barLeft=361,barRight=765;
        readonly RectangleF editor=new RectangleF(57,136,231,211);
        int prefs,editFocus;
        PointF grab;
        bool trialActive;
        static float RowY(int slot){return slot==6?303:slot==7?400:500;}
        public bool FinePointer(Point screen){
            if(page!=2)return false;
            Point px=PointToClient(screen);
            var pt=new PointF(px.X/scale,px.Y/scale);
            return drag>=5||editor.Contains(pt)||SliderAt(pt)>0;
        }
        int SliderAt(PointF pt){
            if(pt.X<barLeft-14||pt.X>barRight+14)return 0;
            for(int slot=prefs==0?6:8;slot<=(prefs==0?7:8);slot++)
                if(Math.Abs(pt.Y-RowY(slot))<=17)return slot;
            return 0;
        }
        PointF PreviewPoint(bool home){
            var feet=cat.FeetAt(Pose.Demo(Act.Idle,1),PointF.Empty,previewSize,
                home?0:opt.HotX,home?0:opt.HotY);
            return new PointF(previewX-feet.X,previewBase-feet.Y);
        }
        void UpdateDrag(PointF at){
            if(drag==5){
                PointF home=PreviewPoint(true);
                opt.HotX=(int)Math.Round(1000*(at.X-grab.X-home.X)/previewSize);
                opt.HotY=(int)Math.Round(1000*(at.Y-grab.Y-home.Y)/previewSize);
            } else {
                double frac=Clamp((at.X-barLeft)/(barRight-barLeft),0,1);
                if(drag==6)opt.TurnSpeed=40+5*(int)Math.Round(frac*32);
                if(drag==7)opt.Sensitivity=(int)Math.Round(frac*100);
                if(drag==8)opt.Loudness=(int)Math.Round(frac*100);
            }
            opt.Sanitize();Invalidate();
        }
        void CommitEdit(){
            if(drag<5)return;
            int slot=drag;drag=0;pressed=-1;
            app.Change();
            if(slot==8 && opt.Sound)app.Speak(true);
        }
        void ResetSpot(){opt.HotX=opt.HotY=0;app.Change();}
        void PrefTab(int i){prefs=i;editFocus=0;hover=focus=-1;Invalidate();}
        void DrawControl(int slot,string label,string value,float fraction,string help){
            float y=RowY(slot),left=barLeft,right=barRight;
            bool over=HitBox(left-10,y-16,right-left+20,32,label,delegate{editFocus=slot;Invalidate();});
            WriteLeft(label,15,left-4,y-29,InkBlack,true);
            Ink.Text(g,value,15,Teal,right+3,y-29,true,StringAlignment.Far);
            float x=left+(right-left)*fraction;
            Ink.Rect(g,Ink.Line,left,y-3,right-left,6,3);
            if(fraction>0)Ink.Rect(g,Teal,left,y-3,Math.Max(1,x-left),6,3);
            if(drag==slot||over)Ink.Oval(g,Color.FromArgb(74,246,186,36),x,y,14,14);
            Ink.Oval(g,InkBlack,x,y,9,9);Ink.Oval(g,Sun,x,y,6.8,6.8);
            WriteLeft(help,12.5f,left-4,y+24,Muted);
        }
        void HotspotEditor(){
            Ink.Rect(g,Mint,22,77,301,463,20);
            WriteLeft("点击位置",16,43,106,InkBlack,true);
            Button(219,90,86,32,"位置复位",ResetSpot,3,12.5f);
            bool hot=HitBox(editor.X,editor.Y,editor.Width,editor.Height,"调整定位点",delegate{editFocus=5;});
            var point=PreviewPoint(false);
            if(drag==5){
                using(var pen=new Pen(Color.FromArgb(80,44,110,89),1){DashStyle=DashStyle.Dash}){
                    g.DrawLine(pen,42,point.Y,303,point.Y);
                    g.DrawLine(pen,point.X,138,point.X,337);
                }
            }
            cat.Draw(g,Pose.Demo(Act.Idle,1),previewX,previewBase,previewSize,opt.Orange,opt.Rim);
            if(hot||drag==5||focus==hits.Count-1)
                Ink.Oval(g,Color.FromArgb(80,255,212,88),point.X,point.Y,15,15);
            Ink.Oval(g,White,point.X,point.Y,10,10);
            Ink.Oval(g,InkBlack,point.X,point.Y,8.6,8.6);
            Ink.Oval(g,Sun,point.X,point.Y,6.6,6.6);
            Ink.Oval(g,InkBlack,point.X,point.Y,1.65,1.65);
            string hint=drag==5?String.Format("横移 {0:+0.0;-0.0;0}    纵移 {1:+0.0;-0.0;0} px",opt.HotX*opt.Size*.001,opt.HotY*opt.Size*.001):
                editFocus==5?"方向键微调 · 双击金点复位":"拖动金点，或点选小猫身上的位置";
            Ink.Text(g,hint,13,Muted,172,362);
            Button(55,395,109,40,"小黑猫",delegate{opt.Orange=false;app.Change();},!opt.Orange?2:3);
            Button(177,395,109,40,"小橘猫",delegate{opt.Orange=true;app.Change();},opt.Orange?1:3);
            Button(55,455,231,42,app.ToyOn?"收起桌面毛线球":"放一个毛线球到桌面",app.ToggleToy,3);
        }
        void Settings(){
            HotspotEditor();
            Ink.Rect(g,Mint,350,85,291,44,18);
            Button(354,89,141,36,"指针与转向",delegate{PrefTab(0);},prefs==0?3:0);
            Button(496,89,141,36,"动作与声音",delegate{PrefTab(1);},prefs==1?3:0);
            Button(655,89,121,36,"恢复默认设置",delegate{app.Opt=new Options();editFocus=0;app.Change();Flash("已恢复默认设置");},0,13);
            if(prefs==0){
                OptionsRow(162,"小猫大小",Options.Sizes,opt.Size,delegate(int i){opt.Size=i;},"");
                Toggle(351,216,"小猫指针",opt.Replace,delegate{opt.Replace=!opt.Replace;});
                if(opt.Replace)Toggle(580,216,"显示定位点",opt.Dot,delegate{opt.Dot=!opt.Dot;});
                else Toggle(580,216,"贴近指针",opt.Near,delegate{opt.Near=!opt.Near;});
                using(var p=new Pen(Ink.Line))g.DrawLine(p,357,245,777,245);
                DrawControl(6,"转向速度",(opt.TurnSpeed/100.0).ToString("0.00")+"×",(opt.TurnSpeed-40)/160f,"往右调，掉头更快。往左调，转弯更舒缓。");
                DrawControl(7,"转向灵敏度",opt.Sensitivity+"%",opt.Sensitivity/100f,"往右调，轻微移动也会转身。往左调，过滤小幅抖动。");
                Ink.Rect(g,Mint,351,461,424,77,16);
                using(var pen=new Pen(Color.FromArgb(148,171,151),1.3f){DashStyle=DashStyle.Dash})
                    g.DrawLine(pen,377,500,749,500);
                Ink.Rect(g,Mint,437,479,252,42,4);
                Ink.Text(g,app.Paused?"恢复跟随后可试转":"在这里左右移动，试试转身",13,Muted,563,500);
                if(trialActive && !app.Paused && !app.Replacing){
                    var at=cat.FeetAt(app.Mouse.Current,pointer,opt.Size,opt.HotX,opt.HotY);
                    cat.Draw(g,app.Mouse.Current,at.X,at.Y,opt.Size,opt.Orange,opt.Rim);
                    if(opt.Replace&&opt.Dot)PointerFrame.Mark(g,pointer.X,pointer.Y,1);
                }
            }else{
                OptionsRow(163,"入睡时间",Options.Times,opt.Rest,delegate(int i){opt.Rest=i;}," 秒");
                Toggle(351,211,"浅色轮廓",opt.Rim,delegate{opt.Rim=!opt.Rim;});
                Toggle(580,211,"加载动画",opt.Busy,delegate{opt.Busy=!opt.Busy;});
                Toggle(351,257,"摇晃反应",opt.Shake,delegate{opt.Shake=!opt.Shake;});
                Toggle(580,257,"滚轮打滚",opt.Wheel,delegate{opt.Wheel=!opt.Wheel;});
                Toggle(351,303,"喵叫音效",opt.Sound,delegate{opt.Sound=!opt.Sound;if(opt.Sound)app.Speak(true);});
                Toggle(580,303,"音量变化反应",opt.Volume,delegate{opt.Volume=!opt.Volume;});
                using(var p=new Pen(Ink.Line))g.DrawLine(p,357,339,777,339);
                WriteLeft("猫咪叫声",15,357,365,InkBlack,true);
                Ink.Text(g,"点击试听并选用",12.5f,Muted,769,365,false,StringAlignment.Far);
                for(int i=0;i<Voices.Names.Length;i++){
                    int k=i;
                    if(i!=opt.Voice)Ink.Rect(g,Mint,355+i*106,389,97,43,13);
                    Button(355+i*106,389,97,43,"▷  "+Voices.Names[i],delegate{
                        opt.Voice=k;app.Change();
                        if(opt.Loudness==0)Flash("猫叫音量为零，拖动下方滑块即可试听");
                        else app.Speak(true);
                    },i==opt.Voice?1:0,14);
                }
                DrawControl(8,"猫叫音量",opt.Loudness+"%",opt.Loudness/100f,"只调整墨墨的声音，不影响系统音量。");
            }
        }
        int Find(PointF p) {for(int i=0;i<hits.Count;i++)if(hits[i].Bounds.Contains(p))return i;return -1;}
        PointF Pos(MouseEventArgs e){return new PointF(e.X/scale,e.Y/scale);}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;inside=false;Invalidate();}
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            var p=pointer=Pos(e);hover=Find(p);
            bool toy=page==0 && field.Contains(p) && (AtBall(p)||FileAt(p)!=-2||OnNote(p));
            Cursor=hover>=0||toy||drag>0?Cursors.Hand:Cursors.Default;
            if(drag>=5){UpdateDrag(p);return;}
            float dx=p.X-prevPointer.X,dy=p.Y-prevPointer.Y;
            if(drag==1){
                ball.X=Clamp(ball.X+dx,48,750);ball.Y=Clamp(ball.Y+dy,104,316);
                vel.X=Clamp(.46f*vel.X+dx,-21,21);vel.Y=Clamp(.46f*vel.Y+dy,-21,21);angle+=dx*2.6;
            }
            if(drag==2){
                PointF f=fileIndex<0?paper:copies[fileIndex];
                f.X=Clamp(f.X+dx,65,736);f.Y=Clamp(f.Y+dy,110,294);
                if(fileIndex<0)paper=f;else copies[fileIndex]=f;
            }
            if(drag==3){note.X=Clamp(note.X+dx,29,545);note.Y=Clamp(note.Y+dy,84,172);}
            if(drag==4)Seek(p.X);
            prevPointer=p;Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            var p=prevPointer=pointer=Pos(e);focus=-1;pressed=Find(p);editFocus=0;
            if(page==2 && e.Button==MouseButtons.Left){
                int which=editor.Contains(p)?5:SliderAt(p);
                if(which>0){
                    pressed=-1;editFocus=which;
                    if(which==5){
                        PointF dot=PreviewPoint(false);
                        float dx=p.X-dot.X,dy=p.Y-dot.Y;
                        bool close=dx*dx+dy*dy<=225;
                        if(e.Clicks==2&&close){ResetSpot();return;}
                        grab=close?new PointF(dx,dy):PointF.Empty;
                    }
                    drag=which;Capture=true;UpdateDrag(p);return;
                }
            }
            if(page==0 && field.Contains(p)){
                preview=false;action=-1;
                if(AtBall(p)&&e.Button==MouseButtons.Left){drag=1;vel=PointF.Empty;paw=PointF.Empty;}
                else if(OnNote(p)){
                    if(p.Y<note.Y+30 && p.X<note.X+30)showNote=false;
                    else if(p.Y<note.Y+30)drag=3;
                } else {
                    fileIndex=FileAt(p);
                    if(fileIndex!=-2){
                        if(e.Button==MouseButtons.Right)fileMenu.Show(this,e.Location);
                        else if(e.Clicks==2)OpenFile();
                        else drag=2;
                    }
                }
            }
            if(page==1 && pressed>=0 && hits[pressed].Text=="动作进度"){drag=4;Seek(p.X);}
            if(drag>0)Capture=true;
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            base.OnMouseCaptureChanged(e);
            if(!Capture){CommitEdit();drag=0;}
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(drag>=5){UpdateDrag(Pos(e));CommitEdit();Capture=false;return;}
            int which=pressed;pressed=-1;
            bool wasDrag=drag!=0;drag=0;Capture=false;
            if(!wasDrag && which>=0 && which==Find(Pos(e)) && e.Button==MouseButtons.Left && hits[which].Text!="动作进度")hits[which].Click();
            if(!IsDisposed)Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message m,Keys key){
            if(key==Keys.Escape){if(page==0 && showNote){showNote=false;Invalidate();}else Hide();return true;}
            if(key==Keys.F1){Page(0);return true;}if(key==Keys.F2){Page(1);return true;}if(key==Keys.F3){Page(2);return true;}
            if(page==2 && (key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down)){
                int which=editFocus;
                if(focus>=0&&focus<hits.Count){
                    string label=hits[focus].Text;
                    which=label=="调整定位点"?5:label=="转向速度"?6:label=="转向灵敏度"?7:label=="猫叫音量"?8:0;
                }
                if(which>=5){
                    int sign=key==Keys.Up||key==Keys.Right?1:-1;
                    if(which==5){
                        if(key==Keys.Left||key==Keys.Right)opt.HotX+=sign*5;
                        else opt.HotY-=sign*5;
                    }else if(which==6)opt.TurnSpeed+=5*sign;
                    else if(which==7)opt.Sensitivity+=sign;
                    else opt.Loudness+=sign;
                    opt.Sanitize();app.Change();return true;
                }
            }
            if(key==Keys.Tab||key==(Keys.Shift|Keys.Tab)){
                editFocus=0;
                if(hits.Count>0){focus=(focus+(key==Keys.Tab?1:hits.Count-1)+hits.Count)%hits.Count;AccessibleName=hits[focus].Text;Invalidate();}
                return true;
            }
            if(page==1&&(key==Keys.Left||key==Keys.Right)){
                playing=false;playTime=Math.Max(0,Math.Min(Pose.Length[chosen],playTime+(key==Keys.Left?-.03333:.03333)));Invalidate();return true;
            }
            if(key==Keys.Enter||key==Keys.Space){
                if(focus>=0&&focus<hits.Count)hits[focus].Click();
                else if(page==1)playing=!playing;
                else if(page==0)Preview(7);
                if(!IsDisposed)Invalidate();return true;
            }
            return base.ProcessCmdKey(ref m,key);
        }
    }
}
