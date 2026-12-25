using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Line = System.Windows.Shapes.Line;
using Rectangle = System.Windows.Shapes.Rectangle;
namespace BetterTurmo;

public class PickItem { public Theme T; public string Key; public string Label { get; set; } public bool Unsaved; public override string ToString() => Label; }

// A key/text pair for drop-downs (the text is what the closed box shows).
public class Opt { public string Key { get; set; } public string Text { get; set; } public override string ToString() => Text; }

public class LayerItem
{
    public Widget W;
    public string Icon { get; }
    public string Title { get; }
    public string Sub { get; }
    public double Dim => W.Hidden ? 0.45 : 1;
    // State is carried by the glyph (eye / crossed-out eye, lock / open lock) and the accessible name, not by opacity alone.
    public string EyeGlyph => W.Hidden ? "" : "";
    public string LockGlyph => W.Locked ? "" : "";
    public string EyeName => (W.Hidden ? "Show " : "Hide ") + Title;
    public string LockName => (W.Locked ? "Unlock " : "Lock ") + Title;
    public double EyeOpacity => 0.9;
    public double LockOpacity => W.Locked ? 1 : 0.65;
    public override string ToString() => Title;   // the accessible name of the list row
    public LayerItem(Widget w) { W = w; Icon = EditorView.IconFor(w.Type); Title = EditorView.Describe(w); Sub = w.Type + (w.Group != "" ? " · group " + w.Group : ""); }
}

public partial class EditorView : UserControl
{
    public EditorModel Model { get; } = new();
    public Func<List<Theme>> GetThemes = () => new List<Theme>();
    public event Action<Theme> Saved;     // a theme was written to disk
    public event Action Deleted;          // a theme file was removed
    public event Action ViewChanged;      // live toggle, orientation or theme switch: host re-applies the screen setup
    public bool Live => LiveBtn.IsChecked == true;
    public bool IsLoadedOnce { get; private set; }

