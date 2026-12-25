using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

[assembly: AssemblyTitle("Слова на панели задач")]
[assembly: AssemblyVersion("1.9.2.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public Rectangle ToRect() { return Rectangle.FromLTRB(L, T, R, B); } }
    [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; public PT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX { public int cb; public RECT mon, work; public int flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dev; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string desc;
        public int state;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string key;
    }
    public delegate bool MonProc(IntPtr mon, IntPtr dc, IntPtr rc, IntPtr data);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX mi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevices(string dev, int i, ref DISPLAY_DEVICE dd, int flags);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int type, out int x, out int y);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetSystemMetricsForDpi(int i, uint dpi);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [StructLayout(LayoutKind.Sequential)] public struct BLUR { public int flags, on; public IntPtr rgn; public int trans; }
    [DllImport("dwmapi.dll")] public static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out PT p);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int size);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref PT size, IntPtr src, ref PT srcPos, int key, ref BLEND b, int flags);

    public static string ClassOf(IntPtr h) { var sb = new StringBuilder(128); GetClassName(h, sb, 128); return sb.ToString(); }
    public static bool Cloaked(IntPtr h) { try { int v; return DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0; } catch { return false; } }
}

class Card
{
    public string De = "", En = "", Ru = "", ExDe = "", ExEn = "", Level = "", Kind = "", Family = "", Note = "", LevelEn = "";
    public bool Own, Known, Active;
    public int Shows;
    public string Key { get { return (De + "|" + En + "|" + (De == "" && En == "" ? Ru : "")).ToLowerInvariant(); } }
    static string C(string s) { return (s ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim(); }
    public string ToLine() { var a = string.Join(" | ", C(De), C(En), C(Ru), C(ExDe), C(ExEn)); return Level == "" ? a : string.Join(" | ", a, C(Level), C(Kind), C(Family), C(Note), C(LevelEn)); }
    public void Tags(Card c) { Level = c.Level; Kind = c.Kind; Family = c.Family; Note = c.Note; LevelEn = c.LevelEn; }
    public static Card Parse(string line)
    {
        line = line.Trim().TrimStart('\uFEFF');
        if (line == "" || line[0] == '#') return null;
        var p = line.Split('|').Select(x => x.Trim()).ToArray();
        Func<int, string> g = i => i < p.Length ? p[i] : "";
        var c = new Card { De = g(0), En = g(1), Ru = g(2), ExDe = g(3), ExEn = g(4), Level = g(5), Kind = g(6), Family = g(7), Note = g(8), LevelEn = g(9) };
        return c.De == "" && c.En == "" ? null : c;
    }
}

static class Store
{
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlovaWidget");
    public static string BaseFile { get { return Path.Combine(Dir, "words.txt"); } }
    public static string OwnFile { get { return Path.Combine(Dir, "my-words.txt"); } }
    static string ProgFile { get { return Path.Combine(Dir, "progress.txt"); } }
    static string SetFile { get { return Path.Combine(Dir, "settings.txt"); } }
    public static string StudyFile { get { return Path.Combine(Dir, "study.json"); } }
    static readonly UTF8Encoding Utf = new UTF8Encoding(true);

    public static List<Card> Cards = new List<Card>();
    static DateTime stampA, stampB;
    static Dictionary<string, string> set = new Dictionary<string, string>();
    static readonly Random rnd = new Random();
    static readonly List<Card> hist = new List<Card>();
    static int hi = -1;
    static bool takeOwn = true;

    public static string Get(string k, string d) { string v; return set.TryGetValue(k, out v) ? v : d; }
    public static bool On(string k, bool d) { return Get(k, d ? "1" : "0") == "1"; }
    public static void Set(string k, string v)
    {
        set[k] = v;
        Safe(() => File.WriteAllLines(SetFile, set.Select(x => x.Key + "=" + x.Value).ToArray(), Utf));
    }
    static void Safe(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    public static bool Fresh;
    public static void Init()
    {
        Fresh = !File.Exists(SetFile) && !File.Exists(StudyFile); Directory.CreateDirectory(Dir);
        if (!File.Exists(OwnFile))
            File.WriteAllText(OwnFile, "# Мои слова. Формат:  немецкий | английский | русский | пример на немецком | пример на английском\r\n# Лишнее можно не писать, например:  der Apfel | apple | яблоко\r\n", Utf);
        Safe(() =>
        {
            if (File.Exists(SetFile))
                foreach (var l in File.ReadAllLines(SetFile)) { int i = l.IndexOf('='); if (i > 0) set[l.Substring(0, i).TrimStart('\uFEFF')] = l.Substring(i + 1); }
        });
        SyncBase();
        Reload();
    }

    // Готовый список приходит вместе с программой. Если его правили руками, при обновлении он остаётся как есть.
    static readonly Dictionary<string, Card> shipped = new Dictionary<string, Card>();
    static void SyncBase()
    {
        var fresh = Web.Text("words.txt").Replace("\r", "").Replace("\n", "\r\n"); var keysFile = Path.Combine(Dir, "base-keys.txt");
        foreach (var l in fresh.Split('\n')) { var c = Card.Parse(l); if (c != null) shipped[c.Key] = c; }
        Safe(() =>
        {
            var cur = File.Exists(BaseFile) ? File.ReadAllText(BaseFile) : null; var h = Updater.Sha(Utf.GetBytes(fresh));
            if (cur == null || (cur != fresh && Updater.Sha(Utf.GetBytes(cur)) == Get("baseHash", ""))) { File.WriteAllText(BaseFile, fresh, Utf); cur = fresh; }
            else if (cur != fresh)
            {   // список правили: дописываем только новое, удалённое не возвращаем
                var have = new HashSet<string>(cur.Split('\n').Select(Card.Parse).Where(c => c != null).Select(c => c.Key));
                var old = new HashSet<string>(File.Exists(keysFile) ? File.ReadAllLines(keysFile) : new string[0]); var first = new HashSet<string>(Web.Text("info.txt").Split('\n').Select(l => l.Split('|')[0]));
                var add = shipped.Values.Where(c => !have.Contains(c.Key) && !old.Contains(c.Key) && (old.Count > 0 || !first.Contains(c.De))).Select(c => c.ToLine()).ToArray();
                if (add.Length > 0) File.WriteAllText(BaseFile, cur.TrimEnd() + "\r\n" + string.Join("\r\n", add) + "\r\n", Utf);
            }
            if (cur == fresh && Get("baseHash", "") != h) Set("baseHash", h);
            File.WriteAllLines(keysFile, shipped.Keys.ToArray(), Utf);
        });
    }

    static DateTime Stamp(string f) { return File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; }
    public static void ReloadIfChanged() { if (Stamp(BaseFile) != stampA || Stamp(OwnFile) != stampB) Reload(); }

    static void Reload()
    {
        Safe(() =>
        {
            var a = Stamp(BaseFile); var b = Stamp(OwnFile);
            var map = new Dictionary<string, Card>(); var list = new List<Card>();
            foreach (var own in new[] { true, false })
            {
                var f = own ? OwnFile : BaseFile;
                if (!File.Exists(f)) continue;
                foreach (var l in File.ReadAllLines(f))
                {
                    var c = Card.Parse(l);
                    if (c == null || map.ContainsKey(c.Key)) continue;
                    c.Own = own; Card sh; if (!own && c.Level == "" && shipped.TryGetValue(c.Key, out sh)) c.Tags(sh); map[c.Key] = c; list.Add(c);
                }
            }
            if (Cards.Count > 0) SaveProgress();
            if (File.Exists(ProgFile))
                foreach (var l in File.ReadAllLines(ProgFile))
                {
                    var p = l.TrimStart('\uFEFF').Split('\t'); Card c; int n;
                    if (p.Length == 4 && map.TryGetValue(p[0], out c) && int.TryParse(p[1], out n)) { c.Shows = n; c.Known = p[2] == "1"; c.Active = p[3] == "1"; }
                }
            Cards = list; stampA = a; stampB = b; hist.Clear(); hi = -1;
        });
    }

    public static void SaveProgress()
    {
        Safe(() => File.WriteAllLines(ProgFile, Cards.Where(c => c.Shows > 0 || c.Known || c.Active)
            .Select(c => c.Key + "\t" + c.Shows + "\t" + (c.Known ? 1 : 0) + "\t" + (c.Active ? 1 : 0)).ToArray(), Utf));
    }

    // У немецкого и английского свои уровни
    static bool Fits(Card c, bool en) { return c.Level == "" || (("," + (en ? Get("levelsEn", "A2,B1") : Get("levels", "B2,C1,C2")) + ",").Contains("," + (en && c.LevelEn != "" ? c.LevelEn : c.Level) + ",") && ("," + Get("kinds", "w,e,f") + ",").Contains("," + (c.Kind == "" ? "w" : c.Kind) + ",")); }
    static bool Usable(Card c) { var l = Get("lang", "both"); return l != "en" && c.De != "" && Fits(c, false) || l != "de" && c.En != "" && Fits(c, true) || c.Level == "" && l == "both"; }

    // В работе держим 20 слов: так они успевают повториться. Знакомые уходят, на их место приходят новые.
    public static Card Next()
    {
        ReloadIfChanged();
        if (hi >= 0 && hi < hist.Count - 1) return hist[++hi];
        var all = Cards.Where(Usable).ToList();
        if (all.Count == 0) return new Card { De = "Слов нет", Ru = "выбери уровень в настройках" };
        foreach (var c in all) if (c.Active && c.Shows >= 40) { c.Known = true; c.Active = false; }
        while (all.Count(c => c.Active && !c.Known) < 20)
        {
            var fresh = all.Where(c => !c.Active && !c.Known).ToList();
            if (fresh.Count == 0) break;
            var side = fresh.Where(c => c.Own == takeOwn).ToList(); takeOwn = !takeOwn;
            if (side.Count == 0) side = fresh;
            side[rnd.Next(side.Count)].Active = true;
        }
        var known = all.Where(c => c.Known).ToList();
        var pool = all.Where(c => c.Active && !c.Known).ToList();
        if (known.Count > 0 && (pool.Count == 0 || rnd.Next(100) < Math.Min(12, known.Count))) pool = known;
        int skip = Math.Min(8, pool.Count - 1);
        var recent = new HashSet<Card>(hist.Skip(Math.Max(0, hist.Count - skip)));
        var cand = pool.Where(c => !recent.Contains(c)).ToList();
        if (cand.Count == 0) cand = pool;
        double sum = cand.Sum(c => 1.0 / (3 + c.Shows)), x = rnd.NextDouble() * sum;
        var pick = cand[cand.Count - 1];
        foreach (var c in cand) { x -= 1.0 / (3 + c.Shows); if (x <= 0) { pick = c; break; } }
        pick.Shows++;
        hist.Add(pick); if (hist.Count > 100) hist.RemoveAt(0);
        hi = hist.Count - 1;
        SaveProgress();
        return pick;
    }
    public static Card Prev() { if (hi > 0) hi--; return hi >= 0 ? hist[hi] : Next(); }
    public static void ToggleKnown(Card c) { c.Known = !c.Known; c.Active = !c.Known; if (!c.Known) c.Shows = Math.Min(c.Shows, 5); SaveProgress(); }
    public static void ResetKnown() { foreach (var c in Cards) { c.Known = false; c.Active = false; c.Shows = 0; } SaveProgress(); }

    public static string ReadStudy()
    {
        foreach (var f in new[] { StudyFile, StudyFile + ".bak" })
            try { if (File.Exists(f)) { var t = File.ReadAllText(f); if (t.TrimEnd().EndsWith("}")) return t; } } catch (IOException) { }
        return "{}";
    }
    public static void WriteStudy(string json)
    {
        var tmp = StudyFile + ".tmp"; File.WriteAllText(tmp, json, Utf);
        if (File.Exists(StudyFile)) File.Replace(tmp, StudyFile, StudyFile + ".bak"); else File.Move(tmp, StudyFile);
    }
    public static Dictionary<string, string> Options { get { return set.Where(x => !x.Key.StartsWith("mon:") && !x.Key.StartsWith("pos:") && !x.Key.StartsWith("sens:") && x.Key != "baseHash").ToDictionary(x => x.Key, x => x.Value); } }
    // Изменить или удалить (now = null) карточку в том файле, где она лежит
    public static bool Replace(string oldKey, Card now)
    {
        ReloadIfChanged();
        if (now != null) { var o = Cards.FirstOrDefault(c => c.Key == oldKey); if (o != null) now.Tags(o); }
        if (now != null && now.Key != oldKey && Cards.Any(c => c.Key == now.Key)) return false;
        var was = Cards.FirstOrDefault(c => c.Key == oldKey); if (was == null) return false;
        foreach (var f in new[] { OwnFile, BaseFile })
        {
            var a = File.ReadAllLines(f).ToList(); bool hit = false;
            for (int i = a.Count - 1; i >= 0; i--) { var c = Card.Parse(a[i]); if (c == null || c.Key != oldKey) continue; hit = true; if (now == null) a.RemoveAt(i); else a[i] = now.ToLine(); }
            if (hit) File.WriteAllText(f, string.Join("\r\n", a.ToArray()) + "\r\n", Utf);
        }
        int n = was.Shows; bool k = was.Known, ac = was.Active; Reload();
        if (now != null) { var c = Cards.FirstOrDefault(x => x.Key == now.Key); if (c != null) { c.Shows = n; c.Known = k; c.Active = ac; SaveProgress(); } }
        return true;
    }

    public static int AddOwn(IEnumerable<Card> cs)
    {
        ReloadIfChanged();
        var have = new HashSet<string>(Cards.Select(c => c.Key));
        var add = cs.Where(c => (c.De != "" || c.En != "") && have.Add(c.Key)).ToList();
        if (add.Count > 0)
        {
            var old = File.Exists(OwnFile) ? File.ReadAllText(OwnFile) : "";
            File.WriteAllText(OwnFile, old + (old == "" || old.EndsWith("\n") ? "" : "\r\n") + string.Join("\r\n", add.Select(c => c.ToLine()).ToArray()) + "\r\n", Utf);
            Reload();
        }
        return add.Count;
    }
}

// Окно с прозрачностью по пикселям, которое не забирает фокус.
// Такт монитора: кадр анимации на каждое обновление того экрана, где она идёт (таймеры Windows дают не больше 64 в секунду)
class Pulse
{
    [StructLayout(LayoutKind.Sequential)] struct OPEN { public IntPtr dc; public uint adapter, luidLow; public int luidHigh; public uint source; }
    [StructLayout(LayoutKind.Sequential)] struct WAIT { public uint adapter, device, source; }
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string dev, string port, IntPtr mode);
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromHdc(ref OPEN o);
    [DllImport("gdi32.dll")] static extern int D3DKMTWaitForVerticalBlankEvent(ref WAIT w);
    [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint a);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, byte[] dm);
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);
    public static double Fps, Cards; static int running; public static int Running { get { return running; } } public static readonly bool Trace = Environment.GetEnvironmentVariable("SLOVA_FPS") != null;
    public static int Hz(string dev)
    { try { var b = new byte[220]; b[68] = 220; return EnumDisplaySettings(dev, -1, b) ? BitConverter.ToInt32(b, 184) : 0; } catch (Exception) { return 0; } }
    volatile bool live = true; int pending; readonly Control ui; readonly Func<bool> tick; readonly string dev; readonly List<double> gaps = new List<double>(); double work; readonly Stopwatch sw = Stopwatch.StartNew(); double last = -1; string how = "";
    public bool Live { get { return live; } }
    public Pulse(Control c, Rectangle at, Func<bool> f)
    { ui = c; tick = f; System.Threading.Interlocked.Increment(ref running); dev = Screen.FromRectangle(at).DeviceName; var h = c.Handle; new System.Threading.Thread(Loop) { IsBackground = true, Priority = System.Threading.ThreadPriority.AboveNormal }.Start(); }
    public void Stop() { live = false; }
    void Loop()
    {
        var o = new OPEN(); bool open = false; int hz = Hz(dev); if (hz < 30) hz = 60;
        try { timeBeginPeriod(1); } catch (Exception) { }
        try { o.dc = CreateDC(dev, dev, null, IntPtr.Zero); open = o.dc != IntPtr.Zero && D3DKMTOpenAdapterFromHdc(ref o) == 0; } catch (Exception) { }
        how = open ? "vblank" : "sleep"; var t = Stopwatch.StartNew(); double due = 0; int quick = 0;
        while (live)
        {
            double was = t.Elapsed.TotalMilliseconds;
            if (open) { var w = new WAIT { adapter = o.adapter, source = o.source }; if (D3DKMTWaitForVerticalBlankEvent(ref w) != 0) open = false; else { quick = t.Elapsed.TotalMilliseconds - was < 0.3 ? quick + 1 : 0; if (quick > 4) open = false; } if (!open) how = "sleep"; }
            if (!open) { due = Math.Max(due + 1000.0 / hz, was); while (live && t.Elapsed.TotalMilliseconds < due) System.Threading.Thread.Sleep(1); }
            // Не успели нарисовать прошлый кадр: этот пропускаем, очередь не копим
            if (!live || System.Threading.Interlocked.Exchange(ref pending, 1) == 1) continue;
            try { ui.BeginInvoke((Action)Beat); } catch (InvalidOperationException) { live = false; }
        }
        try { if (o.adapter != 0) D3DKMTCloseAdapter(ref o.adapter); if (o.dc != IntPtr.Zero) Native.DeleteDC(o.dc); } catch (Exception) { }
        try { timeEndPeriod(1); } catch (Exception) { }
        System.Threading.Interlocked.Decrement(ref running);
    }
    void Beat()
    {
        System.Threading.Interlocked.Exchange(ref pending, 0); if (!live) return;
        double n = sw.Elapsed.TotalMilliseconds; if (last >= 0) gaps.Add(n - last); last = n; bool more;
        try { more = tick(); } catch { live = false; throw; }
        work += sw.Elapsed.TotalMilliseconds - n; if (more) return; live = false; if (gaps.Count < 5) return;
        double sum = gaps.Sum(); Fps = gaps.Count * 1000 / sum;
        if (Trace) try { File.AppendAllText(Path.Combine(Store.Dir, "fps.log"), string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1} Hz: {2:0} fps, longest {3:0.0} ms, drawing {4:0.00} ms\r\n", how, Hz(dev), Fps, gaps.Max(), work / (gaps.Count + 1))); } catch (IOException) { }
    }
}

class Layered : Form
{
    public Action<MouseEventArgs> Clicked; public Action<int> Wheel; public Action<int, bool> Dragged; int downX = int.MinValue; bool moved;
    Bitmap bmp; public Rectangle Box; public bool Shown_;
    public Layered() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = "SlovaWidget"; }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    { get { var p = base.CreateParams; p.Style = unchecked((int)0x80000000); p.ExStyle = 0x80000 | 0x80 | 0x08000000 | 0x8; return p; } }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }
        if (m.Msg == 0x20A) { if (Wheel != null) Wheel((short)((long)m.WParam >> 16)); return; }
        base.WndProc(ref m);
    }
    static int CurX() { Native.PT p; Native.GetCursorPos(out p); return p.X; }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { downX = CurX(); moved = false; } }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || downX == int.MinValue || Dragged == null) return; int d = CurX() - downX;
        if (!moved && Math.Abs(d) < 8) return; moved = true; Dragged(d, false);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { bool m = moved; int d = CurX() - downX; downX = int.MinValue; moved = false; if (m) { Dragged(d, true); return; } }
        if (Clicked != null) Clicked(e);
    }
    public void Put(Bitmap b, int x, int y, byte alpha)
    {
        if (bmp != null && bmp != b) bmp.Dispose();
        bmp = b; Box = new Rectangle(x, y, b.Width, b.Height);
#if TEST
        if (Tests.Draw) return;
#endif
        Push(alpha);
        if (!Shown_) { Native.ShowWindow(Handle, 8); Shown_ = true; Raise(); }
    }
    public void Push(byte alpha) { if (bmp != null) PushAt(bmp, Box, alpha); }
    Bitmap fore; Pulse roll; Action rollEnd; void EndRoll() { if (roll == null) return; roll.Stop(); roll = null; rollEnd(); }
    static void Blend(Graphics g, Bitmap b, float x, float y, float a)
    {
        if (a <= 0.01f) return; using (var at = new System.Drawing.Imaging.ImageAttributes())
        { at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Min(1, a) }); g.DrawImage(b, new[] { new PointF(x, y), new PointF(x + b.Width, y), new PointF(x, y + b.Height) }, new RectangleF(0, 0, b.Width, b.Height), GraphicsUnit.Pixel, at); }
    }
    // Кадр прокрутки: старое слово уезжает, новое въезжает, подсветка под ними стоит на месте
    public static Bitmap Frame(Bitmap back, Bitmap was, Bitmap now, int wasX, int nowX, int w, double t, int dir)
    {
        var f = new Bitmap(w, now.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb); int H = now.Height; double e = 1 - Math.Pow(1 - t, 3), inn = e + 0.07 * Math.Sin(Math.PI * t) * t;
        using (var g = Graphics.FromImage(f))
        {
            g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.Clear(Color.FromArgb(1, 0, 0, 0)); if (back != null) g.DrawImageUnscaled(back, nowX, 0);
            Blend(g, was, wasX, (float)(-dir * e * H * 0.8), (float)(1 - 1.7 * t)); Blend(g, now, nowX, (float)(dir * (1 - inn) * H * 0.8), (float)((t - 0.12) * 1.7));
        }
        return f;
    }
    public void Roll(Bitmap back, Bitmap text, int x, int y, byte alpha, int dir)
    {
        EndRoll();
        var all = new Bitmap(text.Width, text.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(all)) { g.DrawImageUnscaled(back, 0, 0); g.DrawImageUnscaled(text, 0, 0); }
        var was = fore; var from = Box; fore = text;
        if (!Shown_ || dir == 0 || was == null || was.Height != text.Height) { if (was != null) was.Dispose(); back.Dispose(); Put(all, x, y, alpha); return; }
        if (bmp != null) bmp.Dispose(); bmp = all; Box = new Rectangle(x, y, all.Width, all.Height); var area = Rectangle.Union(from, Box); var to = Box; var sw = Stopwatch.StartNew();
        Action<double> step = t => { using (var f = Frame(back, was, text, from.X - area.X, to.X - area.X, area.Width, t, dir)) PushAt(f, new Rectangle(area.X, y, area.Width, to.Height), 255); };
        step(0); rollEnd = () => { was.Dispose(); back.Dispose(); };
        sw.Restart(); roll = new Pulse(this, area, () => { double t = sw.Elapsed.TotalMilliseconds / 380; if (t < 1 && Shown_) { step(t); return true; } EndRoll(); if (Shown_) Push(255); return false; });
    }
    void PushAt(Bitmap bmp, Rectangle Box, byte alpha)
    {
        IntPtr sdc = Native.GetDC(IntPtr.Zero), mdc = Native.CreateCompatibleDC(sdc), hb = bmp.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(mdc, hb);
        var pos = new Native.PT(Box.X, Box.Y); var size = new Native.PT(Box.Width, Box.Height); var zero = new Native.PT(0, 0);
        var bl = new Native.BLEND { Alpha = alpha, Format = 1 };
        Native.UpdateLayeredWindow(Handle, sdc, ref pos, ref size, mdc, ref zero, 0, ref bl, 2);
        Native.SelectObject(mdc, old); Native.DeleteObject(hb); Native.DeleteDC(mdc); Native.ReleaseDC(IntPtr.Zero, sdc);
    }
    public void Raise() { Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200); }
    // Сквозь подсказку можно щёлкать: мышь её не замечает
    public void Ghost() { Native.SetWindowLong(Handle, -20, Native.GetWindowLong(Handle, -20) | 0x20); }
    public void Vanish() { EndRoll(); if (Shown_) { Native.ShowWindow(Handle, 0); Shown_ = false; } }
}

