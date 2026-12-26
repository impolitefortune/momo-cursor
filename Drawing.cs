using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Collections.Generic;


namespace Momo {
    // All drawing is in local units. No bitmaps are required to animate the cat.
    public static class Ink {
        public static readonly Color Dark=Color.FromArgb(24,29,27);
        public static readonly Color Gold=Color.FromArgb(255,210,89);
        public static readonly Color Paper=Color.FromArgb(242,245,238);
        public static readonly Color Grey=Color.FromArgb(86,99,93);
        public static readonly Color Line=Color.FromArgb(212,220,211);
        public static void Set(Graphics g) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        }
        public static void Oval(Graphics g,Color c,double x,double y,double rx,double ry) {
            using(var b=new SolidBrush(c))g.FillEllipse(b,(float)(x-rx),(float)(y-ry),(float)(rx*2),(float)(ry*2));
        }
        public static GraphicsPath Box(float x,float y,float w,float h,float r) {
            GraphicsPath p=new GraphicsPath(); float d=Math.Min(2*r,Math.Min(w,h));
            if(d<=0) p.AddRectangle(new RectangleF(x,y,w,h));
            else {
                p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
                p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
                p.CloseFigure();
            }
            return p;
        }
        public static void Rect(Graphics g,Color c,float x,float y,float w,float h,float r,Color stroke=default(Color),float width=1) {
            using(var path=Box(x,y,w,h,r)) {
                if(c.A>0) using(var b=new SolidBrush(c))g.FillPath(b,path);
                if(stroke.A>0) using(var pen=new Pen(stroke,width)) g.DrawPath(pen,path);
            }
        }
        public static void Text(Graphics g,string s,float size,Color c,float x,float y,bool bold=false,StringAlignment align=StringAlignment.Center,string font="Microsoft YaHei UI") {
            using(var f=new Font(font,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(c))
            using(var fmt=new StringFormat{Alignment=align,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})g.DrawString(s,f,b,x,y,fmt);
        }
        public static void Yarn(Graphics g,float x,float y,float zoom,double rotation) {
            GraphicsState save=g.Save();
            g.TranslateTransform(x,y); g.ScaleTransform(zoom,zoom);
            Oval(g,Color.FromArgb(25,41,32,9),2,18,18,3);
            using(var p=new Pen(Color.FromArgb(202,144,40),2.2f)) {
                p.EndCap=LineCap.Round;
                g.DrawBezier(p,3,13,15,26,21,10,30,17);
                g.DrawBezier(p,30,17,36,21,37,22,42,20);
            }
            g.RotateTransform((float)rotation);
            Oval(g,Color.FromArgb(188,128,29),0,0,18.6,18.6);
            Oval(g,Color.FromArgb(240,183,46),0,-.9,18,17.8);
            using(var clip=new GraphicsPath()) {
                clip.AddEllipse(-17,-18,34,34); g.SetClip(clip,CombineMode.Intersect);
                for(int i=0;i<3;i++) {
                    using(var p=new Pen(Color.FromArgb(184,129,24),1.4f))
                    using(var light=new Pen(Color.FromArgb(255,223,117),1.3f))
                    for(int j=0;j<4;j++) {
                        float a=2+j*4;
                        g.DrawBezier(p,-19,a-9,-14,a+8,10,a+10,19,a-1);
                        g.DrawBezier(light,-19,a-10.4f,-14,a+6.6f,10,a+8.6f,19,a-2.4f);
                    }
                    g.RotateTransform(120);
                }
            }
            g.Restore(save);
        }
    }

