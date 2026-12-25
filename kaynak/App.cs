using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Rihtim;

public sealed class App : Application
{
    private const int Hot = 71, Moved = 0x8001;
    private static Mutex? single;

    private readonly Settings settings = Settings.Load();
    private readonly Index index = new();
    private readonly DispatcherTimer watch = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(35) };
    private sealed class Post
    {
        public required Dock Dock;
        public required HwndSource Owner;
        public required Px Centre;
        public DateTime Left = DateTime.MaxValue, Edge = DateTime.MaxValue, Drawn = DateTime.MinValue;
        public bool Open = true, Covered;
    }

    private readonly List<Post> posts = [];
    private Post? active;
    private Panels panels = null!;
    private Search search = null!;
    private Forms.NotifyIcon tray = null!;
    private HwndSource keys = null!;
    private DateTime looked = DateTime.MinValue, away = DateTime.MaxValue;
    private bool resting;

    [STAThread]
    public static void Main()
    {
        single = new Mutex(true, "Rihtim.Tek", out var first);
        if (!first) return;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.CurrentCulture = new("tr-TR");
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        app.Run();
        GC.KeepAlive(single);
    }

    private static void Log(Exception e) => File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "hata.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e}\n");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        System.Windows.Media.RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        panels = new Panels { Settings = settings, Index = index };
        search = new Search { Index = index };
        if (settings.HideTaskbar) Taskbar.Hide();
        panels.PinAsked += path => { panels.CloseAll(); posts[0].Dock.Pin([path], settings.Items.FindLastIndex(i => i.Kind == Kind.Folder) + 1); };
        panels.Leaving += () => { panels.CloseAll(); if (active != null) active.Left = DateTime.MinValue; };
        index.Refresh();

        keys = new HwndSource(new HwndSourceParameters("Rihtim tus") { Width = 0, Height = 0, WindowStyle = 0 });
        keys.AddHook(Heard);
        Raise();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += Screens;
        var free = Native.RegisterHotKey(keys.Handle, Hot, 0x4002, 0x20);

        tray = new Forms.NotifyIcon { Text = free ? "Rıhtım (arama: Ctrl+Boşluk)" : "Rıhtım", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Visible = true, ContextMenuStrip = new Forms.ContextMenuStrip() };
        tray.ContextMenuStrip.Items.Add("Ara", null, (_, _) => search.Toggle());
        tray.ContextMenuStrip.Items.Add("Kapat", null, (_, _) => Shutdown());
        tray.MouseClick += (_, a) => { if (a.Button == Forms.MouseButtons.Left) Call(Under(Native.Cursor())); };

        watch.Tick += (_, _) => Watch();
        watch.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Native.UnregisterHotKey(keys.Handle, Hot);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= Screens;
        foreach (var post in posts) Taskbar.Release(post.Owner.Handle);
        tray.Dispose();
        if (settings.HideTaskbar) Taskbar.Show(settings.TaskbarSlid);
        base.OnExit(e);
    }

    private IntPtr Heard(IntPtr window, int message, IntPtr w, IntPtr l, ref bool done)
    {
        if (message != 0x0312 || w != Hot) return IntPtr.Zero;
        panels.CloseAll();
        search.Toggle();
        done = true;
        return IntPtr.Zero;
    }

    private void Launch(Entry e)
    {
        if (e.Opens && e.Kind != Kind.Folder) return;
        panels.CloseAll();
        if (e.Kind == Kind.Search) search.Toggle();
        else Files.Open(e.Path);
    }

    private void Screens(object? sender, EventArgs e) => Dispatcher.BeginInvoke(async () =>
    {
        await Task.Delay(1200);
        Raise();
    });

    private void Raise()
    {
        var centres = Forms.Screen.AllScreens.OrderByDescending(x => x.Primary).Select(x => new Px(x.Bounds.Left + x.Bounds.Width / 2, x.Bounds.Top + x.Bounds.Height / 2)).ToList();
        panels.CloseAll();
        active = null;
        foreach (var old in posts.Where(p => !centres.Contains(p.Centre)).ToList())
        {
            Taskbar.Release(old.Owner.Handle);
            old.Owner.Dispose();
            old.Dock.Retire();
            posts.Remove(old);
        }
        foreach (var centre in centres.Where(c => posts.All(p => p.Centre != c))) posts.Add(Stand(centre));
        Settle();
    }

    private Post Stand(Px centre)
    {
        var dock = new Dock { Settings = settings, Home = centre };
        var owner = new HwndSource(new HwndSourceParameters("Rihtim yer") { Width = 0, Height = 0, WindowStyle = 0 });
        owner.AddHook((IntPtr _, int message, IntPtr w, IntPtr _, ref bool _) =>
        {
            if (message == Moved && w == 1) Dispatcher.BeginInvoke(Hold);
            return IntPtr.Zero;
        });
        var post = new Post { Dock = dock, Owner = owner, Centre = centre };
        dock.Pointed += (entry, x) =>
        {
            active = post;
            if (entry.Opens) panels.OpenRoot(entry, x, dock.Display, dock.TopEdge);
            else panels.CloseAll();
        };
        dock.Clicked += Launch;
        dock.BarAsked += Bar;
        dock.Changed += Settle;
        return post;
    }

    private void Settle()
    {
        foreach (var post in posts) post.Dock.Refit();
        Hold();
    }

    private void Hold()
    {
        foreach (var post in posts)
        {
            var d = Native.DisplayAt(post.Centre);
            if (settings.Fixed) Taskbar.Reserve(post.Owner.Handle, Moved, d.Full, post.Dock.Footprint(d));
            else Taskbar.Release(post.Owner.Handle);
        }
    }

    private Post Under(Px p)
    {
        var d = Native.DisplayAt(p);
        return posts.FirstOrDefault(x => d.Full.Has(x.Centre)) ?? posts[0];
    }

    private void Bar()
    {
        settings.HideTaskbar = !settings.HideTaskbar;
        if (settings.HideTaskbar)
        {
            settings.TaskbarSlid = Taskbar.Slides;
            Taskbar.Hide();
        }
        else Taskbar.Show(settings.TaskbarSlid);
        settings.Save();
    }

    private static void Call(Post post)
    {
        post.Left = DateTime.MaxValue;
        post.Dock.ShowOn(Native.DisplayAt(post.Centre));
    }

    private void Watch()
    {
        var now = DateTime.Now;
        var p = Native.Cursor();
        var look = now - looked > TimeSpan.FromMilliseconds(250);
        if (look)
        {
            looked = now;
            if (settings.HideTaskbar) Taskbar.Again();
        }
        var inside = panels.Holds(p) || panels.Dragging;
        foreach (var post in posts) Tend(post, p, now, look, inside && post == active);

        var gone = active == null || (active.Left != DateTime.MaxValue && now - active.Left > TimeSpan.FromMilliseconds(420));
        if (gone && panels.IsVisible) panels.CloseAll();

        if (search.IsVisible || panels.IsVisible || posts.Any(x => x.Left == DateTime.MaxValue))
        {
            away = now;
            resting = false;
        }
        else if (!resting && now - away > TimeSpan.FromSeconds(8))
        {
            resting = true;
            GC.Collect(2, GCCollectionMode.Optimized, false);
        }
    }

    private void Tend(Post post, Px p, DateTime now, bool look, bool inside)
    {
        var dock = post.Dock;
        if (dock.Shown && dock.Holds(p)) dock.Wake();
        if (dock.Holds(p) || dock.Busy || inside) post.Left = DateTime.MaxValue;
        else if (post.Left == DateTime.MaxValue) post.Left = now;

        if (look)
        {
            var d = Native.DisplayAt(post.Centre);
            var was = post.Covered;
            post.Covered = Native.Covered(dock.Resting(d));
            post.Open = settings.Fixed ? !Native.FullScreenOn(d) : !post.Covered;
            if (dock.Shown && d != dock.Display) dock.ShowOn(d);
            else if (dock.Shown && (post.Covered != was || (post.Covered && now - post.Drawn > TimeSpan.FromSeconds(1.5) && !panels.IsVisible)))
            {
                post.Drawn = now;
                dock.Refresh();
            }
            if (!dock.Shown && post.Open && !dock.IsVisible) dock.ShowOn(d);
        }
        if (!dock.Shown) Summon(post, p, now);
        else if (!post.Open && post.Left != DateTime.MaxValue && now - post.Left > TimeSpan.FromMilliseconds(420)) dock.Slip();
    }

    private static void Summon(Post post, Px p, DateTime now)
    {
        var d = Native.DisplayAt(post.Centre);
        if (!d.Full.Has(p) || p.Y < d.Full.Bottom - 2 || Math.Abs(p.X - post.Centre.X) >= d.Full.Width * 0.38) post.Edge = DateTime.MaxValue;
        else if (post.Edge == DateTime.MaxValue) post.Edge = now;
        else if (now - post.Edge > TimeSpan.FromMilliseconds(Native.MouseDown ? 450 : 140) && !Native.FullScreenOn(d)) Call(post);
    }
}
