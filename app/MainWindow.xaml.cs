using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Win32;
namespace BetterTurmo;

public class ThemeItem { public string Name { get; set; } public ImageSource Thumb { get; set; } public Theme Theme; public override string ToString() => Name; }

public partial class MainWindow : Window
{
    readonly Settings cfg = Settings.Load();
    readonly Link link = new();
    readonly DispatcherTimer renderTimer = new(), sensorTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    List<Theme> themes = new();
    Theme current;
    bool loading = true, exiting;
    System.Windows.Forms.NotifyIcon tray;
    readonly DispatcherTimer rotateTimer = new();
    string announced;     // the update version the balloon already mentioned
    bool updating;        // the app is closing to let the installer replace it: no "save changes?" question a second time
    bool locked, asleep;   // the screen goes dark while either is true (when the setting is on)
    IntPtr hwnd;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

    // While the editor is open with "Show on screen" on, the screen shows the theme being edited.
    // Priority: the theme being edited (when "On screen" is on), then the race theme while a real game runs, then the chosen theme.
    Theme ActiveTheme
    {
        get
        {
            if (PageEditor.Visibility == Visibility.Visible && PageEditor.IsLoadedOnce && PageEditor.Live) return PageEditor.Model.Working;
            if (gameShown)
            {
                var gn = Sensors.Text.GetValueOrDefault("game.name", "");
                string want = gn.Contains("Truck") ? cfg.TruckTheme : gn == "Minecraft" ? cfg.MinecraftTheme : cfg.GameTheme;   // ETS2 / ATS, Minecraft, everything else
                var g = themes.Find(t => t.Name == want) ?? themes.Find(t => t.Name == cfg.GameTheme);
                if (g != null) return g;
            }
            return current;
        }
    }
    bool gameShown;   // cfg.GameAutoSwitch && a real game is running

    public MainWindow()
    {
        InitializeComponent();
        Sensors.Update();
        PageEditor.GetThemes = () => themes;
        PageEditor.Saved += t => ReloadThemes(t.Name);
        PageEditor.Deleted += () => ReloadThemes();
        PageEditor.ViewChanged += ApplyLink;
        BrightSlider.Value = cfg.Brightness; FpsSlider.Value = cfg.Fps;
        InvertBox.IsChecked = cfg.Invert;
        AutoStartBox.IsChecked = cfg.StartWithWindows; TrayBox.IsChecked = cfg.StartInTray;
        CpuBox.IsChecked = cfg.CpuSensors;
        GameAutoBox.IsChecked = cfg.GameAutoSwitch; SimPortBox.Text = cfg.SimHubPort.ToString();
        // --simhub-port N overrides the saved port for this run only (used to test against a fake SimHub).
        var cli = Environment.GetCommandLineArgs(); int ci = Array.IndexOf(cli, "--simhub-port");
        SimHubSource.Instance.Start(ci >= 0 && ci + 1 < cli.Length && int.TryParse(cli[ci + 1], out var cp) ? cp : cfg.SimHubPort);
        int ji = Array.IndexOf(cli, "--jm-port");   // same, for the JourneyMap source
        JourneyMapSource.Instance.Start(ji >= 0 && ji + 1 < cli.Length && int.TryParse(cli[ji + 1], out var jp) ? jp : cfg.JourneyMapPort);
        QuestSource.Instance.Start();
        ScaleSlider.Value = Math.Round(Math.Max(1, Math.Min(2, cfg.UiScale)) * 100); ApplyScale();
        PreviewKeyDown += OnScaleKeys;
        DriverSensors.Start(cfg.CpuSensors);
        MediaSource.EnsureNoArt(); MediaSource.Instance.Start();
        WeatherSource.Instance.Start(cfg.WeatherCity);
        Pomodoro.Instance.WorkMin = cfg.PomodoroWork; Pomodoro.Instance.BreakMin = cfg.PomodoroBreak;
        Pomodoro.Instance.PhaseChanged += msg => tray?.ShowBalloonTip(5000, "BetterTurmo timer", msg, System.Windows.Forms.ToolTipIcon.Info);
        Updates.Cleanup();
        Updates.Found += () => Dispatcher.BeginInvoke(async () =>
        {
            if (cfg.AutoUpdate && await InstallUpdate(false)) return;
            if (announced == Updates.Latest) return;   // tell the user once per version
            announced = Updates.Latest;
            tray?.ShowBalloonTip(8000, "BetterTurmo update", "Version " + Updates.Latest.TrimStart('v') + " is available (see Settings).", System.Windows.Forms.ToolTipIcon.Info);
        });
        if (cfg.UpdateCheck) Updates.Start();
        OffLockBox.IsChecked = cfg.OffOnLock; DimBox.IsChecked = cfg.DimEnabled; DimFromBox.Text = cfg.DimFrom; DimToBox.Text = cfg.DimTo; DimPctBox.Text = cfg.DimPercent.ToString();
        AutoUpdateBox.IsChecked = cfg.AutoUpdate; RotateBox.IsChecked = cfg.RotateEnabled; RotateSecBox.Text = cfg.RotateSeconds.ToString(); CityBox.Text = cfg.WeatherCity;
        WorkBox.Text = cfg.PomodoroWork.ToString(); BreakBox.Text = cfg.PomodoroBreak.ToString(); UpdateBox.IsChecked = cfg.UpdateCheck;
        if (Elevation.IsAdmin && cfg.StartWithWindows) AutoStart.Apply(true, cfg.StartInTray);   // move a plain Run entry to the elevated logon task
        ReloadThemes(cfg.Theme);
        loading = false;
        UpdateLabels(); ApplyLink();

        sensorTimer.Tick += (s, e) => { Sensors.Update(); ApplyLink(); }; sensorTimer.Start();   // ApplyLink also moves the dim schedule along
        renderTimer.Tick += Tick; SetFps(); renderTimer.Start();
        rotateTimer.Tick += (s, e) => { if (!gameShown && !(PageEditor.Visibility == Visibility.Visible && PageEditor.IsLoadedOnce && PageEditor.Live)) StepTheme(1, true); }; UpdateRotate();
        SetupTray();
        SetupPowerEvents();
        SetupHotkeys();
    }

