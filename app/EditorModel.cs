using System.Text.Json;
using System.Windows;
namespace BetterTurmo;

// New widgets with sensible defaults, plus multi-widget presets (each preset is one group).
public static class WidgetFactory
{
    public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 6);

    public static Widget New(string type, double x = 0, double y = 0)
    {
        var w = new Widget { Type = type, X = x, Y = y };
        switch (type)
        {
            case "text": w.Text = "Text"; w.W = 140; w.H = 27; w.FontSize = 20; break;
            case "clock": w.Format = "HH:mm"; w.W = 200; w.H = 54; w.FontSize = 40; w.Bold = true; break;
            case "bar": w.W = 220; w.H = 10; w.Source = "cpu.load"; w.Color = "#4F9DFF"; w.Radius = 5; break;
            case "ring": w.W = 110; w.H = 110; w.Source = "cpu.load"; w.Color = "#4F9DFF"; w.Thickness = 12; break;
            case "graph": w.W = 220; w.H = 70; w.Source = "cpu.load"; w.Color = "#78DC8C"; w.Color2 = "#1B1E28"; w.Radius = 6; break;
            case "rect": w.W = 120; w.H = 60; w.Color = "#2A2E3A"; w.Radius = 8; break;
            case "image": w.W = 160; w.H = 160; w.Color2 = "#2A1018"; break;
            case "gradient": w.W = 320; w.H = 120; w.Color = "#CC000000"; w.Color2 = "#00000000"; break;
            case "heart": w.W = 40; w.H = 38; w.Color = "#FF5C8A"; break;
            case "brackets": w.W = 140; w.H = 90; w.Color = "#8A8A8A"; w.Thickness = 8; w.BorderWidth = 1.5; break;
        }
        return w;
    }

    public static List<Widget> StatBlock(double x, double y, double w = 280, string label = "CPU", string src = "cpu.load", string color = "#50A0FF")
    {
        var g = NewId();
        return new()
        {
            new Widget { Type = "text", Group = g, X = x, Y = y, W = w, H = 20, Text = label, FontSize = 14, Bold = true, Color = "#DCDCDC" },
            new Widget { Type = "text", Group = g, X = x, Y = y + 18, W = w, H = 40, Source = src, Format = "{0:F0}%", FontSize = 28, Bold = true },
            new Widget { Type = "bar", Group = g, X = x, Y = y + 62, W = w, H = 10, Source = src, Color = color, Radius = 5 },
        };
    }

    public static List<Widget> RingGauge(double x, double y, double size = 120, string label = "CPU", string src = "cpu.load", string color = "#50A0FF")
    {
        var g = NewId();
        return new()
        {
            new Widget { Type = "ring", Group = g, X = x, Y = y, W = size, H = size, Source = src, Color = color, Thickness = 12 },
            new Widget { Type = "text", Group = g, X = x, Y = y + size / 2 - 17, W = size, H = 34, Source = src, Format = "{0:F0}%", FontSize = 24, Bold = true, Align = "Center" },
            new Widget { Type = "text", Group = g, X = x, Y = y + size + 6, W = size, H = 20, Text = label, FontSize = 13, Color = "#8A8F9C", Align = "Center" },
        };
    }

    public static List<Widget> GraphPanel(double x, double y, double w = 280, double h = 96, string label = "CPU", string src = "cpu.load", string color = "#50A0FF")
    {
        var g = NewId();
        return new()
        {
            new Widget { Type = "text", Group = g, X = x, Y = y, W = w / 2, H = 20, Text = label, FontSize = 14, Bold = true, Color = "#DCDCDC" },
            new Widget { Type = "text", Group = g, X = x, Y = y, W = w, H = 20, Source = src, Format = "{0:F0}%", FontSize = 14, Bold = true, Color = color, Align = "Right" },
            new Widget { Type = "graph", Group = g, X = x, Y = y + 24, W = w, H = h - 24, Source = src, Color = color, Color2 = "#1B1E28", Radius = 6 },
        };
    }

    public static List<Widget> ClockDate(double x, double y, double w = 320, string align = "Center")
    {
        var g = NewId();
        return new()
        {
            new Widget { Type = "clock", Group = g, X = x, Y = y, W = w, H = 58, Format = "HH:mm", FontSize = 44, Bold = true, Align = align },
            new Widget { Type = "clock", Group = g, X = x, Y = y + 60, W = w, H = 20, Format = "dddd, d MMM", FontSize = 14, Color = "#8A8F9C", Align = align },
        };
    }

    public static List<Widget> PhotoBackdrop(int width, int height)
    {
        var g = NewId();
        return new()
        {
            new Widget { Type = "image", Group = g, X = 0, Y = 0, W = width, H = height, Color2 = "#2A1018", Name = "Photo" },
            new Widget { Type = "gradient", Group = g, X = 0, Y = 0, W = width, H = 130, Color = "#AA100408", Color2 = "#00100408", Name = "Top fade" },
            new Widget { Type = "gradient", Group = g, X = 0, Y = height - 180, W = width, H = 180, Color = "#00100408", Color2 = "#E6100408", Name = "Bottom fade" },
        };
    }
}

// Everything the editor does to a theme lives here (no UI), so it can be self-checked.
public class EditorModel
{
    public Theme Working { get; private set; } = new();
    public string FilePath;
    public bool BuiltIn;
    public readonly List<Widget> Selection = new();
    public event Action Changed, SelectionChanged;

    // Each step remembers the JSON plus which widgets (by index) were selected, so undo/redo restores the selection too.
    readonly Stack<(string json, List<int> sel)> undo = new(), redo = new();
    string last = "", saved = "", lastTag = "";
    DateTime lastTagAt;
    static readonly List<string> clip = new();
    int pasteCount;

    public bool Dirty => last != saved;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public bool CanPaste => clip.Count > 0;
    public Widget Primary => Selection.Count > 0 ? Selection[0] : null;

    public void Load(Theme t, bool builtIn, string path)
    {
        Working = t.Clone(); FilePath = path; BuiltIn = builtIn;
        undo.Clear(); redo.Clear(); last = saved = Working.ToJson(); lastTag = "";
        Selection.Clear();
        Changed?.Invoke(); SelectionChanged?.Invoke();
    }

