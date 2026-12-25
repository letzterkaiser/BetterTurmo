using System.Windows;
namespace BetterTurmo;

public partial class App : Application
{
    Mutex guard;
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    static void SavePng(System.Windows.Media.Imaging.BitmapSource bmp, string path)
    {
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var f = File.Create(path); enc.Save(f);
    }

    // `BetterTurmo.exe --snapshot <dir>` renders every theme to a PNG and exits (used to check themes without the screen).
    // For each theme it also writes <name>.json and <name>-bg.png (the same frame with all text hidden), so text contrast can be measured.
    static void Snapshot(string dir)
    {
        Directory.CreateDirectory(dir);
        Sensors.Update();
        for (int i = 0; i < 30; i++) { Thread.Sleep(120); Sensors.Update(); }   // some real history for the graphs
        MediaSource.EnsureNoArt();
        SimHubSource.Demo = true; SimHubSource.Instance.FillDemo(3.2); Sensors.MergeGame();   // sample race data so the Race Dash can be seen
        // 24 consecutive Race Dash frames (0.12 s apart, about what the link manages) to estimate how much changes per frame
        var rd = Themes.RaceDash();
        for (int i = 0; i < 24; i++) { SimHubSource.Instance.FillDemo(3.0 + i * 0.12); Sensors.MergeGame(); SavePng(Renderer.Render(rd), Path.Combine(dir, $"racef{i:00}.png")); }
        SimHubSource.Instance.FillDemo(3.2); Sensors.MergeGame();
        foreach (var t in Themes.LoadAll())
        {
            SavePng(Renderer.Render(t), Path.Combine(dir, t.Name + ".png"));
            File.WriteAllText(Path.Combine(dir, t.Name + ".json"), t.ToJson());
            var bare = t.Clone();
            foreach (var w in bare.Widgets) if (w.Type is "text" or "clock") w.Hidden = true;
            SavePng(Renderer.Render(bare), Path.Combine(dir, t.Name + "-bg.png"));
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--selfcheck"))
        {
            var res = EditorSelfCheck.Run();
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "selfcheck.txt"), res);
            Shutdown(res.StartsWith("OK") ? 0 : 1); return;
        }
        int snap = Array.IndexOf(e.Args, "--snapshot");
        if (snap >= 0 && snap + 1 < e.Args.Length) { Snapshot(e.Args[snap + 1]); Shutdown(); return; }
        // A copy that was just relaunched (elevated) waits for its parent to finish so the COM port and the single-instance lock are free.
        int wp = Array.IndexOf(e.Args, "--wait-pid");
        if (wp >= 0 && wp + 1 < e.Args.Length && int.TryParse(e.Args[wp + 1], out int parent))
        { try { System.Diagnostics.Process.GetProcessById(parent).WaitForExit(15000); } catch { } }

        // CPU sensors need administrator rights: relaunch behind the UAC prompt. If the prompt is declined we just run without them.
        if (Settings.Load().CpuSensors && !Elevation.IsAdmin && !e.Args.Contains("--no-elevate") && Elevation.RelaunchElevated(e.Args))
        { Shutdown(); return; }

        guard = new Mutex(true, "Local\\BetterTurmoApp", out bool first);
        if (!first && !e.Args.Contains("--allow-multiple")) { Shutdown(); return; } // the first copy owns the screen's COM port (--allow-multiple: UI testing only)
        // Dark title bar on every window, to match the app (attribute 20 = immersive dark mode; older Windows just ignores it).
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        { int on = 1; DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper((Window)s).Handle, 20, ref on, 4); }));
        var w = new MainWindow();
        if (!e.Args.Contains("--tray")) w.Show();
        MainWindow = w;
    }
}
