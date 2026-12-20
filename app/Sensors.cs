using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace BetterTurmo;

public class SensorInfo
{
    public string Key, Label, Unit, Group; public double Max; public bool IsText;
    // Group "" = system sensor; "Race" / "Game" = values that come from a game source (they disappear when no game is running).
    public SensorInfo(string k, string l, string u, double m, string group = "", bool text = false) { Key = k; Label = l; Unit = u; Max = m; Group = group; IsText = text; }
    public bool FromGame => Group != "";
}

// Built-in sensors, no external tools. shortcut: GPU is NVIDIA-only (NVML); CPU temp needs a kernel driver, not included.
public static class Sensors
{
    public static readonly List<SensorInfo> All = new List<SensorInfo>
    {
        new("cpu.load", "CPU load", "%", 100), new("cpu.temp", "CPU temperature", "°C", 100),
        new("cpu.power", "CPU power", "W", 200), new("cpu.clock", "CPU clock", "MHz", 6000),
        new("ram.load", "RAM load", "%", 100), new("ram.used", "RAM used", "GB", 64), new("ram.total", "RAM total", "GB", 64),
        new("gpu.load", "GPU load", "%", 100), new("gpu.temp", "GPU temperature", "°C", 100), new("gpu.vram", "VRAM load", "%", 100),
        new("gpu.power", "GPU power", "W", 400), new("net.down", "Download", "MB/s", 100), new("net.up", "Upload", "MB/s", 100),
        new("disk.c", "Disk C: used", "%", 100), new("disk.temp", "Hottest disk", "°C", 100),
        new("fan.cpu", "CPU fan", "rpm", 3000), new("fan.gpu", "GPU fan", "rpm", 3000),

        // Racing data (from SimHub, so any game SimHub supports fills these). Speed in km/h.
        new("race.speed", "Speed", "km/h", 350, "Race"), new("race.rpm", "Engine RPM", "rpm", 10000, "Race"),
        new("race.rpm.max", "Max RPM", "rpm", 10000, "Race"), new("race.rpm.pct", "RPM of max", "%", 100, "Race"),
        new("race.rpm10", "Engine RPM (nearest 10)", "rpm", 10000, "Race"),
        new("race.gear", "Gear", "", 0, "Race", true),
        new("race.throttle", "Throttle", "%", 100, "Race"), new("race.brake", "Brake", "%", 100, "Race"), new("race.clutch", "Clutch", "%", 100, "Race"),
        new("race.fuel", "Fuel", "L", 100, "Race"), new("race.fuel.pct", "Fuel left", "%", 100, "Race"),
        new("race.tyre.fl", "Tyre temp front left", "°C", 150, "Race"), new("race.tyre.fr", "Tyre temp front right", "°C", 150, "Race"),
        new("race.tyre.rl", "Tyre temp rear left", "°C", 150, "Race"), new("race.tyre.rr", "Tyre temp rear right", "°C", 150, "Race"),
        new("race.water", "Water temperature", "°C", 150, "Race"), new("race.oil", "Oil temperature", "°C", 150, "Race"),
        new("race.lap", "Lap", "", 100, "Race"), new("race.laps.total", "Total laps", "", 100, "Race"),
        new("race.position", "Position", "", 30, "Race"), new("race.cars", "Cars in session", "", 30, "Race"),
        new("race.pit", "In pit", "", 1, "Race"), new("race.limiter", "Pit limiter", "", 1, "Race"),
        new("race.lap.current", "Current lap time", "", 0, "Race", true), new("race.lap.last", "Last lap time", "", 0, "Race", true), new("race.lap.best", "Best lap time", "", 0, "Race", true),
        // Truck sims (ETS2 / ATS): navigation and trip data
        new("nav.dist", "Route distance left", "", 0, "Truck", true), new("nav.km", "Route distance left (km)", "km", 3000, "Truck"),
        new("nav.time", "Route time left", "", 0, "Truck", true), new("nav.limit", "Speed limit", "", 0, "Truck", true),
        new("nav.over", "Speed over limit", "km/h", 50, "Truck"), new("truck.cruise", "Cruise control speed", "km/h", 130, "Truck"),
        new("truck.range", "Fuel range", "km", 1500, "Truck"), new("truck.rest", "Next rest stop in", "", 0, "Truck", true),
        new("truck.clock", "In-game clock", "", 0, "Truck", true), new("truck.dest", "Destination city", "", 0, "Truck", true),
        new("truck.company", "Destination company", "", 0, "Truck", true),
        // Minecraft (JourneyMap)
        new("mc.pos", "Position (X Y Z)", "", 0, "Minecraft", true), new("mc.x", "Position X", "", 30000000, "Minecraft"), new("mc.y", "Height (Y)", "", 256, "Minecraft"),
        new("mc.z", "Position Z", "", 30000000, "Minecraft"), new("mc.dim", "Dimension", "", 0, "Minecraft", true), new("mc.biome", "Biome", "", 0, "Minecraft", true),
        new("mc.clock", "World time", "", 0, "Minecraft", true), new("mc.under", "Underground", "", 1, "Minecraft"),
        // Quests (BetterQuesting through the Ekran Bridge mod)
        new("quest.summary", "Quests done / total", "", 0, "Quests", true), new("quest.total", "Quests total", "", 2000, "Quests"), new("quest.done", "Quests done", "", 2000, "Quests"),
        new("quest.pct", "Quests done (%)", "%", 100, "Quests"), new("quest.unclaimed", "Rewards to claim", "", 50, "Quests"), new("quest.available", "Quests available now", "", 100, "Quests"),
        new("quest.ch1.name", "Chapter 1 name", "", 0, "Quests", true), new("quest.ch1.prog", "Chapter 1 progress", "", 0, "Quests", true), new("quest.ch1.pct", "Chapter 1 (%)", "%", 100, "Quests"),
        new("quest.ch2.name", "Chapter 2 name", "", 0, "Quests", true), new("quest.ch2.prog", "Chapter 2 progress", "", 0, "Quests", true), new("quest.ch2.pct", "Chapter 2 (%)", "%", 100, "Quests"),
        new("quest.ch3.name", "Chapter 3 name", "", 0, "Quests", true), new("quest.ch3.prog", "Chapter 3 progress", "", 0, "Quests", true), new("quest.ch3.pct", "Chapter 3 (%)", "%", 100, "Quests"),
        new("quest.ch4.name", "Chapter 4 name", "", 0, "Quests", true), new("quest.ch4.prog", "Chapter 4 progress", "", 0, "Quests", true), new("quest.ch4.pct", "Chapter 4 (%)", "%", 100, "Quests"),
        new("quest.next1", "Next quest 1", "", 0, "Quests", true), new("quest.next2", "Next quest 2", "", 0, "Quests", true), new("quest.next3", "Next quest 3", "", 0, "Quests", true),
        // Now playing (Windows media controls), weather (Open-Meteo) and the focus timer
        new("media.title", "Song title", "", 0, "Media", true), new("media.artist", "Artist", "", 0, "Media", true), new("media.state", "Playing or paused", "", 0, "Media", true),
        new("media.pos", "Song position", "", 0, "Media", true), new("media.pct", "Song progress", "%", 100, "Media"), new("media.playing", "Music playing", "", 1, "Media"),
        new("weather.temp", "Temperature outside", "°C", 50, "Weather"), new("weather.feels", "Feels like", "°C", 50, "Weather"), new("weather.wind", "Wind", "km/h", 100, "Weather"),
        new("weather.hi", "Today's high", "°C", 50, "Weather"), new("weather.lo", "Today's low", "°C", 50, "Weather"),
        new("weather.desc", "Weather", "", 0, "Weather", true), new("weather.city", "Weather city", "", 0, "Weather", true),
        new("timer.text", "Timer", "", 0, "Timer", true), new("timer.phase", "Timer phase", "", 0, "Timer", true),
        new("timer.pct", "Timer progress", "%", 100, "Timer"), new("timer.running", "Timer running", "", 1, "Timer"),
        new("game.name", "Game", "", 0, "Game", true), new("game.live", "Game running", "", 1, "Game"),
    }.Concat(Enumerable.Range(1, MaxCores).Select(i => new SensorInfo($"cpu.core{i}", $"CPU thread {i} load", "%", 100))).ToList();

