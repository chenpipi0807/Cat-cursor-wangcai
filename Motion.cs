using System;
using System.Drawing;

namespace WangCai
{
    // Local axes: right, up, nose. Distances here are independent of desktop DPI.
    internal struct V
    {
        public double x,y,z;
        public V(double a,double b,double c) { x=a;y=b;z=c; }
        public static V operator +(V a,V b) { return new V(a.x+b.x,a.y+b.y,a.z+b.z); }
        public static V operator -(V a,V b) { return new V(a.x-b.x,a.y-b.y,a.z-b.z); }
        public static V operator *(V a,double s) { return new V(a.x*s,a.y*s,a.z*s); }
        public double Length { get {return Math.Sqrt(x*x+y*y+z*z);} }
        public V Unit { get {return this*(1/Math.Max(.0001,Length));} }
        public static double Dot(V a,V b) {return a.x*b.x+a.y*b.y+a.z*b.z;}
        public static V Lerp(V a,V b,double t) {return a+(b-a)*t;}
    }

    internal class Pose
    {
        public double Yaw, Time, Cycle, Move, Run, Sit, Bow, Nap, Paw, Groom, Tilt, Look, Blink, Purr;
        public double Left,Right,Lift,Impact;
        public bool Aim;
        public double AimX,AimY;
        public double Coiled,Wiggle,Air,Hug,Nuzzle,Dash,Dream,Open,Watch,EyeX,EyeY,Held,Sway,Landed;
        public double Height,Bounce,Puff;
        public static double Sat(double v) {return Math.Min(1, Math.Max(0,v));}
        public static double Ease(double v) {v=Sat(v);return v*v*(3-2*v);}
        public static double Window(double t,double a,double b,double fade)
        {return Ease((t-a)/fade)*Ease((b-t)/fade);}
        public void Rest(double t)
        {
            // Short greeting, sit & wash, bow, then sleep. A very long pause repeats gently.
            t=t%54;
            Sit=Window(t,3.3,13.4,.85)+Window(t,46.5,53.8,1.1);
            Paw=Window(t,1.1,2.7,.38)+Window(t,49,51,.5);
            Groom=Window(t,6.1,10.7,.6);
            Tilt=Window(t,4.25,6.3,.58)-Window(t,11,12.9,.5)+.7*Window(t,47,49,.4);
            Bow=Window(t,13.5,17.3,1.05)+Window(t,42.7,46.3,1.1);
            Nap=Window(t,17.6,42.7,1.5);
            Purr=Window(t,2.65,3.25,.24)+Window(t,44.7,46,.42);
            Blink=Math.Max(Window(t%4.1,3.55,3.85,.13),Window(t%7.2,.7,.98,.13));
        }
    }

