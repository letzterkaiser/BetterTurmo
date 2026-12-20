using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
namespace BetterTurmo;

// BetterQuesting progress from the small client mod in mod\ (EkranBridge.jar, serves http://127.0.0.1:8765/quests).
// It never switches the theme by itself (GameRunning is false): pick "Minecraft Quests" as the Minecraft theme in Settings.
public sealed class QuestSource : IGameSource
{
    public static readonly QuestSource Instance = new();
    public const int Port = 8765;
    public const int Chapters = 4, Next = 3;   // rows the Minecraft Quests theme has

    public string Name => "Quests";
    volatile string status = "waiting for Minecraft";
    public string Status { get => status; private set => status = value; }
    public bool Active => false;
    public bool GameRunning => false;
    public volatile string Uuid;   // the player's id, from JourneyMap (the mod falls back to the local player when empty)

    readonly ConcurrentDictionary<string, double> num = new();
    readonly ConcurrentDictionary<string, string> txt = new();
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(3) };
    Thread th; volatile bool stop;

    public void Start() { if (th != null) return; th = new Thread(Run) { IsBackground = true, Name = "ekran-quests" }; th.Start(); }
    public void Stop() { stop = true; }

    public void CopyTo(Action<string, double> n, Action<string, string> t)
    {
        if (SimHubSource.Demo)   // "Sample data" in the editor
        {
            var dn = new Dictionary<string, double>(); var dt = new Dictionary<string, string>();
            Parse("{\"ok\":true,\"total\":820,\"done\":143,\"unclaimed\":3,\"available\":21,\"lines\":[" +
                  "{\"name\":\"Basics\",\"total\":30,\"done\":30,\"available\":0,\"next\":[]}," +
                  "{\"name\":\"Botany\",\"total\":42,\"done\":18,\"available\":4,\"next\":[\"Pure Daisy\",\"Mana Spreader\",\"Mana Pool\"]}," +
                  "{\"name\":\"Astral Sorcery\",\"total\":55,\"done\":7,\"available\":3,\"next\":[\"Starlight Infusion\"]}," +
                  "{\"name\":\"Blood Magic\",\"total\":38,\"done\":12,\"available\":5,\"next\":[\"Blood Altar\",\"Sacrificial Dagger\"]}," +
                  "{\"name\":\"Applied Energistics\",\"total\":47,\"done\":1,\"available\":2,\"next\":[\"Certus Quartz\"]}]}", dn, dt);
            foreach (var kv in dn) n(kv.Key, kv.Value);
            foreach (var kv in dt) t(kv.Key, kv.Value);
            return;
        }
        foreach (var kv in num) n(kv.Key, kv.Value);
        foreach (var kv in txt) t(kv.Key, kv.Value);
    }

    // Pure (unit-tested). The mod's JSON: totals, then chapters in BetterQuesting order. Shows the chapters being worked on first.
    public static bool Parse(string json, Dictionary<string, double> num, Dictionary<string, string> text)
    {
        try
        {
            using var doc = JsonDocument.Parse(json); var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) return false;
            int total = r.GetProperty("total").GetInt32(), done = r.GetProperty("done").GetInt32();
            num["quest.total"] = total; num["quest.done"] = done; num["quest.pct"] = total > 0 ? 100.0 * done / total : 0;
            num["quest.unclaimed"] = r.GetProperty("unclaimed").GetInt32(); num["quest.available"] = r.GetProperty("available").GetInt32();
            text["quest.summary"] = $"{done} / {total}";

            // chapters with something to do: started ones first, then ones that only have quests available
            var open = r.GetProperty("lines").EnumerateArray()
                .Where(l => l.GetProperty("done").GetInt32() < l.GetProperty("total").GetInt32() && (l.GetProperty("done").GetInt32() > 0 || l.GetProperty("available").GetInt32() > 0))
                .OrderBy(l => l.GetProperty("done").GetInt32() > 0 ? 0 : 1).ToList();   // OrderBy is stable: keeps BetterQuesting's chapter order
            for (int i = 0; i < Chapters && i < open.Count; i++)
            {
                int d = open[i].GetProperty("done").GetInt32(), t = open[i].GetProperty("total").GetInt32();
                text[$"quest.ch{i + 1}.name"] = open[i].GetProperty("name").GetString() ?? "";
                text[$"quest.ch{i + 1}.prog"] = $"{d}/{t}";
                num[$"quest.ch{i + 1}.pct"] = t > 0 ? 100.0 * d / t : 0;
            }
            int n = 0;   // next quests: from the first open chapter on, until the rows are full
            foreach (var l in open)
                foreach (var q in l.GetProperty("next").EnumerateArray())
                    if (n < Next) text[$"quest.next{++n}"] = q.GetString() ?? "";
            return true;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return false; }
    }

    void Run()
    {
        while (!stop)
        {
            if (!JourneyMapSource.Instance.GameRunning) { Clear(); Status = "waiting for Minecraft"; Thread.Sleep(1500); continue; }
            try
            {
                var u = Uuid;
                var json = http.GetStringAsync($"http://127.0.0.1:{Port}/quests" + (string.IsNullOrEmpty(u) ? "" : "?uuid=" + u)).GetAwaiter().GetResult();
                var n = new Dictionary<string, double>(); var t = new Dictionary<string, string>();
                if (Parse(json, n, t))
                {
                    num.Clear(); txt.Clear();
                    foreach (var kv in n) num[kv.Key] = kv.Value;
                    foreach (var kv in t) txt[kv.Key] = kv.Value;
                    Status = $"Quests: live ({(int)n["quest.done"]} of {(int)n["quest.total"]} done)";
                }
                else { Clear(); Status = "Quests: the mod answered, but not with quest data (" + ErrorText(json) + ")"; }
            }
            catch (Exception) when (!stop) { Clear(); Status = "Quests: Ekran Bridge mod not reachable (put EkranBridge.jar in the mods folder and restart Minecraft)"; }
            Thread.Sleep(3000);   // quests change rarely
        }
    }

    static string ErrorText(string json)
    {
        try { using var d = JsonDocument.Parse(json); return d.RootElement.TryGetProperty("error", out var e) ? e.GetString() : "no details"; } catch { return "unreadable answer"; }
    }

    void Clear() { num.Clear(); txt.Clear(); }
}
