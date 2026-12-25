namespace BetterTurmo;

// The variety pack: each theme has its own look. Only fonts that come with Windows, nothing under 11 px.
public static partial class Themes
{
    public const string Clocks = "Clock, weather and music", Pc = "PC stats", Play = "For games";

    // Gallery group and one-line description of every built-in theme.
    public static readonly Dictionary<string, (string Group, string About)> Info = new()
    {
        ["Big Clock"] = (Clocks, "Just the time, as large as it fits"), ["Paper"] = (Clocks, "Light, like a printed page"),
        ["Sunset"] = (Clocks, "Clock over a warm evening sky"), ["World Clock"] = (Clocks, "Your time, plus three cities"),
        ["Weather"] = (Clocks, "Weather for the city in Settings"), ["Focus"] = (Clocks, "Large focus timer"),
        ["Desk"] = (Clocks, "Clock, weather and focus timer"), ["Now Playing"] = (Clocks, "The song that is playing, with cover"),
        ["Vinyl"] = (Clocks, "The song that is playing, as a record"),
        ["Console"] = (Pc, "Clock and PC stats, secret-file look"), ["Console Landscape"] = (Pc, "Clock and PC stats, secret-file look"),
        ["Synthwave"] = (Pc, "Neon sun over an 80s grid"), ["Terminal"] = (Pc, "Green text on an old monitor"),
        ["Blueprint"] = (Pc, "White lines on drafting blue"), ["Gauges"] = (Pc, "Three dials, like a sports car"),
        ["Pastel"] = (Pc, "Light, with soft coloured cards"), ["Handheld"] = (Pc, "Four greens, like a 90s game console"),
        ["Aurora"] = (Pc, "Live graphs over northern lights"), ["Equalizer"] = (Pc, "One bar for each CPU thread"),
        ["Classic"] = (Pc, "Clock and PC stats as simple bars"), ["Rings"] = (Pc, "Clock and PC stats as rings"),
        ["Graphs"] = (Pc, "PC load over time"), ["Landscape"] = (Pc, "Clock and PC stats, compact"),
        ["Race Dash"] = (Play, "Gear, speed and tyres. Needs SimHub"), ["Truck Nav"] = (Play, "Speed limit and route. Needs SimHub"),
        ["Route Advisor"] = (Play, "Truck map and route. Needs SimHub"), ["Minecraft Map"] = (Play, "Live map. Needs the JourneyMap mod"),
        ["Minecraft Quests"] = (Play, "Quest progress. Needs two mods"),
    };

    static Theme Make(string name, bool wide, string background) => new() { Name = name, Width = wide ? 480 : 320, Height = wide ? 320 : 480, Background = background };

    // One line of text: `src` is a sensor key, "clock" (fmt is a time format, zone optional) or null for the fixed text in fmt.
    static void T(this Theme t, double x, double y, double w, double size, string color, string font, string src, string fmt, string align = "Left", bool bold = false,
                  double spacing = 0, string zone = "", bool shadow = false, bool italic = false, double warn = 0, double crit = 0) =>
        t.Widgets.Add(new Widget
        {
            Type = src == "clock" ? "clock" : "text", X = x, Y = y, W = w, H = Math.Round(size * 1.35), FontSize = size, Color = color, Font = font, Align = align, Bold = bold, Spacing = spacing,
            Source = src is null or "clock" ? "" : src, Text = src == null ? fmt : "", Format = src == null ? "{0:F0}" : fmt, Zone = zone, Shadow = shadow, Italic = italic, Warn = warn, Crit = crit
        });
    static void Box(this Theme t, double x, double y, double w, double h, string color, double radius = 0, string border = "", double opacity = 1) =>
        t.Widgets.Add(new Widget { Type = "rect", X = x, Y = y, W = w, H = h, Color = color, Radius = radius, BorderColor = border, Opacity = opacity });
    static void Fade(this Theme t, double x, double y, double w, double h, string from, string to, double angle = 90) =>
        t.Widgets.Add(new Widget { Type = "gradient", X = x, Y = y, W = w, H = h, Color = from, Color2 = to, Angle = angle });
    static void Bar(this Theme t, double x, double y, double w, double h, string src, string color, string back, double radius = 0, bool vertical = false) =>
        t.Widgets.Add(new Widget { Type = "bar", X = x, Y = y, W = w, H = h, Source = src, Color = color, Color2 = back, Radius = radius, Vertical = vertical });
    static void Dial(this Theme t, double x, double y, double d, double thick, string src, string color, string back, double warn = 0, double crit = 0) =>
        t.Widgets.Add(new Widget { Type = "ring", X = x, Y = y, W = d, H = d, Thickness = thick, Source = src, Color = color, Color2 = back, Warn = warn, Crit = crit });
    static void Plot(this Theme t, double x, double y, double w, double h, string src, string color, string back = "", double radius = 0, double max = 100) =>
        t.Widgets.Add(new Widget { Type = "graph", X = x, Y = y, W = w, H = h, Source = src, Color = color, Color2 = back, Radius = radius, Max = max });

