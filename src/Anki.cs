using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

static class Anki
{
    static string Clean(string s)
    {
        s = Regex.Replace(s, @"<br\s*/?>|</div>|</p>|</li>", " ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<[^>]+>", "");
        s = Regex.Replace(s, @"\[sound:[^\]]*\]", "");
        s = Regex.Replace(s, @"\{\{c\d+::(.*?)(::.*?)?\}\}", "$1");
        return Regex.Replace(WebUtility.HtmlDecode(s), @"\s+", " ").Trim();
    }

    public static List<string[]> Read(string file)
    {
        var text = File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n");
        char sep = '\0';
        var skip = new HashSet<int>();
        while (text.StartsWith("#"))
        {
            int e = text.IndexOf('\n');
            var l = e < 0 ? text : text.Substring(0, e);
            text = e < 0 ? "" : text.Substring(e + 1);
            int c = l.IndexOf(':');
            if (c < 0)
                continue;
            var k = l.Substring(1, c - 1).Trim().ToLowerInvariant();
            var v = l.Substring(c + 1);
            int n;
            if (k == "separator")
            {
                var q = v.Trim().ToLowerInvariant();
                sep =
                    q == "tab" ? '\t'
                    : q == "comma" ? ','
                    : q == "semicolon" ? ';'
                    : q == "pipe" ? '|'
                    : q == "colon" ? ':'
                    : q == "space" ? ' '
                    : v.Length > 0 ? v[0]
                    : '\t';
            }
            else if (k.EndsWith("column") && int.TryParse(v.Trim(), out n))
                skip.Add(n - 1);
        }
        if (sep == '\0')
            sep =
                text.Contains("\t") ? '\t'
                : text.Contains(";") ? ';'
                : ',';
        var rows = new List<string[]>();
        var row = new List<string>();
        var sb = new StringBuilder();
        bool quo = false,
            begin = true;
        Action field = () =>
        {
            row.Add(sb.ToString());
            sb.Clear();
            begin = true;
        };
        Action line = () =>
        {
            field();
            var f = row.Where((x, i) => !skip.Contains(i)).Select(Clean).ToArray();
            if (f.Any(x => x != ""))
                rows.Add(f);
            row.Clear();
        };
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quo)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                        quo = false;
                }
                else
                    sb.Append(ch);
            }
            else if (ch == '"' && begin)
            {
                quo = true;
                begin = false;
            }
            else if (ch == sep)
                field();
            else if (ch == '\n')
                line();
            else
            {
                sb.Append(ch);
                begin = false;
            }
        }
        if (sb.Length > 0 || row.Count > 0)
            line();
        return rows;
    }

    // 0 не брать, 1 немецкий, 2 английский, 3 русский, 4 пример нем., 5 пример англ.
    public static int[] Guess(List<string[]> rows)
    {
        int n = rows.Max(r => r.Length);
        var o = new int[n];
        var used = new HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            var v = rows.Take(300).Where(r => i < r.Length && r[i] != "").Select(r => r[i]).ToList();
            if (v.Count == 0)
                continue;
            Func<Func<string, bool>, double> part = f => v.Count(f) / (double)v.Count;
            int g;
            bool lng = v.Average(x => x.Split(' ').Length) > 4;
            if (part(x => Regex.IsMatch(x, @"\p{IsCyrillic}")) > 0.5)
                g = lng && used.Contains(3) ? 0 : 3;
            else
            {
                bool de =
                    part(x => Regex.IsMatch(x, @"[äöüßÄÖÜ]|^(der|die|das|ein|sich)\b|\b(ist|und|nicht|ich|der|die|das)\b"))
                    > 0.25;
                g =
                    lng ? (de ? 4 : 5)
                    : de ? 1
                    : 2;
            }
            if (g != 0 && used.Add(g))
                o[i] = g;
        }
        return o;
    }

    public static List<Card> Make(List<string[]> rows, int[] map)
    {
        return rows.Select(r =>
            {
                Func<int, string> g = k =>
                {
                    int i = Array.IndexOf(map, k);
                    return i >= 0 && i < r.Length ? r[i] : "";
                };
                return new Card
                {
                    De = g(1),
                    En = g(2),
                    Ru = g(3),
                    ExDe = g(4),
                    ExEn = g(5),
                };
            })
            .ToList();
    }
}
