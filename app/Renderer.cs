using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace BetterTurmo;

public static class Renderer
{
    static readonly Dictionary<string, Brush> brushes = new();
    static Brush B(string hex)
    {
        if (brushes.TryGetValue(hex, out var c)) return c;
        try { c = (Brush)new BrushConverter().ConvertFromString(hex); c.Freeze(); } catch { c = Brushes.White; }
        return brushes[hex] = c;
    }
    static Color C(string hex) { try { return (Color)ColorConverter.ConvertFromString(hex); } catch { return Colors.White; } }

    static double Value(Widget w) => Sensors.Value.TryGetValue(w.Source ?? "", out var v) ? v : double.NaN;

    static double Frac(Widget w)
    {
        double v = Value(w); if (double.IsNaN(v)) return 0;
        double span = w.Max - w.Min;
        return span <= 0 ? 0 : Math.Max(0, Math.Min(1, (v - w.Min) / span));
    }

    // Status colouring: base colour, amber past Warn, red past Crit (same rule as the Dashboard console).
    static string Col(Widget w)
    {
        double v = Value(w);
        if (!double.IsNaN(v))
        {
            if (w.Crit > 0 && v >= w.Crit) return "#FF2A2A";
            if (w.Warn > 0 && v >= w.Warn) return "#FFB300";
        }
        return w.Color;
    }

    static Typeface Face(Widget w) => new(new FontFamily(w.Font), w.Italic ? FontStyles.Italic : FontStyles.Normal, w.Bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);

