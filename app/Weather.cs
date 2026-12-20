using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;
namespace BetterTurmo;

// Current weather from Open-Meteo (free, no key). The only thing sent out is the city name the user typed, to look up its coordinates.
// shortcut: Celsius and km/h only, no weather icon (text description); add a unit setting when someone asks.
public sealed class WeatherSource : IGameSource
{
    public static readonly WeatherSource Instance = new();
    public string Name => "Weather";
    volatile string status = "not started";
    public string Status { get => status; private set => status = value; }
    public bool Active => false; public bool GameRunning => false;
    public volatile string City = "";

    readonly ConcurrentDictionary<string, double> num = new();
    readonly ConcurrentDictionary<string, string> txt = new();
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
    Thread th; volatile bool stop;
    string fetchedFor = null;   // null: nothing looked up yet, so the first pass sets the status
    double lat, lon; DateTime nextFetch;

    public void Start(string city)
    {
        City = city ?? "";
        if (th != null) return;
        http.DefaultRequestHeaders.UserAgent.ParseAdd("BetterTurmo");
        stop = false; th = new Thread(Run) { IsBackground = true, Name = "betterturmo-weather" }; th.Start();
    }
    public void Stop() => stop = true;

    void Run()
    {
        while (!stop)
        {
            string city = City.Trim();
            if (city != fetchedFor || (city != "" && DateTime.UtcNow >= nextFetch))
            {
                try { Fetch(city); }
                catch (Exception e) { Status = "Weather: " + e.Message; nextFetch = DateTime.UtcNow.AddMinutes(1); }
                fetchedFor = city;
            }
            Thread.Sleep(1000);
        }
    }

    void Fetch(string city)
    {
        if (city == "") { num.Clear(); txt.Clear(); Status = "Weather: no city set"; return; }
        if (city != fetchedFor || lat == 0 && lon == 0)
        {
            using var g = JsonDocument.Parse(http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city)).GetAwaiter().GetResult());
            if (!g.RootElement.TryGetProperty("results", out var rs) || rs.GetArrayLength() == 0) { num.Clear(); txt.Clear(); Status = $"Weather: city \"{city}\" not found"; fetchedFor = city; lat = lon = 0; nextFetch = DateTime.UtcNow.AddMinutes(5); return; }
            var r = rs[0]; lat = r.GetProperty("latitude").GetDouble(); lon = r.GetProperty("longitude").GetDouble();
            txt["weather.city"] = Auto.Clip(r.GetProperty("name").GetString(), 18);
        }
        string url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,apparent_temperature,weather_code,wind_speed_10m&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1");
        var n = new Dictionary<string, double>(); var t = new Dictionary<string, string>();
        if (!Parse(http.GetStringAsync(url).GetAwaiter().GetResult(), n, t)) throw new Exception("unexpected answer");
        foreach (var kv in n) num[kv.Key] = kv.Value;
        foreach (var kv in t) txt[kv.Key] = kv.Value;
        Status = $"Weather: {txt.GetValueOrDefault("weather.city")} {num["weather.temp"]:F0}°C, {txt["weather.desc"]}";
        nextFetch = DateTime.UtcNow.AddMinutes(15);
    }

    public static bool Parse(string json, Dictionary<string, double> num, Dictionary<string, string> text)
    {
        try
        {
            using var d = JsonDocument.Parse(json); var cur = d.RootElement.GetProperty("current");
            num["weather.temp"] = cur.GetProperty("temperature_2m").GetDouble();
            num["weather.feels"] = cur.GetProperty("apparent_temperature").GetDouble();
            num["weather.wind"] = cur.GetProperty("wind_speed_10m").GetDouble();
            text["weather.desc"] = Describe(cur.GetProperty("weather_code").GetInt32());
            if (d.RootElement.TryGetProperty("daily", out var day))
            {
                num["weather.hi"] = day.GetProperty("temperature_2m_max")[0].GetDouble();
                num["weather.lo"] = day.GetProperty("temperature_2m_min")[0].GetDouble();
            }
            return true;
        }
        catch { return false; }
    }

    // WMO weather codes, grouped the way Open-Meteo documents them.
    public static string Describe(int c) => c switch
    {
        0 => "Clear", 1 => "Mostly clear", 2 => "Partly cloudy", 3 => "Overcast", 45 or 48 => "Fog",
        >= 51 and <= 57 => "Drizzle", >= 61 and <= 67 => "Rain", >= 71 and <= 77 => "Snow", >= 80 and <= 82 => "Showers",
        85 or 86 => "Snow showers", >= 95 and <= 99 => "Thunderstorm", _ => "Unknown"
    };

    public void CopyTo(Action<string, double> n, Action<string, string> t)
    {
        if (SimHubSource.Demo)
        {
            n("weather.temp", 18); n("weather.feels", 16); n("weather.wind", 12); n("weather.hi", 21); n("weather.lo", 11);
            t("weather.desc", "Partly cloudy"); t("weather.city", "Berlin"); return;
        }
        if (City.Trim() == "") { t("weather.desc", "Set a city in Settings"); t("weather.city", ""); return; }
        if (txt.IsEmpty) { t("weather.desc", "Loading…"); t("weather.city", ""); return; }
        foreach (var kv in num) n(kv.Key, kv.Value);
        foreach (var kv in txt) t(kv.Key, kv.Value);
    }
}
