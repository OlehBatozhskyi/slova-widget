using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

// Меню значка
partial class App
{
    // ---- меню ----
    void BuildMenu()
    {
        var it = tray.ContextMenuStrip.Items;
        it.Clear();
        it.Add("Карточки и упражнения", null, (s, e) => OpenStudy());
        it.Add(new ToolStripSeparator());
        it.Add("Добавить слово…", null, (s, e) => Modal(() => new AddForm()));
        it.Add("Импорт из Anki (.txt)…", null, (s, e) => Import());
        it.Add("Открыть мои слова", null, (s, e) => Process.Start("notepad.exe", "\"" + Store.OwnFile + "\""));
        it.Add("Открыть готовый список", null, (s, e) => Process.Start("notepad.exe", "\"" + Store.BaseFile + "\""));
        it.Add(new ToolStripSeparator());
        it.Add(
            Radio(
                "Вид",
                "style",
                DefStyle,
                "two",
                "Пример и перевод",
                "full",
                "Примеры на двух языках",
                "words",
                "Только слова в одну строку"
            )
        );
        it.Add(Radio("Перевод", "mode", "now", "now", "Сразу видно", "hover", "По наведению мыши"));
        it.Add(
            Radio("Языки", "lang", "both", "both", "Немецкий и английский", "de", "Только немецкий", "en", "Только английский")
        );
        it.Add(
            Radio(
                "Менять слово каждые",
                "interval",
                "60",
                "15",
                "15 секунд",
                "30",
                "30 секунд",
                "60",
                "1 минуту",
                "120",
                "2 минуты",
                "300",
                "5 минут"
            )
        );
        it.Add(Check("Показывать пример", "example"));
        it.Add(Check("Карточка при наведении", "tip"));
        it.Add(Check("Сдвигать надпись (защита OLED)", "drift", false));
        var ms = new ToolStripMenuItem("Экраны");
        int n = 1;
        foreach (var m in Mon.All())
        {
            ms.DropDownItems.Add(
                Check("Экран " + n++ + ": " + m.R.Width + "×" + m.R.Height + (m.Primary ? " (основной)" : ""), "mon:" + m.Id)
            );
            ms.DropDownItems.Add(Radio("     Место", "pos:" + m.Id, "R", "R", "Справа от значков", "L", "Слева от «Пуска»"));
        }
        it.Add(ms);
        it.Add(new ToolStripSeparator());
        int k = Store.Cards.Count(c => c.Known);
        it.Add(
            "Начать всё заново (знакомых: " + k + " из " + Store.Cards.Count + ")",
            null,
            (s, e) =>
            {
                if (
                    MessageBox.Show("Сбросить отметки «знаю» и счётчики у всех слов?", "Слова", MessageBoxButtons.YesNo)
                    == DialogResult.Yes
                )
                {
                    Store.ResetKnown();
                    Go(true);
                }
            }
        );
        var au = new ToolStripMenuItem("Запускать вместе с Windows") { Checked = Autostart };
        au.Click += (s, e) => Autostart = !Autostart;
        it.Add(au);
        it.Add(Check("Обновляться автоматически", "autoupdate"));
        it.Add("Проверить обновления (версия " + Updater.Current.ToString(3) + ")", null, (s, e) => CheckUpdate(true));
        it.Add("Выход", null, (s, e) => Quit());
        MenuLook.Apply(tray.ContextMenuStrip, Light, Mon.ScaleAtCursor());
    }

    ToolStripMenuItem Check(string text, string key, bool def = true)
    {
        var i = new ToolStripMenuItem(text) { Checked = Store.On(key, def) };
        i.Click += (s, e) =>
        {
            Store.Set(key, Store.On(key, def) ? "0" : "1");
            Redo();
        };
        return i;
    }

    ToolStripMenuItem Radio(string text, string key, string def, params string[] o)
    {
        var r = new ToolStripMenuItem(text);
        for (int i = 0; i < o.Length; i += 2)
        {
            var val = o[i];
            var q = new ToolStripMenuItem(o[i + 1]) { Checked = Store.Get(key, def) == val };
            q.Click += (s, e) =>
            {
                Store.Set(key, val);
                if (key == "lang")
                    Go(true);
                due = DateTime.UtcNow.AddSeconds(Interval);
                Redo();
            };
            r.DropDownItems.Add(q);
        }
        return r;
    }

    void Redo()
    {
        foreach (var v in views.Values)
            v.Sig = "";
        Layout_();
    }

    void Modal(Func<Form> f)
    {
        if (modal)
            return;
        modal = true;
        try
        {
            using (var d = f())
                d.ShowDialog();
        }
        finally
        {
            modal = false;
            if (study != null)
                study.State(null);
        }
    }

    public void Import()
    {
        if (modal)
            return;
        string file;
        using (
            var d = new OpenFileDialog
            {
                Title = "Файл, экспортированный из Anki",
                Filter = "Текст из Anki (*.txt)|*.txt;*.tsv;*.csv|Все файлы|*.*",
            }
        )
        {
            if (d.ShowDialog() != DialogResult.OK)
                return;
            file = d.FileName;
        }
        List<string[]> rows;
        try
        {
            rows = Anki.Read(file);
        }
        catch (IOException e)
        {
            MessageBox.Show(e.Message, "Слова");
            return;
        }
        if (rows.Count == 0)
        {
            MessageBox.Show(
                "Карточек в файле не нашлось. В Anki выбери «Экспорт» и формат «Записи в виде простого текста (.txt)».",
                "Слова"
            );
            return;
        }
        Modal(() => new ImportForm(rows));
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool Autostart
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("SlovaWidget") != null;
        }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (value)
                    k.SetValue("SlovaWidget", "\"" + Application.ExecutablePath + "\"");
                else
                    k.DeleteValue("SlovaWidget", false);
        }
    }
}