    static FormattedText Text(string s, Widget w, Brush br) => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face(w), w.FontSize, br, 1.0)
    {
        MaxTextWidth = Math.Max(1, w.W), Trimming = TextTrimming.None, // no height cap: WPF drops lines taller than MaxTextHeight
        TextAlignment = w.Align == "Center" ? TextAlignment.Center : w.Align == "Right" ? TextAlignment.Right : TextAlignment.Left
    };

    static string Label(Widget w)
    {
        string s;
        if (w.Type == "clock")
        {
            try
            {
                var now = string.IsNullOrEmpty(w.Zone) ? DateTime.Now : TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(w.Zone));
                s = now.ToString(w.Format, CultureInfo.CurrentCulture);
            }
            catch { s = "?"; }
        }
        else if (string.IsNullOrEmpty(w.Source)) s = w.Text;
        else if (Sensors.IsText(w.Source))   // gear, lap times, game name
        {
            if (!Sensors.Text.TryGetValue(w.Source, out var tv)) s = "--";
            else { try { s = string.Format(w.Format, tv); } catch { s = tv; } }
        }
        else
        {
            double v = Value(w);
            if (double.IsNaN(v)) s = "--";
            else { try { s = string.Format(w.Format, v); } catch { s = v.ToString("F0"); } }
        }
        if (w.Spacing > 0 && s.Length > 1)
            s = string.Join(new string(' ', (int)Math.Max(1, Math.Round(w.Spacing))), s.ToCharArray());
        return s;
    }

    static void Draw(DrawingContext dc, Theme t)
    {
        dc.DrawRectangle(B(t.Background), null, new Rect(0, 0, t.Width, t.Height));
        foreach (var w in t.Widgets)
        {
            if (w.Hidden) continue;
            var r = new Rect(w.X, w.Y, Math.Max(0, w.W), Math.Max(0, w.H));
            var pen = string.IsNullOrEmpty(w.BorderColor) ? null : new Pen(B(w.BorderColor), w.BorderWidth);
            bool faded = w.Opacity < 0.999;
            if (faded) dc.PushOpacity(Math.Max(0, w.Opacity));
            switch (w.Type)
            {
                case "text":
                case "clock":
                    string s = Label(w);
                    if (w.Shadow) dc.DrawText(Text(s, w, new SolidColorBrush(Color.FromArgb(150, 0, 0, 0))), new Point(w.X + 1.5, w.Y + 1.5));
                    dc.DrawText(Text(s, w, B(Col(w))), new Point(w.X, w.Y));
                    break;
                case "rect":
                    dc.DrawRoundedRectangle(B(w.Color), pen, r, w.Radius, w.Radius);
                    break;
                case "gradient":
                    dc.DrawRectangle(new LinearGradientBrush(C(w.Color), C(w.Color2), w.Angle), pen, r);
                    break;
                case "brackets":
                    Brackets(dc, new Pen(B(w.Color), w.BorderWidth), r, w.Thickness);
                    break;
                case "bar":
                    dc.DrawRoundedRectangle(B(w.Color2), null, r, w.Radius, w.Radius);
                    if (w.Vertical)
                    {
                        double fh = r.Height * Frac(w);
                        if (fh > 0.5) dc.DrawRoundedRectangle(B(Col(w)), null, new Rect(r.X, r.Bottom - fh, r.Width, fh), w.Radius, w.Radius);
                    }
                    else
                    {
                        double fw = r.Width * Frac(w);
                        if (fw > 0.5) dc.DrawRoundedRectangle(B(Col(w)), null, new Rect(r.X, r.Y, fw, r.Height), w.Radius, w.Radius);
                    }
                    break;
                case "ring": Ring(dc, w, r); break;
                case "graph": Graph(dc, w, r); break;
                case "heart": Heart(dc, w, r); break;
                case "image": Image(dc, w, r); break;
                case "web":   // a live web page (Text = address), see WebCapture
                    dc.DrawRectangle(B(string.IsNullOrEmpty(w.Color2) ? "#000000" : w.Color2), null, r);
                    if (WebCapture.Latest != null)
                    {
                        double z = Math.Max(1, w.Zoom);   // enlarge around the page centre (the map keeps the player there)
                        dc.PushClip(new RectangleGeometry(r));
                        dc.DrawImage(WebCapture.Latest, new Rect(r.X - r.Width * (z - 1) / 2, r.Y - r.Height * (z - 1) / 2, r.Width * z, r.Height * z));
                        dc.Pop();
                    }
                    break;
            }
            if (faded) dc.Pop();
        }
    }

    static void Brackets(DrawingContext dc, Pen p, Rect r, double l)
    {
        dc.DrawLine(p, r.TopLeft, new Point(r.Left + l, r.Top)); dc.DrawLine(p, r.TopLeft, new Point(r.Left, r.Top + l));
        dc.DrawLine(p, r.TopRight, new Point(r.Right - l, r.Top)); dc.DrawLine(p, r.TopRight, new Point(r.Right, r.Top + l));
        dc.DrawLine(p, r.BottomLeft, new Point(r.Left + l, r.Bottom)); dc.DrawLine(p, r.BottomLeft, new Point(r.Left, r.Bottom - l));
        dc.DrawLine(p, r.BottomRight, new Point(r.Right - l, r.Bottom)); dc.DrawLine(p, r.BottomRight, new Point(r.Right, r.Bottom - l));
    }

    static readonly Geometry heartUnit = Geometry.Parse("M 0.5,0.92 C 0.08,0.58 -0.02,0.30 0.12,0.14 C 0.26,-0.02 0.46,0.04 0.5,0.24 C 0.54,0.04 0.74,-0.02 0.88,0.14 C 1.02,0.30 0.92,0.58 0.5,0.92 Z");
    static void Heart(DrawingContext dc, Widget w, Rect r)
    {
        var g = heartUnit.Clone();
        g.Transform = new MatrixTransform(r.Width, 0, 0, r.Height, r.X, r.Y);
        dc.DrawGeometry(B(Col(w)), null, g);
    }

    static readonly Dictionary<string, BitmapSource> images = new();
    static BitmapSource LoadImage(string path, int rotate)
    {
        path = Environment.ExpandEnvironmentVariables(path ?? "");
        if (!File.Exists(path)) return null;
        string key = path + "|" + rotate + "|" + File.GetLastWriteTimeUtc(path).Ticks;
        if (images.TryGetValue(key, out var c)) return c;
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit(); bi.UriSource = new Uri(path); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelHeight = 1000; bi.EndInit();
            BitmapSource src = bi;
            if (rotate % 360 != 0) src = new TransformedBitmap(bi, new RotateTransform(rotate));
            src.Freeze();
            images.Clear(); // keep a single cached photo: shortcut, fine for one image per theme
            return images[key] = src;
        }
        catch { return null; }
    }

    // Cover-fit: fills the box, cropping the overflow around the focus point.
    static void Image(DrawingContext dc, Widget w, Rect r)
    {
        var img = LoadImage(w.Source, w.Rotate);
        if (img == null)
        {
            dc.DrawRectangle(B(w.Color2), null, r);
            var f = Text("add photo:\n" + w.Source, new Widget { Font = "Segoe UI", FontSize = 12, W = r.Width - 20 }, B("#8A8F9C"));
            dc.DrawText(f, new Point(r.X + 10, r.Y + r.Height / 2 - 20));
            return;
        }
        double sc = Math.Max(r.Width / img.PixelWidth, r.Height / img.PixelHeight);
        double dw = img.PixelWidth * sc, dh = img.PixelHeight * sc;
        var dest = new Rect(r.X - (dw - r.Width) * w.FocusX, r.Y - (dh - r.Height) * w.FocusY, dw, dh);
        dc.PushClip(new RectangleGeometry(r));
        dc.DrawImage(img, dest);
        dc.Pop();
    }

    static void Ring(DrawingContext dc, Widget w, Rect r)
    {
        double th = Math.Max(1, w.Thickness), rad = Math.Min(r.Width, r.Height) / 2 - th / 2;
        var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        dc.DrawEllipse(null, new Pen(B(w.Color2), th), c, rad, rad);
        double f = Frac(w); if (f <= 0.001) return;
        var pen = new Pen(B(Col(w)), th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (f >= 0.999) { dc.DrawEllipse(null, pen, c, rad, rad); return; }
        double a = f * 2 * Math.PI;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(c.X, c.Y - rad), false, false);
            ctx.ArcTo(new Point(c.X + rad * Math.Sin(a), c.Y - rad * Math.Cos(a)), new Size(rad, rad), 0, f > 0.5, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }

    static void Graph(DrawingContext dc, Widget w, Rect r)
    {
        if (w.Color2 != "") dc.DrawRoundedRectangle(B(w.Color2), pen: string.IsNullOrEmpty(w.BorderColor) ? null : new Pen(B(w.BorderColor), w.BorderWidth), r, w.Radius, w.Radius);
        if (!Sensors.History.TryGetValue(w.Source, out var q) || q.Count < 2) return;
        var pts = q.ToArray();
        double max = w.Max > w.Min ? w.Max : Math.Max(1, pts.Max() * 1.25);   // Max <= Min = automatic range (good for network)
        double span = Math.Max(1e-6, max - w.Min);
        double Y(double v) => r.Bottom - 2 - (r.Height - 4) * Math.Max(0, Math.Min(1, (v - w.Min) / span));
        double step = (r.Width - 4) / 119.0, x0 = r.Right - 2 - step * (pts.Length - 1);
        var line = new StreamGeometry(); var area = new StreamGeometry();
        using (var c = line.Open())
        {
            c.BeginFigure(new Point(x0, Y(pts[0])), false, false);
            for (int i = 1; i < pts.Length; i++) c.LineTo(new Point(x0 + step * i, Y(pts[i])), true, true);
        }
        using (var c = area.Open())
        {
            c.BeginFigure(new Point(x0, r.Bottom - 2), true, true);
            for (int i = 0; i < pts.Length; i++) c.LineTo(new Point(x0 + step * i, Y(pts[i])), true, false);
            c.LineTo(new Point(x0 + step * (pts.Length - 1), r.Bottom - 2), true, false);
        }
        line.Freeze(); area.Freeze();
        string hex = Col(w); var col = C(hex);
        dc.PushClip(new RectangleGeometry(r, w.Radius, w.Radius));
        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(60, col.R, col.G, col.B)), null, area);
        dc.DrawGeometry(null, new Pen(B(hex), 2) { LineJoin = PenLineJoin.Round }, line);
        dc.Pop();
    }

    public static RenderTargetBitmap Render(Theme t, double scale = 1.0)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            if (scale != 1.0) dc.PushTransform(new ScaleTransform(scale, scale));
            Draw(dc, t);
        }
        var bmp = new RenderTargetBitmap((int)Math.Round(t.Width * scale), (int)Math.Round(t.Height * scale), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv); bmp.Freeze();
        return bmp;
    }

    public static byte[] Pixels(BitmapSource bmp)
    {
        int stride = bmp.PixelWidth * 4; var a = new byte[stride * bmp.PixelHeight];
        bmp.CopyPixels(a, stride, 0); return a;
    }
}
