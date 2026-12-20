using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
namespace BetterTurmo;

// The right-hand panel. Built in code because its contents depend on the selected widget's type.
public partial class EditorView
{
    StackPanel cur;
    NumField fx, fy, fw, fh;
    static Brush Res(string k) => (Brush)Application.Current.Resources[k];
    static List<string> fontNames;
    static List<string> FontNames() => fontNames ??= Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();

    static readonly string[] NumberFormats = { "{0:F0}", "{0:F1}", "{0:F0}%", "{0:F1}%", "{0:F0}°C", "{0:F0}°", "{0:F0} W", "{0:F1} GB", "{0:F1} MB/s", "↓ {0:F1} MB/s", "↑ {0:F1} MB/s" };
    static readonly string[] TimeFormats = { "HH:mm", "HH:mm:ss", "h:mm tt", "dddd", "dddd, d MMMM", "d MMM yyyy", "dd.MM.yyyy", "ddd d MMM · HH:mm" };

    void RebuildProps()
    {
        Props.Children.Clear(); fx = fy = fw = fh = null;
        var sel = Model.Selection;
        if (sel.Count == 0) BuildThemeProps();
        else if (sel.Count == 1) BuildWidgetProps(sel[0], false);
        else BuildMultiProps();
    }

    void RefreshGeom()
    {
        var p = Model.Primary; if (p == null || Model.Selection.Count != 1) return;
        if (fx != null) fx.Value = p.X; if (fy != null) fy.Value = p.Y; if (fw != null) fw.Value = p.W; if (fh != null) fh.Value = p.H;
    }