// Снимок того, что под подсказкой, и стекло, которое его преломляет. Считается на процессоре: картинка маленькая.
class Backdrop
{
    public readonly Rectangle R; readonly int[] px; readonly int w, h, bw, bh; readonly float[] bl; const int K = 6;
    public Backdrop(Rectangle r) : this(r, Shot(r)) { }
    static Bitmap Shot(Rectangle r)
    {
        var b = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        try { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); } catch (Exception) { }
        return b;
    }
    public Backdrop(Rectangle r, Bitmap src)
    {
        R = r; w = r.Width; h = r.Height; px = new int[w * h];
        var d = src.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, px, 0, px.Length); src.UnlockBits(d); src.Dispose();
        bw = w / K + 1; bh = h / K + 1; bl = new float[bw * bh * 3]; var n = new int[bw * bh];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y / K * bw + x / K, c = px[y * w + x]; bl[i * 3] += c >> 16 & 255; bl[i * 3 + 1] += c >> 8 & 255; bl[i * 3 + 2] += c & 255; n[i]++; }
        for (int i = 0; i < n.Length; i++) if (n[i] > 0) for (int c = 0; c < 3; c++) bl[i * 3 + c] /= n[i];
        for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) if (n[y * bw + x] == 0) for (int c = 0; c < 3; c++) bl[(y * bw + x) * 3 + c] = bl[(Math.Min(y, bh - 2) * bw + Math.Min(x, bw - 2)) * 3 + c];
        for (int p = 0; p < 3; p++) { Box(true); Box(false); }
    }
    void Box(bool hor)
    {
        var o = new float[bl.Length]; const int q = 2;
        for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) for (int c = 0; c < 3; c++)
        { float s = 0; for (int k = -q; k <= q; k++) { int xx = hor ? Math.Max(0, Math.Min(bw - 1, x + k)) : x, yy = hor ? y : Math.Max(0, Math.Min(bh - 1, y + k)); s += bl[(yy * bw + xx) * 3 + c]; } o[(y * bw + x) * 3 + c] = s / (2 * q + 1); }
        Array.Copy(o, bl, o.Length);
    }
    float Soft(float x, float y, int c)
    {
        x = Math.Max(0, Math.Min(bw - 1.001f, x / K - 0.5f)); y = Math.Max(0, Math.Min(bh - 1.001f, y / K - 0.5f)); int a = (int)x, b = (int)y; x -= a; y -= b; int i = (b * bw + a) * 3 + c, j = Math.Min(b + 1, bh - 1) * bw * 3 + a * 3 + c, e = a + 1 < bw ? 3 : 0;
        return (bl[i] * (1 - x) + bl[i + e] * x) * (1 - y) + (bl[j] * (1 - x) + bl[j + e] * x) * y;
    }
    float Hard(float x, float y, int c)
    {
        x = Math.Max(0, Math.Min(w - 1.001f, x)); y = Math.Max(0, Math.Min(h - 1.001f, y)); int a = (int)x, b = (int)y, s = 16 - 8 * c; x -= a; y -= b; int i = b * w + a, e = a + 1 < w ? 1 : 0, f = b + 1 < h ? w : 0;
        return ((px[i] >> s & 255) * (1 - x) + (px[i + e] >> s & 255) * x) * (1 - y) + ((px[i + f] >> s & 255) * (1 - x) + (px[i + f + e] >> s & 255) * x) * y;
    }
    static float Sd(float x, float y, float hw, float hh, float r)
    {
        float dx = Math.Abs(x) - hw + r, dy = Math.Abs(y) - hh + r, mx = Math.Max(dx, 0), my = Math.Max(dy, 0);
        return Math.Min(Math.Max(dx, dy), 0) + (mx > 0 && my > 0 ? (float)Math.Pow(Math.Pow(mx, 2.4) + Math.Pow(my, 2.4), 1 / 2.4) : mx + my) - r;
    }
    static float Sm(float a, float b, float x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
    // Степени и экспонента заранее в таблицах: на экране 240 Гц на весь кадр есть 4 мс
    const int LT = 1024; static readonly float[] Len = Tab(r => Math.Pow(1 + Math.Pow(r, 2.4), 1 / 2.4)), Dir = Tab(r => Math.Pow(r, 1.4)), Rim = Tab(r => Math.Pow(r, 2.4)), Fade = Tab(r => Math.Exp(-r * 8)), Lens = Tab(r => 1 - Math.Sqrt(Math.Max(0, 1 - r * r)));
    static float[] Tab(Func<double, double> f) { var t = new float[LT + 2]; for (int i = 0; i < t.Length; i++) t[i] = (float)f(Math.Min(1, i / (double)LT)); return t; }
    static float At(float[] t, float r) { r *= LT; if (r >= LT) return t[LT]; int i = (int)r; return t[i] + (t[i + 1] - t[i]) * (r - i); }
    static float Dist(float dx, float dy, float r)
    { if (dx > 0 && dy > 0) return (dx > dy ? dx * At(Len, dy / dx) : dy * At(Len, dx / dy)) - r; return (dx > dy ? dx : dy) - r; }
    void Soft3(float x, float y, float[] o)
    {
        x = Math.Max(0, Math.Min(bw - 1.001f, x / K - 0.5f)); y = Math.Max(0, Math.Min(bh - 1.001f, y / K - 0.5f)); int a = (int)x, b = (int)y; x -= a; y -= b; int i = (b * bw + a) * 3, j = Math.Min(b + 1, bh - 1) * bw * 3 + a * 3, e = a + 1 < bw ? 3 : 0;
        float p = (1 - x) * (1 - y), q = x * (1 - y), r = (1 - x) * y, s = x * y; var l = bl;
        o[0] = l[i] * p + l[i + e] * q + l[j] * r + l[j + e] * s; o[1] = l[i + 1] * p + l[i + e + 1] * q + l[j + 1] * r + l[j + e + 1] * s; o[2] = l[i + 2] * p + l[i + e + 2] * q + l[j + 2] * r + l[j + e + 2] * s;
    }
    // Оттенок стекла, те же числа, что в index.html
    static float TR, TG, TB, TA;
    public static void Tone(string k)
    {
        float[] t = k == "sky" ? new[] { .25f, .62f, 1, .5f } : k == "violet" ? new[] { .56f, .40f, 1, .5f } : k == "rose" ? new[] { 1, .40f, .62f, .46f } : k == "amber" ? new[] { 1, .66f, .24f, .46f } : k == "mint" ? new[] { .20f, .84f, .62f, .46f } : k == "graphite" ? new[] { .62f, .65f, .70f, .8f } : new float[4];
        TR = t[0]; TG = t[1]; TB = t[2]; TA = t[3];
    }
    static float Toned(float q, float g, int c, bool light)
    { float t = c == 0 ? TR : c == 1 ? TG : TB, k = Math.Max(TR * .3f + TG * .59f + TB * .11f, .05f), r = light ? (1 + (t - 1) * .42f) * (g * .9f + .12f) : t / k * g * .9f + t * .045f; return q + (Math.Min(1, r) - q) * TA; }
    public Bitmap Glass(Rectangle at, RectangleF box, float rad, bool light, float S)
    {
        int W = at.Width, H = at.Height, ox = at.X - R.X, oy = at.Y - R.Y; var o = new int[W * H]; float hw = box.Width / 2, hh = box.Height / 2, cx = box.X + hw, cy = box.Y + hh, lw = 26 * S, cut = 26 * S, shK = 1 / (7 * S * 8), shA = light ? 0.16f : 0.34f;
        System.Threading.Tasks.Parallel.For(0, H, () => new float[3], (y, loop, col) =>
        {
            float py = y + 0.5f - cy, dy = Math.Abs(py) - hh + rad, dys = Math.Abs(py - 6 * S) - hh + rad, top = 0.045f * Sm(0.2f, -0.9f, py / hh); int edgeY = Math.Min(y, H - y), row = y * W;
            for (int x = 0; x < W; x++)
            {
                float px_ = x + 0.5f - cx, dx = Math.Abs(px_) - hw + rad, d = Dist(dx, dy, rad), g, q;
                if (d < -lw)
                {
                    Soft3(x + ox, y + oy, col); float r0 = col[0] / 255, g0 = col[1] / 255, b0 = col[2] / 255; g = r0 * 0.3f + g0 * 0.59f + b0 * 0.11f; float lim0 = light || g <= 0.3f ? 1 : 0.3f / g; int v = 255 << 24;
                    for (int c = 0; c < 3; c++)
                    { q = (g + ((c == 0 ? r0 : c == 1 ? g0 : b0) - g) * 1.35f) * lim0; q = light ? q + (0.985f - q) * 0.72f : q * 0.513f + (c == 0 ? 0.0368f : c == 1 ? 0.0414f : 0.0529f) + 0.03f; if (TA > 0) q = Toned(q, light ? g * lim0 * 0.28f + 0.709f : g * lim0 * 0.513f + 0.071f, c, light); q += top; v |= (int)((q < 0 ? 0 : q > 1 ? 1 : q) * 255 + 0.5f) << (16 - 8 * c); }
                    o[row + x] = v; continue;
                }
                float sh = 0, a = d >= 0.7f ? 0 : d <= -0.7f ? 1 : Sm(0.7f, -0.7f, d);
                if (a < 1 && d <= cut) { int m = Math.Min(Math.Min(x, W - x), edgeY); float ds = Dist(dx, dys, rad); sh = shA * (ds <= 0 ? 1 : At(Fade, ds * shK)) * (m >= 9 * S ? 1 : Sm(0, 9 * S, m)); }
                if (a <= 0) { o[row + x] = (int)(sh * 255) << 24; continue; }
                float nx, ny; if (dx > 0 && dy > 0) { if (dx > dy) { nx = 1; ny = At(Dir, dy / dx); } else { ny = 1; nx = At(Dir, dx / dy); } float nl = 1 / (float)Math.Sqrt(nx * nx + ny * ny); nx *= nl; ny *= nl; } else if (dx > dy) { nx = 1; ny = 0; } else { nx = 0; ny = 1; }
                if (px_ < 0) nx = -nx; if (py < 0) ny = -ny;
                float t = Math.Max(0, Math.Min(1, 1 + d / lw)), lens = At(Lens, t) * lw * 2.2f, ca = t * t * 4 * S, mixS = t <= 0.1f ? 0 : Sm(0.1f, 0.75f, t) * 0.88f, bx = x + ox, by = y + oy;
                if (ca < 0.35f) { Soft3(bx - nx * lens, by - ny * lens, col); for (int c = 0; c < 3; c++) { if (mixS > 0) col[c] = col[c] * (1 - mixS) + Hard(bx - nx * lens, by - ny * lens, c) * mixS; col[c] /= 255; } }
                else for (int c = 0; c < 3; c++) { float k = lens + (1 - c) * ca, qx = bx - nx * k, qy = by - ny * k; col[c] = (Soft(qx, qy, c) * (1 - mixS) + Hard(qx, qy, c) * mixS) / 255; }
                g = col[0] * 0.3f + col[1] * 0.59f + col[2] * 0.11f; float lim = light ? 1 : Math.Min(1, (0.30f + 0.32f * t * t) / Math.Max(g, 0.001f)), body = 1 - 0.7f * t * t * (3 - 2 * t);
                float nd = nx * -0.45f + ny * -0.9f, rim = -d > 1.9f * S ? 0 : Sm(1.9f * S, 0.2f * S, -d) * (0.16f + 0.8f * At(Rim, Math.Abs(nd))) * (nd > 0 ? 0.85f : 0.55f), glow = t * t * t * t * t * (0.08f + 0.16f * Math.Max(nd, 0));
                int argb = 0; float A = a + sh * (1 - a), add = rim + glow + top, un = a / A;
                for (int c = 0; c < 3; c++)
                {
                    q = (g + (col[c] - g) * 1.35f) * lim; float tint = c == 0 ? 0.08f : c == 1 ? 0.09f : 0.115f; q = light ? q + (0.985f - q) * (0.42f + 0.3f * body) : q * 0.95f + (tint - q * 0.95f) * 0.46f * body + 0.03f;
                    if (TA > 0) { float kb = light ? 0.42f + 0.3f * body : 0; q = Toned(q, light ? g * lim * (1 - kb) + 0.985f * kb : g * lim * 0.95f * (1 - 0.46f * body) + 0.09f * 0.46f * body + 0.03f, c, light); }
                    q += add; argb |= (int)((q < 0 ? 0 : q > 1 ? 1 : q) * un * 255 + 0.5f) << (16 - 8 * c);
                }
                o[row + x] = (int)(A * 255 + 0.5f) << 24 | argb;
            }
            return col;
        }, col => { });
        var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb); var bd = bmp.LockBits(new Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat); Marshal.Copy(o, 0, bd.Scan0, o.Length); bmp.UnlockBits(bd); return bmp;
    }
}

// Подсказка как капля: вытекает из слова на панели, отрывается и застывает стеклом. Обратно стекает в то же место.
class TipFx
{
    public readonly Layered Win; public Backdrop Back; public bool Closing; public Rectangle Word; float S = 1; bool light;
    readonly double[] x = new double[4], v = new double[4], to = new double[4]; double ta, tv, age; Bitmap text, prev; double mixT = 1; Pulse pulse; readonly Stopwatch sw = new Stopwatch();
    public TipFx(Layered w) { Win = w; }
    // Прогрев при запуске: иначе первая анимация ждёт компиляции
    static TipFx() { System.Threading.ThreadPool.QueueUserWorkItem(o => { try { var r = new Rectangle(0, 0, 240, 120); var b = new Backdrop(r, new Bitmap(240, 120, System.Drawing.Imaging.PixelFormat.Format32bppRgb)); for (int i = 0; i < 6; i++) using (var g = b.Glass(r, new RectangleF(20, 20, 200, 80), 24, i % 2 == 0, 1)) using (var f = Layered.Frame(g, g, g, 0, 0, 240, 0.5, 1)) { } } catch (Exception) { } }); }
    public bool Shown { get { return Win.Shown_; } }
    public void Open(Rectangle card, Bitmap t, Rectangle word, bool lightTheme, float scale)
    {
        light = lightTheme; S = scale; Word = word; Closing = false;
        if (!Win.Shown_) { x[0] = word.Left; x[1] = word.Top; x[2] = word.Right; x[3] = word.Bottom; Array.Clear(v, 0, 4); ta = tv = age = 0; if (text != null) text.Dispose(); text = t; mixT = 1; }
        else { if (prev != null) prev.Dispose(); prev = text; text = t; mixT = 0; }
        to[0] = card.Left; to[1] = card.Top; to[2] = card.Right; to[3] = card.Bottom; Run();
    }
    public void Close() { if (!Win.Shown_ || Closing) return; Closing = true; Win.Tag = null; to[0] = Word.Left; to[1] = Word.Top; to[2] = Word.Right; to[3] = Word.Bottom; Run(); }
    public void Kill() { if (pulse != null) pulse.Stop(); Closing = false; Win.Tag = null; Win.Vanish(); }
    // Новые цифры на той же капле: без повторного появления
    public bool Live(Bitmap t)
    {
        if (!Win.Shown_ || Closing || Math.Abs(to[2] - to[0] - t.Width) > 1 || Math.Abs(to[3] - to[1] - t.Height) > 1) return false;
        if (text != null) text.Dispose(); text = t; if (pulse != null && pulse.Live) return true; Rectangle at; var b = Draw(out at); Win.Put(b, at.X, at.Y, 255); return true;
    }
    void Run() { if (pulse != null && pulse.Live) return; sw.Restart(); if (!Tick()) return; pulse = new Pulse(Win, Word, Tick); }
    bool Tick()
    {
        double dt = Math.Min(0.034, Math.Max(0.0005, sw.Elapsed.TotalSeconds)); sw.Restart(); bool busy = Step(dt);
        if (Closing && !busy) { Kill(); return false; }
        Rectangle at; var b = Draw(out at); byte a = (byte)(255 * Alpha); Win.Put(b, at.X, at.Y, a); return busy;
    }
    double Alpha { get { double far = Math.Max(Math.Abs(x[1] - Word.Top), Math.Abs(x[3] - Word.Bottom)); return Closing ? Math.Max(0, Math.Min(1, (far - 2 * S) / (16 * S))) : Math.Min(1, age / 0.07); } }
    // Верх тянется первым, низ отрывается чуть позже: отсюда ощущение жидкости. Назад всё идёт ровно, без отскока
    public bool Step(double dt)
    {
        age += dt; bool busy = false;
        for (int n = 0; n < 4; n++)
        {
            double h = dt / 4;
            for (int i = 0; i < 4; i++) { double k = Closing ? 430 : i == 1 ? 330 : i == 3 ? 210 : 260, c = Closing ? 41.5 : i == 1 ? 25 : i == 3 ? 23 : 23.5; v[i] += (-k * (x[i] - to[i]) - c * v[i]) * h; x[i] += v[i] * h; }
            double tt = Closing ? 0 : Math.Abs(x[1] - to[1]) < Math.Abs(to[1] - Word.Top) * 0.42 ? 1 : 0; tv += ((Closing ? -1400 : -300) * (ta - tt) - (Closing ? 75 : 34) * tv) * h; ta += tv * h;
        }
        mixT = Math.Min(1, mixT + dt / 0.26);
        for (int i = 0; i < 4; i++) if (Math.Abs(x[i] - to[i]) > 0.35 || Math.Abs(v[i]) > 6) busy = true;
        if (!Closing && ta < 0.995 || mixT < 1) busy = true; if (Closing && Alpha <= 0.01) busy = false; return busy;
    }
    static void Text(Graphics g, Bitmap b, float cx, float top, float k, float a)
    {
        if (a <= 0.01f || b == null) return;
        using (var at = new System.Drawing.Imaging.ImageAttributes()) { at.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Min(1, a) }); float w = b.Width * k, h = b.Height * k; g.DrawImage(b, new[] { new PointF(cx - w / 2, top), new PointF(cx + w / 2, top), new PointF(cx - w / 2, top + h) }, new RectangleF(0, 0, b.Width, b.Height), GraphicsUnit.Pixel, at); }
    }
    public Bitmap Draw(out Rectangle at)
    {
        int m = (int)(22 * S); bool rest = Math.Abs(v[0]) + Math.Abs(v[1]) + Math.Abs(v[2]) + Math.Abs(v[3]) < 24 && Math.Abs(x[1] - to[1]) < 0.5;
        double l = rest ? to[0] : x[0], t = rest ? to[1] : x[1], r = rest ? to[2] : x[2], bt = rest ? to[3] : x[3]; if (bt - t < 8) bt = t + 8; if (r - l < 8) r = l + 8;
        at = Rectangle.FromLTRB((int)Math.Floor(l) - m, (int)Math.Floor(t) - m, (int)Math.Ceiling(r) + m, (int)Math.Ceiling(bt) + m); float h = (float)(bt - t), open = (float)Math.Max(0, Math.Min(1, ta));
        var b = Back.Glass(at, new RectangleF((float)l - at.X, (float)t - at.Y, (float)(r - l), h), Math.Min(24 * S, h / 2), light, S);
        using (var g = Graphics.FromImage(b))
        {
            float cx = (float)((l + r) / 2 - at.X), top = (float)(t - at.Y);
            if (rest && open > 0.99f && mixT >= 1) { if (text != null) g.DrawImageUnscaled(text, (int)Math.Round(cx - text.Width / 2f), (int)Math.Round(top)); }
            else { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.SetClip(new RectangleF((float)l - at.X, top, (float)(r - l), h)); float k = 0.9f + 0.1f * open; if (mixT < 1) Text(g, prev, cx, top - (float)mixT * 10 * S, k, open * (1 - (float)mixT * 2.6f)); float inn = mixT >= 1 ? 1 : Math.Max(0, ((float)mixT - 0.42f) / 0.58f); Text(g, text, cx, top + (1 - inn) * 8 * S, k, open * inn); }
        }
        return b;
    }
}

struct Seg { public string T; public Color C; public bool B; public Seg(string t, Color c, bool b) { T = t; C = c; B = b; } }

