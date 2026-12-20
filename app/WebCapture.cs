using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace BetterTurmo;

// Shows a web page (for example SimHub's Truck Route Advisor dash) on the screen: the page is rendered by WebView2 in a hidden
// window and a snapshot is taken every ~600 ms. Only runs while the shown theme has a "web" widget.
// shortcut: needs the Edge WebView2 runtime (Windows 11 has it) and a BetterTurmo restart is NOT needed to change the page; the page's own
// layout decides what you see, and a map that scrolls changes every pixel, so the USB link limits it to about 1 frame per second.
public static class WebCapture
{
    public static BitmapSource Latest { get; private set; }   // frozen, safe to draw from any thread
    public static string Status { get; private set; } = "";

    static Window host; static WebView2 view; static DispatcherTimer timer;
    static string url, script; static int w, h; static bool busy; static DateTime lastWanted;

    // Called every frame by the main window. null = no web widget is shown, so the hidden browser is closed after a short grace period.
    // js: optional JavaScript run after every page load (e.g. press the map's zoom button); the widget's Format field.
    public static void Use(string wantUrl, int width, int height, string js = null)
    {
        script = js;
        if (string.IsNullOrWhiteSpace(wantUrl))
        {
            if (host != null && (DateTime.UtcNow - lastWanted).TotalSeconds > 5) Close();
            return;
        }
        lastWanted = DateTime.UtcNow;
        if (host == null) Open(wantUrl, width, height);
        else if (wantUrl != url) { url = wantUrl; Navigate(); }
    }

    static void Open(string wantUrl, int width, int height)
    {
        url = wantUrl; w = width * 2; h = height * 2;   // render at twice the screen size, then scale down: smaller text stays readable
        try
        {
            view = new WebView2
            {
                CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(Settings.Dir, "webview"),
                    // a window far off-screen would otherwise be treated as hidden and stop painting
                    AdditionalBrowserArguments = "--disable-features=CalculateNativeWinOcclusion --disable-gpu-vsync",
                }
            };
            host = new Window
            {
                Content = view, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
                Width = w, Height = h, Left = -30000, Top = -30000, WindowStartupLocation = WindowStartupLocation.Manual, Title = "BetterTurmo web page",
            };
            host.Show();
            view.CoreWebView2InitializationCompleted += (s, e) =>
            {
                if (!e.IsSuccess) { Status = "Web page could not start: " + e.InitializationException?.Message; return; }
                Status = "loading";
                view.CoreWebView2.NavigationCompleted += async (s3, e3) =>
                {
                    if (string.IsNullOrWhiteSpace(script)) return;
                    try { await view.CoreWebView2.ExecuteScriptAsync(script); } catch (Exception ex) { Status = "Page script failed: " + ex.Message; }
                };
                Navigate();
                timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                timer.Tick += async (s2, e2) => await Capture();
                timer.Start();
            };
            _ = view.EnsureCoreWebView2Async();
        }
        catch (Exception ex) { Status = "Web page could not start: " + ex.Message; Close(); }
    }

    static void Navigate() { try { view.CoreWebView2?.Navigate(url); } catch (Exception ex) { Status = "Navigate failed: " + ex.Message; } }

    static async Task Capture()
    {
        if (busy || view?.CoreWebView2 == null) return;
        busy = true;
        try
        {
            using var ms = new MemoryStream();
            await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms);
            ms.Position = 0;
            var bmp = new BitmapImage(); bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.EndInit(); bmp.Freeze();
            Latest = bmp; Status = "live";
        }
        catch (Exception ex) { Status = "Capture failed: " + ex.Message; }
        finally { busy = false; }
    }

    public static void Close()
    {
        timer?.Stop(); timer = null;
        try { view?.Dispose(); host?.Close(); } catch { }
        view = null; host = null; Latest = null; busy = false;
    }
}