    double zoom = 1.4; bool fit = true, syncing;
    string curKey;
    (int w, int h) lastSize;
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromMilliseconds(250) };

    enum Mode { None, Move, Resize, Band }
    Mode mode; Point start; Rect origRect, band; int handle; bool moved;
    Dictionary<Widget, Point> orig = new(); Rect origBox; List<Widget> baseSel = new();
    readonly List<(bool vertical, double pos)> guides = new();
    Widget hover;

    static readonly Brush AccentBr = new SolidColorBrush(Color.FromRgb(0x4F, 0x9D, 0xFF));
    static readonly Brush AccentFill = new SolidColorBrush(Color.FromArgb(24, 0x4F, 0x9D, 0xFF));
    static readonly Brush GuideBr = new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0xA6));
    static readonly Brush HoverBr = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
    static readonly Brush Amber = new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x00));

    static readonly (string type, string glyph, string label)[] Kinds =
    {
        ("text", "T", "Text"), ("clock", "◷", "Clock"), ("bar", "▬", "Bar"), ("ring", "◯", "Ring"), ("graph", "∿", "Graph"),
        ("rect", "▭", "Rectangle"), ("image", "▣", "Photo"), ("gradient", "▤", "Gradient"), ("heart", "♥", "Heart"), ("brackets", "⌜⌟", "Corners"),
    };

    public static string IconFor(string type) => Array.Find(Kinds, k => k.type == type).glyph ?? "?";

    public static string Describe(Widget w)
    {
        if (!string.IsNullOrEmpty(w.Name)) return w.Name;
        string src = string.IsNullOrEmpty(w.Source) ? "" : (Sensors.Info(w.Source)?.Label ?? w.Source);
        switch (w.Type)
        {
            case "text": return string.IsNullOrEmpty(w.Source) ? "“" + Trunc(w.Text, 22) + "”" : "Text · " + src;
            case "clock": return "Clock · " + w.Format;
            case "image": return string.IsNullOrEmpty(w.Source) ? "Photo (none yet)" : "Photo · " + System.IO.Path.GetFileName(w.Source);
            default: return char.ToUpper(w.Type[0]) + w.Type.Substring(1) + (src != "" ? " · " + src : "");
        }
    }
    static string Trunc(string s, int n) => s.Length <= n ? s : s.Substring(0, n) + "…";

    public EditorView()
    {
        InitializeComponent();
        foreach (var z in new[] { "Fit", "100%", "150%", "200%", "300%" }) ZoomBox.Items.Add(z);
        ZoomBox.SelectedIndex = 0;
        BuildPalettes();
        Model.Changed += OnChanged;
        Model.SelectionChanged += OnSelection;
        tick.Tick += (s, e) => { if (IsVisible && mode == Mode.None && IsLoadedOnce) Redraw(); };
        tick.Start();
        CanvasScroll.SizeChanged += (s, e) => { if (fit) { ApplyFit(); Redraw(); } };
        PreviewKeyDown += OnKey;
        Over.MouseLeftButtonDown += Over_Down;
        Over.MouseMove += Over_Move;
        Over.MouseRightButtonDown += Over_RightDown;
        Over.MouseLeftButtonUp += (s, e) => EndDrag();
        Over.LostMouseCapture += (s, e) => EndDrag();
        Over.MouseLeave += (s, e) => { if (mode == Mode.None) { hover = null; DrawOverlay(); } };
        Over.PreviewMouseWheel += (s, e) =>
        {
            if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
            fit = false; zoom = Math.Max(0.5, Math.Min(4, zoom * (e.Delta > 0 ? 1.1 : 1 / 1.1)));
            syncing = true; ZoomBox.SelectedIndex = -1; syncing = false;
            Redraw(); e.Handled = true;
        };
    }

    // ---------- loading / saving ----------
    public bool Edit(Theme t)
    {
        if (!ConfirmLeave()) return false;
        curKey = t.BuiltIn ? "b:" + t.Name : t.FilePath;
        Model.Load(t, t.BuiltIn, t.FilePath);
        IsLoadedOnce = true;
        RefreshThemePick(); ViewChanged?.Invoke();
        return true;
    }

    public void EnsureLoaded(Theme fallback) { if (!IsLoadedOnce) Edit(fallback); }

    // Asks what to do with unsaved edits. Returns false if the user cancels.
    public bool ConfirmLeave()
    {
        if (!IsLoadedOnce || !Model.Dirty) return true;
        int r = Dialogs.Choose(Window.GetWindow(this), "Unsaved changes", $"Do you want to save your changes to “{Model.Working.Name}”?", "Save", "Don't save", "Cancel");
        if (r == 1) return true;       // discard
        return r == 0 && Save(false);  // save, or cancel/close
    }

    internal static string Sanitize(string n)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        return n.Trim().TrimEnd('.');
    }

    bool Save(bool asNew)
    {
        var owner = Window.GetWindow(this); var t = Model.Working;
        string name = t.Name;
        if (asNew || Model.BuiltIn || Model.FilePath == null)
        {
            name = NameDialog.Ask(owner, "Save theme", "Name for your theme", Model.BuiltIn ? t.Name + " copy" : t.Name);
            if (name == null) return false;
        }
        name = name.Trim();
        if (name.Length == 0 || Sanitize(name).Length == 0) { MessageBox.Show(owner, "Please give the theme a name.", "Save theme"); return false; }
        if (Themes.BuiltIn().Any(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
        { MessageBox.Show(owner, $"“{name}” is a built-in theme name. Pick another name.", "Save theme"); return false; }

        string path = System.IO.Path.Combine(Settings.ThemeDir, Sanitize(name) + ".json");
        bool same = string.Equals(path, Model.FilePath, StringComparison.OrdinalIgnoreCase);
        if (File.Exists(path) && !same &&
            Dialogs.Choose(owner, "Replace theme?", $"A theme named “{name}” already exists. Replacing it can't be undone.", "Replace", "Cancel") != 0) return false;

        t.Name = name; Model.Commit();
        try
        {
            Directory.CreateDirectory(Settings.ThemeDir);
            File.WriteAllText(path, t.ToJson());
            if (Model.FilePath != null && !same && !asNew && File.Exists(Model.FilePath)) File.Delete(Model.FilePath); // renamed
        }
        catch (Exception ex) { MessageBox.Show(owner, "Could not save: " + ex.Message, "Save theme"); return false; }

        curKey = path; Model.MarkSaved(path);
        var saved = Theme.FromJson(t.ToJson()); saved.FilePath = path;
        Saved?.Invoke(saved);
        RefreshThemePick();
        return true;
    }

    void Save_Click(object s, RoutedEventArgs e) => Save(false);
    void SaveAs_Click(object s, RoutedEventArgs e) => Save(true);

    void Delete_Click(object s, RoutedEventArgs e)
    {
        if (Model.BuiltIn || Model.FilePath == null) return;
        var owner = Window.GetWindow(this);
        if (Dialogs.Choose(owner, "Delete theme?", $"“{Model.Working.Name}” will be moved to the Recycle Bin, so you can still restore it.", "Delete", "Cancel") != 0) return;
        try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(Model.FilePath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
        catch (Exception ex) { MessageBox.Show(owner, ex.Message, "Delete theme"); return; }
        Deleted?.Invoke();
        var first = GetThemes().FirstOrDefault();
        if (first != null) { curKey = first.BuiltIn ? "b:" + first.Name : first.FilePath; Model.Load(first, first.BuiltIn, first.FilePath); }
        RefreshThemePick(); ViewChanged?.Invoke();
    }

    void New_Click(object s, RoutedEventArgs e)
    {
        var pop = new Popup { PlacementTarget = NewBtn, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        var sp = new StackPanel { Margin = new Thickness(6) };
        void Item(string text, Action act)
        {
            var b = new Button { Content = text, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2), Width = 230 };
            b.Click += (_, __) => { pop.IsOpen = false; act(); };
            sp.Children.Add(b);
        }
        Item("Blank · portrait 320×480", () => NewTheme(false));
        Item("Blank · landscape 480×320", () => NewTheme(true));
        Item("Copy of this theme", DuplicateTheme);
        pop.Child = new Border { Background = (Brush)Application.Current.Resources["Panel"], BorderBrush = (Brush)Application.Current.Resources["Line"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = sp, Margin = new Thickness(0, 4, 0, 0) };
        pop.IsOpen = true;
    }

    public void NewTheme(bool landscape)
    {
        if (!ConfirmLeave()) return;
        var t = new Theme { Name = "Untitled", Width = landscape ? 480 : 320, Height = landscape ? 320 : 480 };
        curKey = null; Model.Load(t, false, null); IsLoadedOnce = true;
        RefreshThemePick(); ViewChanged?.Invoke();
    }

    void DuplicateTheme()
    {
        if (!ConfirmLeave()) return;
        var t = Model.Working.Clone(); t.Name = Model.Working.Name + " copy";
        curKey = null; Model.Load(t, false, null); Model.ForceDirty();
        RefreshThemePick(); ViewChanged?.Invoke();
    }

    void RefreshThemePick()
    {
        syncing = true;
        var items = new List<PickItem>();
        bool unsaved = curKey == null;
        if (unsaved) items.Add(new PickItem { Label = Model.Working.Name + "  · new", Unsaved = true });
        foreach (var t in GetThemes())
            items.Add(new PickItem { T = t, Key = t.BuiltIn ? "b:" + t.Name : t.FilePath, Label = t.Name + (t.BuiltIn ? " (built-in)" : "") });
        ThemePick.ItemsSource = items;
        ThemePick.SelectedItem = unsaved ? items[0] : items.Find(i => i.Key == curKey);
        syncing = false;
    }

    void ThemePick_Changed(object s, SelectionChangedEventArgs e)
    {
        if (syncing || ThemePick.SelectedItem is not PickItem it || it.Unsaved || it.Key == curKey) return;
        if (!ConfirmLeave()) { RefreshThemePick(); return; }
        curKey = it.Key; Model.Load(it.T, it.T.BuiltIn, it.T.FilePath); ViewChanged?.Invoke();
    }

    // ---------- model events ----------
    void OnChanged()
    {
        if (fit) ApplyFit();
        RefreshLayers(); Redraw(); UpdateChrome(); RefreshGeom(); UpdateStatus();
        var size = (Model.Working.Width, Model.Working.Height);
        if (size != lastSize) { lastSize = size; ViewChanged?.Invoke(); }
    }

    void OnSelection()
    {
        AlignBar.Visibility = Model.Selection.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AlignLbl.Text = Model.Selection.Count > 1 ? "ALIGN" : "ALIGN ON THE SCREEN";
        DistH.Visibility = DistV.Visibility = Model.Selection.Count > 2 ? Visibility.Visible : Visibility.Collapsed;   // spacing out needs three
        RebuildProps(); if (!syncing) SyncLayerSelection(); DrawOverlay(); UpdateStatus();
    }

    void UpdateChrome()
    {
        UndoBtn.IsEnabled = Model.CanUndo; RedoBtn.IsEnabled = Model.CanRedo;
        DeleteBtn.IsEnabled = !Model.BuiltIn && Model.FilePath != null;
        bool dirty = Model.Dirty && !Model.BuiltIn;
        SaveBtn.Content = dirty ? "Save ●" : "Save";   // unsaved state lives in the toolbar, not only in the status bar
        SaveBtn.Foreground = dirty ? Amber : (Brush)Application.Current.Resources["Fg"];
        StateText.Text = Model.BuiltIn ? "Built-in · Save makes your own copy" : Model.FilePath == null ? "New theme · not saved yet" : Model.Dirty ? "● Unsaved changes" : "Saved";
        StateText.Foreground = Model.Dirty && !Model.BuiltIn ? Amber : (Brush)Application.Current.Resources["Dim"];
    }

    void UpdateStatus()
    {
        var s = Model.Selection; var t = Model.Working;
        if (s.Count == 0) Status.Text = $"{t.Name} · {t.Width}×{t.Height} · {t.Widgets.Count} widgets · click a widget to edit it, drag on empty space to select several";
        else if (s.Count == 1) { var w = s[0]; Status.Text = $"{Describe(w)} · x {w.X:0.#}  y {w.Y:0.#} · {w.W:0.#}×{w.H:0.#}   (Alt+click inside a group picks one widget)"; }
        else Status.Text = $"{s.Count} selected · drag to move together · Ctrl+G groups them";
    }

    // ---------- drawing ----------
    void ApplyFit()
    {
        var t = Model.Working; double aw = CanvasScroll.ActualWidth - 70, ah = CanvasScroll.ActualHeight - 70;
        if (aw < 60 || ah < 60) return;
        zoom = Math.Max(0.5, Math.Min(3, Math.Floor(Math.Min(aw / t.Width, ah / t.Height) * 20) / 20));
    }

    void Redraw()
    {
        var bmp = Renderer.Render(Model.Working, zoom);
        Shot.Source = bmp; Over.Width = bmp.PixelWidth; Over.Height = bmp.PixelHeight;
        DrawOverlay();
    }

    void Zoom_Changed(object s, SelectionChangedEventArgs e)
    {
        if (syncing || ZoomBox.SelectedItem is not string z) return;
        if (z == "Fit") { fit = true; ApplyFit(); } else { fit = false; zoom = double.Parse(z.TrimEnd('%')) / 100; }
        Redraw();
    }

    Rectangle Box(double x, double y, double w, double h, Brush stroke, double th, Brush fill = null, bool dash = false)
    {
        var r = new Rectangle { Width = Math.Max(0, w), Height = Math.Max(0, h), Stroke = stroke, StrokeThickness = th, Fill = fill, IsHitTestVisible = false };
        if (dash) r.StrokeDashArray = new DoubleCollection { 4, 3 };
        Canvas.SetLeft(r, x); Canvas.SetTop(r, y); Over.Children.Add(r); return r;
    }

    static Point[] HandlePoints(Rect r) => new[]
    {
        r.TopLeft, new Point(r.X + r.Width / 2, r.Y), r.TopRight, new Point(r.Right, r.Y + r.Height / 2),
        r.BottomRight, new Point(r.X + r.Width / 2, r.Bottom), r.BottomLeft, new Point(r.X, r.Y + r.Height / 2),
    };

    void DrawOverlay()
    {
        Over.Children.Clear(); double z = zoom; var t = Model.Working;
        Box(0, 0, t.Width * z, t.Height * z, new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1);
        if (hover != null && !Model.Selection.Contains(hover)) Box(hover.X * z, hover.Y * z, hover.W * z, hover.H * z, HoverBr, 1);
        foreach (var w in Model.Selection) Box(w.X * z, w.Y * z, w.W * z, w.H * z, AccentBr, 1.5, AccentFill);
        if (Model.Selection.Count > 1) { var b = Model.SelectionBox; Box(b.X * z, b.Y * z, b.Width * z, b.Height * z, Brushes.White, 1, null, true); }
        if (Model.Selection.Count == 1 && !Model.Selection[0].Locked)
            foreach (var p in HandlePoints(new Rect(Model.Selection[0].X, Model.Selection[0].Y, Model.Selection[0].W, Model.Selection[0].H)))
                Box(p.X * z - 4, p.Y * z - 4, 8, 8, AccentBr, 1.5, Brushes.White);
        foreach (var (vertical, pos) in guides)
        {
            var l = vertical ? new Line { X1 = pos * z, X2 = pos * z, Y1 = 0, Y2 = t.Height * z } : new Line { Y1 = pos * z, Y2 = pos * z, X1 = 0, X2 = t.Width * z };
            l.Stroke = GuideBr; l.StrokeThickness = 1; l.IsHitTestVisible = false; Over.Children.Add(l);
        }
        if (mode == Mode.Band) Box(band.X * z, band.Y * z, band.Width * z, band.Height * z, AccentBr, 1, AccentFill, true);
    }

    // ---------- canvas interaction ----------
    Point P(MouseEventArgs e) { var p = e.GetPosition(Over); return new Point(p.X / zoom, p.Y / zoom); }
    static bool Mod(ModifierKeys k) => Keyboard.Modifiers.HasFlag(k);

    Widget HitTest(Point p)
    {
        var l = Model.Working.Widgets;
        for (int i = l.Count - 1; i >= 0; i--)
        {
            var w = l[i]; if (w.Hidden || w.Locked) continue;
            if (p.X >= w.X - 1 && p.X <= w.X + w.W + 1 && p.Y >= w.Y - 1 && p.Y <= w.Y + w.H + 1) return w;
        }
        return null;
    }

    int HitHandle(Point p)
    {
        if (Model.Selection.Count != 1 || Model.Selection[0].Locked) return -1;
        var w = Model.Selection[0]; var pts = HandlePoints(new Rect(w.X, w.Y, w.W, w.H));
        for (int i = 0; i < pts.Length; i++)
            if (Math.Abs(p.X - pts[i].X) * zoom <= 7 && Math.Abs(p.Y - pts[i].Y) * zoom <= 7) return i;
        return -1;
    }

    static Cursor HandleCursor(int h) => h is 0 or 4 ? Cursors.SizeNWSE : h is 2 or 6 ? Cursors.SizeNESW : h is 1 or 5 ? Cursors.SizeNS : Cursors.SizeWE;

    void Over_Down(object s, MouseButtonEventArgs e)
    {
        Over.Focus(); start = P(e); moved = false; guides.Clear();
        bool add = Mod(ModifierKeys.Shift) || Mod(ModifierKeys.Control), alt = Mod(ModifierKeys.Alt);
        if (!add) { int h = HitHandle(start); if (h >= 0) { Over.CaptureMouse(); mode = Mode.Resize; handle = h; var w = Model.Selection[0]; origRect = new Rect(w.X, w.Y, w.W, w.H); return; } }

        var hit = HitTest(start);
        if (hit != null)
        {
            if (add)
            {
                var sel = Model.Selection.ToList(); var grp = Model.Expand(new[] { hit });
                if (sel.Contains(hit)) sel.RemoveAll(grp.Contains); else sel.AddRange(grp.Where(x => !sel.Contains(x)));
                Model.Select(sel, false);
                if (!Model.Selection.Contains(hit)) return;
            }
            else if (!Model.Selection.Contains(hit)) Model.Select(new[] { hit }, !alt);
            else if (alt && Model.Selection.Count > 1) Model.Select(new[] { hit }, false);
            Over.CaptureMouse(); mode = Mode.Move;
            orig = Model.Selection.ToDictionary(w => w, w => new Point(w.X, w.Y)); origBox = Model.SelectionBox;
            return;
        }
        baseSel = add ? Model.Selection.ToList() : new List<Widget>();
        if (!add) Model.Select(Array.Empty<Widget>());
        Over.CaptureMouse(); mode = Mode.Band; band = new Rect(start, start);
    }

    void Over_Move(object s, MouseEventArgs e)
    {
        var p = P(e);
        if (mode == Mode.None)
        {
            int h = HitHandle(p); var hit = HitTest(p);
            Over.Cursor = h >= 0 ? HandleCursor(h) : hit != null ? Cursors.SizeAll : Cursors.Arrow;
            if (hit != hover) { hover = hit; DrawOverlay(); }
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed) { EndDrag(); return; }
        if (mode == Mode.Move) DoMove(p);
        else if (mode == Mode.Resize) DoResize(p);
        else { band = new Rect(start, p); DrawOverlay(); }
    }

    // Right-click: every command is also reachable here (and by keyboard), not only through toolbar buttons.
    void Over_RightDown(object s, MouseButtonEventArgs e)
    {
        Over.Focus();
        var hit = HitTest(P(e));
        if (hit != null && !Model.Selection.Contains(hit)) Model.Select(new[] { hit }, !Mod(ModifierKeys.Alt));
        Over.ContextMenu = BuildMenu();
    }

    ContextMenu BuildMenu()
    {
        var m = new ContextMenu(); var sel = Model.Selection; bool any = sel.Count > 0;
        void Item(string header, string gesture, Action act, bool enabled = true)
        {
            var mi = new MenuItem { Header = header, InputGestureText = gesture, IsEnabled = enabled };
            mi.Click += (_, __) => act(); m.Items.Add(mi);
        }
        Item("Duplicate", "Ctrl+D", Model.Duplicate, any); Item("Copy", "Ctrl+C", Model.Copy, any);
        Item("Paste", "Ctrl+V", Model.Paste, Model.CanPaste); Item("Delete", "Del", Model.DeleteSelected, any);
        m.Items.Add(new Separator());
        Item("Group", "Ctrl+G", Model.Group, sel.Count > 1); Item("Ungroup", "Ctrl+Shift+G", Model.Ungroup, sel.Any(w => w.Group != ""));
        m.Items.Add(new Separator());
        Item("Bring forward", "]", () => Model.Reorder(1), any); Item("Send backward", "[", () => Model.Reorder(-1), any);
        Item("Bring to front", "Ctrl+]", Model.ToFront, any); Item("Send to back", "Ctrl+[", Model.ToBack, any);
        m.Items.Add(new Separator());
        bool hidden = any && sel.All(w => w.Hidden), locked = any && sel.All(w => w.Locked);
        Item(hidden ? "Show" : "Hide", "", () => { foreach (var w in sel) w.Hidden = !hidden; Model.Commit(); }, any);
        Item(locked ? "Unlock" : "Lock", "", () => { foreach (var w in sel) w.Locked = !locked; Model.Commit(); }, any);
        return m;
    }

    void DoMove(Point p)
    {
        double dx = p.X - start.X, dy = p.Y - start.Y;
        if (!moved && Math.Abs(dx * zoom) < 3 && Math.Abs(dy * zoom) < 3) return;
        moved = true;
        if (Mod(ModifierKeys.Shift)) { if (Math.Abs(dx) > Math.Abs(dy)) dy = 0; else dx = 0; }
        guides.Clear();
        if (SnapBox.IsChecked == true && !Mod(ModifierKeys.Alt))
        {
            double thr = 6 / zoom; var box = new Rect(origBox.X + dx, origBox.Y + dy, origBox.Width, origBox.Height);
            double sx = EditorModel.SnapDelta(new[] { box.Left, box.Left + box.Width / 2, box.Right }, Model.TargetsX(Model.Selection), thr, out double gx);
            double sy = EditorModel.SnapDelta(new[] { box.Top, box.Top + box.Height / 2, box.Bottom }, Model.TargetsY(Model.Selection), thr, out double gy);
            if (!double.IsNaN(gx)) { dx += sx; guides.Add((true, gx)); }
            if (!double.IsNaN(gy)) { dy += sy; guides.Add((false, gy)); }
        }
        dx = Math.Round(dx); dy = Math.Round(dy);
        foreach (var kv in orig) { kv.Key.X = Math.Round(kv.Value.X + dx); kv.Key.Y = Math.Round(kv.Value.Y + dy); }
        Redraw(); RefreshGeom(); UpdateStatus();
    }

    void DoResize(Point p)
    {
        moved = true;
        var w = Model.Selection[0]; var r = origRect;
        double l = r.Left, t = r.Top, rt = r.Right, b = r.Bottom, px = p.X, py = p.Y;
        guides.Clear();
        if (SnapBox.IsChecked == true && !Mod(ModifierKeys.Alt))
        {
            double thr = 6 / zoom;
            if (handle != 1 && handle != 5) { double d = EditorModel.SnapDelta(new[] { px }, Model.TargetsX(Model.Selection), thr, out double g); if (!double.IsNaN(g)) { px += d; guides.Add((true, g)); } }
            if (handle != 3 && handle != 7) { double d = EditorModel.SnapDelta(new[] { py }, Model.TargetsY(Model.Selection), thr, out double g); if (!double.IsNaN(g)) { py += d; guides.Add((false, g)); } }
        }
        switch (handle)
        {
            case 0: l = px; t = py; break; case 1: t = py; break; case 2: rt = px; t = py; break; case 3: rt = px; break;
            case 4: rt = px; b = py; break; case 5: b = py; break; case 6: l = px; b = py; break; case 7: l = px; break;
        }
        if (Mod(ModifierKeys.Shift) && handle is 0 or 2 or 4 or 6)
        {
            double ratio = r.Width / Math.Max(1, r.Height), nw = rt - l, nh = b - t;
            if (nw / ratio > nh) nh = nw / ratio; else nw = nh * ratio;
            if (handle is 0 or 6) l = rt - nw; else rt = l + nw;
            if (handle is 0 or 2) t = b - nh; else b = t + nh;
        }
        const double min = 4;
        if (rt - l < min) { if (handle is 0 or 6 or 7) l = rt - min; else rt = l + min; }
        if (b - t < min) { if (handle is 0 or 1 or 2) t = b - min; else b = t + min; }
        w.X = Math.Round(l); w.Y = Math.Round(t); w.W = Math.Round(rt - l); w.H = Math.Round(b - t);
        Redraw(); RefreshGeom(); UpdateStatus();
    }

    void EndDrag()
    {
        if (mode == Mode.None) return;
        var m = mode; mode = Mode.None;
        if (Over.IsMouseCaptured) Over.ReleaseMouseCapture();
        guides.Clear();
        if (m == Mode.Band)
        {
            if (band.Width * zoom > 3 || band.Height * zoom > 3)
            {
                var hits = Model.Working.Widgets.Where(w => !w.Hidden && !w.Locked && new Rect(w.X, w.Y, w.W, w.H).IntersectsWith(band));
                Model.Select(baseSel.Concat(hits));
            }
            DrawOverlay();
        }
        else if (moved) Model.Commit();
        else DrawOverlay();
        moved = false; UpdateStatus();
    }

    // ---------- keyboard ----------
    bool Typing() => Keyboard.FocusedElement is TextBox or ComboBox;

    void OnKey(object s, KeyEventArgs e)
    {
        bool ctrl = Mod(ModifierKeys.Control), shift = Mod(ModifierKeys.Shift);
        Key k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (ctrl && k == Key.S) { Save(shift); e.Handled = true; return; }
        if (Typing()) return;
        double step = shift ? 10 : 1; bool hasSel = Model.Selection.Count > 0;
        switch (k)
        {
            case Key.Delete: case Key.Back: Model.DeleteSelected(); break;
            case Key.Left when hasSel: Model.Nudge(-step, 0); break;
            case Key.Right when hasSel: Model.Nudge(step, 0); break;
            case Key.Up when hasSel: Model.Nudge(0, -step); break;
            case Key.Down when hasSel: Model.Nudge(0, step); break;
            case Key.Escape: Model.Select(Array.Empty<Widget>()); break;
            case Key.Z when ctrl: if (shift) Model.Redo(); else Model.Undo(); break;
            case Key.Y when ctrl: Model.Redo(); break;
            case Key.D when ctrl: Model.Duplicate(); break;
            case Key.G when ctrl: if (shift) Model.Ungroup(); else Model.Group(); break;
            case Key.C when ctrl: Model.Copy(); break;
            case Key.X when ctrl: Model.Cut(); break;
            case Key.V when ctrl: Model.Paste(); break;
            case Key.A when ctrl: Model.Select(Model.Working.Widgets.Where(w => !w.Hidden && !w.Locked), false); break;
            case Key.OemCloseBrackets when hasSel: if (ctrl) Model.ToFront(); else Model.Reorder(1); break;
            case Key.OemOpenBrackets when hasSel: if (ctrl) Model.ToBack(); else Model.Reorder(-1); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------- toolbar / left panel ----------
    void Undo_Click(object s, RoutedEventArgs e) => Model.Undo();
    void Redo_Click(object s, RoutedEventArgs e) => Model.Redo();
    void Align_Click(object s, RoutedEventArgs e) => Model.Align((string)((Button)s).Tag);
    void Distribute_Click(object s, RoutedEventArgs e) => Model.Distribute((string)((Button)s).Tag == "h");
    void Forward_Click(object s, RoutedEventArgs e) => Model.Reorder(1);
    void Backward_Click(object s, RoutedEventArgs e) => Model.Reorder(-1);
    void Dup_Click(object s, RoutedEventArgs e) => Model.Duplicate();
    void Del_Click(object s, RoutedEventArgs e) => Model.DeleteSelected();
    void Live_Click(object s, RoutedEventArgs e) => ViewChanged?.Invoke();
    void Demo_Click(object s, RoutedEventArgs e) => SimHubSource.Demo = DemoBox.IsChecked == true;

    Button Chip(string glyph, string text)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe UI Symbol"), Width = 20, Foreground = AccentBr, VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = text, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = sp, Width = 102, MinHeight = 30, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(7, 6, 2, 6), HorizontalContentAlignment = HorizontalAlignment.Left };
        System.Windows.Automation.AutomationProperties.SetName(b, text);   // the content is a stack of text blocks, which has no name of its own
        return b;
    }

    void BuildPalettes()
    {
        foreach (var (type, glyph, label) in Kinds)
        {
            var ty = type; var b = Chip(glyph, label); b.Click += (s, e) => AddWidget(ty); AddPalette.Children.Add(b);
        }
        void Preset(string glyph, string label, Func<Theme, List<Widget>> make, bool back = false)
        {
            var b = Chip(glyph, label);
            b.Click += (s, e) => Model.Add(make(Model.Working), back);
            PresetPalette.Children.Add(b);
        }
        double Y(Theme t, double h) => Math.Round((t.Height - h) / 2) + (t.Widgets.Count % 4) * 14 - 20;
        Preset("▬", "Stat block", t => WidgetFactory.StatBlock(20, Y(t, 72), t.Width - 40));
        Preset("◯", "Ring gauge", t => WidgetFactory.RingGauge(Math.Round((t.Width - 120) / 2.0), Y(t, 150)));
        Preset("∿", "Graph panel", t => WidgetFactory.GraphPanel(20, Y(t, 96), t.Width - 40));
        Preset("◷", "Clock + date", t => WidgetFactory.ClockDate(0, Y(t, 80), t.Width));
        Preset("▣", "Photo bg", t => WidgetFactory.PhotoBackdrop(t.Width, t.Height), true);
    }

    void AddWidget(string type)
    {
        var t = Model.Working; var w = WidgetFactory.New(type);
        w.W = Math.Min(w.W, t.Width);
        w.X = Math.Round((t.Width - w.W) / 2); w.Y = Math.Round((t.Height - w.H) / 2) + (t.Widgets.Count % 5) * 14 - 28;
        Model.Add(new[] { w });
    }

    // ---------- layers ----------
    void RefreshLayers()
    {
        syncing = true;
        var items = Model.Working.Widgets.AsEnumerable().Reverse().Select(w => new LayerItem(w)).ToList();
        Layers.ItemsSource = items;
        foreach (var it in items) if (Model.Selection.Contains(it.W)) Layers.SelectedItems.Add(it);
        syncing = false;
    }

    void SyncLayerSelection()
    {
        syncing = true;
        Layers.SelectedItems.Clear();
        foreach (var it in Layers.Items.Cast<LayerItem>()) if (Model.Selection.Contains(it.W)) Layers.SelectedItems.Add(it);
        syncing = false;
    }

    void Layers_Changed(object s, SelectionChangedEventArgs e)
    {
        if (syncing) return;
        syncing = true;
        try { Model.Select(Layers.SelectedItems.Cast<LayerItem>().Select(i => i.W), false); }
        finally { syncing = false; }
    }

    void LayerEye_Click(object s, RoutedEventArgs e) { var it = (LayerItem)((FrameworkElement)s).DataContext; it.W.Hidden = !it.W.Hidden; Model.Commit(); }
    void LayerLock_Click(object s, RoutedEventArgs e) { var it = (LayerItem)((FrameworkElement)s).DataContext; it.W.Locked = !it.W.Locked; Model.Commit(); }
}
