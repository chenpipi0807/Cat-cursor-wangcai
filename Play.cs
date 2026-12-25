using System;
using System.Drawing;
#if !MAC
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
#endif

namespace WangCai
{
    internal sealed class Yarn
    {
        public bool Enabled=true, Visible, Flicked;
        public float X,Y;
        public double Angle, Glow, TrailX=-1,TrailY=.2;
        public double Grip,Side;
        public void Hold(double x,double y,double grip,double side){
            Angle+=(x-X)/25;X=(float)x;Y=(float)y;Grip=grip;Side=side;
            TrailX=side;TrailY=.26;vx=vy=Glow=0;
        }
        double vx,vy;
        Rectangle monitor;
        public bool Moving {get{return Visible && (Math.Abs(vx)+Math.Abs(vy)>2 || Glow>0);}}
        public void Kick(double x,double y) {vx=x;vy=y;Glow=.22;}
        public void Tick(double dt,Point cursor,Point old,Rectangle screen,Rectangle[] displays,float scale,bool reset) {
            Flicked=false;
            if(!Enabled){Visible=false;return;}
            // The toy belongs to its own display, even when the cursor changes screens.
            if(!Visible || reset || Array.IndexOf(displays,monitor)<0) {
                monitor=screen;
                X=screen.Left+screen.Width*.69f;Y=screen.Top+screen.Height*.63f;
                vx=vy=Glow=0;Visible=true;old=cursor;
            }
            screen=monitor;
            double border=38*scale;
            double dx=cursor.X-old.X,dy=cursor.Y-old.Y;
            double distance=Math.Sqrt(dx*dx+dy*dy);
            Glow=Math.Max(0,Glow-dt);
            if(distance>0 && distance<400*scale && screen.Contains(cursor)) {
                // Test the entire cursor segment, so quick flicks don't tunnel through the toy.
                double u=Pose.Sat(((X-old.X)*dx+(Y-old.Y)*dy)/(distance*distance));
                double ax=X-old.X-dx*u,ay=Y-old.Y-dy*u;
                if(ax*ax+ay*ay<324*scale*scale && (X-old.X)*dx+(Y-old.Y)*dy>0) {
                    double force=Math.Min(1200*scale,100*scale+1.15*distance/dt);
                    Kick(force*dx/distance,force*dy/distance);Flicked=true;
                }
            }
            double ox=X,oy=Y;
            {
                double drag=Math.Exp(-dt*3.7);
                X+=(float)(vx*(1-drag)/3.7);Y+=(float)(vy*(1-drag)/3.7);vx*=drag;vy*=drag;
                if(Math.Abs(vx)+Math.Abs(vy)<3)vx=vy=0;
            }
            if(X<screen.Left+border || X>screen.Right-border){X=(float)Math.Max(screen.Left+border,Math.Min(screen.Right-border,X));vx*=-.72;}
            if(Y<screen.Top+border || Y>screen.Bottom-border){Y=(float)Math.Max(screen.Top+border,Math.Min(screen.Bottom-border,Y));vy*=-.72;}
            double travel=Math.Sqrt((X-ox)*(X-ox)+(Y-oy)*(Y-oy));
            Angle+=((X-ox)+.57*(Y-oy))/(scale*16);
            if(travel>.3){double t=1-Math.Exp(-travel/(12*scale));TrailX+=t*((ox-X)/travel-TrailX);TrailY+=t*((oy-Y)/travel-TrailY);}
        }
    }

