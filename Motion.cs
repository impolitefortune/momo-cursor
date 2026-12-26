using System;
using System.Drawing;
using System.Collections.Generic;

namespace Momo {
    // Angle 0 looks at the viewer. Positive angles turn the muzzle to the right.
    public enum Act { Idle, Walk, Run, Sit, Load, Lie, Sleep, Wake, Left, Right, Both, Fall, Purr, Stretch, Meow, Roll, Drag }
    public struct Pose {
        public Act Kind;
        public double T, Angle, Phase, Rate, Gallop, Clock;
        public int Dir;
        public double Look,Rear,Tail,Turn,Crouch,FallStart;
        public Pose(Act a,double time,double angle,double phase,int direction=1,double rate=1) {
            Kind=a; T=time; Angle=angle; Phase=phase; Dir=direction; Rate=rate;
            Gallop=a==Act.Run?1:0; Clock=-1;
            Look=Rear=Tail=Turn=0; Crouch=a==Act.Drag?1:0; FallStart=.2;
        }
        public static readonly string[] Names={"站立","慢走","奔跑","坐下","加载","趴下","熟睡","醒来","左爪","右爪","双爪","转圈摔倒","蹭一蹭","伸懒腰","喵叫","打滚","扑抓"};
        public static readonly double[] Length={3.6,1.55,1.25,2.6,2,2.2,3.8,1.1,.72,.72,.8,1.9,1.52,1.6,1.2,.72,1.5};
        public static Pose Demo(Act a,double t) {
            double yaw=.28;
            if(a==Act.Walk||a==Act.Run||a==Act.Drag||a==Act.Stretch) yaw=-1.18;
            if(a==Act.Meow||a==Act.Load) yaw=-.36;
            if(a==Act.Roll) yaw=1;
            if(a==Act.Drag)yaw=-1.2+(t-.35)*Math.PI*2/Length[(int)a];
            return new Pose(a,t,yaw,t*Math.PI*2*(a==Act.Run?4/1.25:3/1.55));
        }
    }

    // A paw travels backwards relative to the torso throughout ground contact.
    // During the swing it lifts, reaches forward and lands on the next footprint.
    internal struct PawStep {
        public double Forward,Height;
        public bool Planted;
        public static double Length(double run){return 2*(9.3+run*4.8)/(.62-.235*run);}
        public static PawStep At(double phase,int leg,double run){
            bool fore=leg>=2,second=(leg&1)!=0;
            double landing=(fore?.23+.25*run:0)+(second?.5-.355*run:0);
            double u=phase/(Math.PI*2)-landing; u-=Math.Floor(u);
            double contact=.62-.235*run, reach=9.3+run*4.8;
            if(u<contact)return new PawStep{Forward=reach*(1-2*u/contact),Height=0,Planted=true};
            double swing=(u-contact)/(1-contact);
            double lift=Math.Sin(swing*Math.PI);
            return new PawStep{
                Forward=reach*(2*swing*swing*(3-2*swing)-1),
                Height=(fore?6.7:5.9)*(1+.55*run)*lift*lift
            };
        }
    }

