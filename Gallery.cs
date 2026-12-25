using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace WangCai
{
    // Deterministic desktop traces. Never sends OS input or captures another application.
    static class Gallery
    {
        static readonly Rectangle[] screen={new Rectangle(0,0,1680,1000)};
        static readonly Point rest=new Point(742,566);
        const double dt=1.0/60;
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        static Controller NewCat(){
            var c=new Controller{DemoPlan=0,Office=false};for(int i=0;i<77;i++)c.Update(dt,rest,screen,1);
            return c;
        }
        static Point Tease(Controller c,int i){
            return new Point((int)c.X+(int)(43*Math.Sin(.107*i)),(int)c.Y+49);
        }
        static Controller FaceFront(){
            var c=NewCat();c.Ball.Enabled=false;
            Point ahead=new Point((int)c.X,(int)c.Y+200);
            for(int i=0;i<85;i++)c.Update(dt,ahead,screen,1);
            return c;
        }
        static Point Shake(int i){return new Point(760+(int)(125*Math.Sin(i*.37)),566);}
        internal static void Exercise(){
            ExerciseOffice();
            var c=FaceFront();double x=c.X,y=c.Y;double min=1,max=-1;int seen=0;
            for(int i=0;i<56;i++){
                Pose q=c.Update(dt,Tease(c,i),screen,1);
                if(c.State==Mood.Watch){min=Math.Min(min,q.EyeX);max=Math.Max(max,q.EyeX);seen++;}
            }
            Assert(seen>36 && c.X==x && c.Y==y && max-min>.35,"head tracking "+seen+" / "+(max-min));
            c=NewCat();bool zoom=false;
            for(int i=0;i<85;i++){Pose q=c.Update(dt,Shake(i),screen,1);zoom|=q.Dash>.8 && q.Run>.5;}
            Assert(zoom,"rapid reversal");
            c=NewCat();for(int i=0;i<80;i++){c.Update(dt,new Point(770+5*i,566),screen,1);Assert(c.State!=Mood.Zoom,"straight motion");}
            c=NewCat();int bx=(int)c.Ball.X,by=(int)c.Ball.Y;
            c.Update(dt,new Point(bx-65,by),screen,1);
            c.Update(dt,new Point(bx+30,by),screen,1);
            Assert(c.Ball.Flicked && c.State==Mood.Chase,"flick must immediately attract cat");
            for(int i=0;i<160 && c.Hits==0;i++){
                c.Update(dt,new Point(430-i,220+i),screen,1);
                Assert(c.State==Mood.Chase || c.State==Mood.Nest,"mouse stole ball focus");
            }
            Assert(c.Hits>0,"flick missed");
            c=NewCat();c.Fetch();int wiggles=0;bool wig=false,nuzzle=false,land=false,nap=false,open=false,stretch=false,decide=false,tail=false;
            double arc=0;
            for(int i=0;i<1550;i++){
                Pose p=c.Update(dt,rest,screen,1);
                if(p.Wiggle>.6 && !wig)wiggles++;wig=p.Wiggle>.6;
                if(p.Nuzzle>.7){nuzzle=true;Assert(Math.Abs(c.X-c.Ball.X)>49,"toy under torso");}
                arc=Math.Max(arc,p.Air);land|=c.State==Mood.Chase;
                if(c.State==Mood.Sleep && p.Nap>.9){nap=true;tail|=Math.Abs(p.Dream)>.5;Assert(Math.Abs(c.Ball.X-c.X)<85,"nap far from toy");}
                open|=p.Open>.2 && p.Open<.8 && p.Nap>.8;stretch|=c.State==Mood.Wake && p.Bow>.85;decide|=c.State==Mood.Decide;
            }
            Console.WriteLine("Watch + zoom + flick OK; wiggles={0} leap={1:F2} nuzzle={2} sleep={3} twitch={4} eyes={5} stretch={6} decide={7}",wiggles,arc,nuzzle,nap,tail,open,stretch,decide);
            Assert(wiggles==2 && arc>.95 && land && nuzzle && nap && tail && open && stretch && decide,"personality cycle");
            c=new Controller();var used=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<144;i++)Assert(used.Add(c.ChoosePlan()),"repeated plan");
            for(int i=0;i<144;i++){
                c=NewCat();c.DemoPlan=i;c.Fetch();bool nest=false;
                for(int n=0;n<670;n++){
                    Pose q=c.Update(dt,rest,screen,1);if(c.State==Mood.Nest && c.Age>1.4){
                        nest=(i<48?q.Hug>.8:i<96?q.Groom>.8:q.Bow>.8);break;
                    }
                }
                Assert(nest && c.Hits>0,"plan "+i+" failed "+c.State);
            }
            c=NewCat();Point grab=new Point((int)c.X,(int)c.Y);
            for(int i=0;i<18;i++){c.HoldInput(true,true);c.Update(dt,grab,screen,1);Assert(!c.Carrying,"lifted too early");}
            for(int i=0;i<36;i++){c.HoldInput(true,false);c.Update(dt,new Point(378+i*8,340),screen,1);}
            Assert(c.Carrying && c.X==658 && c.Y==356,"carry");
            c.HoldInput(false,false);double compression=0,bounce=0,fall=0;
            for(int i=0;i<56;i++){
                Pose p=c.Update(dt,new Point(658,340),screen,1);
                if(i==9)fall=c.Y-356;
                compression=Math.Max(compression,p.Landed);bounce=Math.Max(bounce,p.Bounce);
            }
            Assert(c.State==Mood.Land && c.X==658 && c.Y==408 && fall>5 && fall<20 && compression>.95 && bounce>.95,"fall, squat, bounce");
            Console.WriteLine("Lift: 72 logical px; fall midpoint {0:F1}; squat {1:F2}; rebound {2:F2}",fall,compression,bounce);
            Console.WriteLine("144 distinct plans, 144 contact/finish checks, hold and release OK");
        }

        static void ExerciseOffice(){
            var c=new Controller();c.Ball.Enabled=false;
            Assert(c.Office,"office must be the default");
            foreach(float scale in new float[]{.75f,1,1.5f,2.5f}){
                foreach(Point point in new[]{rest,new Point(0,0),new Point(1679,999),new Point(1,995),new Point(1678,1)}){
                    for(int i=0;i<190;i++)c.Update(dt,point,screen,scale);
                    double d=Math.Sqrt(Math.Pow(c.X-point.X,2)+Math.Pow(c.Y-point.Y,2))/scale;
                    Assert(d>105 && d<190,"workspace gap "+d);
                    Point hit=new Point((int)c.X,(int)c.Y);
                    Pose p=c.Update(dt,hit,screen,scale,1);
                    int[] pixels=PetArt.CatPixels(p,false);int w=(int)Math.Sqrt(pixels.Length);
                    Assert((pixels[(w/2)*w+w/2]>>24)==-1,"cursor cut a hole in the cat");
                    for(int j=0;j<pixels.Length;j++){
                        uint pixel=unchecked((uint)pixels[j]);uint a=pixel>>24;
                        Assert((pixel&255)<=a && ((pixel>>8)&255)<=a && ((pixel>>16)&255)<=a,"invalid premultiplied pixel");
                    }
                    for(int i=0;i<90;i++)c.Update(dt,hit,screen,scale);
                    Assert(Math.Sqrt(Math.Pow(c.X-hit.X,2)+Math.Pow(c.Y-hit.Y,2))>105*scale,"failed to step aside");
                }
            }
            int[] toy=PlayArt.BallPixels(new Yarn());
            Assert((toy[112*224+112]>>24)==-1,"cursor cut a hole in yarn");
            foreach(bool office in new[]{true,false}){
                var cat=new Controller{Office=office};cat.Ball.Enabled=false;
                for(int i=0;i<80;i++)cat.Update(dt,rest,screen,1);
                var hit=new Point((int)cat.X,(int)cat.Y);
                cat.HoldInput(false,false,true);cat.Update(dt,hit,screen,1);
                Assert(!cat.Holding && Math.Abs(cat.X-hit.X)<1,"Ctrl alone must not lift or repel");
                cat.HoldInput(true,true,true);cat.Update(dt,hit,screen,1);
                Assert(cat.Carrying,"Ctrl grab must start on first frame");
                cat.HoldInput(true,false,false);cat.Update(dt,hit,screen,1);
                Assert(cat.Carrying,"mouse owns grab until button up");
                cat.HoldInput(false,false);cat.Update(dt,hit,screen,1);
                Assert(cat.State==Mood.Land && cat.Office==office,"drop changed mode");
                cat.HoldInput(true,false);cat.HoldInput(true,true,true);
                Assert(!cat.Holding,"must not steal a drag that started outside");
            }
            var reading=new Controller();
            for(int i=0;i<660;i++)reading.Update(dt,rest,screen,1);
            Assert(reading.Hits==0 && Math.Abs(reading.X-rest.X)<165,"crossed screen while reading");
            reading.Fetch();for(int i=0;i<345 && reading.Hits==0;i++)reading.Update(dt,rest,screen,1);
            Assert(reading.Hits>0,"explicit play disabled");
            Console.WriteLine("20 cursor approaches: full silhouettes, step-aside, Ctrl drag and drop in both modes OK");
        }
        static void Cell(Graphics g,int row,int col,Controller c,Pose pose,bool ball,float zoom){
            var state=g.Save();int left=col*240,top=row*214+39;
            g.SetClip(new Rectangle(left,top,240,174));
            float center=left+120;
            if(ball)center-=Math.Max(-22,Math.Min(22,(c.Ball.X-c.X)*zoom*.23f));
            g.TranslateTransform(center,top+97);g.ScaleTransform(zoom,zoom);
            if(ball){var s=g.Save();g.TranslateTransform(c.Ball.X-c.X-56,c.Ball.Y-c.Y-56);PlayArt.DrawBall(g,c.Ball);g.Restore(s);}
            g.TranslateTransform(-96,-96);PetArt.Draw(g,pose,false);g.Restore(state);
        }
        static void Sheet(string file,string[] titles,Action<Graphics> samples){
            using(var bmp=new Bitmap(1440,214*titles.Length))using(var g=Graphics.FromImage(bmp))
            using(var label=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var note=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var ink=new SolidBrush(Color.FromArgb(40,64,65)))using(var muted=new SolidBrush(Color.FromArgb(84,112,114)))
            using(var rule=new Pen(Color.FromArgb(198,215,212))){
                g.Clear(Color.FromArgb(233,241,238));g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for(int i=0;i<titles.Length;i++){
                    var parts=titles[i].Split('|');int y=i*214;
                    g.DrawLine(rule,30,y,1410,y);g.DrawString(parts[0],label,ink,30,y+14);g.DrawString(parts[1],note,muted,190,y+19);
                    g.DrawString("WANGCAI    /    0"+(i+1),note,muted,1270,y+19);
                }
                samples(g);bmp.Save(Path.Combine("docs",file),ImageFormat.Png);
            }
        }
        internal static void Capture(){
            Directory.CreateDirectory("docs");
            using(var b=new Bitmap(1440,398))using(var g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(203,222,218));
                for(int i=0;i<16;i++){
                    g.ResetTransform();g.TranslateTransform(90+i%8*180,119+i/8*199);g.ScaleTransform(1.27f,1.27f);g.TranslateTransform(-96,-96);
                    PetArt.Draw(g,new Pose{Yaw=i*Math.PI/8,Time=.15},false);
                }
                b.Save("docs/turn.png",ImageFormat.Png);
            }
            using(var b=new Bitmap(1100,340))using(var g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(196,217,213));
                for(int i=0;i<4;i++){
                    g.ResetTransform();g.TranslateTransform(131+275*i,i==0?166:206);
                    float zoom=i==0?3.35f:2.28f;
                    g.ScaleTransform(zoom,zoom);g.TranslateTransform(-96,-96);
                    if(i==0)PetArt.Crown(g);else PetArt.Draw(g,new Pose{Yaw=i==1?0:i==2?.84:Math.PI,Time=.38},false);
                }
                b.Save("docs/crown.png",ImageFormat.Png);
            }
            using(var b=new Bitmap(1320,540))using(var g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(241,241,239));using(var dark=new SolidBrush(Color.FromArgb(27,28,33)))g.FillRectangle(dark,0,270,1320,270);
                for(int i=0;i<10;i++){
                    double[] angles={0,1.06,Math.PI,-1.57,1.57};
                    var p=new Pose{Yaw=angles[i%5],Time=1.1};
                    g.ResetTransform();g.TranslateTransform(132+i%5*264,157+i/5*270);g.ScaleTransform(1.88f,1.88f);g.TranslateTransform(-96,-96);PetArt.Draw(g,p,false);
                }
                b.Save("docs/coat.png",ImageFormat.Png);
            }
            Sheet("play-sequence.png",new[]{"盯紧 · 扭屁股|Stalk & wiggle","起跳 · 落地|Pounce","拢球 · 蹭一蹭|Paws & nuzzle","睡觉 · 梦中甩尾|Catnap","睁眼 · 伸懒腰|Wake & stretch"},delegate(Graphics g){
                Mood[] beats={Mood.Coil,Mood.Leap,Mood.Nest,Mood.Sleep,Mood.Wake};
                double[,] marks={{.05,.34,.56,.78,1,1.2},{.025,.1,.17,.235,.31,.36},{.37,.56,.8,1.3,1.7,2.47},{1,1.75,1.94,2.14,2.26,2.5},{.01,.37,.8,1.35,1.85,2.57}};
                var c=NewCat();c.Fetch();int row=0,col=0;
                for(int i=0;i<1800 && row<5;i++){
                    Pose q=c.Update(dt,rest,screen,1);
                    if(c.State!=beats[row] || c.Age<marks[row,col])continue;
                    Cell(g,row,col,c,q,row>=2 || (row==1 && col>=3),row==1?1.18f:row>=2?1.22f:1.42f);
                    if(++col==6){col=0;row++;}
                }
                Assert(row==5,"missing gallery row "+row);
            });
            Sheet("pointer-sequence.png",new[]{"假装没看见|Eyes first, head second","突然冲刺|Zoomies","抬爪 · 拍击|Left, right & both paws","拎起 · 轻轻放下|Lift & land"},delegate(Graphics g){
                for(int row=0;row<3;row++){
                    var c=row==1?NewCat():FaceFront();int n=0;
                    Point front=new Point((int)c.X,(int)c.Y+77);
                    for(int i=0;i<150 && n<6;i++){
                        Pose q=c.Update(dt,row==0?Tease(c,i):row==1?Shake(i):front,screen,1,row==2 && i%40==0?1+i/40:0);
                        if((row==0 && i==7+n*11) || (row==1 && c.State==Mood.Zoom && c.Age>.075+.135*n) || (row==2 && i==n/2*40+5+n%2*7))Cell(g,row,n++,c,q,false,row==1?1.25f:1.44f);
                    }
                    Assert(n==6,"pointer frames");
                }
                var carry=FaceFront();int col=0;
                for(int i=0;i<134;i++){
                    carry.HoldInput(i<76,true);
                    Pose q=carry.Update(dt,new Point(760+(int)(65*Math.Sin(.1*i)),530),screen,1);
                    if(col<6 && i==new[]{10,48,90,100,110,132}[col])Cell(g,3,col++,carry,q,false,.98f);
                }
            });
        }
    }
}
