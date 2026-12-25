using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace BetterTurmo;

// A source of live game values. SimHub is the only one for now; a Minecraft source would be another class in Games.Sources.
public interface IGameSource
{
    string Name { get; }
    string Status { get; }
    bool Active { get; }      // values are available (a real game, or sample data)
    bool GameRunning { get; } // a real game is running (never true for sample data)
    void CopyTo(Action<string, double> num, Action<string, string> text);
}

public static class Games
{
    public static readonly IGameSource[] Sources = { SimHubSource.Instance, JourneyMapSource.Instance, QuestSource.Instance, MediaSource.Instance, WeatherSource.Instance, Pomodoro.Instance };
    public static bool Active => Sources.Any(s => s.Active);
    public static bool GameRunning => Sources.Any(s => s.GameRunning);
    public static void CopyTo(Action<string, double> num, Action<string, string> text) { foreach (var s in Sources) s.CopyTo(num, text); }
}

// Reads SimHub's local web server (http://127.0.0.1:8888/api/GetGamedata, about 0.24 ms per call).
// shortcut: that API is undocumented and SimHub says it can change; if it breaks, write a SimHub output plugin that pushes the same fields.
public sealed class SimHubSource : IGameSource
{
    public static readonly SimHubSource Instance = new();
    public static bool Demo { get; set; }   // animated sample values, no SimHub needed

    public string Name => "SimHub";
    volatile string status = "not started";
    public string Status { get => status; private set => status = value; }
    public bool Active => Demo || live;
    public bool GameRunning => live;

