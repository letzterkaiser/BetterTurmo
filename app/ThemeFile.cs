using System.IO.Compression;
using System.Security.Cryptography;
namespace BetterTurmo;

// A theme as one .btheme file: a zip with theme.json and the photos it uses (photos/<n>-<name>). Files come from other people, so Open
// checks everything first (sizes, names, screen size, photo paths, web addresses) and only Import writes to disk.
public static class ThemeFile
{
    public const string Ext = ".btheme";
    const int MaxFiles = 60, MaxWidgets = 1000, MaxDim = 2000;
    const long MaxJson = 5_000_000, MaxPhoto = 25_000_000, MaxTotal = 120_000_000;
    static readonly string[] ImageExt = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff" };

    public sealed class Package { public Theme Theme; public string Path; public List<string> WebUrls = new(); public bool RunsScript; }

    public static void Export(Theme t, string path)
    {
        var copy = t.Clone();
        var photos = new Dictionary<string, string>();   // name in the zip -> file on disk
        foreach (var w in copy.Widgets.Where(w => w.Type == "image" && !string.IsNullOrEmpty(w.Source)))
        {
            string disk = Environment.ExpandEnvironmentVariables(w.Source);
            if (!File.Exists(disk) || string.Equals(disk, MediaSource.ArtPath, StringComparison.OrdinalIgnoreCase)) continue;   // the live album art is not part of a theme
            string name = photos.FirstOrDefault(kv => kv.Value == disk).Key;
            if (name == null) { name = $"{photos.Count + 1}-{System.IO.Path.GetFileName(disk)}"; photos[name] = disk; }   // the number keeps same-named photos from different folders apart
            w.Source = "photos/" + name;
        }
        string tmp = path + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
            {
                using (var s = new StreamWriter(zip.CreateEntry("theme.json").Open())) s.Write(copy.ToJson());
                foreach (var kv in photos) zip.CreateEntryFromFile(kv.Value, "photos/" + kv.Key, CompressionLevel.Fastest);
            }
            File.Move(tmp, path, true);
        }
        finally { try { File.Delete(tmp); } catch { } }
    }

    // Reads and checks a file. Throws InvalidDataException with a message fit to show the user.
    public static Package Open(string path)
    {
        try
        {
            ZipArchive zip;
            try { zip = ZipFile.OpenRead(path); } catch (InvalidDataException) { throw new InvalidDataException("This is not a BetterTurmo theme file."); }
            using var _ = zip;
            if (zip.Entries.Count > MaxFiles) throw new InvalidDataException("It has too many files inside.");
            long total = 0;
            foreach (var e in zip.Entries)
            {
                total += e.Length;
                bool ok = e.FullName == "theme.json" ? e.Length <= MaxJson : IsPhotoName(e.FullName) && e.Length <= MaxPhoto;
                if (!ok) throw new InvalidDataException("It contains a file that is not allowed: " + Auto.Clip(e.FullName, 40));
            }
            if (total > MaxTotal) throw new InvalidDataException("It is too large.");
            var je = zip.GetEntry("theme.json") ?? throw new InvalidDataException("It has no theme.json inside.");
            string json; using (var ms = new MemoryStream()) { CopyLimited(je.Open(), ms, MaxJson); json = System.Text.Encoding.UTF8.GetString(ms.ToArray()); }
            var t = Theme.FromJson(json) ?? throw new InvalidDataException("The theme could not be read.");
            Check(t);
            var p = new Package { Theme = t, Path = path };
            foreach (var w in t.Widgets)
            {
                if (w.Type == "image") { if (w.Source.StartsWith("photos/") ? zip.GetEntry(w.Source) == null : !IsOurFolder(w.Source)) w.Source = ""; }   // other paths (C:\..., \\server\...) are dropped
                else if (w.Type == "web")
                {
                    if (!w.Text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !w.Text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) { w.Text = ""; w.Format = ""; continue; }
                    p.WebUrls.Add(w.Text); if (!string.IsNullOrWhiteSpace(w.Format)) p.RunsScript = true;
                }
            }
            return p;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        { throw new InvalidDataException("This is not a BetterTurmo theme file (" + e.Message + ")."); }
    }

    // photos/<one file name with an image extension>: no folders, so nothing can be written outside the photos folder.
    static bool IsPhotoName(string n) =>
        n.StartsWith("photos/") && n.Length > 7 && n[7..].IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0 && ImageExt.Contains(System.IO.Path.GetExtension(n).ToLowerInvariant());

    static void Check(Theme t)
    {
        t.Name = (t.Name ?? "").Trim();
        if (t.Name.Length == 0 || EditorView.Sanitize(t.Name).Length == 0) throw new InvalidDataException("The theme has no name.");
        t.Name = Auto.Clip(t.Name, 60);
        if (t.Width < 16 || t.Height < 16 || t.Width > MaxDim || t.Height > MaxDim) throw new InvalidDataException("The theme's screen size is not valid.");
        if (t.Widgets == null || t.Widgets.Count > MaxWidgets) throw new InvalidDataException("The theme has too many widgets.");
        foreach (var w in t.Widgets) { w.Source ??= ""; w.Text ??= ""; w.Format ??= ""; }
    }

    // Only files in BetterTurmo's own folder (like the live album art) may be named by a theme; this also stops \\server\share paths that make Windows send a login.
    static bool IsOurFolder(string src)
    {
        try { return System.IO.Path.GetFullPath(Environment.ExpandEnvironmentVariables(src)).StartsWith(System.IO.Path.GetFullPath(Settings.Dir) + "\\", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    static void CopyLimited(Stream from, Stream to, long max)
    {
        using (from)
        {
            var buf = new byte[81920]; long n = 0; int r;
            while ((r = from.Read(buf, 0, buf.Length)) > 0) { n += r; if (n > max) throw new InvalidDataException("A file inside is larger than it says."); to.Write(buf, 0, r); }
        }
    }

    // Writes the photos and the theme into the given folders. Never overwrites: the name and file get a number if taken.
    public static Theme Import(Package p, string themeDir, string photoDir, IEnumerable<string> takenNames)
    {
        var t = p.Theme; var taken = new HashSet<string>(takenNames, StringComparer.OrdinalIgnoreCase);
        string baseName = t.Name, name = baseName; for (int i = 2; taken.Contains(name); i++) name = $"{baseName} ({i})";
        t.Name = name;
        Directory.CreateDirectory(themeDir); Directory.CreateDirectory(photoDir);
        using (var zip = ZipFile.OpenRead(p.Path))
            foreach (var w in t.Widgets.Where(w => w.Type == "image" && w.Source.StartsWith("photos/")))
            {
                using var ms = new MemoryStream(); CopyLimited(zip.GetEntry(w.Source).Open(), ms, MaxPhoto);
                string file = System.IO.Path.GetFileName(w.Source); file = file[(file.IndexOf('-') + 1)..];   // drop the export number
                string dest = System.IO.Path.Combine(photoDir, Convert.ToHexString(SHA1.HashData(ms.ToArray()))[..8] + "-" + file);   // same photo imported twice is stored once
                if (!File.Exists(dest)) File.WriteAllBytes(dest, ms.ToArray());
                w.Source = Portable(dest);
            }
        string path = System.IO.Path.Combine(themeDir, EditorView.Sanitize(name) + ".json");
        for (int i = 2; File.Exists(path); i++) path = System.IO.Path.Combine(themeDir, EditorView.Sanitize(name) + $" ({i}).json");
        File.WriteAllText(path, t.ToJson());
        t.FilePath = path; return t;
    }

    // Same form the editor uses for photos, so a saved theme still works when the user name or drive changes.
    static string Portable(string p)
    {
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return p.StartsWith(roaming, StringComparison.OrdinalIgnoreCase) ? "%APPDATA%" + p[roaming.Length..] : p;
    }
}
