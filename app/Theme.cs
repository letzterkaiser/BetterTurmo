using System.Text.Json;
namespace BetterTurmo;

public class Widget
{
    public string Type { get; set; } = "text";   // text | clock | bar | ring | graph | rect
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 100;
    public double H { get; set; } = 30;
    public string Source { get; set; } = "";     // sensor key, e.g. cpu.load
    public string Text { get; set; } = "";       // static text (when no Source)
    public string Format { get; set; } = "{0:F0}"; // text: value format; clock: DateTime format
    public string Color { get; set; } = "#FFFFFF";
    public string Color2 { get; set; } = "#2A2E3A";
    public string Font { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 20;
    public bool Bold { get; set; }
    public string Align { get; set; } = "Left";
    public double Min { get; set; }
    public double Max { get; set; } = 100;
    public double Thickness { get; set; } = 10;
    public double Radius { get; set; } = 4;
    public string BorderColor { get; set; } = "";  // rect/gradient outline, empty = none
    public double BorderWidth { get; set; } = 1;
    public double Warn { get; set; }               // >0: colour turns amber at/above this value
    public double Crit { get; set; }               // >0: colour turns red at/above this value
    public string Zone { get; set; } = "";         // clock: Windows time zone id, empty = local
    public double Spacing { get; set; }            // text letter-spacing (hair spaces between letters)
    public bool Shadow { get; set; }               // soft drop shadow under text
    public double FocusX { get; set; } = 0.5;      // image: which part of the photo stays in frame (0..1)
    public double FocusY { get; set; } = 0.5;
    public int Rotate { get; set; }                // image: 0, 90, 180 or 270
    public string Name { get; set; } = "";         // optional layer name shown in the editor
    public bool Hidden { get; set; }
    public bool Locked { get; set; }               // editor only: cannot be picked on the canvas
    public string Group { get; set; } = "";        // widgets sharing a group id select and move together
    public double Opacity { get; set; } = 1;
    public bool Italic { get; set; }
    public bool Vertical { get; set; }             // bar: fill from the bottom up
    public double Zoom { get; set; } = 1;          // web page: 2 = show only the middle half of the page, enlarged
    public double Angle { get; set; } = 90;        // gradient direction in degrees (90 = top to bottom)

    public Widget Clone() => JsonSerializer.Deserialize<Widget>(JsonSerializer.Serialize(this));
}

public class Theme
{
    public string Name { get; set; } = "Untitled";
    public int Width { get; set; } = 320;
    public int Height { get; set; } = 480;
    public string Background { get; set; } = "#0E1018";
    public List<Widget> Widgets { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore] public string FilePath { get; set; }   // set when loaded from the themes folder
    [System.Text.Json.Serialization.JsonIgnore] public bool BuiltIn { get; set; }

    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    public static Theme FromJson(string s) => JsonSerializer.Deserialize<Theme>(s, Opt);
    public Theme Clone() => FromJson(ToJson());
}

public class Settings
{
    public string Theme { get; set; } = "Classic";
    public int Brightness { get; set; } = 255;
    public int Fps { get; set; } = 5;
    public bool Invert { get; set; }
    public bool Mirror { get; set; }
    public bool StartWithWindows { get; set; }
    public bool StartInTray { get; set; }
    public bool CpuSensors { get; set; }   // read CPU temperature/power/clock through LibreHardwareMonitor (runs BetterTurmo as administrator)
    public double UiScale { get; set; } = 1.0;   // interface size, 1.0 to 2.0
    public int SimHubPort { get; set; } = 8888;          // SimHub's web server
    public bool GameAutoSwitch { get; set; } = true;     // show GameTheme while a game is running
    public string GameTheme { get; set; } = "Race Dash";
    public string MinecraftTheme { get; set; } = "Minecraft Map";
    public int JourneyMapPort { get; set; } = 8080;      // JourneyMap's web map port (its own default)
    public string TruckTheme { get; set; } = "Truck Nav";   // shown instead of GameTheme when the running game is a truck sim
    public bool OffOnLock { get; set; } = true;          // screen goes dark while the PC is locked or asleep
    public bool DimEnabled { get; set; }                 // dim on a daily schedule
    public string DimFrom { get; set; } = "22:00";
    public string DimTo { get; set; } = "07:00";
    public int DimPercent { get; set; } = 25;            // brightness during the dim window, as a percent of the normal brightness
    public bool RotateEnabled { get; set; }              // cycle through RotateThemes
    public int RotateSeconds { get; set; } = 30;
    public List<string> RotateThemes { get; set; } = new();
    public string WeatherCity { get; set; } = "";
    public int PomodoroWork { get; set; } = 25;
    public int PomodoroBreak { get; set; } = 5;
    public bool UpdateCheck { get; set; } = true;
    public bool AutoUpdate { get; set; }                 // install a found update without asking (off until the user turns it on)
    public bool TrayHintShown { get; set; }              // the "still running in the tray" balloon is shown once
    public int GameFps { get; set; } = 10;               // render rate cap while a game is running (the USB link decides the real rate)

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BetterTurmo");
    public static string ThemeDir => Path.Combine(Dir, "themes");
    static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
        catch { return new Settings(); }
    }

