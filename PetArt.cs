using System;
using System.Drawing;
#if !MAC
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
#endif

namespace WangCai
{
    // CPU orthographic renderer. Each visible pixel keeps the closest surface of a
    // swept volume. Markings are attached to that surface, not screen coordinates.
    internal sealed class PetArt
    {
#if PROOF
        const int S=4;
#else
        const int S=2;
#endif
        const int W=192*S;
        const int Cream=0xFFF6E9, Milk=0xFFF8EE, Ginger=0xE99C55, Gold=0xF2B26D, Rust=0xD47A36, Ink=0x1F1818;
        const int Face=1, Ear=2, Hind=3, Tail=4;
        readonly int[] color=new int[W*W];
        readonly float[] depth=new float[W*W];
#if !MAC
        readonly Bitmap image=new Bitmap(W,W,PixelFormat.Format32bppPArgb);
        internal static void Draw(Graphics g,Pose p,bool showBones) { painter.Paint(g,p,showBones); }
#endif
        static readonly PetArt painter=new PetArt();
        internal static bool Hit(double localX,double localY){
            if(localX<0 || localY<0 || localX>=192 || localY>=192)return false;
            return painter.depth[(int)(localY*S)*W+(int)(localX*S)]>0;
        }
        V across,up,front,fx,fy,fz;
        Rig rig;
        Pose pose;
        double floorY;
        V Project(V a) {return new V(96+V.Dot(across,a),floorY-V.Dot(up,a),V.Dot(front,a));}
        V Head(V a) {return rig.head+fx*a.x+fy*a.y+fz*a.z;}
        static bool Oval(double x,double y,double rx,double ry) {return x*x/(rx*rx)+y*y/(ry*ry)<1;}
        int Features(double x,double y,double z)
        {
            double a=Math.Abs(x);
            // Scalp coordinates, not camera coordinates. Two asymmetric patches
            // run from the front ear roots along the crown, leaving the nape white.
            bool wide=x>0;
            double edge=wide?5.4+.018*(y-13)*(y-13):7.6+.032*(y-20)*(y-20);
            double back=-2.8+.032*(a-17)*(a-17);
            // The larger patch skirts the brow and curls downward past the outer eye corner.
            double brow=wide?4.65+.026*(a-12)*(a-12)-10.7*Pose.Ease((a-16)/6)+.33*Math.Max(0,a-24)
                            :11.7+.052*(a-16)*(a-16);
            bool patch=z>back && a>edge && y>brow && (a-edge)*(y-brow)>2.8;
            if(patch && !(wide && z>12 && Oval(a-11.4,y+1.9,6.9,7.8))){
                double tuft=a-.12*z;
                if(y>12 && z>5 && Math.Abs(tuft-13)<.075*(y-12))return 0xE99E54;
                return wide?0xF0AD65:0xF3B572;
            }
            if(z<4)return Cream;
            double dx=a-11.4,dy=y+1.9;
            double closed=rig.blink;
            double height=5.6*(1-closed);
            if(closed>.82) {
                if(Math.Abs(dx)<4.1 && Math.Abs(dy-.07*dx*dx+.7)<.93)return Ink;
            } else {
                double pupil=dx+.48-(x<0?-1:1)*pose.EyeX*1.58;
                if(Oval(pupil,dy-pose.EyeY*1.18,4.3+.46*Math.Max(pose.Dash,pose.Coiled),height))return Ink;
                if(Oval(dx,dy,6.2,height+1.75))return 0xFFFFFF;
            }
            if(Oval(a-17,y+8.8,3.7,1.4))return 0xFFDAC8;
            if(Oval(x,y+6,1.9,1.22))return 0xF1928C;
            return Cream;
        }

