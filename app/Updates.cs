using System.Net.Http;
using System.Text.Json;
namespace BetterTurmo;

// Asks GitHub for the newest release once at start and then twice a day. Nothing is sent but a generic user agent.
// shortcut: a private repository (or no network) answers 404, which is treated as "no update info"; it only works once the repo is public.
public static class Updates
{
    public const string Page = "https://github.com/letzterkaiser/BetterTurmo/releases/latest";
    public static volatile string Latest;   // e.g. "1.0.2" when a newer release exists
    public static volatile string Status = "not checked";
    public static event Action Found;
    static bool started;

    public static void Start()
    {
        if (started) return; started = true;
        Task.Run(async () => { while (true) { await CheckAsync(); await Task.Delay(TimeSpan.FromHours(12)); } });
    }

    public static async Task CheckAsync()
    {
        Status = "checking…";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("BetterTurmo-update-check");
            using var d = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/letzterkaiser/BetterTurmo/releases/latest"));
            string tag = d.RootElement.GetProperty("tag_name").GetString();
            var me = System.Reflection.Assembly.GetEntryAssembly().GetName().Version;
            if (Auto.IsNewer(tag, me)) { bool first = Latest != tag; Latest = tag; Status = "update available: " + tag; if (first) Found?.Invoke(); }
            else Status = "up to date";
        }
        catch (Exception e) { Status = "could not check (" + e.Message + ")"; }
    }
}
