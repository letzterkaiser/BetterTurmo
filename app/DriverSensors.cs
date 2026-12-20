using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
namespace BetterTurmo;

public static class Elevation
{
    public static bool IsAdmin { get { using var id = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); } }

    // Starts this exe again behind the UAC prompt. The new copy waits for this process to exit first (it needs the same COM port and single-instance lock).
    // Returns false if the user declined the prompt.
    public static bool RelaunchElevated(IEnumerable<string> args)
    {
        try
        {
            var all = args.ToList(); var list = new List<string>();
            for (int i = 0; i < all.Count; i++) { if (all[i] == "--wait-pid") { i++; continue; } list.Add("\"" + all[i] + "\""); }   // drop any old wait-pid pair
            list.Add("--wait-pid"); list.Add(Environment.ProcessId.ToString());
            Process.Start(new ProcessStartInfo(Environment.ProcessPath, string.Join(" ", list)) { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch (Win32Exception) { return false; }
    }
}

// Starts BetterTurmo at logon. An elevated app can't start from the plain Run key without a UAC prompt, so when we are elevated we register a
// highest-privilege logon task instead (XML import so the task has no 72-hour run limit).
public static class AutoStart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void Apply(bool enable, bool tray)
    {
        string exe = Environment.ProcessPath;
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
        k?.DeleteValue("Ekran", false);   // entries from before the rename
        if (Elevation.IsAdmin) Schtasks("/Delete /TN Ekran /F");
        if (Elevation.IsAdmin)
        {
            if (enable) CreateTask(exe, tray); else Schtasks("/Delete /TN BetterTurmo /F");
            k?.DeleteValue("BetterTurmo", false);
        }
        else if (enable) k?.SetValue("BetterTurmo", $"\"{exe}\"" + (tray ? " --tray" : ""));
        else k?.DeleteValue("BetterTurmo", false);
    }

    static void CreateTask(string exe, bool tray)
    {
        string user = WindowsIdentity.GetCurrent().Name;
        string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{SecurityElement.Escape(user)}</UserId></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>{SecurityElement.Escape(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
  </Settings>
  <Actions Context=""Author""><Exec><Command>{SecurityElement.Escape(exe)}</Command>{(tray ? "<Arguments>--tray</Arguments>" : "")}</Exec></Actions>
</Task>";
        string file = Path.Combine(Path.GetTempPath(), "betterturmo-task.xml");
        File.WriteAllText(file, xml, System.Text.Encoding.Unicode);
        try { Schtasks($"/Create /TN BetterTurmo /XML \"{file}\" /F"); } finally { try { File.Delete(file); } catch { } }
    }

    static void Schtasks(string args)
    {
        try { using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false }); p?.WaitForExit(15000); } catch { }
    }
}

// CPU temperature / power / clock through LibreHardwareMonitor (needs administrator and the PawnIO driver). Runs on its own thread.
public static class DriverSensors
{
    public static volatile string Status = "off";
    static readonly ConcurrentDictionary<string, double> latest = new();
    static Thread th; static volatile bool stop;

    public static void Start()
    {
        if (th != null) return;
        if (!Elevation.IsAdmin) { Status = "needs administrator"; return; }
        stop = false; Status = "starting…";
        th = new Thread(Run) { IsBackground = true, Name = "ekran-hw" }; th.Start();
    }

    public static void Stop() { stop = true; }

    public static void CopyTo(Action<string, double> set) { foreach (var kv in latest) set(kv.Key, kv.Value); }

    // Prefer the die temperature; fall back to package, control temp, then the hottest core/CCD.
    public static ISensor PickTemp(IEnumerable<ISensor> temps)
    {
        var l = temps.Where(s => s.Value.HasValue).ToList();
        return l.FirstOrDefault(s => s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase))
            ?? l.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
            ?? l.FirstOrDefault(s => s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase))
            ?? l.OrderByDescending(s => s.Value).FirstOrDefault();
    }

    static void Run()
    {
        Computer pc;
        try { pc = new Computer { IsCpuEnabled = true }; pc.Open(); }
        catch (Exception e) { Status = "failed: " + e.Message; return; }

        int misses = 0;
        while (!stop)
        {
            try
            {
                double clkSum = 0; int clkN = 0; double? power = null, temp = null;
                foreach (var hw in pc.Hardware)
                {
                    if (hw.HardwareType != HardwareType.Cpu) continue;
                    hw.Update();
                    var t = PickTemp(hw.Sensors.Where(s => s.SensorType == SensorType.Temperature));
                    if (t != null) temp = t.Value;
                    foreach (var s in hw.Sensors)
                    {
                        if (!s.Value.HasValue) continue;
                        if (s.SensorType == SensorType.Power && s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)) power = s.Value;
                        if (s.SensorType == SensorType.Clock && s.Name.StartsWith("Core", StringComparison.OrdinalIgnoreCase) && !s.Name.Contains("Effective", StringComparison.OrdinalIgnoreCase)) { clkSum += s.Value.Value; clkN++; }
                    }
                }
                if (temp.HasValue) { latest["cpu.temp"] = temp.Value; Status = "running · CPU temperature OK"; misses = 0; }
                else if (++misses >= 4) Status = "no CPU sensors found: install the PawnIO driver, then restart BetterTurmo";
                if (power.HasValue) latest["cpu.power"] = power.Value;
                if (clkN > 0) latest["cpu.clock"] = clkSum / clkN;
            }
            catch (Exception e) { Status = "error: " + e.Message; }
            Thread.Sleep(1000);
        }
        try { pc.Close(); } catch { }
    }
}
