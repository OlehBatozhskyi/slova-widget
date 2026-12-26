using System;
using System.Collections.Generic;
using System.Windows.Forms;

partial class App : ApplicationContext
{
    readonly Dictionary<string, View> views = new Dictionary<string, View>();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Timer timer = new Timer { Interval = 60 };
    readonly Random rnd = new Random();
    Card card;
    bool exEn,
        light;
    string note = "";
    View hover;
    int tick,
        hoverTicks;
    DateTime due,
        nextCheck = DateTime.UtcNow.AddSeconds(20);
    bool modal,
        checking,
        restart;
    public bool Relaunch;
    volatile int upd;
    volatile string updErr;
    bool updLoud; // 1 новая версия на месте, 2 обновлений нет, 3 ошибка

    public App()
    {
        Store.Init();
        Gaps.Start();
        Backdrop.Tone(Store.Get("tint", "none"));
        if (Store.Fresh)
        {
            Store.Set("hello", "0");
            Store.Set("levels", "A1,A2");
            Store.Set("levelsEn", "A1,A2");
            greet = DateTime.UtcNow.AddSeconds(2.5);
        }
        tray.Icon = MakeIcon();
        tray.Text = "Слова на панели задач";
        tray.Visible = true;
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Opening += (s, e) =>
        {
            BuildMenu();
            e.Cancel = false;
        };
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                OpenStudy();
        };
        BuildMenu();
        Updater.Clean();
        if (Autostart)
            Autostart = true; // путь мог поменяться
        Go(true);
        timer.Tick += (s, e) => Tick();
        timer.Start();
        if (Store.Get("layout", "") != "2")
        {
            Store.Set("layout", "2");
            Store.Set("drift", "0");
        } // слово теперь стоит посередине
        if (!Store.On("shortcut", false) && Shortcut.Make())
            Store.Set("shortcut", "1"); // один раз; удалённый не возвращаем
    }
}
