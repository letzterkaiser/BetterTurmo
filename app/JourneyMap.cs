using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
namespace BetterTurmo;

// Minecraft through the JourneyMap mod (works in single player and on servers; it runs on the player's PC): position, dimension, biome and
// world time come from JourneyMap's built-in web server (/data/player, /data/world), the map itself is mirrored with a "web" widget.
// shortcut: JourneyMap's data API is read-only and undocumented here; field names are matched loosely and the first answer is saved to
// %APPDATA%\BetterTurmo\journeymap-sample.json so a mismatch can be fixed from real output. Port is fixed in Settings.JourneyMapPort (no UI).
public sealed class JourneyMapSource : IGameSource
{
    public static readonly JourneyMapSource Instance = new();
    public string Name => "JourneyMap";
    volatile string status = "not started";
    public string Status { get => status; private set => status = value; }
    public bool Active => live;
    public bool GameRunning => live;

    readonly ConcurrentDictionary<string, double> num = new();
    readonly ConcurrentDictionary<string, string> txt = new();
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(2) };
    Thread th; volatile bool stop, live; volatile int port = 8080;
    bool sampled;

    public void Start(int p) { port = p; if (th != null) return; stop = false; th = new Thread(Run) { IsBackground = true, Name = "ekran-journeymap" }; th.Start(); }
    public void Stop() { stop = true; }

    public void CopyTo(Action<string, double> n, Action<string, string> t)
    {
        if (SimHubSource.Demo)   // "Sample data" in the editor
        {
            n("mc.x", -312); n("mc.y", 64); n("mc.z", 1408); n("mc.under", 0);
            t("mc.pos", "-312  64  1408"); t("mc.dim", "Overworld"); t("mc.biome", "Savanna Plateau"); t("mc.clock", "14:35");
            return;
        }
        foreach (var kv in num) n(kv.Key, kv.Value);
        foreach (var kv in txt) { t(kv.Key, kv.Value); }
        if (live) t("game.name", "Minecraft");
    }

    static bool Num(JsonElement o, string name, out double v)
    {
        v = 0;
        foreach (var p in o.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                return p.Value.ValueKind == JsonValueKind.Number ? p.Value.TryGetDouble(out v) : p.Value.ValueKind is JsonValueKind.String && double.TryParse(p.Value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        return false;
    }
    static string Str(JsonElement o, string name)
    {
        foreach (var p in o.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? p.Value.ToString() : null;
        return null;
    }

    static string Dim(string d) => d switch { null or "" => null, "0" or "overworld" => "Overworld", "-1" or "nether" or "the_nether" => "Nether", "1" or "end" or "the_end" => "The End", _ => int.TryParse(d, out var id) ? "Dimension " + id : d };

    // Pure (unit-tested). Returns false when the player JSON has no position.
    public static bool Parse(string playerJson, string worldJson, Dictionary<string, double> num, Dictionary<string, string> text)
    {
        try
        {
            using var pd = JsonDocument.Parse(playerJson); var p = pd.RootElement;
            if (p.ValueKind != JsonValueKind.Object || !Num(p, "posX", out var x) || !Num(p, "posY", out var y) || !Num(p, "posZ", out var z)) return false;
            num["mc.x"] = Math.Floor(x); num["mc.y"] = Math.Floor(y); num["mc.z"] = Math.Floor(z);
            text["mc.pos"] = $"{Math.Floor(x):F0}  {Math.Floor(y):F0}  {Math.Floor(z):F0}";
            var biome = Str(p, "biome"); if (!string.IsNullOrWhiteSpace(biome)) text["mc.biome"] = biome;
            var uuid = Str(p, "entityId"); if (Guid.TryParse(uuid, out _)) text["mc.uuid"] = uuid;   // the player's id, handed to the quest source
            var under = p.TryGetProperty("underground", out var u) && u.ValueKind == JsonValueKind.True; num["mc.under"] = under ? 1 : 0;
            var dim = Dim(Str(p, "dimension")?.ToLowerInvariant());
            if (worldJson != null)
            {
                using var wd = JsonDocument.Parse(worldJson); var w = wd.RootElement;
                if (w.ValueKind == JsonValueKind.Object)
                {
                    dim ??= Dim(Str(w, "dimension")?.ToLowerInvariant());
                    if (Num(w, "time", out var ticks))   // Minecraft day: tick 0 = 06:00, 24000 ticks per day
                    {
                        double t = ((ticks % 24000) + 24000) % 24000; int h = (int)((t / 1000 + 6) % 24), m = (int)(t % 1000 * 60 / 1000);
                        text["mc.clock"] = $"{h:00}:{m:00}";
                    }
                }
            }
            if (dim != null) text["mc.dim"] = dim;
            return true;
        }
        catch (JsonException) { return false; }
    }

    string Get(string path)
    {
        try { return http.GetStringAsync($"http://127.0.0.1:{port}{path}").GetAwaiter().GetResult(); } catch { return null; }
    }

    void Run()
    {
        int tick = 0; string world = null;
        while (!stop)
        {
            var player = Get("/data/player");
            if (player == null) { Clear(); Status = $"JourneyMap not reachable (turn on Web Map in JourneyMap's options, port {port})"; Thread.Sleep(2000); continue; }
            if (tick++ % 4 == 0) world = Get("/data/world") ?? world;   // dimension and time change slowly
            var n = new Dictionary<string, double>(); var t = new Dictionary<string, string>();
            if (!Parse(player, world, n, t)) { Clear(); Status = "JourneyMap answered, but no player position (waiting for a world?)"; Thread.Sleep(1000); continue; }
            if (t.Remove("mc.uuid", out var uid)) QuestSource.Instance.Uuid = uid;
            foreach (var kv in n) num[kv.Key] = kv.Value;
            foreach (var kv in t) txt[kv.Key] = kv.Value;
            num["game.live"] = 1; live = true; Status = "Minecraft: live (JourneyMap)";
            if (!sampled) { sampled = true; try { Directory.CreateDirectory(Settings.Dir); File.WriteAllText(Path.Combine(Settings.Dir, "journeymap-sample.json"), player + "\n" + world); } catch { } }
            Thread.Sleep(500);
        }
    }

    void Clear() { live = false; sampled = false; num.Clear(); txt.Clear(); }
}
