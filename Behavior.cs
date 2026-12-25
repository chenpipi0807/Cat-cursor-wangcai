using System;
using System.Drawing;

namespace WangCai
{
    internal enum Mood { Free, Watch, Zoom, Stalk, Coil, Leap, Chase, Wrestle, Sleep, Wake, Decide }

    internal partial class Controller
    {
        public Mood State {get; private set;}
        public double Age {get;private set;}
        double legX,legY,legTravel,turnAge,burstLock,attentionLock;
        int reversals;
        double heldYaw,leapDistance,side,catchX,catchY,napLength;
        Point pillow,watchStart;
        bool toyNap,committed;
        bool Stationary {get{return State==Mood.Watch || State==Mood.Coil || State==Mood.Wrestle || State==Mood.Sleep || State==Mood.Wake || State==Mood.Decide;}}
        void Enter(Mood next){State=next;Age=0;heldYaw=p.Yaw;}
        void Release(){Ball.Grip=0;committed=false;StopPlay();Enter(Mood.Free);idle=quiet=0;walking=false;}

        // Count substantial, fast direction reversals, not the number of pointer events.
        bool Shake(double dt,Point cursor,float scale){
            double x=(cursor.X-last.X)/scale,y=(cursor.Y-last.Y)/scale,len=Hyp(x,y);
            burstLock-=dt;turnAge+=dt;
            if(turnAge>.34 || len>450 || burstLock>0){legX=legY=legTravel=turnAge=0;reversals=0;}
            if(len<2 || len>450 || len/dt<370 || burstLock>0)return false;
            double dot=(x*legX+y*legY)/Math.Max(.001,len*Hyp(legX,legY));
            if(dot<-.58){
                if(legTravel>=31){reversals++;turnAge=0;}
                legX=legY=legTravel=0;
            }
            legX+=x;legY+=y;legTravel+=len;
            if(reversals<3 || legTravel<23)return false;
            burstLock=2.4;reversals=0;return true;
        }

        void SleepHere(Point cursor,bool byToy){
            StopPlay();committed=false;toyNap=byToy;pillow=cursor;napLength=byToy?10.5:17;
            Enter(Mood.Sleep);nextPlay=napLength+14;idle=quiet=0;
        }