        void Blob(V center,double rx,double ry,double rz,int rgb,int kind,double param)
        {
            V q=Project(center);
            double cx=q.x*S-.5,cy=q.y*S-.5,sx=rx*S,sy=ry*S;
            int low=Math.Max(1,(int)Math.Ceiling(cy-sy)),high=Math.Min(W-2,(int)(cy+sy));
            for(int j=low;j<=high;j++) {
                double b=(cy-j)/sy, h=1-b*b, span=sx*Math.Sqrt(Math.Max(0,h));
                int left=Math.Max(1,(int)Math.Ceiling(cx-span)),right=Math.Min(W-2,(int)(cx+span));
                for(int i=left;i<=right;i++) {
                    double a=(i-cx)/sx, z=Math.Sqrt(Math.Max(0,h-a*a)),d=q.z+rz*z+120;
                    int pos=W*j+i;
                    if(d<=depth[pos])continue;
                    depth[pos]=(float)d;
                    int c=rgb;
                    if(kind==Face || kind==Ear) {
                        V n=across*a+up*b+front*z;
                        double x=V.Dot(n,fx),y=V.Dot(n,fy),f=V.Dot(n,fz);
                        if(kind==Face)c=Features(x*30,y*25,f*25);
                        else {
                            int side=V.Dot(center-rig.head,fx)>0?1:-1;
                            // One continuous coat from brow to root, rim and back. Only the
                            // forward-facing inner triangle is skin, not a second coat.
                            V local=center-rig.head+n*rx;
                            double lateral=V.Dot(local,fx)*side,vertical=V.Dot(local,fy);
                            double hEar=(vertical-19)/(22-pose.Nap*9);
                            double centerline=17.3+7*hEar+pose.Nap*3*hEar;
                            double seam=(side>0?30.5:27.5)-.34*(lateral-16)-pose.Nap*4;
                            double inside=side>0?6.4:8.8;
                            if(vertical<seam && lateral>inside)
                                c=side>0?0xF0AD65:0xF3B572;
                            if(f>.32 && hEar>.055 && hEar<1 && Math.Abs(lateral-centerline)<(8.4-7.65*hEar))c=0xF8B4AB;
                        }
                    } else if(kind==Hind) {
                        double along=param-.17*b;
                        if(along>.08 && along<.69)c=along>.38 && along<.48?Rust:Ginger;
                    } else if(kind==Tail) {
                        if(param<.24)c=0xB96434;else if(param>.86)c=0xF4BA77;
                    }
                    color[pos]=unchecked((int)0xff000000)|c;
                }
            }
        }
        void Ball(V c,double r,int rgb){Blob(c,r,r,r,rgb,0,0);}
        void Outline()
        {
            // A single paper-white silhouette, never a dark outline around the fur.
            const int mid=3*S,diag=2*S;
            for(int y=mid;y<W-mid;y++)for(int x=mid;x<W-mid;x++) {
                int i=y*W+x;float d=depth[i];
                if(d==0) {
                    if(depth[i-mid]+depth[i+mid]+depth[i-W*mid]+depth[i+W*mid]+depth[i-diag*W-diag]+depth[i+diag*W+diag]+depth[i-diag*W+diag]+depth[i+diag*W-diag]>0)color[i]=unchecked((int)0xffFFFEF9);
                    continue;
                }
                if(color[i]==unchecked((int)0xff000000|Cream) && depth[i-S]>0 && depth[i+S]>0 && depth[i+S*W]>0 &&
                   (d-depth[i-S]>17 || d-depth[i+S]>17 || d-depth[i+S*W]>17))color[i]=unchecked((int)0xffF4E2CB);
            }
        }
        void Build()
        {
            Array.Clear(depth,0,depth.Length);Array.Clear(color,0,color.Length);
            for(int j=1;j<rig.tail.Length;j++)for(int h=0;h<3;h++) {
                double s=(h+1)/3.0,k=(j-1+s)/18.0,rad=6.95-1.45*k;
                int c=k% .19<.063?Rust:Gold;
                Blob(V.Lerp(rig.tail[j-1],rig.tail[j],s),rad,rad,rad,c,Tail,k);
            }
            for(int i=0;i<4;i++) {
                bool fore=i<2;
                V a=rig.root[i],b=rig.joint[i],c=rig.pad[i];
                for(int j=0;j<=12;j++) {
                    double f=j/12.0;
                    V v=f<.5?V.Lerp(a,b,2*f):V.Lerp(b,c,2*f-1);
                    double r=(fore?8.7:11.4)*(1-f)+5.4*f;
                    // Looking from behind, screen-right is local -X. Only that thigh is ginger.
                    Blob(v,r,r,r,Cream,i==2?Hind:0,f);
                }
                Blob(c+new V(0,.35,1.6),6.7,5.6,6.6,Milk,0,0);
            }
            for(int i=0;i<=12;i++) {
                double f=i/12.0;
                double rad=18.9-1.35*Math.Sin(f*Math.PI)-f;
                V v=V.Lerp(rig.hip,rig.chest,f);v.y+=1.8*Math.Sin(f*Math.PI);
                Blob(v,rad,Math.Max(5,Math.Min(v.y+1+17*pose.Held,rad*.94)),rad,Cream,0,0);
            }
            for(int j=0;j<5;j++) Ball(V.Lerp(rig.chest,rig.head,j*.2),16-j*.4,Cream);
            HeadVolumes();Outline();
        }
        void HeadVolumes(){
            for(int s=-1;s<=1;s+=2) {
                double twitch=Math.Pow(Math.Max(0,Math.Cos(pose.Time*3.7+s)),20)*3;
                for(int j=0;j<=17;j++) {
                    double f=j/17.0;
                    V e=Head(new V(s*(16.5+7.5*f+twitch*f+pose.Nap*4*f),14+29*f-pose.Nap*10*f,-1.8-8*f));
                    double w=14-11.6*f;
                    Blob(e,w,w*.84,w*.69,Cream,Ear,f);
                }
            }
            Blob(rig.head,30,25,25,Cream,Face,0);
        }
        void Bone(Color c,params V[] points) {
            V last=Project(points[0]);
            foreach(V v in points){
                V p=Project(v);
                PlayArt.Line(color,W,last.x*S,last.y*S,p.x*S,p.y*S,.8*S,c.ToArgb());
                PlayArt.Dot(color,W,p.x*S,p.y*S,1.9*S,c.ToArgb());
                PlayArt.Dot(color,W,p.x*S,p.y*S,.85*S,-1);last=p;
            }
        }
        internal static int[] CatPixels(Pose p,bool bones){return painter.Compose(p,bones);}
#if !MAC
        // Orthographic view down the local up axis, nose towards the bottom.
        internal static void Crown(Graphics g){
            var a=painter;
            a.Compose(new Pose(),false);
            a.across=a.fx;a.up=a.fz*(-1);a.front=a.fy;
            a.rig.head=new V(0,0,0);a.floorY=96;
            Array.Clear(a.color,0,a.color.Length);Array.Clear(a.depth,0,a.depth.Length);
            a.HeadVolumes();a.Outline();a.Blit(g);
        }
#endif
        int[] Compose(Pose p,bool bones)
        {
            pose=p;rig=new Rig(p);
            double h=Math.Sin(p.Yaw),k=Math.Cos(p.Yaw),e=.34,t=Math.Sqrt(1-e*e);
            across=new V(k,0,h);front=new V(-h*t,e,k*t);up=new V(h*e,t,-k*e);
            floorY=119-9*p.Nap-20*p.Height-12*p.Bounce;
            double a=rig.turn,b=rig.pitch,c=rig.roll;
            V right=new V(Math.Cos(a),0,-Math.Sin(a)),forward=new V(Math.Sin(a),0,Math.Cos(a)),vertical=new V(0,1,0);
            fz=forward*Math.Cos(b)+vertical*Math.Sin(b);
            V top=vertical*Math.Cos(b)-forward*Math.Sin(b);
            fy=top*Math.Cos(c)-right*Math.Sin(c);fx=right*Math.Cos(c)+top*Math.Sin(c);
            Build();
            double ground=119-9*p.Nap+52*p.Height;
            double width=1-.46*p.Height+.24*p.Landed-.12*p.Bounce;
            double w=(32+Math.Abs(h)*18)*width,r=(13+Math.Abs(k)*6)*width;
            for(int j=(int)((ground-r)*S);j<=(ground+r)*S;j++)for(int i=(int)((98-w)*S);i<=(98+w)*S;i++){
                if(color[j*W+i]!=0)continue;
                double sx=(i/(double)S-98)/w,sy=(j/(double)S-ground)/r;
                int alpha=(int)((53-20*p.Height+14*p.Landed)*Pose.Ease(1.6*(1-sx*sx-sy*sy)));
                color[j*W+i]=(alpha<<24)|(alpha/5<<16)|(alpha/7<<8)|alpha/6;
            }
            if(p.Puff>0){
                double u=p.Puff;
                for(int side=-1;side<=1;side+=2)for(int j=0;j<3;j++){
                    double x=96+side*(24+j*5+u*(15+j*6)),y=121-j*2-Math.Sin(u*2.5)*(4+j*4);
                    PlayArt.Dot(color,W,x*S,y*S,(4.8-j*.8)*(1-u)*S,unchecked((int)0xffffcb88));
                }
            }
            if(p.Dash>.25 || p.Air>.37){
                double dir=h>=0?-1:1;
                for(int j=0;j<3;j++){
                    double y=(82+j*10)*S,x=(96+dir*(55+8*Math.Sin(26*p.Time+j)))*S;
                    PlayArt.Line(color,W,x,y,x+dir*(j==1?22:12)*S,y-2*S,S,unchecked((int)0xfff3b363));
                }
            }
            if(p.Nap>.8 && p.Open<.12) {
                V center=Project(rig.head);
                for(int j=0;j<2;j++) {
                    double f=(p.Time*.45+j*.5)%1;
                    double x=(center.x+25+Math.Sin(f*4)*3)*S,y=(center.y-21-f*22)*S,z=(4+f*4)*S;
                    int a1=(int)(220*Math.Sin(f*Math.PI)),ink=(a1<<24)|(a1*91/255<<16)|(a1*100/255<<8)|a1*138/255;
                    PlayArt.Line(color,W,x,y,x+z,y-S,S,ink);
                    PlayArt.Line(color,W,x+z,y-S,x+S,y+z,S,ink);
                    PlayArt.Line(color,W,x+S,y+z,x+z+S,y+z-S,S,ink);
                }
            }
            if(bones){
                Bone(Color.MediumPurple,rig.tail);
                for(int i=0;i<4;i++)Bone(i%2==0?Color.DeepSkyBlue:Color.Crimson,rig.root[i],rig.joint[i],rig.pad[i]);
                Bone(Color.DarkOrange,rig.hip,rig.chest,rig.head);
                Bone(Color.SeaGreen,Head(new V(-24,43,0)),rig.head,Head(new V(24,43,0)));
            }
            return color;
        }
#if !MAC
        void Paint(Graphics g,Pose p,bool bones) {
            Compose(p,bones);
            Blit(g);
        }
        void Blit(Graphics g){
            BitmapData bits=image.LockBits(new Rectangle(0,0,W,W),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try{Marshal.Copy(color,0,bits.Scan0,color.Length);}finally{image.UnlockBits(bits);}
            GraphicsState state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(image,new Rectangle(0,0,192,192),0,0,W,W,GraphicsUnit.Pixel);
            g.Restore(state);
        }
#endif
    }
}
