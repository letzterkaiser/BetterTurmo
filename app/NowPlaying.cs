using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
namespace BetterTurmo;

// What is playing, from Windows' own media controls (Spotify, browsers, players): no account or key. The album art goes to a file
// that the "Now Playing" theme shows with an ordinary photo widget (the renderer reloads it when the file changes).
// shortcut: follows the session Windows calls current; if several players run it shows whichever Windows picks.
public sealed class MediaSource : IGameSource
{
    public static readonly MediaSource Instance = new();
    public static string ArtPath => Path.Combine(Settings.Dir, "nowplaying.img");
    static string NoArtPath => Path.Combine(Settings.Dir, "nowplaying-none.png");

    public string Name => "Now playing";
    volatile string status = "not started";
    public string Status { get => status; private set => status = value; }
    public bool Active => false; public bool GameRunning => false;

    Thread th; volatile bool stop;
    volatile string title = "", artist = ""; volatile bool playing;
    TimeSpan basePos, end; DateTime baseAt; readonly object gate = new();
    string artKey; int artTries;

    public void Start()
    {
        if (th != null) return;
        stop = false; th = new Thread(Run) { IsBackground = true, Name = "betterturmo-media" }; th.Start();
    }
    public void Stop() => stop = true;

    // The grey music-note square shown when a track has no art. Needs the UI thread (WPF drawing).
    public static void EnsureNoArt()
    {
        try
        {
            Directory.CreateDirectory(Settings.Dir);
            if (!File.Exists(NoArtPath))
            {
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x16, 0x16, 0x16)), null, new Rect(0, 0, 300, 300));
                    var ft = new FormattedText("♪", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol"), 170, new SolidColorBrush(Color.FromRgb(0x50, 0x50, 0x50)), 1.0);
                    dc.DrawText(ft, new Point(150 - ft.Width / 2, 150 - ft.Height / 2));
                }
                var rtb = new RenderTargetBitmap(300, 300, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                using var f = File.Create(NoArtPath); enc.Save(f);
            }
            if (!File.Exists(ArtPath)) File.Copy(NoArtPath, ArtPath);
        }
        catch { }
    }

    void Run()
    {
        GlobalSystemMediaTransportControlsSessionManager mgr = null;
        while (!stop)
        {
            try
            {
                mgr ??= GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().GetAwaiter().GetResult();
                var s = mgr.GetCurrentSession();
                if (s == null) { title = artist = ""; playing = false; Status = "Now playing: nothing playing"; }
                else Read(s);
            }
            catch (Exception e) { Status = "Now playing: " + e.Message; mgr = null; title = artist = ""; }
            Thread.Sleep(1000);
        }
    }

    void Read(GlobalSystemMediaTransportControlsSession s)
    {
        var props = s.TryGetMediaPropertiesAsync().AsTask().GetAwaiter().GetResult();
        var tl = s.GetTimelineProperties();
        playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        string key = props.Title + "|" + props.Artist;
        if (key != artKey) { artKey = key; artTries = 0; }
        if (artTries < 4) { artTries++; if (SaveArt(props)) artTries = 99; }   // browsers hand over the art a moment after the title
        var at = tl.LastUpdatedTime.UtcDateTime; if (at.Year < 2000) at = DateTime.UtcNow;   // some players leave it unset
        lock (gate) { basePos = tl.Position; end = tl.EndTime; baseAt = at; }
        artist = string.IsNullOrEmpty(props.Artist) ? props.AlbumArtist ?? "" : props.Artist;
        title = props.Title ?? "";
        Status = $"Now playing: {Auto.Clip(title, 30)}";
    }

    static bool SaveArt(GlobalSystemMediaTransportControlsSessionMediaProperties props)
    {
        bool got = false;
        try
        {
            if (props.Thumbnail != null)
            {
                using var rs = props.Thumbnail.OpenReadAsync().AsTask().GetAwaiter().GetResult();
                using var ms = new MemoryStream(); rs.AsStreamForRead().CopyTo(ms);
                if (ms.Length > 0) { string tmp = ArtPath + ".tmp"; File.WriteAllBytes(tmp, ms.ToArray()); File.Move(tmp, ArtPath, true); got = true; }
            }
        }
        catch { }
        if (!got) try { File.Copy(NoArtPath, ArtPath, true); } catch { }
        return got;
    }

    static string Clock(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    public static void Format(string title, string artist, bool playing, TimeSpan pos, TimeSpan end, Action<string, double> num, Action<string, string> text)
    {
        bool any = title != "";
        text("media.title", any ? Auto.Clip(title, 24) : "Nothing playing");
        text("media.artist", Auto.Clip(artist, 28));
        text("media.state", !any ? "" : playing ? "PLAYING" : "PAUSED");
        if (pos < TimeSpan.Zero) pos = TimeSpan.Zero; if (end > TimeSpan.Zero && pos > end) pos = end;
        text("media.pos", !any ? "" : end > TimeSpan.Zero ? $"{Clock(pos)} / {Clock(end)}" : Clock(pos));
        num("media.pct", any && end > TimeSpan.Zero ? 100 * pos.TotalSeconds / end.TotalSeconds : 0);
        num("media.playing", any && playing ? 1 : 0);
    }

    public void CopyTo(Action<string, double> num, Action<string, string> text)
    {
        if (SimHubSource.Demo) { Format("Midnight City", "M83", true, TimeSpan.FromSeconds(83), TimeSpan.FromSeconds(243), num, text); return; }
        TimeSpan p, e; DateTime at; lock (gate) { p = basePos; e = end; at = baseAt; }
        if (playing) p += DateTime.UtcNow - at;
        Format(title, artist, playing, p, e, num, text);
    }
}