static class Paint_
{
    static readonly StringFormat SF = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };
    static readonly Bitmap probe = new Bitmap(1, 1);
    static readonly Graphics PG = Graphics.FromImage(probe);
    static readonly string Reg = Have("Segoe UI Variable Text", "Segoe UI"), Semi = Have("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
    static string Have(string a, string b) { try { using (new FontFamily(a)) return a; } catch (ArgumentException) { return b; } }
    static Font F(float px, bool b) { return new Font(b ? Semi : Reg, px, FontStyle.Regular, GraphicsUnit.Pixel); }
    public static float Width(string s, float px, bool b) { using (var f = F(px, b)) return PG.MeasureString(s, f, 100000, SF).Width; }
    public static float Width(List<Seg> l, float px) { return l.Sum(s => Width(s.T, px, s.B)); }
    public static void Draw(Graphics g, List<Seg> l, float x, float y, float px)
    {
        foreach (var s in l) using (var f = F(px, s.B)) using (var br = new SolidBrush(s.C)) { g.DrawString(s.T, f, br, x, y, SF); x += Width(s.T, px, s.B); }
    }
    public static List<Seg> Fit(List<Seg> l, float px, float max)
    {
        if (Width(l, px) <= max) return l;
        var o = new List<Seg>(); float used = 0;
        foreach (var s in l)
        {
            float w = Width(s.T, px, s.B);
            if (used + w + Width("…", px, s.B) <= max) { o.Add(s); used += w; continue; }
            var t = s.T; while (t.Length > 0 && used + Width(t + "…", px, s.B) > max) t = t.Substring(0, t.Length - 1);
            o.Add(new Seg(t.TrimEnd() + "…", s.C, s.B)); break;
        }
        return o;
    }
    public static List<string> Wrap(string s, float px, bool b, float max)
    {
        var r = new List<string>(); var cur = "";
        foreach (var w in s.Split(' ')) { var t = cur == "" ? w : cur + " " + w; if (cur != "" && Width(t, px, b) > max) { r.Add(cur); cur = w; } else cur = t; }
        if (cur != "") r.Add(cur); return r;
    }
    public static Graphics On(Bitmap b)
    { var g = Graphics.FromImage(b); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; return g; }
    public static GraphicsPath Round(RectangleF r, float d)
    { var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
}

// Карточка с графиками над датчиками: у каждого свой, нагрузка с заливкой, температура второй линией
static class Charts
{
    public static Bitmap Card(Dictionary<string, object> d, string set, float S, bool light)
    {
        var on = set.Split(','); var l = new List<string[]>(); if (on.Contains("ct") || on.Contains("cl")) l.Add(new[] { "cpu", "ЦП" }); if ((on.Contains("gt") || on.Contains("gl") || on.Contains("vr")) && d.ContainsKey("gpu")) l.Add(new[] { "gpu", "ГПУ" }); if (on.Contains("rm")) l.Add(new[] { "ram", "ОЗУ" });
        if (l.Count == 0) return null; Color c1 = light ? Color.FromArgb(235, 0, 0, 0) : Color.FromArgb(245, 255, 255, 255), c2 = light ? Color.FromArgb(165, 0, 0, 0) : Color.FromArgb(185, 255, 255, 255), hot = light ? Color.FromArgb(184, 90, 0) : Color.FromArgb(255, 178, 92);
        float pad = 22 * S, w = (l.Count == 1 ? 260 : 190) * S, gap = 26 * S, ch = 62 * S, head = 28 * S, foot = 26 * S; bool warm = l.Any(q => Hw.Num(d, q[0], "temp") != null);
        var b = new Bitmap((int)(2 * pad + l.Count * w + (l.Count - 1) * gap), (int)(2 * pad * 0.82f + head + ch + foot), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(b))
        {
            float x = pad, y = pad * 0.82f;
            foreach (var q in l)
            {
                var t = Hw.Num(d, q[0], "temp"); var ld = Hw.Num(d, q[0], "load"); Paint_.Draw(g, new List<Seg> { new Seg(q[1], c1, true) }, x, y, 15 * S);
                var v = new List<Seg>(); if (t != null) v.Add(new Seg(Math.Round(t.Value) + "°  ", hot, true)); v.Add(new Seg((ld == null ? "–" : Math.Round(ld.Value).ToString()) + " %", c1, true)); Paint_.Draw(g, v, x + w - Paint_.Width(v, 15 * S), y, 15 * S);
                float y0 = y + head, y1 = y0 + ch; object o; var h = ((Dictionary<string, object>)d[q[0]]).TryGetValue("hist", out o) ? ((object[])o).Select(p => ((object[])p).Select(z => Convert.ToDouble(z)).ToArray()).ToList() : new List<double[]>();
                using (var pen = new Pen(Color.FromArgb(light ? 30 : 44, light ? Color.Black : Color.White), Math.Max(1, S))) { g.DrawLine(pen, x, y1, x + w, y1); g.DrawLine(pen, x, y0 + ch / 2, x + w, y0 + ch / 2); }
                Func<double[], int, PointF> pt = (p, i) => new PointF(x + w * (float)(1 - Math.Min(120, p[0]) / 120), y1 - ch * (float)(Math.Min(100, p[i]) / 100));
                if (h.Count > 1)
                {
                    var a = h.Select(p => pt(p, 1)).ToList(); var area = a.Concat(new[] { new PointF(a.Last().X, y1), new PointF(a[0].X, y1) }).ToArray(); using (var br = new SolidBrush(Color.FromArgb(light ? 28 : 40, light ? Color.Black : Color.White))) g.FillPolygon(br, area);
                    using (var pen = new Pen(c1, 1.6f * S) { LineJoin = LineJoin.Round }) g.DrawLines(pen, a.ToArray()); var m = h.Where(p => p[2] > 0).Select(p => pt(p, 2)).ToArray(); if (m.Length > 1) using (var pen = new Pen(hot, 1.6f * S) { LineJoin = LineJoin.Round }) g.DrawLines(pen, m);
                }
                x += w + gap;
            }
            float fy = y + head + ch + 9 * S; var f = new List<Seg>(); if (warm) { f.Add(new Seg("температура", hot, false)); f.Add(new Seg("  и нагрузка", c2, false)); } else f.Add(new Seg("Нагрузка", c2, false)); f.Add(new Seg(" за 2 минуты", c2, false)); Paint_.Draw(g, f, pad, fy, 12.5f * S);
            var k = new List<Seg> { new Seg("клик: подробнее", c2, false) }; float kw = Paint_.Width(k, 12.5f * S); if (l.Count > 1) Paint_.Draw(g, k, b.Width - pad - kw, fy, 12.5f * S);
        }
        return b;
    }
}

class Mon
{
    public string Id, Dev; public Rectangle R; public bool Primary; public float S;
    public IntPtr Bar; public Rectangle BarR;
    public static List<Mon> All()
    {
        var l = new List<Mon>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (h, dc, rc, d) =>
        {
            var mi = new Native.MONITORINFOEX(); mi.cb = Marshal.SizeOf(mi);
            if (!Native.GetMonitorInfo(h, ref mi)) return true;
            int dx = 96, dy; try { if (Native.GetDpiForMonitor(h, 0, out dx, out dy) != 0) dx = 96; } catch { dx = 96; }
            var dd = new Native.DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(dd);
            string id = Native.EnumDisplayDevices(mi.dev, 0, ref dd, 1) && !string.IsNullOrEmpty(dd.id) ? dd.id : mi.dev;
            l.Add(new Mon { Id = id.Replace("=", ""), Dev = mi.dev, R = mi.mon.ToRect(), Primary = (mi.flags & 1) != 0, S = dx / 96f });
            return true;
        }, IntPtr.Zero);
        foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero)
            {
                Native.RECT r; if (!Native.GetWindowRect(h, out r)) continue;
                var b = r.ToRect(); var mid = new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
                // Спрятанная панель уезжает за край, поэтому ищем монитор по середине и с запасом
                var m = l.FirstOrDefault(q => mid.X >= q.R.X && mid.X < q.R.Right && mid.Y >= q.R.Y - b.Height && mid.Y < q.R.Bottom + b.Height && q.Bar == IntPtr.Zero);
                if (m != null) { m.Bar = h; m.BarR = b; }
            }
        }
        return l;
    }
    // Масштаб экрана, на котором сейчас мышь: у 4K и QHD он обычно разный
    public static float ScaleAtCursor()
    {
        Native.PT p; Native.GetCursorPos(out p); var m = All().FirstOrDefault(q => q.R.Contains(p.X, p.Y)); return m == null ? 1 : m.S;
    }
    // Есть ли над панелью окно на весь экран (игра, видео)
    public bool Covered()
    {
        if (Bar == IntPtr.Zero) { var f = Native.GetForegroundWindow(); return f != IntPtr.Zero && Covers(f); }
        int n = 0;
        for (var h = Native.GetWindow(Bar, 3); h != IntPtr.Zero && n++ < 1000; h = Native.GetWindow(h, 3)) if (Covers(h)) return true;
        return false;
    }
    bool Covers(IntPtr h)
    {
        if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return false;
        Native.RECT r; if (!Native.GetWindowRect(h, out r)) return false;
        if (r.L > R.Left || r.T > R.Top || r.R < R.Right || r.B < R.Bottom) return false;
        if ((Native.GetWindowLong(h, -20) & (0x20 | 0x80 | 0x08000000)) != 0) return false; // оверлеи вроде NVIDIA
        var c = Native.ClassOf(h);
        if (c == "Progman" || c == "WorkerW" || c == "#32769") return false;
        return !Native.Cloaked(h);
    }
}

// Свободное место на панели: самый широкий промежуток правее кнопки «Пуск».
static class Gaps
{
    static readonly Dictionary<IntPtr, Rectangle[]> found = new Dictionary<IntPtr, Rectangle[]>();
    static volatile IntPtr[] want = new IntPtr[0];
    public static void Start()
    {
        var t = new Thread(() => { while (true) { foreach (var h in want) { Rectangle[] r; try { r = Measure(h); } catch (Exception) { r = null; } lock (found) { if (r == null || r[1].IsEmpty) found.Remove(h); else found[h] = r; } } Thread.Sleep(2500); } });
        t.IsBackground = true; t.SetApartmentState(ApartmentState.MTA); t.Start();
    }
    public static void Watch(IntPtr[] hs) { want = hs; }
    static Rectangle[] Measure(IntPtr h)
    {
        Native.RECT nr; if (!Native.GetWindowRect(h, out nr)) return null;
        var bar = nr.ToRect();
        var cr = new CacheRequest(); cr.Add(AutomationElement.BoundingRectangleProperty); cr.Add(AutomationElement.AutomationIdProperty);
        AutomationElementCollection els;
        using (cr.Activate())
            els = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
        var iv = new List<int[]>(); int start = int.MinValue, left = 0;
        foreach (AutomationElement e in els)
        {
            var b = e.Cached.BoundingRectangle;
            if (b.IsEmpty || b.Width < 1 || b.Width > bar.Width / 2 || b.Bottom <= bar.Top || b.Top >= bar.Bottom) continue;
            iv.Add(new[] { (int)b.Left, (int)b.Right });
            if (e.Cached.AutomationId == "StartButton") { start = (int)b.Right; left = (int)b.Left; }
        }
        return new[] { start == int.MinValue ? Rectangle.Empty : PickLeft(bar, iv, left), Pick(bar, iv, start) };
    }
    public static Rectangle Pick(Rectangle bar, List<int[]> iv, int start)
    {
        if (start == int.MinValue || iv.Count < 2) return Rectangle.Empty;
        int cur = start, bl = 0, bw = 0;
        foreach (var i in iv.OrderBy(q => q[0])) { if (i[0] > cur && i[0] - cur > bw) { bl = cur; bw = i[0] - cur; } cur = Math.Max(cur, i[1]); }
        if (bar.Right - cur > bw) { bl = cur; bw = bar.Right - cur; }
        return new Rectangle(bl, bar.Top, bw, bar.Height);
    }
    // То же слева от «Пуска»: между погодой и кнопкой
    public static Rectangle PickLeft(Rectangle bar, List<int[]> iv, int startLeft)
    {
        int cur = bar.X, bl = 0, bw = 0;
        foreach (var i in iv.Where(q => q[1] <= startLeft).Concat(new[] { new[] { startLeft, startLeft } }).OrderBy(q => q[0])) { if (i[0] - cur > bw) { bl = cur; bw = i[0] - cur; } cur = Math.Max(cur, i[1]); }
        return bw == 0 ? Rectangle.Empty : new Rectangle(bl, bar.Top, bw, bar.Height);
    }
    public static Rectangle For(Mon m, bool leftSide)
    {
        Rectangle[] f; lock (found) found.TryGetValue(m.Bar, out f);
        if (f != null) return f[leftSide ? 0 : 1];
        return leftSide ? new Rectangle(m.BarR.X + (int)(190 * m.S), m.BarR.Y, (int)(m.BarR.Width * 0.18), m.BarR.Height) : Guess(m);
    }
    static Rectangle Guess(Mon m)
    {
        // Запасной вариант, если панель не отдала расположение кнопок
        int right = m.BarR.Right - (int)(160 * m.S);
        var tray = Native.FindWindowEx(m.Bar, IntPtr.Zero, "TrayNotifyWnd", null); Native.RECT t;
        if (tray != IntPtr.Zero && Native.GetWindowRect(tray, out t) && t.R > t.L && t.L > m.BarR.X + m.BarR.Width / 2) right = Math.Min(right, t.L);
        int w = (int)Math.Min(560 * m.S, m.BarR.Width * 0.25);
        return new Rectangle(right - w, m.BarR.Y, w, m.BarR.Height);
    }
}

class View
{
    public Mon M; public Layered Bar = new Layered(), Tip = new Layered(), Sen = new Layered(); public string SenSig = ""; public bool SenHover; public int SenW, SenTicks; public double SenOff; public Layered SenTip = new Layered(); public TipFx SenFx; public string MidKey = "";
    public int Dir; public bool Drag; public int DragX; public TipFx Fx; public string Pos = "R"; public string Sig = "", Key = "", GapKey = ""; public int Fade = 255; public double Off = new Random().NextDouble(); public int Dy, Mid;
}

class App : ApplicationContext
{
    readonly Dictionary<string, View> views = new Dictionary<string, View>();
    readonly NotifyIcon tray = new NotifyIcon(); readonly Timer timer = new Timer { Interval = 60 };
    readonly Random rnd = new Random();
    Card card; bool exEn, light; string note = ""; View hover; int tick, hoverTicks;
    DateTime due, nextCheck = DateTime.UtcNow.AddSeconds(20); bool modal, checking, restart; public bool Relaunch;
    volatile int upd; volatile string updErr; bool updLoud; // 1 новая версия на месте, 2 обновлений нет, 3 ошибка

