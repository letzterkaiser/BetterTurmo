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

// Hardware readings through LibreHardwareMonitor on its own thread: CPU temperature, power and clock, motherboard fan, hottest disk (all need
// administrator and the PawnIO driver) plus AMD / Intel GPU values (no administrator needed) when there is no NVIDIA card for NVML to read.
public static class DriverSensors
{
    public static volatile string Status = "off";
    static readonly ConcurrentDictionary<string, double> latest = new();
    static Thread th; static volatile bool stop;

    public static void Start(bool cpu)
    {
        if (th != null) return;
        stop = false; Status = "starting…";
        th = new Thread(() => Run(cpu && Elevation.IsAdmin, cpu)) { IsBackground = true, Name = "betterturmo-hw" }; th.Start();
    }

    public static void Stop() { stop = true; th?.Join(3000); th = null; latest.Clear(); Status = "off"; }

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

    static IEnumerable<IHardware> Walk(IEnumerable<IHardware> hw) => hw.SelectMany(h => new[] { h }.Concat(Walk(h.SubHardware)));

    static void Run(bool admin, bool wantCpu)
    {
        Computer pc;
        try { pc = new Computer { IsCpuEnabled = admin, IsMotherboardEnabled = admin, IsStorageEnabled = admin, IsGpuEnabled = true }; pc.Open(); }
        catch (Exception e) { Status = "failed: " + e.Message; return; }

        int misses = 0, round = 0; string cpuNote = wantCpu ? (admin ? "CPU: starting…" : "CPU: needs administrator") : "CPU sensors off", gpuNote = "";
        while (!stop)
        {
            try
            {
                double clkSum = 0; int clkN = 0; double? power = null, temp = null, fanCpu = null, fanMax = null, diskTemp = null;
                foreach (var hw in Walk(pc.Hardware))
                {
                    var type = hw.HardwareType;
                    if (type == HardwareType.Storage) { if (round % 10 != 0) continue; }   // disk SMART reads: every 10 s is plenty
                    else if (type is not (HardwareType.Cpu or HardwareType.GpuAmd or HardwareType.GpuIntel or HardwareType.SuperIO or HardwareType.Motherboard
                                          or HardwareType.EmbeddedController)) continue;
                    if (type is HardwareType.GpuAmd or HardwareType.GpuIntel) { if (Sensors.NvOk || gpuNote != "" && !hw.Name.Equals(gpuNote)) continue; }
                    hw.Update();
                    switch (type)
                    {
                        case HardwareType.Cpu:
                            var t = PickTemp(hw.Sensors.Where(s => s.SensorType == SensorType.Temperature));
                            if (t != null) temp = t.Value;
                            foreach (var s in hw.Sensors)
                            {
                                if (!s.Value.HasValue) continue;
                                if (s.SensorType == SensorType.Power && s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)) power = s.Value;
                                if (s.SensorType == SensorType.Clock && s.Name.StartsWith("Core", StringComparison.OrdinalIgnoreCase) && !s.Name.Contains("Effective", StringComparison.OrdinalIgnoreCase)) { clkSum += s.Value.Value; clkN++; }
                            }
                            break;
                        case HardwareType.GpuAmd or HardwareType.GpuIntel:
                            gpuNote = hw.Name; ReadGpu(hw); break;
                        case HardwareType.Storage:
                            foreach (var s in hw.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value.HasValue)) diskTemp = Math.Max(diskTemp ?? 0, s.Value.Value);
                            break;
                        default:   // motherboard / Super I/O fans
                            foreach (var s in hw.Sensors.Where(s => s.SensorType == SensorType.Fan && s.Value is > 0))
                            {
                                if (s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase)) fanCpu = s.Value;
                                fanMax = Math.Max(fanMax ?? 0, s.Value.Value);
                            }
                            break;
                    }
                }
                if (admin && wantCpu)
                {
                    if (temp.HasValue) { latest["cpu.temp"] = temp.Value; cpuNote = "CPU temperature OK"; misses = 0; }
                    else if (++misses >= 4) cpuNote = "no CPU sensors found: install the PawnIO driver, then restart BetterTurmo";
                    if (power.HasValue) latest["cpu.power"] = power.Value;
                    if (clkN > 0) latest["cpu.clock"] = clkSum / clkN;
                }
                if (admin) { if ((fanCpu ?? fanMax).HasValue) latest["fan.cpu"] = (fanCpu ?? fanMax).Value; if (diskTemp.HasValue) latest["disk.temp"] = diskTemp.Value; }
                Status = "running · " + cpuNote + (gpuNote != "" ? " · GPU: " + gpuNote : "");
                round++;
            }
            catch (Exception e) { Status = "error: " + e.Message; }
            Thread.Sleep(1000);
        }
        try { pc.Close(); } catch { }
    }

    // AMD / Intel GPU: pick load, temperature, power, memory and fan from LibreHardwareMonitor's differently named sensors.
    static void ReadGpu(IHardware hw)
    {
        var s = hw.Sensors.Where(x => x.Value.HasValue).ToList();
        double? Named(SensorType t, params string[] names) { foreach (var n in names) { var f = s.FirstOrDefault(x => x.SensorType == t && x.Name.Contains(n, StringComparison.OrdinalIgnoreCase)); if (f != null) return f.Value; } return null; }
        double? First(SensorType t) => s.FirstOrDefault(x => x.SensorType == t)?.Value;
        var load = Named(SensorType.Load, "GPU Core", "D3D 3D") ?? First(SensorType.Load);
        var temp = Named(SensorType.Temperature, "GPU Core", "GPU Hot Spot") ?? First(SensorType.Temperature);
        var power = Named(SensorType.Power, "GPU Package", "GPU Core", "GPU Total") ?? First(SensorType.Power);
        double? used = Named(SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used"), total = Named(SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total");
        var fan = First(SensorType.Fan);
        if (load.HasValue) latest["gpu.load"] = load.Value;
        if (temp.HasValue) latest["gpu.temp"] = temp.Value;
        if (power.HasValue) latest["gpu.power"] = power.Value;
        if (used.HasValue && total is > 0) latest["gpu.vram"] = 100 * used.Value / total.Value;
        else if (Named(SensorType.Load, "GPU Memory") is double m) latest["gpu.vram"] = m;
        if (fan is > 0) latest["fan.gpu"] = fan.Value;
    }
}
