using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

class Dlg : Form
{
    protected TableLayoutPanel P = new TableLayoutPanel
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        ColumnCount = 2,
        Padding = new Padding(12),
        Location = new Point(0, 0),
    };

    protected Dlg(string title)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = title;
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Controls.Add(P);
    }

    protected void Row(string label, Control c)
    {
        P.Controls.Add(
            new Label
            {
                Text = label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                MaximumSize = new Size(330, 0),
                Margin = new Padding(3, 6, 12, 6),
            }
        );
        P.Controls.Add(c);
    }

    protected void Wide(Control c)
    {
        P.Controls.Add(c);
        P.SetColumnSpan(c, 2);
    }

    protected static Button Btn(string t, EventHandler h)
    {
        var b = new Button
        {
            Text = t,
            AutoSize = true,
            Padding = new Padding(8, 3, 8, 3),
        };
        b.Click += h;
        return b;
    }
}

class AddForm : Dlg
{
    readonly TextBox[] t = new TextBox[5];
    readonly Label info = new Label
    {
        AutoSize = true,
        MaximumSize = new Size(440, 0),
        Margin = new Padding(3, 6, 3, 6),
    };

    public AddForm()
        : base("Добавить слово")
    {
        var n = new[] { "Немецкий", "Английский", "Русский", "Пример (нем.)", "Пример (англ.)" };
        for (int i = 0; i < 5; i++)
        {
            t[i] = new TextBox { Width = 320, Margin = new Padding(3, 5, 3, 5) };
            Row(n[i], t[i]);
        }
        info.Text =
            "Впиши слово на любом языке и нажми «Перевести»: пустые поля заполнятся из интернета (MyMemory). Проверь перевод перед сохранением.";
        Wide(info);
        var f = new FlowLayoutPanel { AutoSize = true };
        Button tr = null;
        tr = Btn("Перевести", (s, e) => Fill(tr));
        f.Controls.Add(tr);
        var ok = Btn("Сохранить", (s, e) => Save());
        f.Controls.Add(ok);
        AcceptButton = ok;
        Wide(f);
        ResumeLayout(true);
    }

    void Save()
    {
        var c = new Card
        {
            De = t[0].Text.Trim(),
            En = t[1].Text.Trim(),
            Ru = t[2].Text.Trim(),
            ExDe = t[3].Text.Trim(),
            ExEn = t[4].Text.Trim(),
        };
        if (c.De == "" && c.En == "")
        {
            info.Text = "Нужно немецкое или английское слово.";
            return;
        }
        try
        {
            if (Store.AddOwn(new[] { c }) == 0)
            {
                info.Text = "Такое слово уже есть в списке.";
                return;
            }
        }
        catch (Exception e)
        {
            info.Text = "Не сохранилось: " + e.Message;
            return;
        }
        foreach (var x in t)
            x.Clear();
        t[0].Focus();
        info.Text = "Сохранено. Можно вписать следующее.";
    }

    void Fill(Button b)
    {
        var codes = new[] { "de", "en", "ru" };
        int from = Array.FindIndex(t, 0, 3, x => x.Text.Trim() != "");
        if (from < 0)
        {
            info.Text = "Сначала впиши слово в одно из трёх полей.";
            return;
        }
        var word = t[from].Text.Trim();
        var need = Enumerable.Range(0, 3).Where(i => t[i].Text.Trim() == "").ToArray();
        if (need.Length == 0)
            return;
        b.Enabled = false;
        info.Text = "Ищу перевод…";
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var res = new Dictionary<int, string>();
            string err = null;
            try
            {
                foreach (var i in need)
                    res[i] = Net.Translate(word, codes[from], codes[i]);
            }
            catch (Exception e)
            {
                err = e.Message;
            }
            try
            {
                BeginInvoke(
                    (Action)(
                        () =>
                        {
                            b.Enabled = true;
                            foreach (var r in res)
                                if (t[r.Key].Text.Trim() == "")
                                    t[r.Key].Text = r.Value;
                            info.Text =
                                err != null ? "Перевод не получен: " + err : "Готово. Проверь перевод и артикль, потом сохрани.";
                        }
                    )
                );
            }
            catch (InvalidOperationException) { }
        });
    }
}
