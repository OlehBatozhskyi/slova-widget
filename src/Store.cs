using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

class Card
{
    public string De = "",
        En = "",
        Ru = "",
        ExDe = "",
        ExEn = "",
        Level = "",
        Kind = "",
        Family = "",
        Note = "",
        ExRu = "",
        LevelEn = "";
    public string[] Info = new string[0]; // разбор слова из чата, те же поля, что в info.txt после самого слова
    public bool Own,
        Known,
        Active,
        Wish;
    public int Shows;
    public string Key
    {
        get { return (De + "|" + En + "|" + (De == "" && En == "" ? Ru : "")).ToLowerInvariant(); }
    }

    static string C(string s)
    {
        return (s ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();
    }

    public string ToLine()
    {
        var a = string.Join(" | ", C(De), C(En), C(Ru), C(ExDe), C(ExEn));
        if (Level == "" && ExRu == "" && Info.Length == 0)
            return a;
        a = string.Join(" | ", a, C(Level), C(Kind), C(Family), C(Note), C(LevelEn));
        if (ExRu != "" || Info.Length > 0)
            a += " | " + C(ExRu);
        return Info.Length == 0 ? a : a + " | " + string.Join(" | ", Info.Select(C));
    }

    public void Tags(Card c)
    {
        Level = c.Level;
        Kind = c.Kind;
        Family = c.Family;
        Note = c.Note;
        LevelEn = c.LevelEn;
    }

    public static Card Parse(string line)
    {
        line = line.Trim().TrimStart('\uFEFF');
        if (line == "" || line[0] == '#')
            return null;
        var p = line.Split('|').Select(x => x.Trim()).ToArray();
        Func<int, string> g = i => i < p.Length ? p[i] : "";
        var c = new Card
        {
            De = g(0),
            En = g(1),
            Ru = g(2),
            ExDe = g(3),
            ExEn = g(4),
            Level = g(5),
            Kind = g(6),
            Family = g(7),
            Note = g(8),
            LevelEn = g(9),
            ExRu = g(10),
            Info = p.Skip(11).Any(x => x != "") ? Enumerable.Range(11, 7).Select(g).ToArray() : new string[0],
        };
        return c.De == "" && c.En == "" ? null : c;
    }
}

static class Store
{
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SlovaWidget");
    public static string BaseFile
    {
        get { return Path.Combine(Dir, "words.txt"); }
    }
    public static string OwnFile
    {
        get { return Path.Combine(Dir, "my-words.txt"); }
    }
    static string ProgFile
    {
        get { return Path.Combine(Dir, "progress.txt"); }
    }
    static string SetFile
    {
        get { return Path.Combine(Dir, "settings.txt"); }
    }
    public static string StudyFile
    {
        get { return Path.Combine(Dir, "study.json"); }
    }
    static readonly UTF8Encoding Utf = new UTF8Encoding(true);

    public static List<Card> Cards = new List<Card>();
    static DateTime stampA,
        stampB;
    static Dictionary<string, string> set = new Dictionary<string, string>();
    static readonly Random rnd = new Random();
    static readonly List<Card> hist = new List<Card>();
    static int hi = -1;
    static bool takeOwn = true;

    public static string Get(string k, string d)
    {
        string v;
        return set.TryGetValue(k, out v) ? v : d;
    }

    public static bool On(string k, bool d)
    {
        return Get(k, d ? "1" : "0") == "1";
    }

    public static void Set(string k, string v)
    {
        set[k] = v;
        Safe(() => File.WriteAllLines(SetFile, set.Select(x => x.Key + "=" + x.Value).ToArray(), Utf));
    }