    // (Re)reads built-in and saved themes, then keeps or picks the selected one.
    void ReloadThemes(string select = null)
    {
        bool was = loading; loading = true;
        themes = Themes.LoadAll();
        ThemeBox.Items.Clear();
        foreach (var t in themes) ThemeBox.Items.Add(t.Name);
        current = themes.Find(t => t.Name == select) ?? themes.Find(t => t.Name == current?.Name) ?? themes.Find(t => t.Name == cfg.Theme) ?? themes[0];
        ThemeBox.SelectedItem = current.Name;
        BuildGallery();
        RotateList.Children.Clear();
        foreach (var t in themes)
        {
            var cb = new CheckBox { Content = t.Name, IsChecked = cfg.RotateThemes.Contains(t.Name), Margin = new Thickness(0, 2, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(cb, "Include in rotation: " + t.Name); cb.Click += Rotate_Changed; RotateList.Children.Add(cb);
        }
        GameThemeBox.Items.Clear();
        foreach (var t in themes) GameThemeBox.Items.Add(t.Name);
        GameThemeBox.SelectedItem = cfg.GameTheme;
        TruckThemeBox.Items.Clear();
        foreach (var t in themes) TruckThemeBox.Items.Add(t.Name);
        TruckThemeBox.SelectedItem = cfg.TruckTheme;
        MinecraftThemeBox.Items.Clear();
        foreach (var t in themes) MinecraftThemeBox.Items.Add(t.Name);
        MinecraftThemeBox.SelectedItem = cfg.MinecraftTheme;
        if (cfg.Theme != current.Name) { cfg.Theme = current.Name; cfg.Save(); }
        loading = was; ApplyLink();
    }

    void BuildGallery()
    {
        var items = themes.Select(t => new ThemeItem { Name = t.Name, Theme = t, Thumb = Renderer.Render(t, 0.5) }).ToList();
        ThemeList.ItemsSource = items;
        ThemeList.SelectedItem = items.Find(i => i.Theme == current);
    }

    // While a game is running the render rate goes up to GameFps; the USB link then decides how many frames actually reach the screen.
    void SetFps() => renderTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, gameShown ? Math.Max(cfg.Fps, cfg.GameFps) : cfg.Fps));