    public const int MaxCores = 32;

    public static readonly Dictionary<string, double> Value = new();
    public static readonly Dictionary<string, string> Text = new();   // string-valued sensors (gear, lap times, game name)
    public static readonly Dictionary<string, Queue<double>> History = new();
    const int HistLen = 120;

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)] struct MemStatus { public uint len, load; public ulong totPhys, availPhys, a, b, c, d, e; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);

    [StructLayout(LayoutKind.Sequential)] struct Util { public uint gpu, mem; }
    [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong total, free, used; }
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr h);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr h, int sensor, out uint t);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr h, out Util u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr h, out Mem m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr h, out uint mw);
    static IntPtr dev; static bool nvTried, nvOk;
    public static bool NvOk => nvOk;   // NVIDIA card read through NVML; when false the hardware thread may supply GPU values instead

    // Per-processor times from ntdll (no administrator needed). Each record is 48 bytes: idle, kernel (includes idle), user, dpc, interrupt, count.
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, byte[] buf, int len, out int ret);
    static byte[] coreBuf = new byte[48 * MaxCores]; static long[] coreBusy = new long[MaxCores], coreTotal = new long[MaxCores];
    static void UpdateCores()
    {
        if (NtQuerySystemInformation(8, coreBuf, coreBuf.Length, out int got) != 0) return;
        for (int i = 0; i < Math.Min(got / 48, MaxCores); i++)
        {
            long idle = BitConverter.ToInt64(coreBuf, i * 48), kern = BitConverter.ToInt64(coreBuf, i * 48 + 8), user = BitConverter.ToInt64(coreBuf, i * 48 + 16);
            long total = kern + user, busy = total - idle, dt = total - coreTotal[i];
            if (coreTotal[i] != 0 && dt > 0) Set($"cpu.core{i + 1}", 100.0 * (busy - coreBusy[i]) / dt);
            coreBusy[i] = busy; coreTotal[i] = total;
        }
    }

    static long pi, pk, pu;
    static long netRx, netTx; static DateTime netAt;

    public static bool Has(string key) => Value.ContainsKey(key) || Text.ContainsKey(key);
    public static bool IsText(string key) => Info(key)?.IsText == true;

    // Copies the latest game values in (called every frame while a game is active) and drops game values that are no longer reported.
    public static void MergeGame()
    {
        var seen = new HashSet<string>();
        Games.CopyTo((k, v) => { Set(k, v); seen.Add(k); }, (k, s) => { Text[k] = s; seen.Add(k); });
        foreach (var si in All)
            if (si.FromGame && !seen.Contains(si.Key)) { Value.Remove(si.Key); Text.Remove(si.Key); History.Remove(si.Key); }
    }

    public static void Update()
    {
        long i, k, u; GetSystemTimes(out i, out k, out u);
        long dt = (k - pk) + (u - pu), di = i - pi; pi = i; pk = k; pu = u;
        if (dt > 0) Set("cpu.load", 100.0 - 100.0 * di / dt);

        var m = new MemStatus(); m.len = (uint)Marshal.SizeOf(m);
        if (GlobalMemoryStatusEx(ref m))
        {
            Set("ram.load", m.load);
            double total = m.totPhys / 1073741824.0;
            Set("ram.used", total - m.availPhys / 1073741824.0);
            Set("ram.total", total);
            All.Find(s => s.Key == "ram.used").Max = Math.Round(total);
        }

        UpdateCores();
        DriverSensors.CopyTo(Set);   // CPU temperature, power and clock (only when running elevated with the driver)
        MergeGame();

        try
        {
            if (!nvTried) { nvTried = true; nvOk = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out dev) == 0; }
            if (nvOk)
            {
                uint t, p; Util ut; Mem mm;
                if (nvmlDeviceGetTemperature(dev, 0, out t) == 0) Set("gpu.temp", t);
                if (nvmlDeviceGetUtilizationRates(dev, out ut) == 0) Set("gpu.load", ut.gpu);
                if (nvmlDeviceGetMemoryInfo(dev, out mm) == 0 && mm.total > 0) Set("gpu.vram", 100.0 * mm.used / mm.total);
                if (nvmlDeviceGetPowerUsage(dev, out p) == 0) Set("gpu.power", p / 1000.0);
            }
        }
        catch (DllNotFoundException) { nvOk = false; }
        catch (EntryPointNotFoundException) { nvOk = false; }

        try
        {
            long rx = 0, tx = 0;
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var s = n.GetIPv4Statistics(); rx += s.BytesReceived; tx += s.BytesSent;
            }
            var now = DateTime.UtcNow; double sec = (now - netAt).TotalSeconds;
            if (netAt != default && sec > 0.05 && rx >= netRx && tx >= netTx)
            {
                Set("net.down", (rx - netRx) / sec / 1048576.0); Set("net.up", (tx - netTx) / sec / 1048576.0);
            }
            netRx = rx; netTx = tx; netAt = now;
        }
        catch { }

        try
        {
            var c = new DriveInfo("C");
            if (c.IsReady) Set("disk.c", 100.0 * (c.TotalSize - c.AvailableFreeSpace) / c.TotalSize);
        }
        catch { }
    }

    static void Set(string key, double v)
    {
        Value[key] = v;
        if (!History.TryGetValue(key, out var q)) History[key] = q = new Queue<double>();
        q.Enqueue(v); while (q.Count > HistLen) q.Dequeue();
    }

    public static SensorInfo Info(string key) => All.Find(s => s.Key == key);
}
