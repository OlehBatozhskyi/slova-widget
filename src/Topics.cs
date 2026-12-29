using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

// Темы: готовые приходят с программой (topics.txt внутри неё), свои лежат рядом с данными в my-topics.txt.
// Строка своей темы: код, название и карточки через табуляцию; «+» добавлена, «-» убрана из готовой темы
class Topic
{
    public string Id,
        Name;
    public bool Own;
    public HashSet<string> Words = new HashSet<string>(), // готовый состав, немецкие слова
        Add = new HashSet<string>(),
        Del = new HashSet<string>();

    public bool Has(Card c)
    {
        return Add.Contains(c.Key) || !c.Own && Words.Contains(c.De) && !Del.Contains(c.Key);
    }
}

static class Topics
{
    public static List<Topic> All = new List<Topic>();
    static string File_
    {
        get { return Path.Combine(Store.Dir, "my-topics.txt"); }
    }

    public static void Load()
    {
        All = new List<Topic>();
        foreach (var l in Web.Text("topics.txt").Replace("\r", "").Split('\n'))
        {
            var p = l.TrimStart('\uFEFF').Split('|');
            if (p.Length == 3 && l[0] != '#')
                All.Add(
                    new Topic
                    {
                        Id = p[0].Trim(),
                        Name = p[1].Trim(),
                        Words = new HashSet<string>(p[2].Split(';').Select(x => x.Trim())),
                    }
                );
        }
        try
        {
            if (File.Exists(File_))
                foreach (var l in File.ReadAllLines(File_))
                {
                    var p = l.TrimStart('\uFEFF').Split('\t');
                    if (p.Length < 2 || p[0] == "")
                        continue;
                    var t = All.FirstOrDefault(x => x.Id == p[0]);
                    if (t == null)
                        All.Add(t = new Topic { Id = p[0], Own = true });
                    if (t.Own)
                        t.Name = p[1];
                    foreach (var k in p.Skip(2).Where(x => x.Length > 1))
                        (k[0] == '-' ? t.Del : t.Add).Add(k.Substring(1));
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        sel = null;
    }

    static void Save()
    {
        sel = null;
        try
        {
            File.WriteAllLines(
                File_,
                All.Where(t => t.Own || t.Add.Count + t.Del.Count > 0)
                    .Select(t =>
                        string.Join(
                            "\t",
                            new[] { t.Id, t.Name }.Concat(t.Add.Select(k => "+" + k)).Concat(t.Del.Select(k => "-" + k))
                        )
                    )
                    .ToArray(),
                new UTF8Encoding(true)
            );
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // Выбранные темы. Пусто: показывается всё
    static List<Topic> sel;
    static string selOf;

    public static List<Topic> Selected
    {
        get
        {
            var s = Store.Get("topics", "");
            if (sel == null || s != selOf)
            {
                var ids = s.Split(',');
                sel = All.Where(t => ids.Contains(t.Id)).ToList();
                selOf = s;
            }
            return sel;
        }
    }

    public static bool Picked(Card c)
    {
        var s = Selected;
        return s.Count == 0 || s.Any(t => t.Has(c));
    }

    // Карточку положили в выбранную тему сами: её уровень уже не важен
    public static bool Forced(Card c)
    {
        return Selected.Any(t => t.Add.Contains(c.Key));
    }

    static string Clean(string s)
    {
        s = (s ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length > 40 ? s.Substring(0, 40).Trim() : s;
    }

    public static void Do(string op, string id, string name, IEnumerable<string> keys)
    {
        var t = All.FirstOrDefault(x => x.Id == id);
        name = Clean(name);
        if (op == "new")
        {
            if (t != null || name == "" || !System.Text.RegularExpressions.Regex.IsMatch(id ?? "", "^m[a-z0-9]{1,20}$"))
                return;
            All.Add(
                t = new Topic
                {
                    Id = id,
                    Name = name,
                    Own = true,
                }
            );
        }
        if (t == null)
            return;
        if (op == "ren" && t.Own && name != "")
            t.Name = name;
        else if (op == "del" && t.Own)
            All.Remove(t);
        else if (op == "add" || op == "new")
            foreach (var c in Cards(keys))
            {
                t.Del.Remove(c.Key);
                t.Add.Add(c.Key);
            }
        else if (op == "rem")
            foreach (var c in Cards(keys))
            {
                t.Add.Remove(c.Key);
                if (t.Words.Contains(c.De))
                    t.Del.Add(c.Key);
            }
        Save();
    }

    static List<Card> Cards(IEnumerable<string> keys)
    {
        var k = new HashSet<string>(keys ?? new string[0]);
        return Store.Cards.Where(c => k.Contains(c.Key)).ToList();
    }

    // Новое слово при выбранных темах должно попадаться: кладём его в выбранную тему, лучше в свою. Возвращает её название
    public static string Catch(Card c)
    {
        var s = Selected;
        if (s.Count == 0 || c == null)
            return "";
        var t = s.FirstOrDefault(x => x.Add.Contains(c.Key)) ?? s.FirstOrDefault(x => x.Own) ?? s[0];
        if (t.Del.Remove(c.Key) | t.Add.Add(c.Key))
            Save();
        return t.Name;
    }

    // Карточку изменили (now пустое: удалили)
    public static void Move(string old, string now)
    {
        if (old == now)
            return;
        bool hit = false;
        foreach (var t in All)
        foreach (var s in new[] { t.Add, t.Del })
            if (s.Remove(old))
            {
                hit = true;
                if (now != null)
                    s.Add(now);
            }
        if (hit)
            Save();
    }
}
