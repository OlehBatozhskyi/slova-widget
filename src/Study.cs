using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Окно с карточками и упражнениями. Внутри страница window.html, данные ей отдаёт эта часть.
class Study : Form
{
    readonly App app;
    readonly Microsoft.Web.WebView2.WinForms.WebView2 web = new Microsoft.Web.WebView2.WinForms.WebView2();
    bool ready;
    public static readonly System.Web.Script.Serialization.JavaScriptSerializer J =
        new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    public Study(App a)
    {
        app = a;
        Text = "Слова";
        AutoScaleMode = AutoScaleMode.None;
        float k = Mon.ScaleAtCursor();
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size((int)Math.Min(900 * k, wa.Width * 0.95), (int)Math.Min(760 * k, wa.Height * 0.95));
        MinimumSize = new Size((int)(460 * k), (int)(480 * k));
        StartPosition = FormStartPosition.Manual;
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
        BackColor = app.Light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32);
        web.Dock = DockStyle.Fill;
        web.DefaultBackgroundColor = BackColor;
        Controls.Add(web);
        Load += (s, e) =>
        {
            Look(false);
            Start();
        };
        FormClosing += (s, e) =>
        {
            if (ready && !closing)
            {
                closing = true;
                e.Cancel = true;
                if (
                    Quick
                    || Hidden_
                    || WindowState == FormWindowState.Minimized
                    || !app.Shrink(
                        this,
                        () =>
                        {
                            Hide();
                            Flush();
                        }
                    )
                )
                {
                    Hide();
                    Flush();
                }
            }
        };
    }

    bool closing,
        painted;
    public bool Quick,
        Hidden_;
    public Action Painted;
    public bool Painted_
    {
        get { return painted; }
    }

    // Невидимое, но уже нарисованное окно: Windows держит его готовым, на экран не выводит
    public void Cloak(bool on)
    {
        int v = on ? 1 : 0,
            still = 1;
        Hidden_ = on;
        Native.DwmSetWindowAttribute(Handle, 3, ref still, 4);
        Native.DwmSetWindowAttribute(Handle, 13, ref v, 4);
        if (!on)
        {
            shotAt = DateTime.UtcNow;
            Post(new Dictionary<string, object> { { "t", "in" } });
        }
    }

    // Перенос на экран с другим масштабом: берём размер, который предлагает Windows
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)
        { // заголовок Windows убираем, стекло доходит до самого верха; края и тень остаются системными
            var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT));
            int top = r.T;
            base.WndProc(ref m);
            r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT));
            r.T = top;
            if (Native.IsZoomed(Handle))
            {
                uint d = Native.GetDpiForWindow(Handle);
                r.T += Native.GetSystemMetricsForDpi(33, d) + Native.GetSystemMetricsForDpi(92, d);
            }
            Marshal.StructureToPtr(r, m.LParam, false);
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == 0x5)
        {
            base.WndProc(ref m);
            Post(new Dictionary<string, object> { { "t", "win" }, { "max", Native.IsZoomed(Handle) } });
            if (ready && shot != null)
            {
                Post(Place());
                if (!Screen.FromRectangle(Bounds).Bounds.Equals(seen))
                    Look(true);
            }
            return;
        }
        if (m.Msg == 0x2E0)
        {
            float k = (short)((long)m.WParam & 0xFFFF) / 96f;
            var q = ((Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT))).ToRect();
            MinimumSize = new Size((int)(460 * k), (int)(480 * k));
            Native.SetWindowPos(Handle, IntPtr.Zero, q.X, q.Y, q.Width, q.Height, 0x4 | 0x10);
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    // Перед закрытием забираем у страницы последние ответы
    async void Flush()
    {
        try
        {
            await web.CoreWebView2.ExecuteScriptAsync("st&&flush()");
            await System.Threading.Tasks.Task.Delay(150);
        }
        catch (Exception) { }
        Close();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x4 | 0x10 | 0x20);
        int dark = app.Light ? 0 : 1,
            bg = ColorTranslator.ToWin32(BackColor);
        try
        {
            Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            Native.DwmSetWindowAttribute(Handle, 35, ref bg, 4);
        }
        catch (DllNotFoundException) { }
    }

    async void Start()
    {
        try
        {
            await web.EnsureCoreWebView2Async(await Web.Env());
            var c = web.CoreWebView2;
            Web.Lock(c);
            c.Settings.IsNonClientRegionSupportEnabled = true;
            c.Settings.IsZoomControlEnabled = false;
            c.WebMessageReceived += (s, e) =>
            {
                try
                {
                    Got((Dictionary<string, object>)J.DeserializeObject(e.WebMessageAsJson));
                }
                catch (Exception x)
                {
                    Toast("Ошибка: " + x.Message);
                }
            };
            Web.Open(c, Web.WindowPage());
        }
        catch (Exception x)
        {
            Controls.Clear();
            Controls.Add(
                new Label
                {
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = app.Light ? Color.Black : Color.White,
                    Font = new Font("Segoe UI", 11),
                    Text =
                        "Окно не открылось: нужен компонент Microsoft Edge WebView2.\nОбычно он уже есть в Windows 11.\n\n"
                        + x.Message,
                }
            );
        }
    }

    void Post(object o)
    {
        if (ready && !IsDisposed)
            web.CoreWebView2.PostWebMessageAsJson(J.Serialize(o));
    }

    public void Toast(string t)
    {
        Post(new Dictionary<string, object> { { "t", "toast" }, { "text", t } });
    }

    // Стекло показывает то, что на самом деле лежит за окном: живые обои, другие программы.
    // На время снимка окно прячется только от захвата экрана, на самом экране оно не мигает.
    Rectangle seen;
    DateTime shotAt;
    bool shooting;
    string shot;

    async void Look(bool hide)
    {
        if (shooting || IsDisposed || WindowState == FormWindowState.Minimized)
            return;
        shooting = true;
        Bitmap b = null;
        var m = Screen.FromRectangle(Bounds).Bounds;
        try
        {
            if (!hide || Native.SetWindowDisplayAffinity(Handle, 0x11))
                try
                {
                    if (hide)
                    {
                        Native.DwmFlush();
                        Native.DwmFlush();
                    }
                    b = new Bitmap(m.Width, m.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    using (var g = Graphics.FromImage(b))
                        g.CopyFromScreen(m.Location, Point.Empty, m.Size);
                }
                finally
                {
                    if (hide)
                        Native.SetWindowDisplayAffinity(Handle, 0);
                }
        }
        catch (Exception)
        {
            if (b != null)
            {
                b.Dispose();
                b = null;
            }
        }
        shotAt = DateTime.UtcNow;
        if (b != null)
        {
            var src = await System.Threading.Tasks.Task.Run(() =>
            {
                double k = Math.Min(1, 1920.0 / b.Width);
                using (b)
                using (
                    var q = new Bitmap((int)(b.Width * k), (int)(b.Height * k), System.Drawing.Imaging.PixelFormat.Format24bppRgb)
                )
                using (var o = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(q))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.DrawImage(b, 0, 0, q.Width, q.Height);
                    }
                    q.Save(o, System.Drawing.Imaging.ImageFormat.Jpeg);
                    return "data:image/jpeg;base64," + Convert.ToBase64String(o.ToArray());
                }
            });
            seen = m;
            shot = src;
            SendLook();
        }
        shooting = false;
    }

    Dictionary<string, object> Place()
    {
        var o = PointToScreen(Point.Empty);
        return new Dictionary<string, object>
        {
            { "t", "pos" },
            { "x", o.X - seen.X },
            { "y", o.Y - seen.Y },
            { "w", seen.Width },
            { "h", seen.Height },
            { "cw", ClientSize.Width },
            { "s", Native.GetDpiForWindow(Handle) / 96.0 },
        };
    }

    void SendLook()
    {
        if (!ready || shot == null)
            return;
        var o = Place();
        o["t"] = "wall";
        o["src"] = shot;
        Post(o);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        ReadClip();
        if (!Hidden_ && !closing && (DateTime.UtcNow - shotAt).TotalSeconds > 1.5)
            Look(true);
    }

    protected override void OnMove(EventArgs e)
    {
        base.OnMove(e);
        if (ready && shot != null && WindowState != FormWindowState.Minimized)
            Post(Place());
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        Look(true);
    }

    static string Accent(bool light)
    {
        // Акцентный цвет Windows, осветлённый или затемнённый под тему
        try
        {
            int v = Convert.ToInt32(
                Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", unchecked((int)0xFFD47800))
                    ?? unchecked((int)0xFFD47800)
            );
            double r = v & 255,
                g = (v >> 8) & 255,
                b = (v >> 16) & 255;
            double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255;
            if (!light && lum < 0.62)
            {
                double t = (0.62 - lum) / (1 - lum);
                r += (255 - r) * t;
                g += (255 - g) * t;
                b += (255 - b) * t;
            }
            if (light && lum > 0.42)
            {
                double t = 0.42 / lum;
                r *= t;
                g *= t;
                b *= t;
            }
            return "#" + ((int)r).ToString("x2") + ((int)g).ToString("x2") + ((int)b).ToString("x2");
        }
        catch (Exception)
        {
            return light ? "#005fb8" : "#60cdff";
        }
    }

    public void Theme()
    {
        int dark = app.Light ? 0 : 1;
        BackColor = app.Light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32);
        int bg = ColorTranslator.ToWin32(BackColor);
        web.DefaultBackgroundColor = BackColor;
        try
        {
            Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            Native.DwmSetWindowAttribute(Handle, 35, ref bg, 4);
        }
        catch (DllNotFoundException) { }
        Post(new Dictionary<string, object> { { "t", "theme" }, { "light", app.Light } });
    }

    public void State(object moved)
    {
        Post(Build(app, moved));
    }

    // Свои темы: завести, переименовать, удалить, положить и убрать карточки
    public static void TopicDo(Dictionary<string, object> m)
    {
        Func<string, string> g = k => m.ContainsKey(k) ? m[k] as string : null;
        object a;
        m.TryGetValue("keys", out a);
        Topics.Do(g("op"), g("id"), g("name"), a is object[] ? ((object[])a).Select(x => x as string ?? "") : null);
    }

    public static Dictionary<string, object> Build(App app, object moved)
    {
        Store.ReloadIfChanged();
        object study;
        try
        {
            study = J.DeserializeObject(Store.ReadStudy());
        }
        catch (ArgumentException)
        {
            study = new Dictionary<string, object>();
        }
        return new Dictionary<string, object>
        {
            { "t", "state" },
            { "study", study },
            { "set", Store.Options },
            { "mons", app.Monitors() },
            { "version", Updater.Current.ToString(3) },
            { "hz", Mon.All().Select(m => Pulse.Hz(m.Dev)).ToArray() },
            { "fps", new[] { Math.Round(Pulse.Fps), Pulse.Cards } },
            { "autostart", app.AutoRun },
            { "light", app.Light },
            { "accent", Accent(app.Light) },
            { "moved", moved },
            {
                "topics",
                Topics
                    .All.Select(t => new Dictionary<string, object>
                    {
                        { "id", t.Id },
                        { "name", t.Name },
                        { "own", t.Own },
                    })
                    .ToArray()
            },
            {
                "cards",
                Store
                    .Cards.Select(c => new Dictionary<string, object>
                    {
                        { "key", c.Key },
                        { "de", c.De },
                        { "en", c.En },
                        { "ru", c.Ru },
                        { "exDe", c.ExDe },
                        { "exEn", c.ExEn },
                        { "exRu", c.ExRu },
                        { "lvl", c.Level },
                        { "lvlEn", c.LevelEn },
                        { "kind", c.Kind },
                        { "fam", c.Family },
                        { "note", c.Note },
                        { "inf", c.Info.Length > 0 ? c.Info : null },
                        { "own", c.Own },
                        { "known", c.Known },
                        { "active", c.Active },
                        { "wish", c.Wish },
                        { "tp", Topics.All.Where(t => t.Has(c)).Select(t => t.Id).ToArray() },
                        { "tx", Topics.All.Where(t => t.Add.Contains(c.Key)).Select(t => t.Id).ToArray() },
                    })
                    .ToArray()
            },
        };
    }

    public static void Learned(Dictionary<string, object> m)
    {
        var k = m.ContainsKey("key") ? m["key"] as string : null;
        var card = Store.Cards.FirstOrDefault(c => c.Key == k);
        switch ((string)m["cmd"])
        {
            case "study":
                Store.WriteStudy((string)m["data"]);
                break;
            case "copy":
                try
                {
                    Clipboard.SetDataObject((string)m["text"], true, 5, 60);
                }
                catch (ExternalException) { }
                break;
            case "active":
                if (card != null && !card.Known)
                {
                    card.Active = true;
                    Store.SaveProgress();
                }
                break;
            case "known":
                if (card != null && card.Known != (bool)m["on"])
                    Store.ToggleKnown(card);
                break;
        }
    }

    // Пока открыт импорт, скопированный ответ подхватывается сам, стоит вернуться в окно
    bool clip;
    public bool Importing
    {
        get { return clip; }
    }

    void ReadClip()
    {
        if (!clip || !ready)
            return;
        try
        {
            var t = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            if (t != "" && t.Length < 400000)
                Post(new Dictionary<string, object> { { "t", "clip" }, { "text", t } });
        }
        catch (ExternalException) { }
    }

    // Добавленные слова сразу попадают в тему: в названную или, если показываются только выбранные темы, в одну из них
    static string ToTopic(string id, IEnumerable<Card> l)
    {
        var a = l.Select(Store.Match).Where(c => c != null).ToList();
        var t = Topics.All.FirstOrDefault(x => x.Id == id);
        if (t != null)
        {
            Topics.Do("add", id, "", a.Select(c => c.Key));
            return t.Name;
        }
        return a.Select(Topics.Catch).ToList().LastOrDefault() ?? "";
    }

    void Got(Dictionary<string, object> m)
    {
        Func<string, string> S = k =>
        {
            object v;
            return m.TryGetValue(k, out v) && v != null ? v.ToString() : "";
        };
        Func<string, bool> B = k =>
        {
            object v;
            return m.TryGetValue(k, out v) && v is bool && (bool)v;
        };
        switch (S("cmd"))
        {
            case "ready":
                ready = true;
                var first = Build(app, null);
                first["grow"] = Hidden_;
                first["hello"] = Store.Get("hello", "1") == "0";
                Post(first);
                SendLook();
                break;
            case "dpr":
                web.ZoomFactor *= Native.GetDpiForWindow(Handle) / 96.0 / Convert.ToDouble(m["v"]);
                break;
            case "hello":
                Store.Set("hello", "1");
                break;
            case "tour":
                BeginInvoke((Action)app.Tour);
                break;
            case "min":
                WindowState = FormWindowState.Minimized;
                break;
            case "max":
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            case "close":
                BeginInvoke((Action)Close);
                break;
            case "study":
            case "active":
            case "known":
            case "copy":
                Learned(m);
                break;
            case "shortcut":
                Toast(Shortcut.Make() ? "Ярлык «Слова» на рабочем столе" : "Ярлык создать не удалось");
                break;
            case "set":
                app.SetOpt(S("key"), S("val"));
                break;
            case "reset":
                Store.ResetKnown();
                app.Refresh_();
                State(null);
                break;
            case "wiki":
                Web.Wiki(m, this, Post);
                break;
            case "trex":
                Web.Example(m, this, Post);
                break;
            case "shown":
                painted = true;
                if (Painted != null)
                    Painted();
                break;
            case "import":
                BeginInvoke((Action)app.Import);
                break;
            case "update":
                Toast("Проверяю…");
                app.CheckUpdate(true);
                break;
            case "folder":
                Process.Start("explorer.exe", "\"" + Store.Dir + "\"");
                break;
            case "card":
                var old = S("old");
                var now = B("del")
                    ? null
                    : new Card
                    {
                        De = S("de"),
                        En = S("en"),
                        Ru = S("ru"),
                        ExDe = S("exDe"),
                        ExEn = S("exEn"),
                    };
                var was = Store.Cards.FirstOrDefault(c => c.Key == old);
                if (now != null && was != null && was.ExDe == now.ExDe && was.ExEn == now.ExEn)
                    now.ExRu = was.ExRu;
                if (now != null)
                    now = Card.Parse(now.ToLine());
                bool ok = old == "" ? now != null && Store.AddOwn(new[] { now }) == 1 : Store.Replace(old, now);
                string inTopic = old == "" && now != null ? ToTopic(S("topic"), new[] { now }) : "";
                State(
                    ok && old != "" && now != null ? new Dictionary<string, object> { { "from", old }, { "to", now.Key } } : null
                );
                app.Refresh_();
                Toast(
                    inTopic != "" ? "Сохранено в тему «" + inTopic + "»"
                    : !ok ? "Такое слово уже есть в списке."
                    : now == null ? "Удалено"
                    : "Сохранено"
                );
                break;
            case "topic":
                TopicDo(m);
                break;
            case "cards":
                var list = ((object[])m["list"])
                    .Cast<Dictionary<string, object>>()
                    .Select(d =>
                    {
                        Func<string, string> g = k => d.ContainsKey(k) ? d[k] as string ?? "" : "";
                        object inf;
                        d.TryGetValue("info", out inf);
                        return Card.Parse(
                            new Card
                            {
                                De = g("de"),
                                En = g("en"),
                                Ru = g("ru"),
                                ExDe = g("exDe"),
                                ExEn = g("exEn"),
                                ExRu = g("exRu"),
                                Info = inf is object[] ? ((object[])inf).Select(x => x as string ?? "").ToArray() : new string[0],
                            }.ToLine()
                        );
                    })
                    .Where(c => c != null)
                    .ToList();
                var done = Store.Enrich(list);
                var topicName = ToTopic(S("topic"), list);
                State(done.Moved);
                app.Refresh_();
                Post(
                    new Dictionary<string, object>
                    {
                        { "t", "added" },
                        { "n", done.Added },
                        { "full", done.Full.Count },
                        { "topic", topicName },
                    }
                );
                break;
            case "chat":
                Process.Start("https://chatgpt.com/");
                break;
            case "clip":
                clip = B("on");
                break;
            case "lookup":
                string lw = S("word");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var o = new Dictionary<string, object> { { "t", "look" }, { "word", lw } };
                    try
                    {
                        var a = Dict.Find(lw);
                        o["a"] = a;
                        if (a.Count == 0)
                            o["alt"] = Dict.Similar(lw);
                    }
                    catch (Exception)
                    {
                        o["err"] = "net";
                    }
                    try
                    {
                        BeginInvoke((Action)(() => Post(o)));
                    }
                    catch (InvalidOperationException) { }
                });
                break;
            case "translate":
                string w = S("word"),
                    from = S("from");
                var need = S("need").Split(',');
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var o = new Dictionary<string, object> { { "t", "tr" } };
                    try
                    {
                        foreach (var n in need)
                            o[n] = Net.Translate(w, from, n);
                    }
                    catch (Exception x)
                    {
                        o["err"] = x.Message;
                    }
                    try
                    {
                        BeginInvoke((Action)(() => Post(o)));
                    }
                    catch (InvalidOperationException) { }
                });
                break;
        }
    }
}
