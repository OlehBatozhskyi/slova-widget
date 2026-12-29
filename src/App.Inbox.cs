using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// Быстрая запись: слова, вписанные через правую кнопку. Лежат в inbox.txt, пока не найдётся перевод, поэтому без сети не теряются
static class Inbox
{
    static string FileName
    {
        get { return Path.Combine(Store.Dir, "inbox.txt"); }
    }

    public static List<string> Read()
    {
        try
        {
            return File.Exists(FileName) ? File.ReadAllLines(FileName).Where(l => l.Trim() != "").ToList() : new List<string>();
        }
        catch (IOException)
        {
            return new List<string>();
        }
    }

    static void Write(List<string> l)
    {
        try
        {
            File.WriteAllLines(FileName, l, new UTF8Encoding(false));
        }
        catch (IOException) { }
    }

    public static List<string> Split(string text)
    {
        return Regex
            .Split(text ?? "", "[,;\\r\\n]+")
            .Select(w => Regex.Replace(w, "\\s+", " ").Trim(' ', '.', '!', '?', '"', '«', '»'))
            .Where(w => w.Length > 1 && w.Length <= 80)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void Add(IEnumerable<string> words)
    {
        var l = Read();
        l.AddRange(words.Where(w => !l.Contains(w, StringComparer.OrdinalIgnoreCase)));
        Write(l);
    }

    public static void Remove(string word)
    {
        var l = Read();
        l.RemoveAll(w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));
        Write(l);
    }

    public static string Bare(string w)
    {
        return Regex.Replace(w.Trim().ToLowerInvariant(), "^(der|die|das|sich|to|the|an?)\\s+", "");
    }

    // Ответ чата из буфера обмена: только строки нашего вида, с разбором слова. Любой другой текст пропускаем
    public static List<Card> Answer(string text)
    {
        var r = new List<Card>();
        if (text.Length > 400000 || text.Contains("Сделай из моих слов карточки"))
            return r;
        foreach (var line in text.Split('\n'))
        {
            var f = Regex
                .Replace(line.Trim(), "^(\\d+[.)]|[-*•])\\s+|^\\||\\|$", "")
                .Split('|')
                .Select(x => Regex.Replace(x, "\\*\\*|`", "").Trim())
                .Select(x => Regex.IsMatch(x, "^[-–—]*$") ? "" : x)
                .ToArray();
            if (
                f.Length < 8
                || f[0] + f[1] == ""
                || Regex.IsMatch(f[0] + f[1], "[а-яё]", RegexOptions.IgnoreCase)
                || !Regex.IsMatch(f[2], "[а-яё]", RegexOptions.IgnoreCase)
            )
                continue;
            r.Add(
                Card.Parse(
                    new Card
                    {
                        De = f[0],
                        En = f[1],
                        Ru = f[2],
                        ExDe = f[3],
                        ExEn = f[4],
                        ExRu = f[5],
                        Info = f.Skip(6).Concat(new string[7].Select(x => "")).Take(7).ToArray(),
                    }.ToLine()
                )
            );
        }
        return r;
    }

    // Такое слово уже есть среди карточек?
    public static Card Known(string word)
    {
        var w = Bare(word);
        return Store.Cards.FirstOrDefault(c => c.Kind != "f" && Bare(c.De) == w)
            ?? Store.Cards.FirstOrDefault(c => c.Kind != "f" && c.En.Split(',', ';').Any(x => Bare(x) == w));
    }

    // Из нескольких находок одна: строчными пишут и английские слова, а немецкие существительные с большой буквы
    public static Card Choose(string word, List<Dictionary<string, object>> found)
    {
        if (found.Count == 0)
            return null;
        Func<Dictionary<string, object>, string, string> g = (d, k) => d.ContainsKey(k) ? d[k] as string ?? "" : "";
        var r = found[0];
        if (found.Count > 1 && char.IsLower(word[0]) && Regex.IsMatch(g(r, "de"), "^(der|die|das) "))
            r = found[1];
        var c = Card.Parse(
            new Card
            {
                De = g(r, "de"),
                En = g(r, "en"),
                Ru = g(r, "ru"),
                ExDe = g(r, "exDe"),
            }.ToLine()
        );
        return c == null || c.Ru == "" ? null : c;
    }
}

// Правая кнопка по слову: поле, куда можно вписать новые слова
partial class App
{
    class Found
    {
        public string Word;
        public Card Card;
        public bool Net;
    }

    readonly ConcurrentQueue<Found> found = new ConcurrentQueue<Found>();
    bool searching;
    DateTime searchAt = DateTime.UtcNow.AddSeconds(15);

    async void OpenNote(View v)
    {
        if (GlassOpen)
        {
            glass.Shut();
            return;
        }
        v.Fx.Kill();
        hoverTicks = -30;
        glassUsed = DateTime.UtcNow;
        if (!await Clear())
            return;
        MakeGlass();
        glass.Pop(v.M, v.Bar.Box, card, "", null, true);
    }