    public App()
    {
        Store.Init(); Gaps.Start(); Backdrop.Tone(Store.Get("tint", "none"));
        if (Store.Fresh) { Store.Set("hello", "0"); Store.Set("levels", "A1,A2"); Store.Set("levelsEn", "A1,A2"); greet = DateTime.UtcNow.AddSeconds(2.5); }
        tray.Icon = MakeIcon(); tray.Text = "Слова на панели задач"; tray.Visible = true;
        tray.ContextMenuStrip = new ContextMenuStrip(); tray.ContextMenuStrip.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenStudy(); };
        BuildMenu(); Updater.Clean();
        if (Autostart) Autostart = true; // путь мог поменяться
        Go(true);
        timer.Tick += (s, e) => Tick(); timer.Start();
if (Store.Get("layout", "") != "2") { Store.Set("layout", "2"); Store.Set("drift", "0"); } // слово теперь стоит посередине
        if (!Store.On("shortcut", false) && Shortcut.Make()) Store.Set("shortcut", "1"); // один раз; удалённый не возвращаем
    }

    Glass glass; DateTime glassUsed; bool GlassOpen { get { return glass != null && (glass.Open || glass.Growing); } }
    void MakeGlass() { if (glass == null || glass.IsDisposed) { glass = new Glass(this); glass.Prepare(); } }
    // Слово можно перетащить мышью вдоль панели; у каждого экрана своё место
    void Dragged(View v, int dx, bool end)
    {
        if (v.M.Bar == IntPtr.Zero) return; var b = v.Bar.Box;
        if (!v.Drag) { v.Drag = true; v.DragX = b.X; v.Fx.Kill(); if (GlassOpen) glass.Shut(); }
        hoverTicks = -30; int x = Math.Max(v.M.BarR.X, Math.Min(v.DragX + dx, v.M.BarR.Right - b.Width)); v.Bar.Box = new Rectangle(x, b.Y, b.Width, b.Height); v.Bar.Push((byte)v.Fade);
        if (!end) return;
        v.Drag = false; int c = x + b.Width / 2; Rectangle L = Gaps.For(v.M, true), R = Gaps.For(v.M, false); float S = v.M.S;
        Func<Rectangle, double> far = g => g.Width < 130 * S ? 1e9 : c < g.X ? g.X - c : c > g.Right ? c - g.Right : 0;
        bool left = far(L) < far(R); var q = left ? L : R; string side = left ? "L" : "R";
        string pos = Math.Abs(c - (q.X + q.Width / 2)) < 30 * S ? side : "F:" + side + ":" + Math.Max(0, Math.Min(1, (c - q.X) / (double)q.Width)).ToString("0.000", CultureInfo.InvariantCulture);
        Store.Set("pos:" + v.M.Id, pos); v.Pos = ""; v.Sig = ""; Layout_(); if (study != null) study.State(null);
    }
    // Один клик: следующее слово, два: стеклянные карточки
    // Левая кнопка: карточка этого слова. Правая и колёсико листают
    void WordClick(View v) { if (GlassOpen) glass.Shut(); else OpenGlass(v); }
    void Leaf(View v, bool fwd) { if (GlassOpen) { glass.Shut(); return; } note = ""; bool tip = v.Tip.Shown_; Go(fwd); if (!tip) hoverTicks = 0; if (coach == 2) Lead(3); }
    // ---- первые шаги: подсказки над словом ждут, пока действие сделают ----
    DateTime greet = DateTime.MaxValue, coachTill; int coach; View coachAt;
    public bool Coach { get { return coach == 1; } }
    void Lead(int n) { if (coach == 0 && n != 1) return; coach = n; coachTill = DateTime.UtcNow.AddSeconds(n == 4 ? 9 : 120); CoachOff(); }
    void CoachOff() { if (coachAt != null) { coachAt.Fx.Close(); coachAt = null; } }
    public void Tour() { coach = 1; Lead(1); if (study != null) study.Close(); }
    void CoachTick()
    {
        if (coach == 0) return; if (DateTime.UtcNow > coachTill) { coach = 0; CoachOff(); return; }
        if (GlassOpen || study != null || modal) { if (coachAt != null) { coachAt.Fx.Kill(); coachAt = null; } return; }
        var v = coachAt != null && coachAt.Bar.Shown_ ? coachAt : hover ?? views.Values.FirstOrDefault(q => q.Bar.Shown_ && q.M.Primary) ?? views.Values.FirstOrDefault(q => q.Bar.Shown_); if (v == null || v.Drag || v.Fx.Closing) return; coachAt = v;
        bool bar = light; light = Light;
        try
        {
            if (coach == 1) Tip_(v, "Нажми на слово", "Откроется его карточка. Потяни её вправо, если знаешь, и влево, если нет.", "1 из 3");
            else if (coach == 2) Tip_(v, "Теперь нажми правой кнопкой", "Придёт следующее слово. Листать можно и колёсиком, вперёд и назад.", "2 из 3");
            else if (coach == 3) Tip_(v, "Нажми на слово колёсиком", "Откроется большое окно: упражнения, список слов и настройки.", "3 из 3");
            else Tip_(v, "Вот и всё", "Меню программы в значке у часов. Удачи!", "");
        }
        finally { light = bar; }
    }
    async void OpenGlass(View v)
    {
        if (GlassOpen) { glass.Shut(); return; }
        v.Fx.Kill(); hoverTicks = -30; due = DateTime.UtcNow.AddSeconds(Interval); glassUsed = DateTime.UtcNow;
        if (study != null) { study.Quick = true; study.Close(); await System.Threading.Tasks.Task.Delay(350); }
        MakeGlass(); glass.Pop(v.M, v.Bar.Box, card, Store.Get("lang", "both") != "en" && exD != "" ? exD : exE); if (coach == 1) popped = true;
    }
    bool popped;
    public void GlassClosed() { if (popped) { popped = false; if (coach == 1) Lead(2); } glassUsed = DateTime.UtcNow; due = DateTime.UtcNow.AddSeconds(Interval); }
    public bool Idle { get { return hover == null && study == null && !GlassOpen; } }
    Study study; volatile bool wantOpen;
    public bool Light { get { var t = Store.Get("theme", "auto"); return t == "auto" ? light : t == "light"; } }
    // Слово на том же экране, что и окно: из него окно вырастает и в него уходит
    View Origin(Rectangle at) { var d = Screen.FromRectangle(at).DeviceName; return views.Values.FirstOrDefault(v => v.Bar.Shown_ && v.M.Dev == d); }
    // Окно закрывают: стекло встаёт на его место и стекает в слово
    public bool Shrink(Study s, Action gone)
    { var v = Origin(s.Bounds); if (v == null || GlassOpen || glass == null || !glass.Ready) return false; glassUsed = DateTime.UtcNow; return glass.Sink(v.M, v.Bar.Box, s, gone); }
    public void AskOpen() { wantOpen = true; }
    public void OpenStudy()
    {
        if (study == null || study.IsDisposed) 
        {
            if (GlassOpen) { wantOpen = true; return; }
            foreach (var q in views.Values) { q.Fx.Kill(); q.SenFx.Kill(); } hoverTicks = -30; Native.DwmFlush();
            if (coach > 0) Lead(4); study = new Study(this); study.Icon = MakeIcon(true); study.FormClosed += (s, e) => { study = null; if (coach == 4) coachTill = DateTime.UtcNow.AddSeconds(9); };
            var v = Origin(study.Bounds); if (v == null) { study.Show(); } else { MakeGlass(); glassUsed = DateTime.UtcNow; if (!glass.Grow(v.M, v.Bar.Box, study)) study.Show(); }
            if (v == null || study.Visible && !study.Hidden_) { study.Activate(); Native.SetForegroundWindow(study.Handle); } return;
        }
        if (study.WindowState == FormWindowState.Minimized) study.WindowState = FormWindowState.Normal;
        study.Activate(); Native.SetForegroundWindow(study.Handle);
    }
    public void Notice(string t) { if (study != null) study.Toast(t); else tray.ShowBalloonTip(5000, "Слова", t, ToolTipIcon.None); }
    public void SetOpt(string key, string val)
    {
        if (key == "autostart") { Autostart = val == "1"; return; }
        if (!Regex.IsMatch(key, "^(style|mode|lang|interval|example|drift|tip|autoupdate|mon:.+|pos:.+|sens:.+|levels|levelsEn|kinds|theme|tint)$")) return;
        if ((key == "levels" || key == "levelsEn") && !Regex.IsMatch(val, "^[ABC][12](,[ABC][12])*$") || key == "kinds" && !Regex.IsMatch(val, "^[wef](,[wef])*$")) return;
        if (key == "theme" && !Regex.IsMatch(val, "^(auto|dark|light)$") || key == "tint" && !Regex.IsMatch(val, "^(none|sky|violet|rose|amber|mint|graphite)$")) return;
        if (key == "theme" || key == "tint") { Store.Set(key, val); Backdrop.Tone(Store.Get("tint", "none")); if (study != null) study.Theme(); return; }
        if (key.StartsWith("sens:") && !Regex.IsMatch(val, "^$|^(ct|cl|gt|gl|vr|rm)(,(ct|cl|gt|gl|vr|rm))*$")) return;
        if (key.StartsWith("pos:") && val != "L" && val != "R") return;
        Store.Set(key, val.Replace("\n", "").Replace("\r", "")); if (key == "lang" || key == "levels" || key == "levelsEn" || key == "kinds") Go(true); due = DateTime.UtcNow.AddSeconds(Interval); Redo();
    }
    public object[] Monitors() { int n = 1; return Mon.All().Select(m => (object)new Dictionary<string, object> { { "id", m.Id }, { "name", "Экран " + n++ + ": " + m.R.Width + "×" + m.R.Height + (m.Primary ? " (основной)" : "") }, { "on", Store.On("mon:" + m.Id, true) }, { "sens", Sens(m) }, { "pos", Store.Get("pos:" + m.Id, "R").Substring(0, 1) } }).ToArray(); }
    public bool AutoRun { get { return Autostart; } }
    public void Refresh_() { Go(true); }

    static Icon MakeIcon(bool big = false) { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) return new Icon(s, big ? new Size(48, 48) : SystemInformation.SmallIconSize); }

    int Interval { get { int n; return int.TryParse(Store.Get("interval", "60"), out n) && n >= 5 ? n : 60; } }
    bool Both { get { return Store.Get("lang", "both") == "both"; } }

    string exD = "", exE = "";
    void Go(bool fwd)
    {
        var c = fwd ? Store.Next() : Store.Prev(); card = c; exD = Smart.Pick(c, "de", c.ExDe); exE = Smart.Pick(c, "en", c.ExEn); if (Both) { var tw = Smart.Twin(c, exD); if (tw != "") exE = tw; } exEn = Store.Get("lang", "both") == "en" || (Both && rnd.Next(2) == 0);
        due = DateTime.UtcNow.AddSeconds(Interval);
        foreach (var v in views.Values) { v.Sig = ""; v.Fade = 255; v.Dir = fwd ? 1 : -1; if (hover == null) { v.Off = rnd.NextDouble(); v.Dy = rnd.Next(-2, 3); } }
        if (hover != null) hoverTicks = 100;
        Layout_();
    }

    public void CheckUpdate(bool loud)
    {
        if (restart) return; updLoud |= loud; if (checking) return;
        checking = true; nextCheck = DateTime.UtcNow.AddHours(6);
        ThreadPool.QueueUserWorkItem(_ => { int u; try { u = Updater.Fetch() ? 1 : 2; } catch (Exception e) { updErr = e.Message; u = 3; } Updater.Log(u == 1 ? "новая версия скачана" : u == 2 ? "новой версии нет" : updErr); upd = u; });
    }
    void UpdateTick()
    {
        if (upd != 0)
        {
            int u = upd; upd = 0; checking = false; if (u == 3) nextCheck = DateTime.UtcNow.AddMinutes(10); // сеть или GitHub подвели: пробуем снова скоро
            if (u == 1) { restart = true; if (study != null) Notice("Обновление готово. Оно включится, когда закроешь это окно."); }
            else if (updLoud) Notice(u == 2 ? "У тебя последняя версия." : "Не удалось обновиться: " + updErr);
            updLoud = false;
        }
        if (wantOpen && !GlassOpen) { wantOpen = false; OpenStudy(); }
        if (restart && !modal && Idle) { Relaunch = true; Quit(); return; }
        if (!restart && DateTime.UtcNow >= nextCheck) { nextCheck = DateTime.UtcNow.AddHours(6); if (Store.On("autoupdate", true)) CheckUpdate(false); }
    }
    void Quit() { if (study != null) { study.Quick = true; study.Close(); } if (glass != null) glass.Dispose(); timer.Stop(); tray.Visible = false; ExitThread(); }

    void Tick()
    {
        tick++; UpdateTick(); if (Relaunch) return; if (DateTime.UtcNow > greet) { greet = DateTime.MaxValue; if (study == null) wantOpen = true; } CoachTick();
        foreach (var v in views.Values) if (v.Fade < 255 && v.Bar.Shown_) { v.Fade = Math.Min(255, v.Fade + 40); v.Bar.Push((byte)v.Fade); }
        if (hover == null && !modal && !GlassOpen && DateTime.UtcNow >= due) { note = ""; Go(true); }
        if (tick % 5 == 0 && Pulse.Running == 0) Layout_();
        foreach (var v in views.Values) if (v.Bar.Shown_ && v.M.Bar != IntPtr.Zero && Under(v.Bar.Handle, v.M.Bar)) v.Bar.Raise();
        foreach (var v in views.Values) if (v.Sen.Shown_ && v.M.Bar != IntPtr.Zero && Under(v.Sen.Handle, v.M.Bar)) v.Sen.Raise();
        if (GlassOpen && glass.HwMode && hwSent != Hw.Stamp) { hwSent = Hw.Stamp; glass.Live(Hw.Now); }
        Native.PT p; Native.GetCursorPos(out p); foreach (var v in views.Values) { bool on = v.Sen.Shown_ && v.Sen.Box.Contains(p.X, p.Y); if (on != v.SenHover) { v.SenHover = on; v.SenTicks = 0; if (!on) v.SenFx.Close(); SenLayout(v); if (on) Hw.Want(true, true); } if (on && ++v.SenTicks > 3 && !GlassOpen && coach == 0 && Store.On("tip", true)) ShowCharts(v); }
        var h = views.Values.FirstOrDefault(v => v.Bar.Shown_ && v.Bar.Box.Contains(p.X, p.Y));
        if (h != hover) { if (hover != null) { if (coach == 0) hover.Fx.Close(); note = ""; if (due < DateTime.UtcNow.AddSeconds(5)) due = DateTime.UtcNow.AddSeconds(5); } if (hover != null) hover.Sig = ""; hover = h; hoverTicks = 0; if (hover != null) hover.Sig = ""; Layout_(); }
        if (hover != null)
        {
            if (++hoverTicks > 14 && glass == null && Pulse.Running == 0) MakeGlass(); // готовим карточки заранее, но не посреди анимации подсказки
            glassUsed = DateTime.UtcNow;
            if (hoverTicks > 3 && Store.On("tip", true) && !GlassOpen && coach == 0) ShowTip(hover);
        }
        if (glass != null) { glass.Watch(); if (!glass.Open && DateTime.UtcNow - glassUsed > TimeSpan.FromMinutes(10)) { glass.Dispose(); glass = null; } }
    }

    static bool Under(IntPtr me, IntPtr bar)
    { int n = 0; for (var h = Native.GetWindow(me, 3); h != IntPtr.Zero && n++ < 1000; h = Native.GetWindow(h, 3)) if (h == bar) return true; return false; }

    Color Text(int a) { return light ? Color.FromArgb(a, 25, 25, 25) : Color.FromArgb(a, 255, 255, 255); }
    // Оттенки текста Windows 11: основной, вторичный, третичный, и линия-разделитель
    Color C1 { get { return light ? Color.FromArgb(228, 0, 0, 0) : Color.FromArgb(235, 255, 255, 255); } }
    Color C2 { get { return light ? Color.FromArgb(158, 0, 0, 0) : Color.FromArgb(185, 255, 255, 255); } }
    Color C3 { get { return light ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(135, 255, 255, 255); } }
    Color Rule { get { return Text(light ? 70 : 110); } }

    void Layout_()
    {
        if (card == null) return;
        if (tick % 50 == 0) try { light = Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) ?? 0) == 1; } catch { light = false; }
        var mons = Mon.All();
        foreach (var id in views.Keys.Where(k => mons.All(m => m.Id != k)).ToList())
        { var v = views[id]; if (hover == v) hover = null; v.Bar.Vanish(); v.Sen.Vanish(); v.Fx.Kill(); v.Bar.Dispose(); v.SenFx.Kill(); v.Sen.Dispose(); v.SenTip.Dispose(); v.Tip.Dispose(); views.Remove(id); }
        Gaps.Watch(mons.Where(m => m.Bar != IntPtr.Zero && (Store.On("mon:" + m.Id, true) || Sens(m) != "")).Select(m => m.Bar).ToArray());
        foreach (var m in mons)
        {
            View v;
            if (!views.TryGetValue(m.Id, out v))
            {
                v = views[m.Id] = new View(); v.Fx = new TipFx(v.Tip); v.Tip.Ghost(); v.Sen.Text = "SlovaSensors"; v.SenFx = new TipFx(v.SenTip); v.SenTip.Ghost();
                v.Bar.Clicked = e => { if (e.Button == MouseButtons.Left) WordClick(v); else if (e.Button == MouseButtons.Right) Leaf(v, true); else if (e.Button == MouseButtons.Middle) OpenStudy(); };
                v.Bar.Dragged = (dx, end) => Dragged(v, dx, end);
                v.Bar.Wheel = d => Leaf(v, d < 0); v.Sen.Clicked = e => { if (e.Button == MouseButtons.Middle) OpenStudy(); else OpenHw(v); };
            }
            v.M = m;
            bool gone = !Store.On("mon:" + m.Id, true) || m.Covered();
            Rectangle gap; bool own = m.Bar == IntPtr.Zero; string pos = "R"; if (v.Drag) continue;
            if (own) { int w = (int)Math.Min(560 * m.S, m.R.Width * 0.4), ht = (int)(48 * m.S); gap = new Rectangle(m.R.Right - w - (int)(16 * m.S), m.R.Bottom - ht - (int)(8 * m.S), w, ht); }
            else
            {
                var vis = Rectangle.Intersect(m.BarR, m.R);
                if (vis.Height < m.BarR.Height / 2) gone = true; // панель спряталась
                pos = Store.Get("pos:" + m.Id, "R"); bool ls = pos[0] == 'L' || pos.StartsWith("F:L");
                gap = Gaps.For(m, ls); if (ls && gap.Width < 130 * m.S) gap = Gaps.For(m, false); // слева не помещается
            }
            if (gap.Width < 130 * m.S) gone = true;
            if (gone) { v.Bar.Vanish(); v.Fx.Kill(); v.Sig = ""; if (hover == v) hover = null; continue; }
            var sig = gap + "|" + light + "|" + m.S + "|" + pos; if (v.Pos != pos) { v.Pos = pos; v.Mid = 0; v.Key = ""; }
            if (sig == v.Sig || (hover == v && v.Sig != "")) continue;
            v.Sig = sig; Render(v, gap, own);
        }
        bool any = false; foreach (var v in views.Values) any |= SenLayout(v); bool near = GlassOpen && glass.HwMode || views.Values.Any(q => q.SenHover); Hw.Want(any || near, near);
    }

    // ---- датчики на панели: по другую сторону от слова, у каждого экрана свой набор ----
    static string Sens(Mon m) { return Store.Get("sens:" + m.Id, Store.Get("sens:*", "")); }
    bool SenLayout(View v)
    {
        var m = v.M; var set = Sens(m); bool own = m.Bar == IntPtr.Zero, gone = set == "" || v.Drag || m.Covered(); Rectangle gap = Rectangle.Empty; float S = m.S; int right = 0;
        if (!gone && own) gap = new Rectangle(m.R.X + (int)(16 * S), m.R.Bottom - (int)(56 * S), (int)Math.Min(560 * S, m.R.Width * 0.4), (int)(48 * S));
        else if (!gone)
        {
            if (Rectangle.Intersect(m.BarR, m.R).Height < m.BarR.Height / 2) gone = true; string pos = Store.Get("pos:" + m.Id, "R"); bool wordLeft = v.Bar.Shown_ && v.Bar.Box.X + v.Bar.Box.Width / 2 < Gaps.For(m, false).X;
            gap = Gaps.For(m, !wordLeft); if (gap.Width < 110 * S) { gap = Gaps.For(m, wordLeft); if (v.Bar.Shown_) right = v.Bar.Box.X; } // «Пуск» у края: встаём рядом со словом
        }
        if (gone) { if (v.Sen.Shown_) v.Sen.Vanish(); v.SenSig = ""; v.SenHover = false; v.SenFx.Kill(); return false; }
        var sig = gap + "|" + right + "|" + light + "|" + S + "|" + set + "|" + Hw.Stamp + "|" + v.SenHover; if (sig == v.SenSig) return true; if (!v.SenSig.Contains("|" + set + "|")) v.SenW = 0; v.SenSig = sig;
        SenRender(v, gap, right, set, own); return true;
    }
    static string N(double? x, string u) { return x == null ? "–" + u : Math.Round(x.Value) + u; }
    List<Block> SenBlocks(string set, float S, bool names)
    {
        var on = set.Split(','); var d = Hw.Now; var l = new List<Block>(); float big = 14.5f * S, small = 12 * S; Color hot = light ? Color.FromArgb(255, 176, 62, 0) : Color.FromArgb(255, 255, 178, 92); Func<double, string> gb = x => x.ToString("0.0", CultureInfo.GetCultureInfo("ru")) + " ГБ";
        Action<string, string, string, string, double> dev = (key, kt, kl, name, lim) =>
        {
            var a = new List<Seg>(); var t = Hw.Num(d, key, "temp"); if (on.Contains(kt) && (t != null || !on.Contains(kl) && !(key == "gpu" && on.Contains("vr")))) a.Add(new Seg(N(t, "°"), t >= lim ? hot : C1, true)); if (on.Contains(kl)) a.Add(new Seg((a.Count > 0 ? "  " : "") + N(Hw.Num(d, key, "load"), " %"), C1, true)); if (key == "gpu" && on.Contains("vr")) { var m = Hw.Num(d, key, "mem"); a.Add(new Seg((a.Count > 0 ? "  " : "") + (m == null ? "– ГБ" : gb(m.Value)), C1, true)); }
            if (a.Count == 0) return; var b = new Block { PA = big, PB = small, A = a }; b.W = Paint_.Width(a, big); if (names) { b.B = new List<Seg> { new Seg(name, C2, false) }; b.W = Math.Max(b.W, Paint_.Width(b.B, small)); } l.Add(b);
        };
        dev("cpu", "ct", "cl", "ЦП", 90); dev("gpu", "gt", "gl", "ГПУ", 85);
        if (on.Contains("rm")) { var u = Hw.Num(d, "ram", "used"); var b = new Block { PA = big, PB = small, A = new List<Seg> { new Seg(u == null ? "– ГБ" : gb(u.Value), C1, true) } }; b.W = Paint_.Width(b.A, big); if (names) { b.B = new List<Seg> { new Seg("ОЗУ", C2, false) }; b.W = Math.Max(b.W, Paint_.Width(b.B, small)); } l.Add(b); }
        return l;
    }
    void SenRender(View v, Rectangle gap, int right, string set, bool own)
    {
        float S = v.M.S, pad = 12 * S, sep = 12 * S; var bl = SenBlocks(set, S, true); int max = (right > 0 ? right - gap.X - (int)(8 * S) : gap.Width) - (int)(8 * S);
        Func<int> width = () => (int)Math.Ceiling(bl.Sum(k => k.W) + (bl.Count - 1) * (2 * sep + S) + 2 * pad); int W = width(); while (W > max && bl.Count > 1) { bl.RemoveAt(bl.Count - 1); W = width(); }
        if (W > max || bl.Count == 0) { if (v.Sen.Shown_) v.Sen.Vanish(); return; }
        W = v.SenW = Math.Min(max, Math.Max(W, v.SenW)); int H = gap.Height; // ширина не дёргается, когда меняются цифры
        var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(bmp))
        {
            if (!own) g.Clear(Color.FromArgb(1, 0, 0, 0)); float m = own ? 0.5f : 4 * S;
            if (own || v.SenHover) using (var p = Paint_.Round(new RectangleF(0.5f, m, W - 2, H - 2 * m - 1), own ? 16 * S : Math.Min(22 * S, H - 2 * m - 2)))
                using (var br = new SolidBrush(own ? (light ? Color.FromArgb(240, 243, 243, 243) : Color.FromArgb(240, 32, 32, 32)) : light ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255)))
                using (var pen = new Pen(Text(light ? 18 : 20))) { g.FillPath(br, p); g.DrawPath(pen, p); }
            float x0 = pad;
            for (int i = 0; i < bl.Count; i++)
            {
                var k = bl[i]; if (i > 0) { float hh = 28 * S; using (var br = new SolidBrush(Rule)) g.FillRectangle(br, (int)(x0 + sep), (int)((H - hh) / 2), Math.Max(1, (int)Math.Round(S)), (int)hh); x0 += 2 * sep + S; }
                float la = k.PA * 1.36f, lb = k.PB * 1.34f, y = (H - la - lb) / 2; Paint_.Draw(g, k.A, x0, y, k.PA); if (k.B != null) Paint_.Draw(g, k.B, x0, y + la, k.PB); x0 += k.W;
            }
        }
        int x = own || right > 0 ? gap.X + (int)(4 * S) : gap.X + (gap.Width - W) / 2 + Nudge(v, S); x = Math.Max(gap.X, Math.Min(gap.Right - W, x)); if (v.Sen.Shown_ && v.Sen.Box.Width == W && Math.Abs(v.Sen.Box.X - x) < 24 * S && right == 0 && v.SenOff == v.Off) x = Math.Max(gap.X, Math.Min(gap.Right - W, v.Sen.Box.X)); v.SenOff = v.Off; v.Sen.Put(bmp, x, gap.Y, 255);
    }
    async void OpenHw(View v)
    {
        if (GlassOpen) { glass.Shut(); return; } v.Fx.Kill(); v.SenFx.Kill(); v.SenTicks = -30; hoverTicks = -30; glassUsed = DateTime.UtcNow; Hw.Want(true, true); if (study != null) { study.Quick = true; study.Close(); await System.Threading.Tasks.Task.Delay(350); }
        MakeGlass(); Hw.Want(true, true); hwSent = Hw.Stamp; glass.Pop(v.M, v.Sen.Box, card, "", Hw.Now ?? new Dictionary<string, object>());
    }
    int hwSent;
    // При наведении: графики за две минуты, раз в секунду обновляются
    void ShowCharts(View v)
    {
        var d = Hw.Now; if (d == null) return; bool bar = light; light = Light; float S = v.M.S;
        try
        {
            var sig = Hw.Stamp + "|" + light + Sens(v.M); if ((string)v.SenTip.Tag == sig) return; var t = Charts.Card(d, Sens(v.M), S, light); if (t == null) return; v.SenTip.Tag = sig; int sh = (int)(22 * S), W = t.Width + 2 * sh, H = t.Height + 2 * sh; var bx = v.Sen.Box;
            if (v.SenTip.Shown_ && !v.SenFx.Closing && v.SenFx.Live(t)) return;
            int x = Math.Max(v.M.R.X, Math.Min(bx.X + bx.Width / 2 - W / 2, v.M.R.Right - W)), y = bx.Y - H + (int)(12 * S); if (y < v.M.R.Y) y = bx.Bottom;
            if (!v.SenTip.Shown_) { int aw = Math.Max(W, (int)(700 * S)), ah = Math.Max(H, (int)(340 * S)); v.SenFx.Back = new Backdrop(Rectangle.Intersect(Rectangle.Union(new Rectangle(x + W / 2 - aw / 2, y + H - ah, aw, ah), bx), v.M.R)); }
            v.SenFx.Open(new Rectangle(x + sh, y + sh, t.Width, t.Height), t, Rectangle.Inflate(bx, 0, -(int)(3 * S)), light, S);
        }
        finally { light = bar; }
    }

    class Block { public List<Seg> A, B; public float PA, PB, W; }
    static Block Blk(string a, Color ca, float pa, bool bold, string b, Color cb, float pb, float cap)
    {
        var k = new Block { PA = pa, PB = pb, A = new List<Seg> { new Seg(a, ca, bold) } }; k.W = Paint_.Width(k.A, pa);
        if (!string.IsNullOrEmpty(b)) { k.B = Paint_.Fit(new List<Seg> { new Seg(b, cb, false) }, pb, Math.Max(k.W, cap)); k.W = Math.Max(k.W, Paint_.Width(k.B, pb)); }
        return k;
    }

    // Виды: words = слова в ряд, two = слово и строка под ним, full = под каждым словом свой пример
    float exCap = 300;
    List<Block> Compose(string style, string de, string en, string ru, float S)
    {
        float big = 14.5f * S, small = 12 * S; var l = new List<Block>(); bool ex = style != "words" && Store.On("example", true);
        if (style == "two" && de != "" && en != "")
        {
            bool g = ex && exD != "";
            l.Add(Blk(de, C1, big, true, g ? exD : ru, C2, small, exCap * S));
            l.Add(Blk(en, C1, big, true, g ? ru : "", C2, small, 230 * S)); return l;
        }
        if (de != "") l.Add(Blk(de, C1, big, true, ex ? exD : "", C2, small, 230 * S));
        if (en != "") l.Add(Blk(en, C1, big, true, ex ? exE : "", C2, small, 230 * S));
        if (ru != "") l.Add(Blk(ru, C2, 14 * S, false, "", C2, small, 0));
        return l;
    }

    void Render(View v, Rectangle gap, bool own)
    {
        float S = v.M.S, pad = 12 * S, sep = 12 * S, max = gap.Width - 2 * pad - 8 * S;
        string lang = Store.Get("lang", "both"), de = lang == "en" ? "" : card.De, en = lang == "de" ? "" : card.En, ru = Store.Get("mode", "now") == "hover" ? "" : card.Ru;
        if (de == "" && en == "") { de = card.De; en = card.En; }
        List<Block> bl = null; Func<List<Block>, float> width = q => q.Sum(k => k.W) + (q.Count - 1) * (2 * sep + S);
        var order = new[] { "full", "two", "words" }; int from = Array.IndexOf(order, Store.Get("style", DefStyle));
        for (int i = Math.Max(0, from); i < 3 && bl == null; i++) foreach (var cap in new[] { 300f, 210f, 150f }) { exCap = cap; var q = Compose(order[i], de, en, ru, S); if (width(q) <= max) { bl = q; break; } }
        if (bl == null)
        {   // тесно: слово сверху, остальное под ним
            bool two = de != "" && en != ""; var low = new List<Seg>();
            if (two) low.Add(new Seg(en, C1, true)); if (ru != "") { if (two) low.Add(new Seg("  |  ", Rule, false)); low.Add(new Seg(ru, C2, false)); }
            var k = new Block { PA = 14.5f * S, PB = 12.5f * S }; k.A = Paint_.Fit(new List<Seg> { new Seg(de != "" ? de : en, C1, true) }, k.PA, max); k.W = Paint_.Width(k.A, k.PA);
            if (low.Count > 0) { k.B = Paint_.Fit(low, k.PB, max); k.W = Math.Max(k.W, Paint_.Width(k.B, k.PB)); }
            bl = new List<Block> { k };
        }
        int W = (int)Math.Ceiling(width(bl) + 2 * pad), H = gap.Height; float shift = 0;
        // Пока мышь на слове, оно не сужается: второй клик не промахнётся мимо
        if (hover == v && v.Bar.Shown_ && !own) { int keep = Math.Min(Math.Max(W, v.Bar.Box.Width), gap.Width); shift = (keep - W) / 2f; W = keep; }
        Bitmap back = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb), bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(back))
        {
            if (!own) g.Clear(Color.FromArgb(1, 0, 0, 0)); // почти невидимый фон, чтобы ловить мышь
            float m = own ? 0.5f : 4 * S;
            if (own || hover == v) using (var p = Paint_.Round(new RectangleF(0.5f, m, W - 2, H - 2 * m - 1), own ? 16 * S : Math.Min(22 * S, H - 2 * m - 2)))
                using (var br = new SolidBrush(own ? (light ? Color.FromArgb(240, 243, 243, 243) : Color.FromArgb(240, 32, 32, 32)) : light ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255)))
                using (var pen = new Pen(Text(light ? 18 : 20))) { g.FillPath(br, p); g.DrawPath(pen, p); }
        }
        using (var g = Paint_.On(bmp))
        {
            float dy = Store.On("drift", false) && !own ? v.Dy * S * 0.7f : 0, x0 = pad + shift;
            for (int i = 0; i < bl.Count; i++)
            {
                var k = bl[i];
                if (i > 0)
                {
                    float hh = (bl.Any(q => q.B != null) ? 28 : 18) * S; int lx = (int)(x0 + sep), lw = Math.Max(1, (int)Math.Round(S));
                    using (var br = new SolidBrush(Rule)) g.FillRectangle(br, lx, (int)((H - hh) / 2 + dy), lw, (int)hh); x0 += 2 * sep + S;
                }
                float la = k.PA * 1.36f, lb = k.PB * 1.34f, y = (H - la - (k.B == null ? 0 : lb)) / 2 + dy;
                Paint_.Draw(g, k.A, x0, y, k.PA); if (k.B != null) Paint_.Draw(g, k.B, x0, y + la, k.PB); x0 += k.W;
            }
        }
        int x = own ? gap.Right - W - (Store.On("drift", false) ? (int)(v.Off * 30 * S) : 0) : gap.X + (int)(4 * S) + Middle(v, gap, W, S) - gap.X - (int)(4 * S) + Nudge(v, S);
        var gk = gap.ToString(); bool same = v.Key == card.Key && v.GapKey == gk && v.Bar.Shown_;
        if (same) x = v.Bar.Box.X + (v.Bar.Box.Width - W) / 2; // та же карточка: надпись не прыгает
        else if (hover == v && v.Bar.Shown_ && Store.On("drift", false))
        { // пока листаешь мышью, надпись остаётся под курсором
            Native.PT p; Native.GetCursorPos(out p); x = v.Bar.Box.X; if (p.X < x + 4 || p.X > x + W - 4) x = p.X - W / 2;
        }
        if (!own) x = Math.Max(gap.X, Math.Min(x, gap.Right - W));
        v.Key = card.Key; v.GapKey = gk;
        int dir = v.Dir; v.Dir = 0; v.Bar.Roll(back, bmp, x, gap.Y, (byte)v.Fade, dir);
    }
    public const string DefStyle = "two";
    // Середина свободного места. Мелкие изменения (мигнул значок, сменился язык) надпись не двигают.
    // Защита OLED: на несколько точек в сторону от своего места при каждом новом слове
    static int Nudge(View v, float S) { return Store.On("drift", false) ? (int)((v.Off - 0.5) * 28 * S) : 0; }
    static int Middle(View v, Rectangle gap, int W, float S)
    {
        int c = gap.X + gap.Width / 2; double fr;
        if (v.Pos.StartsWith("F:") && double.TryParse(v.Pos.Substring(4), NumberStyles.Float, CultureInfo.InvariantCulture, out fr)) return Math.Max(gap.X, Math.Min(gap.Right - W, gap.X + (int)(gap.Width * fr) - W / 2));
        if (v.Mid == 0 || Math.Abs(c - v.Mid) > 24 * S || v.Key != v.MidKey || v.Mid - W / 2 < gap.X || v.Mid - W / 2 + W > gap.Right) { v.Mid = c; v.MidKey = v.Key; }
        return v.Mid - W / 2;
    }

    static Dictionary<string, string> forms;
    static string FormsOf(Card c)
    {
        if (forms == null) forms = Web.Text("info.txt").Replace("\r", "").Split('\n').Select(l => l.Split('|')).Where(p => p.Length == 8).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1]);
        string f; return forms.TryGetValue(c.De, out f) ? f : "";
    }

    // Подсказка над словом: то же жидкое стекло, что у карточек
    void ShowTip(View v)
    {
        bool bar = light; light = Light; try { Tip_(v, null, null, null); } finally { light = bar; } // у подсказки своя тема, у слова тема панели задач
    }
    void Tip_(View v, string title, string sub, string foot)
    {
        var sig = title != null ? title + light + v.Bar.Box + Store.Get("tint", "") : card.Key + note + light + card.Known + Store.Get("tint", ""); if (v.Tip.Shown_ && (string)v.Tip.Tag == sig) return; v.Tip.Tag = sig;
        float S = v.M.S, pad = 22 * S, sh = 22 * S, sep = 16 * S, big = 21 * S, colMax = (title != null ? 340 : 250) * S; if (title != null) big = 18 * S; string De = title ?? card.De, En = title != null ? "" : card.En;
        var W1 = Paint_.Wrap(De, big, true, colMax); var W2 = Paint_.Wrap(En, big, true, colMax); if (De == "") W1.Clear(); if (En == "") W2.Clear();
        float w1 = W1.Count == 0 ? 0 : W1.Max(t => Paint_.Width(t, big, true)), w2 = W2.Count == 0 ? 0 : W2.Max(t => Paint_.Width(t, big, true)); bool both = w1 > 0 && w2 > 0;
        float head = w1 + w2 + (both ? 2 * sep + S : 0), headH = Math.Max(W1.Count, W2.Count) * big * 1.32f;
        int seen; int.TryParse(Store.Get("hints2", "0"), out seen); string last = note != "" ? note : card.Known ? "Уже знаю" : FormsOf(card);
        if (title != null) last = foot; else if (note == "" && seen < 6) { last = "Клик: карточка, правая кнопка: дальше"; if (!v.Tip.Shown_) Store.Set("hints2", (seen + 1).ToString()); }
        string ex = Store.Get("lang", "both") != "en" && exD != "" ? exD : exE; if (title != null) ex = "";
        // Примеры стоят под своими словами: немецкий слева, английский справа
        var X1 = new List<string>(); var X2 = new List<string>(); if (title == null && both && !string.IsNullOrEmpty(exD) && !string.IsNullOrEmpty(exE))
        {
            X1 = Paint_.Wrap(exD, 14 * S, false, Math.Max(w1, 235 * S)); X2 = Paint_.Wrap(exE, 14 * S, false, Math.Max(w2, 235 * S)); w1 = Math.Max(w1, X1.Max(t => Paint_.Width(t, 14 * S, false))); w2 = Math.Max(w2, X2.Max(t => Paint_.Width(t, 14 * S, false))); head = w1 + w2 + 2 * sep + S; ex = "";
        }
        float max = Math.Max(head, 330 * S);
        var rows = new List<Tuple<string, float, bool, Color, float>>();
        Action<string, float, bool, Color, float> add = (t, px, b, c, top) => { if (string.IsNullOrEmpty(t)) return; bool f = true; foreach (var q in Paint_.Wrap(t, px * S, b, max)) { rows.Add(Tuple.Create(q, px * S, b, c, f ? top * S : 0f)); f = false; } };
        if (title != null) add(sub, 14.5f, false, C1, 4); else add(card.Ru, 16, false, C1, 3); int line = title != null ? -1 : rows.Count; int exAt = rows.Count; if (X1.Count > 0) for (int i = 0; i < Math.Max(X1.Count, X2.Count); i++) rows.Add(Tuple.Create(i < X1.Count ? X1[i] : "", 14 * S, false, C1, i == 0 ? 23 * S : 0f)); else add(ex, 14, false, C1, 23); add(last, 12.5f, false, C2, title != null ? 10 : 5);
        float inner = Math.Max(head, rows.Count == 0 ? 0 : rows.Max(q => Paint_.Width(q.Item1, q.Item2, q.Item3)));
        int cW = (int)(inner + 2 * pad) + 1, cH = (int)(headH + rows.Sum(q => q.Item2 * 1.36f + q.Item5) + 2 * pad * 0.86f), W = cW + (int)(2 * sh), H = cH + (int)(2 * sh);
        var bx = v.Bar.Box; int x = Math.Max(v.M.R.X, Math.Min(bx.X + bx.Width / 2 - W / 2, v.M.R.Right - W)), y = bx.Y - H + (int)(12 * S); if (y < v.M.R.Y) y = bx.Bottom;
        if (!v.Tip.Shown_)
        {   // снимок того, что под каплей на всём её пути, вместе со словом на панели
            int aw = Math.Max(W, (int)(700 * S)), ah = Math.Max(H, (int)(340 * S)); var area = Rectangle.Intersect(Rectangle.Union(new Rectangle(x + W / 2 - aw / 2, y + H - ah, aw, ah), bx), v.M.R); v.Fx.Back = new Backdrop(area);
        }
        var bmp = new Bitmap(cW, cH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Paint_.On(bmp))
        {
            float x0 = pad, yy = pad * 0.86f, yh = yy;
            foreach (var t in W1) { Paint_.Draw(g, new List<Seg> { new Seg(t, C1, true) }, x0, yh, big); yh += big * 1.32f; }
            if (both) using (var br = new SolidBrush(Rule)) g.FillRectangle(br, (int)(x0 + w1 + sep), (int)(yy + 4 * S), Math.Max(1, (int)Math.Round(S)), (int)(headH - 6 * S));
            yh = yy; foreach (var t in W2) { Paint_.Draw(g, new List<Seg> { new Seg(t, C1, true) }, x0 + (both ? w1 + 2 * sep + S : 0), yh, big); yh += big * 1.32f; }
            yy += headH;
            for (int k = 0; k < rows.Count; k++)
            {
                var q = rows[k]; if (k == line && k > 0) using (var br = new SolidBrush(Text(light ? 26 : 40))) g.FillRectangle(br, x0, (int)(yy + 12 * S), inner, Math.Max(1, (int)Math.Round(S)));
                yy += q.Item5; Paint_.Draw(g, new List<Seg> { new Seg(q.Item1, q.Item4, q.Item3) }, x0, yy, q.Item2); if (X1.Count > 0 && k - exAt >= 0 && k - exAt < X2.Count) Paint_.Draw(g, new List<Seg> { new Seg(X2[k - exAt], C1, false) }, x0 + w1 + 2 * sep + S, yy, q.Item2); yy += q.Item2 * 1.36f;
            }
        }
        int gapY = (int)(3 * S); var pill = Rectangle.Inflate(bx, 0, -gapY);
        v.Fx.Open(new Rectangle(x + (int)sh, y + (int)sh, cW, cH), bmp, pill, light, S);
    }

    // ---- меню ----
    void BuildMenu()
    {
        var it = tray.ContextMenuStrip.Items; it.Clear();
        it.Add("Карточки и упражнения", null, (s, e) => OpenStudy());
        it.Add(new ToolStripSeparator());
        it.Add("Добавить слово…", null, (s, e) => Modal(() => new AddForm()));
        it.Add("Импорт из Anki (.txt)…", null, (s, e) => Import());
        it.Add("Открыть мои слова", null, (s, e) => Process.Start("notepad.exe", "\"" + Store.OwnFile + "\""));
        it.Add("Открыть готовый список", null, (s, e) => Process.Start("notepad.exe", "\"" + Store.BaseFile + "\""));
        it.Add(new ToolStripSeparator());
        it.Add(Radio("Вид", "style", DefStyle, "two", "Пример и перевод", "full", "Примеры на двух языках", "words", "Только слова в одну строку"));
        it.Add(Radio("Перевод", "mode", "now", "now", "Сразу видно", "hover", "По наведению мыши"));
        it.Add(Radio("Языки", "lang", "both", "both", "Немецкий и английский", "de", "Только немецкий", "en", "Только английский"));
        it.Add(Radio("Менять слово каждые", "interval", "60", "15", "15 секунд", "30", "30 секунд", "60", "1 минуту", "120", "2 минуты", "300", "5 минут"));
        it.Add(Check("Показывать пример", "example"));
        it.Add(Check("Карточка при наведении", "tip"));
        it.Add(Check("Сдвигать надпись (защита OLED)", "drift", false));
        var ms = new ToolStripMenuItem("Экраны"); int n = 1;
        foreach (var m in Mon.All()) { ms.DropDownItems.Add(Check("Экран " + n++ + ": " + m.R.Width + "×" + m.R.Height + (m.Primary ? " (основной)" : ""), "mon:" + m.Id)); ms.DropDownItems.Add(Radio("     Место", "pos:" + m.Id, "R", "R", "Справа от значков", "L", "Слева от «Пуска»")); }
        it.Add(ms);
        it.Add(new ToolStripSeparator());
        int k = Store.Cards.Count(c => c.Known);
        it.Add("Начать всё заново (знакомых: " + k + " из " + Store.Cards.Count + ")", null, (s, e) => { if (MessageBox.Show("Сбросить отметки «знаю» и счётчики у всех слов?", "Слова", MessageBoxButtons.YesNo) == DialogResult.Yes) { Store.ResetKnown(); Go(true); } });
        var au = new ToolStripMenuItem("Запускать вместе с Windows") { Checked = Autostart }; au.Click += (s, e) => Autostart = !Autostart; it.Add(au);
        it.Add(Check("Обновляться автоматически", "autoupdate"));
        it.Add("Проверить обновления (версия " + Updater.Current.ToString(3) + ")", null, (s, e) => CheckUpdate(true));
        it.Add("Выход", null, (s, e) => Quit());
        MenuLook.Apply(tray.ContextMenuStrip, Light, Mon.ScaleAtCursor());
    }
    ToolStripMenuItem Check(string text, string key, bool def = true)
    { var i = new ToolStripMenuItem(text) { Checked = Store.On(key, def) }; i.Click += (s, e) => { Store.Set(key, Store.On(key, def) ? "0" : "1"); Redo(); }; return i; }
    ToolStripMenuItem Radio(string text, string key, string def, params string[] o)
    {
        var r = new ToolStripMenuItem(text);
        for (int i = 0; i < o.Length; i += 2) { var val = o[i]; var q = new ToolStripMenuItem(o[i + 1]) { Checked = Store.Get(key, def) == val }; q.Click += (s, e) => { Store.Set(key, val); if (key == "lang") Go(true); due = DateTime.UtcNow.AddSeconds(Interval); Redo(); }; r.DropDownItems.Add(q); }
        return r;
    }
    void Redo() { foreach (var v in views.Values) v.Sig = ""; Layout_(); }
    void Modal(Func<Form> f) { if (modal) return; modal = true; try { using (var d = f()) d.ShowDialog(); } finally { modal = false; if (study != null) study.State(null); } }
    public void Import()
    {
        if (modal) return; string file;
        using (var d = new OpenFileDialog { Title = "Файл, экспортированный из Anki", Filter = "Текст из Anki (*.txt)|*.txt;*.tsv;*.csv|Все файлы|*.*" }) { if (d.ShowDialog() != DialogResult.OK) return; file = d.FileName; }
        List<string[]> rows; try { rows = Anki.Read(file); } catch (IOException e) { MessageBox.Show(e.Message, "Слова"); return; }
        if (rows.Count == 0) { MessageBox.Show("Карточек в файле не нашлось. В Anki выбери «Экспорт» и формат «Записи в виде простого текста (.txt)».", "Слова"); return; }
        Modal(() => new ImportForm(rows));
    }
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool Autostart
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("SlovaWidget") != null; }
        set { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue("SlovaWidget", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("SlovaWidget", false); }
    }
}

