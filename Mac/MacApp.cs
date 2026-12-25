using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace WangCai;

// AppKit and the shared renderer run exclusively on the main thread.
internal static unsafe class MacApp
{
    const string ObjC = "/usr/lib/libobjc.A.dylib";
    const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [StructLayout(LayoutKind.Sequential)]
    struct Pair(double x, double y) { public double X = x, Y = y; }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect(double x, double y, double w, double h) { public double X = x, Y = y, W = w, H = h; }

    [DllImport(ObjC)] static extern nint objc_getClass(string name);
    [DllImport(ObjC)] static extern nint sel_registerName(string name);
    [DllImport(ObjC)] static extern nint objc_allocateClassPair(nint parent, string name, nuint extra);
    [DllImport(ObjC)] static extern void objc_registerClassPair(nint cls);
    [DllImport(ObjC)] static extern byte class_addMethod(nint cls, nint sel, nint imp, string types);

    // Fixed signatures for Apple Silicon, and no ObjC rect returns (Intel stret).
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint Get(nint obj, nint sel);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern void Send(nint obj, nint sel);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern void Set(nint obj, nint sel, nint value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern void Flag(nint obj, nint sel, byte value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern byte Policy(nint obj, nint sel, nint value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern Pair Location(nint obj, nint sel);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint Utf8(nint obj, nint sel, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint Status(nint obj, nint sel, double length);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint Add(nint obj, nint sel, nint title, nint action, nint key);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint Schedule(nint obj, nint sel, double period, nint target, nint action, nint info, byte repeats);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint InitPanel(nint obj, nint sel, Rect rect, nuint style, nuint backing, byte defer);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint InitView(nint obj, nint sel, Rect rect);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern nint InitImage(nint obj, nint sel, nint image, Pair size);
    [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern void Frame(nint obj, nint sel, Rect rect, byte display);

    [DllImport(CG)] static extern int CGGetActiveDisplayList(uint capacity, [Out] uint[] ids, out uint count);
    [DllImport(CG)] static extern uint CGMainDisplayID();
    [DllImport(CG)] static extern Rect CGDisplayBounds(uint display);
    [DllImport(CG)] static extern uint CGEventSourceCounterForEventType(int source, uint type);
    [DllImport(CG)] static extern int CGWindowLevelForKey(int key);
    [DllImport(CG)] static extern nint CGColorSpaceCreateDeviceRGB();
    [DllImport(CG)] static extern void CGColorSpaceRelease(nint space);
    [DllImport(CG)] static extern nint CGDataProviderCreateWithCFData(nint data);
    [DllImport(CG)] static extern void CGDataProviderRelease(nint provider);
    [DllImport(CG)] static extern nint CGImageCreate(nuint width, nuint height, nuint bitsPerComponent,
        nuint bitsPerPixel, nuint stride, nint space, uint bitmapInfo, nint provider,
        nint decode, byte interpolate, int intent);
    [DllImport(CG)] static extern void CGImageRelease(nint image);
    [DllImport(CF)] static extern nint CFDataCreate(nint allocator, int* bytes, nint length);
    [DllImport(CF)] static extern void CFRelease(nint obj);

    static nint Sel(string name) => sel_registerName(name);
    static nint Class(string name) => Required(objc_getClass(name));
    static nint Required(nint obj) => obj != 0 ? obj : throw new InvalidOperationException("Native object creation failed.");
    static nint New(string name) => Required(Get(Class(name), Sel("new")));
    static nint Alloc(string name) => Get(Class(name), Sel("alloc"));
    static nint Text(string value) => Utf8(Class("NSString"), Sel("stringWithUTF8String:"), value);
    static void Release(nint obj) => Send(obj, Sel("release"));

    static readonly Controller c = new();
    static readonly Stopwatch clock = new();
    static nint app, target, menu, statusItem, timer, colorSpace;
    static nint yarnItem, fetchItem, findItem, clickItem, homeItem, officeItem, soundItem, bonesItem, pauseItem, hideItem, small, medium, large, recallItem, quitItem;
    static Sprite cat, ball;
    static PetSound sound;
    static Pose pose;
    static bool click = true, bones, paused, hidden, wasDown, wasCtrl;
    static float scale = 1;
    static double lastTime, nextDisplayCheck, mainHeight;
    static Point previousCursor;
    static Rectangle[] screens = Array.Empty<Rectangle>();

    public static void Main()
    {
        if (!OperatingSystem.IsMacOS()) { Console.Error.WriteLine("WangCai.Mac requires macOS."); return; }
        using var mutex = new Mutex(true, "WangCai.Mac.MenuBar", out bool first);
        if (!first) return;
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        nint pool = New("NSAutoreleasePool");
        try
        {
            app = Required(Get(Class("NSApplication"), Sel("sharedApplication")));
            Policy(app, Sel("setActivationPolicy:"), 1); // accessory, no Dock icon
            nint cls = Required(objc_allocateClassPair(Class("NSObject"), "WangCaiMenuTarget", 0));
            if (class_addMethod(cls, Sel("tick:"), (nint)(delegate* unmanaged<nint,nint,nint,void>)&Tick, "v@:@") == 0 ||
                class_addMethod(cls, Sel("choose:"), (nint)(delegate* unmanaged<nint,nint,nint,void>)&Choose, "v@:@") == 0)
                throw new InvalidOperationException("Cannot register menu callbacks.");
            objc_registerClassPair(cls);
            target = Required(Get(cls, Sel("new")));
            sound = new PetSound { Enabled = true };
            BuildMenu();
            colorSpace = Required(CGColorSpaceCreateDeviceRGB());
            int level = CGWindowLevelForKey(9);
            cat = new Sprite(192, level + 1);
            ball = new Sprite(112, level);
            ReadButtons(out _);
            clock.Start();
            timer = Required(Schedule(Class("NSTimer"), Sel("scheduledTimerWithTimeInterval:target:selector:userInfo:repeats:"),
                1.0 / 60, target, Sel("tick:"), 0, 1));
            Send(app, Sel("run"));
        }
        finally
        {
            Send(timer, Sel("invalidate"));
            sound?.Dispose();
            cat?.Dispose(); ball?.Dispose();
            if (colorSpace != 0) CGColorSpaceRelease(colorSpace);
            if (statusItem != 0) Set(Get(Class("NSStatusBar"), Sel("systemStatusBar")), Sel("removeStatusItem:"), statusItem);
            Release(statusItem); Release(menu); Release(target);
            Send(pool, Sel("drain"));
            mutex.ReleaseMutex();
        }
    }

    static void BuildMenu()
    {
        nint bar = Get(Class("NSStatusBar"), Sel("systemStatusBar"));
        statusItem = Required(Get(Status(bar, Sel("statusItemWithLength:"), -1), Sel("retain")));
        Set(Get(statusItem, Sel("button")), Sel("setTitle:"), Text("旺财"));
        menu = New("NSMenu");
        nint Item(string title)
        {
            nint item = Add(menu, Sel("addItemWithTitle:action:keyEquivalent:"), Text(title), Sel("choose:"), Text(""));
            Set(item, Sel("setTarget:"), target);
            return item;
        }
        void Separator() => Set(menu, Sel("addItem:"), Get(Class("NSMenuItem"), Sel("separatorItem")));
        homeItem=Item("居家模式 · 贴身玩耍");officeItem=Item("办公模式 · 点击穿透");
        Add(menu,Sel("addItemWithTitle:action:keyEquivalent:"),Text("Control + 左键拖动旺财"),0,Text(""));
        Separator();
        yarnItem = Item("毛线球"); fetchItem = Item("去玩球"); recallItem = Item("召回毛线球");findItem=Item("找回旺财");
        clickItem = Item("点击出爪");
        soundItem = Item("声音"); bonesItem = Item("显示骨骼");
        Separator();
        small = Item("缩放 75%"); medium = Item("缩放 100%"); large = Item("缩放 150%");
        Separator();
        pauseItem = Item("暂停"); hideItem = Item("隐藏旺财"); quitItem = Item("退出旺财");
        UpdateChecks();
        Set(statusItem, Sel("setMenu:"), menu);
    }

    static void UpdateChecks()
    {
        static void Check(nint item, bool on) => Set(item, Sel("setState:"), on ? 1 : 0);
        Check(yarnItem, c.Ball.Enabled);
        Check(clickItem, click); Check(homeItem,!c.Office); Check(officeItem,c.Office);
        Check(soundItem, sound.Enabled); Check(bonesItem, bones);
        Check(small, scale == .75f); Check(medium, scale == 1); Check(large, scale == 1.5f);
        Check(pauseItem, paused); Check(hideItem, hidden);
    }

    [UnmanagedCallersOnly]
    static void Choose(nint self, nint cmd, nint item)
    {
        try
        {
            if (item == quitItem) { Set(app, Sel("stop:"), self); return; }
            if (item == yarnItem) c.Ball.Enabled = !c.Ball.Enabled;
            else if (item == fetchItem) {
                Pair loc=Location(Class("NSEvent"),Sel("mouseLocation"));
                foreach(var screen in screens)if(screen.Contains((int)loc.X,(int)(mainHeight-loc.Y)) && !screen.Contains((int)c.Ball.X,(int)c.Ball.Y))c.Recall();
                c.Ball.Enabled=true; c.Fetch();
            }
            else if (item == findItem) { hidden=paused=false; c.FindCat(); cat.Hide(); }
            else if (item == recallItem) { c.Ball.Enabled = true; c.Recall(); }
            else if (item == clickItem) click = !click;
            else if (item == homeItem || item==officeItem) {c.Office=item==officeItem;c.HoldInput(false,false);}
            else if (item == soundItem) sound.Enabled = !sound.Enabled;
            else if (item == bonesItem) bones = !bones;
            else if (item == pauseItem) paused = !paused;
            else if (item == hideItem) hidden = !hidden;
            else if (item == small) scale = .75f;
            else if (item == medium) scale = 1;
            else if (item == large) scale = 1.5f;
            if (c.Office || paused || hidden)
            {
                wasDown = false;
                c.HoldInput(false, false);
                cat.SetInteractive(false);
            }
            if ((paused || hidden) && pose != null) sound.Tick(pose, 0, c.Purring, true);
            UpdateChecks();
            ReadButtons(out _); // don't replay clicks made in the menu
            lastTime = clock.Elapsed.TotalSeconds;
            Draw();
        }
        catch (Exception e) { Console.Error.WriteLine(e); Environment.Exit(1); }
    }

    static int held;
    static uint leftCount, rightCount;
    static int ReadButtons(out bool leftDown)
    {
        // Read-only session counters catch a down/up pair between frames.
        // Only the live button mask can start or sustain a hold; a pulse cannot.
        int now = (int)Get(Class("NSEvent"), Sel("pressedMouseButtons")) & 3;
        leftDown = (now & 1) != 0;
        uint left = CGEventSourceCounterForEventType(1, 1), right = CGEventSourceCounterForEventType(1, 3);
        int pulses = (left != leftCount ? 1 : 0) | (right != rightCount ? 2 : 0);
        int pressed = (now & ~held) | pulses;
        held = now | pulses; leftCount = left; rightCount = right;
        return pressed;
    }

    static void RefreshScreens()
    {
        uint[] ids = new uint[32];
        if (CGGetActiveDisplayList((uint)ids.Length, ids, out uint count) != 0 || count == 0) return;
        var bounds = new Rectangle[count];
        for (int i = 0; i < count; i++)
        {
            Rect r = CGDisplayBounds(ids[i]);
            if (r.W <= 0 || r.H <= 0) return;
            bounds[i] = new Rectangle((int)r.X, (int)r.Y, (int)r.W, (int)r.H);
        }
        double height = CGDisplayBounds(CGMainDisplayID()).H;
        if (height > 0) { screens = bounds; mainHeight = height; }
    }

    [UnmanagedCallersOnly]
    static void Tick(nint self, nint cmd, nint sender)
    {
        if (paused || hidden) return;
        nint pool = New("NSAutoreleasePool");
        try
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now >= nextDisplayCheck) { RefreshScreens(); nextDisplayCheck = now + 1; }
            if (screens.Length == 0) return;
            Pair p = Location(Class("NSEvent"), Sel("mouseLocation"));
            Point mouse = new((int)Math.Floor(p.X), (int)Math.Floor(mainHeight - p.Y));
            int buttons = ReadButtons(out bool leftDown);
            int pressed = click ? buttons : 0;
            bool ctrl=(Get(Class("NSEvent"),Sel("modifierFlags")) & (1<<18))!=0;
            bool down=leftDown;
            bool hit=(!c.Office || ctrl) && cat.HitCat(p);
            cat.SetInteractive(hit || (down && c.Holding));
            if (!down && !wasDown && !ctrl && !wasCtrl && c.IsResting && pressed == 0 && mouse == previousCursor && now - lastTime < .058) return;
            wasDown = down;wasCtrl=ctrl;
            previousCursor = mouse;
            c.HoldInput(down, hit,ctrl);
            pose = c.Update(Math.Min(now - lastTime, .08), mouse, screens, scale, pressed);
            sound.Tick(pose, pressed, c.Purring, false);
            lastTime = now;
            Draw();
            cat.SetInteractive(((!c.Office || ctrl) && cat.HitCat(p)) || (down && c.Holding));
        }
        catch (Exception e) { Console.Error.WriteLine(e); Environment.Exit(1); }
        finally { Send(pool, Sel("drain")); }
    }

    static void Draw()
    {
        if (hidden || pose == null) { cat.Hide(); ball.Hide(); return; }
        cat.Show(PetArt.CatPixels(pose, bones), c.X, c.Y);
        if (c.Ball.Enabled && c.Ball.Visible) ball.Show(PlayArt.BallPixels(c.Ball), c.Ball.X, c.Ball.Y);
        else ball.Hide();
    }

    sealed class Sprite : IDisposable
    {
        readonly nint panel, view;
        readonly int side;
        Rect frame;
        bool visible, interactive;

        public Sprite(int points, int level)
        {
            side = points;
            Rect r = new(0, 0, side, side);
            panel = Required(InitPanel(Alloc("NSPanel"), Sel("initWithContentRect:styleMask:backing:defer:"),
                r, 1 << 7, 2, 0)); // borderless + nonactivating, buffered
            Flag(panel, Sel("setReleasedWhenClosed:"), 0);
            Flag(panel, Sel("setHidesOnDeactivate:"), 0);
            Flag(panel, Sel("setMovable:"), 0); // Controller owns all dragging.
            Flag(panel, Sel("setIgnoresMouseEvents:"), 1);
            Flag(panel, Sel("setOpaque:"), 0);
            Flag(panel, Sel("setHasShadow:"), 0);
            Set(panel, Sel("setBackgroundColor:"), Get(Class("NSColor"), Sel("clearColor")));
            Set(panel, Sel("setAnimationBehavior:"), 2);
            Set(panel, Sel("setLevel:"), level);
            // CanJoinAllSpaces | Stationary | IgnoresCycle | FullScreenAuxiliary
            Set(panel, Sel("setCollectionBehavior:"), 1 | 16 | 64 | 256);
            view = Required(InitView(Alloc("NSImageView"), Sel("initWithFrame:"), r));
            Set(view, Sel("setImageScaling:"), 1);
            Set(panel, Sel("setContentView:"), view);
            Release(view); // panel owns its content view
        }

        public bool HitCat(Pair p)
        {
            // AppKit uses a bottom-left origin, but the rendered bitmap is top-down.
            if (!visible) return false;
            double x = (p.X - frame.X) * side / frame.W;
            double y = (frame.Y + frame.H - p.Y) * side / frame.H;
            return x >= 0 && x < side && y >= 0 && y < side && PetArt.Hit(x, y);
        }

        public void SetInteractive(bool enabled)
        {
            if (interactive == enabled) return;
            Flag(panel, Sel("setIgnoresMouseEvents:"), enabled ? (byte)0 : (byte)1);
            interactive = enabled;
        }

        public void Show(int[] pixels, double x, double y)
        {
            int n = side * 2;
            if (pixels.Length != n * n) throw new ArgumentException("Unexpected sprite resolution.");
            double size = side * scale;
            Rect r = new(Math.Round(x - size / 2), Math.Round(mainHeight - y - size / 2), size, size);
            Frame(panel, Sel("setFrame:display:"), r, 0);
            frame = r;
            nint data = 0, provider = 0, cg = 0, image = 0;
            try
            {
                // CFDataCreate copies the reusable buffer; CGImage's first
                // scanline is the top row. NSImageView handles the view CTM.
                fixed (int* src = pixels) data = Required(CFDataCreate(0, src, pixels.Length * 4));
                provider = Required(CGDataProviderCreateWithCFData(data));
                // kCGBitmapByteOrder32Little | kCGImageAlphaPremultipliedFirst
                cg = Required(CGImageCreate((nuint)n, (nuint)n, 8, 32, (nuint)(4 * n), colorSpace, 0x2002, provider, 0, 1, 0));
                image = Required(InitImage(Alloc("NSImage"), Sel("initWithCGImage:size:"), cg, new Pair(size, size)));
                Set(view, Sel("setImage:"), image);
                if (!visible || Get(panel,Sel("isVisible"))==0) { Send(panel, Sel("orderFrontRegardless")); visible = true; }
            }
            finally
            {
                Release(image);
                if (cg != 0) CGImageRelease(cg);
                if (provider != 0) CGDataProviderRelease(provider);
                if (data != 0) CFRelease(data);
            }
        }

        public void Hide()
        {
            if (!visible) return;
            SetInteractive(false);
            Set(panel, Sel("orderOut:"), 0);
            visible = false;
        }

        public void Dispose() { Send(panel, Sel("close")); Release(panel); }
    }
}
