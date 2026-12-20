using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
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
        if (cfg.CpuSensors) DriverSensors.Start();
        if (Elevation.IsAdmin && cfg.StartWithWindows) AutoStart.Apply(true, cfg.StartInTray);   // move a plain Run entry to the elevated logon task
        ReloadThemes(cfg.Theme);
        loading = false;
        UpdateLabels(); ApplyLink();

        sensorTimer.Tick += (s, e) => Sensors.Update(); sensorTimer.Start();
        renderTimer.Tick += Tick; SetFps(); renderTimer.Start();
        SetupTray();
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

    void ApplyLink() { var t = ActiveTheme; link.Configure(t.Width > t.Height, cfg.Invert, cfg.Mirror, cfg.Brightness); }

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
            CpuStatus.Text = $"Administrator: {(Elevation.IsAdmin ? "yes" : "no")}   ·   {(cfg.CpuSensors ? DriverSensors.Status : "off")}";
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
        else if (cfg.CpuSensors) DriverSensors.Start();
        else DriverSensors.Stop();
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
        if (!PageEditor.ConfirmLeave()) { e.Cancel = true; exiting = false; return; }
        renderTimer.Stop(); sensorTimer.Stop(); DriverSensors.Stop(); SimHubSource.Instance.Stop(); JourneyMapSource.Instance.Stop(); QuestSource.Instance.Stop(); WebCapture.Close(); link.Stop(); tray.Visible = false; tray.Dispose();
        base.OnClosing(e);
    }
}
