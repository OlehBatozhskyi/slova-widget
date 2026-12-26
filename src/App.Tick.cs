using System;
using System.Linq;
using System.Threading;

// Смена слова, обновления и главный такт
partial class App
{
    int Interval
    {
        get
        {
            int n;
            return int.TryParse(Store.Get("interval", "60"), out n) && n >= 5 ? n : 60;
        }
    }
    bool Both
    {
        get { return Store.Get("lang", "both") == "both"; }
    }

    string exD = "",
        exE = "";

    void Go(bool fwd)
    {
        var c = fwd ? Store.Next() : Store.Prev();
        card = c;
        exD = Smart.Pick(c, "de", c.ExDe);
        exE = Smart.Pick(c, "en", c.ExEn);
        if (Both)
        {
            var tw = Smart.Twin(c, exD);
            if (tw != "")
                exE = tw;
        }
        exEn = Store.Get("lang", "both") == "en" || (Both && rnd.Next(2) == 0);
        due = DateTime.UtcNow.AddSeconds(Interval);
        foreach (var v in views.Values)
        {
            v.Sig = "";
            v.Fade = 255;
            v.Dir = fwd ? 1 : -1;
            if (hover == null)
            {
                v.Off = rnd.NextDouble();
                v.Dy = rnd.Next(-2, 3);
            }
        }
        if (hover != null)
            hoverTicks = 100;
        Layout_();
    }

    public void CheckUpdate(bool loud)
    {
        if (restart)
            return;
        updLoud |= loud;
        if (checking)
            return;
        checking = true;
        nextCheck = DateTime.UtcNow.AddHours(6);
        ThreadPool.QueueUserWorkItem(_ =>
        {
            int u;
            try
            {
                u = Updater.Fetch() ? 1 : 2;
            }
            catch (Exception e)
            {
                updErr = e.Message;
                u = 3;
            }
            Updater.Log(
                u == 1 ? "новая версия скачана"
                : u == 2 ? "новой версии нет"
                : updErr
            );
            upd = u;
        });
    }

    void UpdateTick()
    {
        if (upd != 0)
        {
            int u = upd;
            upd = 0;
            checking = false;
            if (u == 3)
                nextCheck = DateTime.UtcNow.AddMinutes(10); // сеть или GitHub подвели: пробуем снова скоро
            if (u == 1)
            {
                restart = true;
                if (study != null)
                    Notice("Обновление готово. Оно включится, когда закроешь это окно.");
            }
            else if (updLoud)
                Notice(u == 2 ? "У тебя последняя версия." : "Не удалось обновиться: " + updErr);
            updLoud = false;
        }
        if (wantOpen && !GlassOpen)
        {
            wantOpen = false;
            OpenStudy();
        }
        if (restart && !modal && Idle)
        {
            Relaunch = true;
            Quit();
            return;
        }
        if (!restart && DateTime.UtcNow >= nextCheck)
        {
            nextCheck = DateTime.UtcNow.AddHours(6);
            if (Store.On("autoupdate", true))
                CheckUpdate(false);
        }
    }

    void Quit()
    {
        if (study != null)
        {
            study.Quick = true;
            study.Close();
        }
        if (glass != null)
            glass.Dispose();
        timer.Stop();
        tray.Visible = false;
        ExitThread();
    }

    void Tick()
    {
        tick++;
        UpdateTick();
        if (Relaunch)
            return;
        InboxTick();
        if (DateTime.UtcNow > greet)
        {
            greet = DateTime.MaxValue;
            if (study == null)
                wantOpen = true;
        }
        CoachTick();
        foreach (var v in views.Values)
            if (v.Fade < 255 && v.Bar.Shown_)
            {
                v.Fade = Math.Min(255, v.Fade + 40);
                v.Bar.Push((byte)v.Fade);
            }
        if (hover == null && !modal && !GlassOpen && DateTime.UtcNow >= due)
        {
            note = "";
            Go(true);
        }
        if (tick % 5 == 0 && Pulse.Running == 0)
            Layout_();
        foreach (var v in views.Values)
            if (v.Bar.Shown_ && v.M.Bar != IntPtr.Zero && Under(v.Bar.Handle, v.M.Bar))
                v.Bar.Raise();
        foreach (var v in views.Values)
            if (v.Sen.Shown_ && v.M.Bar != IntPtr.Zero && Under(v.Sen.Handle, v.M.Bar))
                v.Sen.Raise();
        if (GlassOpen && glass.HwMode && hwSent != Hw.Stamp)
        {
            hwSent = Hw.Stamp;
            glass.Live(Hw.Now);
        }
        Native.PT p;
        Native.GetCursorPos(out p);
        foreach (var v in views.Values)
        {
            bool on = v.Sen.Shown_ && v.Sen.Box.Contains(p.X, p.Y);
            if (on != v.SenHover)
            {
                v.SenHover = on;
                v.SenTicks = 0;
                if (!on)
                    v.SenFx.Close();
                SenLayout(v);
                if (on)
                    Hw.Want(true, true);
            }
            if (on && ++v.SenTicks > 3 && !GlassOpen && coach == 0 && Store.On("tip", true))
                ShowCharts(v);
        }
        var h = views.Values.FirstOrDefault(v => v.Bar.Shown_ && v.Bar.Box.Contains(p.X, p.Y));
        if (h != hover)
        {
            if (hover != null)
            {
                if (coach == 0)
                    hover.Fx.Close();
                note = "";
                if (due < DateTime.UtcNow.AddSeconds(5))
                    due = DateTime.UtcNow.AddSeconds(5);
            }
            if (hover != null)
                hover.Sig = "";
            hover = h;
            hoverTicks = 0;
            if (hover != null)
                hover.Sig = "";
            Layout_();
        }
        if (hover != null)
        {
            if (++hoverTicks > 14 && glass == null && Pulse.Running == 0)
                MakeGlass(); // готовим карточки заранее, но не посреди анимации подсказки
            glassUsed = DateTime.UtcNow;
            if (hoverTicks > 3 && Store.On("tip", true) && !GlassOpen && coach == 0)
                ShowTip(hover);
        }
        if (glass != null)
        {
            glass.Watch();
            if (!glass.Open && DateTime.UtcNow - glassUsed > TimeSpan.FromMinutes(10))
            {
                glass.Dispose();
                glass = null;
            }
        }
    }

    static bool Under(IntPtr me, IntPtr bar)
    {
        int n = 0;
        for (var h = Native.GetWindow(me, 3); h != IntPtr.Zero && n++ < 1000; h = Native.GetWindow(h, 3))
            if (h == bar)
                return true;
        return false;
    }
}