    // ---------- row builders ----------
    void Sec(string title)
    {
        Props.Children.Add(new TextBlock { Text = title.ToUpper(), Foreground = Res("Dim"), FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, Props.Children.Count == 0 ? 6 : 16, 0, 6) });
        cur = new StackPanel(); Props.Children.Add(cur);
    }

    void Hint(string text) => cur.Children.Add(new TextBlock { Text = text, Foreground = Res("Dim"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) });

    Grid Row(string label, UIElement editor)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(new TextBlock { Text = label, Foreground = Res("Dim"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        System.Windows.Automation.AutomationProperties.SetName(editor, label);   // screen readers announce the field by its visible label
        Grid.SetColumn(editor, 1); g.Children.Add(editor);
        cur.Children.Add(g); return g;
    }

    void Apply(Action<Widget> a, string tag)
    {
        var p = Model.Primary; if (p == null) return;
        foreach (var w in Model.Selection.Where(x => x.Type == p.Type).ToList()) a(w);   // multi-select: same-type widgets change together
        Model.Commit(tag);
    }

    void ApplyAll(Func<Widget, bool> where, Action<Widget> a, string tag)
    {
        foreach (var w in Model.Selection.Where(where).ToList()) a(w);
        Model.Commit(tag);
    }

    void Scrub(TextBlock l, NumField f, double step)
    {
        l.Cursor = Cursors.SizeWE; l.ToolTip = "Drag sideways to change";
        double sx = 0, sv = 0;
        l.MouseLeftButtonDown += (s, e) => { l.CaptureMouse(); sx = e.GetPosition(this).X; sv = f.Value; e.Handled = true; };
        l.MouseMove += (s, e) => { if (l.IsMouseCaptured) f.Push(sv + Math.Round((e.GetPosition(this).X - sx) / 3.0) * step * (Mod(ModifierKeys.Shift) ? 10 : 1)); };
        l.MouseLeftButtonUp += (s, e) => l.ReleaseMouseCapture();
    }

    NumField MakeNum(string tag, Func<Widget, double> get, Action<Widget, double> set, double step, double min, double max, int dec)
    {
        var f = new NumField { Step = step, Min = min, Max = max, Decimals = dec, Value = get(Model.Primary) };
        f.Committed += v => Apply(w => set(w, v), "n:" + tag);
        return f;
    }

    NumField NumRow(string label, Func<Widget, double> get, Action<Widget, double> set, double step = 1, double min = -10000, double max = 10000, int dec = 0)
    {
        var f = MakeNum(label, get, set, step, min, max, dec);
        var g = Row(label, f); Scrub((TextBlock)g.Children[0], f, step);
        return f;
    }

    // Two numbers on one line (X / Y, W / H).
    (NumField, NumField) PairRow(string l1, Func<Widget, double> g1, Action<Widget, double> s1, string l2, Func<Widget, double> g2, Action<Widget, double> s2, double min, double max)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        foreach (var w in new[] { 16.0, 0, 16.0, 0 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w + 6) });
        var a = MakeNum(l1, g1, s1, 1, min, max, 1); var b = MakeNum(l2, g2, s2, 1, min, max, 1);
        var t1 = new TextBlock { Text = l1, Foreground = Res("Dim"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var t2 = new TextBlock { Text = l2, Foreground = Res("Dim"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        Scrub(t1, a, 1); Scrub(t2, b, 1);
        string Spoken(string l) => l switch { "X" => "X position", "Y" => "Y position", "W" => "Width", "H" => "Height", _ => l };
        System.Windows.Automation.AutomationProperties.SetName(a, Spoken(l1)); System.Windows.Automation.AutomationProperties.SetName(b, Spoken(l2));
        Grid.SetColumn(a, 1); Grid.SetColumn(t2, 2); Grid.SetColumn(b, 3);
        g.Children.Add(t1); g.Children.Add(a); g.Children.Add(t2); g.Children.Add(b);
        cur.Children.Add(g); return (a, b);
    }

    TextBox TextRow(string label, Func<Widget, string> get, Action<Widget, string> set, bool multiline = false)
    {
        var tb = new TextBox { Text = get(Model.Primary) ?? "" };
        if (multiline) { tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.Height = 64; tb.VerticalContentAlignment = VerticalAlignment.Top; }
        tb.TextChanged += (s, e) => Apply(w => set(w, tb.Text), "t:" + label);
        Row(label, tb); return tb;
    }

    ComboBox ComboRow(string label, IEnumerable<(string key, string text)> items, Func<Widget, string> get, Action<Widget, string> set, bool rebuild = false)
    {
        var list = items.ToList(); string cv = get(Model.Primary) ?? "";
        if (!list.Any(i => i.key == cv)) list.Insert(0, (cv, cv == "" ? "(none)" : cv));
        var cb = new ComboBox { SelectedValuePath = "Key", MaxDropDownHeight = 320 };
        foreach (var (k, t) in list) cb.Items.Add(new Opt { Key = k, Text = t });
        cb.SelectedValue = cv;
        cb.SelectionChanged += (s, e) =>
        {
            if (cb.SelectedValue is not string k) return;
            Apply(w => set(w, k), "c:" + label);
            if (rebuild) Dispatcher.BeginInvoke(new Action(RebuildProps));   // not inside the combo's own event
        };
        Row(label, cb); return cb;
    }

    // Editable drop-down for free text with suggestions (formats, font names).
    void SuggestRow(string label, IEnumerable<string> suggestions, Func<Widget, string> get, Action<Widget, string> set, bool commitOnType, bool fontPreview = false)
    {
        var cb = new ComboBox { IsEditable = true, MaxDropDownHeight = 320 };
        foreach (var s in suggestions) cb.Items.Add(s);
        if (fontPreview)
        {
            var tpl = new DataTemplate(); var f = new FrameworkElementFactory(typeof(TextBlock));
            f.SetBinding(TextBlock.TextProperty, new Binding());
            f.SetBinding(TextBlock.FontFamilyProperty, new Binding());
            f.SetValue(TextBlock.FontSizeProperty, 14.0);
            tpl.VisualTree = f; cb.ItemTemplate = tpl;
        }
        cb.Text = get(Model.Primary) ?? "";
        string tag = "s:" + label;
        if (commitOnType) cb.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => Apply(w => set(w, cb.Text), tag)));
        else
        {
            cb.SelectionChanged += (s, e) => { if (cb.SelectedItem is string v) Apply(w => set(w, v), tag); };
            cb.LostKeyboardFocus += (s, e) => { if (cb.Text != get(Model.Primary)) Apply(w => set(w, cb.Text), tag); };
            cb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Apply(w => set(w, cb.Text), tag); };
        }
        Row(label, cb);
    }

    void CheckRow(string label, Func<Widget, bool> get, Action<Widget, bool> set, bool rebuild = false)
    {
        var c = new CheckBox { Content = label, IsChecked = get(Model.Primary), Margin = new Thickness(0, 4, 0, 4) };
        c.Click += (s, e) => { bool v = c.IsChecked == true; Apply(w => set(w, v), "k:" + label); if (rebuild) Dispatcher.BeginInvoke(new Action(RebuildProps)); };
        cur.Children.Add(c);
    }

    void SegRow(string label, string[] options, Func<Widget, int> get, Action<Widget, int> set)
    {
        var grid = new UniformGrid { Rows = 1 }; var buttons = new List<ToggleButton>(); int sel = get(Model.Primary);
        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            var b = new ToggleButton { Content = options[i], Style = (Style)Application.Current.Resources["Seg"], IsChecked = i == sel, Margin = new Thickness(0, 0, i < options.Length - 1 ? 3 : 0, 0), Padding = new Thickness(4, 6, 4, 6) };
            b.Click += (s, e) => { for (int j = 0; j < buttons.Count; j++) buttons[j].IsChecked = j == idx; Apply(w => set(w, idx), "g:" + label); };
            buttons.Add(b); grid.Children.Add(b);
        }
        Row(label, grid);
    }

    void ColorRow(string label, Func<Widget, string> get, Action<Widget, string> set)
    {
        var f = new ColorField { Hex = get(Model.Primary), HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 130 };
        f.ColorChanged += h => Apply(w => set(w, h), "col:" + label);
        Row(label, f);
        System.Windows.Automation.AutomationProperties.SetName(f, label.Contains("colour", StringComparison.OrdinalIgnoreCase) ? label : label + " colour");
    }

    void SliderRow(string label, Func<Widget, double> get, Action<Widget, double> set, double min, double max, double scale = 100, string unit = "%")
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        var sl = new Slider { Minimum = min, Maximum = max, Value = get(Model.Primary), VerticalAlignment = VerticalAlignment.Center };
        var tx = new TextBlock { Text = (get(Model.Primary) * scale).ToString("0") + unit, Foreground = Res("Dim"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        sl.ValueChanged += (s, e) => { tx.Text = (sl.Value * scale).ToString("0") + unit; Apply(w => set(w, sl.Value), "sl:" + label); };
        Grid.SetColumn(tx, 1); g.Children.Add(sl); g.Children.Add(tx);
        System.Windows.Automation.AutomationProperties.SetName(sl, label);
        Row(label, g);
    }

    Button SmallBtn(string text, Action act, string tip = null)
    {
        var b = new Button { Content = text, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 4, 4), ToolTip = tip };
        b.Click += (s, e) => act(); return b;
    }

    // Text sensors (gear, lap times) only make sense in text widgets; game sensors are grouped ("Race · Speed").
    IEnumerable<(string, string)> SensorItems(string none, bool textOk = false) =>
        new[] { ("", none) }.Concat(Sensors.All.Where(s => textOk || !s.IsText)
            .Select(s => (s.Key, (s.Group != "" ? s.Group + " · " : "") + s.Label + (s.Unit != "" ? "  ·  " + s.Unit : ""))));

    // ---------- theme (nothing selected) ----------
    void BuildThemeProps()
    {
        var t = Model.Working;
        Sec("Theme");
        var name = new TextBox { Text = t.Name };
        name.TextChanged += (s, e) => { Model.Working.Name = name.Text; Model.Commit("themename"); };
        Row("Name", name);
        var seg = new UniformGrid { Rows = 1 }; var bs = new List<ToggleButton>();
        foreach (var (txt, land) in new[] { ("Portrait", false), ("Landscape", true) })
        {
            bool l = land;
            var b = new ToggleButton { Content = txt, ToolTip = l ? "480×320" : "320×480", Style = (Style)Application.Current.Resources["Seg"], IsChecked = (t.Width > t.Height) == l, Margin = new Thickness(l ? 3 : 0, 0, 0, 0), Padding = new Thickness(4, 6, 4, 6) };
            b.Click += (s, e) => Model.SetLandscape(l);
            bs.Add(b); seg.Children.Add(b);
        }
        Row("Screen", seg);
        var bg = new ColorField { Hex = t.Background, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 130 };
        bg.ColorChanged += h => { Model.Working.Background = h; Model.Commit("bg"); };
        Row("Background", bg);
        Hint("Switching orientation keeps your widgets where they are, so re-arrange them afterwards.");

        Sec("Quick guide");
        Hint("• Click a widget to edit it; drag it to move; drag its handles to resize.\n• Drag on empty space to select several. Ctrl/Shift+click adds to the selection.\n• Ctrl+G groups, so they move together. Alt+click picks one widget inside a group.\n• Arrow keys nudge (Shift = 10 px). Hold Alt while dragging to turn snapping off.\n• Ctrl+Z / Ctrl+Y undo and redo. Ctrl+D duplicates. [ and ] change the layer order.\n• Drag a number's label sideways to scrub the value.");
    }

    // ---------- several widgets ----------
    void BuildMultiProps()
    {
        var sel = Model.Selection; var p = Model.Primary;
        bool grouped = p.Group != "" && sel.All(w => w.Group == p.Group);
        Sec(grouped ? $"Group · {sel.Count} widgets" : $"{sel.Count} widgets selected");
        var wp = new WrapPanel();
        wp.Children.Add(SmallBtn("Group", Model.Group, "Ctrl+G")); wp.Children.Add(SmallBtn("Ungroup", Model.Ungroup, "Ctrl+Shift+G"));
        wp.Children.Add(SmallBtn("Duplicate", Model.Duplicate, "Ctrl+D")); wp.Children.Add(SmallBtn("Delete", Model.DeleteSelected, "Del"));
        cur.Children.Add(wp);
        Hint("Use the align buttons in the toolbar to line them up. A group is aligned as one block.");

        Sec("Whole selection");
        string src = sel.Select(w => w.Source).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
        var cb = new ComboBox { SelectedValuePath = "Key", MaxDropDownHeight = 320 };
        foreach (var (k, t) in SensorItems("(keep as is)")) cb.Items.Add(new Opt { Key = k, Text = t });
        cb.SelectedValue = src == "" ? "" : src;
        cb.SelectionChanged += (s, e) =>
        {
            if (cb.SelectedValue is not string k || k == "") return;
            ApplyAll(w => !string.IsNullOrEmpty(w.Source), w => { w.Source = k; var si = Sensors.Info(k); if (si != null && w.Type is "bar" or "ring" or "graph") { w.Min = 0; w.Max = si.Max; } }, "src");
        };
        Row("Data source", cb);
        var accentTarget = sel.FirstOrDefault(w => w.Type is "bar" or "ring" or "graph" or "heart");
        if (accentTarget != null)
        {
            var f = new ColorField { Hex = accentTarget.Color, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 130 };
            f.ColorChanged += h => ApplyAll(w => w.Type is "bar" or "ring" or "graph" or "heart", w => w.Color = h, "accent");
            Row("Accent colour", f);
        }
        Hint("Data source changes every bound widget at once (value text, bars, rings, graphs).");

        if (sel.All(w => w.Type == p.Type)) BuildWidgetProps(p, true);
    }

    // ---------- one widget ----------
    void BuildWidgetProps(Widget p, bool multi)
    {
        if (!multi)
        {
            Sec(char.ToUpper(p.Type[0]) + p.Type.Substring(1));
            TextRow("Name", w => w.Name, (w, v) => w.Name = v);
            Sec("Position & size");
            (fx, fy) = PairRow("X", w => w.X, (w, v) => w.X = v, "Y", w => w.Y, (w, v) => w.Y = v, -3000, 3000);
            (fw, fh) = PairRow("W", w => w.W, (w, v) => w.W = v, "H", w => w.H, (w, v) => w.H = v, 1, 3000);
        }
        else Sec($"{p.Type} settings (applies to all {Model.Selection.Count})");

        switch (p.Type)
        {
            case "text":
                SourceRow(p, "(static text)", true);
                if (string.IsNullOrEmpty(p.Source)) TextRow("Text", w => w.Text, (w, v) => w.Text = v, true);
                else SuggestRow("Format", NumberFormats, w => w.Format, (w, v) => w.Format = v, true);
                Typography(p, true);
                Sec("Colour"); ColorRow("Text", w => w.Color, (w, v) => w.Color = v);
                if (!string.IsNullOrEmpty(p.Source)) Thresholds();
                break;
            case "clock":
                SuggestRow("Format", TimeFormats, w => w.Format, (w, v) => w.Format = v, true);
                ComboRow("Time zone", new[] { ("", "Local time"), ("UTC", "UTC") }.Concat(TimeZoneInfo.GetSystemTimeZones().Select(z => (z.Id, z.DisplayName))), w => w.Zone, (w, v) => w.Zone = v);
                Typography(p, true);
                Sec("Colour"); ColorRow("Text", w => w.Color, (w, v) => w.Color = v);
                break;
            case "bar":
                SourceRow(p, "(none)", false); Range();
                Sec("Look"); ColorRow("Fill", w => w.Color, (w, v) => w.Color = v); ColorRow("Track", w => w.Color2, (w, v) => w.Color2 = v);
                NumRow("Corner radius", w => w.Radius, (w, v) => w.Radius = v, 1, 0, 200);
                CheckRow("Fill from the bottom (vertical)", w => w.Vertical, (w, v) => w.Vertical = v);
                Thresholds();
                break;
            case "ring":
                SourceRow(p, "(none)", false); Range();
                Sec("Look"); ColorRow("Ring", w => w.Color, (w, v) => w.Color = v); ColorRow("Track", w => w.Color2, (w, v) => w.Color2 = v);
                NumRow("Thickness", w => w.Thickness, (w, v) => w.Thickness = v, 1, 1, 200);
                Thresholds();
                break;
            case "graph":
                SourceRow(p, "(none)", false); Range();
                Hint("Set Max to 0 for an automatic range that follows the data (handy for network speed).");
                Sec("Look"); ColorRow("Line", w => w.Color, (w, v) => w.Color = v); ColorRow("Background", w => w.Color2, (w, v) => w.Color2 = v);
                NumRow("Corner radius", w => w.Radius, (w, v) => w.Radius = v, 1, 0, 200);
                ColorRow("Border", w => w.BorderColor, (w, v) => w.BorderColor = v);
                NumRow("Border width", w => w.BorderWidth, (w, v) => w.BorderWidth = v, 0.5, 0, 20, 1);
                Thresholds();
                break;
            case "rect":
                Sec("Look"); ColorRow("Fill", w => w.Color, (w, v) => w.Color = v);
                NumRow("Corner radius", w => w.Radius, (w, v) => w.Radius = v, 1, 0, 400);
                ColorRow("Border", w => w.BorderColor, (w, v) => w.BorderColor = v);
                NumRow("Border width", w => w.BorderWidth, (w, v) => w.BorderWidth = v, 0.5, 0, 20, 1);
                break;
            case "gradient":
                Sec("Look"); ColorRow("Start", w => w.Color, (w, v) => w.Color = v); ColorRow("End", w => w.Color2, (w, v) => w.Color2 = v);
                NumRow("Angle", w => w.Angle, (w, v) => w.Angle = v, 5, -360, 360);
                Hint("Angle 90 = top to bottom, 0 = left to right. Use a colour with 0 alpha at one end for a fade.");
                break;
            case "heart":
                Sec("Look"); ColorRow("Colour", w => w.Color, (w, v) => w.Color = v);
                break;
            case "brackets":
                Sec("Look"); ColorRow("Colour", w => w.Color, (w, v) => w.Color = v);
                NumRow("Corner length", w => w.Thickness, (w, v) => w.Thickness = v, 1, 1, 200);
                NumRow("Line width", w => w.BorderWidth, (w, v) => w.BorderWidth = v, 0.5, 0.5, 20, 1);
                break;
            case "image":
                Sec("Photo"); ImageRow(p);
                SliderRow("Focus X", w => w.FocusX, (w, v) => w.FocusX = v, 0, 1);
                SliderRow("Focus Y", w => w.FocusY, (w, v) => w.FocusY = v, 0, 1);
                SegRow("Rotate", new[] { "0°", "90°", "180°", "270°" }, w => w.Rotate / 90 % 4, (w, i) => w.Rotate = i * 90);
                ColorRow("Placeholder", w => w.Color2, (w, v) => w.Color2 = v);
                Hint("The photo fills the box and is cropped around the focus point. Move the sliders to choose what stays in frame.");
                break;
        }

        Sec("Appearance");
        SliderRow("Opacity", w => w.Opacity, (w, v) => w.Opacity = v, 0, 1);
    }

    void SourceRow(Widget p, string none, bool isText)
    {
        Sec("Data");
        ComboRow("Source", SensorItems(none, isText), w => w.Source, (w, v) =>
        {
            w.Source = v; var si = Sensors.Info(v);
            if (si != null && w.Type is "bar" or "ring" or "graph") { w.Min = 0; w.Max = si.Max; }   // sensible range for the chosen sensor
        }, true);
    }

    void Range()
    {
        NumRow("Min", w => w.Min, (w, v) => w.Min = v, 1, -100000, 100000, 1);
        NumRow("Max", w => w.Max, (w, v) => w.Max = v, 1, -100000, 100000, 1);
    }

    void Thresholds()
    {
        Sec("Warning colours");
        NumRow("Amber at", w => w.Warn, (w, v) => w.Warn = v, 1, 0, 100000, 1);
        NumRow("Red at", w => w.Crit, (w, v) => w.Crit = v, 1, 0, 100000, 1);
        Hint("The colour switches to amber, then red, once the value reaches these numbers. 0 turns it off.");
    }

    void Typography(Widget p, bool withFont)
    {
        Sec("Text");
        SuggestRow("Font", FontNames(), w => w.Font, (w, v) => w.Font = v, false, true);
        NumRow("Size", w => w.FontSize, (w, v) => { w.FontSize = v; w.H = Math.Round(v * 1.35); }, 1, 4, 300);
        SegRow("Align", new[] { "Left", "Center", "Right" }, w => w.Align == "Center" ? 1 : w.Align == "Right" ? 2 : 0, (w, i) => w.Align = new[] { "Left", "Center", "Right" }[i]);
        var wp = new WrapPanel();
        void Chk(string text, Func<Widget, bool> g, Action<Widget, bool> s)
        {
            var c = new CheckBox { Content = text, IsChecked = g(p), Margin = new Thickness(0, 4, 14, 4) };
            c.Click += (_, __) => { bool v = c.IsChecked == true; Apply(w => s(w, v), "k:" + text); };
            wp.Children.Add(c);
        }
        Chk("Bold", w => w.Bold, (w, v) => w.Bold = v); Chk("Italic", w => w.Italic, (w, v) => w.Italic = v); Chk("Shadow", w => w.Shadow, (w, v) => w.Shadow = v);
        cur.Children.Add(wp);
        NumRow("Letter spacing", w => w.Spacing, (w, v) => w.Spacing = v, 1, 0, 8);
    }

    void ImageRow(Widget p)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var tb = new TextBox { Text = p.Source };
        tb.TextChanged += (s, e) => Apply(w => w.Source = tb.Text, "img");
        var b = new Button { Content = "Browse…", Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 5, 10, 5) };
        b.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|All files|*.*", Title = "Choose a photo" };
            if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
            tb.Text = ImportPhoto(dlg.FileName);
        };
        Grid.SetColumn(b, 1); g.Children.Add(tb); g.Children.Add(b);
        Row("File", g);
    }

    // Photos are copied into %APPDATA%\BetterTurmo\photos so the theme keeps working if the original moves.
    static string ImportPhoto(string file)
    {
        string dir = System.IO.Path.Combine(Settings.Dir, "photos");
        try
        {
            Directory.CreateDirectory(dir);
            string name = System.IO.Path.GetFileName(file), dest = System.IO.Path.Combine(dir, name);
            for (int i = 2; File.Exists(dest) && new FileInfo(dest).Length != new FileInfo(file).Length; i++)
                dest = System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(name) + "-" + i + System.IO.Path.GetExtension(name));
            if (!File.Exists(dest)) File.Copy(file, dest);
            return "%APPDATA%\\BetterTurmo\\photos\\" + System.IO.Path.GetFileName(dest);
        }
        catch { return file; }
    }
}
