using System.IO.Ports;
using Microsoft.Win32;
namespace BetterTurmo;

// "USB35INCHIPSV2" / "TURMO_SCREEMV6" CDC-serial generation: 115200 8N1, 6-byte command + RGB565 pixels.
sealed class SerialScreen : IScreen
{
    static void Log(string m) { try { File.AppendAllText(Path.Combine(Settings.Dir, "link.log"), DateTime.Now.ToString("HH:mm:ss.fff ") + m + "\n"); } catch { } }
    SerialPort sp; string port;
    public string Name => "Serial " + port;

    static string FindPort()
    {
        using var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
        if (usb == null) return null;
        foreach (var vp in usb.GetSubKeyNames())
        {
            using var k = usb.OpenSubKey(vp);
            foreach (var inst in k.GetSubKeyNames())
                if (inst == "USB35INCHIPSV2" || inst == "TURMO_SCREEMV6")
                {
                    using var dp = k.OpenSubKey(inst + @"\Device Parameters");
                    if (dp?.GetValue("PortName") is string p) return p;
                }
        }
        return null;
    }

    public static SerialScreen Open(bool landscape, bool invert, bool mirror)
    {
        string port = FindPort();
        if (port == null || Array.IndexOf(SerialPort.GetPortNames(), port) < 0) return null;
        var s = new SerialScreen { port = port };
        s.sp = new SerialPort(port, 115200, Parity.None, 8, StopBits.One) { DtrEnable = true, RtsEnable = true, ReadTimeout = 600, WriteTimeout = 3000 };
        try
        {
            s.sp.Open(); Thread.Sleep(100);
            // A healthy screen answers the 6-byte handshake (reply bytes sum to 6 or 30). No answer means it is still waiting for
            // the rest of an interrupted pixel stream, so feed it filler until it drops back to command mode (max one full frame).
            s.sp.ReadTimeout = 250;
            bool ok = false;
            for (int i = 0; i < 90 && !ok; i++)
            {
                s.sp.DiscardInBuffer();
                s.sp.Write(new byte[] { 69, 69, 69, 69, 69, 69 }, 0, 6);
                int sum = 0, n = 0;
                try { for (; n < 6; n++) sum += s.sp.ReadByte(); } catch (TimeoutException) { }
                ok = n == 6 && (sum == 6 || sum == 30);
                if (!ok) s.sp.Write(new byte[4096], 0, 4096);
                Log($"handshake try {i}: {n} bytes, sum {sum} -> {(ok ? "ok" : "no")}");
            }
            if (!ok) { Log("screen never answered the handshake"); s.Dispose(); return null; }
            s.sp.ReadTimeout = 600;
            var m = new byte[16]; m[6] = (byte)(mirror ? 1 : 0);
            s.Cmd(122, 0, 0, 0, 0, m);
            // Verified on this screen: landscape is upright with mode 3 (the original calls that "invert"), portrait with mode 0.
            // The mirror command (122) has no visible effect here, but is still sent as the original does.
            int mode = landscape ? (invert ? 2 : 3) : (invert ? 1 : 0);
            int sw = landscape ? 480 : 320, sh = landscape ? 320 : 480; // original passes the real orientation's width/height
            var o = new byte[16]; o[6] = (byte)(mode + 100); o[7] = (byte)(sw >> 8); o[8] = (byte)(sw & 255); o[9] = (byte)(sh >> 8); o[10] = (byte)(sh & 255);
            s.Cmd(121, 0, 0, 0, 0, o);
            return s;
        }
        catch { s.Dispose(); return null; }
    }

    void Cmd(int code, int l, int t, int r, int b, byte[] buf = null)
    {
        buf ??= new byte[6];
        buf[0] = (byte)(l >> 2);
        buf[1] = (byte)(((l & 3) << 6) + (t >> 4));
        buf[2] = (byte)(((t & 0xF) << 4) + (r >> 6));
        buf[3] = (byte)(((r & 0x3F) << 2) + (b >> 8));
        buf[4] = (byte)(b & 0xFF);
        buf[5] = (byte)code;
        sp.Write(buf, 0, buf.Length);
        Thread.Sleep(CmdDelay);
    }

