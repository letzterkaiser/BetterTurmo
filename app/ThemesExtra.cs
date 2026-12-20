namespace BetterTurmo;

public static partial class Themes
{
    // Mirrors the CM Dashboard console look: black, classified banner, Moscow/UTC clocks, bracketed form panels.
    // Colour rule from the Dashboard: colour means status only. Values are neutral, amber/red appear at thresholds, and the green/cyan
    // lines are live data traces. Nothing is smaller than 11 px (the screen is ~165 ppi, about iPhone density).
    // wide = 480x320 landscape (2x2 panels) instead of 320x480 portrait (a column of four).
    public static Theme ConsoleTheme(bool wide = false)
    {
        const string F = "JetBrainsMono NF, Consolas", GREEN = "#00FF88", CYAN = "#00D4FF", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        int W = wide ? 480 : 320, H = wide ? 320 : 480;
        var t = new Theme { Name = wide ? "Console Landscape" : "Console", Width = W, Height = H, Background = "#050505" };
        void Txt(double x, double y, double w, string text, double size, string color, bool bold = false, string align = "Left", double spacing = 0) =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Text = text, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Spacing = spacing });
        void Val(double x, double y, double w, string src, string fmt, double size, string color, bool bold = false, string align = "Left", double warn = 0, double crit = 0) =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Source = src, Format = fmt, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Warn = warn, Crit = crit });
        void Clk(double x, double y, double w, string fmt, double size, string color, string zone = "", bool bold = false, string align = "Left") =>
            t.Widgets.Add(new Widget { Type = "clock", X = x, Y = y, W = w, H = size * 1.4, Format = fmt, Zone = zone, Font = F, FontSize = size, Color = color, Bold = bold, Align = align });
        void Graph(double x, double y, double w, double h, string src, double max, string color, double warn = 0, double crit = 0) =>
            t.Widgets.Add(new Widget { Type = "graph", X = x, Y = y, W = w, H = h, Source = src, Max = max, Color = color, Color2 = "", Warn = warn, Crit = crit });

        // Classified banner (the signature)
        t.Widgets.Add(new Widget { Type = "rect", X = 0, Y = 0, W = W, H = 20, Color = "#190606", BorderColor = "#661616", Radius = 0 });
        // No letter-spacing here: in a monospace font each spacer is a full cell wide, which wraps the text at this size.
        Txt(8, 3, W * 0.62, "СОВЕРШЕННО СЕКРЕТНО", 11, "#FF2A2A", true);
        Txt(8, 3, W - 16, "ЭКЗ. № 1", 11, "#FF2A2A", true, "Right");

        // MSK + UTC clocks
        Txt(16, 30, 40, "MSK", 11, MUTED, spacing: 1);
        Clk(52, 22, 200, "HH:mm:ss", 26, TEXT, "Russian Standard Time", true);
        Txt(16, 60, 40, "UTC", 11, MUTED, spacing: 1);
        Clk(52, 56, 200, "HH:mm:ss", 16, TEXT, "UTC");
        Clk(W - 176, 30, 160, "dd.MM.yyyy", 11, MUTED, align: "Right");

        // Panel frame: border, top rule, corner brackets, title. The form code sits under the title (or top right for NETWORK).
        void Frame(double x, double y, double w, double h, string code, string ru, string en, bool codeRight = false)
        {
            t.Widgets.Add(new Widget { Type = "rect", X = x, Y = y, W = w, H = h, Color = "#0A0A0A", BorderColor = "#1F1F1F", Radius = 0 });
            t.Widgets.Add(new Widget { Type = "rect", X = x, Y = y, W = w, H = 2, Color = "#303030", Radius = 0 });
            t.Widgets.Add(new Widget { Type = "brackets", X = x, Y = y, W = w, H = h, Color = MUTED, Thickness = 6, BorderWidth = 1.2 });
            Txt(x + 10, y + 6, w * 0.5, en, 12, TEXT, true, spacing: 1);
            if (codeRight) Txt(x + 10, y + 7, w - 20, $"[{code}] {ru}", 11, MUTED, align: "Right");
            else Txt(x + 10, y + 23, w * 0.6, $"[{code}] {ru}", 11, MUTED);
        }

        // Left column: title, form code, optional details. Right column: load % (big) with a second figure under it. Load graph at the bottom.
        void Dual(double x, double y, double w, double h, string code, string ru, string en,
                  string loadSrc, double loadWarn, double loadCrit,
                  string sideSrc, string sideFmt, double sideWarn, double sideCrit,
                  string d1Src, string d1Fmt, string d2Src, string d2Fmt)
        {
            Frame(x, y, w, h, code, ru, en);
            Val(x, y + 4, w - 10, loadSrc, "{0:F0}%", 22, TEXT, true, "Right", loadWarn, loadCrit);
            Val(x, y + 31, w - 10, sideSrc, sideFmt, 14, TEXT, true, "Right", sideWarn, sideCrit);
            bool detail = d1Src != null;
            if (d1Src != null) Val(x + 10, y + 40, d2Src != null ? 84 : w * 0.62, d1Src, d1Fmt, 11, MUTED);
            if (d2Src != null) Val(x + 96, y + 40, 70, d2Src, d2Fmt, 11, MUTED);
            double gy = detail ? y + 58 : y + 42;
            Graph(x + 10, gy, w - 20, y + h - 7 - gy, loadSrc, 100, GREEN, loadWarn, loadCrit);
        }

        // Download and upload with the same weight: one column each, own value and own auto-scaling graph.
        void Network(double x, double y, double w, double h, string code, string ru)
        {
            Frame(x, y, w, h, code, ru, "NETWORK", true);
            double colW = (w - 30) / 2, gy = y + 62;
            for (int c = 0; c < 2; c++)
            {
                double cx = x + 10 + c * (colW + 10); string src = c == 0 ? "net.down" : "net.up";
                Txt(cx, y + 24, colW, c == 0 ? "↓ DOWNLOAD" : "↑ UPLOAD", 11, MUTED, true);
                Val(cx, y + 38, colW, src, "{0:F1} MB/s", 15, c == 0 ? GREEN : CYAN, true);
                Graph(cx, gy, colW, y + h - 7 - gy, src, 0, c == 0 ? GREEN : CYAN);   // Max 0 = automatic range
            }
        }

        // Slots in order: CPU, GPU, MEMORY, NETWORK. Portrait = one column of different heights, landscape = 2x2.
        (double x, double y, double w, double h) Slot(int i)
        {
            if (wide) return (i % 2 == 0 ? 16 : 242, i < 2 ? 80 : 194, 222, 108);
            double[] ys = { 80, 164, 268, 366 }, hs = { 80, 100, 94, 100 };
            return (16, ys[i], 288, hs[i]);
        }
        var s0 = Slot(0); Dual(s0.x, s0.y, s0.w, s0.h, "F-01", "ПРОЦЕССОР", "CPU", "cpu.load", 70, 90, "cpu.temp", "{0:F0}°C", 80, 90, null, null, null, null);
        var s1 = Slot(1); Dual(s1.x, s1.y, s1.w, s1.h, "F-02", "ВИДЕОКАРТА", "GPU", "gpu.load", 80, 95, "gpu.temp", "{0:F0}°C", 75, 85, "gpu.vram", "VRAM {0:F0}%", "gpu.power", "{0:F0} W");
        var s2 = Slot(2); Dual(s2.x, s2.y, s2.w, s2.h, "F-03", "ПАМЯТЬ", "MEMORY", "ram.load", 80, 92, "ram.used", "{0:F1} GB", 0, 0, "ram.total", "OF {0:F1} GB TOTAL", null, null);
        var s3 = Slot(3); Network(s3.x, s3.y, s3.w, s3.h, "F-04", "СЕТЬ");
        return t;
    }

    // Live racing dash (480x320) fed by SimHub (race.* sensors). Built for the slow USB link (~250 KB/s): the only things that move are the
    // shift-light segments, the gear, the speed digits, the pedal bars and the lap time, so each frame changes small areas.
    // Palette and rules as Console: status colours only (amber/red on thresholds), nothing under 11 px.
    public static Theme RaceDash()
    {
        const string F = "JetBrainsMono NF, Consolas", GREEN = "#00FF88", AMBER = "#FFB300", RED = "#FF2A2A", CYAN = "#00D4FF", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Race Dash", Width = 480, Height = 320, Background = "#050505" };
        void Txt(double x, double y, double w, string text, double size, string color, bool bold = false, string align = "Left") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Text = text, Font = F, FontSize = size, Color = color, Bold = bold, Align = align });
        void Val(double x, double y, double w, string src, string fmt, double size, string color, bool bold = false, string align = "Left", double warn = 0, double crit = 0, string name = "") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Source = src, Format = fmt, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Warn = warn, Crit = crit, Name = name });
        void Panel(double x, double y, double w, double h)
        {
            t.Widgets.Add(new Widget { Type = "rect", X = x, Y = y, W = w, H = h, Color = "#0A0A0A", BorderColor = "#1F1F1F", Radius = 0 });
            t.Widgets.Add(new Widget { Type = "rect", X = x, Y = y, W = w, H = 2, Color = "#303030", Radius = 0 });
            t.Widgets.Add(new Widget { Type = "brackets", X = x, Y = y, W = w, H = h, Color = MUTED, Thickness = 6, BorderWidth = 1.2 });
        }

        // Shift light: 20 segments, each fully on once RPM reaches its share of max RPM (a bar whose range is one 5% step).
        for (int i = 0; i < 20; i++)
        {
            string on = i < 12 ? GREEN : i < 17 ? AMBER : RED, off = i < 12 ? "#0D2A1C" : i < 17 ? "#2B2205" : "#2B0B0B";
            t.Widgets.Add(new Widget { Type = "bar", X = 16 + i * 22.4, Y = 8, W = 20, H = 20, Source = "race.rpm.pct", Min = i * 5, Max = i * 5 + 0.01, Color = on, Color2 = off, Radius = 2, Name = "Shift light " + (i + 1) });
        }
        Val(16, 32, 448, "race.rpm10", "{0:F0} RPM", 11, MUTED, false, "Right");   // rounded to 10: fewer redraws

        Txt(16, 50, 60, "GEAR", 11, MUTED);
        Val(16, 60, 150, "race.gear", "{0}", 120, TEXT, true, "Center", name: "Gear");
        Txt(176, 50, 80, "SPEED", 11, MUTED);
        Val(170, 64, 196, "race.speed", "{0:F0}", 70, TEXT, true, "Right", name: "Speed");   // 70 px: about a third fewer changing pixels than 84
        Txt(170, 148, 196, "km/h", 14, MUTED, false, "Right");

        // Pedals: throttle green, brake cyan (data traces, labelled; red is kept for warnings)
        t.Widgets.Add(new Widget { Type = "bar", X = 380, Y = 52, W = 30, H = 112, Source = "race.throttle", Vertical = true, Color = GREEN, Color2 = "#161616", Radius = 3, Name = "Throttle" });
        t.Widgets.Add(new Widget { Type = "bar", X = 424, Y = 52, W = 30, H = 112, Source = "race.brake", Vertical = true, Color = CYAN, Color2 = "#161616", Radius = 3, Name = "Brake" });
        Txt(375, 168, 40, "THR", 11, MUTED, false, "Center"); Txt(419, 168, 40, "BRK", 11, MUTED, false, "Center");

        // Laps
        Panel(16, 196, 222, 118);
        Val(26, 202, 70, "race.lap", "LAP {0:F0}", 12, TEXT, true);
        Val(94, 202, 60, "race.laps.total", "/ {0:F0}", 12, MUTED);
        Val(16, 202, 212, "race.cars", "/ {0:F0}", 12, MUTED, false, "Right");
        Val(16, 202, 178, "race.position", "P{0:F0}", 12, TEXT, true, "Right");
        Val(26, 220, 202, "race.lap.current", "{0}", 34, TEXT, true, name: "Current lap");
        Txt(26, 274, 50, "LAST", 11, MUTED); Val(76, 271, 152, "race.lap.last", "{0}", 15, TEXT, true);
        Txt(26, 292, 50, "BEST", 11, MUTED); Val(76, 289, 152, "race.lap.best", "{0}", 15, TEXT, true);

        // Fuel and tyres
        Panel(246, 196, 218, 118);
        Txt(256, 202, 60, "FUEL", 11, MUTED);
        Val(246, 200, 208, "race.fuel.pct", "{0:F0}%", 14, TEXT, true, "Right");
        t.Widgets.Add(new Widget { Type = "bar", X = 256, Y = 222, W = 198, H = 10, Source = "race.fuel.pct", Color = GREEN, Color2 = "#161616", Radius = 5, Name = "Fuel" });
        Val(256, 236, 198, "race.fuel", "{0:F1} L", 11, MUTED);
        Txt(256, 256, 198, "TYRES °C", 11, MUTED);
        var tyres = new[] { ("FL", "race.tyre.fl"), ("FR", "race.tyre.fr"), ("RL", "race.tyre.rl"), ("RR", "race.tyre.rr") };
        for (int i = 0; i < 4; i++)
        {
            double cx = 256 + (i % 2) * 104, cy = 272 + (i / 2) * 20;
            Txt(cx, cy + 3, 26, tyres[i].Item1, 11, MUTED);
            Val(cx + 28, cy, 70, tyres[i].Item2, "{0:F0}°", 15, TEXT, true, "Left", 105, 120);
        }
        return t;
    }

    // Truck navigation dash (480x320) for ETS2 / ATS, fed by SimHub (nav.* / truck.* sensors). The game's own map stays on the monitor;
    // this shows what you glance for: where to, how far, how long, the speed limit and whether you are over it, cruise, next rest stop, range.
    // Everything here changes slowly (km, minutes), so only the speed digits and the over-limit figure redraw often.
    public static Theme TruckNav()
    {
        const string F = "JetBrainsMono NF, Consolas", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Truck Nav", Width = 480, Height = 320, Background = "#050505" };
        void Txt(double x, double y, double w, string text, double size, string color, bool bold = false, string align = "Left") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Text = text, Font = F, FontSize = size, Color = color, Bold = bold, Align = align });
        void Val(double x, double y, double w, string src, string fmt, double size, string color, bool bold = false, string align = "Left", double warn = 0, double crit = 0, string name = "") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Source = src, Format = fmt, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Warn = warn, Crit = crit, Name = name });
        void Rule(double y) => t.Widgets.Add(new Widget { Type = "rect", X = 16, Y = y, W = 448, H = 1, Color = "#1F1F1F", Radius = 0 });

        // Destination and in-game clock
        Val(16, 8, 340, "truck.dest", "{0}", 20, TEXT, true, name: "Destination");
        Val(356, 8, 108, "truck.clock", "{0}", 20, TEXT, true, "Right", name: "In-game clock");
        Val(16, 36, 448, "truck.company", "{0}", 14, MUTED);
        Rule(62);

        // Route left
        Txt(16, 68, 200, "ROUTE LEFT", 11, MUTED);
        Val(16, 82, 270, "nav.dist", "{0}", 54, TEXT, true, name: "Route distance");
        Txt(300, 68, 164, "TIME LEFT", 11, MUTED, false, "Right");
        Val(300, 94, 164, "nav.time", "{0}", 34, TEXT, true, "Right", name: "Route time");
        Rule(156);

        // Speed, speed-limit sign, and how far over/under the limit you are (amber from 1 over, red from 8 over)
        Txt(16, 162, 100, "SPEED", 11, MUTED);
        Val(16, 172, 140, "race.speed", "{0:F0}", 76, TEXT, true, name: "Speed");
        Txt(158, 224, 50, "km/h", 14, MUTED);
        t.Widgets.Add(new Widget { Type = "rect", X = 222, Y = 168, W = 96, H = 96, Color = "#F2F2F2", BorderColor = "#E02020", BorderWidth = 9, Radius = 48, Name = "Speed limit sign" });
        Val(222, 190, 96, "nav.limit", "{0}", 40, "#111111", true, "Center", name: "Speed limit");
        Val(206, 272, 128, "nav.over", "{0:+0;-0;0} km/h", 14, MUTED, true, "Center", 1, 8, "Over the limit");

        // Cruise, rest, range
        Txt(346, 162, 118, "CRUISE", 11, MUTED);
        Val(346, 176, 118, "truck.cruise", "{0:0;-0;'off'}", 22, TEXT, true, name: "Cruise control");
        Txt(346, 214, 118, "REST IN", 11, MUTED);
        Val(346, 228, 118, "truck.rest", "{0}", 22, TEXT, true, name: "Next rest stop");
        Txt(346, 266, 118, "FUEL RANGE", 11, MUTED);
        Val(346, 280, 118, "truck.range", "{0:F0} km", 22, TEXT, true, name: "Fuel range");
        return t;
    }

    // SimHub's own "Truck Route Advisor" dash (map, speed limit, ETA...) mirrored from SimHub's web server, with a trip strip underneath.
    // {port} is replaced by the SimHub port from Settings. The first time, SimHub offers to download the ETS2 map: open the same address in a browser once.
    public static Theme RouteAdvisor()
    {
        const string F = "JetBrainsMono NF, Consolas", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Route Advisor", Width = 480, Height = 320, Background = "#050505" };
        t.Widgets.Add(new Widget { Type = "web", X = 0, Y = 0, W = 480, H = 270, Text = "http://127.0.0.1:{port}/Dash?v=1#SimHub - Truck Route Advisor", Color2 = "#000000", Name = "SimHub Truck Route Advisor" });
        t.Widgets.Add(new Widget { Type = "rect", X = 0, Y = 270, W = 480, H = 1, Color = "#303030", Radius = 0 });
        var cells = new[] { ("ROUTE", "nav.dist"), ("TIME LEFT", "nav.time"), ("REST IN", "truck.rest"), ("FUEL RANGE", "truck.range") };
        for (int i = 0; i < cells.Length; i++)
        {
            double x = 12 + i * 118;
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = 274, W = 112, H = 15, Text = cells[i].Item1, Font = F, FontSize = 11, Color = MUTED });
            bool num = cells[i].Item2 == "truck.range";
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = 288, W = 112, H = 26, Source = cells[i].Item2, Format = num ? "{0:F0} km" : "{0}", Font = F, FontSize = 18, Bold = true, Color = TEXT });
        }
        return t;
    }

    // Minecraft live map: JourneyMap's web map mirrored from the game PC ({jmport} = Settings.JourneyMapPort), with position, dimension, biome and time below.
    public static Theme MinecraftMap()
    {
        const string F = "JetBrainsMono NF, Consolas", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Minecraft Map", Width = 480, Height = 320, Background = "#050505" };
        t.Widgets.Add(new Widget { Type = "web", X = 0, Y = 0, W = 480, H = 270, Text = "http://127.0.0.1:{jmport}/", Color2 = "#000000", Name = "JourneyMap live map",
            // JourneyMap's web page has no zoom setting: press its own "+" button after the page has drawn (the map keeps following the player),
            // then Zoom 2 crops to the page centre, because the map's own maximum zoom is still too far out for this screen.
            Zoom = 2,
            // The page's Follow button (id "center") starts switched off; one click makes the map follow the player. Its "Follow mode enabled" popup is hidden.
            Format = "setTimeout(()=>{var s=document.createElement('style');s.textContent='.notices,.toast{display:none!important}';document.head.appendChild(s);for(let i=0;i<3;i++)document.querySelector('.leaflet-control-zoom-in')?.click();document.getElementById('center')?.click()},3000)" });
        t.Widgets.Add(new Widget { Type = "rect", X = 0, Y = 270, W = 480, H = 1, Color = "#303030", Radius = 0 });
        var cells = new[] { ("X  Y  Z", "mc.pos", 12.0, 170.0, 16.0), ("DIMENSION", "mc.dim", 186.0, 100.0, 16.0), ("BIOME", "mc.biome", 290.0, 128.0, 14.0), ("TIME", "mc.clock", 422.0, 56.0, 16.0) };
        foreach (var (label, src, x, w, size) in cells)
        {
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = 274, W = w, H = 15, Text = label, Font = F, FontSize = 11, Color = MUTED });
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = 290, W = w, H = size * 1.4, Source = src, Format = "{0}", Font = F, FontSize = size, Bold = true, Color = TEXT });
        }
        return t;
    }

    // BetterQuesting progress (480x320) from the Ekran Bridge mod: overall count and bar, rewards waiting to be claimed (amber = needs you),
    // the chapters being worked on, and the next quests that can be done now. Chapter names come from the pack, so rows are one line each.
    public static Theme MinecraftQuests()
    {
        const string F = "JetBrainsMono NF, Consolas", GREEN = "#00FF88", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Minecraft Quests", Width = 480, Height = 320, Background = "#050505" };
        void Txt(double x, double y, double w, string text, double size, string color, bool bold = false, string align = "Left") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Text = text, Font = F, FontSize = size, Color = color, Bold = bold, Align = align });
        void Val(double x, double y, double w, string src, string fmt, double size, string color, bool bold = false, string align = "Left", double warn = 0, double crit = 0, string name = "") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Source = src, Format = fmt, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Warn = warn, Crit = crit, Name = name });
        void Bar(double x, double y, double w, double h, string src) =>
            t.Widgets.Add(new Widget { Type = "bar", X = x, Y = y, W = w, H = h, Source = src, Color = GREEN, Color2 = "#161616", Radius = h / 2 });

        Txt(16, 10, 200, "QUESTS DONE", 11, MUTED);
        Val(16, 24, 290, "quest.summary", "{0}", 38, TEXT, true, name: "Quests done");
        Txt(300, 10, 164, "TO CLAIM", 11, MUTED, false, "Right");
        Val(300, 24, 164, "quest.unclaimed", "{0:F0}", 38, TEXT, true, "Right", 1, 0, "Rewards to claim");   // amber from 1: rewards are waiting
        Bar(16, 74, 448, 10, "quest.pct");

        Txt(16, 96, 300, "CHAPTERS IN PROGRESS", 11, MUTED);
        for (int i = 1; i <= QuestSource.Chapters; i++)
        {
            double y = 114 + (i - 1) * 28;
            Val(16, y, 330, $"quest.ch{i}.name", "{0}", 15, TEXT, true);
            Val(350, y, 114, $"quest.ch{i}.prog", "{0}", 15, MUTED, false, "Right");
            Bar(16, y + 21, 448, 3, $"quest.ch{i}.pct");
        }

        t.Widgets.Add(new Widget { Type = "rect", X = 16, Y = 232, W = 448, H = 1, Color = "#1F1F1F", Radius = 0 });
        Txt(16, 240, 300, "NEXT UP", 11, MUTED);
        for (int i = 1; i <= QuestSource.Next; i++) Val(16, 256 + (i - 1) * 20, 448, $"quest.next{i}", "{0}", 14, TEXT);
        return t;
    }

    // Song, artist, progress and album art from Windows' media controls, plus the clock. Titles are clipped to 24 characters by the source so they stay on one line.
    public static Theme NowPlaying()
    {
        const string F = "JetBrainsMono NF, Consolas", GREEN = "#00FF88", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Now Playing", Width = 480, Height = 320, Background = "#050505" };
        void Txt(double x, double y, double w, string text, double size, string color, bool bold = false, string align = "Left") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Text = text, Font = F, FontSize = size, Color = color, Bold = bold, Align = align });
        void Val(double x, double y, double w, string src, string fmt, double size, string color, bool bold = false, string align = "Left", string name = "") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Source = src, Format = fmt, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Name = name });

        t.Widgets.Add(new Widget { Type = "image", X = 16, Y = 16, W = 176, H = 176, Source = "%APPDATA%\\BetterTurmo\\nowplaying.img", Color2 = "#161616", Name = "Album art" });
        Txt(208, 16, 256, "NOW PLAYING", 11, MUTED);
        Val(208, 38, 256, "media.title", "{0}", 17, TEXT, true, name: "Song");
        Val(208, 68, 256, "media.artist", "{0}", 14, MUTED, name: "Artist");
        Val(208, 98, 256, "media.state", "{0}", 11, MUTED, name: "Playing or paused");
        t.Widgets.Add(new Widget { Type = "bar", X = 208, Y = 166, W = 256, H = 6, Source = "media.pct", Color = GREEN, Color2 = "#161616", Radius = 3, Name = "Progress" });
        Val(208, 176, 256, "media.pos", "{0}", 14, TEXT, name: "Position");

        t.Widgets.Add(new Widget { Type = "rect", X = 16, Y = 212, W = 448, H = 1, Color = "#1F1F1F", Radius = 0 });
        t.Widgets.Add(new Widget { Type = "clock", X = 16, Y = 226, W = 220, H = 76, Format = "HH:mm", Font = F, FontSize = 56, Color = TEXT, Bold = true });
        t.Widgets.Add(new Widget { Type = "clock", X = 240, Y = 238, W = 224, H = 24, Format = "dddd", Font = F, FontSize = 17, Color = TEXT, Bold = true, Align = "Right" });
        t.Widgets.Add(new Widget { Type = "clock", X = 240, Y = 266, W = 224, H = 20, Format = "d MMMM yyyy", Font = F, FontSize = 14, Color = MUTED, Align = "Right" });
        return t;
    }

    // Desk: clock, weather outside, the focus timer as a ring, and three load bars.
    public static Theme Desk()
    {
        const string F = "JetBrainsMono NF, Consolas", GREEN = "#00FF88", MUTED = "#8A8A8A", TEXT = "#E0E0E0";
        var t = new Theme { Name = "Desk", Width = 480, Height = 320, Background = "#050505" };
        void Txt(double x, double y, double w, string text, double size, string color, bool bold = false, string align = "Left") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Text = text, Font = F, FontSize = size, Color = color, Bold = bold, Align = align });
        void Val(double x, double y, double w, string src, string fmt, double size, string color, bool bold = false, string align = "Left", double warn = 0, double crit = 0, string name = "") =>
            t.Widgets.Add(new Widget { Type = "text", X = x, Y = y, W = w, H = size * 1.4, Source = src, Format = fmt, Font = F, FontSize = size, Color = color, Bold = bold, Align = align, Warn = warn, Crit = crit, Name = name });

        t.Widgets.Add(new Widget { Type = "clock", X = 16, Y = 6, W = 270, H = 84, Format = "HH:mm", Font = F, FontSize = 64, Color = TEXT, Bold = true });
        t.Widgets.Add(new Widget { Type = "clock", X = 16, Y = 92, W = 270, H = 20, Format = "dddd, d MMMM", Font = F, FontSize = 14, Color = MUTED });

        Val(290, 12, 174, "weather.city", "{0}", 11, MUTED, false, "Right");
        Val(290, 26, 174, "weather.temp", "{0:F0}°", 44, TEXT, true, "Right", name: "Temperature");
        Val(290, 88, 174, "weather.desc", "{0}", 12, TEXT, false, "Right", name: "Weather");
        Val(290, 108, 96, "weather.hi", "H {0:F0}°", 13, TEXT, false, "Right", name: "High");
        Val(388, 108, 76, "weather.lo", "L {0:F0}°", 13, MUTED, false, "Right", name: "Low");

        t.Widgets.Add(new Widget { Type = "rect", X = 16, Y = 134, W = 448, H = 1, Color = "#1F1F1F", Radius = 0 });
        t.Widgets.Add(new Widget { Type = "ring", X = 16, Y = 150, W = 150, H = 150, Source = "timer.pct", Color = GREEN, Color2 = "#161616", Thickness = 12, Name = "Timer ring" });
        Val(16, 208, 150, "timer.text", "{0}", 28, TEXT, true, "Center", name: "Timer");
        Val(16, 246, 150, "timer.phase", "{0}", 11, MUTED, false, "Center", name: "Timer phase");

        void Row(double y, string label, string src)
        {
            Txt(190, y, 100, label, 11, MUTED);
            Val(364, y - 3, 100, src, "{0:F0}%", 14, TEXT, true, "Right", 80, 95);
            t.Widgets.Add(new Widget { Type = "bar", X = 190, Y = y + 22, W = 274, H = 8, Source = src, Color = GREEN, Color2 = "#161616", Radius = 4 });
        }
        Row(156, "CPU", "cpu.load"); Row(208, "GPU", "gpu.load"); Row(260, "MEMORY", "ram.load");
        return t;
    }
}
