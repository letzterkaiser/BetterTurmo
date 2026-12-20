namespace BetterTurmo;

// Focus / break timer for the screen. Runs on the UI thread only (buttons, tray menu and the per-frame CopyTo all live there).
public sealed class Pomodoro : IGameSource
{
    public static readonly Pomodoro Instance = new();
    public int WorkMin = 25, BreakMin = 5;
    public event Action<string> PhaseChanged;   // "Break time" / "Back to focus", for a tray balloon

    public string Name => "Timer"; public string Status => "";
    public bool Active => false; public bool GameRunning => false;   // never counts as a game

    public bool Running => running;
    bool running, working = true, started; double left = -1; internal long last;
    double Len => (working ? WorkMin : BreakMin) * 60.0;

    public void Toggle() { Tick(); if (left < 0) left = Len; running = !running; started = true; last = Environment.TickCount64; }
    public void Reset() { running = false; started = false; working = true; left = -1; }

    // Moves the clock on by the time since the last call; a finished phase flips to the other one and carries the overshoot.
    public void Tick(long now = 0)
    {
        if (now == 0) now = Environment.TickCount64;
        double dt = Math.Min((now - last) / 1000.0, 5); last = now;   // a long gap (the PC slept) must not flip phases over and over
        if (!running) return;
        left -= dt;
        if (left <= 0) { working = !working; left += Len; PhaseChanged?.Invoke(working ? "Back to focus" : "Break time"); }
    }

    public string Phase => running ? (working ? "FOCUS" : "BREAK") : started ? "PAUSED" : "READY";
    public string Clock => TimeSpan.FromSeconds(Math.Ceiling(left < 0 ? Len : left)).ToString(@"mm\:ss");   // phases are under an hour
    public double Percent => left < 0 ? 0 : 100 * (1 - left / Len);

    public void CopyTo(Action<string, double> num, Action<string, string> text)
    {
        Tick();
        text("timer.text", Clock); text("timer.phase", Phase); num("timer.pct", Percent); num("timer.running", running ? 1 : 0);
    }
}