    static IEnumerable<Theme> More()
    {
        const string Bahn = "Bahnschrift", Mono = "Consolas", Serif = "Georgia", Ui = "Segoe UI", Light = "Segoe UI Light";

        var t = Make("Big Clock", true, "#000000");
        t.T(0, 40, 480, 168, "#FFFFFF", Bahn, "clock", "HH:mm", "Center");
        t.Box(216, 246, 48, 3, "#FF6B35");
        t.T(0, 262, 480, 20, "#B8B8B8", Bahn, "clock", "dddd, d MMMM", "Center");
        yield return t;

        t = Make("Paper", true, "#F4EFE4");
        t.Box(24, 24, 432, 3, "#2B2620"); t.Box(24, 30, 432, 1, "#2B2620");
        t.T(24, 38, 432, 13, "#5E5548", Serif, "clock", "dddd, d MMMM yyyy", "Center", italic: true);
        t.Box(24, 62, 432, 1, "#2B2620");
        t.T(24, 72, 432, 116, "#2B2620", Serif, "clock", "HH:mm", "Center");
        t.Box(24, 226, 432, 1, "#2B2620"); t.Box(168, 238, 1, 60, "#B9AE9A"); t.Box(312, 238, 1, 60, "#B9AE9A");
        void Col(double x, string label, string src, string fmt) { t.T(x, 238, 136, 13, "#5E5548", Serif, null, label, "Center", italic: true); t.T(x, 256, 136, 30, "#2B2620", Serif, src, fmt, "Center"); }
        Col(28, "Processor", "cpu.load", "{0:F0}%"); Col(172, "Graphics", "gpu.load", "{0:F0}%"); Col(316, "Memory", "ram.load", "{0:F0}%");
        yield return t;

        t = Make("Sunset", false, "#2A1245");
        t.Fade(0, 0, 320, 250, "#2A1245", "#C2446A"); t.Fade(0, 250, 320, 110, "#C2446A", "#F79A4B");
        t.Box(100, 236, 120, 120, "#FFD58A", 60);
        t.Box(0, 330, 320, 150, "#1C0D30"); t.Box(-0, 322, 130, 40, "#1C0D30", 20); t.Box(180, 316, 140, 40, "#1C0D30", 20);
        t.T(0, 48, 320, 88, "#FFFFFF", Light, "clock", "HH:mm", "Center", shadow: true);
        t.T(0, 164, 320, 18, "#FFE9DC", Ui, "clock", "dddd, d MMMM", "Center", shadow: true);
        void Low(double x, string label, string src) { t.T(x, 384, 96, 30, "#FFFFFF", Light, src, "{0:F0}%", "Center"); t.T(x, 428, 96, 13, "#D9B8D0", Ui, null, label, "Center"); }
        Low(16, "CPU", "cpu.load"); Low(112, "GPU", "gpu.load"); Low(208, "Memory", "ram.load");
        yield return t;

        t = Make("World Clock", true, "#0B1B2B");
        t.T(24, 22, 300, 15, "#8FB3CC", Bahn, null, "Here");
        t.T(24, 38, 300, 92, "#FFFFFF", Bahn, "clock", "HH:mm");
        t.T(296, 100, 160, 16, "#8FB3CC", Bahn, "clock", "ddd, d MMM", "Right");
        void City(double x, string name, string zone, string color)
        {
            t.Box(x, 176, 138, 120, "#12293F", 10); t.Box(x, 176, 138, 5, color);
            t.T(x + 12, 194, 120, 15, "#A9C7DB", Bahn, null, name); t.T(x + 12, 216, 124, 38, "#FFFFFF", Bahn, "clock", "HH:mm", zone: zone); t.T(x + 12, 266, 120, 13, "#A9C7DB", Bahn, "clock", "dddd", zone: zone);
        }
        City(24, "London", "GMT Standard Time", "#FFC857"); City(171, "New York", "Eastern Standard Time", "#4FD1C5"); City(318, "Tokyo", "Tokyo Standard Time", "#FF7A90");
        yield return t;

        t = Make("Weather", false, "#174A7C");
        t.Fade(0, 0, 320, 480, "#123C69", "#3B7FB0");
        t.T(24, 22, 272, 20, "#FFFFFF", Ui, "weather.city", "{0}", "Center"); t.T(0, 50, 320, 14, "#D6E8F5", Ui, "clock", "HH:mm · dddd", "Center");
        t.T(10, 84, 310, 120, "#FFFFFF", Light, "weather.temp", "{0:F0}°", "Center");
        t.T(0, 250, 320, 20, "#FFFFFF", Ui, "weather.desc", "{0}", "Center");
        t.Box(20, 306, 280, 150, "#0D2E50", 16, opacity: 0.75);
        void Wx(double x, double y, string label, string src, string fmt) { t.T(x, y, 126, 13, "#C3DCEE", Ui, null, label); t.T(x, y + 17, 126, 24, "#FFFFFF", Ui, src, fmt); }
        Wx(38, 320, "High", "weather.hi", "{0:F0}°"); Wx(174, 320, "Low", "weather.lo", "{0:F0}°"); Wx(38, 386, "Feels like", "weather.feels", "{0:F0}°"); Wx(174, 386, "Wind", "weather.wind", "{0:F0} km/h");
        yield return t;

        t = Make("Focus", false, "#1B2A23");
        t.T(0, 30, 320, 24, "#DCE8DF", Serif, "clock", "HH:mm", "Center");
        t.Dial(35, 90, 250, 16, "timer.pct", "#F2B880", "#2B4036");
        t.T(35, 172, 250, 60, "#FFFFFF", Serif, "timer.text", "{0}", "Center"); t.T(35, 254, 250, 14, "#A9C2B2", Ui, "timer.phase", "{0}", "Center");
        t.T(20, 380, 280, 15, "#A9C2B2", Serif, null, "Start or pause from the tray icon", "Center", italic: true);
        t.T(0, 416, 320, 18, "#DCE8DF", Serif, "clock", "dddd, d MMMM", "Center");
        yield return t;

        t = Make("Vinyl", false, "#7A2E1D");
        t.Fade(0, 0, 320, 480, "#8C3A24", "#4A1A12");
        t.Box(24, 24, 272, 272, "#141414", 136); foreach (var d in new[] { 248, 220, 192, 164 }) t.Box(160 - d / 2.0, 160 - d / 2.0, d, d, "#141414", d / 2.0, "#2E2E2E");
        t.Dial(30, 30, 260, 5, "media.pct", "#F6C667", "#262626");
        t.Widgets.Add(new Widget { Type = "image", X = 112, Y = 112, W = 96, H = 96, Source = "%APPDATA%\\BetterTurmo\\nowplaying.img", Color2 = "#262626", Name = "Album art" });
        t.Box(154, 154, 12, 12, "#141414", 6, "#F6C667");
        t.T(16, 316, 288, 21, "#FFFFFF", Ui, "media.title", "{0}", "Center", true); t.T(16, 352, 288, 16, "#F3D3BF", Ui, "media.artist", "{0}", "Center");
        t.T(24, 422, 150, 14, "#F3D3BF", Ui, "media.pos", "{0}"); t.T(150, 412, 146, 24, "#FFFFFF", Ui, "clock", "HH:mm", "Right");
        yield return t;

        t = Make("Synthwave", true, "#120A2A");
        t.Fade(0, 0, 480, 190, "#120A2A", "#6A1B7A");
        t.Fade(0, 190, 480, 130, "#1A0B33", "#07030F");
        t.Box(176, 62, 128, 128, "#FF5E9C", 64); foreach (var (y, h, half) in new[] { (128, 3, 64), (142, 4, 62), (157, 6, 56), (173, 8, 44) }) t.Box(240 - half, y, half * 2, h, "#5F1A72");   // stripes no wider than the sun there
        t.Box(0, 190, 480, 130, "#12071F"); t.Box(0, 189, 480, 2, "#22E6FF");
        foreach (var y in new[] { 196, 203, 256, 304 }) t.Box(0, y, 480, 1, "#5B2A86");
        t.T(0, 0, 480, 58, "#FFFFFF", Bahn, "clock", "HH:mm", "Center", true, shadow: true);
        void Neon(double x, string label, string src, string color) { t.T(x, 208, 140, 40, color, Bahn, src, "{0:F0}%", "Center", true); t.Bar(x + 10, 264, 120, 8, src, color, "#2D1547", 4); t.T(x, 280, 140, 14, "#E3D2FF", Bahn, null, label, "Center"); }
        Neon(16, "CPU", "cpu.load", "#22E6FF"); Neon(170, "GPU", "gpu.load", "#FF7DB4"); Neon(324, "MEMORY", "ram.load", "#FFD166");
        yield return t;

        t = Make("Terminal", true, "#020A04");
        const string G = "#4DFF7C", GD = "#2FA853";
        t.T(18, 14, 300, 15, GD, Mono, null, "C:\\> status"); t.T(262, 14, 200, 15, G, Mono, "clock", "HH:mm:ss", "Right");
        void Line(double y, string label, string src, string fmt, bool bar = true) { t.T(18, y, 90, 18, G, Mono, null, label); if (bar) t.Bar(112, y + 5, 236, 13, src, G, "#0C2A14"); t.T(352, y, 110, 18, G, Mono, src, fmt, "Right"); }
        Line(52, "cpu", "cpu.load", "{0:F0}%"); Line(84, "gpu", "gpu.load", "{0:F0}%"); Line(116, "memory", "ram.load", "{0:F0}%"); Line(148, "disk c", "disk.c", "{0:F0}%");
        t.Box(18, 184, 444, 1, "#14532A");
        t.T(18, 198, 210, 18, G, Mono, "net.down", "down {0:F1} MB/s"); t.T(240, 198, 222, 18, G, Mono, "net.up", "up {0:F1} MB/s", "Right");
        t.Plot(18, 230, 444, 48, "net.down", G, "#04140A", 0, 0);
        t.T(18, 288, 330, 15, GD, Mono, "clock", "\"C:\\\\> date  \"yyyy-MM-dd\" _\"");
        yield return t;

        t = Make("Blueprint", false, "#0F3D73");
        for (int x = 20; x < 320; x += 20) t.Box(x, 0, 1, 480, x % 100 == 0 ? "#2A5C96" : "#17487F");
        for (int y = 20; y < 480; y += 20) t.Box(0, y, 320, 1, y % 100 == 0 ? "#2A5C96" : "#17487F");
        t.Widgets.Add(new Widget { Type = "brackets", X = 10, Y = 10, W = 300, H = 460, Color = "#FFFFFF", Thickness = 16, BorderWidth = 1.5 });
        t.T(24, 22, 272, 58, "#FFFFFF", Mono, "clock", "HH:mm", "Center"); t.T(24, 96, 272, 14, "#CFE3FA", Mono, "clock", "yyyy-MM-dd", "Center");
        void Part(double y, string no, string label, string src, string side, string sideFmt)
        {
            t.Box(24, y, 272, 100, "#0F3D73", 0, "#CFE3FA"); t.T(34, y + 8, 170, 13, "#CFE3FA", Mono, null, no + "  " + label);
            t.T(34, y + 28, 130, 36, "#FFFFFF", Mono, src, "{0:F0}%"); t.T(170, y + 42, 116, 15, "#CFE3FA", Mono, side, sideFmt, "Right"); t.Bar(34, y + 80, 252, 8, src, "#FFFFFF", "#2A5C96");
        }
        Part(128, "A1", "PROCESSOR", "cpu.load", "cpu.temp", "{0:F0} °C"); Part(238, "A2", "GRAPHICS", "gpu.load", "gpu.temp", "{0:F0} °C"); Part(348, "A3", "MEMORY", "ram.load", "ram.used", "{0:F1} GB");
        yield return t;

        t = Make("Gauges", true, "#0A0A0C");
        void Gauge(double x, double y, double d, string label, string src, string sub, string subFmt, double big)
        {
            t.Box(x, y, d, d, "#1B1C20", d / 2, "#4A4C54"); t.Dial(x + 8, y + 8, d - 16, d > 180 ? 14 : 10, src, "#F2F2F2", "#2E3036", 80, 95);
            double c = y + d / 2; t.T(x, c - big * 0.8, d, big, "#FFFFFF", Bahn, src, "{0:F0}", "Center", true); t.T(x, c + big * 0.36, d, 13, "#B4B6BE", Bahn, null, label, "Center");
            t.T(x, c + big * 0.36 + 15, d, 13, "#7CC7FF", Bahn, sub, subFmt, "Center", true);
        }
        Gauge(6, 92, 140, "GPU %", "gpu.load", "gpu.temp", "{0:F0}°C", 36); Gauge(334, 92, 140, "MEMORY %", "ram.load", "ram.used", "{0:F1} GB", 36); Gauge(136, 46, 208, "CPU %", "cpu.load", "cpu.clock", "{0:F0} MHz", 62);
        t.T(16, 12, 200, 24, "#FFFFFF", Bahn, "clock", "HH:mm", bold: true); t.T(264, 16, 200, 15, "#B4B6BE", Bahn, "clock", "ddd, d MMM", "Right");
        t.T(16, 286, 200, 14, "#B4B6BE", Bahn, "net.down", "↓ {0:F1} MB/s"); t.T(264, 286, 200, 14, "#B4B6BE", Bahn, "net.up", "↑ {0:F1} MB/s", "Right");
        yield return t;

        t = Make("Pastel", false, "#FBF7FF");
        t.T(20, 16, 280, 60, "#4A3F6B", Ui, "clock", "HH:mm", bold: true); t.T(22, 100, 280, 16, "#6F6391", Ui, "clock", "dddd, d MMMM");
        void Tile(double x, double y, string label, string src, string fmt, string back, string ink, string strong) { t.Box(x, y, 134, 152, back, 22); t.T(x + 16, y + 14, 110, 15, ink, Ui, null, label); t.T(x + 16, y + 44, 114, 40, ink, Ui, src, fmt, bold: true); t.Bar(x + 16, y + 122, 102, 10, src, strong, "#FFFFFF", 5); }
        Tile(20, 140, "CPU", "cpu.load", "{0:F0}%", "#D9ECFF", "#1F4E79", "#4C93D6"); Tile(166, 140, "GPU", "gpu.load", "{0:F0}%", "#FFE0D6", "#7D3521", "#E57B59");
        Tile(20, 304, "Memory", "ram.load", "{0:F0}%", "#D8F3DF", "#205C35", "#4FAE70"); Tile(166, 304, "Disk C:", "disk.c", "{0:F0}%", "#EBDDFF", "#4F2F86", "#9468D6");
        yield return t;

        t = Make("Handheld", true, "#9BBC0F");
        const string D1 = "#0F380F", D2 = "#306230", D3 = "#8BAC0F";
        t.Box(12, 12, 456, 296, "#9BBC0F", 0, D1); t.Box(16, 16, 448, 288, "#9BBC0F", 0, D1);
        t.T(30, 26, 260, 52, D1, Mono, "clock", "HH:mm", bold: true); t.T(270, 46, 180, 18, D1, Mono, "clock", "dd/MM/yy", "Right", true);
        t.Box(30, 98, 420, 3, D1);
        void Stat(double y, string label, string src)
        {
            t.T(30, y, 70, 24, D1, Mono, null, label, bold: true); t.Bar(104, y + 4, 260, 22, src, D2, D3);
            for (int i = 1; i < 10; i++) t.Box(104 + i * 26 - 2, y + 4, 3, 22, "#9BBC0F");   // cuts the bar into blocks
            t.T(366, y, 84, 24, D1, Mono, src, "{0:F0}", "Right", true);
        }
        Stat(116, "CPU", "cpu.load"); Stat(164, "GPU", "gpu.load"); Stat(212, "RAM", "ram.load");
        t.Widgets.Add(new Widget { Type = "heart", X = 30, Y = 262, W = 22, H = 22, Color = D1 }); t.T(62, 262, 240, 18, D1, Mono, "gpu.temp", "GPU {0:F0}°C", bold: true); t.T(250, 262, 200, 18, D1, Mono, "disk.c", "DISK {0:F0}%", "Right", true);
        yield return t;

        t = Make("Aurora", false, "#061420");
        t.Fade(0, 0, 320, 150, "#061420", "#0F5A55"); t.Fade(0, 150, 320, 120, "#0F5A55", "#2B3F77"); t.Fade(0, 270, 320, 210, "#2B3F77", "#061420");
        t.T(0, 20, 320, 66, "#FFFFFF", Light, "clock", "HH:mm", "Center", shadow: true); t.T(0, 108, 320, 15, "#D5F5EC", Ui, "clock", "dddd, d MMMM", "Center", shadow: true);
        void Wave(double y, string label, string src, string color) { t.Box(16, y, 288, 98, "#04101A", 14, opacity: 0.6); t.Plot(16, y + 34, 288, 62, src, color, "", 14); t.T(30, y + 10, 140, 15, "#E8F6F4", Ui, null, label); t.T(170, y + 5, 120, 22, "#FFFFFF", Ui, src, "{0:F0}%", "Right", true); }
        Wave(148, "CPU", "cpu.load", "#5CF2B8"); Wave(256, "GPU", "gpu.load", "#7CC7FF"); Wave(364, "Memory", "ram.load", "#C9A2FF");
        yield return t;

        t = Make("Equalizer", true, "#0B0B12");
        string[] hues = { "#FF4D6D", "#FF6B4A", "#FF8F3A", "#FFB52E", "#F4D93B", "#B9E04A", "#6FDD6A", "#3DD69A", "#2CCBC5", "#33B3E8", "#4C95FF", "#6E7BFF", "#9169FF", "#B45CFF", "#DB55F0", "#FF52B8" };
        for (int i = 0; i < 16; i++) t.Bar(20 + i * 27.7, 76, 22, 180, "cpu.core" + (i + 1), hues[i], "#1A1B28", 4, true);
        t.T(20, 14, 200, 36, "#FFFFFF", Bahn, "clock", "HH:mm", bold: true); t.T(230, 14, 230, 36, "#FFFFFF", Bahn, "cpu.load", "CPU {0:F0}%", "Right", true);
        t.T(20, 276, 140, 18, "#C5C7D6", Bahn, "gpu.load", "GPU {0:F0}%"); t.T(170, 276, 140, 18, "#C5C7D6", Bahn, "ram.load", "RAM {0:F0}%", "Center"); t.T(300, 276, 160, 18, "#C5C7D6", Bahn, "net.down", "↓ {0:F1} MB/s", "Right");
        yield return t;
    }
}