        // Special modes take ownership of position only for their own short interval.
        // No desktop input is consumed. A user action always overrides a scripted beat.
        bool Personality(double dt,Point cursor,float scale,int pressed,bool moved,bool local,double d){
            Age+=dt;attentionLock-=dt;
            bool shake=Shake(dt,cursor,scale);
            // An actual flick beats even a pointer reversal. Lock until the first catch,
            // not for a fixed number of frames; re-flicking retargets the same ball.
            if(local && Ball.Flicked && !resetToy){
                Release();committed=autoPlay=chasing=true;strike=taps=0;
                cooldown=dribble=0;burstLock=1.25;forcePlay=false;
                Enter(Mood.Chase);return true;
            }
            if(committed && local && !forcePlay && !resetToy && State==Mood.Chase){
                if(Age>=7)Release();
                else if(push<=0 && strike==0 && (taps>0 || Age>1.8) && d<74){
                    Grab(scale);return true;
                } else return false;
            }
            if(forcePlay || resetToy || pressed!=0 || (toyNap && !local && (State==Mood.Sleep || State==Mood.Wake))){
                if(State!=Mood.Free)Release();
                if(forcePlay || resetToy)strike=0;
                attentionLock=.6;return false;
            }
            if(shake){Release();strike=0;Enter(Mood.Zoom);nextPlay=4;}
            double range=Hyp(cursor.X-X,cursor.Y-Y)/scale;
            if(State==Mood.Zoom){
                if(Age<1.25)return true;
                Enter(Mood.Free);attentionLock=.45;
            }
            if(State==Mood.Sleep || State==Mood.Wake || State==Mood.Decide){
                double disturbance=Hyp(cursor.X-pillow.X,cursor.Y-pillow.Y)/scale;
                if(!arena.Contains((int)X,(int)Y) || Ball.Flicked){Release();return false;}
                if(State==Mood.Sleep && (Age>=napLength || disturbance>20))Enter(Mood.Wake);
                if(State==Mood.Wake && Age>=2.65)Enter(Mood.Decide);
                if(State==Mood.Decide && Age>.65){
                    bool interested=disturbance>38 || range>215 || Ball.Moving;
                    Release();nextPlay=6;taps=3;attentionLock=.55;
                    if(!interested){Enter(Mood.Watch);watchStart=cursor;}
                }
                return true;
            }
            if(State==Mood.Watch){
                if(range>115 || Age>1.3 || Hyp(cursor.X-watchStart.X,cursor.Y-watchStart.Y)>65*scale || Ball.Flicked){
                    Enter(Mood.Free);attentionLock=.65;
                }else return true;
            }
            if(State==Mood.Free && !chasing && strike==0){
                if(idle>17.5){SleepHere(cursor,false);return true;}
                if(moved && range<92 && speed<16 && attentionLock<=0 && !Ball.Flicked){
                    Enter(Mood.Watch);watchStart=cursor;return true;
                }
            }
            if(!autoPlay)return false;
            if(!local || (moved && manualGrace<=0 && !Ball.Flicked && State!=Mood.Wrestle)){
                Release();taps=0;return false;
            }
            if(Ball.Flicked){Release();nextPlay=0;taps=0;return false;}
            switch(State){
            case Mood.Stalk:
                if(d<166 || Age>4.5){Enter(Mood.Coil);speed=0;}
                return true;
            case Mood.Coil:
                if(Age>=1.23){leapDistance=Math.Max(0,d-45);Enter(Mood.Leap);}
                return true;
            case Mood.Leap:
                if(Age>=.38){Enter(Mood.Chase);playTime=0;cooldown=.02;}
                return true;
            case Mood.Chase:
                if(push<=0 && strike==0 && (taps>0 || Age>1.8) && d<74){
                    Grab(scale);return true;
                }
                break;
            case Mood.Wrestle:
                double grip=Pose.Ease(Age/.46)*(1-Pose.Ease((Age-2.13)/.65));
                double pulse=KickBeat();
                double centerX=Clamp(catchX-side*7*scale,arena.Left+72*scale,arena.Right-72*scale);
                double centerY=Clamp(catchY-32*scale,arena.Top+68*scale,arena.Bottom-68*scale);
                X+=(float)((centerX-X)*(1-Math.Exp(-dt*13)));
                Y+=(float)((centerY-Y)*(1-Math.Exp(-dt*13)));
                double nest=Pose.Ease((Age-2.13)/.69);
                double bx=X+side*(7+3*pulse+51*nest)*scale,by=Y+(32-2*pulse-15*nest)*scale;
                double blend=Pose.Ease(Age/.42);
                Ball.Hold(catchX+(bx-catchX)*blend,catchY+(by-catchY)*blend,grip,side);
                if(Age>=2.84){Ball.Grip=0;SleepHere(cursor,true);}
                return true;
            }
            return false;
        }
        void Grab(float scale){
            committed=false;side=Ball.X>arena.Left+arena.Width*.5?1:-1;
            catchX=Clamp(Ball.X,arena.Left+82*scale,arena.Right-82*scale);
            catchY=Clamp(Ball.Y,arena.Top+102*scale,arena.Bottom-44*scale);
            Ball.Hold(Ball.X,Ball.Y,0,side);Enter(Mood.Wrestle);speed=0;
        }
        double KickBeat(){
            double u=Pose.Sat((Age-.5)/1.6);
            return .5-.5*Math.Cos(12*Math.PI*u);
        }
        void Details(double dt,double facing,double dx,double dy,float scale){
            double t=Age,k=1-Math.Exp(-dt*15);
            p.Coiled=State==Mood.Coil?Pose.Ease(t/.26):State==Mood.Leap?1-Pose.Ease(t/.09):0;
            p.Wiggle=State==Mood.Coil?Math.Sin(4*Math.PI*Pose.Sat((t-.24)/.86))*p.Coiled:0;
            p.Air=State==Mood.Leap?Math.Sin(Math.PI*Pose.Sat(t/.38)):0;
            p.Hug=State==Mood.Wrestle?Ball.Grip:0;p.Kick=p.Hug*KickBeat();
            p.Dash=State==Mood.Zoom?Pose.Window(t,-.12,1.25,.18):0;
            p.Dream=State==Mood.Sleep?Pose.Window(t%4.6,1.6,2.45,.24)*Math.Sin(8*t):0;
            p.Open=State==Mood.Wake?Pose.Ease(t/.88):0;
            double gaze=Clamp(Angle(facing-p.Yaw),-1.1,1.1);
            double elev=Clamp(-dy/(80*scale),-1,1);
            bool watch=State==Mood.Watch || State==Mood.Decide;
            p.Watch+=( (watch?1:0)-p.Watch)*k;
            p.EyeX+=((watch?gaze:.25*gaze)-p.EyeX)*(1-Math.Exp(-dt*28));
            p.EyeY+=((watch?elev:0)-p.EyeY)*k;
            if(watch)p.Look+=k*(gaze-p.Look);
            if(State==Mood.Wrestle)p.Look=-side*.35;
            if(State==Mood.Coil || State==Mood.Leap)p.Look=0;
        }
    }
}
