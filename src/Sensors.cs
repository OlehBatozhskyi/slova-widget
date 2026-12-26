using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

// ---- датчики: нагрузка и температуры ----
// Видеокарта: драйвер NVIDIA (nvml) или сама Windows, как в диспетчере задач. Диски: Windows. Температуру процессора Windows без драйвера не отдаёт,
// поэтому она берётся у программы, которая уже запущена: HWiNFO, MSI Afterburner, Core Temp или LibreHardwareMonitor
static class Hw
{
    public class Row
    {
        public string Group,
            Label,
            Unit;
        public double V;
    }

    public static volatile Dictionary<string, object> Now;
    public static volatile int Stamp;
    static volatile bool want,
        fast;
    static readonly AutoResetEvent go = new AutoResetEvent(false);
    static Thread th;
    static readonly Dictionary<string, double> max = new Dictionary<string, double>();
    static readonly Dictionary<string, List<double[]>> hist = new Dictionary<string, List<double[]>>();

    public static void Want(bool on, bool often)
    {
        bool wake = on && !want || often && !fast;
        want = on;
        fast = often;
        if (on && th == null)
        {
            th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            th.Start();
        }
        if (wake)
            go.Set();
    }

    static void Loop()
    {
        while (true)
        {
            if (!want)
            {
                go.WaitOne();
                continue;
            }
            try
            {
                Now = Read();
                Stamp++;
            }
            catch (Exception) { }
            go.WaitOne(fast ? 1000 : 2000);
        }
    }

    public static double? Num(Dictionary<string, object> d, string g, string k)
    {
        object o,
            v;
        if (d == null || !d.TryGetValue(g, out o) || !((Dictionary<string, object>)o).TryGetValue(k, out v) || v == null)
            return null;
        return Convert.ToDouble(v);
    }

