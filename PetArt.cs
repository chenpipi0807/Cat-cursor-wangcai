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
        const int Cream=0xFFFAF0, Milk=0xFFFEF9, Ginger=0xEBA25D, Gold=0xF5B874, Rust=0xC9793B, Ink=0x493533;
        const int Face=1, Ear=2, Hind=3, Tail=4;
        readonly int[] color=new int[W*W];
        readonly float[] depth=new float[W*W];
#if !MAC
        readonly Bitmap image=new Bitmap(W,W,PixelFormat.Format32bppPArgb);
        internal static void Draw(Graphics g,Pose p,bool showBones) { painter.Paint(g,p,showBones); }
#endif
        static readonly PetArt painter=new PetArt();
        V across,up,front,fx,fy,fz;
        Rig rig;
        Pose pose;
        double floorY;
        V Project(V a) {return new V(96+V.Dot(across,a),floorY-V.Dot(up,a),V.Dot(front,a));}
        V Head(V a) {return rig.head+fx*a.x+fy*a.y+fz*a.z;}
        static int Shade(int rgb,int mul) {
            return unchecked((int)0xFF000000u) | ((((rgb&0xff00ff)*mul)>>8)&0xff00ff) | ((((rgb&0xff00)*mul)>>8)&0xff00);
        }
        static bool Oval(double x,double y,double rx,double ry) {return x*x/(rx*rx)+y*y/(ry*ry)<1;}
        int Features(double x,double y,double z)
        {
            double a=Math.Abs(x);
            // The ginger cap is split by a tall, slightly off-centre white blaze.
            double edge=9.2-.23*y+1.3*Math.Sin(y*.19)+(x>0?-1.7:2.7);
            if(a>edge && y> (x>0?4:8)+.34*(18-a)+.18*(z-17) + .035*(a-18)*(a-18) && z>-16) {
                double line=a+.26*y;
                if(y>12 && (Math.Abs(line-17)<(y-12)*.16 || Math.Abs(line-23)<(y-12)*.13))return Ginger;
                return x>0?Ginger:Gold;
            }
            if(z<4)return Cream;
            double dx=a-12,dy=y+2.1-.08*dx;
            double closed=rig.blink;
            double height=6.35*(1-closed);
            if(closed>.82) {
                if(Math.Abs(dx)<5.3 && Math.Abs(dy-.078*dx*dx+1.5)<1.05)return Ink;
            } else if(Oval(dx,dy,5.95,height+.4)) {
                if(!Oval(dx,dy+.5,5.2,height-.55))return Ink;
                double pupil=dx+.88-(x<0?-1:1)*pose.EyeX*2.55;
                dy-=pose.EyeY*1.7;
                if(Oval(pupil+(x<0?-2.05:1.45),dy-2.15,1.5,1.57))return 0xFFFFFF;
                if(Oval(pupil-(x<0?-1:1.65),dy+1.7,.58,.58))return 0xFFF6D7;
                if(Oval(pupil,dy-.95,3.83+.88*Math.Max(pose.Dash,pose.Coiled),5.55))return 0x282229;
                return dy<-2.3?0xC1BA74:0x81764C;
            }
            if(Oval(a-18,y+9,4.4,1.65))return 0xFAD7C9;
            if(a<3 && y< -6.5 && y> -9.8+Math.Pow(a,1.45)*.66) return y< -8.8?0xBE6570:0xEF8B92;
            if(a<.54 && y< -9 && y> -11.1)return Ink;
            if(Oval(a-2.45,y+10.6,2.95,2.25)&&!Oval(a-2.45,y+10.1,2.4,1.7)&&y< -10.6)return Ink;
            double tongue=pose.Groom*(.63+.37*Math.Sin(pose.Time*10))+pose.Purr;
            if(tongue>.16 && Oval(x,y+12.2,2.3,3.6*tongue))return 0xF38491;
            if(Oval(a-6,y+10,6,4.6))return Milk;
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
                        else if(f>.46 && Math.Abs(x)<.63 && param<.91 && param>.06)c=param<.3?0xF5A299:0xF8B4AB;
                    } else if(kind==Hind) {
                        double along=param-.17*b;
                        if(along>.08 && along<.69)c=along>.38 && along<.48?Rust:Ginger;
                    } else if(kind==Tail) {
                        if(param<.11)c=Cream;else if(param>.94)c=Gold;
                    }
                    double light=.71*b-.34*a+.58*z;
                    int lum=(int)(250+Math.Min(6,light*12)-Math.Max(0,.34-light)*17);
                    if(kind!=Face && kind!=Ear)lum=(int)(243+(lum-243)*.48);
                    if(rgb==Cream && kind==0 && center.y<10)lum-=3;
                    color[pos]=Shade(c,lum);
                }
            }
        }
        void Ball(V c,double r,int rgb){Blob(c,r,r,r,rgb,0,0);}
        void Outline()
        {
            // Thin cocoa key line and a light sticker rim keep white fur readable on white windows.
            const int mid=2*S,diag=3*S/2,thin=S/2;
            for(int y=mid;y<W-mid;y++)for(int x=mid;x<W-mid;x++) {
                int i=y*W+x;float d=depth[i];
                if(d==0) {
                    if(depth[i-thin]+depth[i+thin]+depth[i-thin*W]+depth[i+thin*W]>0)color[i]=unchecked((int)0xff815f4e);
                    else if(depth[i-mid]+depth[i+mid]+depth[i-W*mid]+depth[i+W*mid]+depth[i-diag*W-diag]+depth[i+diag*W+diag]+depth[i-diag*W+diag]+depth[i+diag*W-diag]>0)color[i]=unchecked((int)0xffFFFEF9);
                    continue;
                }
                if(depth[i-thin]*depth[i+thin]*depth[i-thin*W]*depth[i+thin*W]==0)color[i]=unchecked((int)0xff916e5a);
                else if(d-depth[i-S]>14 || d-depth[i+S]>14 || d-depth[i-S*W]>14 || d-depth[i+S*W]>14)
                    color[i]=Shade(color[i],195);
            }
        }
        void Build()
        {
            Array.Clear(depth,0,depth.Length);Array.Clear(color,0,color.Length);
            for(int j=1;j<rig.tail.Length;j++)for(int h=0;h<3;h++) {
                double s=(h+1)/3.0,k=(j-1+s)/18.0,rad=5.85-1.4*k;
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
                    Blob(v,r,r,r,Cream,fore?0:Hind,i==2?f:(f+.18));
                }
                Blob(c+new V(0,.35,1.6),6.7,5.6,6.6,Milk,0,0);
            }
            for(int i=0;i<=12;i++) {
                double f=i/12.0;
                double rad=18.9-1.35*Math.Sin(f*Math.PI)-f;
                V v=V.Lerp(rig.hip,rig.chest,f);v.y+=1.8*Math.Sin(f*Math.PI);
                Blob(v,rad,Math.Min(v.y+1,rad*.94),rad,Cream,0,0);
            }
            for(int j=0;j<5;j++) Ball(V.Lerp(rig.chest,rig.head,j*.2),16-j*.4,Cream);
            for(int s=-1;s<=1;s+=2) {
                double twitch=Math.Pow(Math.Max(0,Math.Cos(pose.Time*3.7+s)),20)*3;
                for(int j=0;j<=17;j++) {
                    double f=j/17.0;
                    V e=Head(new V(s*(16+6*f+twitch*f+pose.Nap*4*f),14+20*f-pose.Nap*7*f,1-3*f));
                    double w=11.5-9*f;
                    Blob(e,w,w*.9,w*.76,j>14?Cream:(s<0?Gold:Ginger),Ear,f);
                }
            }
            Blob(rig.head,30,25,25,Cream,Face,0);
            Outline();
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
        int[] Compose(Pose p,bool bones)
        {
            pose=p;rig=new Rig(p);
            double h=Math.Sin(p.Yaw),k=Math.Cos(p.Yaw),e=.34,t=Math.Sqrt(1-e*e);
            across=new V(k,0,h);front=new V(-h*t,e,k*t);up=new V(h*e,t,-k*e);
            floorY=119-9*p.Nap;
            double a=rig.turn,b=rig.pitch,c=rig.roll;
            V right=new V(Math.Cos(a),0,-Math.Sin(a)),forward=new V(Math.Sin(a),0,Math.Cos(a)),vertical=new V(0,1,0);
            fz=forward*Math.Cos(b)+vertical*Math.Sin(b);
            V top=vertical*Math.Cos(b)-forward*Math.Sin(b);
            fy=top*Math.Cos(c)-right*Math.Sin(c);fx=right*Math.Cos(c)+top*Math.Sin(c);
            Build();
            double w=32+Math.Abs(h)*18,r=13+Math.Abs(k)*6;
            for(int j=(int)((floorY-r)*S);j<=(floorY+r)*S;j++)for(int i=(int)((98-w)*S);i<=(98+w)*S;i++){
                if(color[j*W+i]!=0)continue;
                double sx=(i/(double)S-98)/w,sy=(j/(double)S-floorY)/r;
                int alpha=(int)(50*Pose.Ease(1.6*(1-sx*sx-sy*sy)));
                color[j*W+i]=(alpha<<24)|(alpha/5<<16)|(alpha/7<<8)|alpha/6;
            }
            {
                for(int s=-1;s<=1;s+=2){
                    V n=fx*(.79*s)+fz*.59;
                    if(V.Dot(n,front)<.04)continue;
                    for(int j=0;j<2;j++) {
                        V start=Project(Head(new V(22*s,-7-3*j,14)));
                        V end=Project(Head(new V(37*s,-5-9*j,16)));
                        PlayArt.Line(color,W,start.x*S,start.y*S,end.x*S,end.y*S,.48*S,unchecked((int)0xffa28b7c));
                    }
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
                Bone(Color.SeaGreen,Head(new V(-21,30,0)),rig.head,Head(new V(21,30,0)));
            }
            return color;
        }
#if !MAC
        void Paint(Graphics g,Pose p,bool bones) {
            Compose(p,bones);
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
