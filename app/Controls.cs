using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace BetterTurmo;

// Number box: type a value, use Up/Down (Shift = x10) or the mouse wheel; Committed fires on every real change.
public class NumField : TextBox
{
    public double Step = 1, Min = -100000, Max = 100000;
    public int Decimals;
    public event Action<double> Committed;
    double val;

    public NumField()
    {
        Style = (Style)Application.Current.FindResource(typeof(TextBox));
        MinWidth = 40;
        GotKeyboardFocus += (s, e) => SelectAll();
        LostKeyboardFocus += (s, e) => CommitText();
        PreviewKeyDown += (s, e) =>
        {
            double mult = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
            if (e.Key == Key.Enter) { CommitText(); SelectAll(); e.Handled = true; }
            else if (e.Key == Key.Up) { Push(val + Step * mult); e.Handled = true; }
            else if (e.Key == Key.Down) { Push(val - Step * mult); e.Handled = true; }
            else if (e.Key == Key.Escape) { Text = Fmt(val); e.Handled = true; }
        };
        PreviewMouseWheel += (s, e) =>
        {
            if (!IsKeyboardFocusWithin) return;
            Push(val + (e.Delta > 0 ? Step : -Step) * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1));
            e.Handled = true;
        };
    }

    public double Value { get => val; set { val = Clamp(value); Text = Fmt(val); } }   // programmatic: no event

    public void Push(double v)
    {
        v = Clamp(v);
        if (Math.Abs(v - val) < 1e-9) { Text = Fmt(val); return; }
        val = v; Text = Fmt(v); Committed?.Invoke(v);
    }

    void CommitText()
    {
        if (double.TryParse(Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) Push(v);
        Text = Fmt(val);
    }

    double Clamp(double v) => Math.Max(Min, Math.Min(Max, v));
    string Fmt(double v) => v.ToString(Decimals > 0 ? "0." + new string('#', Decimals) : "0", CultureInfo.InvariantCulture);
}