    static void Safe(Action a)
    {
        try
        {
            a();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static bool Fresh;

    public static void Init()
    {
        Fresh = !File.Exists(SetFile) && !File.Exists(StudyFile);
        Directory.CreateDirectory(Dir);
        if (!File.Exists(OwnFile))
            File.WriteAllText(
                OwnFile,
                "# Мои слова. Формат:  немецкий | английский | русский | пример на немецком | пример на английском\r\n# Лишнее можно не писать, например:  der Apfel | apple | яблоко\r\n",
                Utf
            );
        Safe(() =>
        {
            if (File.Exists(SetFile))
                foreach (var l in File.ReadAllLines(SetFile))
                {
                    int i = l.IndexOf('=');
                    if (i > 0)
                        set[l.Substring(0, i).TrimStart('\uFEFF')] = l.Substring(i + 1);
                }
        });
        Topics.Load();
        SyncBase();
        Reload();
    }

    // Готовый список приходит вместе с программой. Если его правили руками, при обновлении он остаётся как есть.
    static readonly Dictionary<string, Card> shipped = new Dictionary<string, Card>();

    static void SyncBase()
    {
        var fresh = Web.Text("words.txt").Replace("\r", "").Replace("\n", "\r\n");
        var keysFile = Path.Combine(Dir, "base-keys.txt");
        foreach (var l in fresh.Split('\n'))
        {
            var c = Card.Parse(l);
            if (c != null)
                shipped[c.Key] = c;
        }
        Safe(() =>
        {
            var cur = File.Exists(BaseFile) ? File.ReadAllText(BaseFile) : null;
            var h = Updater.Sha(Utf.GetBytes(fresh));
            if (cur == null || (cur != fresh && Updater.Sha(Utf.GetBytes(cur)) == Get("baseHash", "")))
            {
                File.WriteAllText(BaseFile, fresh, Utf);
                cur = fresh;
            }
            else if (cur != fresh)
            { // список правили: дописываем только новое, удалённое не возвращаем
                var have = new HashSet<string>(cur.Split('\n').Select(Card.Parse).Where(c => c != null).Select(c => c.Key));
                var old = new HashSet<string>(File.Exists(keysFile) ? File.ReadAllLines(keysFile) : new string[0]);
                var first = new HashSet<string>(Web.Text("info.txt").Split('\n').Select(l => l.Split('|')[0]));
                var add = shipped
                    .Values.Where(c => !have.Contains(c.Key) && !old.Contains(c.Key) && (old.Count > 0 || !first.Contains(c.De)))
                    .Select(c => c.ToLine())
                    .ToArray();
                if (add.Length > 0)
                    File.WriteAllText(BaseFile, cur.TrimEnd() + "\r\n" + string.Join("\r\n", add) + "\r\n", Utf);
            }
            if (cur == fresh && Get("baseHash", "") != h)
                Set("baseHash", h);
            File.WriteAllLines(keysFile, shipped.Keys.ToArray(), Utf);
        });
    }

    static DateTime Stamp(string f)
    {
        return File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
    }

    public static void ReloadIfChanged()
    {
        if (Stamp(BaseFile) != stampA || Stamp(OwnFile) != stampB)
            Reload();
    }

    public static void Reload()
    {
        Safe(() =>
        {
            var a = Stamp(BaseFile);
            var b = Stamp(OwnFile);
            var map = new Dictionary<string, Card>();
            var list = new List<Card>();
            foreach (var own in new[] { true, false })
            {
                var f = own ? OwnFile : BaseFile;
                if (!File.Exists(f))
                    continue;
                foreach (var l in File.ReadAllLines(f))
                {
                    var c = Card.Parse(l);
                    if (c == null || map.ContainsKey(c.Key))
                        continue;
                    c.Own = own;
                    Card sh;
                    if (!own && c.Level == "" && shipped.TryGetValue(c.Key, out sh))
                        c.Tags(sh);
                    map[c.Key] = c;
                    list.Add(c);
                }
            }
            if (Cards.Count > 0)
                SaveProgress();
            if (File.Exists(ProgFile))
                foreach (var l in File.ReadAllLines(ProgFile))
                {
                    var p = l.TrimStart('\uFEFF').Split('\t');
                    Card c;
                    int n;
                    if (p.Length == 4 && map.TryGetValue(p[0], out c) && int.TryParse(p[1], out n))
                    {
                        c.Shows = n;
                        c.Known = p[2] == "1";
                        c.Active = p[3] == "1" || p[3] == "3";
                        c.Wish = p[3] == "2" || p[3] == "3";
                    }
                }
            Cards = list;
            stampA = a;
            stampB = b;
            hist.Clear();
            hi = -1;
        });
    }

    public static bool Paused; // тесты листают десятки тысяч слов, им запись на диск не нужна

    public static void SaveProgress()
    {
        if (Paused)
            return;
        Safe(
            () =>
                File.WriteAllLines(
                    ProgFile,
                    Cards
                        .Where(c => c.Shows > 0 || c.Known || c.Active || c.Wish)
                        .Select(c =>
                            c.Key + "\t" + c.Shows + "\t" + (c.Known ? 1 : 0) + "\t" + ((c.Active ? 1 : 0) + (c.Wish ? 2 : 0))
                        )
                        .ToArray(),
                    Utf
                )
        );
    }

    // У немецкого и английского свои уровни
    static bool Fits(Card c, bool en)
    {
        return c.Level == ""
            || c.Wish
            || Topics.Forced(c)
            || (
                ("," + (en ? Get("levelsEn", "A2,B1") : Get("levels", "B2,C1,C2")) + ",").Contains(
                    "," + (en && c.LevelEn != "" ? c.LevelEn : c.Level) + ","
                ) && ("," + Get("kinds", "w,e,f") + ",").Contains("," + (c.Kind == "" ? "w" : c.Kind) + ",")
            );
    }

    static bool Usable(Card c)
    {
        if (!Topics.Picked(c))
            return false;
        var l = Get("lang", "both");
        return l != "en" && c.De != "" && Fits(c, false)
            || l != "de" && c.En != "" && Fits(c, true)
            || c.Level == "" && l == "both";
    }

    // В работе держим 20 слов: так они успевают повториться. Знакомые уходят, на их место приходят новые.
    public static Card Next()
    {
        ReloadIfChanged();
        if (hi >= 0 && hi < hist.Count - 1)
            return hist[++hi];
        var all = Cards.Where(Usable).ToList();
        if (all.Count == 0)
            return new Card { De = "Слов нет", Ru = "выбери другие темы или уровень" };
        foreach (var c in all)
            if (c.Active && c.Shows >= 40)
            {
                c.Known = true;
                c.Active = false;
            }
        while (all.Count(c => c.Active && !c.Known) < 20)
        {
            var fresh = all.Where(c => !c.Active && !c.Known).ToList();
            if (fresh.Count == 0)
                break;
            var side = fresh.Where(c => c.Own == takeOwn).ToList();
            takeOwn = !takeOwn;
            if (side.Count == 0)
                side = fresh;
            side[rnd.Next(side.Count)].Active = true;
        }
        var known = all.Where(c => c.Known).ToList();
        var pool = all.Where(c => c.Active && !c.Known).ToList();
        if (known.Count > 0 && (pool.Count == 0 || rnd.Next(100) < Math.Min(12, known.Count)))
            pool = known;
        int skip = Math.Min(8, pool.Count - 1);
        var recent = new HashSet<Card>(hist.Skip(Math.Max(0, hist.Count - skip)));
        var cand = pool.Where(c => !recent.Contains(c)).ToList();
        if (cand.Count == 0)
            cand = pool;
        double sum = cand.Sum(c => 1.0 / (3 + c.Shows)),
            x = rnd.NextDouble() * sum;
        var pick = cand[cand.Count - 1];
        foreach (var c in cand)
        {
            x -= 1.0 / (3 + c.Shows);
            if (x <= 0)
            {
                pick = c;
                break;
            }
        }
        pick.Shows++;
        hist.Add(pick);
        if (hist.Count > 100)
            hist.RemoveAt(0);
        hi = hist.Count - 1;
        SaveProgress();
        return pick;
    }

    // Выбор слов поменялся: пролистанное вперёд больше не ждёт
    public static void Cut()
    {
        if (hi >= 0 && hi < hist.Count - 1)
            hist.RemoveRange(hi + 1, hist.Count - 1 - hi);
    }

    public static Card Prev()
    {
        if (hi > 0)
            hi--;
        return hi >= 0 ? hist[hi] : Next();
    }

    public static void ToggleKnown(Card c)
    {
        c.Known = !c.Known;
        c.Active = !c.Known;
        if (!c.Known)
            c.Shows = Math.Min(c.Shows, 5);
        SaveProgress();
    }

    public static void ResetKnown()
    {
        foreach (var c in Cards)
        {
            c.Known = false;
            c.Active = false;
            c.Shows = 0;
        }
        SaveProgress();
    }

    public static string ReadStudy()
    {
        foreach (var f in new[] { StudyFile, StudyFile + ".bak" })
            try
            {
                if (File.Exists(f))
                {
                    var t = File.ReadAllText(f);
                    if (t.TrimEnd().EndsWith("}"))
                        return t;
                }
            }
            catch (IOException) { }
        return "{}";
    }

    public static void WriteStudy(string json)
    {
        var tmp = StudyFile + ".tmp";
        File.WriteAllText(tmp, json, Utf);
        if (File.Exists(StudyFile))
            File.Replace(tmp, StudyFile, StudyFile + ".bak");
        else
            File.Move(tmp, StudyFile);
    }

    public static Dictionary<string, string> Options
    {
        get
        {
            return set.Where(x =>
                    !x.Key.StartsWith("mon:") && !x.Key.StartsWith("pos:") && !x.Key.StartsWith("sens:") && x.Key != "baseHash"
                )
                .ToDictionary(x => x.Key, x => x.Value);
        }
    }

    // Изменить или удалить (now = null) карточку в том файле, где она лежит
    public static bool Replace(string oldKey, Card now)
    {
        ReloadIfChanged();
        if (now != null)
        {
            var o = Cards.FirstOrDefault(c => c.Key == oldKey);
            if (o != null)
            {
                now.Tags(o);
                if (now.Info.Length == 0)
                    now.Info = o.Info;
            }
        }
        if (now != null && now.Key != oldKey && Cards.Any(c => c.Key == now.Key))
            return false;
        var was = Cards.FirstOrDefault(c => c.Key == oldKey);
        if (was == null)
            return false;
        foreach (var f in new[] { OwnFile, BaseFile })
        {
            var a = File.ReadAllLines(f).ToList();
            bool hit = false;
            for (int i = a.Count - 1; i >= 0; i--)
            {
                var c = Card.Parse(a[i]);
                if (c == null || c.Key != oldKey)
                    continue;
                hit = true;
                if (now == null)
                    a.RemoveAt(i);
                else
                    a[i] = now.ToLine();
            }
            if (hit)
                File.WriteAllText(f, string.Join("\r\n", a.ToArray()) + "\r\n", Utf);
        }
        int n = was.Shows;
        bool k = was.Known,
            ac = was.Active,
            wi = was.Wish;
        Reload();
        Topics.Move(oldKey, now == null ? null : now.Key);
        if (now != null)
        {
            var c = Cards.FirstOrDefault(x => x.Key == now.Key);
            if (c != null)
            {
                c.Shows = n;
                c.Known = k;
                c.Active = ac;
                c.Wish = wi;
                SaveProgress();
            }
        }
        return true;
    }

    // Ответ чата: новые слова добавляются, а свои, записанные без разбора, дополняются
    public class Filled
    {
        public int Added;
        public List<Card> Full = new List<Card>();
        public List<Dictionary<string, object>> Moved = new List<Dictionary<string, object>>();
    }

    public static Filled Enrich(IEnumerable<Card> cs)
    {
        ReloadIfChanged();
        var r = new Filled();
        var fresh = new List<Card>();
        foreach (var c in cs)
        {
            var h = c.Info.Length == 0 ? null : Cards.FirstOrDefault(x => x.Own && x.Info.Length == 0 && Same(x, c));
            if (h == null)
            {
                fresh.Add(c);
                continue;
            }
            bool keep = h.ExDe != "" && h.ExEn != "" || h.ExRu != "";
            var now = new Card
            {
                De = h.De != "" ? h.De : c.De,
                En = h.En != "" ? h.En : c.En,
                Ru = string.Join(
                    ", ",
                    (h.Ru + "," + c.Ru)
                        .Split(',')
                        .Select(x => x.Trim())
                        .Where(x => x != "")
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(4)
                ),
                ExDe = keep ? h.ExDe : c.ExDe,
                ExEn = keep ? h.ExEn : c.ExEn,
                ExRu = keep ? h.ExRu : c.ExRu,
                Info = c.Info,
            };
            var was = h.Key;
            if (!Replace(was, now))
                continue;
            r.Full.Add(now);
            if (was != now.Key)
                r.Moved.Add(new Dictionary<string, object> { { "from", was }, { "to", now.Key } });
        }
        r.Added = AddOwn(fresh);
        return r;
    }

    // Большое окно закрыто: прогресс карточек со сменившимся ключом переносим прямо в файле
    public static void MoveStudy(List<Dictionary<string, object>> moved)
    {
        if (moved.Count == 0)
            return;
        try
        {
            var st = Study.J.DeserializeObject(ReadStudy()) as Dictionary<string, object>;
            object o;
            if (st == null || !st.TryGetValue("rec", out o) || !(o is Dictionary<string, object>))
                return;
            var rec = (Dictionary<string, object>)o;
            foreach (var m in moved)
            foreach (var l in new[] { "#de", "#en" })
            {
                object v;
                if (!rec.TryGetValue(m["from"] + l, out v))
                    continue;
                rec.Remove(m["from"] + l);
                rec[m["to"] + l] = v;
            }
            WriteStudy(Study.J.Serialize(st));
        }
        catch (ArgumentException) { }
        catch (IOException) { }
    }

    // Карточка из списка, которая значит то же, что эта
    public static Card Match(Card c)
    {
        return Cards.FirstOrDefault(x => x.Key == c.Key) ?? Cards.FirstOrDefault(x => Same(x, c));
    }

    static bool Same(Card a, Card b)
    {
        return a.Key == b.Key
            || a.De != "" && Inbox.Bare(a.De) == Inbox.Bare(b.De)
            || (a.De == "" || b.De == "") && a.En != "" && Inbox.Bare(a.En) == Inbox.Bare(b.En);
    }

    public static int AddOwn(IEnumerable<Card> cs)
    {
        ReloadIfChanged();
        var have = new HashSet<string>(Cards.Select(c => c.Key));
        var add = cs.Where(c => (c.De != "" || c.En != "") && have.Add(c.Key)).ToList();
        if (add.Count > 0)
        {
            var old = File.Exists(OwnFile) ? File.ReadAllText(OwnFile) : "";
            File.WriteAllText(
                OwnFile,
                old
                    + (old == "" || old.EndsWith("\n") ? "" : "\r\n")
                    + string.Join("\r\n", add.Select(c => c.ToLine()).ToArray())
                    + "\r\n",
                Utf
            );
            Reload();
        }
        return add.Count;
    }
}