    public void MarkSaved(string path) { FilePath = path; BuiltIn = false; saved = last; Changed?.Invoke(); }
    public void ForceDirty() { saved = "\0"; Changed?.Invoke(); }   // e.g. a fresh copy that was never saved

    // Call after any change. Same-tag commits within a second merge into one undo step (typing, nudging, scrubbing).
    // selBefore = what was selected before the operation (defaults to the current selection).
    public bool Commit(string tag = null, List<int> selBefore = null)
    {
        var j = Working.ToJson();
        if (j == last) return false;
        bool merge = tag != null && tag == lastTag && (DateTime.UtcNow - lastTagAt).TotalMilliseconds < 1000 && undo.Count > 0;
        if (!merge) undo.Push((last, selBefore ?? Indices()));
        redo.Clear(); last = j; lastTag = tag ?? ""; lastTagAt = DateTime.UtcNow;
        Changed?.Invoke();
        return true;
    }

    List<int> Indices() => Selection.Select(w => Working.Widgets.IndexOf(w)).Where(i => i >= 0).ToList();

    void Restore(List<int> idx)
    {
        Working = Theme.FromJson(last); lastTag = "";
        Selection.Clear();
        foreach (var i in idx) if (i < Working.Widgets.Count) Selection.Add(Working.Widgets[i]);
        Changed?.Invoke(); SelectionChanged?.Invoke();
    }

    public void Undo() { if (!CanUndo) return; redo.Push((last, Indices())); var s = undo.Pop(); last = s.json; Restore(s.sel); }
    public void Redo() { if (!CanRedo) return; undo.Push((last, Indices())); var s = redo.Pop(); last = s.json; Restore(s.sel); }

    // ---- selection ----
    public List<Widget> Expand(IEnumerable<Widget> ws)
    {
        var set = new List<Widget>();
        foreach (var w in ws)
        {
            if (!set.Contains(w)) set.Add(w);
            if (!string.IsNullOrEmpty(w.Group))
                foreach (var o in Working.Widgets) if (o.Group == w.Group && !set.Contains(o)) set.Add(o);
        }
        return set;
    }

    public void Select(IEnumerable<Widget> ws, bool groups = true)
    {
        var list = ws.Where(w => w != null && Working.Widgets.Contains(w)).Distinct().ToList();
        if (groups) list = Expand(list);
        if (list.SequenceEqual(Selection)) return;
        Selection.Clear(); Selection.AddRange(list);
        SelectionChanged?.Invoke();
    }

    public static Rect Box(IEnumerable<Widget> ws)
    {
        double l = double.MaxValue, t = double.MaxValue, r = double.MinValue, b = double.MinValue;
        foreach (var w in ws) { l = Math.Min(l, w.X); t = Math.Min(t, w.Y); r = Math.Max(r, w.X + w.W); b = Math.Max(b, w.Y + w.H); }
        return l == double.MaxValue ? Rect.Empty : new Rect(l, t, r - l, b - t);
    }
    public Rect SelectionBox => Box(Selection);

    // ---- editing ----
    public void Add(IEnumerable<Widget> ws, bool toBack = false)
    {
        var l = ws.ToList(); if (l.Count == 0) return;
        var before = Indices();
        if (toBack) Working.Widgets.InsertRange(0, l); else Working.Widgets.AddRange(l);
        Selection.Clear(); Selection.AddRange(l);
        Commit(null, before); SelectionChanged?.Invoke();
    }

    public void DeleteSelected()
    {
        if (Selection.Count == 0) return;
        var before = Indices();
        foreach (var w in Selection) Working.Widgets.Remove(w);
        Selection.Clear(); Commit(null, before); SelectionChanged?.Invoke();
    }

    List<Widget> CopiesOf(IEnumerable<Widget> src, double dx, double dy)
    {
        var map = new Dictionary<string, string>(); var copies = new List<Widget>();
        foreach (var w in src)
        {
            var c = w.Clone(); c.X += dx; c.Y += dy;
            if (!string.IsNullOrEmpty(c.Group)) { if (!map.ContainsKey(c.Group)) map[c.Group] = WidgetFactory.NewId(); c.Group = map[c.Group]; }
            copies.Add(c);
        }
        return copies;
    }

    List<Widget> InOrder() => Working.Widgets.Where(Selection.Contains).ToList();

    public void Duplicate() { if (Selection.Count > 0) Add(CopiesOf(InOrder(), 10, 10)); }
    public void Copy() { clip.Clear(); pasteCount = 0; foreach (var w in InOrder()) clip.Add(JsonSerializer.Serialize(w)); }
    public void Cut() { Copy(); DeleteSelected(); }
    public void Paste()
    {
        if (clip.Count == 0) return;
        pasteCount++;
        Add(CopiesOf(clip.Select(j => JsonSerializer.Deserialize<Widget>(j)), 12 * pasteCount, 12 * pasteCount));
    }

    public void Group()
    {
        if (Selection.Count < 2) return;
        var id = WidgetFactory.NewId();
        foreach (var w in Selection) w.Group = id;
        Commit();
    }
    public void Ungroup() { foreach (var w in Selection) w.Group = ""; Commit(); }

    // dir > 0 moves forward (drawn later, on top), dir < 0 backward
    public void Reorder(int dir)
    {
        var l = Working.Widgets;
        if (dir > 0) { for (int i = l.Count - 2; i >= 0; i--) if (Selection.Contains(l[i]) && !Selection.Contains(l[i + 1])) (l[i], l[i + 1]) = (l[i + 1], l[i]); }
        else { for (int i = 1; i < l.Count; i++) if (Selection.Contains(l[i]) && !Selection.Contains(l[i - 1])) (l[i], l[i - 1]) = (l[i - 1], l[i]); }
        Commit();
    }
    public void ToFront() { var s = InOrder(); foreach (var w in s) Working.Widgets.Remove(w); Working.Widgets.AddRange(s); Commit(); }
    public void ToBack() { var s = InOrder(); foreach (var w in s) Working.Widgets.Remove(w); Working.Widgets.InsertRange(0, s); Commit(); }

