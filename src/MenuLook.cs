using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Меню как в Windows 11: тёмное или светлое, скруглённые углы, мягкая подсветка строки
class MenuLook : ToolStripProfessionalRenderer
{
    readonly bool L;

    MenuLook(bool light)
    {
        L = light;
        RoundedEdges = false;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);

    Color Bg
    {
        get { return L ? Color.FromArgb(249, 249, 249) : Color.FromArgb(44, 44, 44); }
    }
    Color Fg
    {
        get { return L ? Color.FromArgb(27, 27, 27) : Color.White; }
    }
    static readonly HashSet<ToolStripDropDown> done = new HashSet<ToolStripDropDown>();

    public static void Apply(ToolStripDropDown m, bool light, float S)
    {
        m.Renderer = new MenuLook(light);
        m.Font = new Font("Segoe UI", 12.5f * S, GraphicsUnit.Pixel);
        m.Padding = new Padding(4);
        m.BackColor = ((MenuLook)m.Renderer).Bg;
        var mm = m as ToolStripDropDownMenu;
        if (done.Add(m))
            m.HandleCreated += (s, e) =>
            {
                int r = 2;
                try
                {
                    DwmSetWindowAttribute(m.Handle, 33, ref r, 4);
                }
                catch { }
            };
        foreach (ToolStripItem i in m.Items)
        {
            i.ForeColor = ((MenuLook)m.Renderer).Fg;
            if (!(i is ToolStripSeparator))
                i.Padding = new Padding(2, (int)(4 * S), 2, (int)(4 * S));
            var q = i as ToolStripMenuItem;
            if (q != null && q.HasDropDownItems)
                Apply(q.DropDown, light, S);
        }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using (var b = new SolidBrush(Bg))
            e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected)
            return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = Paint_.Round(new RectangleF(3, 1, e.Item.Width - 7, e.Item.Height - 3), 8))
        using (var b = new SolidBrush(L ? Color.FromArgb(238, 238, 238) : Color.FromArgb(58, 58, 58)))
            e.Graphics.FillPath(b, p);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using (var p = new Pen(L ? Color.FromArgb(225, 225, 225) : Color.FromArgb(66, 66, 66)))
            e.Graphics.DrawLine(p, 0, e.Item.Height / 2, e.Item.Width, e.Item.Height / 2);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Fg;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float x = r.X + r.Width / 2f,
            y = r.Y + r.Height / 2f,
            k = r.Height / 16f;
        using (var p = new Pen(Fg, 1.4f * k))
            e.Graphics.DrawLines(
                p,
                new[] { new PointF(x - 4.5f * k, y), new PointF(x - 1.5f * k, y + 3 * k), new PointF(x + 4.5f * k, y - 3.5f * k) }
            );
    }
}