    // Pause after each command: the original app uses 15 ms. EKRAN_CMD_DELAY (ms) lets us test shorter pauses on the real screen.
    static readonly int CmdDelay = int.TryParse(Environment.GetEnvironmentVariable("EKRAN_CMD_DELAY"), out var d) ? Math.Max(0, d) : 5;   // 5 ms checked clean on the real screen; 3 ms gains almost nothing

    // The screen's brightness command is inverted: 0 = brightest, 255 = darkest (the original sends 255 - slider).
    // Sending 255 for "full" is what made the screen look dead after every reconnect.
    public void Brightness(byte v) => Cmd(110, 255 - v, 0, 0, 0);

    public void Draw(byte[] bgra, int w, int h)
    {
        var o = new byte[w * h * 2];
        for (int i = 0, j = 0; i < bgra.Length; i += 4, j += 2)
        {
            int v = ((bgra[i + 2] & 0xF8) << 8) | ((bgra[i + 1] & 0xFC) << 3) | (bgra[i] >> 3);
            o[j] = (byte)v; o[j + 1] = (byte)(v >> 8);
        }
        int stride = w * 2; rects = 0; bytes = 0;
        bool full = prev == null || prev.Length != o.Length || (DateTime.UtcNow - lastFull).TotalSeconds > 30; // periodic full refresh heals any corruption
        if (full)
        {
            // No LCD_28/LCD_29 (cmd 40/41) here: adding them coincided with the screen going dark after an interrupted session.
            Cmd(197, 0, 0, w - 1, h - 1); sp.Write(o, 0, o.Length); lastFull = DateTime.UtcNow; rects = 1; bytes = o.Length;
        }
        else
        {
            // Changed rows are grouped into bands (gaps under 6 rows merge). Inside a band only the changed column runs are sent,
            // each as its own rectangle: the link moves ~250 KB/s, so bytes cost far more than an extra command (15 ms ~ 3.7 KB).
            int y = 0;
            while (y < h)
            {
                if (RowSame(o, y, stride)) { y++; continue; }
                int y0 = y, last = y;
                while (y < h && y - last < 6) { if (!RowSame(o, y, stride)) last = y; y++; }
                SendBand(o, w, y0, last);
            }
        }
        prev = o;
        LastRects = rects; LastBytes = bytes;
    }

    // Stats of the last Draw, for the link log (rectangles sent and pixel bytes written).
    public static volatile int LastRects, LastBytes;
    int rects, bytes;

    void SendBand(byte[] o, int w, int y0, int last)
    {
        int rows = last - y0 + 1, gap = Math.Max(8, 1875 / rows);   // a gap wider than this costs more bytes than a new command
        var changed = new bool[w];
        for (int yy = y0; yy <= last; yy++)
        {
            int rowOff = yy * w * 2;
            for (int x = 0; x < w; x++) if (!changed[x] && (o[rowOff + x * 2] != prev[rowOff + x * 2] || o[rowOff + x * 2 + 1] != prev[rowOff + x * 2 + 1])) changed[x] = true;
        }
        foreach (var (x0, x1) in Runs(changed, gap))
        {
            int runW = x1 - x0 + 1; var buf = new byte[rows * runW * 2];
            for (int r = 0; r < rows; r++) Buffer.BlockCopy(o, ((y0 + r) * w + x0) * 2, buf, r * runW * 2, runW * 2);
            Cmd(197, x0, y0, x1, last); sp.Write(buf, 0, buf.Length);
            rects++; bytes += buf.Length;
        }
    }

    // Column runs to send: changed columns joined while the unchanged gap between them is at most `gap` pixels.
    public static List<(int x0, int x1)> Runs(bool[] changed, int gap)
    {
        var runs = new List<(int, int)>();
        for (int x = 0; x < changed.Length; )
        {
            if (!changed[x]) { x++; continue; }
            int x0 = x, x1 = x, miss = 0;
            for (; x < changed.Length && miss <= gap; x++) { if (changed[x]) { x1 = x; miss = 0; } else miss++; }
            runs.Add((x0, x1));
        }
        return runs;
    }