    internal partial class Controller
    {
        public readonly Yarn Ball=new Yarn();
        bool chasing,aimBall,resetToy=true,hit,autoPlay,forcePlay,nearbyPlay;
        double elapsed,playTime,quiet,cooldown,push,dribble,nextPlay,manualGrace;
        int strike,taps;
        public int Hits {get;private set;}
        public int Pushes {get;private set;}
        public void Recall(){resetToy=true;}
        public void Fetch(){forcePlay=true;}
        public void FindCat(){ready=false;HoldInput(false,false);Release();speed=0;strike=0;taps=3;forcePlay=false;nextPlay=8;manualGrace=0;}
        void StopPlay(){chasing=aimBall=autoPlay=nearbyPlay=false;push=playTime=0;}
        bool SafeToy(Point cursor,float scale){
            double x=Ball.X-cursor.X,y=Ball.Y-cursor.Y;
            double distance=Hyp(x,y)/scale;
            if(distance<165 || distance>325)return false;
            // Don't take a shortcut through the control the user is reading.
            double dx=X-Ball.X,dy=Y-Ball.Y;
            double u=Pose.Sat(-(x*dx+y*dy)/Math.Max(1,dx*dx+dy*dy));
            return Hyp(x+u*dx,y+u*dy)>106*scale;
        }
        double BallAngle(float scale){return Math.Atan2(Ball.X-X,(Ball.Y-Y-12*scale)/.34);}
        void StartStrike(int key,bool aim){strike=key;elapsed=0;aimBall=aim;hit=false;}
        void AdvanceGame(double dt,Point cursor,Rectangle screen,Rectangle[] displays,float scale,int pressed,bool moved) {
            Ball.Tick(dt,cursor,Holding||Carrying?cursor:last,screen,displays,scale,resetToy);
            bool local=Ball.Visible && screen.Contains((int)Ball.X,(int)Ball.Y);
            if(nearbyPlay && Office && !SafeToy(cursor,scale)){
                Release();nextPlay=8;strike=0;
            }
            nextPlay=Math.Max(0,nextPlay-dt);manualGrace=Math.Max(0,manualGrace-dt);
            double d=Hyp(Ball.X-X,Ball.Y-Y-12*scale)/scale;
            if(Personality(dt,cursor,scale,pressed,moved,local,d))return;
            if((moved && manualGrace==0 && !committed) || resetToy || !local){
                StopPlay();taps=0;quiet=0;
                if(resetToy)idle=0;
            }
            resetToy=false;
            quiet+=dt;cooldown-=dt;
            if(pressed!=0 && !committed) {
                // A click in another application is just a paw gesture, never a remote lure.
                StopPlay();
                bool reach=!Office && local && d<87 && Hyp(cursor.X-Ball.X,cursor.Y-Ball.Y)<115*scale;
                if(reach){chasing=true;taps=0;}
                if(strike!=0 && elapsed<.115 && (strike&pressed)==0)pressed|=strike;
                StartStrike(pressed,reach);quiet=0;
                // Major turns have to finish before the paw comes down.
                if(reach) elapsed=-Math.Min(.2,Math.Abs(Angle(BallAngle(scale)-p.Yaw))*.075);
            }
            bool requested=forcePlay;forcePlay=false;
            if(!local)return;
            if(Ball.Flicked){quiet=1.75;nextPlay=0;}
            if(requested)manualGrace=1.3;
            if(requested || (!chasing && strike==0 && nextPlay==0 && (taps==0 || quiet>56) && quiet>(Office?5:2.3) && idle>.4 && (!Office || SafeToy(cursor,scale)))){
                nearbyPlay=Office && !requested;
                ChoosePlan();chasing=autoPlay=true;playTime=push=dribble=0;taps=0;strike=0;Enter(Mood.Stalk);return;
            }
            if(!chasing)return;
            playTime+=dt;
            if(playTime>(autoPlay?8:1.25) || (taps>=3 && strike==0 && cooldown<.18)){
                Release();taps=3;nextPlay=12;return;
            }
            if(push>0){
                push-=dt;dribble-=dt;
                // Renew short impulses only while the chest has actually caught up.
                if(d<72 && dribble<=0 && Math.Abs(Angle(BallAngle(scale)-p.Yaw))<.62){
                    double a=KickAngle(scale,0),v=scale*(push<.22?515:345);
                    Ball.Kick(v*Math.Sin(a),v*Math.Cos(a)*.78);
                    dribble=.13;Pushes++;p.Impact=1;
                }
                return;
            }
            if(autoPlay && strike==0 && taps==0 && cooldown<=0 && d<72 && Math.Abs(Angle(BallAngle(scale)-p.Yaw))<.48){
                StartStrike(swat==0?1:swat==1?2:swat==2?3:((Hits&1)==0?2:1),true);
            }
        }
        double KickAngle(float scale,double curve){
            double a=p.Yaw+curve,s=Math.Sin(a),c=Math.Cos(a);
            // Play back into the room rather than trapping the ball against a corner.
            if(Ball.X<arena.Left+120*scale)s=Math.Max(.65,s);
            if(Ball.X>arena.Right-120*scale)s=Math.Min(-.65,s);
            if(Ball.Y<arena.Top+115*scale)c=Math.Max(.72,c);
            if(Ball.Y>arena.Bottom-115*scale)c=Math.Min(-.72,c);
            return Math.Atan2(s,c);
        }
        Rectangle arena;
        void AnimateStrike(double dt,float scale){
            if(strike==0){p.Left=p.Right=p.Impact=p.Lift=0;p.Aim=false;
                if(push>0){p.Impact=.6+.4*Math.Sin(push*21);p.Left=.46*p.Impact;p.Right=.46*(1-p.Impact);}
                return;}
            elapsed+=dt;
            double envelope=Pose.Ease(elapsed/.145)*(1-Pose.Ease((elapsed-.225)/.22));
            p.Left=(strike&1)==0?0:envelope;p.Right=(strike&2)==0?0:envelope;
            p.Lift=Pose.Window(elapsed,0,.185,.08);p.Impact=Pose.Window(elapsed,.13,.32,.055);
            p.Aim=aimBall;
            if(aimBall && !hit) {
                p.AimX=(Ball.X-X)/scale;p.AimY=(Ball.Y-Y)/scale;
                if(elapsed>=.145 && elapsed<.29) {
                    Rig current=new Rig(p);
                    double sn=Math.Sin(p.Yaw),cs=Math.Cos(p.Yaw);
                    for(int i=0;i<2;i++) {
                        if((strike&(1<<i))==0)continue;
                        V pad=current.pad[i];
                        double dx=p.AimX-(pad.x*cs+pad.z*sn);
                        double dy=p.AimY-(23+.34*(pad.z*cs-pad.x*sn)-Math.Sqrt(1-.34*.34)*pad.y);
                        if(Hyp(dx,dy)>23)continue;
                        double a=KickAngle(scale,i==0?.27:-.27),kick=(strike==3?740:525)*scale;
                        if(autoPlay && taps==0){push=swat==3?1.58:swat==2?.54:1.05;dribble=.19;kick=(swat==2?615:swat==3?265:355)*scale;}
                        Ball.Kick(Math.Sin(a)*kick,Math.Cos(a)*kick*.69);
                        hit=true;Hits++;taps++;cooldown=.64;break;
                    }
                }
            }
            if(elapsed>.45){strike=0;aimBall=false;p.Aim=false;}
        }
    }