// Меню как в Windows 11: тёмное или светлое, скруглённые углы, мягкая подсветка строки
class MenuLook : ToolStripProfessionalRenderer
{
    readonly bool L; MenuLook(bool light) { L = light; RoundedEdges = false; }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    Color Bg { get { return L ? Color.FromArgb(249, 249, 249) : Color.FromArgb(44, 44, 44); } }
    Color Fg { get { return L ? Color.FromArgb(27, 27, 27) : Color.White; } }
    static readonly HashSet<ToolStripDropDown> done = new HashSet<ToolStripDropDown>();
    public static void Apply(ToolStripDropDown m, bool light, float S)
    {
        m.Renderer = new MenuLook(light); m.Font = new Font("Segoe UI", 12.5f * S, GraphicsUnit.Pixel); m.Padding = new Padding(4); m.BackColor = ((MenuLook)m.Renderer).Bg;
        var mm = m as ToolStripDropDownMenu;
        if (done.Add(m)) m.HandleCreated += (s, e) => { int r = 2; try { DwmSetWindowAttribute(m.Handle, 33, ref r, 4); } catch { } };
        foreach (ToolStripItem i in m.Items)
        {
            i.ForeColor = ((MenuLook)m.Renderer).Fg; if (!(i is ToolStripSeparator)) i.Padding = new Padding(2, (int)(4 * S), 2, (int)(4 * S));
            var q = i as ToolStripMenuItem; if (q != null && q.HasDropDownItems) Apply(q.DropDown, light, S);
        }
    }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(Bg)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected) return; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = Paint_.Round(new RectangleF(3, 1, e.Item.Width - 7, e.Item.Height - 3), 8)) using (var b = new SolidBrush(L ? Color.FromArgb(238, 238, 238) : Color.FromArgb(58, 58, 58))) e.Graphics.FillPath(b, p);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(L ? Color.FromArgb(225, 225, 225) : Color.FromArgb(66, 66, 66))) e.Graphics.DrawLine(p, 0, e.Item.Height / 2, e.Item.Width, e.Item.Height / 2); }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Fg; base.OnRenderArrow(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, k = r.Height / 16f;
        using (var p = new Pen(Fg, 1.4f * k)) e.Graphics.DrawLines(p, new[] { new PointF(x - 4.5f * k, y), new PointF(x - 1.5f * k, y + 3 * k), new PointF(x + 4.5f * k, y - 3.5f * k) });
    }
}

static class Anki
{
    static string Clean(string s)
    {
        s = Regex.Replace(s, @"<br\s*/?>|</div>|</p>|</li>", " ", RegexOptions.IgnoreCase); s = Regex.Replace(s, "<[^>]+>", "");
        s = Regex.Replace(s, @"\[sound:[^\]]*\]", ""); s = Regex.Replace(s, @"\{\{c\d+::(.*?)(::.*?)?\}\}", "$1");
        return Regex.Replace(WebUtility.HtmlDecode(s), @"\s+", " ").Trim();
    }
    public static List<string[]> Read(string file)
    {
        var text = File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n"); char sep = '\0'; var skip = new HashSet<int>();
        while (text.StartsWith("#"))
        {
            int e = text.IndexOf('\n'); var l = e < 0 ? text : text.Substring(0, e); text = e < 0 ? "" : text.Substring(e + 1);
            int c = l.IndexOf(':'); if (c < 0) continue; var k = l.Substring(1, c - 1).Trim().ToLowerInvariant(); var v = l.Substring(c + 1); int n;
            if (k == "separator") { var q = v.Trim().ToLowerInvariant(); sep = q == "tab" ? '\t' : q == "comma" ? ',' : q == "semicolon" ? ';' : q == "pipe" ? '|' : q == "colon" ? ':' : q == "space" ? ' ' : v.Length > 0 ? v[0] : '\t'; }
            else if (k.EndsWith("column") && int.TryParse(v.Trim(), out n)) skip.Add(n - 1);
        }
        if (sep == '\0') sep = text.Contains("\t") ? '\t' : text.Contains(";") ? ';' : ',';
        var rows = new List<string[]>(); var row = new List<string>(); var sb = new StringBuilder(); bool quo = false, begin = true;
        Action field = () => { row.Add(sb.ToString()); sb.Clear(); begin = true; };
        Action line = () => { field(); var f = row.Where((x, i) => !skip.Contains(i)).Select(Clean).ToArray(); if (f.Any(x => x != "")) rows.Add(f); row.Clear(); };
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quo) { if (ch == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; } else quo = false; } else sb.Append(ch); }
            else if (ch == '"' && begin) { quo = true; begin = false; }
            else if (ch == sep) field(); else if (ch == '\n') line(); else { sb.Append(ch); begin = false; }
        }
        if (sb.Length > 0 || row.Count > 0) line();
        return rows;
    }
    // 0 не брать, 1 немецкий, 2 английский, 3 русский, 4 пример нем., 5 пример англ.
    public static int[] Guess(List<string[]> rows)
    {
        int n = rows.Max(r => r.Length); var o = new int[n]; var used = new HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            var v = rows.Take(300).Where(r => i < r.Length && r[i] != "").Select(r => r[i]).ToList(); if (v.Count == 0) continue;
            Func<Func<string, bool>, double> part = f => v.Count(f) / (double)v.Count;
            int g; bool lng = v.Average(x => x.Split(' ').Length) > 4;
            if (part(x => Regex.IsMatch(x, @"\p{IsCyrillic}")) > 0.5) g = lng && used.Contains(3) ? 0 : 3;
            else
            {
                bool de = part(x => Regex.IsMatch(x, @"[äöüßÄÖÜ]|^(der|die|das|ein|sich)\b|\b(ist|und|nicht|ich|der|die|das)\b")) > 0.25;
                g = lng ? (de ? 4 : 5) : de ? 1 : 2;
            }
            if (g != 0 && used.Add(g)) o[i] = g;
        }
        return o;
    }
    public static List<Card> Make(List<string[]> rows, int[] map)
    {
        return rows.Select(r =>
        {
            Func<int, string> g = k => { int i = Array.IndexOf(map, k); return i >= 0 && i < r.Length ? r[i] : ""; };
            return new Card { De = g(1), En = g(2), Ru = g(3), ExDe = g(4), ExEn = g(5) };
        }).ToList();
    }
}

class Dlg : Form
{
    protected TableLayoutPanel P = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Padding = new Padding(12), Location = new Point(0, 0) };
    protected Dlg(string title)
    {
        SuspendLayout(); AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = title; Font = new Font("Segoe UI", 9.5f); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; TopMost = true;
        StartPosition = FormStartPosition.CenterScreen; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Controls.Add(P);
    }
    protected void Row(string label, Control c) { P.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, MaximumSize = new Size(330, 0), Margin = new Padding(3, 6, 12, 6) }); P.Controls.Add(c); }
    protected void Wide(Control c) { P.Controls.Add(c); P.SetColumnSpan(c, 2); }
    protected static Button Btn(string t, EventHandler h) { var b = new Button { Text = t, AutoSize = true, Padding = new Padding(8, 3, 8, 3) }; b.Click += h; return b; }
}

class AddForm : Dlg
{
    readonly TextBox[] t = new TextBox[5]; readonly Label info = new Label { AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(3, 6, 3, 6) };
    public AddForm() : base("Добавить слово")
    {
        var n = new[] { "Немецкий", "Английский", "Русский", "Пример (нем.)", "Пример (англ.)" };
        for (int i = 0; i < 5; i++) { t[i] = new TextBox { Width = 320, Margin = new Padding(3, 5, 3, 5) }; Row(n[i], t[i]); }
        info.Text = "Впиши слово на любом языке и нажми «Перевести»: пустые поля заполнятся из интернета (MyMemory). Проверь перевод перед сохранением."; Wide(info);
        var f = new FlowLayoutPanel { AutoSize = true };
        Button tr = null; tr = Btn("Перевести", (s, e) => Fill(tr)); f.Controls.Add(tr);
        var ok = Btn("Сохранить", (s, e) => Save()); f.Controls.Add(ok); AcceptButton = ok; Wide(f); ResumeLayout(true);
    }
    void Save()
    {
        var c = new Card { De = t[0].Text.Trim(), En = t[1].Text.Trim(), Ru = t[2].Text.Trim(), ExDe = t[3].Text.Trim(), ExEn = t[4].Text.Trim() };
        if (c.De == "" && c.En == "") { info.Text = "Нужно немецкое или английское слово."; return; }
        try { if (Store.AddOwn(new[] { c }) == 0) { info.Text = "Такое слово уже есть в списке."; return; } } catch (Exception e) { info.Text = "Не сохранилось: " + e.Message; return; }
        foreach (var x in t) x.Clear(); t[0].Focus(); info.Text = "Сохранено. Можно вписать следующее.";
    }
    void Fill(Button b)
    {
        var codes = new[] { "de", "en", "ru" }; int from = Array.FindIndex(t, 0, 3, x => x.Text.Trim() != "");
        if (from < 0) { info.Text = "Сначала впиши слово в одно из трёх полей."; return; }
        var word = t[from].Text.Trim(); var need = Enumerable.Range(0, 3).Where(i => t[i].Text.Trim() == "").ToArray(); if (need.Length == 0) return;
        b.Enabled = false; info.Text = "Ищу перевод…";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var res = new Dictionary<int, string>(); string err = null;
            try { foreach (var i in need) res[i] = Net.Translate(word, codes[from], codes[i]); } catch (Exception e) { err = e.Message; }
            try { BeginInvoke((Action)(() => { b.Enabled = true; foreach (var r in res) if (t[r.Key].Text.Trim() == "") t[r.Key].Text = r.Value; info.Text = err != null ? "Перевод не получен: " + err : "Готово. Проверь перевод и артикль, потом сохрани."; })); } catch (InvalidOperationException) { }
        });
    }
}

