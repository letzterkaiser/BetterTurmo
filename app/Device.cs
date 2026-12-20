using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;
namespace BetterTurmo;

public interface IScreen : IDisposable { string Name { get; } void Draw(byte[] bgra, int w, int h); void Brightness(byte v); }

// WinUSB-generation protocol: 256-byte commands, AES-192-CBC over the first 240 bytes, IV in the last 16.
static class Proto
{
    static readonly byte[] Key = { 33, 6, 24, 23, 8, 49, 36, 8, 21, 129, 56, 111, 73, 40, 80, 101, 24, 92, 156, 104, 195, 9, 247, 102 };
    public static readonly Guid DeviceGuid = new Guid("88bae032-5a81-49f0-bc3d-a4ff138216d6");
    public static byte[] Command(byte op, int idx = -1, byte val = 0)
    {
        var b = new byte[256];
        using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
        b[0] = op; b[1] = 207; b[2] = 239;
        if (idx >= 0) b[idx] = val;
        var iv = new byte[16]; Buffer.BlockCopy(b, 240, iv, 0, 16);
        using (var aes = Aes.Create())
        {
            aes.Key = Key; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.None;
            var enc = aes.CreateEncryptor().TransformFinalBlock(b, 0, 240);
            Buffer.BlockCopy(enc, 0, b, 0, 240);
        }
        return b;
    }

}

// Minimal WinUSB client: find interface by GUID, open first bulk IN/OUT pipes.
sealed class UsbScreen : IScreen
{
    const uint GENERIC_RW = 0xC0000000, SHARE_RW = 3, OPEN_EXISTING = 3, ATTR_NORMAL = 0x80;
    const uint PIPE_TRANSFER_TIMEOUT = 3;
    IntPtr file, wu; byte outEp, inEp;
    public string Name => "WinUSB";

    [StructLayout(LayoutKind.Sequential)] struct SpDevIfData { public int cb; public Guid g; public int flags; public IntPtr res; }
    [StructLayout(LayoutKind.Sequential)] struct PipeInfo { public int type; public byte id; public ushort max; public byte interval; }
    [StructLayout(LayoutKind.Sequential)] struct IfDesc { public byte len, type, num, alt, eps, cls, sub, proto, str; }

    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr p, uint f);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, uint i, ref SpDevIfData o);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SpDevIfData d, IntPtr det, int sz, out int req, IntPtr dev);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)] static extern IntPtr CreateFile(string n, uint a, uint s, IntPtr sa, uint c, uint f, IntPtr t);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_Initialize(IntPtr f, out IntPtr h);
    [DllImport("winusb.dll")] static extern bool WinUsb_Free(IntPtr h);
    [DllImport("winusb.dll")] static extern bool WinUsb_QueryInterfaceSettings(IntPtr h, byte alt, out IfDesc d);
    [DllImport("winusb.dll")] static extern bool WinUsb_QueryPipe(IntPtr h, byte alt, byte idx, out PipeInfo p);
    [DllImport("winusb.dll")] static extern bool WinUsb_SetPipePolicy(IntPtr h, byte pipe, uint pol, uint len, ref uint val);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_WritePipe(IntPtr h, byte pipe, byte[] b, uint n, out uint done, IntPtr o);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_ReadPipe(IntPtr h, byte pipe, byte[] b, uint n, out uint done, IntPtr o);

    public static UsbScreen Open(Guid guid)
    {
        IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12); // PRESENT | DEVICEINTERFACE
        if (set == (IntPtr)(-1)) return null;
        try
        {
            var d = new SpDevIfData(); d.cb = Marshal.SizeOf(d);
            if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, 0, ref d)) return null;
            int req; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
            IntPtr det = Marshal.AllocHGlobal(req);
            try
            {
                Marshal.WriteInt32(det, IntPtr.Size == 8 ? 8 : 6); // cbSize of the detail struct
                if (!SetupDiGetDeviceInterfaceDetail(set, ref d, det, req, out req, IntPtr.Zero)) return null;
                string path = Marshal.PtrToStringAuto(det + 4);
                var u = new UsbScreen();
                u.file = CreateFile(path, GENERIC_RW, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, ATTR_NORMAL, IntPtr.Zero);
                if (u.file == (IntPtr)(-1)) return null;
                if (!WinUsb_Initialize(u.file, out u.wu)) { CloseHandle(u.file); return null; }
                IfDesc id; WinUsb_QueryInterfaceSettings(u.wu, 0, out id);
                for (byte i = 0; i < id.eps; i++)
                {
                    PipeInfo p; WinUsb_QueryPipe(u.wu, 0, i, out p);
                    if (p.type != 2) continue; // bulk only
                    if ((p.id & 0x80) != 0) { if (u.inEp == 0) u.inEp = p.id; } else if (u.outEp == 0) u.outEp = p.id;
                }
                if (u.outEp == 0 || u.inEp == 0) { u.Dispose(); return null; }
                uint t = 3000;
                WinUsb_SetPipePolicy(u.wu, u.outEp, PIPE_TRANSFER_TIMEOUT, 4, ref t);
                WinUsb_SetPipePolicy(u.wu, u.inEp, PIPE_TRANSFER_TIMEOUT, 4, ref t);
                return u;
            }
            finally { Marshal.FreeHGlobal(det); }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    public void Draw(byte[] bgra, int w, int h)
    {
        Write(Proto.Command(23)); ExpectAck(24); Write(bgra); ExpectAck(21);
    }

    public void Brightness(byte v) { Write(Proto.Command(3, 10, v)); }

    public void Write(byte[] b)
    {
        uint done;
        if (!WinUsb_WritePipe(wu, outEp, b, (uint)b.Length, out done, IntPtr.Zero) || done != b.Length)
            throw new IOException("write failed (" + Marshal.GetLastWin32Error() + ")");
    }

    public void ExpectAck(byte code)
    {
        var r = new byte[256]; uint n;
        if (!WinUsb_ReadPipe(wu, inEp, r, 256, out n, IntPtr.Zero)) throw new IOException("read failed (" + Marshal.GetLastWin32Error() + ")");
        if (r[0] != code || r[1] != 207 || r[2] != 239 || r[3] != 1) throw new IOException("unexpected ack " + r[0]);
    }

    public void Dispose()
    {
        if (wu != IntPtr.Zero) { WinUsb_Free(wu); wu = IntPtr.Zero; }
        if (file != IntPtr.Zero && file != (IntPtr)(-1)) { CloseHandle(file); file = IntPtr.Zero; }
    }
}