    internal partial class Controller
    {
        public float X,Y;
        public bool IsResting;
        public bool Office=true;
        bool yielding;
        double sideX,sideY;
        // Choose a short way out, never through the pointer. Keep the chosen
        // side until clear so tiny mouse movements don't make the cat oscillate.
        void MakeRoom(Point cursor,float scale,double l,double top,double right,double bottom,ref double tx,ref double ty){
            double x=(X-cursor.X)/scale,y=(Y-cursor.Y)/scale,distance=Hyp(x,y);
            if(!Office || QuickGrab || Holding || Carrying || State==Mood.Land || chasing || aimBall || State==Mood.Nest){yielding=false;return;}
            if(distance>=119){yielding=false;return;}
            if(!yielding && distance>=96)return;
            if(!yielding || Hyp(Clamp(cursor.X+sideX*scale,l,right)-cursor.X,Clamp(cursor.Y+sideY*scale,top,bottom)-cursor.Y)<119*scale || x*sideX+y*sideY<0){
                double best=double.MaxValue;
                for(int i=0;i<24;i++){
                    double a=i*Math.PI/12;
                    double u=(Clamp(cursor.X+140*Math.Cos(a)*scale,l,right)-cursor.X)/scale;
                    double v=(Clamp(cursor.Y+140*Math.Sin(a)*scale,top,bottom)-cursor.Y)/scale;
                    double cost=Hyp(u-x,v-y)+12*Math.Abs(u)/140+Math.Max(0,128-Hyp(u,v))*5;
                    if(cost<best){best=cost;sideX=u;sideY=v;}
                }
            }
            yielding=true;
            if(State==Mood.Watch || State==Mood.Sleep || State==Mood.Wake || State==Mood.Decide){Release();attentionLock=.7;}
            tx=Clamp(cursor.X+sideX*scale,l,right);ty=Clamp(cursor.Y+sideY*scale,top,bottom);
        }
        readonly Pose p=new Pose(), target=new Pose();
        Point last;
        bool ready,walking;
        double idle,speed;
        static double Clamp(double n,double a,double b) {return Math.Max(a,Math.Min(b,n));}
        static double Hyp(double x,double y) {return Math.Sqrt(x*x+y*y);}
        static double Angle(double a) {return Math.Atan2(Math.Sin(a),Math.Cos(a));}
        public Pose Update(double dt, Point cursor, Rectangle[] monitors, float scale, int pressed=0)
        {
            dt=Clamp(dt,.0001,.08);
            Rectangle r=monitors[0];
            foreach(Rectangle m in monitors) if(m.Contains(cursor)) {r=m;break;}
            arena=r;
            if(float.IsNaN(X) || float.IsNaN(Y) || double.IsNaN(p.Yaw) || double.IsInfinity(p.Yaw))FindCat();
            double edge=Math.Min(66*scale,Math.Min(r.Width,r.Height)*.32);
            double l=r.Left+edge, top=r.Top+edge, right=r.Right-edge,bottom=r.Bottom-edge;
            if(!ready) {
                X=(float)Clamp(cursor.X+(cursor.X<r.Left+r.Width*.5?115:-115)*scale,l,right);
                Y=(float)Clamp(cursor.Y+40*scale,top,bottom);
                p.Yaw=Math.Atan2(cursor.X-X,cursor.Y-Y);ready=true;
            }
            bool moved=cursor!=last;
            if(moved || pressed!=0) idle=0; else idle+=dt;
            AdvanceGame(dt,cursor,r,monitors,scale,pressed,moved);
            last=cursor;
            bool toy=Ball.Visible && (chasing || aimBall);
            double gx=toy?Ball.X:cursor.X,gy=toy?Ball.Y:cursor.Y;
            double dx=gx-X,dy=gy-Y-12*scale,dist=Hyp(dx,dy)/scale;
            // A one-sided leash: a nearby target can NEVER push the cat backwards.
            // Hysteresis lets slow drags alternate between attention and short trots.
            double facing=chasing?BallAngle(scale):(dist>4?Math.Atan2(dx,dy):p.Yaw);
            double stop=chasing?(push>0?43:59)*Hyp(Math.Sin(facing),.34*Math.Cos(facing)):Office?132:State==Mood.Zoom?36:66;
            if(State==Mood.Stalk)stop=152;
            if(dist>stop+(chasing?1:14))walking=true;
            if(dist<=stop+.6)walking=false;
            double approach=walking && !Stationary?Math.Max(0,1-stop/Math.Max(.01,dist)):0;
            double tx=Clamp(X+dx*approach,l,right),ty=Clamp(Y+dy*approach,top,bottom);
            if(State==Mood.Stalk && route!=0 && dist>178){
                double bend=(route==1?1:-1)*Math.Min(95,(dist-178)*.52)/dist;
                tx=Clamp(tx+dy*bend,l,right);ty=Clamp(ty-dx*bend,top,bottom);
            }
            if(Stationary || (QuickGrab && Hyp(cursor.X-X,cursor.Y-Y)<178*scale)){tx=X;ty=Y;}
            MakeRoom(cursor,scale,l,top,right,bottom,ref tx,ref ty);
            double vx=tx-X,vy=ty-Y,d=Hyp(vx,vy)/scale;
            // Face along the reachable path first; looking through a screen edge can deadlock the turn gate.
            if(d>1 && (!chasing || d>17 || Math.Abs(Angle(Math.Atan2(vx,vy)-facing))>.85))facing=Math.Atan2(vx,vy);
            if(d>1 && !chasing)idle=0;
            double turn=(chasing || strike!=0 || d>1)?0:Pose.Ease((idle-2.9)/1.4);
            double near=facing>=0?1:-1;
            double relax=near*(.58+1.68*p.Bow+.39*p.Nap+.12*Math.Sin(p.Time*.67));
            double aim=facing+Angle(relax-facing)*turn;
            if(Stationary)aim=State==Mood.Coil?facing:State==Mood.Nest?side*1.36:Carrying?0:heldYaw;
            double swivel=State==Mood.Zoom?29:14;
            p.Yaw+=Clamp(Angle(aim-p.Yaw)*(1-Math.Exp(-dt*(State==Mood.Zoom?37:19))),-dt*swivel,dt*swivel);
            double alignment=(vx*Math.Sin(p.Yaw)+vy*Math.Cos(p.Yaw))/Math.Max(.0001,d*scale);
            double gate=Pose.Ease((alignment-.48)/.45);
            double desired=Math.Min(2250,Math.Min(10*d,Math.Sqrt(12000*d))+.85*d);
            if(State==Mood.Zoom)desired=Math.Min(3150,desired*1.95);
            double accel=State==Mood.Zoom?19500:6300;
            speed+=Clamp(desired*gate-speed,-9500*dt,accel*dt);
            speed=Math.Min(speed,3150*gate);
            if(State==Mood.Leap)speed=gate*(100+leapDistance*4.6*Math.Sin(Math.PI*Age/.38));
            double step=Math.Min(d,speed*dt);
            if(d<.36) {step=0;speed=0;}
            if(d>0){X+=(float)(vx*step/d);Y+=(float)(vy*step/d);}
            // On disjoint displays walk through seams, but skip physical gaps.
            bool visible=false;
            foreach(Rectangle m in monitors)if(m.Contains((int)X,(int)Y)){visible=true;break;}
            if(!visible){X=(float)Clamp(X,l,right);Y=(float)Clamp(Y,top,bottom);}
            IsResting=(State==Mood.Free || State==Mood.Sleep) && idle>.75 && speed<2 && !chasing && !Ball.Moving && strike==0;
            p.Time+=dt;
            p.Move+=(Pose.Ease(speed/35)-p.Move)*(1-Math.Exp(-dt*18));
            if(gate==0 && d>1)p.Move=0;
            p.Run+=(Pose.Ease((speed-130)/215)-p.Run)*(1-Math.Exp(-dt*10));
            p.Cycle=(p.Cycle+Math.Min(step/(45+52*p.Run),dt*4.2))%1;
            target.Rest(chasing || strike!=0 || State!=Mood.Free ? 0 : idle);
            if(State==Mood.Sleep)target.Nap=Pose.Ease(Age/.75);
            if(State==Mood.Wake){target.Nap=1-Pose.Ease((Age-.65)/.65);target.Bow=Pose.Window(Age,.85,2.65,.57);target.Purr=Pose.Window(Age,1.15,2.12,.33);}
            if(State==Mood.Decide)target.Tilt=.62;
            if(State==Mood.Nest && finish==1){target.Sit=Pose.Ease(Age/.45);target.Groom=Pose.Window(Age,.7,2.65,.42);}
            if(State==Mood.Nest && finish==2){target.Bow=Pose.Window(Age,.55,2.54,.64);target.Purr=Pose.Window(Age,1.25,2.05,.3);}
            double k=1-Math.Exp(-dt*(idle>0?13:21));
            p.Sit+=k*(target.Sit-p.Sit);p.Nap+=k*(target.Nap-p.Nap);p.Bow+=k*(target.Bow-p.Bow);
            p.Paw+=k*(target.Paw-p.Paw);p.Tilt+=k*(target.Tilt-p.Tilt);p.Purr+=k*(target.Purr-p.Purr);
            p.Groom+=k*(target.Groom-p.Groom);p.Blink=target.Blink;
            p.Look+=k*(Clamp(Angle(facing-p.Yaw),-.52,.52)*(1-.92*p.Nap-.8*p.Bow)-p.Look);
            AnimateStrike(dt,scale);
            Details(dt,facing,dx,dy,scale);
            return p;
        }
    }