// Слово, которого нет в наборе: ищем в трёх Викисловарях, а если там нет, берём машинный перевод
static class Dict
{
    static string Page(string site, string w)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "wiki"); Directory.CreateDirectory(dir);
        var f = Path.Combine(dir, Updater.Sha(Encoding.UTF8.GetBytes(site == "de" ? w : site + ":" + w)).Substring(0, 24) + ".txt"); if (File.Exists(f)) return File.ReadAllText(f);
        var t = Net.WikiText(Get("https://" + site + ".wiktionary.org/w/api.php?action=parse&prop=wikitext&format=json&formatversion=2&redirects=1&page=" + Uri.EscapeDataString(w))); if (t != "") File.WriteAllText(f, t, Encoding.UTF8); return t;
    }
    static string Get(string url)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = 9000; q.ReadWriteTimeout = 9000; q.UserAgent = "SlovaWidget/" + Updater.Current.ToString(3) + " (https://github.com/" + Updater.Repo + ")"; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
    }
    static string Section(string t, string head) { var m = Regex.Match(t, head, RegexOptions.Multiline); if (!m.Success) return ""; t = t.Substring(m.Index + m.Length); var e = Regex.Match(t, "^==[^=]", RegexOptions.Multiline); return e.Success ? t.Substring(0, e.Index) : t; }
    static string Clean(string s)
    {
        s = Regex.Replace(s, "<ref[^>]*/>|<ref[\\s\\S]*?</ref>|<!--[\\s\\S]*?-->", ""); for (int i = 0; i < 4; i++) s = Regex.Replace(s, "\\{\\{[^{}]*\\}\\}", "");
        s = Regex.Replace(s, "\\[\\[(?:[^\\]|]*\\|)?([^\\]|]*)\\]\\]", "$1"); s = Regex.Replace(s, "'{2,}|<[^>]+>", "").Replace("\u0301", "").Replace("&nbsp;", " "); return Regex.Replace(s, "\\s+", " ").Trim(' ', ',', ';');
    }
    static string Join(IEnumerable<string> a, int n) { return string.Join(", ", a.Select(Clean).Where(x => x != "" && x.Length < 60).Distinct(StringComparer.OrdinalIgnoreCase).Take(n)); }
    static string Cap(string s) { return s == "" ? s : char.ToUpper(s[0]) + s.Substring(1); }
    static string Low(string s) { return s == "" ? s : char.ToLower(s[0]) + s.Substring(1); }
    static Dictionary<string, object> R(string de, string en, string ru, string ex, string kind, string from) { return new Dictionary<string, object> { { "de", de }, { "en", en }, { "ru", ru }, { "exDe", ex }, { "exEn", "" }, { "src", kind }, { "from", from } }; }
    static string Machine(string w, string a, string b) { try { var t = Net.Translate(w, a, b); return t.Equals(w, StringComparison.OrdinalIgnoreCase) || t.Contains("MYMEMORY") ? "" : t.TrimEnd('.', '!'); } catch (Exception) { return ""; } }
    static string Gender(string sec) { var g = Regex.Match(sec, "\\|\\s*Genus(?: 1)?\\s*=\\s*([mfn])"); return g.Success ? g.Groups[1].Value == "m" ? "der " : g.Groups[1].Value == "f" ? "die " : "das " : ""; }

    static string DeSection(ref string w)
    {
        string form = "", fq = w; foreach (var q in new[] { w, Cap(w), Low(w) }.Distinct()) { var s = Section(Page("de", q), "^==[^=].*\\{\\{Sprache\\|Deutsch\\}\\}.*$"); if (s == "") continue; if (s.Contains("Übersetzungen") || form == "") { form = s; fq = q; } if (s.Contains("Übersetzungen")) break; }
        if (form != "") w = fq; return form;
    }
    public static Dictionary<string, object> German(string w, int deep = 0)
    {
        string q = Regex.Replace(w, "^(der|die|das|sich|ein|eine)\\s+", "", RegexOptions.IgnoreCase), s = DeSection(ref q); if (s == "") return null;
        var form = Regex.Match(s, "\\{\\{Grundformverweis[^|}]*\\|([^|}]+)"); if (form.Success && deep < 2 && !Regex.IsMatch(s, "Übersetzungen")) return German(form.Groups[1].Value.Trim(), deep + 1);
        Func<string, string> tr = l => Join(Regex.Matches(string.Join("\n", Regex.Matches(s, "\\{\\{" + l + "\\}\\}[^\\n]*").Cast<Match>().Select(x => x.Value)), "\\{\\{Üt?\\|" + l + "\\|([^|}]+)").Cast<Match>().Select(x => x.Groups[1].Value), 3);
        string en = tr("en"), ru = tr("ru"), kind = "wiki"; bool verb = s.Contains("{{Wortart|Verb|Deutsch}}"), noun = Regex.IsMatch(s, "\\{\\{Wortart\\|Substantiv\\|Deutsch");
        if (en == "") en = Machine(q, "de", "en"); if (ru == "") { ru = Machine(q, "de", "ru"); kind = "mix"; } if (ru == "" && en != "") ru = Machine(en.Split(',')[0], "en", "ru"); if (ru == "" && en == "") return null;
        if (verb && en != "") en = string.Join(", ", en.Split(',').Select(x => x.Trim()).Select(x => x.StartsWith("to ") ? x : "to " + x));
        var b = Regex.Match(s, "\\{\\{Beispiele\\}\\}[^\\n]*\\n((?:[:*].*\\n?)+)"); string ex = b.Success ? b.Groups[1].Value.Split('\n').Select(x => Regex.Replace(Clean(Regex.Replace(x, "^[:*]+\\s*", "")), "^\\[[^\\]]*\\]\\s*", "").Trim('„', '»', '«', ' ')).Select(x => Regex.Replace(x, "[“”].*$", "").Trim()).Where(x => x.Length > 12 && x.Length < 110).OrderBy(x => x.Length > 70 ? 1 : 0).FirstOrDefault() ?? "" : "";
        return R((noun ? Gender(s) : verb && Regex.IsMatch(w, "^sich ", RegexOptions.IgnoreCase) ? "sich " : "") + q, en, ru, ex, kind, w != q && deep == 0 ? "" : deep > 0 ? "form" : "");
    }
    public static Dictionary<string, object> English(string w, int deep = 0, bool asVerb = false)
    {
        string q = Regex.Replace(w, "^(to|the|an?)\\s+", "", RegexOptions.IgnoreCase), t = Page("en", q), s = Section(t, "^==English==\\s*$"); if (s == "" && q != Low(q)) { q = Low(q); s = Section(Page("en", q), "^==English==\\s*$"); } if (s == "") return null;
        asVerb |= Regex.IsMatch(w, "^to ", RegexOptions.IgnoreCase); bool sub = s.Contains("translation subpage") || s.Contains("see translation");
        if (sub) try { int at = s.IndexOf("translation subpage"), tp = s.IndexOf("{{trans-top"); var more = Section(Page("en", q + "/translations"), "^==English==\\s*$"); s = tp < 0 || at < tp ? s.Substring(0, Math.Max(0, at)) + "\n" + more + "\n" + s.Substring(Math.Max(0, at)) : s + "\n" + more; } catch (WebException) { }
        var form = Regex.Match(s, "\\{\\{(?:en-)?[a-z\\- ]*\\bof\\|(?:en\\|)?([^|}]+)"); if (form.Success && deep < 2 && !Regex.IsMatch(s, "\\{\\{tt?\\+?\\|")) return English(form.Groups[1].Value.Trim(), deep + 1, asVerb || Regex.IsMatch(form.Value, "past|participle|ing|third|verb"));
        int cut = s.IndexOf("{{trans-top"); if (asVerb) foreach (Match v in Regex.Matches(s, "^===+Verb===+", RegexOptions.Multiline)) { int c2 = s.IndexOf("{{trans-top", v.Index); if (c2 > 0) { cut = c2; break; } } string tt = cut < 0 ? s : s.Substring(cut);
        Func<string, List<Match>> all = l => Regex.Matches(tt, "\\{\\{tt?\\+?\\|" + l + "\\|([^|}]+)((?:\\|[^|}]*)*)\\}\\}").Cast<Match>().ToList();
        var de = all("de").FirstOrDefault(); string d = de == null ? "" : Clean(de.Groups[1].Value), g = de == null ? "" : de.Groups[2].Value, kind = "wiki"; if (Regex.IsMatch(g, "\\|m\\b")) d = "der " + d; else if (Regex.IsMatch(g, "\\|f\\b")) d = "die " + d; else if (Regex.IsMatch(g, "\\|n\\b")) d = "das " + d;
        string ru = Join(all("ru").Select(x => x.Groups[1].Value), 3); bool verb = asVerb || Regex.IsMatch(s, "^===+Verb===+", RegexOptions.Multiline) && !Regex.IsMatch(s.Substring(0, Math.Max(0, s.IndexOf("===Verb"))), "^===+(Noun|Adjective)===+", RegexOptions.Multiline);
        if (ru == "" && d == "") return null; if (ru == "") { ru = Machine(q, "en", "ru"); kind = "mix"; } if (d == "") d = Machine(q, "en", "de"); if (ru == "" && d == "") return null; return R(d, (verb ? "to " : "") + q, ru, "", kind, deep > 0 ? "form" : "");
    }
    // Английское слово целиком: произношение, значения с русскими переводами, синонимы. Строки вида «вид, табуляция, данные»
    public static string EnglishInfo(string w)
    {
        bool verb = w.StartsWith("to "); string q = Regex.Replace(w, "^(to|the|an?)\\s+", ""), s = Section(Page("en", q), "^==English==\\s*$");
        if (s == "" && q.Contains(" ")) { q = q.StartsWith("be ") ? q.Substring(3) : verb ? q.Split(' ')[0] : q; s = Section(Page("en", q), "^==English==\\s*$"); if (q == "be") return ""; }
        if (s == "") return ""; if (Regex.IsMatch(s, "translation subpage|see translation")) try { s += "\n" + Section(Page("en", q + "/translations"), "^==English==\\s*$"); } catch (WebException) { }
        return ParseEnglish(s, verb);
    }
    public static string ParseEnglish(string s, bool verb)
    {
        var o = new List<string>(); var ipa = new List<string[]>();
        foreach (Match m in Regex.Matches(s, "\\{\\{IPA\\|en\\|([^{}]*)\\}\\}")) { var p = m.Groups[1].Value.Split('|'); var t = p.FirstOrDefault(x => x.StartsWith("/")); var a = p.FirstOrDefault(x => Regex.IsMatch(x, "^aa?=")) ?? ""; if (t != null) ipa.Add(new[] { Regex.IsMatch(a, "\\b(RP|UK|SSB|SSBE|British)\\b") && Regex.IsMatch(a, "\\b(GA|GenAm|US|American)\\b") ? "" : Regex.IsMatch(a, "\\b(RP|UK|SSB|SSBE|British|England)\\b") ? "брит." : Regex.IsMatch(a, "\\b(GA|GenAm|US|American)\\b") ? "амер." : a == "" ? "" : "?", t }); }
        var uk = ipa.FirstOrDefault(x => x[0] == "брит."); var us = ipa.FirstOrDefault(x => x[0] == "амер."); var any = ipa.FirstOrDefault(x => x[0] == "") ?? ipa.FirstOrDefault(x => !x[1].Contains("t̪"));
        if (uk != null && us != null && uk[1] == us[1] || uk == null && us == null) { if (any != null) o.Add("ipa\t\t" + (uk ?? any)[1]); } else { if (uk != null) o.Add("ipa\tбрит.\t" + uk[1]); if (us != null) o.Add("ipa\tамер.\t" + us[1]); }
        string pos = "", gloss = null; var ru = new List<string[]>(); var syn = new List<string>(); var def = new List<string>();
        foreach (var l in s.Split('\n'))
        {
            var hd = Regex.Match(l, "^(===+)\\s*([^=]+?)\\s*===+\\s*$"); if (hd.Success) { if (Regex.IsMatch(hd.Groups[2].Value, "^(Noun|Verb|Adjective|Adverb|Preposition|Conjunction|Pronoun|Interjection|Phrase|Prepositional phrase|Determiner|Particle)$")) pos = hd.Groups[2].Value; gloss = null; continue; }
            var tt = Regex.Match(l, "^\\{\\{(?:trans-top|trans-top-also|trans-top-see)\\|(.*)\\}\\}\\s*$"); if (tt.Success) { gloss = Clean(Regex.Replace(tt.Groups[1].Value, "\\{\\{[a-z]+\\|en\\|([^{}|]*)[^{}]*\\}\\}", "$1").Split('|').FirstOrDefault(x => !Regex.IsMatch(x, "^[a-z0-9]+=")) ?? ""); continue; }
            if (l.StartsWith("{{trans-bottom")) { gloss = null; continue; }
            if (gloss != null && Regex.IsMatch(l, "^\\*\\s*Russian:")) { var t = Join(Regex.Matches(Regex.Replace(l, "\\[\\[(?:[^\\]|]*\\|)?([^\\]|]*)\\]\\]", "$1"), "\\{\\{tt?\\+?\\|ru\\|([^|}]+)").Cast<Match>().Select(x => x.Groups[1].Value), 3); if (t != "" && !ru.Any(x => x[0] == pos && x[2] == t)) ru.Add(new[] { pos, gloss.Length > 90 ? gloss.Substring(0, 88) + "…" : gloss, t }); continue; }
            var sy = Regex.Match(l, "\\{\\{syn(?:onyms)?\\|en\\|([^{}]*)\\}\\}"); if (sy.Success && (!verb || pos == "Verb")) syn.AddRange(sy.Groups[1].Value.Split('|').Where(x => x != "" && !x.Contains("=") && !x.Contains(":")).Select(x => Clean(x.Split('#')[0])).Where(x => x.Length > 1 && x.Length < 30));
            if (Regex.IsMatch(l, "^#\\s") && (!verb || pos == "Verb")) { var t = Clean(l.Substring(1)); if (t.Length > 8 && t.Length < 160) def.Add(t); }
        }
        // У глаголов сначала глагольные значения, и только если их нет, остальные
        var r = verb ? ru.Where(x => x[0] == "Verb").ToList() : ru.Where(x => x[0] != "Verb").ToList(); if (r.Count == 0) r = ru; foreach (var x in r.Take(8)) o.Add("ru\t" + string.Join("\t", x)); if (r.Count == 0) o.AddRange(def.Take(5).Select(x => "def\t" + x)); o.AddRange(syn.Distinct().Take(8).Select(x => "syn\t" + x));
        return string.Join("\n", o);
    }
    public static Dictionary<string, object> Russian(string w)
    {
        w = w.ToLowerInvariant(); string s = Page("ru", w); var b = Regex.Match(s, "(?:база|основа)\\s*=\\s*([а-яё-]+)"); if (b.Success && !s.Contains("перев-блок")) { w = b.Groups[1].Value; s = Page("ru", w); }
        Func<string, List<string>> tr = l => { var m = Regex.Match(s, "(?:^|\\|)\\s*" + l + "\\s*=([^\n]*?)(?=\n|\\|\\s*[a-z-]{2,}(?:\\.[a-z]+)?\\s*=)", RegexOptions.Multiline); return m.Success ? Regex.Matches(m.Groups[1].Value, "\\[\\[([^\\]|#]+)").Cast<Match>().Select(x => x.Groups[1].Value.Trim()).Where(x => x != "").ToList() : new List<string>(); };
        var de = tr("de"); if (de.Count == 0) de = Regex.Matches(s, "\\{\\{(?:t\\+?|перев|пер)\\|de\\|([^|}]+)").Cast<Match>().Select(x => x.Groups[1].Value.Trim()).ToList(); string en = Join(tr("en"), 2), d = de.FirstOrDefault() ?? "", ex = "", kind = "wiki"; if (s == "" && w.Contains(' ')) return null; if (d == "") { d = Machine(w, "ru", "de"); kind = "mix"; } if (d == "" && en == "") return null;
        if (d != "" && !d.Contains(' ')) try { var r = German(d); if (r != null) { ex = (string)r["exDe"]; d = (string)r["de"]; if (en == "") en = (string)r["en"]; string r1 = ((string)r["ru"]).Split(',')[0].Trim(); if (r1 != "" && (s == "" || r1 != w && w.Length > 3 && r1.Length > 3 && r1.Substring(0, 3) == w.Substring(0, 3) && !((string)r["ru"]).Split(',').Any(x => x.Trim() == w))) w = (string)r["ru"]; } } catch (WebException) { }
        if (en == "") { en = Machine(w, "ru", "en"); kind = "mix"; }
        return R(d, en, w, ex, kind, "");
    }
    static readonly Regex DeWords = new Regex("[äöüßÄÖÜ]|\\b(der|die|das|den|dem|ein|eine|einen|ich|du|er|sie|wir|ihr|ist|sind|nicht|und|mit|auf|für|zu|im|am|es|mich|dich|sich|was|wie|wo)\\b", RegexOptions.IgnoreCase);
    public static List<Dictionary<string, object>> Find(string w)
    {
        w = Regex.Replace(w, "\\s+", " ").Trim(' ', '.', ',', '?', '!'); var a = new List<Dictionary<string, object>>(); if (w.Length < 2 || w.Length > 200) return a; bool net = false;
        Action<Func<Dictionary<string, object>>> go = f => { try { var r = f(); if (r != null) a.Add(r); } catch (WebException) { net = true; } };
        if (Regex.IsMatch(w, "[а-яё]", RegexOptions.IgnoreCase)) { if (w.Split(' ').Length < 4) go(() => Russian(w)); if (a.Count == 0) { string d = Machine(w, "ru", "de"), e = Machine(w, "ru", "en"); if (d != "" || e != "") a.Add(R(d, e, w, "", "machine", "")); } }
        else
        {
            bool to = Regex.IsMatch(w, "^(to|the|an?) ", RegexOptions.IgnoreCase), art = Regex.IsMatch(w, "^(der|die|das|sich|ein|eine) ", RegexOptions.IgnoreCase);
            if (w.Split(' ').Length < 5) { if (!to) go(() => German(w)); if (!art) go(() => English(w)); }
            if (a.Count == 0 && w.Contains(' ')) { bool de = DeWords.IsMatch(w); string ru = Machine(w, de ? "de" : "en", "ru"), o = Machine(w, de ? "de" : "en", de ? "en" : "de"); if (ru != "" || o != "") a.Add(R(de ? w : o, de ? o : w, ru, "", "machine", "")); }
        }
        if (a.Count == 0 && net) throw new WebException(); return a;
    }
    // Опечатка: что похожее есть в словаре
    public static string[] Similar(string w)
    {
        try { var d = (object[])new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(Get("https://" + (Regex.IsMatch(w, "[а-яё]", RegexOptions.IgnoreCase) ? "ru" : "de") + ".wiktionary.org/w/api.php?action=opensearch&profile=fuzzy&limit=4&format=json&search=" + Uri.EscapeDataString(w))); return ((object[])d[1]).Cast<string>().Where(x => !x.Equals(w, StringComparison.OrdinalIgnoreCase)).Take(3).ToArray(); }
        catch (Exception) { } return new string[0];
    }
}

static class Net
{
    static string Plain(string s) { return Regex.Replace(s.ToLowerInvariant(), "[^\\p{L}\\d]+", " ").Trim(); }
    public static string Best(string w, string json)
    {
        string d = Parse(json);
        try
        {
            var o = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json); var m = ((object[])o["matches"]).Cast<Dictionary<string, object>>().ToList(); Func<Dictionary<string, object>, string, string> g = (x, k) => { object v; return x.TryGetValue(k, out v) && v != null ? WebUtility.HtmlDecode(v.ToString()).Trim() : ""; };
            var same = m.Where(x => Plain(g(x, "segment")) == Plain(w) && g(x, "translation") != "" && !g(x, "created-by").StartsWith("MT")).GroupBy(x => Plain(g(x, "translation"))).OrderByDescending(x => x.Count()).FirstOrDefault(); if (same != null && (same.Count() > 1 || Plain(w).Split(' ').Length > 1)) return g(same.First(), "translation");
            var mt = m.FirstOrDefault(x => g(x, "created-by").StartsWith("MT")); if (mt != null && g(mt, "translation") != "") return g(mt, "translation");
        }
        catch (Exception) { } return d;
    }
    public static string Parse(string json)
    {
        var st = Regex.Match(json, "\"responseStatus\"\\s*:\\s*\"?(\\d+)"); var m = Regex.Match(json, "\"translatedText\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        if (!st.Success || st.Groups[1].Value != "200" || !m.Success) throw new Exception("сервис перевода не ответил или на сегодня лимит, попробуй позже.");
        return WebUtility.HtmlDecode(Regex.Unescape(m.Groups[1].Value.Replace("\\/", "/"))).Trim();
    }
    // Страница слова из немецкого Викисловаря. Один раз скачанное лежит на диске.
    public static string Wiki(string w)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "wiki"); Directory.CreateDirectory(dir);
        var f = Path.Combine(dir, Updater.Sha(Encoding.UTF8.GetBytes(w)).Substring(0, 24) + ".txt"); if (File.Exists(f)) return File.ReadAllText(f);
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; string js;
        using (var c = new WebClient { Encoding = Encoding.UTF8 }) { c.Headers[HttpRequestHeader.UserAgent] = "SlovaWidget/" + Updater.Current.ToString(3) + " (https://github.com/" + Updater.Repo + ")"; js = c.DownloadString("https://de.wiktionary.org/w/api.php?action=parse&prop=wikitext&format=json&formatversion=2&redirects=1&page=" + Uri.EscapeDataString(w)); }
        var t = WikiText(js); if (t != "") File.WriteAllText(f, t, Encoding.UTF8); return t;
    }
    public static string WikiText(string js)
    {
        var d = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(js);
        return d.ContainsKey("parse") ? (string)((Dictionary<string, object>)d["parse"])["wikitext"] : "";
    }
    public static string Translate(string w, string a, string b)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var c = new WebClient { Encoding = Encoding.UTF8 }) return Best(w, c.DownloadString("https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(w) + "&langpair=" + a + "%7C" + b));
    }
}

class Release_ { public Version V; public string Url, Sha; public long Size; }