// Swatch button that opens a small picker: hex box, alpha slider, palette, and the system colour dialog.
public class ColorField : Button
{
    public event Action<string> ColorChanged;
    string hex = "#FFFFFF";
    readonly Border swatch = new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x40, 0x52)) };
    readonly TextBlock label = new() { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontFamily = new FontFamily("Consolas") };
    readonly Popup pop = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom };
    readonly TextBox hexBox = new() { Width = 110, FontFamily = new FontFamily("Consolas") };
    readonly Slider alpha = new() { Minimum = 0, Maximum = 255, Width = 150, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    bool updating;

    static readonly string[] Palette =
    {
        "#FFFFFF", "#E0E0E0", "#8A8F9C", "#2A2E3A", "#171A23", "#0F1117", "#050505", "#000000",
        "#4F9DFF", "#50A0FF", "#00D4FF", "#78DC8C", "#00FF88", "#30A46C", "#34D399", "#A3E635",
        "#FFB300", "#FFAA46", "#FB923C", "#FFD60A", "#FF2A2A", "#E5484D", "#FF6A6A", "#FF5C8A",
        "#F472B6", "#FFD1DC", "#BE78FF", "#A78BFA", "#7C3AED", "#100408", "#80000000", "#00000000",
    };

    static Brush Checker()
    {
        var g = new DrawingGroup();
        g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)), null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        g.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)), null, new GeometryGroup { Children = { new RectangleGeometry(new Rect(0, 0, 4, 4)), new RectangleGeometry(new Rect(4, 4, 4, 4)) } }));
        var b = new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute };
        b.Freeze(); return b;
    }

    public static string Norm(string s)
    {
        try
        {
            var c = (Color)ColorConverter.ConvertFromString((s ?? "").Trim());
            return c.A == 255 ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
        }
        catch { return null; }
    }

    public ColorField()
    {
        Style = (Style)Application.Current.FindResource(typeof(Button));
        HorizontalContentAlignment = HorizontalAlignment.Left; Padding = new Thickness(6, 4, 10, 4);
        var host = new Grid(); host.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), Background = Checker() });
        host.Children.Add(swatch);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(host); row.Children.Add(label);
        Content = row;

        var panel = new StackPanel { Margin = new Thickness(10) };
        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(hexBox); top.Children.Add(alpha);
        panel.Children.Add(top);
        var grid = new WrapPanel { Width = 8 * 30 + 4, Margin = new Thickness(0, 10, 0, 6) };
        foreach (var p in Palette)
        {
            var color = p;
            var host2 = new Grid { Margin = new Thickness(2) };
            host2.Children.Add(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(4), Background = Checker() });
            var b = new Button { Width = 24, Height = 24, Padding = new Thickness(0), ToolTip = color, Cursor = Cursors.Hand };
            b.Template = SwatchTemplate((Color)ColorConverter.ConvertFromString(color));
            b.Click += (s, e) => Apply(color);
            host2.Children.Add(b); grid.Children.Add(host2);
        }
        panel.Children.Add(grid);
        var more = new Button { Content = "More colours…", HorizontalAlignment = HorizontalAlignment.Left };
        more.Click += (s, e) =>
        {
            using var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true };
            var cur = (Color)ColorConverter.ConvertFromString(hex);
            dlg.Color = System.Drawing.Color.FromArgb(cur.R, cur.G, cur.B);
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) Apply(Norm($"#{(byte)alpha.Value:X2}{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}"));
        };
        panel.Children.Add(more);
        pop.Child = new Border { Background = (Brush)Application.Current.Resources["Panel"], BorderBrush = (Brush)Application.Current.Resources["Line"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = panel, Margin = new Thickness(0, 4, 0, 0) };
        pop.PlacementTarget = this;

        Click += (s, e) =>
        {
            // Right-align the picker with the swatch so it stays inside narrow side panels.
            pop.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            pop.HorizontalOffset = -Math.Max(0, pop.Child.DesiredSize.Width - ActualWidth);
            pop.IsOpen = true;
        };
        hexBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Apply(hexBox.Text); e.Handled = true; } };
        hexBox.LostKeyboardFocus += (s, e) => { if (hexBox.Text != hex) Apply(hexBox.Text); };
        alpha.ValueChanged += (s, e) =>
        {
            if (updating) return;
            var c = (Color)ColorConverter.ConvertFromString(hex);
            Apply(Norm($"#{(byte)alpha.Value:X2}{c.R:X2}{c.G:X2}{c.B:X2}"));
        };
        Refresh();
    }

    static ControlTemplate SwatchTemplate(Color c)
    {
        var t = new ControlTemplate(typeof(Button));
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.BackgroundProperty, new SolidColorBrush(c));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        f.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(0x3A, 0x40, 0x52)));
        f.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        t.VisualTree = f; return t;
    }

    public string Hex { get => hex; set { var h = Norm(value); if (h != null) { hex = h; Refresh(); } } }

    void Apply(string h)
    {
        var n = Norm(h); if (n == null) { hexBox.Text = hex; return; }
        hex = n; Refresh(); ColorChanged?.Invoke(hex);
    }

    void Refresh()
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        swatch.Background = new SolidColorBrush(c);
        label.Text = hex;
        updating = true; hexBox.Text = hex; alpha.Value = c.A; updating = false;
    }
}

public static class NameDialog
{
    public static string Ask(Window owner, string title, string prompt, string def)
    {
        var win = new Window
        {
            Title = title, Width = 400, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = (Brush)Application.Current.Resources["Panel"], Foreground = (Brush)Application.Current.Resources["Fg"], FontFamily = new FontFamily("Segoe UI"),
        };
        var box = new TextBox { Text = def, Margin = new Thickness(0, 8, 0, 14) };
        var ok = new Button { Content = "Save", IsDefault = true, Padding = new Thickness(18, 7, 18, 7), Margin = new Thickness(8, 0, 0, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new Thickness(18, 7, 18, 7) };
        ok.Click += (s, e) => win.DialogResult = true;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(ok);
        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock { Text = prompt });
        root.Children.Add(box); root.Children.Add(buttons);
        win.Content = root;
        win.Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
        return win.ShowDialog() == true ? box.Text : null;
    }
}