    // A group moves as one unit when aligning/distributing.
    List<List<Widget>> Units()
    {
        var units = new List<List<Widget>>();
        foreach (var w in Selection)
        {
            if (!string.IsNullOrEmpty(w.Group)) { var u = units.Find(x => x[0].Group == w.Group); if (u != null) { u.Add(w); continue; } }
            units.Add(new List<Widget> { w });
        }
        return units;
    }

    static double R(double v) => Math.Round(v, 1);

    public void Align(string mode)
    {
        var units = Units(); if (units.Count == 0) return;
        var area = units.Count == 1 ? new Rect(0, 0, Working.Width, Working.Height) : Box(Selection);
        foreach (var u in units)
        {
            var b = Box(u); double dx = 0, dy = 0;
            switch (mode)
            {
                case "left": dx = area.Left - b.Left; break;
                case "right": dx = area.Right - b.Right; break;
                case "hcenter": dx = area.Left + area.Width / 2 - (b.Left + b.Width / 2); break;
                case "top": dy = area.Top - b.Top; break;
                case "bottom": dy = area.Bottom - b.Bottom; break;
                case "vmiddle": dy = area.Top + area.Height / 2 - (b.Top + b.Height / 2); break;
            }
            foreach (var w in u) { w.X = R(w.X + dx); w.Y = R(w.Y + dy); }
        }
        Commit();
    }

    public void Distribute(bool horizontal)
    {
        var units = Units(); if (units.Count < 3) return;
        var items = units.Select(u => (u, b: Box(u))).OrderBy(i => horizontal ? i.b.Left : i.b.Top).ToList();
        double start = horizontal ? items[0].b.Left : items[0].b.Top;
        double end = horizontal ? items[^1].b.Right : items[^1].b.Bottom;
        double sum = items.Sum(i => horizontal ? i.b.Width : i.b.Height);
        double gap = (end - start - sum) / (items.Count - 1), pos = start;
        foreach (var (u, b) in items)
        {
            double d = pos - (horizontal ? b.Left : b.Top);
            foreach (var w in u) { if (horizontal) w.X = R(w.X + d); else w.Y = R(w.Y + d); }
            pos += (horizontal ? b.Width : b.Height) + gap;
        }
        Commit();
    }

    public void Nudge(double dx, double dy)
    {
        foreach (var w in Selection) { w.X += dx; w.Y += dy; }
        Commit("nudge");
    }

    public void SetLandscape(bool landscape)
    {
        int w = landscape ? 480 : 320, h = landscape ? 320 : 480;
        if (Working.Width == w && Working.Height == h) return;
        Working.Width = w; Working.Height = h; Commit();
    }

    // ---- snapping ----
    // Smallest offset that brings one candidate within `thr` of a target (0 + NaN guide when nothing is close).
    public static double SnapDelta(IEnumerable<double> candidates, IEnumerable<double> targets, double thr, out double guide)
    {
        double best = double.MaxValue; guide = double.NaN;
        foreach (var c in candidates)
            foreach (var t in targets)
            {
                double d = t - c;
                if (Math.Abs(d) <= thr && Math.Abs(d) < Math.Abs(best)) { best = d; guide = t; }
            }
        return best == double.MaxValue ? 0 : best;
    }

    public List<double> TargetsX(IEnumerable<Widget> exclude)
    {
        var l = new List<double> { 0, Working.Width / 2.0, Working.Width };
        foreach (var w in Working.Widgets) if (!w.Hidden && !exclude.Contains(w)) { l.Add(w.X); l.Add(w.X + w.W / 2); l.Add(w.X + w.W); }
        return l;
    }
    public List<double> TargetsY(IEnumerable<Widget> exclude)
    {
        var l = new List<double> { 0, Working.Height / 2.0, Working.Height };
        foreach (var w in Working.Widgets) if (!w.Hidden && !exclude.Contains(w)) { l.Add(w.Y); l.Add(w.Y + w.H / 2); l.Add(w.Y + w.H); }
        return l;
    }
}