    public void Note(string text)
    {
        var l = Inbox.Split(text);
        if (l.Count == 0)
            return;
        Inbox.Add(l);
        foreach (var w in l)
            Noted(w, "wait", null);
        searchAt = DateTime.UtcNow;
    }

    void Noted(string word, string state, Card c)
    {
        if (GlassOpen)
            glass.Live(
                new Dictionary<string, object>
                {
                    { "t", "noted" },
                    { "word", word },
                    { "state", state },
                    { "key", c == null ? "" : c.Key },
                    { "de", c == null ? "" : c.De },
                    { "en", c == null ? "" : c.En },
                    { "ru", c == null ? "" : c.Ru },
                }
            );
    }

    // Промпт с записанными словами ушёл в чат: ждём, когда скопируют ответ, и дополняем карточки сами
    DateTime chatTill;
    uint chatSeq;

    public void AskChat(string prompt)
    {
        Study.Learned(new Dictionary<string, object> { { "cmd", "copy" }, { "text", prompt } });
        chatSeq = Native.GetClipboardSequenceNumber();
        chatTill = DateTime.UtcNow.AddMinutes(20);
        Process.Start("https://chatgpt.com/");
        tray.ShowBalloonTip(
            8000,
            "Слова",
            "Вставь в чат Ctrl+V и отправь. Потом скопируй ответ, карточки дополнятся сами.",
            ToolTipIcon.None
        );
    }

    void ChatTick()
    {
        if (DateTime.UtcNow > chatTill)
            return;
        var n = Native.GetClipboardSequenceNumber();
        if (n == chatSeq || study != null && study.Importing)
            return;
        string t;
        try
        {
            t = Clipboard.ContainsText() ? Clipboard.GetText() : "";
        }
        catch (ExternalException)
        {
            return; // буфер занят другой программой, попробуем в следующий раз
        }
        chatSeq = n;
        var l = Inbox.Answer(t);
        if (l.Count == 0)
            return;
        chatTill = DateTime.MinValue;
        var r = Store.Enrich(l);
        foreach (var c in l)
            Topics.Catch(Store.Match(c));
        foreach (var c in r.Full)
            Inbox.Remove(c.De);
        if (study != null)
            study.State(r.Moved);
        else
            Store.MoveStudy(r.Moved);
        Refresh_();
        if (GlassOpen)
            glass.Live(new Dictionary<string, object> { { "t", "full" }, { "moved", r.Moved } });
        var names = r.Full.Count > 0 ? r.Full : l;
        tray.ShowBalloonTip(
            6000,
            "Слова",
            r.Full.Count + r.Added == 0
                ? "Эти слова уже расписаны."
                : "Расписал подробно: "
                    + string.Join(", ", names.Take(5).Select(c => c.De != "" ? c.De : c.En))
                    + (names.Count > 5 ? " и ещё " + (names.Count - 5) : ""),
            ToolTipIcon.None
        );
    }

    void InboxTick()
    {
        ChatTick();
        Found f;
        while (found.TryDequeue(out f))
        {
            searching = false;
            if (f.Net)
            {
                searchAt = DateTime.UtcNow.AddMinutes(2); // сеть вернётся, и слово найдётся само
                Noted(f.Word, "net", null);
                continue;
            }
            Inbox.Remove(f.Word);
            if (f.Card == null)
            {
                Noted(f.Word, "none", null);
                if (!GlassOpen)
                    tray.ShowBalloonTip(5000, "Слова", "Не нашёл «" + f.Word + "». Проверь, как оно пишется.", ToolTipIcon.Info);
                continue;
            }
            var have =
                Store.Cards.FirstOrDefault(c => c.Key == f.Card.Key) ?? Inbox.Known(f.Card.De != "" ? f.Card.De : f.Card.En);
            if (have != null)
                Wish(f.Word, have);
            else if (Store.AddOwn(new[] { f.Card }) == 1)
            {
                Topics.Catch(f.Card);
                Noted(f.Word, "new", f.Card);
                if (study != null)
                    study.State(null);
            }
        }
        if (searching || tick % 8 != 0 || DateTime.UtcNow < searchAt)
            return;
        var next = Inbox.Read().FirstOrDefault();
        if (next == null)
        {
            searchAt = DateTime.MaxValue;
            return;
        }
        var known = Inbox.Known(next);
        if (known != null)
        {
            Inbox.Remove(next);
            Wish(next, known);
            return;
        }
        searching = true;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var r = new Found { Word = next };
            try
            {
                r.Card = Inbox.Choose(next, Dict.Find(next));
            }
            catch (Exception)
            {
                r.Net = true;
            }
            found.Enqueue(r);
        });
    }

    // Слово уже есть в наборе: теперь оно попадётся, даже если его уровень выключен
    void Wish(string word, Card c)
    {
        c.Wish = true;
        c.Known = false;
        Store.SaveProgress();
        Topics.Catch(c);
        Noted(word, "have", c);
    }

    public void Unnote(string key)
    {
        var c = Store.Cards.FirstOrDefault(x => x.Key == key);
        if (c != null && c.Own)
            Store.Replace(key, null);
        Refresh_();
    }
}