// Обновление из выпусков на GitHub: скачать, сверить контрольную сумму, подменить файл, перезапуститься.
static class Updater
{
    public const string Repo = "OlehBatozhskyi/slova-widget";
    public static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
    public static string Exe { get { return Application.ExecutablePath; } }
    public static string Sha(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
    public static Release_ Parse(string json)
    {
        var d = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json);
        var v = Version.Parse(((string)d["tag_name"]).TrimStart('v')); v = new Version(v.Major, v.Minor, Math.Max(0, v.Build), 0);
        foreach (Dictionary<string, object> a in (object[])d["assets"])
        {
            if ((string)a["name"] != "Slova.exe") continue;
            object g; var dg = a.TryGetValue("digest", out g) ? g as string : null; var url = (string)a["browser_download_url"];
            if (dg == null || !dg.StartsWith("sha256:") || !url.StartsWith("https://github.com/" + Repo + "/")) break;
            return new Release_ { V = v, Url = url, Sha = dg.Substring(7).ToLowerInvariant(), Size = Convert.ToInt64(a["size"]) };
        }
        throw new Exception("в выпуске нет подходящего файла.");
    }
    static WebClient Client() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var c = new WebClient { Encoding = Encoding.UTF8 }; c.Headers[HttpRequestHeader.UserAgent] = "SlovaWidget"; return c; }
    // true, если новая версия уже лежит на месте старой и нужен перезапуск
    public static bool Fetch()
    {
        Release_ r; using (var c = Client()) r = Parse(c.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest"));
        if (r.V <= Current) return false;
        byte[] b; using (var c = Client()) b = c.DownloadData(r.Url);
        if (b.LongLength != r.Size || Sha(b) != r.Sha) throw new Exception("файл скачался с ошибкой, попробую позже.");
        Swap(Exe, b); return true;
    }
    public static void Swap(string exe, byte[] b)
    {
        string fresh = exe + ".new", old = exe + ".old";
        File.WriteAllBytes(fresh, b); if (File.Exists(old)) File.Delete(old);
        File.Move(exe, old);
        try { File.Move(fresh, exe); } catch { File.Move(old, exe); throw; }
    }
    public static void Log(string t) { try { File.WriteAllText(Path.Combine(Store.Dir, "update.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  версия " + Current.ToString(3) + ": " + t + "\r\n"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static void Clean() { try { File.Delete(Exe + ".old"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}

class ImportForm : Dlg
{
    public ImportForm(List<string[]> rows) : base("Импорт из Anki")
    {
        var g = Anki.Guess(rows); var cb = new ComboBox[g.Length];
        Wide(new Label { AutoSize = true, MaximumSize = new Size(560, 0), Text = "Карточек в файле: " + rows.Count + ". Проверь, где какой язык:", Margin = new Padding(3, 3, 3, 8) });
        for (int i = 0; i < g.Length; i++)
        {
            cb[i] = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
            cb[i].Items.AddRange(new object[] { "Не брать", "Немецкий", "Английский", "Русский", "Пример (нем.)", "Пример (англ.)" }); cb[i].SelectedIndex = g[i];
            var ex = rows.Where(r => i < r.Length && r[i] != "").Take(2).Select(r => r[i].Length > 60 ? r[i].Substring(0, 60) + "…" : r[i]).ToArray();
            Row(ex.Length == 0 ? "(пусто)" : string.Join("\n", ex), cb[i]);
        }
        var info = new Label { AutoSize = true, MaximumSize = new Size(560, 0) }; Wide(info);
        Wide(Btn("Импортировать", (s, e) =>
        {
            var map = cb.Select(x => x.SelectedIndex).ToArray();
            if (!map.Contains(1) && !map.Contains(2)) { info.Text = "Укажи, где немецкое или английское слово."; return; }
            if (map.Where(x => x > 0).GroupBy(x => x).Any(q => q.Count() > 1)) { info.Text = "Один и тот же язык выбран дважды."; return; }
            try { int n = Store.AddOwn(Anki.Make(rows, map)); MessageBox.Show(this, "Добавлено: " + n + ". Повторы пропущены.", "Слова"); Close(); } catch (Exception x) { info.Text = "Не сохранилось: " + x.Message; }
        }));
        ResumeLayout(true);
    }
}

// Окно с карточками и упражнениями. Внутри страница index.html, данные ей отдаёт эта часть.
class Study : Form
{
    readonly App app; readonly Microsoft.Web.WebView2.WinForms.WebView2 web = new Microsoft.Web.WebView2.WinForms.WebView2(); bool ready;
    public static readonly System.Web.Script.Serialization.JavaScriptSerializer J = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    public Study(App a)
    {
        app = a; Text = "Слова"; AutoScaleMode = AutoScaleMode.None; float k = Mon.ScaleAtCursor(); var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size((int)Math.Min(900 * k, wa.Width * 0.95), (int)Math.Min(760 * k, wa.Height * 0.95)); MinimumSize = new Size((int)(460 * k), (int)(480 * k));
        StartPosition = FormStartPosition.Manual; Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
        BackColor = app.Light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32);
        web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web); Load += (s, e) => { Look(false); Start(); };
        FormClosing += (s, e) => { if (ready && !closing) { closing = true; e.Cancel = true; if (Quick || Hidden_ || WindowState == FormWindowState.Minimized || !app.Shrink(this, () => { Hide(); Flush(); })) { Hide(); Flush(); } } };
    }
    bool closing, painted; public bool Quick, Hidden_; public Action Painted; public bool Painted_ { get { return painted; } }
    // Невидимое, но уже нарисованное окно: Windows держит его готовым, на экран не выводит
    public void Cloak(bool on)
    {
        int v = on ? 1 : 0, still = 1; Hidden_ = on; Native.DwmSetWindowAttribute(Handle, 3, ref still, 4); Native.DwmSetWindowAttribute(Handle, 13, ref v, 4);
        if (!on) { shotAt = DateTime.UtcNow; Post(new Dictionary<string, object> { { "t", "in" } }); }
    }
    // Перенос на экран с другим масштабом: берём размер, который предлагает Windows
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)
        {   // заголовок Windows убираем, стекло доходит до самого верха; края и тень остаются системными
            var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT)); int top = r.T; base.WndProc(ref m);
            r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT)); r.T = top;
            if (Native.IsZoomed(Handle)) { uint d = Native.GetDpiForWindow(Handle); r.T += Native.GetSystemMetricsForDpi(33, d) + Native.GetSystemMetricsForDpi(92, d); }
            Marshal.StructureToPtr(r, m.LParam, false); m.Result = IntPtr.Zero; return;
        }
        if (m.Msg == 0x5) { base.WndProc(ref m); Post(new Dictionary<string, object> { { "t", "win" }, { "max", Native.IsZoomed(Handle) } }); if (ready && shot != null) { Post(Place()); if (!Screen.FromRectangle(Bounds).Bounds.Equals(seen)) Look(true); } return; }
        if (m.Msg == 0x2E0)
        {
            float k = (short)((long)m.WParam & 0xFFFF) / 96f; var q = ((Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT))).ToRect();
            MinimumSize = new Size((int)(460 * k), (int)(480 * k)); Native.SetWindowPos(Handle, IntPtr.Zero, q.X, q.Y, q.Width, q.Height, 0x4 | 0x10); m.Result = IntPtr.Zero; return;
        }
        base.WndProc(ref m);
    }
    // Перед закрытием забираем у страницы последние ответы
    async void Flush() { try { await web.CoreWebView2.ExecuteScriptAsync("st&&flush()"); await System.Threading.Tasks.Task.Delay(150); } catch (Exception) { } Close(); }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x4 | 0x10 | 0x20); int dark = app.Light ? 0 : 1, bg = ColorTranslator.ToWin32(BackColor);
        try { Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4); Native.DwmSetWindowAttribute(Handle, 35, ref bg, 4); } catch (DllNotFoundException) { }
    }
    async void Start()
    {
        try
        {
            await web.EnsureCoreWebView2Async(await Web.Env()); var c = web.CoreWebView2;
            Web.Lock(c); c.Settings.IsNonClientRegionSupportEnabled = true; c.Settings.IsZoomControlEnabled = false;
            c.WebMessageReceived += (s, e) => { try { Got((Dictionary<string, object>)J.DeserializeObject(e.WebMessageAsJson)); } catch (Exception x) { Toast("Ошибка: " + x.Message); } };
            c.NavigateToString(Web.Page());
        }
        catch (Exception x)
        {
            Controls.Clear(); Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = app.Light ? Color.Black : Color.White, Font = new Font("Segoe UI", 11), Text = "Окно не открылось: нужен компонент Microsoft Edge WebView2.\nОбычно он уже есть в Windows 11.\n\n" + x.Message });
        }
    }
    void Post(object o) { if (ready && !IsDisposed) web.CoreWebView2.PostWebMessageAsJson(J.Serialize(o)); }
    public void Toast(string t) { Post(new Dictionary<string, object> { { "t", "toast" }, { "text", t } }); }
    // Стекло показывает то, что на самом деле лежит за окном: живые обои, другие программы.
    // На время снимка окно прячется только от захвата экрана, на самом экране оно не мигает.
    Rectangle seen; DateTime shotAt; bool shooting; string shot;
    async void Look(bool hide)
    {
        if (shooting || IsDisposed || WindowState == FormWindowState.Minimized) return; shooting = true; Bitmap b = null; var m = Screen.FromRectangle(Bounds).Bounds;
        try
        {
            if (!hide || Native.SetWindowDisplayAffinity(Handle, 0x11))
                try
                {
                    if (hide) { Native.DwmFlush(); Native.DwmFlush(); }
                    b = new Bitmap(m.Width, m.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(b)) g.CopyFromScreen(m.Location, Point.Empty, m.Size);
                }
                finally { if (hide) Native.SetWindowDisplayAffinity(Handle, 0); }
        }
        catch (Exception) { if (b != null) { b.Dispose(); b = null; } }
        shotAt = DateTime.UtcNow;
        if (b != null)
        {
            var src = await System.Threading.Tasks.Task.Run(() =>
            {
                double k = Math.Min(1, 1920.0 / b.Width);
                using (b) using (var q = new Bitmap((int)(b.Width * k), (int)(b.Height * k), System.Drawing.Imaging.PixelFormat.Format24bppRgb)) using (var o = new MemoryStream())
                { using (var g = Graphics.FromImage(q)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b, 0, 0, q.Width, q.Height); } q.Save(o, System.Drawing.Imaging.ImageFormat.Jpeg); return "data:image/jpeg;base64," + Convert.ToBase64String(o.ToArray()); }
            });
            seen = m; shot = src; SendLook();
        }
        shooting = false;
    }
    Dictionary<string, object> Place()
    {
        var o = PointToScreen(Point.Empty); return new Dictionary<string, object> { { "t", "pos" }, { "x", o.X - seen.X }, { "y", o.Y - seen.Y }, { "w", seen.Width }, { "h", seen.Height }, { "cw", ClientSize.Width }, { "s", Native.GetDpiForWindow(Handle) / 96.0 } };
    }
    void SendLook() { if (!ready || shot == null) return; var o = Place(); o["t"] = "wall"; o["src"] = shot; Post(o); }
    protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (!Hidden_ && !closing && (DateTime.UtcNow - shotAt).TotalSeconds > 1.5) Look(true); }
    protected override void OnMove(EventArgs e) { base.OnMove(e); if (ready && shot != null && WindowState != FormWindowState.Minimized) Post(Place()); }
    protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); Look(true); }
    static string Accent(bool light)
    {
        // Акцентный цвет Windows, осветлённый или затемнённый под тему
        try
        {
            int v = Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", unchecked((int)0xFFD47800)) ?? unchecked((int)0xFFD47800));
            double r = v & 255, g = (v >> 8) & 255, b = (v >> 16) & 255; double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255;
            if (!light && lum < 0.62) { double t = (0.62 - lum) / (1 - lum); r += (255 - r) * t; g += (255 - g) * t; b += (255 - b) * t; }
            if (light && lum > 0.42) { double t = 0.42 / lum; r *= t; g *= t; b *= t; }
            return "#" + ((int)r).ToString("x2") + ((int)g).ToString("x2") + ((int)b).ToString("x2");
        }
        catch (Exception) { return light ? "#005fb8" : "#60cdff"; }
    }
    public void Theme()
    {
        int dark = app.Light ? 0 : 1; BackColor = app.Light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32); int bg = ColorTranslator.ToWin32(BackColor); web.DefaultBackgroundColor = BackColor;
        try { Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4); Native.DwmSetWindowAttribute(Handle, 35, ref bg, 4); } catch (DllNotFoundException) { }
        Post(new Dictionary<string, object> { { "t", "theme" }, { "light", app.Light } });
    }
    public void State(Dictionary<string, object> moved) { Post(Build(app, moved)); }
    public static Dictionary<string, object> Build(App app, Dictionary<string, object> moved)
    {
        Store.ReloadIfChanged(); object study; try { study = J.DeserializeObject(Store.ReadStudy()); } catch (ArgumentException) { study = new Dictionary<string, object>(); }
        return new Dictionary<string, object> { { "t", "state" }, { "study", study }, { "set", Store.Options }, { "mons", app.Monitors() }, { "version", Updater.Current.ToString(3) }, { "hz", Mon.All().Select(m => Pulse.Hz(m.Dev)).ToArray() }, { "fps", new[] { Math.Round(Pulse.Fps), Pulse.Cards } }, { "autostart", app.AutoRun }, { "light", app.Light }, { "accent", Accent(app.Light) }, { "moved", moved },
            { "cards", Store.Cards.Select(c => new Dictionary<string, object> { { "key", c.Key }, { "de", c.De }, { "en", c.En }, { "ru", c.Ru }, { "exDe", c.ExDe }, { "exEn", c.ExEn }, { "lvl", c.Level }, { "lvlEn", c.LevelEn }, { "kind", c.Kind }, { "fam", c.Family }, { "note", c.Note }, { "own", c.Own }, { "known", c.Known }, { "active", c.Active } }).ToArray() } };
    }
    public static void Learned(Dictionary<string, object> m)
    {
        var k = m.ContainsKey("key") ? m["key"] as string : null; var card = Store.Cards.FirstOrDefault(c => c.Key == k);
        switch ((string)m["cmd"])
        {
            case "study": Store.WriteStudy((string)m["data"]); break;
            case "copy": try { Clipboard.SetDataObject((string)m["text"], true, 5, 60); } catch (ExternalException) { } break;
            case "active": if (card != null && !card.Known) { card.Active = true; Store.SaveProgress(); } break;
            case "known": if (card != null && card.Known != (bool)m["on"]) Store.ToggleKnown(card); break;
        }
    }
    void Got(Dictionary<string, object> m)
    {
        Func<string, string> S = k => { object v; return m.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }; Func<string, bool> B = k => { object v; return m.TryGetValue(k, out v) && v is bool && (bool)v; };
        switch (S("cmd"))
        {
            case "ready": ready = true; var first = Build(app, null); first["grow"] = Hidden_; first["hello"] = Store.Get("hello", "1") == "0"; Post(first); SendLook(); break;
            case "dpr": web.ZoomFactor *= Native.GetDpiForWindow(Handle) / 96.0 / Convert.ToDouble(m["v"]); break;
            case "hello": Store.Set("hello", "1"); break;
            case "tour": BeginInvoke((Action)app.Tour); break;
            case "min": WindowState = FormWindowState.Minimized; break;
            case "max": WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; break;
            case "close": BeginInvoke((Action)Close); break;
            case "study": case "active": case "known": case "copy": Learned(m); break;
            case "shortcut": Toast(Shortcut.Make() ? "Ярлык «Слова» на рабочем столе" : "Ярлык создать не удалось"); break;
            case "set": app.SetOpt(S("key"), S("val")); break;
            case "reset": Store.ResetKnown(); app.Refresh_(); State(null); break;
            case "wiki": Web.Wiki(m, this, Post); break;
            case "trex": Web.Example(m, this, Post); break;
            case "shown": painted = true; if (Painted != null) Painted(); break;
            case "import": BeginInvoke((Action)app.Import); break;
            case "update": Toast("Проверяю…"); app.CheckUpdate(true); break;
            case "folder": Process.Start("explorer.exe", "\"" + Store.Dir + "\""); break;
            case "card":
                var old = S("old"); var now = B("del") ? null : new Card { De = S("de"), En = S("en"), Ru = S("ru"), ExDe = S("exDe"), ExEn = S("exEn") };
                if (now != null) now = Card.Parse(now.ToLine());
                bool ok = old == "" ? now != null && Store.AddOwn(new[] { now }) == 1 : Store.Replace(old, now);
                State(ok && old != "" && now != null ? new Dictionary<string, object> { { "from", old }, { "to", now.Key } } : null); app.Refresh_();
                Toast(!ok ? "Такое слово уже есть в списке." : now == null ? "Удалено" : "Сохранено"); break;
            case "lookup":
                string lw = S("word"); ThreadPool.QueueUserWorkItem(_ =>
                {
                    var o = new Dictionary<string, object> { { "t", "look" }, { "word", lw } }; try { var a = Dict.Find(lw); o["a"] = a; if (a.Count == 0) o["alt"] = Dict.Similar(lw); } catch (Exception) { o["err"] = "net"; }
                    try { BeginInvoke((Action)(() => Post(o))); } catch (InvalidOperationException) { }
                }); break;
            case "translate":
                string w = S("word"), from = S("from"); var need = S("need").Split(',');
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var o = new Dictionary<string, object> { { "t", "tr" } }; try { foreach (var n in need) o[n] = Net.Translate(w, from, n); } catch (Exception x) { o["err"] = x.Message; }
                    try { BeginInvoke((Action)(() => Post(o))); } catch (InvalidOperationException) { }
                }); break;
        }
    }
}

// Ярлык на рабочем столе: открывает большое окно
static class Shortcut
{
    public static bool Make()
    {
        try
        {
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); string tmp = Path.Combine(dir, "Slova.lnk"), end = Path.Combine(dir, "Слова.lnk"); var t = Type.GetTypeFromProgID("WScript.Shell"); var sh = Activator.CreateInstance(t);
            var l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { tmp }); Action<string, object> set = (n, v) => l.GetType().InvokeMember(n, BindingFlags.SetProperty, null, l, new[] { v });
            set("TargetPath", Updater.Exe); set("Arguments", "--open"); set("WorkingDirectory", Path.GetDirectoryName(Updater.Exe)); set("IconLocation", Updater.Exe + ",0"); set("Description", "Slova"); l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
            if (File.Exists(end)) File.Delete(end); File.Move(tmp, end); SHChangeNotify(0x8000000, 0, IntPtr.Zero, IntPtr.Zero); return true; // имя кириллицей ставим отдельно: сам WScript её портит
        }
        catch (Exception) { return false; }
    }
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);
}

static class Web
{
    static System.Threading.Tasks.Task<Microsoft.Web.WebView2.Core.CoreWebView2Environment> env;
    public static System.Threading.Tasks.Task<Microsoft.Web.WebView2.Core.CoreWebView2Environment> Env()
    {
        if (env == null || env.IsFaulted) { Libs.Loader(); env = Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "web"), new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion")); }
        return env;
    }
    public static void Lock(Microsoft.Web.WebView2.Core.CoreWebView2 c)
    {
        c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.AreDevToolsEnabled = false; c.Settings.IsStatusBarEnabled = false; c.Settings.IsGeneralAutofillEnabled = false; c.Settings.AreBrowserAcceleratorKeysEnabled = false;
        bool first = true; c.NavigationStarting += (s, e) => { if (!first) e.Cancel = true; first = false; }; c.NewWindowRequested += (s, e) => e.Handled = true;
    }
    public static string Text(string n) { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
    // Страница просит статью: ищем в фоне и отвечаем ей же
    public static void Wiki(Dictionary<string, object> m, Control c, Action<object> post)
    {
        var w = m["word"] as string; if (string.IsNullOrEmpty(w) || w.Length > 80) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var o = new Dictionary<string, object> { { "t", "wiki" }, { "word", w } }; try { var t = w.StartsWith("en:") ? Dict.EnglishInfo(w.Substring(3)) : Net.Wiki(w); if (t == "") o["err"] = "none"; else o["text"] = t; } catch (Exception) { o["err"] = "net"; }
            try { c.BeginInvoke((Action)(() => post(o))); } catch (InvalidOperationException) { }
        });
    }
    // Перевод примера из своих слов
    public static void Example(Dictionary<string, object> m, Control c, Action<object> post)
    {
        string w = m["text"] as string, from = (string)m["from"] == "en" ? "en" : "de"; if (string.IsNullOrEmpty(w) || w.Length > 400) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var o = new Dictionary<string, object> { { "t", "trex" }, { "word", w } }; try { o["text"] = Net.Translate(w, from, "ru"); } catch (Exception) { }
            try { c.BeginInvoke((Action)(() => post(o))); } catch (InvalidOperationException) { }
        });
    }
    public static string Page() { return Text("index.html").Replace("/*INFO*/\"\"", Study.J.Serialize(Text("info.txt").Replace("\r", ""))).Replace("/*SENT*/\"\"", Study.J.Serialize(Text("sent.txt").Replace("\r", ""))).Replace("/*EXA*/\"\"", Study.J.Serialize(Text("ex.txt").Replace("\r", ""))); }
    // Страница стеклянных карточек берёт правила повторения из большого окна, чтобы они были одни и те же
    public static string GlassPage()
    {
        var h = Page(); int a = h.IndexOf("/*CORE*/") + 8, b = h.IndexOf("/*END*/"); return Text("glass.html").Replace("/*SHARED*/", h.Substring(a, b - a));
    }
}

// Пример для слова на панели: по возможности с другим словом, которое уже попадалось и помнится плохо. Те же правила, что на странице
static class Smart
{
    class S { public string T, R; public int[] W; }
    static Dictionary<string, string> toRu, toEn;
    // Английское предложение с тем же смыслом
    public static string Twin(Card c, string de)
    {
        if (de == "" || de == c.ExDe) return c.ExEn; try { if (by == null) Load(); string r, e; return toRu.TryGetValue(de, out r) && toEn.TryGetValue(r, out e) ? e : ""; } catch (Exception) { return ""; }
    }
    static Dictionary<string, List<S>> by; static string[] keys; static Dictionary<string, object> rec; static DateTime stamp; static readonly Dictionary<string, int> seen = new Dictionary<string, int>(); static int tick;
    static void Load()
    {
        by = new Dictionary<string, List<S>>(); toRu = new Dictionary<string, string>(); toEn = new Dictionary<string, string>(); var L = Web.Text("sent.txt").Replace("\r", "").Split('\n'); keys = L[0].Split('\t');
        foreach (var l in L.Skip(1)) { var p = l.Split('|'); if (p.Length != 4) continue; if (p[0] == "de") toRu[p[1]] = p[2]; else if (!toEn.ContainsKey(p[2])) toEn[p[2]] = p[1]; var s = new S { T = p[1], W = p[3].Split(';').Select(x => int.Parse(x.Split(':')[0])).ToArray() }; foreach (var i in s.W) { List<S> q; string k = p[0] + keys[i]; if (!by.TryGetValue(k, out q)) by[k] = q = new List<S>(); q.Add(s); } }
    }
    static void Study_()
    {
        var f = new FileInfo(Store.StudyFile); if (!f.Exists) { rec = null; return; } if (rec != null && f.LastWriteTimeUtc == stamp) return; stamp = f.LastWriteTimeUtc;
        var d = Study.J.DeserializeObject(Store.ReadStudy()) as Dictionary<string, object>; object r; rec = d != null && d.TryGetValue("rec", out r) ? r as Dictionary<string, object> : null;
    }
    public static double Weak(Dictionary<string, object> r)
    {
        Func<string, double> n = k => { object v; return r.TryGetValue(k, out v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : 0; };
        if (n("r") == 0 || n("i") >= 21 && n("s") >= 0) return 0; double w = n("s") == 0 ? 2.5 : n("s") < 0 ? 3 : n("s") == 1 ? 1.2 : 0; w += Math.Min(n("l"), 4) * 0.7; if (n("e") < 2.35) w += 0.6; if (n("i") >= 8) w *= 0.5; return w >= 0.7 ? w : 0;
    }
    public static string Pick(Card c, string lang, string own)
    {
        try
        {
            if (by == null) Load(); Study_(); List<S> q; if (rec == null || !by.TryGetValue(lang + c.Key, out q)) return own; string best = own; double top = 0; tick++;
            foreach (var s in q)
            {
                if (s.T.Length > 64) continue; double v = 0; foreach (var i in s.W) { object r; if (keys[i] != c.Key && rec.TryGetValue(keys[i] + "#" + lang, out r) && r is Dictionary<string, object>) v += Weak((Dictionary<string, object>)r); }
                int t; if (v > 0 && seen.TryGetValue(s.T, out t)) v -= 1.6 / (1 + (tick - t) / 12.0); if (v > top) { top = v; best = s.T; }
            }
            if (top > 0) seen[best] = tick; return best;
        }
        catch (Exception) { return own; }
    }
}

// ---- датчики: нагрузка и температуры ----
// Видеокарта: драйвер NVIDIA (nvml) или сама Windows, как в диспетчере задач. Диски: Windows. Температуру процессора Windows без драйвера не отдаёт,
// поэтому она берётся у программы, которая уже запущена: HWiNFO, MSI Afterburner, Core Temp или LibreHardwareMonitor
static class Hw
{
    public class Row { public string Group, Label, Unit; public double V; }
    public static volatile Dictionary<string, object> Now; public static volatile int Stamp; static volatile bool want, fast; static readonly AutoResetEvent go = new AutoResetEvent(false); static Thread th;
    static readonly Dictionary<string, double> max = new Dictionary<string, double>(); static readonly Dictionary<string, List<double[]>> hist = new Dictionary<string, List<double[]>>();
    public static void Want(bool on, bool often) { bool wake = on && !want || often && !fast; want = on; fast = often; if (on && th == null) { th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; th.Start(); } if (wake) go.Set(); }
    static void Loop() { while (true) { if (!want) { go.WaitOne(); continue; } try { Now = Read(); Stamp++; } catch (Exception) { } go.WaitOne(fast ? 1000 : 2000); } }
    public static double? Num(Dictionary<string, object> d, string g, string k) { object o, v; if (d == null || !d.TryGetValue(g, out o) || !((Dictionary<string, object>)o).TryGetValue(k, out v) || v == null) return null; return Convert.ToDouble(v); }