    byte[] prev; DateTime lastFull;
    bool RowSame(byte[] o, int y, int stride) => o.AsSpan(y * stride, stride).SequenceEqual(prev.AsSpan(y * stride, stride));

    public void Dispose() { try { sp?.Dispose(); } catch { } sp = null; }
}

// Owns the screen on a background thread: reconnects, applies settings, sends the newest frame only.
public sealed class Link
{
    public volatile string Status = "Searching for screen…";
    public volatile bool Connected;
    volatile byte[] frame; int fw, fh;
    volatile bool reopen, rebright = true; byte bright = 255; bool landscape, invert, mirror;
    volatile bool stop;
    readonly Thread th;

    int sent, winFrames, winBytes, winRects; long winMs, winStart = Environment.TickCount64;
    static void Log(string m)
    {
        try { File.AppendAllText(Path.Combine(Settings.Dir, "link.log"), DateTime.Now.ToString("HH:mm:ss.fff ") + m + "\n"); } catch { }
    }

    public Link() { th = new Thread(Run) { IsBackground = true, Name = "ekran-link" }; th.Start(); }

    public void Configure(bool landscape, bool invert, bool mirror, int brightness)
    {
        if (landscape != this.landscape || invert != this.invert || mirror != this.mirror) { this.landscape = landscape; this.invert = invert; this.mirror = mirror; reopen = true; }
        if ((byte)brightness != bright) { bright = (byte)brightness; rebright = true; }
    }

    public void Submit(byte[] bgra, int w, int h) { fw = w; fh = h; frame = bgra; }
    // Let the frame in flight finish: quitting mid-frame is what leaves the screen waiting for pixels that never come.
    public void Stop() { stop = true; th.Join(5000); }

    void Run()
    {
        IScreen s = null;
        while (!stop)
        {
            try
            {
                if (reopen && s != null) { s.Dispose(); s = null; reopen = false; }
                if (s == null)
                {
                    Connected = false; Status = "Searching for screen…";
                    s = (IScreen)SerialScreen.Open(landscape, invert, mirror);
                    if (s == null) { try { s = UsbScreen.Open(Proto.DeviceGuid); } catch { } }
                    if (s == null) { Thread.Sleep(1500); continue; }
                    reopen = false; rebright = true; Connected = true; Status = "Connected · " + s.Name;
                    Log($"opened {s.Name} landscape={landscape} invert={invert} mirror={mirror} brightness={bright}");
                }
                if (rebright) { s.Brightness(bright); rebright = false; }
                var f = frame;
                if (f == null) { Thread.Sleep(5); continue; }
                frame = null;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                s.Draw(f, fw, fh);
                sent++; winFrames++; winMs += sw.ElapsedMilliseconds; winBytes += SerialScreen.LastBytes; winRects += SerialScreen.LastRects;
                if (sent <= 3) Log($"frame {sent} {fw}x{fh} sent in {sw.ElapsedMilliseconds} ms ({SerialScreen.LastRects} rects, {SerialScreen.LastBytes} B)");
                if (Environment.TickCount64 - winStart >= 10000)
                {
                    // Measured throughput of the USB link: this is what limits a live dash, not the data source.
                    if (winFrames > 30) Log($"link: {winFrames / 10.0:0.0} frames/s, {winMs / (double)winFrames:0} ms/frame, {winRects / (double)winFrames:0.0} rects and {winBytes / winFrames / 1024.0:0.0} KB per frame");
                    winStart = Environment.TickCount64; winFrames = 0; winMs = 0; winBytes = 0; winRects = 0;
                }
            }
            catch (Exception e)
            {
                Status = "Link lost: " + e.Message; Connected = false; Log("error: " + e);
                try { s?.Dispose(); } catch { }
                s = null; Thread.Sleep(1500);
            }
        }
        try { s?.Dispose(); } catch { }
    }
}