    readonly ConcurrentDictionary<string, double> num = new();
    readonly ConcurrentDictionary<string, string> txt = new();
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(2) };
    Thread th; volatile bool stop, live; volatile int port = 8888; volatile bool menuCounts = true;
    double pedalMax;   // largest pedal value seen: SimHub pedals are 0-100 or 0-1 depending on the game; see PedalScale
    bool sampled;

    public void Start(int p, bool gameInMenuCounts = true)
    {
        port = p; menuCounts = gameInMenuCounts;
        if (th != null) return;
        stop = false; th = new Thread(Run) { IsBackground = true, Name = "ekran-simhub" }; th.Start();
    }
    public void SetPort(int p) { port = p; }
    public void Stop() { stop = true; }

    public void CopyTo(Action<string, double> n, Action<string, string> t)
    {
        foreach (var kv in num) n(kv.Key, kv.Value);
        foreach (var kv in txt) t(kv.Key, kv.Value);
    }

    // ---- parsing (pure, unit-tested) ----
    public class Frame
    {
        public bool Ok, Running, Paused, InMenu, InRace;
        public string Game = "";
        public bool HasData;
        public readonly Dictionary<string, double> Num = new();
        public readonly Dictionary<string, string> Text = new();
    }

    // SimHub NewData field -> BetterTurmo sensor key. Numeric fields first, then text fields.
    static readonly (string src, string key)[] NumMap =
    {
        ("SpeedKmh", "race.speed"), ("Rpms", "race.rpm"), ("MaxRpm", "race.rpm.max"),
        ("Throttle", "race.throttle"), ("Brake", "race.brake"), ("Clutch", "race.clutch"),
        ("Fuel", "race.fuel"), ("FuelPercent", "race.fuel.pct"),
        ("TyreTemperatureFrontLeft", "race.tyre.fl"), ("TyreTemperatureFrontRight", "race.tyre.fr"),
        ("TyreTemperatureRearLeft", "race.tyre.rl"), ("TyreTemperatureRearRight", "race.tyre.rr"),
        ("WaterTemperature", "race.water"), ("OilTemperature", "race.oil"),
        ("CurrentLap", "race.lap"), ("TotalLaps", "race.laps.total"), ("Position", "race.position"), ("OpponentsCount", "race.cars"),
        ("IsInPit", "race.pit"), ("PitLimiterOn", "race.limiter"),
    };
    static readonly string[] Pedals = { "race.throttle", "race.brake", "race.clutch" };
    static readonly (string src, string key)[] TimeMap = { ("CurrentLapTime", "race.lap.current"), ("LastLapTime", "race.lap.last"), ("BestLapTime", "race.lap.best") };

    static bool TryNum(JsonElement e, out double v)
    {
        v = 0;
        switch (e.ValueKind)
        {
            case JsonValueKind.Number: return e.TryGetDouble(out v);
            case JsonValueKind.True: v = 1; return true;
            case JsonValueKind.False: return true;
            case JsonValueKind.String: return double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
            default: return false;
        }
    }

    // m:ss.ff (hundredths, truncated like timing screens do), or a dash placeholder for zero / unparseable (SimHub reports 0 until a lap exists).
    // Hundredths instead of milliseconds: the last digit would change every frame and the screen link is too slow to redraw it.
    public static string LapText(JsonElement e)
    {
        TimeSpan ts;
        if (e.ValueKind == JsonValueKind.String) { if (!TimeSpan.TryParse(e.GetString(), CultureInfo.InvariantCulture, out ts)) return "-:--.--"; }
        else if (e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var sec)) ts = TimeSpan.FromSeconds(sec);
        else return "-:--.--";
        if (ts <= TimeSpan.Zero) return "-:--.--";
        return Lap(ts);
    }
    static string Lap(TimeSpan ts) => $"{(int)ts.TotalMinutes}:{ts.Seconds:00}.{ts.Milliseconds / 10:00}";

    static string GearText(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.String) { var s = e.GetString(); return string.IsNullOrWhiteSpace(s) ? "N" : s.Trim(); }
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var g)) return g < 0 ? "R" : g == 0 ? "N" : g.ToString();
        return "N";
    }

    public static string PrettyGame(string g) => Regex.Replace(g ?? "", "(?<=[a-z])(?=[A-Z])", " ");

    // pedalScale: 100 when SimHub reports pedals as 0-1, otherwise 1.
    public static Frame Parse(string json, double pedalScale = 1)
    {
        var f = new Frame();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("GameRunning", out var gr)) return f;
            f.Ok = true;
            f.Running = TryNum(gr, out var d) && d != 0;
            if (r.TryGetProperty("GamePaused", out var gp) && TryNum(gp, out d)) f.Paused = d != 0;
            if (r.TryGetProperty("GameInMenu", out var gm) && TryNum(gm, out d)) f.InMenu = d != 0;
            if (r.TryGetProperty("IsGameInRace", out var ir) && TryNum(ir, out d)) f.InRace = d != 0;
            if (r.TryGetProperty("GameName", out var gn) && gn.ValueKind == JsonValueKind.String) f.Game = PrettyGame(gn.GetString());
            if (!r.TryGetProperty("NewData", out var nd) || nd.ValueKind != JsonValueKind.Object) return f;
            f.HasData = true;
            foreach (var (src, key) in NumMap)
                if (nd.TryGetProperty(src, out var e) && TryNum(e, out var v)) f.Num[key] = Array.IndexOf(Pedals, key) >= 0 ? v * pedalScale : v;
            foreach (var (src, key) in TimeMap) if (nd.TryGetProperty(src, out var e)) f.Text[key] = LapText(e);
            if (nd.TryGetProperty("Gear", out var ge)) f.Text["race.gear"] = GearText(ge);
            if (f.Num.TryGetValue("race.rpm", out var rpm) && f.Num.TryGetValue("race.rpm.max", out var max) && max > 0)
                f.Num["race.rpm.pct"] = Math.Max(0, Math.Min(100, rpm / max * 100));
            if (f.Num.TryGetValue("race.rpm", out var rpmRaw)) f.Num["race.rpm10"] = Math.Round(rpmRaw / 10) * 10;   // text that changes less often
            if (!f.Num.ContainsKey("race.fuel.pct") && f.Num.TryGetValue("race.fuel", out var fu) && nd.TryGetProperty("MaxFuel", out var mf) && TryNum(mf, out var mfv) && mfv > 0)
                f.Num["race.fuel.pct"] = Math.Max(0, Math.Min(100, fu / mfv * 100));
        }
        catch (JsonException) { f.Ok = false; }
        return f;
    }

    // ---- truck sims (Euro Truck Simulator 2 / American Truck Simulator) ----
    // Navigation is not in NewData; SimHub only exposes it as raw telemetry, so these are read one property at a time
    // (/api/getproperty/DataCorePlugin.GameRawData.<path>, 204 = no value). Paths come from SimHub's ETS2Reader.dll (SCSTelemetry).
    public static readonly string[] TruckKeys = { "nav.km", "nav.dist", "nav.time", "nav.limit", "nav.over", "truck.cruise", "truck.range", "truck.rest", "truck.clock", "truck.dest", "truck.company" };
    const string Dash = "TruckValues.CurrentValues.DashboardValues.";

    static string Dur(double sec) { int m = (int)Math.Round(sec / 60); return m >= 60 ? $"{m / 60}h {m % 60:00}m" : $"{m} min"; }

    // Pure (unit-tested): get(path) returns the property text or null. Returns false when SimHub sent no navigation data at all.
    public static bool ParseTruck(Func<string, string> get, double speed, Dictionary<string, double> num, Dictionary<string, string> text)
    {
        string Q(string p) { var s = get(p)?.Trim(); return s != null && s.Length >= 2 && s[0] == '"' && s[^1] == '"' ? s[1..^1] : s; }
        bool N(string p, out double v)
        {
            v = 0; var s = Q(p);
            if (s == null) return false;
            if (bool.TryParse(s, out var b)) { v = b ? 1 : 0; return true; }
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
        bool any = N("NavigationValues.NavigationDistance", out var m);
        bool route = any && m > 0;   // 0 = no route set
        text["nav.dist"] = route ? (m < 10000 ? $"{m / 1000:F1} km" : $"{m / 1000:F0} km") : "--";
        if (route) num["nav.km"] = m / 1000;
        text["nav.time"] = route && N("NavigationValues.NavigationTimeSeconds", out var sec) && sec > 0 ? Dur(sec) : "--";
        bool lim = N("NavigationValues.SpeedLimit.Kph", out var kph) && kph >= 1;
        text["nav.limit"] = lim ? Math.Round(kph).ToString("F0", CultureInfo.InvariantCulture) : "--";
        if (lim) num["nav.over"] = speed - Math.Round(kph);   // negative = under the limit
        bool cc = N(Dash + "CruiseControl", out var ccv) && ccv != 0; N(Dash + "CruiseControlSpeed.Kph", out var ck);
        num["truck.cruise"] = cc ? Math.Round(ck) : 0;
        if (N(Dash + "FuelValue.Range", out var rg)) num["truck.range"] = rg;
        text["truck.rest"] = N("CommonValues.NextRestStop.Minutes", out var rm) && rm >= 0 ? Dur(rm * 60) : "--";
        var gt = Q("CommonValues.GameTime.Time");
        if (gt != null && TimeSpan.TryParse(gt, CultureInfo.InvariantCulture, out var ts)) text["truck.clock"] = $"{ts.Hours:00}:{ts.Minutes:00}";
        var city = Q("JobValues.CityDestination"); if (!string.IsNullOrWhiteSpace(city)) text["truck.dest"] = city;
        var co = Q("JobValues.CompanyDestination"); if (!string.IsNullOrWhiteSpace(co)) text["truck.company"] = co;
        return any;
    }

    string Prop(string path)
    {
        try
        {
            using var r = http.GetAsync($"http://127.0.0.1:{port}/api/getproperty/DataCorePlugin.GameRawData.{path}").GetAwaiter().GetResult();
            return r.StatusCode == System.Net.HttpStatusCode.OK ? r.Content.ReadAsStringAsync().GetAwaiter().GetResult() : null;
        }
        catch { return null; }
    }

    int truckTick; volatile bool truckNoData;
    void PollTruck(string game)
    {
        if (!game.Contains("Truck") || truckTick++ % 5 != 0) return;   // navigation changes slowly: every 250 ms is plenty
        var n = new Dictionary<string, double>(); var t = new Dictionary<string, string>();
        truckNoData = !ParseTruck(Prop, num.TryGetValue("race.speed", out var sp) ? sp : 0, n, t);
        foreach (var k in TruckKeys)
        {
            if (n.TryGetValue(k, out var v)) num[k] = v; else num.TryRemove(k, out _);
            if (t.TryGetValue(k, out var s)) txt[k] = s; else txt.TryRemove(k, out _);
        }
    }

    // ---- live loop ----
    void Run()
    {
        while (!stop)
        {
            try
            {
                if (Demo) { FillDemo(Environment.TickCount64 / 1000.0); Status = "sample data"; Thread.Sleep(50); continue; }
                string json = http.GetStringAsync($"http://127.0.0.1:{port}/api/GetGamedata").GetAwaiter().GetResult();
                double scale = PedalScale();
                var f = Parse(json, scale);
                if (!f.Ok) { Status = "SimHub answered, but the data was not recognised"; Clear(); Thread.Sleep(2000); continue; }
                bool on = f.Running && f.HasData && !(f.InMenu && menuCounts);
                if (!on)
                {
                    Clear(); Status = f.Running ? "SimHub connected: the game is in its menu" : "SimHub connected, waiting for a game";
                    Thread.Sleep(500); continue;
                }
                foreach (var p in Pedals) if (f.Num.TryGetValue(p, out var pv)) pedalMax = Math.Max(pedalMax, Math.Abs(pv) / scale);
                foreach (var kv in f.Num) num[kv.Key] = kv.Value;
                foreach (var kv in f.Text) txt[kv.Key] = kv.Value;
                txt["game.name"] = f.Game; num["game.live"] = 1;
                PollTruck(f.Game);
                live = true; Status = (f.Game == "" ? "Game" : f.Game) + ": live" + (f.Paused ? " (paused)" : "") + (truckNoData ? " (SimHub sends no navigation data)" : "");
                if (!sampled) { sampled = true; DumpSample(json); }
                Thread.Sleep(50);
            }
            catch (Exception) when (!stop)
            {
                Status = "Not connected: SimHub is not running (or its web server is not on port " + port + ")";
                Clear(); Thread.Sleep(2000);
            }
        }
    }

    // SimHub pedals are 0-100 in most games; if everything we have seen so far stays within 0-1 and reached at least 0.5, they are 0-1.
    double PedalScale() => pedalMax >= 0.5 && pedalMax <= 1.0 ? 100 : 1;

    void Clear() { live = false; sampled = false; pedalMax = 0; num.Clear(); txt.Clear(); }

    // The first live frame is saved so field names / scales can be checked without guessing.
    static void DumpSample(string json)
    {
        try { Directory.CreateDirectory(Settings.Dir); File.WriteAllText(Path.Combine(Settings.Dir, "simhub-sample.json"), json.Length > 65536 ? json.Substring(0, 65536) : json); } catch { }
    }

    // ---- sample data (for designing the dash with no game running) ----
    public void FillDemo(double t)
    {
        double rpmPct = 0.35 + 0.6 * (0.5 + 0.5 * Math.Sin(t * 1.1)), max = 8000, speed = 60 + 150 * (0.5 + 0.5 * Math.Sin(t * 0.45));
        int gear = speed < 40 ? 1 : speed < 80 ? 2 : speed < 120 ? 3 : speed < 160 ? 4 : speed < 190 ? 5 : 6;
        num["race.speed"] = speed; num["race.rpm"] = rpmPct * max; num["race.rpm10"] = Math.Round(rpmPct * max / 10) * 10; num["race.rpm.max"] = max; num["race.rpm.pct"] = rpmPct * 100;
        txt["race.gear"] = gear.ToString();
        num["race.throttle"] = Math.Max(0, 100 * Math.Sin(t * 1.1 + 0.4)); num["race.brake"] = Math.Max(0, -100 * Math.Sin(t * 1.1 + 0.4)); num["race.clutch"] = 0;
        num["race.fuel"] = 31.5; num["race.fuel.pct"] = 62;
        num["race.tyre.fl"] = 88 + 6 * Math.Sin(t * 0.3); num["race.tyre.fr"] = 91 + 6 * Math.Sin(t * 0.3 + 1); num["race.tyre.rl"] = 84; num["race.tyre.rr"] = 108;
        num["race.water"] = 92; num["race.oil"] = 101;
        num["race.lap"] = 4; num["race.laps.total"] = 10; num["race.position"] = 3; num["race.cars"] = 12; num["race.pit"] = 0; num["race.limiter"] = 0;
        var cur = TimeSpan.FromSeconds(t % 95);
        txt["race.lap.current"] = Lap(cur);
        txt["race.lap.last"] = "1:34.51"; txt["race.lap.best"] = "1:33.87";
        txt["game.name"] = "Sample data"; num["game.live"] = 1;
        // truck navigation sample: a 1284 km route, 90 km/h limit
        num["nav.km"] = 1284; txt["nav.dist"] = "1284 km"; txt["nav.time"] = "14h 05m"; txt["nav.limit"] = "90"; num["nav.over"] = Math.Round(speed) - 90;
        num["truck.cruise"] = 80; num["truck.range"] = 612; txt["truck.rest"] = "3h 12m"; txt["truck.clock"] = "14:35";
        txt["truck.dest"] = "Rotterdam"; txt["truck.company"] = "Euro Harbour Logistics";
    }
}