    void GameAuto_Changed(object s, RoutedEventArgs e) { cfg.GameAutoSwitch = GameAutoBox.IsChecked == true; cfg.Save(); }
    void GameTheme_Changed(object s, SelectionChangedEventArgs e)
    {
        if (loading || GameThemeBox.SelectedItem is not string n) return;
        cfg.GameTheme = n; cfg.Save(); ApplyLink();
    }
    void TruckTheme_Changed(object s, SelectionChangedEventArgs e)
    {
        if (loading || TruckThemeBox.SelectedItem is not string n) return;
        cfg.TruckTheme = n; cfg.Save(); ApplyLink();
    }
    void MinecraftTheme_Changed(object s, SelectionChangedEventArgs e)
    {
        if (loading || MinecraftThemeBox.SelectedItem is not string n) return;
        cfg.MinecraftTheme = n; cfg.Save(); ApplyLink();
    }
    void SimPort_Changed(object s, RoutedEventArgs e)
    {
        if (int.TryParse(SimPortBox.Text.Trim(), out var p) && p is > 0 and < 65536) { cfg.SimHubPort = p; cfg.Save(); SimHubSource.Instance.SetPort(p); }
        else SimPortBox.Text = cfg.SimHubPort.ToString();
    }

    // What the backlight should be right now: dark while locked or asleep, dimmed inside the schedule window, else the chosen brightness.
    int Bright() =>
        cfg.OffOnLock && (locked || asleep) ? 0 :
        cfg.DimEnabled && Auto.InWindow(DateTime.Now.TimeOfDay, cfg.DimFrom, cfg.DimTo) ? Math.Max(5, cfg.Brightness * cfg.DimPercent / 100) : cfg.Brightness;

    void ApplyLink() { var t = ActiveTheme; link.Configure(t.Width > t.Height, cfg.Invert, cfg.Mirror, Bright()); }

    void Tick(object s, EventArgs e)
    {
        Sensors.MergeGame();   // fresh game values for every frame (the 500 ms sensor timer is too slow for RPM)
        bool want = cfg.GameAutoSwitch && Games.GameRunning;
        if (want != gameShown) { gameShown = want; SetFps(); ApplyLink(); }   // the screen may need to re-orient for the race theme
        bool visible = IsVisible && WindowState != WindowState.Minimized;
        if (!visible && !link.Connected) { RefreshStatus(); return; }
        var th = ActiveTheme;
        var web = th.Widgets.FirstOrDefault(x => x.Type == "web" && !x.Hidden);   // a mirrored web page: keep its hidden browser running
        WebCapture.Use(web?.Text.Replace("{port}", cfg.SimHubPort.ToString()).Replace("{jmport}", cfg.JourneyMapPort.ToString()), (int)(web?.W ?? 0), (int)(web?.H ?? 0), web?.Format);
        var bmp = Renderer.Render(th);
        if (visible)
        {
            Preview.Source = bmp;
            if (PageDash.Visibility == Visibility.Visible)
            {
                var sb = new StringBuilder();
                foreach (var si in Sensors.All)
                    if (Sensors.Value.TryGetValue(si.Key, out var v)) sb.AppendLine($"{si.Label,-16}{v,7:F1} {si.Unit}");
                SensorText.Text = sb.ToString().TrimEnd();
            }
        }
        if (link.Connected) link.Submit(Renderer.Pixels(bmp), bmp.PixelWidth, bmp.PixelHeight);
        RefreshStatus();
    }

