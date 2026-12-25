using System;
using System.Drawing;

namespace WangCai
{
    internal enum Mood { Free, Watch, Zoom, Stalk, Coil, Leap, Chase, Nest, Sleep, Wake, Decide, Carry, Land }

    internal partial class Controller
    {
        public Mood State {get; private set;}
        public double Age {get;private set;}
        double legX,legY,legTravel,turnAge,burstLock,attentionLock;
        int reversals;
        double heldYaw,leapDistance,side,catchX,catchY,napLength;
        Point pillow,watchStart;
        bool toyNap,committed;
        bool Stationary {get{return State==Mood.Watch || State==Mood.Coil || State==Mood.Nest || State==Mood.Sleep || State==Mood.Wake || State==Mood.Decide || Holding || State==Mood.Land;}}
        public bool Purring {get{return (State==Mood.Nest && Age>.45) || (State==Mood.Sleep && Age<8) || p.Groom>.4;}}
        public bool Carrying {get{return State==Mood.Carry;}}
        public bool Holding {get;private set;}
        bool wasDown;
        double holdTime,swing,releaseY,dropDistance,grabX,grabY;
        const double FallTime=.32;
        public bool QuickGrab {get;private set;}
        public void HoldInput(bool down,bool hit,bool ctrl=false){
            QuickGrab=ctrl;
            if(down && !wasDown && hit && (ctrl || !Office)){Holding=true;holdTime=ctrl?.35:0;}
            if(!down){Holding=false;holdTime=0;}
            wasDown=down;
        }
        bool HandleCarry(double dt,Point cursor,float scale){
            if(Holding){
                holdTime+=dt;
                if(holdTime<.35)return true;
                if(!Carrying){Release();Enter(Mood.Carry);strike=0;speed=0;forcePlay=false;grabX=X;grabY=Y;}
                double ax=Clamp(cursor.X,arena.Left+66*scale,arena.Right-66*scale);
                double ay=Clamp(cursor.Y+16*scale,arena.Top+94*scale,arena.Bottom-91*scale);
                swing+=(Clamp((X-ax)/scale,-28,28)-swing)*(1-Math.Exp(-dt*9));
                double lift=Pose.Ease(Age/.16);
                X=(float)(grabX+(ax-grabX)*lift);Y=(float)(grabY+(ay-grabY)*lift);
                idle=0;return true;
            }
            if(Carrying){
                releaseY=Y;dropDistance=Math.Max(0,Math.Min(52*scale,arena.Bottom-39*scale-releaseY))*p.Height;
                Enter(Mood.Land);speed=0;idle=quiet=0;nextPlay=5;burstLock=.8;
                initialHeight=p.Height;initialHeld=p.Held;
            }
            if(State==Mood.Land){
                swing*=Math.Exp(-dt*9);
                double u=Pose.Sat(Age/FallTime);
                Y=(float)(releaseY+dropDistance*u*u);
                if(Age<.82)return true;
                if(Age<1.45 && Hyp(cursor.X-X,cursor.Y-Y)<185*scale)return true;
                Release();
            }
            return false;
        }
        double initialHeight,initialHeld;