public static class EditorSelfCheck
{
    public static string Run()
    {
        var fails = new List<string>(); int n = 0;
        void Check(bool ok, string what) { n++; if (!ok) fails.Add(what); }

        var m = new EditorModel(); m.Load(new Theme { Name = "T" }, false, null);
        Check(!m.Dirty && !m.CanUndo, "fresh model is clean");

        var a = WidgetFactory.New("text", 10, 10);
        m.Add(new[] { a });
        Check(m.Working.Widgets.Count == 1 && m.Selection.Count == 1 && m.Dirty, "add selects and marks dirty");
        m.Undo(); Check(m.Working.Widgets.Count == 0 && !m.Dirty, "undo add returns to the clean state");
        m.Redo(); Check(m.Working.Widgets.Count == 1 && m.Dirty, "redo add");

        var w = m.Working.Widgets[0]; m.Select(new[] { w });
        for (int i = 0; i < 5; i++) m.Nudge(1, 0);
        Check(Math.Abs(w.X - 15) < 1e-9, "five nudges move 5px");
        m.Undo(); Check(Math.Abs(m.Working.Widgets[0].X - 10) < 1e-9, "same-tag nudges merge into one undo step");

        // groups, alignment as units, distribute
        m.Load(new Theme { Name = "G" }, false, null);
        var wa = WidgetFactory.New("rect", 10, 0); wa.W = 10; wa.H = 10;
        var wb = WidgetFactory.New("rect", 50, 0); wb.W = 10; wb.H = 10;
        var wc = WidgetFactory.New("rect", 200, 0); wc.W = 10; wc.H = 10;
        m.Add(new[] { wa, wb, wc });
        m.Select(new[] { wa, wb }, false); m.Group();
        var ga = m.Working.Widgets[0]; var gb = m.Working.Widgets[1]; var gc = m.Working.Widgets[2];
        Check(ga.Group != "" && ga.Group == gb.Group && gc.Group == "", "group assigns a shared id");
        m.Select(new[] { gc }); Check(m.Selection.Count == 1, "selecting an ungrouped widget stays single");
        m.Select(new[] { ga }); Check(m.Selection.Count == 2, "selecting one member selects the whole group");
        m.Select(new[] { ga }, false); Check(m.Selection.Count == 1, "alt-select picks a single group member");
        m.Select(m.Working.Widgets, false); m.Align("left");
        Check(gc.X == 10 && ga.X == 10 && gb.X == 50, "align-left moves the group as one unit");

        m.Load(new Theme { Name = "D" }, false, null);
        var d1 = WidgetFactory.New("rect", 0, 0); d1.W = 10; d1.H = 10;
        var d2 = WidgetFactory.New("rect", 20, 0); d2.W = 10; d2.H = 10;
        var d3 = WidgetFactory.New("rect", 100, 0); d3.W = 10; d3.H = 10;
        m.Add(new[] { d1, d2, d3 }); m.Select(m.Working.Widgets, false); m.Distribute(true);
        var xs = m.Working.Widgets.Select(x => x.X).OrderBy(x => x).ToArray();
        Check(xs[0] == 0 && Math.Abs(xs[1] - 50) < 0.01 && xs[2] == 100, "distribute spaces three widgets evenly");

        // z-order and duplicate with group remap
        m.Select(new[] { m.Working.Widgets[0] }, false); m.ToFront();
        Check(m.Working.Widgets[^1].X == 0, "bring to front moves the widget last");
        m.Reorder(-1); Check(m.Working.Widgets[^1].X != 0 || m.Working.Widgets.Count < 2, "send backward moves it one step");

        m.Load(new Theme { Name = "Dup" }, false, null);
        m.Add(WidgetFactory.StatBlock(10, 10));
        string g0 = m.Working.Widgets[0].Group;
        m.Duplicate();
        Check(m.Working.Widgets.Count == 6 && m.Working.Widgets[3].Group != g0 && m.Working.Widgets[3].Group == m.Working.Widgets[5].Group, "duplicate remaps the group id");
        Check(m.Working.Widgets[3].X == m.Working.Widgets[0].X + 10, "duplicate offsets by 10");
        m.DeleteSelected(); Check(m.Working.Widgets.Count == 3, "delete removes the selected group");
        m.Undo(); Check(m.Working.Widgets.Count == 6, "undo delete restores widgets");
        Check(m.Selection.Count == 3, "undo restores the selection by index");

        // copy / paste
        m.Select(new[] { m.Working.Widgets[0] }); m.Copy(); m.Paste();
        Check(m.Working.Widgets.Count == 9, "paste adds a copy of the group");

        // snapping
        double d = EditorModel.SnapDelta(new[] { 98.0 }, new[] { 0.0, 100.0, 160.0 }, 4, out double guide);
        Check(d == 2 && guide == 100, "snap pulls to the nearest target within the threshold");
        d = EditorModel.SnapDelta(new[] { 50.0 }, new[] { 0.0, 100.0 }, 4, out guide);
        Check(d == 0 && double.IsNaN(guide), "no snap when nothing is close");

        // orientation
        m.SetLandscape(true); Check(m.Working.Width == 480 && m.Working.Height == 320, "landscape swaps the size");

        // SimHub parsing. The idle shape is what the live API returned on this PC; the running frame is synthetic (NewData names follow SimHub's properties).
        const string idle = "{\"NewData\":null,\"IsGameInRace\":false,\"FrameTime\":\"2026-11-11T23:45:18+03:00\",\"RunningGameProcessDetected\":false,\"GameRunning\":false,\"GamePaused\":false,\"GameInMenu\":false,\"GameName\":\"AssettoCorsa\",\"GameReplay\":false}";
        var fi = SimHubSource.Parse(idle);
        Check(fi.Ok && !fi.Running && !fi.HasData && fi.Game == "Assetto Corsa" && fi.Num.Count == 0, "simhub: idle frame with NewData null parses");
        string run(string pedal, string gear) => "{\"NewData\":{\"SpeedKmh\":187.4,\"Rpms\":7210.6,\"MaxRpm\":8000.0,\"Gear\":" + gear + ",\"Throttle\":" + pedal + ",\"Brake\":0.0,\"Fuel\":31.5,\"MaxFuel\":50.0,\"TyreTemperatureFrontLeft\":88.2,\"CurrentLap\":4,\"TotalLaps\":10,\"CurrentLapTime\":\"00:01:23.4560000\",\"LastLapTime\":\"00:01:24.0120000\",\"BestLapTime\":\"00:00:00\",\"Position\":3,\"IsInPit\":0},\"GameRunning\":true,\"GamePaused\":false,\"GameInMenu\":false,\"IsGameInRace\":true,\"GameName\":\"AssettoCorsa\"}";
        var fr = SimHubSource.Parse(run("96.0", "\"4\""));
        Check(fr.Ok && fr.Running && fr.HasData && fr.InRace, "simhub: running frame parses");
        Check(Math.Abs(fr.Num["race.speed"] - 187.4) < 1e-9 && Math.Abs(fr.Num["race.rpm"] - 7210.6) < 1e-9, "simhub: speed and rpm");
        Check(Math.Abs(fr.Num["race.rpm.pct"] - 90.13) < 0.01, "simhub: rpm percent is derived from max rpm");
        Check(fr.Text["race.gear"] == "4", "simhub: gear is text");
        Check(fr.Text["race.lap.current"] == "1:23.45" && fr.Text["race.lap.last"] == "1:24.01", "simhub: lap times are m:ss.ff, truncated to hundredths");
        Check(fr.Text["race.lap.best"] == "-:--.--", "simhub: a zero best lap shows a placeholder");
        Check(fr.Num["race.rpm10"] == 7210, "simhub: rpm rounded to the nearest 10 for the dash text");
        Check(Math.Abs(fr.Num["race.fuel.pct"] - 63) < 0.01, "simhub: fuel percent derived from fuel / max fuel when SimHub gives none");
        {   // truck navigation: raw properties come back as plain text, strings and times quoted, 204 (null) = no value
            var props = new Dictionary<string, string>
            {
                ["NavigationValues.NavigationDistance"] = "184250.5", ["NavigationValues.NavigationTimeSeconds"] = "7500", ["NavigationValues.SpeedLimit.Kph"] = "90",
                ["TruckValues.CurrentValues.DashboardValues.CruiseControl"] = "1", ["TruckValues.CurrentValues.DashboardValues.CruiseControlSpeed.Kph"] = "82",
                ["TruckValues.CurrentValues.DashboardValues.FuelValue.Range"] = "611.8", ["CommonValues.NextRestStop.Minutes"] = "192",
                ["CommonValues.GameTime.Time"] = "\"3.14:35:00\"", ["JobValues.CityDestination"] = "\"Rotterdam\""
            };
            var tn = new Dictionary<string, double>(); var tt = new Dictionary<string, string>();
            bool got = SimHubSource.ParseTruck(p => props.GetValueOrDefault(p), 97.4, tn, tt);
            Check(got && tt["nav.dist"] == "184 km" && tt["nav.time"] == "2h 05m" && tt["nav.limit"] == "90", "truck: route distance, time left and speed limit");
            Check(Math.Abs(tn["nav.over"] - 7.4) < 1e-9 && tn["truck.cruise"] == 82 && Math.Abs(tn["truck.range"] - 611.8) < 1e-9, "truck: over the limit (7), cruise and range");
            Check(tt["truck.rest"] == "3h 12m" && tt["truck.clock"] == "14:35" && tt["truck.dest"] == "Rotterdam" && !tt.ContainsKey("truck.company"), "truck: rest stop, in-game clock (days dropped), quoted destination, missing company");
            props["NavigationValues.NavigationDistance"] = "0"; props["NavigationValues.SpeedLimit.Kph"] = "0"; props["TruckValues.CurrentValues.DashboardValues.CruiseControl"] = "False";
            tn.Clear(); tt.Clear(); got = SimHubSource.ParseTruck(p => props.GetValueOrDefault(p), 50, tn, tt);
            Check(got && tt["nav.dist"] == "--" && tt["nav.time"] == "--" && tt["nav.limit"] == "--" && !tn.ContainsKey("nav.over") && tn["truck.cruise"] == 0, "truck: no route and no limit show placeholders, cruise off = 0");
            tn.Clear(); tt.Clear();
            Check(!SimHubSource.ParseTruck(_ => null, 0, tn, tt), "truck: SimHub sending nothing is reported (status warns)");
        }
        Check(fr.Num["race.lap"] == 4 && fr.Num["race.laps.total"] == 10 && fr.Num["race.position"] == 3, "simhub: lap and position");
        Check(Math.Abs(fr.Num["race.throttle"] - 96) < 1e-9, "simhub: pedals pass through at scale 1");
        Check(Math.Abs(SimHubSource.Parse(run("0.96", "\"4\""), 100).Num["race.throttle"] - 96) < 1e-9, "simhub: 0-1 pedals scale up to 0-100");
        Check(SimHubSource.Parse(run("0", "-1")).Text["race.gear"] == "R" && SimHubSource.Parse(run("0", "0")).Text["race.gear"] == "N" && SimHubSource.Parse(run("0", "3")).Text["race.gear"] == "3", "simhub: numeric gear -1/0/n becomes R/N/n");
        Check(!SimHubSource.Parse("<html>not json</html>").Ok && !SimHubSource.Parse("{}").Ok && !SimHubSource.Parse("[1,2]").Ok && !SimHubSource.Parse("").Ok, "simhub: garbage and foreign JSON are rejected");
        Check(SimHubSource.Parse(run("1", "\"N\"").Replace("\"GameInMenu\":false", "\"GameInMenu\":true")).InMenu, "simhub: menu flag parsed");
        Check(SimHubSource.PrettyGame("AssettoCorsaCompetizione") == "Assetto Corsa Competizione", "simhub: game name is made readable");

        // link: which column runs get sent for a changed band
        var cols = new bool[40]; foreach (var c in new[] { 3, 4, 5, 20, 21 }) cols[c] = true;
        var near = SerialScreen.Runs(cols, 8); var far = SerialScreen.Runs(cols, 20);
        Check(near.Count == 2 && near[0] == (3, 5) && near[1] == (20, 21), "link: distant changes are sent as separate rectangles");
        Check(far.Count == 1 && far[0] == (3, 21) && SerialScreen.Runs(new bool[10], 8).Count == 0, "link: close changes merge, no change sends nothing");

        // the Race Dash only reads sensors that exist, and never anything under 11 px
        var rd = Themes.RaceDash();
        foreach (var wd in rd.Widgets.Where(x => !string.IsNullOrEmpty(x.Source))) Check(Sensors.Info(wd.Source) != null, "race dash sensor exists: " + wd.Source);
        Check(rd.Widgets.Where(x => x.Type is "text" or "clock").All(x => x.FontSize >= 11), "race dash: no text under 11 px");
        {   // Minecraft via JourneyMap
            var jn = new Dictionary<string, double>(); var jt = new Dictionary<string, string>();
            bool jok = JourneyMapSource.Parse("{\"posX\":-311.6,\"posY\":64.2,\"posZ\":1408.9,\"biome\":\"Savanna Plateau\",\"underground\":true}", "{\"dimension\":-1,\"time\":8500}", jn, jt);
            Check(jok && jn["mc.x"] == -312 && jn["mc.y"] == 64 && jn["mc.z"] == 1408 && jt["mc.pos"] == "-312  64  1408" && jn["mc.under"] == 1, "minecraft: position floors to block coordinates");
            Check(jt["mc.biome"] == "Savanna Plateau" && jt["mc.dim"] == "Nether" && jt["mc.clock"] == "14:30", "minecraft: biome, dimension and world time (8500 ticks = 14:30)");
            jn.Clear(); jt.Clear();
            Check(JourneyMapSource.Parse("{\"PosX\":1,\"posY\":2,\"posZ\":3,\"dimension\":\"7\"}", null, jn, jt) && jt["mc.dim"] == "Dimension 7" && !jt.ContainsKey("mc.clock"), "minecraft: loose field names, modded dimension id, no world data");
            Check(!JourneyMapSource.Parse("{}", null, jn, jt) && !JourneyMapSource.Parse("not json", null, jn, jt), "minecraft: no position or garbage is rejected");
            var mcm = Themes.MinecraftMap();
            foreach (var wd in mcm.Widgets.Where(x => !string.IsNullOrEmpty(x.Source))) Check(Sensors.Info(wd.Source) != null, "minecraft map sensor exists: " + wd.Source);
            Check(mcm.Widgets.Where(x => x.Type is "text").All(x => x.FontSize >= 11) && mcm.Widgets.Any(x => x.Type == "web"), "minecraft map: web widget, no text under 11 px");
        }
        {   // quests from the Ekran Bridge mod (JSON identical to what mod/test/BridgeTest prints)
            var qn = new Dictionary<string, double>(); var qt = new Dictionary<string, string>();
            const string qj = "{\"ok\":true,\"total\":6,\"done\":2,\"unclaimed\":1,\"available\":3,\"lines\":[" +
                "{\"name\":\"Done\",\"total\":2,\"done\":2,\"available\":0,\"next\":[]},{\"name\":\"Basics\",\"total\":5,\"done\":2,\"available\":2,\"next\":[\"Smelt it\",\"Craft a pick\"]}," +
                "{\"name\":\"Untouched\",\"total\":4,\"done\":0,\"available\":0,\"next\":[]},{\"name\":\"Magic\",\"total\":1,\"done\":0,\"available\":1,\"next\":[\"Magic 1\"]}]}";
            Check(QuestSource.Parse(qj, qn, qt) && qn["quest.total"] == 6 && qn["quest.done"] == 2 && qn["quest.unclaimed"] == 1 && Math.Abs(qn["quest.pct"] - 100.0 / 3) < 1e-9 && qt["quest.summary"] == "2 / 6", "quests: totals, percentage and summary text");
            Check(qt["quest.ch1.name"] == "Basics" && qt["quest.ch1.prog"] == "2/5" && qt["quest.ch2.name"] == "Magic" && !qt.ContainsKey("quest.ch3.name"), "quests: finished and untouched chapters are skipped, started ones come first");
            Check(qt["quest.next1"] == "Smelt it" && qt["quest.next2"] == "Craft a pick" && qt["quest.next3"] == "Magic 1", "quests: next quests fill up across chapters");
            Check(!QuestSource.Parse("{\"ok\":false,\"error\":\"x\"}", qn, qt) && !QuestSource.Parse("garbage", qn, qt) && !QuestSource.Parse("{\"ok\":true}", qn, qt), "quests: an error answer, garbage and a missing field are rejected");
            var qm = Themes.MinecraftQuests();
            foreach (var wd in qm.Widgets.Where(x => !string.IsNullOrEmpty(x.Source))) Check(Sensors.Info(wd.Source) != null, "minecraft quests sensor exists: " + wd.Source);
            Check(qm.Widgets.Where(x => x.Type is "text").All(x => x.FontSize >= 11), "minecraft quests: no text under 11 px");
        }
        var tnv = Themes.TruckNav();
        foreach (var wd in tnv.Widgets.Where(x => !string.IsNullOrEmpty(x.Source))) Check(Sensors.Info(wd.Source) != null, "truck nav sensor exists: " + wd.Source);
        Check(tnv.Widgets.Where(x => x.Type is "text" or "clock").All(x => x.FontSize >= 11), "truck nav: no text under 11 px");
        Check(SimHubSource.TruckKeys.All(k => Sensors.Info(k) != null), "truck: every polled key is a known sensor");

        {   // schedule, rotation, update, timer, weather and now-playing helpers
            var T = (int h, int m) => new TimeSpan(h, m, 0);
            Check(Auto.InWindow(T(23, 0), "22:00", "07:00") && Auto.InWindow(T(3, 0), "22:00", "07:00") && !Auto.InWindow(T(12, 0), "22:00", "07:00") && !Auto.InWindow(T(7, 0), "22:00", "07:00"), "dim: a window that crosses midnight (end is exclusive)");
            Check(Auto.InWindow(T(13, 0), "12:00", "14:00") && !Auto.InWindow(T(14, 0), "12:00", "14:00") && !Auto.InWindow(T(1, 0), "x", "y") && !Auto.InWindow(T(1, 0), "10:00", "10:00"), "dim: same-day window, bad or equal times mean never");
            var names = new List<string> { "a", "b", "c" };
            Check(Auto.Next(names, "a") == "b" && Auto.Next(names, "c") == "a" && Auto.Next(names, "a", -1) == "c" && Auto.Next(names, "zz") == "a" && Auto.Next(names, "zz", -1) == "c" && Auto.Next(new List<string>(), "a") == null,
                "rotation: next and previous wrap around, an unknown theme starts at the edge, an empty list gives nothing");
            var ver = new Version(1, 0, 1, 0);
            Check(Auto.IsNewer("v1.0.2", ver) && !Auto.IsNewer("v1.0.1", ver) && !Auto.IsNewer("0.9.9", ver) && Auto.IsNewer("1.1.0-rc1", ver) && !Auto.IsNewer("garbage", ver) && !Auto.IsNewer(null, ver), "update: only a higher version counts");
            Check(Auto.Clip("short", 24) == "short" && Auto.Clip(new string('x', 40), 24).Length == 24 && Auto.Clip(null, 5) == "", "clip: long text is cut to the length");

            var pm = new Pomodoro { WorkMin = 1, BreakMin = 1 }; string msg = null; pm.PhaseChanged += m => msg = m;
            Check(pm.Phase == "READY" && pm.Clock == "01:00" && pm.Percent == 0, "timer: ready shows the full focus time");
            pm.Toggle(); long now = 1000; pm.last = now; for (int i = 0; i < 6; i++) pm.Tick(now += 5000);
            Check(pm.Phase == "FOCUS" && pm.Clock == "00:30" && Math.Abs(pm.Percent - 50) < 1e-9, "timer: half way after 30 s");
            for (int i = 0; i < 6; i++) pm.Tick(now += 5000);
            Check(pm.Phase == "BREAK" && pm.Clock == "01:00" && msg == "Break time", "timer: focus ends into a break");
            pm.Tick(now + 3_600_000); Check(pm.Phase == "BREAK" && pm.Clock == "00:55", "timer: a long gap (sleep) counts as five seconds");
            pm.Toggle(); Check(pm.Phase == "PAUSED", "timer: pause"); pm.Reset(); Check(pm.Phase == "READY" && pm.Clock == "01:00", "timer: reset");

            var wn = new Dictionary<string, double>(); var wt = new Dictionary<string, string>();
            Check(WeatherSource.Parse("{\"current\":{\"temperature_2m\":5.2,\"apparent_temperature\":2.7,\"weather_code\":3,\"wind_speed_10m\":5.3},\"daily\":{\"temperature_2m_max\":[6.2],\"temperature_2m_min\":[3.3]}}", wn, wt)
                && wn["weather.temp"] == 5.2 && wn["weather.feels"] == 2.7 && wn["weather.wind"] == 5.3 && wn["weather.hi"] == 6.2 && wn["weather.lo"] == 3.3 && wt["weather.desc"] == "Overcast", "weather: current values, today's high and low, code text");
            wn.Clear(); wt.Clear();
            Check(WeatherSource.Parse("{\"current\":{\"temperature_2m\":1,\"apparent_temperature\":1,\"weather_code\":95,\"wind_speed_10m\":1}}", wn, wt) && !wn.ContainsKey("weather.hi") && wt["weather.desc"] == "Thunderstorm", "weather: no daily block is fine");
            Check(!WeatherSource.Parse("{}", wn, wt) && !WeatherSource.Parse("junk", wn, wt) && WeatherSource.Describe(1234) == "Unknown", "weather: garbage is rejected, unknown codes say so");

            var mn = new Dictionary<string, double>(); var mt = new Dictionary<string, string>();
            MediaSource.Format("Song", "Band", true, TimeSpan.FromSeconds(75), TimeSpan.FromSeconds(300), (k, v) => mn[k] = v, (k, v) => mt[k] = v);
            Check(mt["media.pos"] == "1:15 / 5:00" && mn["media.pct"] == 25 && mt["media.state"] == "PLAYING" && mn["media.playing"] == 1 && mt["media.title"] == "Song", "now playing: position, progress and state");
            MediaSource.Format("Song", "", false, TimeSpan.FromSeconds(400), TimeSpan.Zero, (k, v) => mn[k] = v, (k, v) => mt[k] = v);
            Check(mt["media.pos"] == "6:40" && mn["media.pct"] == 0 && mt["media.state"] == "PAUSED", "now playing: no duration shows only the position");
            MediaSource.Format("", "", false, TimeSpan.Zero, TimeSpan.Zero, (k, v) => mn[k] = v, (k, v) => mt[k] = v);
            Check(mt["media.title"] == "Nothing playing" && mt["media.state"] == "" && mn["media.playing"] == 0, "now playing: nothing playing");

            {   // which setup file an update will download
                var running = new Version(1, 2, 1, 0); string hex = new string('b', 64);
                string rel = "{\"tag_name\":\"v1.3.0\",\"assets\":[{\"name\":\"EkranBridge.jar\",\"browser_download_url\":\"https://x/jar\",\"digest\":\"sha256:" + hex + "\"}," +
                    "{\"name\":\"BetterTurmo-Setup-1.3.0.exe\",\"browser_download_url\":\"https://github.com/letzterkaiser/BetterTurmo/releases/download/v1.3.0/BetterTurmo-Setup-1.3.0.exe\",\"digest\":\"sha256:" + hex + "\"}]}";
                Check(Updates.Parse(rel, running, out var tg, out var url, out var sha, out var sig) && tg == "v1.3.0" && url.EndsWith("/BetterTurmo-Setup-1.3.0.exe") && sha == hex && sig == null, "updates: picks the setup file and its checksum, not the other files");
                Check(!Updates.Parse(rel.Replace("v1.3.0", "v1.2.1"), running, out _, out url, out sha, out sig) && url == null, "updates: the same version is not an update");
                Check(Updates.Parse(rel.Replace("sha256:" + hex + "\"}]}", "\"}]}"), running, out _, out url, out sha, out sig) && url != null && sha == null, "updates: no published checksum means no automatic install");
                Check(Updates.Parse(rel.Replace("BetterTurmo-Setup-1.3.0.exe\",\"browser", "../evil.exe\",\"browser"), running, out _, out url, out sha, out sig) && url == null, "updates: a file name that does not look like our setup is ignored");
                Check(Updates.Parse(rel.Replace("]}", ",{\"name\":\"BetterTurmo-Setup-1.3.0.exe.sig\",\"browser_download_url\":\"https://x/sig\"}]}"), running, out _, out _, out _, out sig) && sig == "https://x/sig", "updates: finds the signature file");
                using var key = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);   // a throwaway key
                string pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), good = Convert.ToBase64String(key.SignData(System.Text.Encoding.UTF8.GetBytes("BetterTurmo v1.3.0\n" + hex), System.Security.Cryptography.HashAlgorithmName.SHA256));
                Check(Updates.Signed("v1.3.0", hex, good, pub), "updates: a correct signature is accepted");
                Check(!Updates.Signed("v1.4.0", hex, good, pub), "updates: an old setup under a new version number is refused");
                Check(!Updates.Signed("v1.3.0", new string('c', 64), good, pub), "updates: a different file is refused");
                Check(!Updates.Signed("v1.3.0", hex, good), "updates: a signature from another key is refused");
                Check(!Updates.Signed("v1.3.0", hex, "not base64", pub) && !Updates.Signed("v1.3.0", hex, "", pub), "updates: a broken signature is refused");
            }
            foreach (var th in new[] { Themes.NowPlaying(), Themes.Desk() })
            {
                foreach (var wd in th.Widgets.Where(x => !string.IsNullOrEmpty(x.Source) && x.Type != "image")) Check(Sensors.Info(wd.Source) != null, th.Name + " sensor exists: " + wd.Source);
                Check(th.Widgets.Where(x => x.Type is "text" or "clock").All(x => x.FontSize >= 11), th.Name + ": no text under 11 px");
            }
            Check(Environment.ExpandEnvironmentVariables(Themes.NowPlaying().Widgets.First(x => x.Type == "image").Source) == MediaSource.ArtPath, "now playing: the photo widget reads the file the source writes");
            Check(Sensors.Info("cpu.core32") != null && Sensors.Info("cpu.core33") == null, "per-core load sensors: 32 threads");
        }

        {   // theme files: export, import and hostile input
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bt-themefile-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            try
            {
                string pic = System.IO.Path.Combine(dir, "pic.png"); File.WriteAllBytes(pic, new byte[] { 1, 2, 3, 4 });   // only the bytes are copied, so a fake image will do
                var th = new Theme { Name = "My: theme?", Width = 480, Height = 320 };
                th.Widgets.Add(new Widget { Type = "image", Source = pic }); th.Widgets.Add(new Widget { Type = "image", Source = pic });
                th.Widgets.Add(new Widget { Type = "image", Source = @"\\evil\share\x.png" });
                th.Widgets.Add(new Widget { Type = "web", Text = "https://example.com/", Format = "document.title" });
                th.Widgets.Add(new Widget { Type = "web", Text = "file:///C:/secret.html" });
                string f = System.IO.Path.Combine(dir, "t" + ThemeFile.Ext);
                ThemeFile.Export(th, f);
                using (var z = System.IO.Compression.ZipFile.OpenRead(f)) Check(z.Entries.Count == 2 && z.GetEntry("theme.json") != null && z.GetEntry("photos/1-pic.png") != null, "theme file: a photo used twice is stored once, next to theme.json");
                var pk = ThemeFile.Open(f);
                Check(pk.Theme.Widgets[0].Source == "photos/1-pic.png" && pk.Theme.Widgets[1].Source == "photos/1-pic.png", "theme file: photos point inside the file, not at the exporter's folders");
                Check(pk.Theme.Widgets[2].Source == "", "theme file: a network path as a photo is dropped");
                Check(pk.WebUrls.Count == 1 && pk.WebUrls[0] == "https://example.com/" && pk.RunsScript && pk.Theme.Widgets[4].Text == "", "theme file: web pages are listed and flagged when they run a script, non-http addresses are removed");
                string themes = System.IO.Path.Combine(dir, "themes"), photos = System.IO.Path.Combine(dir, "photos");
                var imp = ThemeFile.Import(pk, themes, photos, new[] { "My: theme?" });
                Check(imp.Name == "My: theme? (2)" && File.Exists(imp.FilePath) && File.Exists(imp.Widgets[0].Source) && new FileInfo(imp.Widgets[0].Source).Length == 4 && imp.Widgets[0].Source == imp.Widgets[1].Source, "theme file: import renames a taken name and restores the photo");
                var again = ThemeFile.Import(ThemeFile.Open(f), themes, photos, new[] { "My: theme?", imp.Name });
                Check(again.Name == "My: theme? (3)" && again.FilePath != imp.FilePath && Directory.GetFiles(photos).Length == 1, "theme file: importing again never overwrites and shares the photo");

                bool Rejects(string why, Action<System.IO.Compression.ZipArchive> build)
                {
                    string bad = System.IO.Path.Combine(dir, "bad" + why.GetHashCode() + ThemeFile.Ext);
                    using (var z = System.IO.Compression.ZipFile.Open(bad, System.IO.Compression.ZipArchiveMode.Create)) build(z);
                    try { ThemeFile.Open(bad); return false; } catch (InvalidDataException) { return true; }
                }
                void Entry(System.IO.Compression.ZipArchive z, string name, string text) { using var s = new StreamWriter(z.CreateEntry(name).Open()); s.Write(text); }
                string good = new Theme { Name = "ok" }.ToJson();
                Check(Rejects("a", z => { Entry(z, "theme.json", good); Entry(z, "../evil.png", "x"); }), "theme file: a path leaving the folder is rejected");
                Check(Rejects("b", z => { Entry(z, "theme.json", good); Entry(z, "photos/../x.png", "x"); }), "theme file: dots in a photo name are rejected");
                Check(Rejects("c", z => { Entry(z, "theme.json", good); Entry(z, "photos/run.exe", "x"); }), "theme file: only image files are allowed");
                Check(Rejects("d", z => Entry(z, "photos/1-a.png", "x")), "theme file: no theme.json is rejected");
                Check(Rejects("e", z => Entry(z, "theme.json", new Theme { Name = "big", Width = 100000, Height = 100000 }.ToJson())), "theme file: a huge screen size is rejected");
                Check(Rejects("f", z => Entry(z, "theme.json", new Theme { Name = "  " }.ToJson())), "theme file: a theme without a name is rejected");
                Check(Rejects("g", z => Entry(z, "theme.json", "not json")), "theme file: broken JSON is rejected");
                string notZip = System.IO.Path.Combine(dir, "plain.btheme"); File.WriteAllText(notZip, "hello");
                string msg = ""; try { ThemeFile.Open(notZip); } catch (InvalidDataException e) { msg = e.Message; }
                Check(msg.Contains("not a BetterTurmo theme file"), "theme file: a plain text file is rejected with a clear message");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        // every built-in theme survives a JSON round trip
        Check(Themes.BuiltIn().Select(t => t.Name).ToHashSet().SetEquals(Themes.Info.Keys) && Themes.BuiltIn().Count == Themes.Info.Count, "themes: every built-in theme has one description and a unique name");
        foreach (var t in Themes.BuiltIn())
            Check(t.Widgets.All(w => w.X >= 0 && w.Y >= 0 && w.X + w.W <= t.Width + 0.5 && w.Y + w.H <= t.Height + 0.5 && (w.Type is not ("text" or "clock") || w.FontSize >= 11) && (w.Source == "" || w.Type == "image" || Sensors.Info(w.Source) != null)),
                "theme fits the screen, uses known sensors and readable text: " + t.Name);
        foreach (var t in Themes.BuiltIn())
        {
            var j = t.ToJson(); Check(Theme.FromJson(j).ToJson() == j, "round trip: " + t.Name);
            foreach (var wd in t.Widgets) Check(wd.W >= 0 && wd.H >= 0, "sane size in " + t.Name);
        }

        return fails.Count == 0 ? $"OK {n} checks passed" : $"FAILED {fails.Count} of {n}:\n" + string.Join("\n", fails);
    }
}
