using System;
using System.Drawing;
using System.Globalization;
using System.Linq;

// Мышь: перетаскивание, клики, карточки и подсказки первого запуска
partial class App
{
    Glass glass;
    DateTime glassUsed;
    bool GlassOpen
    {
        get { return glass != null && !glass.IsDisposed && (glass.Open || glass.Growing); }
    }

    void MakeGlass()
    {
        if (glass == null || glass.IsDisposed)
        {
            glass = new Glass(this);
            glass.Prepare();
        }
    }

    // Слово можно перетащить мышью вдоль панели; у каждого экрана своё место
    void Dragged(View v, int dx, bool end)
    {
        if (v.M.Bar == IntPtr.Zero)
            return;
        var b = v.Bar.Box;
        if (!v.Drag)
        {
            v.Drag = true;
            v.DragX = b.X;
            v.Fx.Kill();
            if (GlassOpen)
                glass.Shut();
        }
        hoverTicks = -30;
        int x = Math.Max(v.M.BarR.X, Math.Min(v.DragX + dx, v.M.BarR.Right - b.Width));
        v.Bar.Box = new Rectangle(x, b.Y, b.Width, b.Height);
        v.Bar.Push((byte)v.Fade);
        if (!end)
            return;
        v.Drag = false;
        int c = x + b.Width / 2;
        Rectangle L = Gaps.For(v.M, true),
            R = Gaps.For(v.M, false);
        float S = v.M.S;
        Func<Rectangle, double> far = g =>
            g.Width < 130 * S ? 1e9
            : c < g.X ? g.X - c
            : c > g.Right ? c - g.Right
            : 0;
        bool left = far(L) < far(R);
        var q = left ? L : R;
        string side = left ? "L" : "R";
        string pos =
            Math.Abs(c - (q.X + q.Width / 2)) < 30 * S
                ? side
                : "F:"
                    + side
                    + ":"
                    + Math.Max(0, Math.Min(1, (c - q.X) / (double)q.Width)).ToString("0.000", CultureInfo.InvariantCulture);
        Store.Set("pos:" + v.M.Id, pos);
        v.Pos = "";
        v.Sig = "";
        Layout_();
        if (study != null)
            study.State(null);
    }

    // Один клик: следующее слово, два: стеклянные карточки
    // Левая кнопка: карточка этого слова. Правая: записать новые слова. Колёсико листает
    void WordClick(View v)
    {
        if (GlassOpen)
            glass.Shut();
        else
            OpenGlass(v);
    }

    void Leaf(View v, bool fwd)
    {
        if (GlassOpen)
        {
            glass.Shut();
            return;
        }
        note = "";
        bool tip = v.Tip.Shown_;
        Go(fwd);
        if (!tip)
            hoverTicks = 0;
        if (coach == 2)
            Lead(3);
    }

    // ---- первые шаги: подсказки над словом ждут, пока действие сделают ----
    DateTime greet = DateTime.MaxValue,
        coachTill;
    int coach;
    View coachAt;
    public bool Coach
    {
        get { return coach == 1; }
    }

    void Lead(int n)
    {
        if (coach == 0 && n != 1)
            return;
        coach = n;
        coachTill = DateTime.UtcNow.AddSeconds(n == 4 ? 9 : 120);
        CoachOff();
    }

    void CoachOff()
    {
        if (coachAt != null)
        {
            coachAt.Fx.Close();
            coachAt = null;
        }
    }

    public void Tour()
    {
        coach = 1;
        Lead(1);
        if (study != null)
            study.Close();
    }

    void CoachTick()
    {
        if (coach == 0)
            return;
        if (DateTime.UtcNow > coachTill)
        {
            coach = 0;
            CoachOff();
            return;
        }
        if (GlassOpen || study != null || modal)
        {
            if (coachAt != null)
            {
                coachAt.Fx.Kill();
                coachAt = null;
            }
            return;
        }
        var v =
            coachAt != null && coachAt.Bar.Shown_
                ? coachAt
                : hover
                    ?? views.Values.FirstOrDefault(q => q.Bar.Shown_ && q.M.Primary)
                    ?? views.Values.FirstOrDefault(q => q.Bar.Shown_);
        if (v == null || v.Drag || v.Fx.Closing)
            return;
        coachAt = v;
        bool bar = light;
        light = Light;
        try
        {
            if (coach == 1)
                Tip_(v, "Нажми на слово", "Откроется его карточка. Потяни её вправо, если знаешь, и влево, если нет.", "1 из 3");
            else if (coach == 2)
                Tip_(v, "Теперь покрути колёсико", "Придёт другое слово. Так можно листать вперёд и назад.", "2 из 3");
            else if (coach == 3)
                Tip_(v, "Нажми на слово колёсиком", "Откроется большое окно: упражнения, список слов и настройки.", "3 из 3");
            else
                Tip_(
                    v,
                    "Вот и всё",
                    "Правой кнопкой по слову можно записать новые слова, по карточке выбрать темы. Меню программы в значке у часов.",
                    ""
                );
        }
        finally
        {
            light = bar;
        }
    }

    // Карточка открывается, только когда большое окно закрылось и стекло больше не движется
    bool clearing;

    async System.Threading.Tasks.Task<bool> Clear()
    {
        if (clearing)
            return false;
        if (study == null)
            return true;
        clearing = true;
        try
        {
            study.Quick = true;
            study.Close();
            for (int i = 0; i < 60 && (study != null || GlassOpen); i++)
                await System.Threading.Tasks.Task.Delay(50);
            await System.Threading.Tasks.Task.Delay(100);
            return study == null && !GlassOpen;
        }
        finally
        {
            clearing = false;
        }
    }

    async void OpenGlass(View v)
    {
        if (GlassOpen)
        {
            glass.Shut();
            return;
        }
        v.Fx.Kill();
        hoverTicks = -30;
        due = DateTime.UtcNow.AddSeconds(Interval);
        glassUsed = DateTime.UtcNow;
        if (!await Clear())
            return;
        MakeGlass();
        glass.Pop(v.M, v.Bar.Box, card, Store.Get("lang", "both") != "en" && exD != "" ? exD : exE);
        if (coach == 1)
            popped = true;
    }

    bool popped;
}