        // Draw without replacement. The four fields change separate visible stages.
        readonly Random rng=new Random();
        readonly int[] deck=new int[144];
        int remaining,previous=-1,opening,route,swat,finish;
        internal int DemoPlan=-1;
        internal int ChoosePlan(){
            if(remaining==0){
                for(int i=0;i<deck.Length;i++){int n=rng.Next(i+1);deck[i]=deck[n];deck[n]=i;}
                remaining=deck.Length;
                if(deck[remaining-1]==previous){deck[remaining-1]=deck[0];deck[0]=previous;}
            }
            int id=DemoPlan>=0?DemoPlan:deck[--remaining];previous=id;
            opening=id%4;route=id/4%3;swat=id/12%4;finish=id/48;
            return id;
        }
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
            if(HandleCarry(dt,cursor,scale)){
                if(Holding && !Carrying && pressed!=0){Release();StartStrike(pressed,false);}
                return true;
            }
            if(QuickGrab && Hyp(cursor.X-X,cursor.Y-Y)<178*scale){
                if(chasing || State==Mood.Nest)Release();
                quiet=0;return true;
            }
            bool shake=Shake(dt,cursor,scale);
            // An actual flick beats even a pointer reversal. Lock until the first catch,
            // not for a fixed number of frames; re-flicking retargets the same ball.
            if(local && Ball.Flicked && !resetToy){
                Release();ChoosePlan();committed=autoPlay=chasing=true;strike=taps=0;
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
                if(range>(Office?158:115) || Age>1.3 || Hyp(cursor.X-watchStart.X,cursor.Y-watchStart.Y)>65*scale || Ball.Flicked){
                    Enter(Mood.Free);attentionLock=.65;
                }else return true;
            }
            if(State==Mood.Free && !chasing && strike==0){
                if(idle>17.5){SleepHere(cursor,false);return true;}
                if(moved && range<(Office?143:92) && speed<16 && attentionLock<=0 && !Ball.Flicked){
                    Enter(Mood.Watch);watchStart=cursor;return true;
                }
            }
            if(!autoPlay)return false;
            if(!local || (moved && manualGrace<=0 && !Ball.Flicked && State!=Mood.Nest)){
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
            case Mood.Nest:
                // Settle behind the ball, facing it. Keep the toy at the nose, never between the hips.
                double grip=Pose.Ease((Age-.28)/.54)*(1-Pose.Ease((Age-2.1)/.72));
                double centerX=Clamp(catchX-side*64*scale,arena.Left+70*scale,arena.Right-70*scale);
                double centerY=Clamp(catchY-15*scale,arena.Top+68*scale,arena.Bottom-68*scale);
                double blend=Pose.Ease(Age/.46);
                X=(float)(nestX+(centerX-nestX)*blend);Y=(float)(nestY+(centerY-nestY)*blend);
                Ball.Hold(catchX-side*7*grip*scale,catchY,grip,side);
                if(Age>=2.84){Ball.Grip=0;
                    if(finish==0)SleepHere(cursor,true);
                    else {Release();taps=3;nextPlay=12;Enter(Mood.Decide);pillow=cursor;toyNap=false;}
                }
                return true;
            }
            return false;
        }
        float nestX,nestY;
        void Grab(float scale){
            committed=false;side=Ball.X>arena.Left+arena.Width*.5?1:-1;
            nestX=X;nestY=Y;catchX=Ball.X;catchY=Ball.Y;
            Ball.Hold(Ball.X,Ball.Y,0,side);Enter(Mood.Nest);speed=0;
        }
        void Details(double dt,double facing,double dx,double dy,float scale){
            double t=Age,k=1-Math.Exp(-dt*15);
            p.Coiled=State==Mood.Coil?Pose.Ease(t/.26):State==Mood.Leap?1-Pose.Ease(t/.09):0;
            p.Wiggle=State==Mood.Coil?Math.Sin(4*Math.PI*Pose.Sat((t-.24)/.86))*p.Coiled:0;
            p.Air=State==Mood.Leap?Math.Sin(Math.PI*Pose.Sat(t/.38)):0;
            p.Hug=State==Mood.Nest && finish==0?Ball.Grip:0;
            p.Nuzzle=finish==0?p.Hug*Pose.Window(t,1,2.4,.6):0;
            bool landing=State==Mood.Land;
            double fall=Pose.Sat(t/FallTime);
            p.Held=Carrying?Pose.Ease(t/.18):landing?initialHeld*(1-Pose.Ease((fall-.36)/.64)):0;
            p.Height=Carrying?Pose.Ease(t/.23):landing?initialHeight*(1-fall*fall):0;
            p.Sway=p.Held*(swing*.46+2*Math.Sin(t*5));
            double impact=t-FallTime;
            p.Landed=landing?initialHeight*(Pose.Window(impact,-.025,.216,.093)+.22*Pose.Window(impact,.36,.52,.08)):0;
            p.Bounce=landing?initialHeight*Pose.Window(impact,.12,.38,.13):0;
            p.Puff=landing && impact>=0 && impact<.32 && initialHeight>.4?impact/.32:0;
            if(p.Landed>.55)p.Blink=Math.Max(p.Blink,Pose.Ease((p.Landed-.55)/.4));
            if(State==Mood.Coil){
                if(opening==1)p.Tilt=Pose.Window(t,0,.78,.28);
                if(opening==2)p.Paw=.75*Pose.Window(t,0,.69,.27);
                if(opening==3)p.Blink=Pose.Window(t,.19,.62,.2);
            }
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
            if(State==Mood.Nest)p.Look=-side*.16;
            if(State==Mood.Coil || State==Mood.Leap)p.Look=0;
        }
    }
}