    public void Save()
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
        catch { }
    }
}

public static partial class Themes
{
    static Widget Clock(double x, double y, double size, string fmt, string color = "#FFFFFF", bool bold = true, double w = 296, string align = "Left") =>
        new() { Type = "clock", X = x, Y = y, W = w, H = size * 1.3, Format = fmt, FontSize = size, Color = color, Bold = bold, Align = align };

    // Label + big value + bar: the original app's look.
    static IEnumerable<Widget> Block(double x, double y, double w, string label, string src, string color, string detailSrc = null, string detailFmt = "")
    {
        yield return new Widget { Type = "text", X = x, Y = y, W = w, H = 20, Text = label, FontSize = 14, Bold = true, Color = "#DCDCDC" };
        if (detailSrc != null)
            yield return new Widget { Type = "text", X = x, Y = y, W = w, H = 20, Source = detailSrc, Format = detailFmt, FontSize = 13, Color = "#8A8F9C", Align = "Right" };
        yield return new Widget { Type = "text", X = x, Y = y + 18, W = w, H = 40, Source = src, Format = "{0:F0}%", FontSize = 28, Bold = true };
        yield return new Widget { Type = "bar", X = x, Y = y + 62, W = w, H = 10, Source = src, Color = color, Radius = 5 };
    }

