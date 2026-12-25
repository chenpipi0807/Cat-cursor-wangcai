using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WangCai
{
    internal sealed class PetForm : SpriteWindow
    {
        readonly Controller controller = new Controller();
        readonly PetSound sound = new PetSound();
        readonly BallWindow ballWindow;
        readonly Timer timer = new Timer();
        readonly Stopwatch clock = new Stopwatch();
        readonly bool testing;
        int testFrames, testPresents;
        bool testPassed;
        Rectangle[] monitors;
        float[] dpiScales;
        float zoom = 1f;
        bool paused, showBones, userHidden;
        double healthTimer;
        bool clickPaws = true, rawMouse, ctrl, pressedHere, quickPress;
        float drawnScale;
        int pendingPresses, previousButtons;
        Pose pose;
        NotifyIcon tray;
        Icon trayIcon;
        ContextMenuStrip menu;

        internal static void EnableDpi()
        {
            // Per-monitor v2 (Windows 10 1703+); older Windows 10 supports v1.
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }
            catch (EntryPointNotFoundException) { }
            SetProcessDpiAwareness(2);
        }

        internal PetForm() : this(false) { }

        PetForm(bool smoke) : base("旺财", 192)
        {
            testing = smoke;
            sound.Enabled = !testing;
            // Owned windows always float over the owner. Use independent layers so
            // the opaque cat can hide the yarn. The yarn never receives clicks.
            ballWindow = new BallWindow(controller.Ball);
            timer.Interval = 16;
            timer.Tick += TickFrame;
        }

        protected override void DrawSprite(Graphics g)
        {
            PetArt.Draw(g, pose, showBones);
        }

        bool CanLift { get { return (!controller.Office || ctrl || pressedHere) && !paused && !userHidden && Visible; } }

        protected override bool HitClient(Point pixel)
        {
            // Test the last presented image, not the next monitor's DPI/zoom.
            return drawnScale > 0 && PetArt.Hit((pixel.X + .5) / drawnScale, (pixel.Y + .5) / drawnScale);
        }

        void RefreshHitMode(Point pixel)
        {
            // Layered windows already pass zero-alpha pixels through natively. Stay
            // ready for fast clicks, but pass painted shadows/effects through even
            // to other processes, where HTTRANSPARENT alone may not be enough.
            SetInteractive(CanLift && drawnScale > 0 && (pressedHere || !Painted(pixel) || HitClient(pixel)));
        }

        void EndPress()
        {
            if (!pressedHere) return;
            pressedHere = quickPress = false;
            if (Capture) Capture = false;
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case 0x201: // WM_LBUTTONDOWN
                case 0x203: // WM_LBUTTONDBLCLK
                    // Only a down delivered to this window can start a hold. Never
                    // claim a drag that began on a desktop icon or another app.
                    if (!testing && CanLift && HitClient(MousePoint(m)))
                    {
                        quickPress = (m.WParam.ToInt64() & 8)!=0 || GetAsyncKeyState(0x11)<0;
                        if(controller.Office && !quickPress)return;
                        pressedHere = true;
                        Capture = true;
                        if (clickPaws && !rawMouse) pendingPresses |= 1;
                        if (timer.Interval != 16) timer.Interval = 16;
                    }
                    return; // Skip WinForms' click-to-focus processing.
                case 0x202: // WM_LBUTTONUP
                    EndPress();
                    return;
                case 0x1F:  // WM_CANCELMODE
                case 0x215: // WM_CAPTURECHANGED
                    EndPress();
                    break;
                case 0xFF: // WM_INPUT: leave normal handling and cleanup to DefWindowProc.
                    if (rawMouse) ReadMouse(m.LParam);
                    break;
                case 0x7E:   // WM_DISPLAYCHANGE
                case 0x2E0:  // WM_DPICHANGED
                case 0x1A:   // WM_SETTINGCHANGE
                    monitors = null;
                    break;
            }
            base.WndProc(ref m);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CreateTray();
            SyncPlayback();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (timer.Enabled && clickPaws) SetMouseInput(true);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            EndPress();
            SetMouseInput(false);
            base.OnHandleDestroyed(e);
        }

        void SetMouseInput(bool enable)
        {
            pendingPresses = 0;
            if (enable != rawMouse)
            {
                const uint RIDEV_INPUTSINK = 0x100, RIDEV_REMOVE = 1;
                RawDevice device = new RawDevice {
                    Page = 1, Usage = 2, Flags = enable ? RIDEV_INPUTSINK : RIDEV_REMOVE,
                    Target = enable ? Handle : IntPtr.Zero
                };
                bool ok = RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(typeof(RawDevice)));
                rawMouse = enable && ok;
            }
            if (enable && !rawMouse) previousButtons = MouseButtonsDown();
        }

        void ReadMouse(IntPtr handle)
        {
            const uint RID_INPUT = 0x10000003;
            RawMousePacket packet;
            uint bytes = PacketSize;
            if (GetRawInputData(handle, RID_INPUT, out packet, ref bytes, HeaderSize) != PacketSize
                || packet.Header.Type != 0) return;
            // Down flags survive a full press/release between two (even idle) frames.
            if ((packet.Buttons & 1) != 0) pendingPresses |= 1;
            if ((packet.Buttons & 4) != 0) pendingPresses |= 2;
            if (pendingPresses != 0 && timer.Interval != 16) timer.Interval = 16;
        }

        static int MouseButtonsDown()
        {
            return (GetAsyncKeyState(1) < 0 ? 1 : 0) | (GetAsyncKeyState(2) < 0 ? 2 : 0);
        }

        int TakePresses()
        {
            if (!clickPaws || paused) return 0;
            if (!rawMouse)
            {
                int buttons = MouseButtonsDown();
                pendingPresses |= buttons & ~previousButtons;
                previousButtons = buttons;
            }
            int result = pendingPresses;
            pendingPresses = 0;
            return result;
        }

        void RefreshMonitors()
        {
            Screen[] screens = Screen.AllScreens;
            monitors = new Rectangle[screens.Length];
            dpiScales = new float[screens.Length];
            for (int i = 0; i < screens.Length; ++i)
            {
                monitors[i] = screens[i].Bounds;
                IntPtr monitor = MonitorFromPoint(monitors[i].Location, 2);
                uint x, y;
                dpiScales[i] = GetDpiForMonitor(monitor, 0, out x, out y) == 0 && x > 0 ? x / 96f : 1f;
            }
        }

        float ScaleAt(Point p)
        {
            for (int i = 0; i < monitors.Length; ++i)
                if (monitors[i].Contains(p)) return Math.Min(2.5f, zoom * dpiScales[i]);
            return zoom;
        }

        Point CenterPixel()
        {
            return new Point((int)Math.Round(controller.X), (int)Math.Round(controller.Y));
        }

        bool RenderFrame(double dt)
        {
            if (monitors == null) RefreshMonitors();
            Point cursor = System.Windows.Forms.Cursor.Position;
            float scale = ScaleAt(pose == null ? cursor : CenterPixel());
            ctrl=!testing && !paused && !userHidden && GetAsyncKeyState(0x11)<0;
            bool down = !testing && CanLift && GetAsyncKeyState(1) < 0;
            if (!down) EndPress(); // Recover if mouse-up went to another window.
            controller.HoldInput(down && pressedHere, pressedHere, ctrl || quickPress);
            int pressed = TakePresses();
            if (!paused || pose == null) pose = controller.Update(dt, cursor, monitors, scale, pressed);
            sound.Tick(pose, pressed, controller.Purring, paused || !Visible);
            bool presented = Present(CenterPixel(), scale);
            healthTimer+=dt;
            if(!userHidden && (!presented || healthTimer>=.6)) {
                healthTimer=0;
                EnsureVisible(!presented);
                if(!presented) presented=Present(CenterPixel(),scale);
            }
            drawnScale = presented ? scale : 0;
            RefreshHitMode(PointToClient(cursor));
            Yarn ball = controller.Ball;
            if (ball.Enabled && ball.Visible)
            {
                Point center = new Point((int)Math.Round(ball.X), (int)Math.Round(ball.Y));
                bool drawn = ballWindow.Present(center, ScaleAt(center));
                if (drawn && !ballWindow.Visible) ballWindow.Show();
                if (drawn && (healthTimer==0 || !ballWindow.Under(this))) ballWindow.Behind(this);
                presented &= drawn;
            }
            else if (ballWindow.Visible) ballWindow.Hide();
            return presented;
        }

        void TickFrame(object sender, EventArgs e)
        {
            double dt = Math.Min(0.1, clock.Elapsed.TotalSeconds);
            clock.Restart();
            bool presented = RenderFrame(dt);
            if (testing)
            {
                if (presented) ++testPresents;
                if (++testFrames == 1) menu.Items["recall"].PerformClick();
                if(testFrames==3 || testFrames==15 || testFrames==27) pendingPresses=(testFrames-3)/12+1;
                if(testFrames==8){TopMost=false;healthTimer=1;}
                if(testFrames==12)menu.Items["find"].PerformClick();
                if(testFrames==22)menu.Items["fetch"].PerformClick();
                if (testFrames == 42)
                {
                    testPassed = testPresents == testFrames && tray.Visible && !CanLift && CheckWindow()
                        && ballWindow.Under(this) && ballWindow.CheckWindow();
                    ToolStripMenuItem audio = (ToolStripMenuItem)menu.Items["sound"];
                    testPassed &= audio.Checked && !sound.Enabled;
                    audio.PerformClick();
                    testPassed &= !audio.Checked && !sound.Enabled;
                    audio.PerformClick();
                    testPassed &= audio.Checked && !sound.Enabled;
                    menu.Items["paws"].PerformClick();
                    testPassed &= !clickPaws && !rawMouse && CheckLiftModes();
                    menu.Items["paws"].PerformClick();
                    menu.Items["bones"].PerformClick();
                    menu.Items["pause"].PerformClick();
                    testPassed &= paused && showBones && !timer.Enabled && !CanLift && CheckWindow() && ballWindow.CheckWindow();
                    menu.Items["visibility"].PerformClick();
                    testPassed &= !Visible && !ballWindow.Visible && !CanLift;
                    menu.Items["visibility"].PerformClick();
                    menu.Items["pause"].PerformClick();
                    testPassed &= Visible && timer.Enabled && !CanLift && CheckWindow() && ballWindow.CheckWindow() && ballWindow.Under(this);
                    menu.Items["ball"].PerformClick();
                    testPassed &= !ballWindow.Visible && !controller.Ball.Enabled;
                    menu.Items["exit"].PerformClick();
                }
                return;
            }
            int interval = controller.IsResting && !pressedHere && !ctrl ? 40 : 16;
            if (timer.Interval != interval) timer.Interval = interval;
        }

        // Probe the actual rendered pixels without moving the pointer or sending input.
        bool CheckLiftModes()
        {
            var home=(ToolStripMenuItem)menu.Items["home"];
            var office=(ToolStripMenuItem)menu.Items["office"];
            if (!office.Checked || home.Checked || CanLift || !CheckWindow() || Painted(Point.Empty) || HitClient(Point.Empty)) return false;
            home.PerformClick();
            if(!home.Checked || office.Checked || !CanLift)return false;
            RenderFrame(0);
            Point body = Point.Empty, fringe = Point.Empty;
            int side = (int)Math.Ceiling(192 * drawnScale);
            for (int y = 0; y < side && (body.IsEmpty || fringe.IsEmpty); y += 2)
            for (int x = 0; x < side; x += 2)
            {
                Point pixel = new Point(x, y);
                if (!Painted(pixel)) continue;
                if (HitClient(pixel)) body = pixel; else fringe = pixel;
            }
            if (body.IsEmpty) return false;
            if (!fringe.IsEmpty)
            {
                RefreshHitMode(fringe);
                if (!CheckWindow()) return false;
            }
            RefreshHitMode(body);
            if (!CheckWindow(true)) return false;
            office.PerformClick();
            if (CanLift || home.Checked || !office.Checked || !CheckWindow()) return false;
            ctrl=true;RefreshHitMode(body);
            if(!CanLift || !CheckWindow(true))return false;
            ctrl=false;
            RefreshHitMode(body);
            return !CanLift && controller.Office && CheckWindow() && ballWindow.CheckWindow() && ballWindow.Under(this);
        }

        internal static bool Smoke()
        {
            using (PetForm form = new PetForm(true))
            {
                Application.Run(form);
                return form.testPassed;
            }
        }

        void SyncPlayback()
        {
            timer.Stop();
            SetMouseInput(Visible && !paused && clickPaws);
            if (!CanLift)
            {
                EndPress();
                controller.HoldInput(false, false);
            }
            RefreshHitMode(PointToClient(System.Windows.Forms.Cursor.Position));
            if (!Visible || !controller.Ball.Enabled) ballWindow.Hide();
            if (!Visible)
            {
                sound.Tick(pose ?? new Pose(), 0, controller.Purring, true);
                return;
            }
            if (paused) RenderFrame(0);
            else
            {
                clock.Restart();
                timer.Interval = 16;
                timer.Start();
            }
        }

        void CreateTray()
        {
            menu = new ContextMenuStrip();
            var home=new ToolStripMenuItem("居家模式 · 贴身玩耍"){Name="home",Checked=!controller.Office};
            var office=new ToolStripMenuItem("办公模式 · 点击穿透"){Name="office",Checked=controller.Office};
            EventHandler selectMode=delegate(object sender,EventArgs args){
                EndPress();ctrl=false;controller.HoldInput(false,false);
                controller.Office=office.Checked=sender==office;home.Checked=!controller.Office;
                SyncPlayback();
            };
            home.Click+=selectMode;office.Click+=selectMode;
            menu.Items.Add(home);menu.Items.Add(office);
            menu.Items.Add(new ToolStripMenuItem("Ctrl + 左键拖动旺财"){Enabled=false});
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem size = new ToolStripMenuItem("缩放");
            foreach (float factor in new float[] { 0.75f, 1f, 1.5f })
            {
                float option = factor;
                ToolStripMenuItem item = new ToolStripMenuItem((int)(option * 100) + "%");
                item.Checked = option == zoom;
                item.Click += delegate
                {
                    zoom = option;
                    foreach (ToolStripMenuItem other in size.DropDownItems) other.Checked = other == item;
                    SyncPlayback();
                };
                size.DropDownItems.Add(item);
            }
            menu.Items.Add(size);
            ToolStripMenuItem paws = new ToolStripMenuItem("点击出爪") { Name = "paws", Checked = clickPaws };
            paws.Click += delegate { paws.Checked = clickPaws = !clickPaws; SyncPlayback(); };
            menu.Items.Add(paws);
            ToolStripMenuItem audio = new ToolStripMenuItem("声音") { Name = "sound", Checked = true };
            audio.Click += delegate
            {
                audio.Checked = !audio.Checked;
                sound.Enabled = !testing && audio.Checked;
            };
            menu.Items.Add(audio);
            ToolStripMenuItem ball = new ToolStripMenuItem("毛线球") { Name = "ball", Checked = controller.Ball.Enabled };
            ToolStripMenuItem fetch = new ToolStripMenuItem("去玩球") { Name = "fetch", Enabled = ball.Checked };
            ToolStripMenuItem recall = new ToolStripMenuItem("召回毛线球") { Name = "recall", Enabled = ball.Checked };
            ball.Click += delegate
            {
                ball.Checked = controller.Ball.Enabled = !controller.Ball.Enabled;
                fetch.Enabled = recall.Enabled = ball.Checked;
                if (ball.Checked) controller.Recall();
                SyncPlayback();
            };
            fetch.Click += delegate {
                Point cursor=System.Windows.Forms.Cursor.Position;
                if(Screen.FromPoint(cursor).Bounds!=Screen.FromPoint(new Point((int)controller.Ball.X,(int)controller.Ball.Y)).Bounds)controller.Recall();
                controller.Fetch();SyncPlayback();
            };
            recall.Click += delegate { controller.Recall(); SyncPlayback(); };
            menu.Items.Add(ball);
            menu.Items.Add(fetch);
            menu.Items.Add(recall);
            ToolStripMenuItem bones = new ToolStripMenuItem("显示骨骼") { Name = "bones" };
            bones.Click += delegate { bones.Checked = showBones = !showBones; SyncPlayback(); };
            menu.Items.Add(bones);
            ToolStripMenuItem pause = new ToolStripMenuItem("暂停") { Name = "pause" };
            pause.Click += delegate
            {
                paused = !paused;
                pause.Text = paused ? "恢复" : "暂停";
                SyncPlayback();
            };
            menu.Items.Add(pause);
            ToolStripMenuItem visibility = new ToolStripMenuItem("隐藏") { Name = "visibility" };
            visibility.Click += delegate
            {
                userHidden=!userHidden;
                if (userHidden) Hide(); else Show();
                visibility.Text = Visible ? "隐藏" : "显示";
                SyncPlayback();
            };
            menu.Items.Add(visibility);
            menu.Items.Add("找回旺财",null,delegate {
                controller.FindCat();userHidden=paused=false;
                visibility.Text="隐藏";pause.Text="暂停";
                if(!Visible) Show();
                EnsureVisible(true);SyncPlayback();
            }).Name="find";
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出旺财", null, delegate { Close(); }).Name = "exit";
            trayIcon = MakeIcon();
            tray = new NotifyIcon { Icon = trayIcon, Text = "旺财 · 右键打开菜单", ContextMenuStrip = menu };
            tray.Visible = true;
        }

        static Icon MakeIcon()
        {
            using (Bitmap bitmap = new Bitmap(64, 64, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(64f / 144, 64f / 144);
                    g.TranslateTransform(-24, -24);
                    PetArt.Draw(g, new Pose(), false);
                }
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon borrowed = Icon.FromHandle(handle)) return (Icon)borrowed.Clone();
                }
                finally { DestroyIcon(handle); }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                EndPress();
                SetMouseInput(false);
                timer.Dispose();
                sound.Dispose();
                if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
                if (trayIcon != null) { trayIcon.Dispose(); trayIcon = null; }
                if (menu != null) { menu.Dispose(); menu = null; }
                ballWindow.Dispose();
            }
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RawDevice { public ushort Page, Usage; public uint Flags; public IntPtr Target; }

        [StructLayout(LayoutKind.Sequential)]
        struct RawHeader { public uint Type, Size; public IntPtr Device, Param; }

        [StructLayout(LayoutKind.Sequential)]
        struct RawMousePacket
        {
            public RawHeader Header;
            public ushort Flags, Padding; // RAWMOUSE's button union is DWORD-aligned.
            public uint Buttons, RawButtons;
            public int LastX, LastY;
            public uint Extra;
        }

        static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(RawHeader));
        static readonly uint PacketSize = (uint)Marshal.SizeOf(typeof(RawMousePacket));
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref RawDevice device, uint count, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input, uint command,
            out RawMousePacket packet, ref uint size, uint headerSize);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int mode);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    }

    internal sealed class BallWindow : SpriteWindow
    {
        readonly Yarn ball;

        internal BallWindow(Yarn yarn) : base("旺财 · 毛线球", 112) { ball = yarn; }

        protected override void DrawSprite(Graphics g) { PlayArt.DrawBall(g, ball); }
    }

    internal abstract class SpriteWindow : Form
    {
        const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20;
        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TOPMOST = 8, WS_EX_APPWINDOW = 0x40000;
        const int PetStyles = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        readonly int canvasSize;
        bool interactive;
        Surface surface;

        protected SpriteWindow(string title, int side)
        {
            Text = title;
            canvasSize = side;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(side, side);
            ShowInTaskbar = false;
            TopMost = true;
            SetStyle(ControlStyles.Opaque, true);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle = (cp.ExStyle | PetStyles) & ~WS_EX_APPWINDOW;
                if (!interactive) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected void SetInteractive(bool enabled)
        {
            if (interactive == enabled) return;
            int style = GetWindowLong(Handle, -20);
            int next = enabled ? style & ~WS_EX_TRANSPARENT : style | WS_EX_TRANSPARENT;
            if (SetWindowLong(Handle, -20, next) != 0) interactive = enabled;
        }

        protected bool Painted(Point pixel) { return surface != null && surface.Painted(pixel); }
        protected virtual bool HitClient(Point pixel) { return false; }
        protected static Point MousePoint(Message m) { return new Point(unchecked((int)m.LParam.ToInt64())); }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case 0x84: // WM_NCHITTEST: HTCLIENT only for the actual body.
                    m.Result = new IntPtr(interactive && HitClient(PointToClient(MousePoint(m))) ? 1 : -1);
                    return;
                case 0x21: m.Result = new IntPtr(3); return;  // WM_MOUSEACTIVATE: MA_NOACTIVATE
            }
            base.WndProc(ref m);
        }

        protected abstract void DrawSprite(Graphics g);

        internal bool Present(Point center, float scale)
        {
            int side = (int)Math.Ceiling(canvasSize * scale);
            if (surface == null || surface.Side != side)
            {
                if (surface != null) surface.Dispose();
                surface = new Surface(side);
            }
            center.Offset(-side / 2, -side / 2);
            return surface.Present(this, center, scale);
        }

        internal bool CheckWindow(bool expectsInput = false)
        {
            if (!IsHandleCreated || !IsWindowVisible(Handle)) return false;
            int style = GetWindowLong(Handle, -20); // GWL_EXSTYLE is a DWORD even on x64.
            const int required = PetStyles | WS_EX_TOPMOST;
            return (style & required) == required && (style & WS_EX_APPWINDOW) == 0
                && ((style & WS_EX_TRANSPARENT) == 0) == expectsInput
                && surface != null && surface.HasAlphaContent();
        }

        internal bool Under(SpriteWindow foreground){return GetWindow(Handle,3)==foreground.Handle;}
        internal void Behind(SpriteWindow foreground){SetWindowPos(Handle,foreground.Handle,0,0,0,0,0x0213);}

        // Recover our own layered surface only; never take focus from the user's application.
        internal void EnsureVisible(bool redraw)
        {
            if(redraw && surface!=null){surface.Dispose();surface=null;}
            if(WindowState==FormWindowState.Minimized || !IsWindowVisible(Handle))ShowWindow(Handle,4);
            if(!TopMost)TopMost=true;
            if(redraw || (GetWindowLong(Handle,-20)&WS_EX_TOPMOST)==0)
                SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0013);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && surface != null) { surface.Dispose(); surface = null; }
            base.Dispose(disposing);
        }

        // One top-down DIB per size. GDI+ writes directly into the premultiplied
        // BGRA bytes that UpdateLayeredWindow consumes; no per-tick HBITMAP copies.
        sealed class Surface : IDisposable
        {
            internal readonly int Side;
            IntPtr dc, dib, previous, bits;
            Bitmap bitmap;

            internal Surface(int side)
            {
                Side = side;
                try
                {
                    dc = CreateCompatibleDC(IntPtr.Zero);
                    if (dc == IntPtr.Zero) throw new Win32Exception();
                    BitmapHeader header = new BitmapHeader
                    {
                        Size = (uint)Marshal.SizeOf(typeof(BitmapHeader)), Width = side, Height = -side,
                        Planes = 1, BitCount = 32
                    };
                    dib = CreateDIBSection(dc, ref header, 0, out bits, IntPtr.Zero, 0);
                    if (dib == IntPtr.Zero) throw new Win32Exception();
                    previous = SelectObject(dc, dib);
                    if (previous == IntPtr.Zero) throw new Win32Exception();
                    bitmap = new Bitmap(side, side, side * 4, PixelFormat.Format32bppPArgb, bits);
                }
                catch { Dispose(); throw; }
            }

            internal bool Present(SpriteWindow window, Point destination, float scale)
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(scale, scale);
                    window.DrawSprite(g);
                }
                Size size = new Size(Side, Side);
                Point source = Point.Empty;
                Blend blend = new Blend { Opacity = 255, AlphaFormat = 1 }; // AC_SRC_ALPHA
                return UpdateLayeredWindow(window.Handle, IntPtr.Zero, ref destination, ref size, dc,
                    ref source, 0, ref blend, 2); // ULW_ALPHA
            }

            internal bool Painted(Point pixel)
            {
                return pixel.X >= 0 && pixel.X < Side && pixel.Y >= 0 && pixel.Y < Side
                    && Marshal.ReadByte(bits, 4 * (pixel.Y * Side + pixel.X) + 3) != 0;
            }

            internal bool HasAlphaContent()
            {
                int[] pixels = new int[Side * Side];
                Marshal.Copy(bits, pixels, 0, pixels.Length);
                bool transparent = false, visible = false;
                foreach (int pixel in pixels)
                {
                    if ((pixel >> 24) == 0) transparent = true; else visible = true;
                    if (transparent && visible) return true;
                }
                return false;
            }

            public void Dispose()
            {
                if (bitmap != null) { bitmap.Dispose(); bitmap = null; }
                if (previous != IntPtr.Zero) { SelectObject(dc, previous); previous = IntPtr.Zero; }
                if (dib != IntPtr.Zero) { DeleteObject(dib); dib = IntPtr.Zero; }
                if (dc != IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BitmapHeader
        {
            public uint Size;
            public int Width, Height;
            public ushort Planes, BitCount;
            public uint Compression, ImageSize;
            public int XPelsPerMeter, YPelsPerMeter;
            public uint ColorsUsed, ColorsImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Blend { public byte Operation, Flags, Opacity, AlphaFormat; }

        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int cmd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,int flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr window, IntPtr target, ref Point destination, ref Size size,
            IntPtr source, ref Point origin, uint key, ref Blend blend, uint flags);
        [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateCompatibleDC(IntPtr target);
        [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateDIBSection(IntPtr dc,
            ref BitmapHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    }
}
