using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Связь с большим окном: открыть, закрыть, настройки
partial class App
{
    bool newTopics;

    public void GlassClosed()
    {
        if (newTopics)
        {
            newTopics = false;
            Go(true);
        }
        if (popped)
        {
            popped = false;
            if (coach == 1)
                Lead(2);
        }
        glassUsed = DateTime.UtcNow;
        due = DateTime.UtcNow.AddSeconds(Interval);
    }

    public bool Idle
    {
        get { return hover == null && study == null && !GlassOpen; }
    }
    Study study;
    volatile bool wantOpen;
    public bool Light
    {
        get
        {
            var t = Store.Get("theme", "auto");
            return t == "auto" ? light : t == "light";
        }
    }

    // Слово на том же экране, что и окно: из него окно вырастает и в него уходит
    View Origin(Rectangle at)
    {
        var d = Screen.FromRectangle(at).DeviceName;
        return views.Values.FirstOrDefault(v => v.Bar.Shown_ && v.M.Dev == d);
    }

    // Окно закрывают: стекло встаёт на его место и стекает в слово
    public bool Shrink(Study s, Action gone)
    {
        var v = Origin(s.Bounds);
        if (v == null || GlassOpen || glass == null || !glass.Ready)
            return false;
        glassUsed = DateTime.UtcNow;
        return glass.Sink(v.M, v.Bar.Box, s, gone);
    }

    public void AskOpen()
    {
        wantOpen = true;
    }

    public void OpenStudy()
    {
        if (study == null || study.IsDisposed)
        {
            if (GlassOpen)
            {
                wantOpen = true;
                return;
            }
            foreach (var q in views.Values)
            {
                q.Fx.Kill();
                q.SenFx.Kill();
            }
            hoverTicks = -30;
            Native.DwmFlush();
            if (coach > 0)
                Lead(4);
            study = new Study(this);
            study.Icon = MakeIcon(true);
            study.FormClosed += (s, e) =>
            {
                study = null;
                if (coach == 4)
                    coachTill = DateTime.UtcNow.AddSeconds(9);
            };
            var v = Origin(study.Bounds);
            if (v == null)
            {
                study.Show();
            }
            else
            {
                MakeGlass();
                glassUsed = DateTime.UtcNow;
                if (!glass.Grow(v.M, v.Bar.Box, study))
                    study.Show();
            }
            if (v == null || study.Visible && !study.Hidden_)
            {
                study.Activate();
                Native.SetForegroundWindow(study.Handle);
            }
            return;
        }
        if (study.WindowState == FormWindowState.Minimized)
            study.WindowState = FormWindowState.Normal;
        study.Activate();
        Native.SetForegroundWindow(study.Handle);
    }

    public void Notice(string t)
    {
        if (study != null)
            study.Toast(t);
        else
            tray.ShowBalloonTip(5000, "Слова", t, ToolTipIcon.None);
    }

    public void SetOpt(string key, string val)
    {
        if (key == "autostart")
        {
            Autostart = val == "1";
            return;
        }
        if (
            !Regex.IsMatch(
                key,
                "^(style|mode|lang|interval|example|drift|tip|autoupdate|mon:.+|pos:.+|sens:.+|levels|levelsEn|kinds|topics|theme|tint)$"
            )
        )
            return;
        if (
            (key == "levels" || key == "levelsEn") && !Regex.IsMatch(val, "^[ABC][12](,[ABC][12])*$")
            || key == "topics" && !Regex.IsMatch(val, "^$|^[a-z0-9]+(,[a-z0-9]+)*$")
            || key == "kinds" && !Regex.IsMatch(val, "^[wef](,[wef])*$")
        )
            return;
        if (
            key == "theme" && !Regex.IsMatch(val, "^(auto|dark|light)$")
            || key == "tint" && !Regex.IsMatch(val, "^(none|sky|violet|rose|amber|mint|graphite)$")
        )
            return;
        if (key == "theme" || key == "tint")
        {
            Store.Set(key, val);
            Backdrop.Tone(Store.Get("tint", "none"));
            if (study != null)
                study.Theme();
            return;
        }
        if (key.StartsWith("sens:") && !Regex.IsMatch(val, "^$|^(ct|cl|gt|gl|vr|rm)(,(ct|cl|gt|gl|vr|rm))*$"))
            return;
        if (key.StartsWith("pos:") && val != "L" && val != "R")
            return;
        Store.Set(key, val.Replace("\n", "").Replace("\r", ""));
        if (key == "topics")
        {
            Store.Cut();
            if (GlassOpen)
                newTopics = true; // слово на панели сменится, когда карточка закроется
            else
                Go(true);
        }
        if (key == "lang" || key == "levels" || key == "levelsEn" || key == "kinds")
            Go(true);
        due = DateTime.UtcNow.AddSeconds(Interval);
        Redo();
    }

    public object[] Monitors()
    {
        int n = 1;
        return Mon.All()
            .Select(m =>
                (object)
                    new Dictionary<string, object>
                    {
                        { "id", m.Id },
                        { "name", "Экран " + n++ + ": " + m.R.Width + "×" + m.R.Height + (m.Primary ? " (основной)" : "") },
                        { "on", Store.On("mon:" + m.Id, true) },
                        { "sens", Sens(m) },
                        { "pos", Store.Get("pos:" + m.Id, "R").Substring(0, 1) },
                    }
            )
            .ToArray();
    }

    public bool AutoRun
    {
        get { return Autostart; }
    }

    public void Refresh_()
    {
        Go(true);
    }

    static Icon MakeIcon(bool big = false)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            return new Icon(s, big ? new Size(48, 48) : SystemInformation.SmallIconSize);
    }
}