    void RefreshStatus()
    {
        if (PageSettings.Visibility == Visibility.Visible) SimStatus.Text = SimHubSource.Instance.Status + "\n" + JourneyMapSource.Instance.Status + "\n" + QuestSource.Instance.Status;
        if (PageSettings.Visibility == Visibility.Visible)
            CpuStatus.Text = $"Administrator: {(Elevation.IsAdmin ? "yes" : "no")}   ·   {DriverSensors.Status}";
        if (PageSettings.Visibility == Visibility.Visible)
        {
            WeatherStatus.Text = WeatherSource.Instance.Status + "\n" + MediaSource.Instance.Status;
            var pm = Pomodoro.Instance; TimerLbl.Text = pm.Clock + "  " + pm.Phase; TimerBtn.Content = pm.Running ? "Pause" : "Start";
            UpdateText.Text = $"BetterTurmo {System.Reflection.Assembly.GetEntryAssembly().GetName().Version.ToString(3)} · {Updates.Status}";
            UpdateBtn.Visibility = Updates.Latest != null ? Visibility.Visible : Visibility.Collapsed;
            UpdateInstallBtn.Visibility = Updates.CanInstall ? Visibility.Visible : Visibility.Collapsed;
            if (Updates.Latest != null && !Updates.Installed(out _)) UpdateText.Text += " · this copy was not set up by the installer, so it cannot update itself";
        }
        StatusText.Text = link.Status;
        Dot.Fill = link.Connected ? new SolidColorBrush(Color.FromRgb(0x30, 0xA4, 0x6C)) : new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D));
    }

    void UpdateLabels() { BrightLbl.Text = $"{cfg.Brightness * 100 / 255}%"; FpsLbl.Text = $"{cfg.Fps} fps"; }

    void SelectTheme(Theme t)
    {
        if (t == null || t == current) return;
        current = t; cfg.Theme = t.Name; cfg.Save(); ApplyLink();
        loading = true;
        ThemeBox.SelectedItem = t.Name;
        if (ThemeList.ItemsSource is List<ThemeItem> l) ThemeList.SelectedItem = l.Find(i => i.Theme == t);
        loading = false;
    }

    void ThemeBox_Changed(object s, SelectionChangedEventArgs e) { if (!loading && ThemeBox.SelectedIndex >= 0) SelectTheme(themes[ThemeBox.SelectedIndex]); }
    void ThemeList_Changed(object s, SelectionChangedEventArgs e) { if (!loading && ThemeList.SelectedItem is ThemeItem i) SelectTheme(i.Theme); }
    void ThemeList_Double(object s, System.Windows.Input.MouseButtonEventArgs e) { if (ThemeList.SelectedItem is ThemeItem i) EditTheme(i.Theme); }
    void Bright_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (loading) return; cfg.Brightness = (int)BrightSlider.Value; cfg.Save(); UpdateLabels(); ApplyLink(); }
    void Fps_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (loading) return; cfg.Fps = (int)FpsSlider.Value; cfg.Save(); UpdateLabels(); SetFps(); }
    void Orient_Changed(object s, RoutedEventArgs e) { cfg.Invert = InvertBox.IsChecked == true; cfg.Save(); ApplyLink(); }

    void EditTheme(Theme t) { Nav.SelectedIndex = 2; PageEditor.Edit(t); }
    void EditCurrent_Click(object s, RoutedEventArgs e) => EditTheme(current);
    void EditSelected_Click(object s, RoutedEventArgs e) { if (ThemeList.SelectedItem is ThemeItem i) EditTheme(i.Theme); }
    void NewTheme_Click(object s, RoutedEventArgs e) { Nav.SelectedIndex = 2; PageEditor.NewTheme(false); }

    void Auto_Changed(object s, RoutedEventArgs e)
    {
        cfg.StartWithWindows = AutoStartBox.IsChecked == true; cfg.StartInTray = TrayBox.IsChecked == true; cfg.Save();
        try { AutoStart.Apply(cfg.StartWithWindows, cfg.StartInTray); } catch { }
    }

    // Interface size: the whole window scales (Windows apps like this don't follow the system text-size slider automatically).
    void ApplyScale() { Root.LayoutTransform = new ScaleTransform(cfg.UiScale, cfg.UiScale); ScaleLbl.Text = $"{Math.Round(cfg.UiScale * 100)}%"; }

    void Scale_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded && Root.LayoutTransform == null) return;
        cfg.UiScale = Math.Round(ScaleSlider.Value) / 100.0; cfg.Save(); ApplyScale();
    }

    void OnScaleKeys(object s, System.Windows.Input.KeyEventArgs e)
    {
        if (!System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control)) return;
        double step = e.Key is System.Windows.Input.Key.OemPlus or System.Windows.Input.Key.Add ? 10 : e.Key is System.Windows.Input.Key.OemMinus or System.Windows.Input.Key.Subtract ? -10 : 0;
        if (e.Key is System.Windows.Input.Key.D0 or System.Windows.Input.Key.NumPad0) ScaleSlider.Value = 100;
        else if (step != 0) ScaleSlider.Value = Math.Max(100, Math.Min(200, ScaleSlider.Value + step));
        else return;
        e.Handled = true;
    }

    void Cpu_Changed(object s, RoutedEventArgs e)
    {
        cfg.CpuSensors = CpuBox.IsChecked == true; cfg.Save();
        if (cfg.CpuSensors && !Elevation.IsAdmin)
        {
            int r = Dialogs.Choose(this, "CPU sensors", "To read CPU sensors, BetterTurmo has to run as administrator. Windows will ask for permission when it restarts.", "Restart as administrator", "Not now");
            if (r == 0)
            {
                if (Elevation.RelaunchElevated(Environment.GetCommandLineArgs().Skip(1))) { exiting = true; Close(); return; }
                MessageBox.Show(this, "The permission prompt was declined, so CPU sensors stay off for now.", "CPU sensors");
            }
        }
        else { DriverSensors.Stop(); DriverSensors.Start(cfg.CpuSensors); }
    }

    // ---- screen power, rotation, weather, timer, updates (Settings page handlers)
    void Screen_Changed(object s, RoutedEventArgs e)
    {
        if (loading) return;
        cfg.OffOnLock = OffLockBox.IsChecked == true; cfg.DimEnabled = DimBox.IsChecked == true;
        if (TimeSpan.TryParse(DimFromBox.Text.Trim(), out var f) && f < TimeSpan.FromDays(1)) cfg.DimFrom = f.ToString(@"hh\:mm"); DimFromBox.Text = cfg.DimFrom;
        if (TimeSpan.TryParse(DimToBox.Text.Trim(), out var t) && t < TimeSpan.FromDays(1)) cfg.DimTo = t.ToString(@"hh\:mm"); DimToBox.Text = cfg.DimTo;
        if (int.TryParse(DimPctBox.Text.Trim(), out var p) && p is >= 5 and <= 100) cfg.DimPercent = p; DimPctBox.Text = cfg.DimPercent.ToString();
        cfg.Save(); ApplyLink();
    }

    void Rotate_Changed(object s, RoutedEventArgs e)
    {
        if (loading) return;
        cfg.RotateEnabled = RotateBox.IsChecked == true;
        if (int.TryParse(RotateSecBox.Text.Trim(), out var n) && n is >= 5 and <= 3600) cfg.RotateSeconds = n; RotateSecBox.Text = cfg.RotateSeconds.ToString();
        cfg.RotateThemes = RotateList.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Content).ToList();
        cfg.Save(); UpdateRotate();
    }

    void UpdateRotate() { rotateTimer.Stop(); rotateTimer.Interval = TimeSpan.FromSeconds(Math.Max(5, cfg.RotateSeconds)); if (cfg.RotateEnabled) rotateTimer.Start(); }

    // Next (or previous) theme: from the ticked ones when rotating, otherwise from all of them.
    void StepTheme(int step, bool fromTicked = false)
    {
        var names = themes.Select(t => t.Name).ToList();
        var ticked = cfg.RotateThemes.Where(names.Contains).ToList();
        var pick = Auto.Next(fromTicked || ticked.Count > 0 ? ticked : names, current.Name, step);
        if (pick != null) SelectTheme(themes.Find(t => t.Name == pick));
    }

    void City_Changed(object s, RoutedEventArgs e) { cfg.WeatherCity = CityBox.Text.Trim(); cfg.Save(); WeatherSource.Instance.City = cfg.WeatherCity; }

    void Timer_Changed(object s, RoutedEventArgs e)
    {
        if (int.TryParse(WorkBox.Text.Trim(), out var w) && w is >= 1 and <= 59) cfg.PomodoroWork = w; WorkBox.Text = cfg.PomodoroWork.ToString();
        if (int.TryParse(BreakBox.Text.Trim(), out var b) && b is >= 1 and <= 59) cfg.PomodoroBreak = b; BreakBox.Text = cfg.PomodoroBreak.ToString();
        Pomodoro.Instance.WorkMin = cfg.PomodoroWork; Pomodoro.Instance.BreakMin = cfg.PomodoroBreak; cfg.Save();
    }
    void TimerToggle_Click(object s, RoutedEventArgs e) => Pomodoro.Instance.Toggle();
    void TimerReset_Click(object s, RoutedEventArgs e) => Pomodoro.Instance.Reset();

    void Update_Changed(object s, RoutedEventArgs e) { cfg.UpdateCheck = UpdateBox.IsChecked == true; cfg.AutoUpdate = AutoUpdateBox.IsChecked == true; cfg.Save(); if (cfg.UpdateCheck) Updates.Start(); }

    async void UpdateInstall_Click(object s, RoutedEventArgs e) => await InstallUpdate(true);

    // Downloads the new setup, checks it and closes the app so the installer can replace it; it starts the new version when done.
    // Automatic installs wait for a quiet moment: nothing unsaved in the editor, no game on the screen, and no UAC prompt needed.
    async Task<bool> InstallUpdate(bool manual)
    {
        if (!Updates.CanInstall || updating) return false;
        Updates.Installed(out bool machine);
        bool dirty = PageEditor.IsLoadedOnce && PageEditor.Model.Dirty;
        if (!manual && (dirty || Games.GameRunning || machine && !Elevation.IsAdmin)) return false;
        UpdateInstallBtn.IsEnabled = false;
        try
        {
            Updates.Status = "downloading " + Updates.Latest + "…";
            string setup = await Updates.DownloadAsync();
            if (manual && !PageEditor.ConfirmLeave()) { Updates.Status = "update downloaded, waiting"; return false; }
            Updates.Launch(setup, machine);
            updating = true; exiting = true; Close();
            return true;
        }
        catch (Exception ex)
        {
            Updates.Status = "update failed: " + ex.Message;
            if (manual) MessageBox.Show(this, "Could not install the update: " + ex.Message, "Update");
            return false;
        }
        finally { UpdateInstallBtn.IsEnabled = true; }
    }
    async void UpdateNow_Click(object s, RoutedEventArgs e)
    {
        UpdateNowBtn.IsEnabled = false;
        try { await Updates.CheckAsync(); } finally { UpdateNowBtn.IsEnabled = true; }
    }
    void UpdatePage_Click(object s, RoutedEventArgs e) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Updates.Page) { UseShellExecute = true }); } catch { } }

    void SetupPowerEvents()
    {
        SystemEvents.SessionSwitch += OnSession; SystemEvents.PowerModeChanged += OnPower;
    }
    void OnSession(object s, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock) Dispatcher.BeginInvoke(() => { locked = e.Reason == SessionSwitchReason.SessionLock; ApplyLink(); });
    }
    void OnPower(object s, PowerModeChangedEventArgs e)
    {
        if (e.Mode is PowerModes.Suspend or PowerModes.Resume) Dispatcher.BeginInvoke(() => { asleep = e.Mode == PowerModes.Suspend; ApplyLink(); });
    }

    // Ctrl+Alt+Shift + Right / Left: next / previous theme from anywhere.
    void SetupHotkeys()
    {
        hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(hwnd).AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == 0x0312) { StepTheme(w.ToInt32() == 1 ? 1 : -1); handled = true; }   // WM_HOTKEY
            return IntPtr.Zero;
        });
        RegisterHotKey(hwnd, 1, 0x0001 | 0x0002 | 0x0004, 0x27); RegisterHotKey(hwnd, 2, 0x0001 | 0x0002 | 0x0004, 0x25);   // a taken combination simply fails to register
    }

    void InstallPawn_Click(object s, RoutedEventArgs e)
    {
        int r = Dialogs.Choose(this, "Install the PawnIO driver?", "PawnIO is a signed kernel driver that lets BetterTurmo read CPU sensors. It is installed with Windows' own winget tool; a console window shows the progress and Windows asks for permission.", "Install", "Cancel");
        if (r != 0) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
                "/k winget install --id namazso.PawnIO -e --accept-package-agreements --accept-source-agreements") { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Install PawnIO driver"); }
    }

    void ExportTheme_Click(object s, RoutedEventArgs e)
    {
        if (ThemeList.SelectedItem is not ThemeItem it) { MessageBox.Show(this, "Pick a theme in the list first.", "Export theme"); return; }
        var dlg = new SaveFileDialog { Title = "Export theme", Filter = "BetterTurmo theme (*" + ThemeFile.Ext + ")|*" + ThemeFile.Ext, FileName = EditorView.Sanitize(it.Name) + ThemeFile.Ext };
        if (dlg.ShowDialog(this) != true) return;
        try { ThemeFile.Export(it.Theme, dlg.FileName); }
        catch (Exception ex) { MessageBox.Show(this, "Could not export: " + ex.Message, "Export theme"); }
    }

    void ImportTheme_Click(object s, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Import theme", Filter = "BetterTurmo theme (*" + ThemeFile.Ext + ")|*" + ThemeFile.Ext };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var pk = ThemeFile.Open(dlg.FileName);
            if (pk.WebUrls.Count > 0 && Dialogs.Choose(this, "This theme loads web pages",
                    "“" + pk.Theme.Name + "” shows these web pages on your screen" + (pk.RunsScript ? " and runs a small script in them" : "") + ":\n\n" + string.Join("\n", pk.WebUrls.Distinct().Take(6)) +
                    "\n\nOnly import it if you trust whoever made it.", "Import", "Cancel") != 0) return;
            var t = ThemeFile.Import(pk, Settings.ThemeDir, System.IO.Path.Combine(Settings.Dir, "photos"), themes.Select(x => x.Name));
            ReloadThemes(t.Name);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        { MessageBox.Show(this, "Could not import: " + ex.Message, "Import theme"); }
    }

    void OpenFolder_Click(object s, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Settings.ThemeDir);
        System.Diagnostics.Process.Start("explorer.exe", Settings.ThemeDir);
    }

    void Nav_Changed(object s, SelectionChangedEventArgs e)
    {
        if (PageDash == null) return;
        PageDash.Visibility = Nav.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageThemes.Visibility = Nav.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageEditor.Visibility = Nav.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        PageSettings.Visibility = Nav.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (Nav.SelectedIndex == 2) PageEditor.EnsureLoaded(current);
        ApplyLink();
    }

    void SetupTray()
    {
        tray = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? System.Drawing.SystemIcons.Application, Text = "BetterTurmo", Visible = true };
        tray.DoubleClick += (s, e) => ShowMain();
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, (s, e) => ShowMain());
        var themeMenu = new System.Windows.Forms.ToolStripMenuItem("Theme");
        var timerMenu = new System.Windows.Forms.ToolStripMenuItem("Timer");
        timerMenu.DropDownItems.Add("Start / pause", null, (s, e) => Pomodoro.Instance.Toggle());
        timerMenu.DropDownItems.Add("Reset", null, (s, e) => Pomodoro.Instance.Reset());
        menu.Opening += (s, e) =>
        {
            themeMenu.DropDownItems.Clear();   // rebuilt each time: themes can be added or deleted while the app runs
            foreach (var t in themes) { var th = t; themeMenu.DropDownItems.Add(new System.Windows.Forms.ToolStripMenuItem(t.Name, null, (a, b) => SelectTheme(th)) { Checked = t == current }); }
        };
        menu.Items.Add(themeMenu); menu.Items.Add(timerMenu);
        menu.Items.Add("Exit", null, (s, e) =>
        {
            if (PageEditor.IsLoadedOnce && PageEditor.Model.Dirty) ShowMain();   // so the "save changes?" question is visible
            exiting = true; Close();
        });
        tray.ContextMenuStrip = menu;
    }

    public void ShowMain() { Show(); WindowState = WindowState.Normal; Activate(); }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!exiting) { e.Cancel = true; Hide(); return; }
        if (!updating && !PageEditor.ConfirmLeave()) { e.Cancel = true; exiting = false; return; }
        renderTimer.Stop(); sensorTimer.Stop(); rotateTimer.Stop(); SystemEvents.SessionSwitch -= OnSession; SystemEvents.PowerModeChanged -= OnPower; UnregisterHotKey(hwnd, 1); UnregisterHotKey(hwnd, 2); DriverSensors.Stop(); MediaSource.Instance.Stop(); WeatherSource.Instance.Stop(); SimHubSource.Instance.Stop(); JourneyMapSource.Instance.Stop(); QuestSource.Instance.Stop(); WebCapture.Close(); link.Stop(); tray.Visible = false; tray.Dispose();
        base.OnClosing(e);
    }
}
