using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

class ImportForm : Dlg
{
    public ImportForm(List<string[]> rows)
        : base("Импорт из Anki")
    {
        var g = Anki.Guess(rows);
        var cb = new ComboBox[g.Length];
        Wide(
            new Label
            {
                AutoSize = true,
                MaximumSize = new Size(560, 0),
                Text = "Карточек в файле: " + rows.Count + ". Проверь, где какой язык:",
                Margin = new Padding(3, 3, 3, 8),
            }
        );
        for (int i = 0; i < g.Length; i++)
        {
            cb[i] = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
            cb[i]
                .Items.AddRange(
                    new object[] { "Не брать", "Немецкий", "Английский", "Русский", "Пример (нем.)", "Пример (англ.)" }
                );
            cb[i].SelectedIndex = g[i];
            var ex = rows.Where(r => i < r.Length && r[i] != "")
                .Take(2)
                .Select(r => r[i].Length > 60 ? r[i].Substring(0, 60) + "…" : r[i])
                .ToArray();
            Row(ex.Length == 0 ? "(пусто)" : string.Join("\n", ex), cb[i]);
        }
        var info = new Label { AutoSize = true, MaximumSize = new Size(560, 0) };
        Wide(info);
        Wide(
            Btn(
                "Импортировать",
                (s, e) =>
                {
                    var map = cb.Select(x => x.SelectedIndex).ToArray();
                    if (!map.Contains(1) && !map.Contains(2))
                    {
                        info.Text = "Укажи, где немецкое или английское слово.";
                        return;
                    }
                    if (map.Where(x => x > 0).GroupBy(x => x).Any(q => q.Count() > 1))
                    {
                        info.Text = "Один и тот же язык выбран дважды.";
                        return;
                    }
                    try
                    {
                        int n = Store.AddOwn(Anki.Make(rows, map));
                        MessageBox.Show(this, "Добавлено: " + n + ". Повторы пропущены.", "Слова");
                        Close();
                    }
                    catch (Exception x)
                    {
                        info.Text = "Не сохранилось: " + x.Message;
                    }
                }
            )
        );
        ResumeLayout(true);
    }
}