    public sealed class Cat {
        const double Pi=Math.PI;
        static double Clamp(double x) {return Math.Max(0,Math.Min(1,x));}
        static double Ease(double v) { v=Clamp(v);return v*v*(3-2*v); }
        static double S(double x) { return Math.Sin(x); }
        static double C(double x) { return Math.Cos(x); }
        static PointF P(double x,double y) {return new PointF((float)x,(float)y);}
        static PointF Plus(PointF p,double x,double y) {return P(p.X+x,p.Y+y);}
        static PointF Between(PointF a,PointF b,double f) { return Plus(a,(b.X-a.X)*f,(b.Y-a.Y)*f); }
        static readonly Color Black=Color.FromArgb(12,14,18), Orange=Color.FromArgb(241,137,54);
        static readonly Color Edge=Color.FromArgb(215,255,255,250);
        static readonly Color Shadow=Color.FromArgb(11,38,38,33);
        Graphics g; Pose p; bool ginger, outline, bones;
        Color fur,far,light;
        double faceYaw,hipYaw,tailYaw,sprawl,turn;
        double time, yaw, side, front, gaitWeight, bounce, quiet, sleep, sit, bow, blink, lift, dizzy, raised, dragging, upside, curl, breathe, twirl, rub, tilt, tiltHead;
        PointF head,chest,hip,tailBase,tip,c1,c2;
        readonly PointF[] socket=new PointF[4],joint=new PointF[4],toe=new PointF[4];
        readonly int[] order=new int[4];
        Act a;
        // The pointer sits in the lower chest, just above the front leg roots.
        // Do not pin it to alternating toes or the shoulder bob of each stride.
        public PointF FeetAt(Pose pose,PointF mouse,float height,int optX=0,int optY=0){
            p=pose;a=p.Kind;time=Math.Max(0,p.T);Compute();
            double x=side*(10.2+bow*3.8);
            double y=-19.1+front*4.4+quiet*8.6+bow*5.3-raised*9.4-sit*2;
            if(a==Act.Fall){x*=.85;y=-17.7;}
            if(a==Act.Roll){x=0;y=-23;}
            if(a==Act.Purr){x*=.7;y=-18;}
            // Keep a user-selected offset proportional at every DPI and size.
            // The vertical range folds with the cat while sleeping or lying down.
            double folded=1-.47*quiet-.40*upside-.19*bow;
            return P(mouse.X-(x/70+optX*.001)*height,mouse.Y-(y/70+optY*.001*folded)*height);
        }
        public static PointF YarnReach(Pose pose,float height,float radius){
            double d=pose.Crouch;
            // The paw extends in perspective. In rear view it pulls the ball
            // beyond the muzzle, and in front view it reaches towards the viewer.
            double z=C(pose.Angle);
            return P(d*S(pose.Angle)*(.37*height+radius*.78),
              d*(.10*height+z*(.26*height+radius*.92)-Math.Pow(Math.Max(0,-z),7)*height*.175));
        }
        public void Draw(Graphics target, Pose pose, float x,float baseline,float height,bool orange=false,bool rim=false,bool skeleton=false,bool shadow=true) {
            g=target; p=pose; a=p.Kind; time=Math.Max(0,p.T); ginger=orange; bones=skeleton;
            fur=orange?Orange:Black; far=orange?Color.FromArgb(197,84,29):Color.FromArgb(5,6,9);
            light=orange?Color.FromArgb(255,164,72):Color.FromArgb(20,22,27);
            Compute();
            GraphicsState old=g.Save(); g.TranslateTransform(x,baseline);g.ScaleTransform(height/70,height/70);
            double wide=14+11*Math.Abs(side)+quiet*7+upside*11;
            if(shadow)for(int j=0;j<5;j++)Ink.Oval(g,Shadow,sprawl*5,1,wide+j*1.8,2+j*.85);
            if(upside>.01){
                Color shade=Color.FromArgb((int)(upside*52),25,25,31);
                Ink.Oval(g,shade,sprawl*5,.35,36,2.4);
                Ink.Oval(g,shade,sprawl*25,.2,13,1.55);
            }
            g.TranslateTransform(0,(float)(-lift));
            if(Math.Abs(tilt)>.001) {
                g.TranslateTransform(0,(float)(-24-upside*2)); g.RotateTransform((float)tilt); g.TranslateTransform(0,24);
            }
            if(rim) {outline=true; Body();}
            outline=false; Body();
            if(bones) Skeleton();
            g.Restore(old);
            old=g.Save();g.TranslateTransform(x,baseline);g.ScaleTransform(height/70,height/70);
            Extras(rim); g.Restore(old);
        }
        void Compute() {
            double t=time;
            bool moving=a==Act.Walk||a==Act.Run;
            bool run=a==Act.Run;
            double wake=a==Act.Wake?1-Ease(t/.55):0;
            sleep=a==Act.Sleep?Ease(t/.48):wake;
            quiet=a==Act.Lie?Ease(t/.54):a==Act.Sleep?1:wake;
            dragging=p.Crouch;
            sit=a==Act.Sit?Ease(t/.38):a==Act.Load?1:a==Act.Lie?1-quiet:0;
            bow=a==Act.Stretch?Ease(t/.36)*(1-Ease((t-1.02)/.46)):dragging*.68;
            double paw=a==Act.Left||a==Act.Right||a==Act.Both?1:0;
            raised=paw*Ease(t/.079)*(1-(p.Clock>=0?Ease((t-.18)/.20):Ease((t-.4)/.25)));
            rub=a==Act.Purr?S(Pi*Clamp(t/1.52)):0;
            double roll=a==Act.Roll?Ease(t/.53):0;
            curl=a==Act.Roll?Ease(t/.12)*(1-Ease((t-.45)/.21)):0;
            twirl=a==Act.Fall?Ease(t/.55):a==Act.Purr?Ease(t/1.45):0;
            upside=a==Act.Fall?Ease((t-.41)/.24)*(1-Ease((t-1.40)/.38)):0;
            sprawl=-p.Dir*upside;
            dizzy=a==Act.Fall?Ease((t-.45)/.18)*(1-Ease((t-1.65)/.22)):0;
            yaw=p.Angle;
            if(a==Act.Fall){
                double target=-1.31*p.Dir;
                double arc=Math.Atan2(S(target-p.FallStart),C(target-p.FallStart));
                yaw=p.FallStart+twirl*(arc+Pi*2*p.Dir);
                yaw+=Math.Atan2(S(p.Angle-yaw),C(p.Angle-yaw))*Ease((t-1.49)/.41);
            }
            if(a==Act.Purr) yaw=.16+twirl*2*Pi;
            if(a==Act.Roll) yaw=.65;
            if(a==Act.Stretch && p.Clock<0) yaw=(S(yaw)>.05?1:-1)*1.17;
            if(paw>0 && p.Clock<0){
                double direction=(a==Act.Left?1:a==Act.Right?-1:0)*.27;
                double diff=direction-yaw;
                yaw+=Math.Atan2(S(diff),C(diff))*Ease(raised*1.7);
            }
            if(p.Clock<0&&(a==Act.Meow||a==Act.Load)) yaw=-.18;
            if(quiet>0) yaw=yaw*(1-quiet)-.97*quiet;
            side=S(yaw);front=C(yaw);
            double flex=(a==Act.Fall||a==Act.Roll||a==Act.Purr?0:1-quiet)*(1-raised);
            turn=flex*p.Turn;
            faceYaw=Math.Atan2(S(yaw+p.Look*flex),C(yaw+p.Look*flex))*(1-upside*.89);
            hipYaw=yaw+p.Rear*flex;
            tailYaw=yaw+p.Tail*flex;
            gaitWeight=(moving||a==Act.Drag)?Clamp(p.Rate)*(1-.55*dragging)*(1-.48*Math.Abs(turn)):0;
            double gait=p.Phase, runMix=p.Gallop*gaitWeight;
            breathe=S((p.Clock>=0?p.Clock:t)*3.1)*.78*(1-gaitWeight*.8);
            bounce=(.75-.75*C(2*gait-.48))*gaitWeight+(1.22-1.22*C(2*gait+.75))*runMix;
            lift=bounce+8*S(roll*Pi)+5*raised;
            tilt=p.Dir*(360*roll)+rub*12*S(t*11);
            double swing=gaitWeight*S(gait)*1.25+runMix*S(gait+.7)*2.4;
            double spine=runMix*(.6+1.7*C(gait-.8));
            double hightail=bow*2-quiet*12-sit*10;
            hip=P(-(13+spine)*S(hipYaw)*(1-curl*.66),-19-C(hipYaw)*5-hightail+swing*.5);
            chest=P((12+bow*4+spine)*side*(1-curl*.62),-22+front*5+quiet*10+bow*10-raised*9-sit*2-swing*.5);
            head=P(chest.X+(4+8*bow+2*quiet)*S(faceYaw)*(1-curl)+turn*1.8*front,
                chest.Y-16+breathe+quiet*10+bow*5+curl*10-raised*1.6+runMix*3+bounce*.22+1.8*Math.Abs(turn));
            head=Plus(head,rub*4*S(7*t),rub*5*C(7*t)+(a==Act.Meow?-3*S(Clamp(t/.85)*Pi):0));
            tiltHead=quiet*(-12)+8*S(t*6)*rub+raised*side*18-2.1*side+dragging*S(t*10)*2+turn*8;
            if(upside>0){
                // Roll onto the side by folding the limbs and lowering each joint.
                // The back, cheek and tail rest on the same plane as the shadow.
                double f=-p.Dir;
                double squash=1.5*Math.Exp(-Math.Pow((t-.647)/.051,2));
                hip=Between(hip,P(-14*f,-10.9+squash*.5),upside);
                chest=Between(chest,P(6.7*f,-10.6+squash*.36),upside);
                head=Between(head,P(25*f,-15.9+squash*.53+.39*S(7*t)),upside);
                tiltHead=tiltHead*(1-upside)+upside*f*(85+2.6*S(t*8));
            }
            if(a==Act.Wake)tiltHead+=S(17*t)*9*(1-wake);
            blink=Clamp((.083-Math.Abs((t+1.75)%3.7-1.84))/.048);
            if(moving||raised>0||a==Act.Meow||a==Act.Drag)blink=0;
            blink=Math.Max(blink,Math.Max(sleep,rub));
            TailPoints();
            for(int i=0;i<4;i++) LimbPoints(i,run);
            if(a==Act.Fall){
                // Maintain support through the two handoffs from paws to belly
                // and from belly back to paws, including intermediate frames.
                double floor=Math.Max(hip.Y+11.3,chest.Y+11.5);
                for(int i=0;i<4;i++)floor=Math.Max(floor,toe[i].Y+4.5);
                lift=Math.Min(0,floor-.65);
            }
            // Painter's algorithm, from the far paws to the near paws.
            for(int i=0;i<4;i++) {
                int k=i;while(k>0 && socket[order[k-1]].Y>socket[i].Y) {order[k]=order[k-1]; k--;}
                order[k]=i;
            }
        }
        void TailPoints() {
            double t=p.Clock>=0?p.Clock:time;
            double waves=S(t*3.8+p.Phase*.32), wave2=S(t*3.8+p.Phase*.32-1.2);
            double outX=-S(tailYaw), rest=Math.Max(sit,quiet), swish=(9+6*Math.Abs(front))*waves;
            tailBase=Plus(hip,-S(hipYaw)*5,-2);
            double stream=Clamp(p.Gallop*gaitWeight+Math.Abs(turn)*.44);
            PointF up=Plus(tailBase,outX*(12+12*stream)+swish*(1-.65*stream),-40+wave2*4+7*Math.Abs(side)+stream*11);
            PointF down=P((27+7*sit)*(side>.55?-1:1),-1-3*S(t*2));
            if(quiet>0) down=P(-20,-3);
            tip=Between(up,down,rest);
            c1=Between(Plus(tailBase,outX*9,-6),Plus(tailBase,12,8),rest);
            c2=Between(Plus(up,-swish*.15+outX*2+6*wave2,10),Plus(down,quiet*64+wave2*4,quiet*6+4),rest);
            if(curl>0) {
                double k=Clamp(curl);
                c1=Between(c1,Plus(hip,-24,-8),k);
                c2=Between(c2,Plus(hip,-22,-32),k);
                tip=Between(tip,Plus(chest,0,-16),k);
                }
            if(upside>0) {
                double f=-p.Dir;
                tailBase=Between(tailBase,P(-18*f,-8),upside);
                c1=Between(c1,P(-25*f,-1),upside);
                c2=Between(c2,P(-37*f,-1),upside);
                tip=Between(tip,P(-47*f,-4.6+2.55*S(time*9)),upside);
            }
        }
        void LimbPoints(int i,bool run) {
            bool fore=i>=2; int lr=i%2==0?-1:1;
            PawStep ground=PawStep.At(p.Phase,i,p.Gallop);
            double angleOffset=fore?1:-1;
            PointF anchor=fore?chest:hip;
            double r=fore?7.2:8.1;
            double legYaw=fore?yaw:hipYaw,ls=S(legYaw),lf=C(legYaw);
            socket[i]=Plus(anchor,lr*lf*r,-lr*ls*r*.36+1);
            double step=ground.Forward*gaitWeight, pick=ground.Height*gaitWeight;
            double footBase=-4+angleOffset*lf*4.5-ls*lr*3;
            double origin=(fore?12:-13)*ls+lr*lf*r;
            double baseX=socket[i].X+(origin-socket[i].X)*gaitWeight;
            double plant=turn*lr*angleOffset;
            PointF foot=P(baseX+ls*step+lr*lf*1.6+lf*plant*2.3,footBase+bounce-pick+lf*step*.36-2.5*Math.Max(0,plant));
            if(sit>0 && !fore) foot=Between(foot,P(lr*11,-3.8),sit);
            if(quiet>0) foot=Between(foot,Plus(anchor,lr*3+side*7,fore?7:2),quiet);
            if(fore) {
                if(bow>0){
                    double reach=38+3*lr+.3*step;
                    double extension=Math.Max(bow,dragging*.94);
                    double zLift=dragging*(front*13.5-1.4+S(time*8+lr)*1.4);
                    foot=Between(foot,P(reach*side+lr*front*(8+dragging*3.2),-3-(lr==1?0:2)+zLift),extension);
                }
                if(raised>0) {
                    bool up=a==Act.Both||(a==Act.Left?lr>0:lr<0);
                    foot=Between(foot,Plus(chest,lr*(up?29:10),up?-9-4*S(time*10):12),raised);
                }
            }
            if(curl>0)foot=Between(foot,Plus(chest,lr*5,-2),curl);
            if(upside>0){
                double kick=S(time*14+i*1.9)*Math.Exp(-Math.Max(0,time-.64)*2.8);
                socket[i]=Between(socket[i],Plus(anchor,lr*3,-3.5),upside);
                foot=Between(foot,Plus(anchor,lr*4.1+(fore?3:-4)*p.Dir+kick*2,-17-lr*3+kick*3.3),upside);
            }
            toe[i]=foot;
            double bend=fore?-(2.6+pick*.51):(4.15+pick*.55);
            joint[i]=Plus(Between(socket[i],foot,fore?.53:.46),side*bend,-1.2-pick*.21);
        }

