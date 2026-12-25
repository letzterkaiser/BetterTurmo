using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.Win32;
namespace BetterTurmo;

// Looks for a newer GitHub release (at start and twice a day, or on demand) and can install it: downloads the setup, checks the
// maintainer's signature on it (made on their PC by installer\release.ps1; the key is not on GitHub), then runs it silently once this app has exited, and the new version starts again.
// Only a copy that the installer put there can update itself (a build folder cannot). Nothing is sent but a generic user agent.
public static class Updates
{
    const string Repo = "letzterkaiser/BetterTurmo", AppId = "{B7D1C0A4-5E2F-4C58-9A77-0B3F6E1D2A94}_is1";
    public const string Page = "https://github.com/" + Repo + "/releases/latest";
    const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEZrabd1jZPD9Rw7DTLpC/N31kpUSWAUxY2C2fUw8toPtfD+Jy0u457lAHIjtpMbHR+k5xc7xzjVy4/zQZJcS5hw==";
    const long MaxSetup = 300_000_000;
    // Test hook: BETTERTURMO_UPDATE_API points at a fake release list (and then downloads from its address are allowed).
    static readonly string ApiOverride = Environment.GetEnvironmentVariable("BETTERTURMO_UPDATE_API");

    public static volatile string Latest;     // e.g. "v1.2.2" when a newer release exists
    public static volatile string Status = "not checked";
    static volatile string assetUrl, assetSha, assetSig;
    public static event Action Found;          // raised on every check that finds a newer release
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
            using var http = Client(TimeSpan.FromSeconds(10));
            string json = await http.GetStringAsync(ApiOverride ?? $"https://api.github.com/repos/{Repo}/releases/latest");
            var me = System.Reflection.Assembly.GetEntryAssembly().GetName().Version;
            if (Parse(json, me, out string tag, out string url, out string sha, out string sig))
            {
                Latest = tag; assetUrl = url; assetSha = sha; assetSig = sig;
                Status = "update available: " + tag + (url == null || sha == null || sig == null ? " (not signed, so it has to be installed by hand)" : "");
                Found?.Invoke();
            }
            else { Latest = null; assetUrl = assetSha = assetSig = null; Status = "up to date"; }
        }
        catch (Exception e) { Status = "could not check (" + e.Message + ")"; }
    }

    static HttpClient Client(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("BetterTurmo-update-check");
        return http;
    }

    // Release JSON -> is it newer than `running`, and which setup file (with its published SHA-256) and signature file belong to it.
    public static bool Parse(string json, Version running, out string tag, out string url, out string sha, out string sig)
    {
        url = sha = sig = null;
        using var d = JsonDocument.Parse(json);
        tag = d.RootElement.GetProperty("tag_name").GetString();
        if (!Auto.IsNewer(tag, running)) return false;
        if (d.RootElement.TryGetProperty("assets", out var assets))
        {
            foreach (var a in assets.EnumerateArray())
            {
                string name = a.GetProperty("name").GetString() ?? "";
                if (!Regex.IsMatch(name, @"^BetterTurmo-Setup-[0-9A-Za-z.\-]+\.exe$")) continue;
                url = a.GetProperty("browser_download_url").GetString();
                string dg = a.TryGetProperty("digest", out var g) ? g.GetString() : null;
                sha = dg != null && dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && dg.Length == 71 ? dg[7..] : null;
                foreach (var b in assets.EnumerateArray()) if (b.GetProperty("name").GetString() == name + ".sig") sig = b.GetProperty("browser_download_url").GetString();
                break;
            }
        }
        return true;
    }

    // True when `sig` (base64) is the maintainer's signature for this version and this file hash. The version is signed too, so an old setup can't pose as a new one.
    public static bool Signed(string tag, string shaHex, string sig, string publicKey = PublicKey)
    {
        try
        {
            using var k = ECDsa.Create(); k.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return k.VerifyData(System.Text.Encoding.UTF8.GetBytes("BetterTurmo " + tag + "\n" + shaHex.ToLowerInvariant()), Convert.FromBase64String(sig.Trim()), HashAlgorithmName.SHA256);
        }
        catch (Exception e) when (e is FormatException or CryptographicException) { return false; }
    }

    // Was this copy put here by the installer (so running the new setup replaces it)? machine = installed for all users (needs administrator).
    public static bool Installed(out bool machine)
    {
        string here = AppContext.BaseDirectory.TrimEnd('\\');
        foreach (var (root, m) in new[] { (Registry.CurrentUser, false), (Registry.LocalMachine, true) })
        {
            using var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppId);
            if (k?.GetValue("InstallLocation") is string loc && string.Equals(loc.TrimEnd('\\'), here, StringComparison.OrdinalIgnoreCase)) { machine = m; return true; }
        }
        machine = false; return false;
    }

    public static bool CanInstall => Latest != null && assetUrl != null && assetSha != null && assetSig != null && Installed(out _);

    // Downloads the setup into %APPDATA%\BetterTurmo\update and returns its path once the checksum and the signature are right.
    public static async Task<string> DownloadAsync()
    {
        string url = assetUrl, sha = assetSha, sigUrl = assetSig, tag = Latest;
        if (url == null || sha == null || sigUrl == null) throw new InvalidOperationException("this release has no signed installer");
        if (ApiOverride == null && new[] { url, sigUrl }.Any(u => !u.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.Ordinal))) throw new InvalidOperationException("unexpected download address");
        string dir = Path.Combine(Settings.Dir, "update"); Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, Path.GetFileName(new Uri(url).LocalPath));
        string sig;
        using (var http = Client(TimeSpan.FromSeconds(30))) sig = await http.GetStringAsync(sigUrl);
        if (!Signed(tag, sha, sig)) throw new InvalidOperationException("the update is not signed by the maker of BetterTurmo, so it was not installed");
        using (var http = Client(TimeSpan.FromMinutes(10)))
        using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            if (resp.Content.Headers.ContentLength > MaxSetup) throw new InvalidOperationException("the download is too large");
            using var fs = File.Create(file); await resp.Content.CopyToAsync(fs);
        }
        using (var s = File.OpenRead(file))
            if (!Convert.ToHexString(await SHA256.HashDataAsync(s)).Equals(sha, StringComparison.OrdinalIgnoreCase)) { s.Close(); File.Delete(file); throw new InvalidOperationException("the download is damaged (checksum does not match)"); }
        return file;
    }

    // Runs the setup after this process has exited (the installer must not find the app running). The caller closes the app right after.
    public static void Launch(string setup, bool machine)
    {
        string dir = Path.GetDirectoryName(setup), cmd = Path.Combine(dir, "apply-update.cmd"); int pid = Environment.ProcessId;
        string args = $"/SILENT /NORESTART /SUPPRESSMSGBOXES {(machine ? "/ALLUSERS" : "/CURRENTUSER")} /relaunch=1 /LOG=\"{Path.Combine(dir, "update.log")}\"";
        File.WriteAllText(cmd, string.Join("\r\n", "@echo off", "chcp 65001 >nul", "set n=0", ":w",
            $"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul", "if errorlevel 1 goto go", "set /a n+=1", "if %n% gtr 60 exit /b 1", "ping -n 2 127.0.0.1 >nul", "goto w",
            ":go", $"\"{setup}\" {args}", ""), new System.Text.UTF8Encoding(false));
        var psi = new ProcessStartInfo("cmd.exe", $"/c \"\"{cmd}\"\"") { WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true, UseShellExecute = false };
        if (machine && !Elevation.IsAdmin) { psi.UseShellExecute = true; psi.Verb = "runas"; }   // the system-wide copy needs administrator rights (one UAC prompt)
        Process.Start(psi);
    }

    // Removes downloaded setups left over from earlier updates (the running installer may still hold the newest one; that is retried next start).
    public static void Cleanup()
    {
        try { foreach (var f in Directory.GetFiles(Path.Combine(Settings.Dir, "update"))) try { File.Delete(f); } catch { } } catch { }
    }
}