    // Small shared premultiplied pixel primitives. Both desktop hosts only present pixels.
    internal static class PlayArt
    {
        const int N=224;
        static readonly int[] pixels=new int[N*N];
        public static void Dot(int[] dst,int width,double x,double y,double radius,int argb){
            int a=(int)Math.Max(0,x-radius),b=(int)Math.Min(width-1,x+radius);
            int h=dst.Length/width;
            for(int j=(int)Math.Max(0,y-radius);j<=Math.Min(h-1,y+radius);j++)
                for(int i=a;i<=b;i++)if((i-x)*(i-x)+(j-y)*(j-y)<=radius*radius)dst[j*width+i]=argb;
        }
        public static void Line(int[] dst,int width,double x,double y,double u,double v,double radius,int argb){
            int n=1+(int)Math.Max(Math.Abs(u-x),Math.Abs(v-y));
            for(int j=0;j<=n;j++){double t=(double)j/n;Dot(dst,width,x+(u-x)*t,y+(v-y)*t,radius,argb);}
        }
        public static int[] BallPixels(Yarn ball){
            Array.Clear(pixels,0,pixels.Length);
            for(int j=-9;j<=9;j++)for(int i=-35;i<=35;i++){
                double r=1-i*i/1225.0-j*j/81.0;
                if(r>0)pixels[(j+143)*N+i+112]=((int)(68*r)<<24)|0x00000000;
            }
            double q=ball.Angle,cs=Math.Cos(q),sn=Math.Sin(q);
            double angle=Math.Atan2(ball.TrailY,ball.TrailX);
            for(int layer=0;layer<2;layer++)for(int i=0;i<=80;i++){
                double u=i/80.0,len=25+67*u,side=9*Math.Sin(u*7.5+q*.32);
                Dot(pixels,N,112+len*Math.Cos(angle)-side*Math.Sin(angle),112+len*Math.Sin(angle)+side*Math.Cos(angle),layer==0?4.1:2,layer==0?-1:unchecked((int)0xffbd480e));
            }
            for(int j=-37;j<=37;j++)for(int i=-37;i<=37;i++){
                double r=Math.Sqrt(i*i+j*j);
                if(r>36)continue;
                int rgb=0xfffaf2;
                if(r<33)rgb=0x8f3508;
                if(r<30.6){
                    double x=(cs*i+sn*j)/31,y=(cs*j-sn*i)/31,z=Math.Sqrt(1-x*x-y*y);
                    double warp=(y+.53*x>.34?x-.42*y+.48*z:x-y*.74<-.21?y+.84*x-.48*z:x+.37*y-.52*z);
                    double line=Math.Cos(33*warp),light=-.42*i/31-.56*j/31+.48*z;
                    rgb=line<-.78?0x963607:line<-.53?0xb94608:light<.06?0xc24a09:line>.66?0xf78326:0xe15b0b;
                    if(light>.8 && line>.75)rgb=0xffab4b;
                }
                pixels[(112+j)*N+112+i]=unchecked((int)0xff000000)|rgb;
            }
            if(ball.Glow>0)for(int k=0;k<3;k++){
                double a=-.57-k*.89,d=44+(1-ball.Glow/.22)*13;
                Line(pixels,N,112+d*Math.Cos(a),112+d*Math.Sin(a),112+(d+8)*Math.Cos(a),112+(d+8)*Math.Sin(a),2.5,unchecked((int)0xffffb642));
            }
            return pixels;
        }
#if !MAC
        static readonly Bitmap tile=new Bitmap(N,N,PixelFormat.Format32bppPArgb);
        public static void DrawBall(Graphics g,Yarn ball){
            var data=tile.LockBits(new Rectangle(0,0,N,N),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(BallPixels(ball),0,data.Scan0,N*N);}finally{tile.UnlockBits(data);}
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(tile,new Rectangle(0,0,112,112),0,0,N,N,GraphicsUnit.Pixel);
        }
#endif
    }
}
