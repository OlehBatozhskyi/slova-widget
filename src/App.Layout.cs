using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

// Цвета и места надписей на панелях
partial class App
{
    Color Text(int a)
    {
        return light ? Color.FromArgb(a, 25, 25, 25) : Color.FromArgb(a, 255, 255, 255);
    }

    // Оттенки текста Windows 11: основной, вторичный, третичный, и линия-разделитель
    Color C1
    {
        get { return light ? Color.FromArgb(228, 0, 0, 0) : Color.FromArgb(235, 255, 255, 255); }
    }
    Color C2
    {
        get { return light ? Color.FromArgb(158, 0, 0, 0) : Color.FromArgb(185, 255, 255, 255); }
    }
    Color C3
    {
        get { return light ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(135, 255, 255, 255); }
    }
    Color Rule
    {
        get { return Text(light ? 70 : 110); }
    }

    void Layout_()
    {
        if (card == null)
            return;
        if (tick % 50 == 0)
            try
            {
                light =
                    Convert.ToInt32(
                        Registry.GetValue(
                            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                            "SystemUsesLightTheme",
                            0
                        ) ?? 0
                    ) == 1;
            }
            catch
            {
                light = false;
            }
        var mons = Mon.All();
        foreach (var id in views.Keys.Where(k => mons.All(m => m.Id != k)).ToList())
        {
            var v = views[id];
            if (hover == v)
                hover = null;
            v.Bar.Vanish();
            v.Sen.Vanish();
            v.Fx.Kill();
            v.Bar.Dispose();
            v.SenFx.Kill();
            v.Sen.Dispose();
            v.SenTip.Dispose();
            v.Tip.Dispose();
            views.Remove(id);
        }
        Gaps.Watch(
            mons.Where(m => m.Bar != IntPtr.Zero && (Store.On("mon:" + m.Id, true) || Sens(m) != "")).Select(m => m.Bar).ToArray()
        );
        foreach (var m in mons)
        {
            View v;
            if (!views.TryGetValue(m.Id, out v))
            {
                v = views[m.Id] = new View();
                v.Fx = new TipFx(v.Tip);
                v.Tip.Ghost();
                v.Sen.Text = "SlovaSensors";
                v.SenFx = new TipFx(v.SenTip);
                v.SenTip.Ghost();
                v.Bar.Clicked = e =>
                {
                    if (e.Button == MouseButtons.Left)
                        WordClick(v);
                    else if (e.Button == MouseButtons.Right)
                        Leaf(v, true);
                    else if (e.Button == MouseButtons.Middle)
                        OpenStudy();
                };
                v.Bar.Dragged = (dx, end) => Dragged(v, dx, end);
                v.Bar.Wheel = d => Leaf(v, d < 0);
                v.Sen.Clicked = e =>
                {
                    if (e.Button == MouseButtons.Middle)
                        OpenStudy();
                    else
                        OpenHw(v);
                };
            }
            v.M = m;
            bool gone = !Store.On("mon:" + m.Id, true) || m.Covered();
            Rectangle gap;
            bool own = m.Bar == IntPtr.Zero;
            string pos = "R";
            if (v.Drag)
                continue;
            if (own)
            {
                int w = (int)Math.Min(560 * m.S, m.R.Width * 0.4),
                    ht = (int)(48 * m.S);
                gap = new Rectangle(m.R.Right - w - (int)(16 * m.S), m.R.Bottom - ht - (int)(8 * m.S), w, ht);
            }
            else
            {
                var vis = Rectangle.Intersect(m.BarR, m.R);
                if (vis.Height < m.BarR.Height / 2)
                    gone = true; // панель спряталась
                pos = Store.Get("pos:" + m.Id, "R");
                bool ls = pos[0] == 'L' || pos.StartsWith("F:L");
                gap = Gaps.For(m, ls);
                if (ls && gap.Width < 130 * m.S)
                    gap = Gaps.For(m, false); // слева не помещается
            }
            if (gap.Width < 130 * m.S)
                gone = true;
            if (gone)
            {
                v.Bar.Vanish();
                v.Fx.Kill();
                v.Sig = "";
                if (hover == v)
                    hover = null;
                continue;
            }
            var sig = gap + "|" + light + "|" + m.S + "|" + pos;
            if (v.Pos != pos)
            {
                v.Pos = pos;
                v.Mid = 0;
                v.Key = "";
            }
            if (sig == v.Sig || (hover == v && v.Sig != ""))
                continue;
            v.Sig = sig;
            Render(v, gap, own);
        }
        bool any = false;
        foreach (var v in views.Values)
            any |= SenLayout(v);
        bool near = GlassOpen && glass.HwMode || views.Values.Any(q => q.SenHover);
        Hw.Want(any || near, near);
    }
}