        void Blob(Color c,PointF pt,double x,double y) {
            Ink.Oval(g,outline?Edge:c,pt.X,pt.Y,x+(outline?1.7:0),y+(outline?1.7:0));
        }
        void Fill(GraphicsPath path, Color c) {
            if(outline)using(var pen=new Pen(Edge,3.4f){LineJoin=LineJoin.Round}) g.DrawPath(pen,path);
            using(var b=new SolidBrush(outline?Edge:c))g.FillPath(b,path);
        }
        // Sample a cubic centre-line and construct both sides of a tapered tube.
        void Tube(PointF start, PointF c, PointF d, PointF end,double r1,double r2,Color color,int n=12) {
            PointF[] v=new PointF[(n+1)*2];
            for(int i=0;i<=n;i++) {
                double t=i/(double)n,s=1-t, r=r1+(r2-r1)*t;
                PointF m=Between(Between(start,c,t),Between(c,d,t),t);
                PointF q=Between(Between(c,d,t),Between(d,end,t),t);
                PointF center=Between(m,q,t);
                double dx=q.X-m.X,dy=q.Y-m.Y; double length=Math.Max(.0001,Math.Sqrt(dx*dx+dy*dy));
                v[i]=Plus(center,dy*r/length,-dx*r/length); v[2*n+1-i]=Plus(center,-dy*r/length,dx*r/length);
            }
            using(var path=new GraphicsPath()){path.AddPolygon(v); Fill(path,color);}
            Blob(color,start,r1,r1); Blob(color,end,r2,r2);
        }
        void Leg(int i,bool near) {
            Color col=near?fur:far;
            Tube(socket[i],joint[i],joint[i],toe[i],i<2?6.8:5.3,4.08,col,5);
            if(i<2)Blob(col,Plus(socket[i],0,2),7.9,8.3);
            Blob(col,Plus(toe[i],side*gaitWeight*.9,0),4.7+gaitWeight*.56,4.5-gaitWeight*.36);
            if(!outline && raised>.72 && toe[i].Y<chest.Y) {
                PointF b=toe[i];
                Ink.Oval(g,Color.FromArgb(224,146,138),b.X,b.Y+.8,1.75,1.43);
                for(int k=-1;k<=1;k++)Ink.Oval(g,Color.FromArgb(240,173,149),b.X+1.9*k,b.Y-1.5+Math.Abs(k)*.47,.65,.8);
            }
        }
        void Tail() {Tube(tailBase,c1,c2,tip,4.3,1.75,fur,18);}
        void Body() {
            if(front>=-.25 && sleep<.93) Tail();
            for(int i=0;i<2;i++) Leg(order[i],false);
            if(C(faceYaw)<-.35) Face();
            Tube(hip,Plus(hip,side*8,-1),Plus(chest,-side*8,1),chest,12.4,11.6,fur,8);
            Blob(fur,hip,13+sit*2,11.3);
            Blob(fur,chest,12.3,11.5);
            Tube(chest,Between(chest,head,.5),Between(chest,head,.67),head,10,11.8,fur,6);
            if(ginger&&!outline&&Math.Abs(side)>.3) {
                for(int i=0;i<3;i++) {
                    PointF s=Plus(Between(hip,chest,.20+i*.22),0,-10);
                    Tube(s,Plus(s,0,2),Plus(s,1,5),Plus(s,side*1.5,7-i),1.7,.5,far,4);
                }
            }
            for(int i=2;i<4;i++)Leg(order[i],true);
            if(C(faceYaw)>=-.35)Face();
            if(front<-.25 || sleep>=.93)Tail();
        }
        void Face() {
            GraphicsState save=g.Save();
            g.TranslateTransform(head.X,head.Y);
            g.RotateTransform((float)tiltHead);
            double look=S(faceYaw)*(1-quiet*.72)*(1-raised), ear=1.5*S((p.Clock>=0?p.Clock:time)*3.8)+2*rub;
            float e=(float)(look*3), fold=(float)(sleep*5+rub*4);
            using(var h=new GraphicsPath()){
                // Tall ears, a shallow dip between them and a softly squared muzzle.
                h.AddBezier(-17,-1,-17,-7,-16,-10,-15+e,-14);
                h.AddBezier(-15+e,-14,-15+e,-19,-14+e,-28+fold,-12+e,-28+fold);
                h.AddBezier(-12+e,-28+fold,-10+e,-28+fold,-6+e,-20,-3+e,-16);
                h.AddBezier(-3+e,-16,0,-16.5f,2,-16.5f,4+e,-16);
                h.AddBezier(4+e,-16,7+e,-20,10+e,(float)(-27+ear)+fold,12+e,(float)(-27+ear)+fold);
                h.AddBezier(12+e,(float)(-27+ear)+fold,14+e,-26+fold,15+e,-15,15.2f,-10);
                h.AddBezier(15.2f,-10,19,0,17,8,10.3f,11);
                h.AddBezier(10.3f,11,4,14,-6,14,-11,10.6f);
                h.AddBezier(-11,10.6f,-15,8.6f,-18,5,-17,-1);
                h.CloseFigure(); Fill(h,fur);
            }
            if(!outline && C(faceYaw)>-.32) {
                using(var b=new SolidBrush(ginger?Color.FromArgb(227,111,75):Color.FromArgb(45,38,45))) {
                    for(int i=-1;i<=1;i+=2) {
                        PointF[] tri={P(11.9*i+e,-22+fold),P(13*i+e,-12),P(7.7*i+e,-15)};
                        g.FillPolygon(b,tri);
                    }
                }
                if(ginger) for(int i=-1;i<=1;i++)Ink.Oval(g,far,i*4+look*5,-12,1.2,i==0?4:2.5);
                for(int i=-1;i<=1;i+=2) {
                    double z=(1-Math.Max(0,i*look)*.87)*Ease((C(faceYaw)+.32)/.34);
                    if(i*look>.83 || z<.15)continue;
                    double x=(1-.5*look*look)*7.2*i+look*12.3, y=-.9+look*i*1.2;
                    double h=(1-blink)*5*Ease((C(faceYaw)+.30)/.30);
                    Color gold=ginger?Color.FromArgb(255,249,196):Color.FromArgb(245,221,118);
                    if(dizzy>.18) {
                        using(var pen=new Pen(gold,1.45f)){
                            g.DrawLine(pen,P(x-3,y-3),P(x+3,y+3));g.DrawLine(pen,P(x-3,y+3),P(x+3,y-3));
                        }
                    } else if(h<1.4) {
                        using(var pen=new Pen(gold,1.45f){StartCap=LineCap.Round,EndCap=LineCap.Round})
                            g.DrawBezier(pen,P(x-3.4*z,y),P(x-1.5*z,y+(rub>.22?-3:2)),P(x+1.5*z,y+(rub>.22?-3:2)),P(x+3.4*z,y));
                    } else {
                        Ink.Oval(g,gold,x,y,4.7*z,h);
                        Ink.Oval(g,Color.FromArgb(10,11,12),x+look*.52,y-.2,3.45*z,h*.79);
                        Ink.Oval(g,Color.White,x-1.3*z,y-h*.44,.94*z,.92);
                    }
                }
                double nose=look*14;
                Ink.Oval(g,ginger?Color.FromArgb(110,60,41):Color.FromArgb(189,143,130),nose,3.6,1.47,1.02);
                if(a==Act.Meow) {
                    double height=4*S(Pi*Clamp((time-.03)/.76));
                    Ink.Oval(g,Color.FromArgb(222,119,125),nose,6.8,2.7,height+.2);
                }
            }
            g.Restore(save);
        }
        void Skeleton() {
            using(var pen=new Pen(Color.FromArgb(104,242,208),1.03f)){
                g.DrawLines(pen,new[]{hip,chest,head});
                g.DrawBezier(pen,tailBase,c1,c2,tip);
                for(int i=0;i<4;i++) {
                    g.DrawLines(pen,new[]{i<2?hip:chest,socket[i],joint[i],toe[i]});
                    foreach(var pos in new[]{socket[i],joint[i],toe[i]})Ink.Oval(g,Ink.Gold,pos.X,pos.Y,1.55,1.55);
                }
                foreach(var pos in new[]{hip,chest,head,tip})Ink.Oval(g,Color.White,pos.X,pos.Y,1.9,1.9);
            }
        }
        void Extras(bool rim) {
            Color contrast=rim?Color.FromArgb(252,191,72):Ink.Grey;
            if(a==Act.Sleep && sleep>.25) {
                for(int i=0;i<2;i++) {
                    double z=(time*.57+i*.5)%1;
                    Ink.Text(g,"z",(float)(10+5*z),Color.FromArgb((int)(240*S(z*Pi)),contrast),(float)(10+14*z),(float)(-32-20*z),true);
                }
            }
            if(a==Act.Meow && time<.97) {
                float top=-87-(float)(4*S(time*Pi));
                Ink.Rect(g,Color.White,-26,top,50,19,9,Ink.Dark,1.4f);
                Ink.Text(g,"喵 ~",12,Ink.Dark,-1,top+9.2f,true);
            }
            if(a==Act.Load) {
                for(int i=0;i<8;i++) {
                    double q=i*Pi/4+time*5;
                    Ink.Oval(g,Color.FromArgb(55+i*27,233,166,41),25+S(q)*8,-51-C(q)*8,2,2);
                }
            }
            if(dizzy>.35) {
                for(int i=0;i<3;i++){
                    double q=time*6+i*2*Pi/3;
                    Ink.Text(g,"✦",12,Color.FromArgb(236,166,15),(float)(15*C(q)+head.X*.83),(float)(head.Y-27-lift+4*S(q)),true,StringAlignment.Center,"Segoe UI Symbol");
                }
            }
        }
    }
}