    public static List<Theme> BuiltIn()
    {
        var classic = new Theme { Name = "Classic" };
        classic.Widgets.Add(Clock(20, 14, 44, "HH:mm"));
        classic.Widgets.Add(Clock(24, 84, 15, "dddd, d MMM", "#8A8F9C", false));
        classic.Widgets.AddRange(Block(20, 130, 280, "CPU", "cpu.load", "#50A0FF"));
        classic.Widgets.AddRange(Block(20, 215, 280, "RAM", "ram.load", "#78DC8C"));
        classic.Widgets.AddRange(Block(20, 300, 280, "GPU", "gpu.load", "#FFAA46", "gpu.temp", "{0:F0}°C"));
        classic.Widgets.AddRange(Block(20, 385, 280, "VRAM", "gpu.vram", "#BE78FF"));

        var rings = new Theme { Name = "Rings" };
        rings.Widgets.Add(Clock(0, 20, 44, "HH:mm", w: 320, align: "Center"));
        rings.Widgets.Add(Clock(0, 84, 14, "dddd, d MMM", "#8A8F9C", false, 320, "Center"));
        void Ring(double x, double y, string label, string src, string col, string fmt = "{0:F0}%")
        {
            rings.Widgets.Add(new Widget { Type = "ring", X = x, Y = y, W = 120, H = 120, Source = src, Color = col, Thickness = 12 });
            rings.Widgets.Add(new Widget { Type = "text", X = x, Y = y + 42, W = 120, H = 30, Source = src, Format = fmt, FontSize = 24, Bold = true, Align = "Center" });
            rings.Widgets.Add(new Widget { Type = "text", X = x, Y = y + 128, W = 120, H = 20, Text = label, FontSize = 13, Color = "#8A8F9C", Align = "Center" });
        }
        Ring(30, 130, "CPU", "cpu.load", "#50A0FF"); Ring(170, 130, "RAM", "ram.load", "#78DC8C");
        Ring(30, 310, "GPU", "gpu.load", "#FFAA46"); Ring(170, 310, "GPU TEMP", "gpu.temp", "#BE78FF", "{0:F0}°");   // purple, not red: red is reserved for critical

        var graphs = new Theme { Name = "Graphs" };
        graphs.Widgets.Add(Clock(20, 10, 32, "HH:mm:ss"));
        void G(double y, string label, string src, string col)
        {
            graphs.Widgets.Add(new Widget { Type = "text", X = 20, Y = y, W = 150, H = 20, Text = label, FontSize = 14, Bold = true, Color = "#DCDCDC" });
            graphs.Widgets.Add(new Widget { Type = "text", X = 20, Y = y, W = 280, H = 20, Source = src, Format = "{0:F0}%", FontSize = 14, Color = col, Bold = true, Align = "Right" });
            graphs.Widgets.Add(new Widget { Type = "graph", X = 20, Y = y + 24, W = 280, H = 70, Source = src, Color = col, Color2 = "#1B1E28", Radius = 6 });
        }
        G(70, "CPU", "cpu.load", "#50A0FF"); G(180, "RAM", "ram.load", "#78DC8C"); G(290, "GPU", "gpu.load", "#FFAA46");
        graphs.Widgets.Add(new Widget { Type = "text", X = 20, Y = 400, W = 280, H = 20, Source = "net.down", Format = "↓ {0:F1} MB/s", FontSize = 14, Color = "#8A8F9C" });
        graphs.Widgets.Add(new Widget { Type = "text", X = 20, Y = 425, W = 280, H = 20, Source = "net.up", Format = "↑ {0:F1} MB/s", FontSize = 14, Color = "#8A8F9C" });

        var wide = new Theme { Name = "Landscape", Width = 480, Height = 320 };
        wide.Widgets.Add(Clock(20, 6, 30, "HH:mm", w: 200));
        wide.Widgets.Add(Clock(160, 20, 14, "dddd, d MMM", "#8A8F9C", false, 300));
        wide.Widgets.AddRange(Block(20, 80, 210, "CPU", "cpu.load", "#50A0FF"));
        wide.Widgets.AddRange(Block(250, 80, 210, "RAM", "ram.load", "#78DC8C"));
        wide.Widgets.AddRange(Block(20, 196, 210, "GPU", "gpu.load", "#FFAA46", "gpu.temp", "{0:F0}°C"));
        wide.Widgets.AddRange(Block(250, 196, 210, "VRAM", "gpu.vram", "#BE78FF"));
        var all = new List<Theme> { ConsoleTheme(), ConsoleTheme(true), RaceDash(), TruckNav(), RouteAdvisor(), MinecraftMap(), MinecraftQuests(), NowPlaying(), Desk(), classic, rings, graphs, wide };
        all.AddRange(More());
        foreach (var t in all) t.BuiltIn = true;
        return all;
    }

    public static List<Theme> LoadAll()
    {
        var list = BuiltIn();
        try
        {
            Directory.CreateDirectory(Settings.ThemeDir);
            foreach (var f in Directory.GetFiles(Settings.ThemeDir, "*.json"))
                try
                {
                    var t = Theme.FromJson(File.ReadAllText(f));
                    t.FilePath = f;
                    if (list.Exists(o => string.Equals(o.Name, t.Name, StringComparison.OrdinalIgnoreCase))) t.Name += " (mine)"; // names must stay unique
                    list.Add(t);
                }
                catch { }
        }
        catch { }
        return list;
    }
}