    // -- счётчики Windows
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string s, IntPtr u, out IntPtr q);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr q, string p, IntPtr u, out IntPtr c);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr c, uint f, ref int size, ref int n, IntPtr b);
    static IntPtr qry, cLoad, cFreq, cPerf, cGpu, cMem; static bool pdh;
    static IntPtr Add(string p) { IntPtr c; return PdhAddEnglishCounter(qry, p, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero; }
    static List<KeyValuePair<string, double>> Arr(IntPtr c)
    {
        var l = new List<KeyValuePair<string, double>>(); if (c == IntPtr.Zero) return l; int size = 0, n = 0; PdhGetFormattedCounterArray(c, 0x8200, ref size, ref n, IntPtr.Zero); if (size <= 0) return l;
        var b = Marshal.AllocHGlobal(size); try { if (PdhGetFormattedCounterArray(c, 0x8200, ref size, ref n, b) == 0) for (int i = 0; i < n; i++) { var p = b + i * 24; if (Marshal.ReadInt32(p, 8) > 1) continue; l.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)), BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, 16)))); } } finally { Marshal.FreeHGlobal(b); } return l;
    }
    [StructLayout(LayoutKind.Sequential)] struct MEM { public int len, load; public ulong total, avail, a, b, c, d, e; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);

    // -- NVIDIA
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int s, out uint t);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, uint[] u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, ulong[] m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetFanSpeed(IntPtr d, out uint p);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr d, int type, out uint mhz);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetName(IntPtr d, StringBuilder s, uint n);
    static int nv; static IntPtr card; // 0 не пробовали, 1 есть, 2 нет
    static bool Nvidia(Dictionary<string, object> g)
    {
        try
        {
            if (nv == 0) nv = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out card) == 0 ? 1 : 2; if (nv != 1) return false;
            uint u; var a = new uint[2]; var m = new ulong[3]; var s = new StringBuilder(96); if (nvmlDeviceGetTemperature(card, 0, out u) != 0) { nv = 0; return false; } g["temp"] = (double)u;
            if (nvmlDeviceGetName(card, s, 96) == 0) g["name"] = s.ToString().Replace("NVIDIA ", ""); if (nvmlDeviceGetUtilizationRates(card, a) == 0) g["load"] = (double)a[0]; if (nvmlDeviceGetMemoryInfo(card, m) == 0) { g["mem"] = m[2] / 1073741824.0; g["memTotal"] = m[0] / 1073741824.0; }
            if (nvmlDeviceGetPowerUsage(card, out u) == 0) g["power"] = u / 1000.0; if (nvmlDeviceGetFanSpeed(card, out u) == 0) g["fan"] = u + " %"; if (nvmlDeviceGetClockInfo(card, 0, out u) == 0) g["clock"] = u / 1000.0; return true;
        }
        catch (DllNotFoundException) { nv = 2; } catch (EntryPointNotFoundException) { nv = 2; } return false;
    }

    // -- любая видеокарта: то же, что показывает диспетчер задач
    [StructLayout(LayoutKind.Sequential)] struct ENUM { public uint n; public IntPtr p; }
    [StructLayout(LayoutKind.Sequential)] struct ASK { public uint a, type; public IntPtr p; public uint size; }
    [StructLayout(LayoutKind.Sequential)] struct CLOSE { public uint a; }
    [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref ENUM e);
    [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref ASK q);
    [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref CLOSE c);
    static uint adp; static string luid, adpName; static double adpMem; static bool looked;
    static byte[] Ask(uint a, uint type, int size) { var b = Marshal.AllocHGlobal(size); try { for (int i = 0; i < size; i++) Marshal.WriteByte(b, i, 0); var q = new ASK { a = a, type = type, p = b, size = (uint)size }; if (D3DKMTQueryAdapterInfo(ref q) != 0) return null; var r = new byte[size]; Marshal.Copy(b, r, 0, size); return r; } finally { Marshal.FreeHGlobal(b); } }
    static void Find()
    {
        looked = true; var e = new ENUM { n = 32, p = Marshal.AllocHGlobal(32 * 20) };
        try
        {
            if (D3DKMTEnumAdapters2(ref e) != 0) return;
            for (int i = 0; i < e.n; i++)
            {
                uint a = (uint)Marshal.ReadInt32(e.p, i * 20); var t = Ask(a, 15, 4); var seg = Ask(a, 3, 24); double m = seg == null ? 0 : BitConverter.ToUInt64(seg, 0) / 1073741824.0; bool soft = t != null && (t[0] & 4) != 0;
                if (soft || adp != 0 && m <= adpMem) { var c = new CLOSE { a = a }; D3DKMTCloseAdapter(ref c); continue; }
                adp = a; adpMem = m; luid = "luid_0x" + Marshal.ReadInt32(e.p, i * 20 + 8).ToString("X8") + "_0x" + Marshal.ReadInt32(e.p, i * 20 + 4).ToString("X8"); var nm = Ask(a, 8, 2080); adpName = nm == null ? "" : Encoding.Unicode.GetString(nm, 0, 520).Split('\0')[0];
            }
        }
        finally { Marshal.FreeHGlobal(e.p); }
    }
    static void AnyGpu(Dictionary<string, object> g)
    {
        if (!looked) Find(); if (adp == 0) return; g["name"] = adpName; var p = Ask(adp, 62, 64);
        if (p != null) { uint t = BitConverter.ToUInt32(p, 56), f = BitConverter.ToUInt32(p, 48); if (t > 0 && t < 2000) g["temp"] = t / 10.0; if (f > 0) g["fan"] = f + " об/мин"; }
        if (cGpu == IntPtr.Zero && pdh) { cGpu = Add("\\GPU Engine(*engtype_3D)\\Utilization Percentage"); cMem = Add("\\GPU Adapter Memory(*)\\Dedicated Usage"); return; }
        Func<string, bool> mine = n => n.IndexOf(luid, StringComparison.OrdinalIgnoreCase) >= 0; g["load"] = Math.Min(100, Arr(cGpu).Where(x => mine(x.Key)).Sum(x => x.Value)); var u = Arr(cMem).Where(x => mine(x.Key)).Sum(x => x.Value) / 1073741824.0; if (adpMem > 0) { g["mem"] = u; g["memTotal"] = adpMem; }
    }

    // -- диски
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint a, uint sh, IntPtr s, uint c, uint f, IntPtr t);
    [DllImport("kernel32.dll")] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint code, int[] i, int il, byte[] o, int ol, out int r, IntPtr v);
    static object[] disks = new object[0]; static DateTime diskAt;
    static object[] Disks()
    {
        if (DateTime.UtcNow - diskAt < TimeSpan.FromSeconds(10)) return disks; diskAt = DateTime.UtcNow; var l = new List<object>();
        for (int n = 0; n < 8; n++) using (var h = CreateFile("\\\\.\\PhysicalDrive" + n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            if (h.IsInvalid) continue; int r; var b = new byte[1024]; string name = "Диск " + (n + 1);
            if (DeviceIoControl(h, 0x2D1400, new[] { 0, 0, 0 }, 12, b, b.Length, out r, IntPtr.Zero)) { int at = BitConverter.ToInt32(b, 16); if (at > 0 && at < 1000) { var s = Encoding.ASCII.GetString(b, at, 1024 - at).Split('\0')[0].Trim(); if (s != "") name = s; } }
            foreach (int prop in new[] { 52, 51 }) { b = new byte[1024]; if (!DeviceIoControl(h, 0x2D1400, new[] { prop, 0, 0 }, 12, b, b.Length, out r, IntPtr.Zero) || r < 28 || BitConverter.ToInt16(b, 12) < 1) continue; int t = BitConverter.ToInt16(b, 26); if (t > 0 && t < 120) { l.Add(new Dictionary<string, object> { { "name", name }, { "temp", (double)t } }); break; } }
        }
        return disks = l.ToArray();
    }

    // -- чужие датчики в общей памяти
    static byte[] Map(string name) { try { using (var m = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(name, System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read)) using (var s = m.CreateViewStream(0, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read)) { var o = new MemoryStream(); s.CopyTo(o); return o.ToArray(); } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
    static readonly Encoding ansi = Encoding.GetEncoding(1252);
    static string Str(byte[] b, int at, int n) { int e = at; while (e < at + n && b[e] != 0) e++; return ansi.GetString(b, at, e - at).Trim(); }
    public static List<Row> HwInfo(byte[] b)
    {
        var l = new List<Row>(); if (b == null || b.Length < 44 || BitConverter.ToUInt32(b, 0) != 0x53695748) return l; int so = BitConverter.ToInt32(b, 20), ss = BitConverter.ToInt32(b, 24), sn = BitConverter.ToInt32(b, 28), ro = BitConverter.ToInt32(b, 32), rs = BitConverter.ToInt32(b, 36), rn = BitConverter.ToInt32(b, 40);
        if (Math.Abs(DateTimeOffset.UtcNow.Subtract(new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalSeconds - BitConverter.ToInt64(b, 12)) > 60) return l; // программа закрыта или датчики стоят
        for (int i = 0; i < rn && ro + (i + 1) * rs <= b.Length; i++) { int p = ro + i * rs, t = BitConverter.ToInt32(b, p), s = BitConverter.ToInt32(b, p + 4); if (t != 1 && t != 3 && t != 5) continue; l.Add(new Row { Group = s >= 0 && s < sn ? Str(b, so + s * ss + 136, 128) : "", Label = Str(b, p + 12, 128), Unit = t == 1 ? "°C" : t == 3 ? "RPM" : "W", V = BitConverter.ToDouble(b, p + 284) }); }
        return l;
    }
    public static List<Row> CoreTemp(byte[] b)
    {
        var l = new List<Row>(); if (b == null || b.Length < 2686) return l; int n = BitConverter.ToInt32(b, 1536); if (n < 1 || n > 128) return l; string g = Str(b, 2584, 100);
        double top = 0; for (int i = 0; i < n; i++) { double t = BitConverter.ToSingle(b, 1544 + i * 4); if (b[2685] != 0) t = BitConverter.ToInt32(b, 1024) - t; if (b[2684] != 0) t = (t - 32) / 1.8; top = Math.Max(top, t); l.Add(new Row { Group = g, Label = "Ядро " + (i + 1), Unit = "°C", V = t }); }
        l.Insert(0, new Row { Group = g, Label = "CPU Package", Unit = "°C", V = top }); return l;
    }
    public static List<Row> Afterburner(byte[] b)
    {
        var l = new List<Row>(); if (b == null || b.Length < 32 || BitConverter.ToUInt32(b, 0) != 0x4D41484D) return l; int h = BitConverter.ToInt32(b, 8), n = BitConverter.ToInt32(b, 12), s = BitConverter.ToInt32(b, 16);
        for (int i = 0; i < n && h + (i + 1) * s <= b.Length; i++) { int p = h + i * s; double v = BitConverter.ToSingle(b, p + 1300); string u = Str(b, p + 260, 260).Replace("\u00b0", "°"); if (v > 1e6) continue; if (u.EndsWith("C") && u.Length <= 3) u = "°C"; if (u == "°C" || u == "RPM" || u == "W") l.Add(new Row { Group = "MSI Afterburner", Label = Str(b, p, 260), Unit = u, V = v }); }
        return l;
    }
    static DateTime libreAt; static List<Row> libre = new List<Row>();
    static List<Row> Libre()
    {
        if (DateTime.UtcNow - libreAt < TimeSpan.FromSeconds(2)) return libre; libreAt = DateTime.UtcNow; libre = new List<Row>(); if (!new[] { "LibreHardwareMonitor", "OpenHardwareMonitor" }.Any(n => Process.GetProcessesByName(n).Length > 0)) return libre;
        try { var q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:8085/data.json"); q.Timeout = 700; q.Proxy = null; using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) libre = LibreJson(s.ReadToEnd()); } catch (Exception) { } return libre;
    }
    public static List<Row> LibreJson(string js) { var l = new List<Row>(); Walk(Study.J.DeserializeObject(js) as Dictionary<string, object>, new List<string>(), l); return l; }
    static void Walk(Dictionary<string, object> d, List<string> path, List<Row> l)
    {
        if (d == null) return; object o; string t = d.TryGetValue("Text", out o) ? o as string ?? "" : "", v = d.TryGetValue("Value", out o) ? o as string ?? "" : ""; var m = Regex.Match(v, "^(-?[\\d.,]+)\\s*(°C|RPM|W)$");
        if (m.Success) { double x; if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) l.Add(new Row { Group = path.Count > 1 ? path[path.Count - 2] : "", Label = t, Unit = m.Groups[2].Value, V = x }); }
        if (d.TryGetValue("Children", out o) && o is object[]) { path.Add(t); foreach (var c in (object[])o) Walk(c as Dictionary<string, object>, path, l); path.RemoveAt(path.Count - 1); }
    }
    static readonly string[] cpuT = { "Tctl/Tdie", "^CPU Package$", "^CPU Die", "^Core Max$", "CCD1.*Tdie", "^CPU temperature$", "^CPU$" }, cpuP = { "^CPU Package Power", "^CPU power$", "^Package$" };
    public static Row Best(List<Row> l, string unit, string[] order) { foreach (var p in order) { var r = l.FirstOrDefault(x => x.Unit == unit && x.V > 0 && Regex.IsMatch(x.Label, p, RegexOptions.IgnoreCase)); if (r != null) return r; } return null; }

    static string cpuName;
    static double lastLoad; static readonly Stopwatch clock = Stopwatch.StartNew();
    static Dictionary<string, object> Read()
    {
        if (qry == IntPtr.Zero) try { pdh = PdhOpenQuery(null, IntPtr.Zero, out qry) == 0; cLoad = Add("\\Processor Information(*)\\% Processor Utility"); if (cLoad == IntPtr.Zero) cLoad = Add("\\Processor Information(*)\\% Processor Time"); cFreq = Add("\\Processor Information(_Total)\\Processor Frequency"); cPerf = Add("\\Processor Information(_Total)\\% Processor Performance"); PdhCollectQueryData(qry); Thread.Sleep(250); } catch (DllNotFoundException) { qry = (IntPtr)1; }
        if (cpuName == null) cpuName = Regex.Replace((Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "").Trim(), "\\s*(\\d+-Core )?Processor$|\\((R|TM)\\)", "");
        if (pdh) PdhCollectQueryData(qry); var c = new Dictionary<string, object> { { "name", cpuName } }; var g = new Dictionary<string, object>();
        var a = Arr(cLoad); if (a.Any(x => x.Key == "_Total")) lastLoad = Math.Min(100, a.First(x => x.Key == "_Total").Value); c["load"] = lastLoad;
        c["cores"] = a.Where(x => !x.Key.Contains("_Total")).OrderBy(x => { var p = x.Key.Split(','); return int.Parse(p[0]) * 1000 + int.Parse(p[p.Length - 1]); }).Select(x => (object)Math.Round(Math.Min(100, x.Value))).ToArray();
        var f = Arr(cFreq); var pf = Arr(cPerf); if (f.Count > 0 && pf.Count > 0) c["clock"] = f[0].Value * pf[0].Value / 100000;
        if (!Nvidia(g)) AnyGpu(g);
        string src = ""; List<Row> rows = HwInfo(Map("Global\\HWiNFO_SENS_SM2")); if (rows.Count > 0) src = "HWiNFO"; else { rows = Libre(); if (rows.Count > 0) src = "LibreHardwareMonitor"; }
        var t = Best(rows, "°C", cpuT); if (t == null) { var ab = Afterburner(Map("MAHMSharedMemory")); t = Best(ab, "°C", cpuT); if (ab.Count > 0 && (rows.Count == 0 || t != null)) { rows = rows.Concat(ab).ToList(); src = (src == "" ? "" : src + ", ") + "MSI Afterburner"; } }
        if (t == null) { var ct = CoreTemp(Map("CoreTempMappingObjectEx") ?? Map("CoreTempMappingObject")); t = Best(ct, "°C", cpuT); if (t != null) { rows = rows.Concat(ct).ToList(); src = (src == "" ? "" : src + ", ") + "Core Temp"; } }
        if (t != null) c["temp"] = t.V; var w = Best(rows, "W", cpuP); if (w != null) c["power"] = w.V;
        if (!g.ContainsKey("temp")) { var gt = Best(rows, "°C", new[] { "^GPU temperature$", "^GPU Core$" }); if (gt != null) g["temp"] = gt.V; } var hs = Best(rows, "°C", new[] { "Hot ?Spot" }); if (hs != null) g["hot"] = hs.V;
        var ms = new MEM { len = 64 }; var ram = new Dictionary<string, object>(); if (GlobalMemoryStatusEx(ref ms)) { ram["total"] = ms.total / 1073741824.0; ram["used"] = (ms.total - ms.avail) / 1073741824.0; ram["load"] = (double)ms.load; }
        var d = new Dictionary<string, object> { { "t", "hw" }, { "cpu", c }, { "ram", ram }, { "src", src }, { "disks", Disks() }, { "more", rows.Where(x => x.V > 0 && x != t).GroupBy(x => x.Group).Select(x => (object)new Dictionary<string, object> { { "g", x.Key }, { "rows", x.Take(40).Select(q => (object)new object[] { q.Label, Show(q.V, q.Unit) }).ToArray() } }).Take(14).ToArray() } }; if (g.ContainsKey("temp") || g.ContainsKey("memTotal")) d["gpu"] = g;
        foreach (var k in new[] { "cpu", "gpu", "ram" }) { object o; if (!d.TryGetValue(k, out o)) continue; Remember(k, (Dictionary<string, object>)o); } return d;
    }
    public static string Show(double v, string u) { return (u == "°C" ? Math.Round(v) + "°" : u == "RPM" ? Math.Round(v) + " об/мин" : Math.Round(v, v < 10 ? 1 : 0).ToString(CultureInfo.GetCultureInfo("ru")) + " Вт"); }
    // Последние две минуты для графика и самая высокая температура с запуска
    static void Remember(string k, Dictionary<string, object> o)
    {
        object l, t; double load = o.TryGetValue("load", out l) ? (double)l : 0, temp = o.TryGetValue("temp", out t) ? (double)t : 0; List<double[]> h; if (!hist.TryGetValue(k, out h)) hist[k] = h = new List<double[]>(); double now = clock.Elapsed.TotalSeconds;
        h.Add(new[] { now, Math.Round(load, 1), Math.Round(temp, 1) }); h.RemoveAll(x => now - x[0] > 122); o["hist"] = h.Select(x => (object)new object[] { Math.Round(now - x[0], 1), x[1], x[2] }).ToArray(); if (temp > 0) { double m; max.TryGetValue(k, out m); max[k] = m = Math.Max(m, temp); o["max"] = m; }
    }
}

// Стеклянные карточки над панелью задач. Окно прозрачное, стекло рисует страница glass.html по снимку того, что под ним.
class Glass : Form
{
    readonly App app; readonly Microsoft.Web.WebView2.WinForms.WebView2 web = new Microsoft.Web.WebView2.WinForms.WebView2(); bool ready, dead; Dictionary<string, object> wait; DateTime born;
    public bool Open, Growing; double scale = 1; public bool Ready { get { return ready && !dead; } } bool grown; Study target; Action covered; Timer guard;
    public Glass(App a)
    {
        app = a; Text = "Карточки"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; TopMost = true;
        BackColor = Color.Black; Bounds = new Rectangle(-32000, -32000, 480, 640); web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = Color.Transparent; Controls.Add(web);
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; } }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x2E0) { m.Result = IntPtr.Zero; return; } base.WndProc(ref m); }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); var r = Native.CreateRectRgn(0, 0, -1, -1); var b = new Native.BLUR { flags = 3, on = 1, rgn = r }; Native.DwmEnableBlurBehindWindow(Handle, ref b); Native.DeleteObject(r);
        int off = 1; Native.DwmSetWindowAttribute(Handle, 33, ref off, 4); // без скругления и рамки от Windows
    }
    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Color.Black); }
    public async void Prepare()
    {
        Show();
        try
        {
            await web.EnsureCoreWebView2Async(await Web.Env()); if (IsDisposed) return; var c = web.CoreWebView2; Web.Lock(c); c.Settings.IsZoomControlEnabled = false;
            c.WebMessageReceived += (s, e) => { try { Got((Dictionary<string, object>)Study.J.DeserializeObject(e.WebMessageAsJson)); } catch (Exception) { } };
            c.NavigateToString(Web.GlassPage());
        }
        catch (Exception) { dead = true; if (Open) { Open = false; Hide(); app.OpenStudy(); } }
    }
    public bool HwMode; public void Live(object d) { if (ready && Open) Post(d); }
    public void Pop(Mon m, Rectangle word, Card card, string ex, object hw = null)
    {
        HwMode = hw != null; if (dead) { app.OpenStudy(); return; }
        float S = m.S; scale = S; int w = (int)(560 * S), h = (int)(740 * S) + word.Height, x = word.X + word.Width / 2 - w / 2, y = word.Bottom - h;
        x = Math.Max(m.R.X, Math.Min(x, m.R.Right - w)); if (y < m.R.Y) { y = m.R.Y; h = word.Bottom - y; }
        string shot = null;
        try
        {
            Native.DwmFlush(); Native.DwmFlush(); // подсказка успевает исчезнуть до снимка
            using (var b = new Bitmap(w, h)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(x, y, 0, 0, b.Size); using (var ms = new MemoryStream()) { b.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg); shot = "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray()); } }
        }
        catch (Exception) { }
        Native.SetWindowPos(Handle, (IntPtr)(-1), x, y, w, h, 0x10); if (!Visible) Show();
        Open = true; born = DateTime.UtcNow; Activate(); Native.SetForegroundWindow(Handle); web.Focus();
        var o = Study.Build(app, null); o["t"] = "open"; o["s"] = S; o["shot"] = shot; o["w"] = w; o["h"] = h; o["ax"] = word.X + word.Width / 2 - x; o["ay"] = word.Y + word.Height / 2 - y; o["aw"] = word.Width; o["ah"] = word.Height - 8 * S; o["key"] = card.Key; o["ex"] = ex; o["coach"] = app.Coach; if (hw != null) { o["hw"] = hw; o["cards"] = new object[0]; }
        if (ready) Post(o); else wait = o;
    }
    // Снимок под стеклом: область от окна до слова
    static Rectangle Span(Mon m, Rectangle word, Rectangle win) { var r = Rectangle.Union(word, win); r.Inflate((int)(36 * m.S), (int)(36 * m.S)); return Rectangle.Intersect(r, m.R); }
    static string Under(Rectangle r)
    {
        try { using (var b = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); using (var ms = new MemoryStream()) { b.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg); return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray()); } } }
        catch (Exception) { return null; }
    }
    void Stretch(Mon m, Rectangle word, Rectangle win, bool back)
    {
        float S = m.S; scale = S; var r = Span(m, word, win); var shot = Under(r); Growing = true; grown = false;
        Native.SetWindowPos(Handle, (IntPtr)(-1), r.X, r.Y, r.Width, r.Height, 0x10); if (!Visible) Show();
        object study; try { study = Study.J.DeserializeObject(Store.ReadStudy()); } catch (ArgumentException) { study = new Dictionary<string, object>(); }
        var o = new Dictionary<string, object> { { "t", "grow" }, { "back", back }, { "light", app.Light }, { "set", Store.Options }, { "study", study }, { "s", S }, { "shot", shot }, { "w", r.Width }, { "ax", word.X + word.Width / 2 - r.X }, { "ay", word.Y + word.Height / 2 - r.Y }, { "aw", word.Width }, { "ah", word.Height - 8 * S }, { "tx", win.X + win.Width / 2.0 - r.X }, { "ty", win.Y + win.Height / 2.0 - r.Y }, { "tw", win.Width }, { "th", win.Height } };
        if (ready) Post(o); else wait = o;
    }
    // Если страница не ответила вовремя, окно всё равно откроется или закроется
    void Guard(int ms, Action f) { if (guard != null) guard.Dispose(); guard = new Timer { Interval = ms }; guard.Tick += (s, e) => { guard.Dispose(); guard = null; f(); }; guard.Start(); }
    static Rectangle Seen(Form f) { try { Native.RECT r; if (Native.DwmGetWindowAttribute(f.Handle, 9, out r, 16) == 0) return r.ToRect(); } catch (Exception) { } return f.Bounds; }
    public bool Grow(Mon m, Rectangle word, Study s)
    {
        if (dead) return false; target = s; s.Cloak(true); s.Show(); s.Painted = Meet; Stretch(m, word, Seen(s), false);
        Guard(4000, () => { if (target != null) { var t = target; target = null; t.Cloak(false); t.Activate(); } Gone(); }); return true;
    }
    // Стекло доросло и окно нарисовано: окно проступает, стекло тает
    void Meet()
    {
        if (target == null || !grown || !target.Painted_) return; var t = target; target = null; if (t.IsDisposed) { Gone(); return; }
        t.Cloak(false); t.Activate(); Native.SetForegroundWindow(t.Handle); Post(new Dictionary<string, object> { { "t", "melt" } }); Guard(1500, Gone);
    }
    public bool Sink(Mon m, Rectangle word, Study s, Action gone)
    {
        var win = Seen(s); bool hid = Native.SetWindowDisplayAffinity(s.Handle, 0x11); if (!hid) return false; Native.DwmFlush(); Native.DwmFlush();
        covered = gone; Stretch(m, word, win, true); Native.SetWindowDisplayAffinity(s.Handle, 0); Guard(1800, () => { if (covered != null) { var f = covered; covered = null; f(); } Gone(); }); return true;
    }
    void Post(object o) { if (!IsDisposed) web.CoreWebView2.PostWebMessageAsJson(Study.J.Serialize(o)); }
    public void Shut() { if (Growing) return; wait = null; if (ready) Post(new Dictionary<string, object> { { "t", "close" } }); else Gone(); }
    void Gone() { if (guard != null) { guard.Dispose(); guard = null; } Growing = false; Open = false; HwMode = false; Location = new Point(-32000, -32000); app.GlassClosed(); }
    // Щёлкнули мимо: сворачиваемся
    public void Watch()
    {
        if (!Open || DateTime.UtcNow - born < TimeSpan.FromMilliseconds(900)) return;
        if (Native.GetForegroundWindow() != Handle) { born = DateTime.UtcNow.AddSeconds(1); Shut(); }
    }
    void Got(Dictionary<string, object> m)
    {
        switch ((string)m["cmd"])
        {
            case "ready": ready = true; if (wait != null) { Post(wait); wait = null; } break;
            case "hide": if (Open || Growing) Gone(); break;
            case "fps": Pulse.Cards = Convert.ToDouble(m["v"]); if (Pulse.Trace) try { File.AppendAllText(Path.Combine(Store.Dir, "fps.log"), "cards " + Pulse.Cards + "\r\n"); } catch (IOException) { } break;
            case "dpr": web.ZoomFactor *= scale / Convert.ToDouble(m["v"]); break;
            case "openwin": app.AskOpen(); break;
            case "wiki": Web.Wiki(m, this, Post); break;
            case "trex": Web.Example(m, this, Post); break;
            case "grown": grown = true; Meet(); break;
            case "covered": if (covered != null) { var f = covered; covered = null; f(); } break;
            default: Study.Learned(m); break;
        }
    }
}

// Библиотеки окна лежат внутри exe и распаковываются рядом с данными при первом запуске
static class Libs
{
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "lib-1.0.2792.45");
    static byte[] Res(string n) { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n)) { if (s == null) return null; var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
    public static void Hook() { AppDomain.CurrentDomain.AssemblyResolve += (o, e) => { var b = Res(new AssemblyName(e.Name).Name + ".dll"); return b == null ? null : Assembly.Load(b); }; }
    public static void Loader()
    {
        Directory.CreateDirectory(Dir); var f = Path.Combine(Dir, "WebView2Loader.dll"); var b = Res("WebView2Loader.dll");
        if (!File.Exists(f) || Updater.Sha(File.ReadAllBytes(f)) != Updater.Sha(b)) File.WriteAllBytes(f, b);
        Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(Dir);
    }
}

static class Program
{
    [STAThread]
    static void Main(string[] a)
    {
        Libs.Hook(); Run(a); // Run отдельно: библиотеки окна должны искаться уже после Hook
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(string[] a)
    {
        try { Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
#if TEST
        if (Tests.Run(a)) return;
#endif
        bool again = false;
        using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, "SlovaWidget.open"))
        using (var mx = new Mutex(false, "SlovaWidget.single"))
        {
            bool mine; try { mine = mx.WaitOne(a.Contains("--updated") ? 10000 : 0); } catch (AbandonedMutexException) { mine = true; }
            if (!mine) { open.Set(); return; } // уже запущен: просим его открыть окно
            var app = new App(); if (a.Contains("--open")) app.AskOpen();
            var w = ThreadPool.RegisterWaitForSingleObject(open, (o, t) => app.AskOpen(), null, -1, false);
            Application.Run(app); w.Unregister(null); again = app.Relaunch; mx.ReleaseMutex();
        }
        if (again) Process.Start(Updater.Exe, "--updated");
    }
}