    internal class Rig
    {
        public V hip,chest,head;
        public V[] root=new V[4], joint=new V[4], pad=new V[4],tail=new V[19];
        public double pitch,roll,turn,blink;
        const double tau=2*Math.PI;
        static double S(double cycles) {return Math.Sin(tau*cycles);}
        static V Bend(V a,V b,V pole,double length)
        {
            V delta=b-a,n=delta.Unit,perp=(pole-n*V.Dot(n,pole)).Unit;
            return (a+b)*.5+perp*Math.Sqrt(Math.Max(0,length*length-V.Dot(delta,delta)*.25));
        }
        public Rig(Pose p)
        {
            double t=p.Time, u=p.Cycle, m=p.Move, r=p.Run, sit=p.Sit, bow=p.Bow, nap=p.Nap;
            double breath=S(t*.38)*(.85+nap*.4), high=Math.Pow(S(u),2)*m*r;
            double bounce=1.45*m*S(2*u-.14)+5*high;
            double lean=S(u)*1.45*m;
            hip=new V(lean,24+bounce+breath*.5-9*sit+8*bow-10*nap,-19+9*sit-3*bow+4*r*m*S(u));
            chest=new V(-lean,26+bounce+breath+10*sit-12*bow-13*nap,15-10*sit-3*r*m*S(u));
            hip+=new V(p.Wiggle*7,-5*p.Coiled+16*p.Air, -4*p.Coiled-6*p.Air);
            chest+=new V(0,-11*p.Coiled+17*p.Air,4*p.Air);
            double cuddle=p.Hug*(1-sit)*(1-bow);
            hip=V.Lerp(hip,new V(0,14,-19),cuddle);
            chest=V.Lerp(chest,new V(0,14,16),cuddle);
            hip=V.Lerp(hip,new V(p.Sway,2,-9),p.Held);
            chest=V.Lerp(chest,new V(.45*p.Sway,30,6),p.Held);
            chest.y-=p.Landed*13;hip.y-=p.Landed*11;
            head=chest+new V(0,17-4*nap-4*bow+2*sit-6*p.Groom+1.1*p.Groom*S(t*1.6),12-5*sit+nap-6*bow);
            head+=new V(0,-6*p.Coiled+3*p.EyeY-3*p.Dash,-4*p.Coiled);
            head=V.Lerp(head,new V(0,29-4*p.Nuzzle,27+9*p.Nuzzle),cuddle);
            head=V.Lerp(head,new V(0,46,13),p.Held);
            head.y-=p.Landed*5;
            double reach=Math.Max(p.Left,p.Right);
            head+=new V((p.Left-p.Right)*3,4*reach-2*p.Impact,-4*reach);
            pitch=.15+.075*bow-.12*nap+.04*S(t*.34)-.26*p.Groom+.08*p.Groom*S(t*1.6)+.055*m*S(2*u);
            roll=.23*p.Tilt+.08*p.Paw+.21*p.Groom+.17*nap+.026*S(t*.45)+.18*(p.Left-p.Right);
            turn=p.Look*.77-.24*p.Groom+.08*S(.21*t)*(1-m);
            pitch+=.28*p.EyeY-.14*p.Coiled+.06*p.Air;
            roll+=.23*p.Nuzzle-.012*p.Sway;
            turn+=p.Watch*p.EyeX*.15;
            blink=Math.Max(.94*p.Nuzzle,Math.Max(nap*(1-p.Open),Math.Max(p.Blink,.72*p.Groom)));
            for(int i=0;i<4;i++) {
                int s=(i%2==0)?-1:1;bool fore=i<2;
                V a=(fore?chest:hip)+new V(s*9.3,1,fore?1:-1);
                double f=(u+(fore?0:.55)+(s<0?0:.5)+r*((fore?0:-.05)+(s<0?0:-.41)))%1;
                double phase=S(f),lift=Math.Max(0,S(f+.25));
                double stride=m*phase*(10+10*r);
                V b=new V(s*10,5.4+m*(lift*(8+6*r)+high*2), (fore?18:-18)+stride);
                b.x+=s*6*p.Landed;
                b=V.Lerp(b,new V(s*(fore?8:14),5.4,fore?13:1),sit);
                b=V.Lerp(b,new V(s*(fore?10:11),5.4,fore?54:-27),bow);
                b=V.Lerp(b,new V(s*(fore?18:22),5.4,fore?45:-42),nap);
                b=V.Lerp(b,new V(s*10,5.4,fore?27:-22),p.Coiled);
                b=V.Lerp(b,new V(s*11,16+5*p.Air,fore?49:-44),p.Air);
                V clasp=fore?new V(s*14,7,48+3*p.Nuzzle):new V(s*12,6,-12);
                b=V.Lerp(b,clasp,cuddle);
                b=V.Lerp(b,fore?new V(s*11+.6*p.Sway,16,19):new V(s*10+1.4*p.Sway,-15,-6),p.Held);
                if(i==0){b=V.Lerp(b,new V(-13,25+4*S(2.1*t),46),p.Paw);b=V.Lerp(b,new V(-7,37+2*S(t*1.6),37),p.Groom);}
                if(fore && reach>0) {
                    V goal=new V(s*(p.Aim?10:19),p.Aim?12:17,52);
                    if(p.Aim){
                        double sn=Math.Sin(p.Yaw),cs=Math.Cos(p.Yaw);
                        V lateral=new V(cs,0,sn),down=new V(-.34*sn,-Math.Sqrt(1-.34*.34),.34*cs);
                        V offset=lateral*(p.AimX-V.Dot(lateral,goal))+down*(p.AimY-23-V.Dot(down,goal));
                        goal+=offset*Math.Min(.79,17/Math.Max(1,offset.Length));
                    }
                    goal.y=Math.Max(6,goal.y)+p.Lift*18;
                    b=V.Lerp(b,goal,i==0?p.Left:p.Right);
                }
                root[i]=a;pad[i]=b;
                joint[i]=Bend(a,b,new V(s*.18,0,fore?-1:1),fore?12.4:13.6);
                joint[i]=V.Lerp(joint[i],(a+b)*.5,Math.Max(Math.Max(nap,cuddle),fore?bow:0));
                joint[i].y=Math.Max(7-21*p.Held,joint[i].y);
            }
            // Cubic tail, its tip follows the root with a small phase delay.
            V start=hip+new V(0,1,-8);
            double wave=S(t*.51),curl=S(t*.51-.14),low=Math.Max(m*r,nap);
            V c1=start+new V(4,1,-23), c2=new V(12*wave,60+6*wave,-56), end=new V(17*curl+7,68+5*curl,-43+6*wave);
            double sweep=Pose.Ease((Math.Abs(Math.Cos(p.Yaw))-.55)/.4);
            c1.x+=sweep*29;c2.x+=sweep*(48-6*wave);end.x+=sweep*(44-13*curl);
            end.y-=sweep*14;
            c2=V.Lerp(c2,new V(10*wave,25+3*S(u),-60),low);end=V.Lerp(end,new V(16*curl,31+6*S(u-.18),-73),low);
            double lowered=Math.Max(nap,p.Hug);
            c1=V.Lerp(c1,new V(10,5,-39),lowered);c2=V.Lerp(c2,new V(9,6,-54),lowered);end=V.Lerp(end,new V(-10+15*p.Dream,5+7*Math.Abs(p.Dream),-64+3*p.Dream),lowered);
            c2.x+=p.Wiggle*8;end.x+=p.Wiggle*9;
            end=V.Lerp(end,new V(4,26,-72),p.Air);
            c1=V.Lerp(c1,new V(-21,2,-29),sit);c2=V.Lerp(c2,new V(-44,4,1),sit);end=V.Lerp(end,new V(-24+6*wave,6+3*curl,19),sit);
            c1=V.Lerp(c1,new V(8+p.Sway,-15,-20),p.Held);c2=V.Lerp(c2,new V(29+p.Sway,-34,-14),p.Held);end=V.Lerp(end,new V(37+8*wave+p.Sway,-20,0),p.Held);
            for(int i=0;i<tail.Length;i++){double a=i/(tail.Length-1.0),b=1-a;tail[i]=start*(b*b*b)+c1*(3*b*b*a)+c2*(3*b*a*a)+end*(a*a*a);}
        }
    }
}