    // -- счётчики Windows
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string s, IntPtr u, out IntPtr q);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr q, string p, IntPtr u, out IntPtr c);

    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr q);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhGetFormattedCounterArray(IntPtr c, uint f, ref int size, ref int n, IntPtr b);

    static IntPtr qry,
        cLoad,
        cFreq,
        cPerf,
        cGpu,
        cMem;
    static bool pdh;

    static IntPtr Add(string p)
    {
        IntPtr c;
        return PdhAddEnglishCounter(qry, p, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero;
    }

    static List<KeyValuePair<string, double>> Arr(IntPtr c)
    {
        var l = new List<KeyValuePair<string, double>>();
        if (c == IntPtr.Zero)
            return l;
        int size = 0,
            n = 0;
        PdhGetFormattedCounterArray(c, 0x8200, ref size, ref n, IntPtr.Zero);
        if (size <= 0)
            return l;
        var b = Marshal.AllocHGlobal(size);
        try
        {
            if (PdhGetFormattedCounterArray(c, 0x8200, ref size, ref n, b) == 0)
                for (int i = 0; i < n; i++)
                {
                    var p = b + i * 24;
                    if (Marshal.ReadInt32(p, 8) > 1)
                        continue;
                    l.Add(
                        new KeyValuePair<string, double>(
                            Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)),
                            BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, 16))
                        )
                    );
                }
        }
        finally
        {
            Marshal.FreeHGlobal(b);
        }
        return l;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MEM
    {
        public int len,
            load;
        public ulong total,
            avail,
            a,
            b,
            c,
            d,
            e;
    }

    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref MEM m);

    // -- NVIDIA
    [DllImport("nvml.dll")]
    static extern int nvmlInit_v2();

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetTemperature(IntPtr d, int s, out uint t);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetUtilizationRates(IntPtr d, uint[] u);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetMemoryInfo(IntPtr d, ulong[] m);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetFanSpeed(IntPtr d, out uint p);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetClockInfo(IntPtr d, int type, out uint mhz);

    [DllImport("nvml.dll", CharSet = CharSet.Ansi)]
    static extern int nvmlDeviceGetName(IntPtr d, StringBuilder s, uint n);

    static int nv;
    static IntPtr card; // 0 не пробовали, 1 есть, 2 нет

    static bool Nvidia(Dictionary<string, object> g)
    {
        try
        {
            if (nv == 0)
                nv = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out card) == 0 ? 1 : 2;
            if (nv != 1)
                return false;
            uint u;
            var a = new uint[2];
            var m = new ulong[3];
            var s = new StringBuilder(96);
            if (nvmlDeviceGetTemperature(card, 0, out u) != 0)
            {
                nv = 0;
                return false;
            }
            g["temp"] = (double)u;
            if (nvmlDeviceGetName(card, s, 96) == 0)
                g["name"] = s.ToString().Replace("NVIDIA ", "");
            if (nvmlDeviceGetUtilizationRates(card, a) == 0)
                g["load"] = (double)a[0];
            if (nvmlDeviceGetMemoryInfo(card, m) == 0)
            {
                g["mem"] = m[2] / 1073741824.0;
                g["memTotal"] = m[0] / 1073741824.0;
            }
            if (nvmlDeviceGetPowerUsage(card, out u) == 0)
                g["power"] = u / 1000.0;
            if (nvmlDeviceGetFanSpeed(card, out u) == 0)
                g["fan"] = u + " %";
            if (nvmlDeviceGetClockInfo(card, 0, out u) == 0)
                g["clock"] = u / 1000.0;
            return true;
        }
        catch (DllNotFoundException)
        {
            nv = 2;
        }
        catch (EntryPointNotFoundException)
        {
            nv = 2;
        }
        return false;
    }

    // -- любая видеокарта: то же, что показывает диспетчер задач
    [StructLayout(LayoutKind.Sequential)]
    struct ENUM
    {
        public uint n;
        public IntPtr p;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ASK
    {
        public uint a,
            type;
        public IntPtr p;
        public uint size;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CLOSE
    {
        public uint a;
    }

    [DllImport("gdi32.dll")]
    static extern int D3DKMTEnumAdapters2(ref ENUM e);

    [DllImport("gdi32.dll")]
    static extern int D3DKMTQueryAdapterInfo(ref ASK q);

    [DllImport("gdi32.dll")]
    static extern int D3DKMTCloseAdapter(ref CLOSE c);

    static uint adp;
    static string luid,
        adpName;
    static double adpMem;
    static bool looked;

    static byte[] Ask(uint a, uint type, int size)
    {
        var b = Marshal.AllocHGlobal(size);
        try
        {
            for (int i = 0; i < size; i++)
                Marshal.WriteByte(b, i, 0);
            var q = new ASK
            {
                a = a,
                type = type,
                p = b,
                size = (uint)size,
            };
            if (D3DKMTQueryAdapterInfo(ref q) != 0)
                return null;
            var r = new byte[size];
            Marshal.Copy(b, r, 0, size);
            return r;
        }
        finally
        {
            Marshal.FreeHGlobal(b);
        }
    }

    static void Find()
    {
        looked = true;
        var e = new ENUM { n = 32, p = Marshal.AllocHGlobal(32 * 20) };
        try
        {
            if (D3DKMTEnumAdapters2(ref e) != 0)
                return;
            for (int i = 0; i < e.n; i++)
            {
                uint a = (uint)Marshal.ReadInt32(e.p, i * 20);
                var t = Ask(a, 15, 4);
                var seg = Ask(a, 3, 24);
                double m = seg == null ? 0 : BitConverter.ToUInt64(seg, 0) / 1073741824.0;
                bool soft = t != null && (t[0] & 4) != 0;
                if (soft || adp != 0 && m <= adpMem)
                {
                    var c = new CLOSE { a = a };
                    D3DKMTCloseAdapter(ref c);
                    continue;
                }
                adp = a;
                adpMem = m;
                luid =
                    "luid_0x"
                    + Marshal.ReadInt32(e.p, i * 20 + 8).ToString("X8")
                    + "_0x"
                    + Marshal.ReadInt32(e.p, i * 20 + 4).ToString("X8");
                var nm = Ask(a, 8, 2080);
                adpName = nm == null ? "" : Encoding.Unicode.GetString(nm, 0, 520).Split('\0')[0];
            }
        }
        finally
        {
            Marshal.FreeHGlobal(e.p);
        }
    }

    static void AnyGpu(Dictionary<string, object> g)
    {
        if (!looked)
            Find();
        if (adp == 0)
            return;
        g["name"] = adpName;
        var p = Ask(adp, 62, 64);
        if (p != null)
        {
            uint t = BitConverter.ToUInt32(p, 56),
                f = BitConverter.ToUInt32(p, 48);
            if (t > 0 && t < 2000)
                g["temp"] = t / 10.0;
            if (f > 0)
                g["fan"] = f + " об/мин";
        }
        if (cGpu == IntPtr.Zero && pdh)
        {
            cGpu = Add("\\GPU Engine(*engtype_3D)\\Utilization Percentage");
            cMem = Add("\\GPU Adapter Memory(*)\\Dedicated Usage");
            return;
        }
        Func<string, bool> mine = n => n.IndexOf(luid, StringComparison.OrdinalIgnoreCase) >= 0;
        g["load"] = Math.Min(100, Arr(cGpu).Where(x => mine(x.Key)).Sum(x => x.Value));
        var u = Arr(cMem).Where(x => mine(x.Key)).Sum(x => x.Value) / 1073741824.0;
        if (adpMem > 0)
        {
            g["mem"] = u;
            g["memTotal"] = adpMem;
        }
    }

    // -- диски
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(
        string n,
        uint a,
        uint sh,
        IntPtr s,
        uint c,
        uint f,
        IntPtr t
    );

    [DllImport("kernel32.dll")]
    static extern bool DeviceIoControl(
        Microsoft.Win32.SafeHandles.SafeFileHandle h,
        uint code,
        int[] i,
        int il,
        byte[] o,
        int ol,
        out int r,
        IntPtr v
    );

    static object[] disks = new object[0];
    static DateTime diskAt;

    static object[] Disks()
    {
        if (DateTime.UtcNow - diskAt < TimeSpan.FromSeconds(10))
            return disks;
        diskAt = DateTime.UtcNow;
        var l = new List<object>();
        for (int n = 0; n < 8; n++)
            using (var h = CreateFile("\\\\.\\PhysicalDrive" + n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid)
                    continue;
                int r;
                var b = new byte[1024];
                string name = "Диск " + (n + 1);
                if (DeviceIoControl(h, 0x2D1400, new[] { 0, 0, 0 }, 12, b, b.Length, out r, IntPtr.Zero))
                {
                    int at = BitConverter.ToInt32(b, 16);
                    if (at > 0 && at < 1000)
                    {
                        var s = Encoding.ASCII.GetString(b, at, 1024 - at).Split('\0')[0].Trim();
                        if (s != "")
                            name = s;
                    }
                }
                foreach (int prop in new[] { 52, 51 })
                {
                    b = new byte[1024];
                    if (
                        !DeviceIoControl(h, 0x2D1400, new[] { prop, 0, 0 }, 12, b, b.Length, out r, IntPtr.Zero)
                        || r < 28
                        || BitConverter.ToInt16(b, 12) < 1
                    )
                        continue;
                    int t = BitConverter.ToInt16(b, 26);
                    if (t > 0 && t < 120)
                    {
                        l.Add(new Dictionary<string, object> { { "name", name }, { "temp", (double)t } });
                        break;
                    }
                }
            }
        return disks = l.ToArray();
    }

    // -- чужие датчики в общей памяти
    static byte[] Map(string name)
    {
        try
        {
            using (
                var m = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(
                    name,
                    System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read
                )
            )
            using (var s = m.CreateViewStream(0, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read))
            {
                var o = new MemoryStream();
                s.CopyTo(o);
                return o.ToArray();
            }
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    static readonly Encoding ansi = Encoding.GetEncoding(1252);

    static string Str(byte[] b, int at, int n)
    {
        int e = at;
        while (e < at + n && b[e] != 0)
            e++;
        return ansi.GetString(b, at, e - at).Trim();
    }

    public static List<Row> HwInfo(byte[] b)
    {
        var l = new List<Row>();
        if (b == null || b.Length < 44 || BitConverter.ToUInt32(b, 0) != 0x53695748)
            return l;
        int so = BitConverter.ToInt32(b, 20),
            ss = BitConverter.ToInt32(b, 24),
            sn = BitConverter.ToInt32(b, 28),
            ro = BitConverter.ToInt32(b, 32),
            rs = BitConverter.ToInt32(b, 36),
            rn = BitConverter.ToInt32(b, 40);
        if (
            Math.Abs(
                DateTimeOffset.UtcNow.Subtract(new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalSeconds
                    - BitConverter.ToInt64(b, 12)
            ) > 60
        )
            return l; // программа закрыта или датчики стоят
        for (int i = 0; i < rn && ro + (i + 1) * rs <= b.Length; i++)
        {
            int p = ro + i * rs,
                t = BitConverter.ToInt32(b, p),
                s = BitConverter.ToInt32(b, p + 4);
            if (t != 1 && t != 3 && t != 5)
                continue;
            l.Add(
                new Row
                {
                    Group = s >= 0 && s < sn ? Str(b, so + s * ss + 136, 128) : "",
                    Label = Str(b, p + 12, 128),
                    Unit =
                        t == 1 ? "°C"
                        : t == 3 ? "RPM"
                        : "W",
                    V = BitConverter.ToDouble(b, p + 284),
                }
            );
        }
        return l;
    }

    public static List<Row> CoreTemp(byte[] b)
    {
        var l = new List<Row>();
        if (b == null || b.Length < 2686)
            return l;
        int n = BitConverter.ToInt32(b, 1536);
        if (n < 1 || n > 128)
            return l;
        string g = Str(b, 2584, 100);
        double top = 0;
        for (int i = 0; i < n; i++)
        {
            double t = BitConverter.ToSingle(b, 1544 + i * 4);
            if (b[2685] != 0)
                t = BitConverter.ToInt32(b, 1024) - t;
            if (b[2684] != 0)
                t = (t - 32) / 1.8;
            top = Math.Max(top, t);
            l.Add(
                new Row
                {
                    Group = g,
                    Label = "Ядро " + (i + 1),
                    Unit = "°C",
                    V = t,
                }
            );
        }
        l.Insert(
            0,
            new Row
            {
                Group = g,
                Label = "CPU Package",
                Unit = "°C",
                V = top,
            }
        );
        return l;
    }

    public static List<Row> Afterburner(byte[] b)
    {
        var l = new List<Row>();
        if (b == null || b.Length < 32 || BitConverter.ToUInt32(b, 0) != 0x4D41484D)
            return l;
        int h = BitConverter.ToInt32(b, 8),
            n = BitConverter.ToInt32(b, 12),
            s = BitConverter.ToInt32(b, 16);
        for (int i = 0; i < n && h + (i + 1) * s <= b.Length; i++)
        {
            int p = h + i * s;
            double v = BitConverter.ToSingle(b, p + 1300);
            string u = Str(b, p + 260, 260).Replace("\u00b0", "°");
            if (v > 1e6)
                continue;
            if (u.EndsWith("C") && u.Length <= 3)
                u = "°C";
            if (u == "°C" || u == "RPM" || u == "W")
                l.Add(
                    new Row
                    {
                        Group = "MSI Afterburner",
                        Label = Str(b, p, 260),
                        Unit = u,
                        V = v,
                    }
                );
        }
        return l;
    }

    static DateTime libreAt;
    static List<Row> libre = new List<Row>();

    static List<Row> Libre()
    {
        if (DateTime.UtcNow - libreAt < TimeSpan.FromSeconds(2))
            return libre;
        libreAt = DateTime.UtcNow;
        libre = new List<Row>();
        if (!new[] { "LibreHardwareMonitor", "OpenHardwareMonitor" }.Any(n => Process.GetProcessesByName(n).Length > 0))
            return libre;
        try
        {
            var q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:8085/data.json");
            q.Timeout = 700;
            q.Proxy = null;
            using (var r = q.GetResponse())
            using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                libre = LibreJson(s.ReadToEnd());
        }
        catch (Exception) { }
        return libre;
    }

    public static List<Row> LibreJson(string js)
    {
        var l = new List<Row>();
        Walk(Study.J.DeserializeObject(js) as Dictionary<string, object>, new List<string>(), l);
        return l;
    }

    static void Walk(Dictionary<string, object> d, List<string> path, List<Row> l)
    {
        if (d == null)
            return;
        object o;
        string t = d.TryGetValue("Text", out o) ? o as string ?? "" : "",
            v = d.TryGetValue("Value", out o) ? o as string ?? "" : "";
        var m = Regex.Match(v, "^(-?[\\d.,]+)\\s*(°C|RPM|W)$");
        if (m.Success)
        {
            double x;
            if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out x))
                l.Add(
                    new Row
                    {
                        Group = path.Count > 1 ? path[path.Count - 2] : "",
                        Label = t,
                        Unit = m.Groups[2].Value,
                        V = x,
                    }
                );
        }
        if (d.TryGetValue("Children", out o) && o is object[])
        {
            path.Add(t);
            foreach (var c in (object[])o)
                Walk(c as Dictionary<string, object>, path, l);
            path.RemoveAt(path.Count - 1);
        }
    }

    static readonly string[] cpuT =
        {
            "Tctl/Tdie",
            "^CPU Package$",
            "^CPU Die",
            "^Core Max$",
            "CCD1.*Tdie",
            "^CPU temperature$",
            "^CPU$",
        },
        cpuP =  { "^CPU Package Power", "^CPU power$", "^Package$" };

    public static Row Best(List<Row> l, string unit, string[] order)
    {
        foreach (var p in order)
        {
            var r = l.FirstOrDefault(x => x.Unit == unit && x.V > 0 && Regex.IsMatch(x.Label, p, RegexOptions.IgnoreCase));
            if (r != null)
                return r;
        }
        return null;
    }

    static string cpuName;
    static double lastLoad;
    static readonly Stopwatch clock = Stopwatch.StartNew();

    static Dictionary<string, object> Read()
    {
        if (qry == IntPtr.Zero)
            try
            {
                pdh = PdhOpenQuery(null, IntPtr.Zero, out qry) == 0;
                cLoad = Add("\\Processor Information(*)\\% Processor Utility");
                if (cLoad == IntPtr.Zero)
                    cLoad = Add("\\Processor Information(*)\\% Processor Time");
                cFreq = Add("\\Processor Information(_Total)\\Processor Frequency");
                cPerf = Add("\\Processor Information(_Total)\\% Processor Performance");
                PdhCollectQueryData(qry);
                Thread.Sleep(250);
            }
            catch (DllNotFoundException)
            {
                qry = (IntPtr)1;
            }
        if (cpuName == null)
            cpuName = Regex.Replace(
                (
                    Registry.GetValue(
                        @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                        "ProcessorNameString",
                        ""
                    ) as string
                    ?? ""
                ).Trim(),
                "\\s*(\\d+-Core )?Processor$|\\((R|TM)\\)",
                ""
            );
        if (pdh)
            PdhCollectQueryData(qry);
        var c = new Dictionary<string, object> { { "name", cpuName } };
        var g = new Dictionary<string, object>();
        var a = Arr(cLoad);
        if (a.Any(x => x.Key == "_Total"))
            lastLoad = Math.Min(100, a.First(x => x.Key == "_Total").Value);
        c["load"] = lastLoad;
        c["cores"] = a.Where(x => !x.Key.Contains("_Total"))
            .OrderBy(x =>
            {
                var p = x.Key.Split(',');
                return int.Parse(p[0]) * 1000 + int.Parse(p[p.Length - 1]);
            })
            .Select(x => (object)Math.Round(Math.Min(100, x.Value)))
            .ToArray();
        var f = Arr(cFreq);
        var pf = Arr(cPerf);
        if (f.Count > 0 && pf.Count > 0)
            c["clock"] = f[0].Value * pf[0].Value / 100000;
        if (!Nvidia(g))
            AnyGpu(g);
        string src = "";
        List<Row> rows = HwInfo(Map("Global\\HWiNFO_SENS_SM2"));
        if (rows.Count > 0)
            src = "HWiNFO";
        else
        {
            rows = Libre();
            if (rows.Count > 0)
                src = "LibreHardwareMonitor";
        }
        var t = Best(rows, "°C", cpuT);
        if (t == null)
        {
            var ab = Afterburner(Map("MAHMSharedMemory"));
            t = Best(ab, "°C", cpuT);
            if (ab.Count > 0 && (rows.Count == 0 || t != null))
            {
                rows = rows.Concat(ab).ToList();
                src = (src == "" ? "" : src + ", ") + "MSI Afterburner";
            }
        }
        if (t == null)
        {
            var ct = CoreTemp(Map("CoreTempMappingObjectEx") ?? Map("CoreTempMappingObject"));
            t = Best(ct, "°C", cpuT);
            if (t != null)
            {
                rows = rows.Concat(ct).ToList();
                src = (src == "" ? "" : src + ", ") + "Core Temp";
            }
        }
        if (t != null)
            c["temp"] = t.V;
        var w = Best(rows, "W", cpuP);
        if (w != null)
            c["power"] = w.V;
        if (!g.ContainsKey("temp"))
        {
            var gt = Best(rows, "°C", new[] { "^GPU temperature$", "^GPU Core$" });
            if (gt != null)
                g["temp"] = gt.V;
        }
        var hs = Best(rows, "°C", new[] { "Hot ?Spot" });
        if (hs != null)
            g["hot"] = hs.V;
        var ms = new MEM { len = 64 };
        var ram = new Dictionary<string, object>();
        if (GlobalMemoryStatusEx(ref ms))
        {
            ram["total"] = ms.total / 1073741824.0;
            ram["used"] = (ms.total - ms.avail) / 1073741824.0;
            ram["load"] = (double)ms.load;
        }
        var d = new Dictionary<string, object>
        {
            { "t", "hw" },
            { "cpu", c },
            { "ram", ram },
            { "src", src },
            { "disks", Disks() },
            {
                "more",
                rows.Where(x => x.V > 0 && x != t)
                    .GroupBy(x => x.Group)
                    .Select(x =>
                        (object)
                            new Dictionary<string, object>
                            {
                                { "g", x.Key },
                                { "rows", x.Take(40).Select(q => (object)new object[] { q.Label, Show(q.V, q.Unit) }).ToArray() },
                            }
                    )
                    .Take(14)
                    .ToArray()
            },
        };
        if (g.ContainsKey("temp") || g.ContainsKey("memTotal"))
            d["gpu"] = g;
        foreach (var k in new[] { "cpu", "gpu", "ram" })
        {
            object o;
            if (!d.TryGetValue(k, out o))
                continue;
            Remember(k, (Dictionary<string, object>)o);
        }
        return d;
    }

    public static string Show(double v, string u)
    {
        return (
            u == "°C" ? Math.Round(v) + "°"
            : u == "RPM" ? Math.Round(v) + " об/мин"
            : Math.Round(v, v < 10 ? 1 : 0).ToString(CultureInfo.GetCultureInfo("ru")) + " Вт"
        );
    }

    // Последние две минуты для графика и самая высокая температура с запуска
    static void Remember(string k, Dictionary<string, object> o)
    {
        object l,
            t;
        double load = o.TryGetValue("load", out l) ? (double)l : 0,
            temp = o.TryGetValue("temp", out t) ? (double)t : 0;
        List<double[]> h;
        if (!hist.TryGetValue(k, out h))
            hist[k] = h = new List<double[]>();
        double now = clock.Elapsed.TotalSeconds;
        h.Add(new[] { now, Math.Round(load, 1), Math.Round(temp, 1) });
        h.RemoveAll(x => now - x[0] > 122);
        o["hist"] = h.Select(x => (object)new object[] { Math.Round(now - x[0], 1), x[1], x[2] }).ToArray();
        if (temp > 0)
        {
            double m;
            max.TryGetValue(k, out m);
            max[k] = m = Math.Max(m, temp);
            o["max"] = m;
        }
    }
}
