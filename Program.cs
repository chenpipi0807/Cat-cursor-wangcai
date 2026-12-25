using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;

namespace WangCai
{
    static class Program
    {
        [STAThread] static int Main(string[] args)
        {
            PetForm.EnableDpi();
            Application.EnableVisualStyles();
            if(args.Length>0 && args[0]=="--check-audio"){using(var s=new PetSound())return s.Ready?0:2;}
            if(args.Length>0 && args[0]=="--preview") {Proof();return 0;}
            if(args.Length>0 && (args[0]=="--test" || args[0]=="--test-headless")) {
                try{Simulate();}catch(Exception ex){Console.Error.WriteLine("Failed: "+ex.Message);return 1;}
                if(args[0]=="--test-headless")return 0;
                bool ok=PetForm.Smoke(); Console.WriteLine("Window test: "+ok);return ok?0:1;
            }
            bool first;
            using(Mutex mutex=new Mutex(true,@"Local\WangCai.FollowCat.v1",out first)) {
                if(!first) {MessageBox.Show("已有一只旺财在运行。请先右键托盘猫咪，选择「退出旺财」，再启动新版。","旺财");return 0;}
                using(PetForm app=new PetForm()) Application.Run(app);
            }
            return 0;
        }

        static void Proof()
        {
            using(Bitmap sheet=new Bitmap(1440,960))using(Graphics g=Graphics.FromImage(sheet)){
                g.Clear(Color.FromArgb(216,227,229));
                double[] yaw={0,.73,1.57,2.4,3.14,-1.1,-.35,.3,-1.6,2.4,-.85,-.82};
                for(int i=0;i<yaw.Length;i++) {
                    Pose p=new Pose{Time=2,Yaw=yaw[i]};
                    if(i==1||i==11)p.Move=1;
                    if(i==2 || i==5){p.Move=p.Run=1;p.Cycle=i==2?.22:.42;}
                    if(i==6){p.Sit=1;p.Tilt=1;}
                    if(i==7)p.Paw=1;
                    if(i==8)p.Bow=1;
                    if(i==9||i==10)p.Nap=1;
                    g.ResetTransform();g.TranslateTransform((i%4)*360-50,(i/4)*320-43);
                    g.ScaleTransform(2.4f,2.4f);PetArt.Draw(g,p,i==11);
                }
                sheet.Save("preview.png",ImageFormat.Png);
            }
            using(Bitmap sheet=new Bitmap(1080,300))using(Graphics g=Graphics.FromImage(sheet)) {
                g.Clear(Color.FromArgb(227,237,235));
                for(int i=0;i<3;i++) {
                    Pose p=new Pose{Yaw=i==0?.52:i==1?1.28:-1.4,Time=1.2,Right=i==0?1:0,Left=i==1?1:0,Lift=i==0?.75:0};
                    if(i==2){p.Run=p.Move=1;p.Cycle=.27;}
                    g.ResetTransform();g.TranslateTransform(360*i+166,165);g.ScaleTransform(2,2);g.TranslateTransform(-96,-96);
                    var frame=g.Save();g.TranslateTransform(40+(i==0?58:i==1?66:-68),40+(i==0?27:i==1?7:18));
                    PlayArt.DrawBall(g,new Yarn{Angle=i,TrailX=i==2?1:-1,TrailY=.74,Glow=i==1?.2:0});
                    g.Restore(frame);PetArt.Draw(g,p,false);
                }
                sheet.Save("play.png",ImageFormat.Png);
            }
            Gallery.Capture();
        }
        static void Simulate()
        {
            var monitors=new[]{new Rectangle(-1920,0,1920,1080),new Rectangle(0,0,2560,1440)};
            Controller c=new Controller();Pose p=null;c.Ball.Enabled=false;
            foreach(Point dest in new[]{new Point(1300,520),new Point(-1919,0),new Point(2559,1439),new Point(960,640)}) {
                for(int i=0;i<480;i++)p=c.Update(.016,dest,monitors,1.25f);
                double d=Math.Sqrt(Math.Pow(dest.X-c.X,2)+Math.Pow(dest.Y-c.Y,2));
                Console.WriteLine("Cursor {0}, cat {1:F0}/{2:F0}, distance {3:F1}",dest,c.X,c.Y,d);
                if(!c.IsResting || d<125 || d>220 || p.Sit<.5)throw new Exception("settling: sit="+p.Sit+" rest="+c.IsResting+" yaw="+p.Yaw);
            }
            for(int j=0;j<300;j++)p=c.Update(.064,new Point(960,640),monitors,1.25f);
            if(p.Nap<.9)throw new Exception("sleep");
            for(int j=0;j<15;j++)p=c.Update(.016,new Point(2000,500),monitors,1.25f);
            if(c.State!=Mood.Wake || p.Open<=0 || p.Open>=.9)throw new Exception("gradual wake");
            for(int j=0;j<195;j++)p=c.Update(.016,new Point(2000,500),monitors,1.25f);
            if(p.Nap>.1)throw new Exception("wake");
            double peak=0;for(int j=0;j<65;j++){p=c.Update(.016,new Point(2000,500),monitors,1.25f);peak=Math.Max(peak,p.Run);}
            if(peak<.7)throw new Exception("start running after turn: "+c.State+" / "+peak);
            TestPlay(monitors);
            Gallery.Exercise();
            using(Bitmap b=new Bitmap(192,192))using(Graphics g=Graphics.FromImage(b)){
                Stopwatch watch=Stopwatch.StartNew();
                for(int i=0;i<120;i++){
                    p.Yaw=i*.05236;p.Cycle=i*.074%1;g.Clear(Color.Transparent);PetArt.Draw(g,p,false);
                }
                Console.WriteLine("120 frames: {0} ms",watch.ElapsedMilliseconds);
            }
        }
        static void TestPlay(Rectangle[] screens){
            Point anchor=new Point(1000,610);
            foreach(int key in new int[]{1,2,3}) {
                var c=new Controller{Office=false};double left=0,right=0;
                for(int i=0;i<84;i++)c.Update(.016,anchor,screens,1);
                c.Ball.X=c.X-60;c.Ball.Y=c.Y+12;
                for(int i=0;i<29;i++){
                    Pose p=c.Update(.016,anchor,screens,1,i==0?key:0);
                    left=Math.Max(left,p.Left);right=Math.Max(right,p.Right);
                }
                Console.WriteLine("Buttons {0}: left {1:F2}, right {2:F2}, hits {3}",key,left,right,c.Hits);
                if((left>.9)!=((key&1)>0) || (right>.9)!=((key&2)>0) || c.Hits==0)throw new Exception("paw");
            }
            foreach(int mode in new int[]{0,1}) {
                var c=new Controller{DemoPlan=0,Office=mode==0};c.Ball.Enabled=mode>0;
                int steps=0,reverse=0;
                for(int i=0;i<1800;i++) {
                    int y=i<500?350+i:i<1100?1350-i:i<1200?1030:300;
                    Point cursor=new Point(800,y);float x0=c.X,y0=c.Y;
                    Pose p=c.Update(.016,cursor,screens,1);
                    double forward=(c.X-x0)*Math.Sin(p.Yaw)+(c.Y-y0)*Math.Cos(p.Yaw);
                    if(i>0 && forward<-.001)reverse++;
                    if(i>0 && forward>.001)steps++;
                    if(i==500 && c.Y>850)throw new Exception("first approach");
                    if(i==1099 && c.Y>425)throw new Exception("turnaround");
                }
                Console.WriteLine("Mode {0}: {1} forward, {2} backward, {3} auto hits, {4} pushes",mode,steps,reverse,c.Hits,c.Pushes);
                if(reverse>0 || steps<100 || (mode==1 && (c.Hits==0 || c.Pushes<2)))throw new Exception("follow or dribble");
                if(mode==1){
                    c.Recall();c.Update(.016,anchor,screens,1);float bx=c.Ball.X,by=c.Ball.Y;
                    for(int j=0;j<80;j++)c.Update(.016,new Point(-1200+j,500),screens,1);
                    if(c.Ball.X!=bx || c.Ball.Y!=by)throw new Exception("toy changed screens");
                    c.Update(.016,new Point((int)bx-45,(int)by),screens,1);
                    c.Update(.016,new Point((int)bx+35,(int)by),screens,1);
                    if(c.Ball.X<=bx || !c.Ball.Moving)throw new Exception("cursor flick");
                }
            }
            var rnd=new Random(700);
            int failures=0,checks=0;
            for(int n=0;n<500;n++){
                var c=new Controller();Point cursor=Point.Empty;
                for(int i=0;i<500;i++){
                    if(i%16==0 || i<280)cursor=new Point(rnd.Next(-1900,2500),rnd.Next(28,1040));
                    c.Update(.016,cursor,screens,1.5f,rnd.Next(9)<2?rnd.Next(1,4):0);
                }
                cursor=new Point(2460,rnd.Next(0,1440));
                for(int i=0;i<400;i++){
                    Pose pose=c.Update(.016,cursor,screens,1.5f,i%50==0?1:0);
                    if(n<16 && i%50==10){
                        int solid=0;foreach(int pixel in PetArt.CatPixels(pose,false))if((pixel>>24)==-1)solid++;
                        if(solid<2000)throw new Exception("empty cat frame");checks++;
                    }
                }
                if(float.IsNaN(c.X)||float.IsNaN(c.Y)||Math.Sqrt(Math.Pow(c.X-cursor.X,2)+Math.Pow(c.Y-cursor.Y,2))>270)failures++;
                c.FindCat();c.Update(.016,anchor,screens,1);
                if(Math.Abs(c.X-anchor.X)>128 || Math.Abs(c.Y-anchor.Y)>128)throw new Exception("find cat");
            }
            Console.WriteLine("500 random click trails: {0} out of range; {1} opaque cat frame checks",failures,checks);
            if(failures!=0)throw new Exception("lost cat");
        }
    }
}