    // All times are monotonic seconds, all gesture thresholds are in logical pixels.
    public sealed class Motion {
        public Pose Current;
        public int RestSeconds=18;
        public bool Shake=true;
        public double CatHeight=56;
        public int TurnSpeed=100,Sensitivity=50;
        public double Speed, LastInput;
        double heading,omega,neck,pelvis,tail,crouch,fallStart;
        double prev, angle, phase, lastMove=-10, clickTime=-10, until=-1, forcedAt, lastFall=-10, lastNuzzle=-10;
        double dxSum,dySum,dirX,dirY,lastTurn;
        int sign=1;
        bool ready, held,dragging,running,rollAgain;
        double turnX,turnY,gallop,weight,moveStart,repeatOffset;
        Point directionAnchor;
        Point last, down;
        Act forced=Act.Idle, pressed;
        readonly Queue<double> turns=new Queue<double>();
        struct Travel { public double At,Distance; }
        readonly Queue<Travel> path=new Queue<Travel>();
        double travel;
        public void Restart() {
            ready=held=dragging=running=rollAgain=false;
            until=-1;clickTime=lastMove=lastFall=lastNuzzle=-10;
            phase=Speed=gallop=weight=turnX=turnY=omega=neck=pelvis=tail=crouch=0; ResetShake();
        }
        void ResetShake() { turns.Clear(); path.Clear(); travel=dxSum=dySum=dirX=dirY=0; }
        public void Play(Act a, double now, int direction=1) {
            if(a==Act.Fall)fallStart=angle;
            rollAgain=false;sign=direction; forced=a; forcedAt=LastInput=now; until=now+Pose.Length[(int)a];
        }
        public void Press(Act a, Point p, double now) {
            repeatOffset=a==pressed&&now-clickTime<.33?.035:.012;
            clickTime=LastInput=now; pressed=a;down=p;held=true;dragging=rollAgain=false;until=-1;ResetShake();
        }
        public void Release() {
            if(dragging)clickTime=-10;
            else if(prev-clickTime>.19)clickTime=prev-.19;
            LastInput=Math.Max(LastInput,prev);
            held=false;dragging=false;
        }
        public void Roll(int direction,double now) {
            if(forced==Act.Roll && until>now && sign==direction) {
                if(now-forcedAt>=.53){forcedAt+=.53;rollAgain=false;}
                else if(now-forcedAt>.10)rollAgain=true;
                until=forcedAt+Pose.Length[(int)Act.Roll];LastInput=now;
            } else Play(Act.Roll,now,direction);
        }
        void Gesture(double x, double y,double now,double dist) {
            if(!Shake||held||now-lastFall<2.12) return;
            path.Enqueue(new Travel{At=now,Distance=dist}); travel+=dist;
            while(path.Count>0 && now-path.Peek().At>.72) travel-=path.Dequeue().Distance;
            if(now-lastTurn>.25) { dirX=dirY=dxSum=dySum=0; }
            dxSum+=x; dySum+=y;
            double d=Math.Sqrt(dxSum*dxSum+dySum*dySum);
            if(d<11) return;
            if((dxSum*dirX+dySum*dirY)/d<-.45) turns.Enqueue(now);
            dirX=dxSum/d; dirY=dySum/d; dxSum=dySum=0; lastTurn=now;
            while(turns.Count>0 && now-turns.Peek()>.72) turns.Dequeue();
            if(turns.Count>=4 && travel>425) {
                lastFall=now; Play(Act.Fall,now,dirX<0?-1:1); ResetShake();
            } else if(turns.Count>=3 && travel>83 && now-lastNuzzle>1.67) {
                lastNuzzle=now; Play(Act.Purr,now);
            }
        }
        static double Delta(double a){return Math.Atan2(Math.Sin(a),Math.Cos(a));}
        static double Limit(double x,double limit){return Math.Max(-limit,Math.Min(limit,x));}
        void Pivot(double target,double dt,bool low){
            // Follow the shortest arc, including across -pi/+pi. For an about-face,
            // continue the existing turn or show the face before the other flank.
            double diff=Delta(target-angle);
            if(Math.Abs(diff)>Math.PI-.095){
                double preferred=Math.Abs(omega)>3.5?omega:-Math.Sin(angle);
                if(Math.Abs(preferred)>.05 && preferred*diff<0)diff-=Math.Sign(diff)*Math.PI*2;
            }
            double goal=angle+diff;
            double rate=TurnSpeed*.01;
            int count=Math.Max(1,(int)Math.Ceiling(dt*200*Math.Max(1,rate)));
            double h=dt/count;
            for(int j=0;j<count;j++){
                double error=goal-angle;
                double k=(low?32:36)*rate;
                omega=Limit(omega+(k*k*error-2*k*omega)*h,(low?19:22)*rate);
                angle+=omega*h;
                // Neck leads the shoulders; haunches and tail lag progressively.
                neck+=(Limit(error*.69+omega/rate*.016,.76)-neck)*(1-Math.Exp(-h*47));
                pelvis+=(Limit(-omega/rate*.028,.51)-pelvis)*(1-Math.Exp(-h*33));
                tail+=(Limit(pelvis-omega/rate*.031,.99)-tail)*(1-Math.Exp(-h*20));
                crouch+=((low?1:0)-crouch)*(1-Math.Exp(-h*(low?24:17)));
            }
            angle=Delta(angle);
        }
        public Pose Update(Point p, double now, double dpi, bool busy, bool yarn) {
            if(!ready) { prev=LastInput=now; last=directionAnchor=p; ready=true; angle=heading=.25; }
            double dt=Math.Max(.001,Math.Min(.10,now-prev));
            double x=(p.X-last.X)/dpi,y=(p.Y-last.Y)/dpi, d=Math.Sqrt(x*x+y*y);
            prev=now; last=p;
            Speed+=(Math.Min(2200,d/dt)-Speed)*(1-Math.Exp(-dt*20));
            double size=Math.Max(26,CatHeight);
            if(!running&&Speed>235)running=true;
            if(running&&Speed<150)running=false;
            double targetRun=Math.Max(0,Math.Min(1,(Speed-100)/156));
            if(d>.3)gallop+=(targetRun-gallop)*(1-Math.Exp(-dt*18));
            if(d>.3) {
                bool start=now-lastMove>.145;
                if(start){moveStart=now;weight=0;directionAnchor=new Point((int)(p.X-x*dpi),(int)(p.Y-y*dpi));}
                double vx=p.X-directionAnchor.X,vy=p.Y-directionAnchor.Y;
                double dist=Math.Sqrt(vx*vx+vy*vy);
                double detail=Math.Pow(2,(Sensitivity-50)/23.0);
                if(dist>=1.8*dpi/detail || (start&&Sensitivity>=50)){
                    double ax=vx/Math.Max(.001,dist),ay=vy/Math.Max(.001,dist);
                    double blend=start||ax*turnX+ay*turnY<-.2?1:1-Math.Exp(-(dt*46+dist/dpi*.037)*Math.Sqrt(detail));
                    turnX+=(ax-turnX)*blend;turnY+=(ay-turnY)*blend;
                    heading=Math.Atan2(turnX,turnY);
                    directionAnchor=p;
                }
                // No step clock while stationary. Above natural running speed we
                // limit cadence, so a fast mouse sweep can't alias into reverse.
                double cycles=d/(PawStep.Length(gallop)*size/70);
                phase+=Math.PI*2*Math.Min(cycles,Math.Min(.18,dt*(3.4+1.9*gallop)));
                weight=Math.Min(1,weight+d/Math.Max(4,size*.12));
                if(!held && now-clickTime<.57 && Math.Abs(p.X-down.X)+Math.Abs(p.Y-down.Y)>8*dpi)clickTime=-10;
                if(now-LastInput>RestSeconds+.8 && now>=until) Play(Act.Wake,now);
                LastInput=lastMove=now;
                Gesture(x,y,now,d);
            }
            double idle=now-LastInput;
            double still=now-lastMove;
            if(still>.48 && !held && !yarn && !dragging){
                double face=Math.Sin(heading)<0?-.22:.22;
                heading=Delta(heading+Delta(face-heading)*(1-Math.Exp(-dt*4.7)));
            }
            if(forced==Act.Roll && rollAgain && now-forcedAt>=.53){
                forcedAt+=.53;until=forcedAt+.72;rollAgain=false;
            }
            angle=Math.Atan2(Math.Sin(angle),Math.Cos(angle));
            Act state=Act.Idle; double t=idle;
            double ddx=(double)p.X-down.X, ddy=(double)p.Y-down.Y;
            if(held && pressed==Act.Left && ddx*ddx+ddy*ddy>25*dpi*dpi)dragging=true;
            if(held)LastInput=now;
            if(now<until && forced==Act.Meow){
                state=forced;t=now-forcedAt;
            } else if(yarn||dragging) {
                state=Act.Drag; t=now-clickTime;
            } else if(held||now-clickTime<.39 && now>=until) {
                state=pressed; t=held?Math.Min(now-clickTime+repeatOffset,.17):now-clickTime+repeatOffset;
            } else if(now<until) {
                state=forced; t=now-forcedAt;
                if(state==Act.Wake && Speed>95 && t>.13) { until=-1;state=running?Act.Run:Act.Walk; }
            } else if(busy) { state=Act.Load; t=now; LastInput=now; }
            else if(still<.14){state=running?Act.Run:Act.Walk;t=now-moveStart;}
            else if(idle>=RestSeconds) {state=Act.Sleep; t=idle-RestSeconds;}
            else if(idle>=RestSeconds*.68) {state=Act.Lie; t=idle-RestSeconds*.68;}
            else if(idle>=RestSeconds*.30) {state=Act.Sit; t=idle-RestSeconds*.30;}
            else if(idle>=RestSeconds*.22 && idle<RestSeconds*.22+1.45 && RestSeconds>=18) {
                state=Act.Stretch; t=idle-RestSeconds*.22;
            }
            double target=heading;
            if(state==Act.Left || state==Act.Right || state==Act.Both)
                target=state==Act.Left?.25:state==Act.Right?-.25:0;
            else if(state==Act.Meow||state==Act.Load)target=-.18;
            else if(state==Act.Stretch)target=Math.Sin(heading)<0?-1.15:1.15;
            Pivot(target,dt,state==Act.Drag);
            double settle=Math.Min(1,Math.Max(0,(still-.025)/.115));
            Pose pose=new Pose(state,t,angle,phase,sign,weight*(1-settle*settle*(3-2*settle)));
            pose.Gallop=gallop;pose.Clock=now;
            pose.Look=neck;pose.Rear=pelvis;pose.Tail=tail;pose.Turn=omega/(.22*TurnSpeed);
            pose.Crouch=crouch;pose.FallStart=fallStart;
            return Current=pose;
        }
    }
}
