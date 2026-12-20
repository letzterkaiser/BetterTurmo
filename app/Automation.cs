namespace BetterTurmo;

// Small pure helpers for the schedule, rotation and update features (kept apart from the UI so --selfcheck can test them).
public static class Auto
{
    // True when `now` is inside the window from..to ("22:00" to "07:00" crosses midnight). Bad or equal times mean never.
    public static bool InWindow(TimeSpan now, string from, string to)
    {
        if (!TimeSpan.TryParse(from, out var f) || !TimeSpan.TryParse(to, out var t) || f == t) return false;
        return f < t ? now >= f && now < t : now >= f || now < t;
    }

    // The name after `current` in the list (before it when step is -1), wrapping around. An unknown current starts at the edge. Null for an empty list.
    public static string Next(IList<string> names, string current, int step = 1)
    {
        if (names.Count == 0) return null;
        int i = names.IndexOf(current);
        if (i < 0) return step > 0 ? names[0] : names[^1];
        return names[((i + step) % names.Count + names.Count) % names.Count];
    }

    // True when the release tag ("v1.2.0") is a higher version than the running one.
    public static bool IsNewer(string tag, Version running)
    {
        string s = (tag ?? "").Trim().TrimStart('v', 'V'); int cut = s.IndexOfAny(new[] { '-', '+' }); if (cut >= 0) s = s[..cut];
        return Version.TryParse(s, out var v) && v > running;
    }

    // Cuts text to n characters so a long song title cannot wrap into the widget below it.
    public static string Clip(string s, int n) => s == null ? "" : s.Length <= n ? s : s[..Math.Max(0, n - 1)].TrimEnd() + "…";
}
