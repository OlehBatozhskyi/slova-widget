using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Слово, которого нет в наборе: ищем в трёх Викисловарях, а если там нет, берём машинный перевод
static class Dict
{
    static string Page(string site, string w)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "wiki");
        Directory.CreateDirectory(dir);
        var f = Path.Combine(
            dir,
            Updater.Sha(Encoding.UTF8.GetBytes(site == "de" ? w : site + ":" + w)).Substring(0, 24) + ".txt"
        );
        if (File.Exists(f))
            return File.ReadAllText(f);
        var t = Net.WikiText(
            Get(
                "https://"
                    + site
                    + ".wiktionary.org/w/api.php?action=parse&prop=wikitext&format=json&formatversion=2&redirects=1&page="
                    + Uri.EscapeDataString(w)
            )
        );
        if (t != "")
            File.WriteAllText(f, t, Encoding.UTF8);
        return t;
    }

    static string Get(string url)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var q = (HttpWebRequest)WebRequest.Create(url);
        q.Timeout = 9000;
        q.ReadWriteTimeout = 9000;
        q.UserAgent = "SlovaWidget/" + Updater.Current.ToString(3) + " (https://github.com/" + Updater.Repo + ")";
        q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        using (var r = q.GetResponse())
        using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
            return s.ReadToEnd();
    }

    static string Section(string t, string head)
    {
        var m = Regex.Match(t, head, RegexOptions.Multiline);
        if (!m.Success)
            return "";
        t = t.Substring(m.Index + m.Length);
        var e = Regex.Match(t, "^==[^=]", RegexOptions.Multiline);
        return e.Success ? t.Substring(0, e.Index) : t;
    }

    static string Clean(string s)
    {
        s = Regex.Replace(s, "<ref[^>]*/>|<ref[\\s\\S]*?</ref>|<!--[\\s\\S]*?-->", "");
        for (int i = 0; i < 4; i++)
            s = Regex.Replace(s, "\\{\\{[^{}]*\\}\\}", "");
        s = Regex.Replace(s, "\\[\\[(?:[^\\]|]*\\|)?([^\\]|]*)\\]\\]", "$1");
        s = Regex.Replace(s, "'{2,}|<[^>]+>", "").Replace("\u0301", "").Replace("&nbsp;", " ");
        return Regex.Replace(s, "\\s+", " ").Trim(' ', ',', ';');
    }

    static string Join(IEnumerable<string> a, int n)
    {
        return string.Join(
            ", ",
            a.Select(Clean).Where(x => x != "" && x.Length < 60).Distinct(StringComparer.OrdinalIgnoreCase).Take(n)
        );
    }

    static string Cap(string s)
    {
        return s == "" ? s : char.ToUpper(s[0]) + s.Substring(1);
    }

    static string Low(string s)
    {
        return s == "" ? s : char.ToLower(s[0]) + s.Substring(1);
    }

    static Dictionary<string, object> R(string de, string en, string ru, string ex, string kind, string from)
    {
        return new Dictionary<string, object>
        {
            { "de", de },
            { "en", en },
            { "ru", ru },
            { "exDe", ex },
            { "exEn", "" },
            { "src", kind },
            { "from", from },
        };
    }

    static string Machine(string w, string a, string b)
    {
        try
        {
            var t = Net.Translate(w, a, b);
            return t.Equals(w, StringComparison.OrdinalIgnoreCase) || t.Contains("MYMEMORY") ? "" : t.TrimEnd('.', '!');
        }
        catch (Exception)
        {
            return "";
        }
    }

    static string Gender(string sec)
    {
        var g = Regex.Match(sec, "\\|\\s*Genus(?: 1)?\\s*=\\s*([mfn])");
        return g.Success
            ? g.Groups[1].Value == "m"
                ? "der "
                : g.Groups[1].Value == "f"
                    ? "die "
                    : "das "
            : "";
    }

    static string DeSection(ref string w)
    {
        string form = "",
            fq = w;
        foreach (var q in new[] { w, Cap(w), Low(w) }.Distinct())
        {
            var s = Section(Page("de", q), "^==[^=].*\\{\\{Sprache\\|Deutsch\\}\\}.*$");
            if (s == "")
                continue;
            if (s.Contains("Übersetzungen") || form == "")
            {
                form = s;
                fq = q;
            }
            if (s.Contains("Übersetzungen"))
                break;
        }
        if (form != "")
            w = fq;
        return form;
    }

    public static Dictionary<string, object> German(string w, int deep = 0)
    {
        string q = Regex.Replace(w, "^(der|die|das|sich|ein|eine)\\s+", "", RegexOptions.IgnoreCase),
            s = DeSection(ref q);
        if (s == "")
            return null;
        var form = Regex.Match(s, "\\{\\{Grundformverweis[^|}]*\\|([^|}]+)");
        if (form.Success && deep < 2 && !Regex.IsMatch(s, "Übersetzungen"))
            return German(form.Groups[1].Value.Trim(), deep + 1);
        Func<string, string> tr = l =>
            Join(
                Regex
                    .Matches(
                        string.Join("\n", Regex.Matches(s, "\\{\\{" + l + "\\}\\}[^\\n]*").Cast<Match>().Select(x => x.Value)),
                        "\\{\\{Üt?\\|" + l + "\\|([^|}]+)"
                    )
                    .Cast<Match>()
                    .Select(x => x.Groups[1].Value),
                3
            );
        string en = tr("en"),
            ru = tr("ru"),
            kind = "wiki";
        bool verb = s.Contains("{{Wortart|Verb|Deutsch}}"),
            noun = Regex.IsMatch(s, "\\{\\{Wortart\\|Substantiv\\|Deutsch");
        if (en == "")
            en = Machine(q, "de", "en");
        if (ru == "")
        {
            ru = Machine(q, "de", "ru");
            kind = "mix";
        }
        if (ru == "" && en != "")
            ru = Machine(en.Split(',')[0], "en", "ru");
        if (ru == "" && en == "")
            return null;
        if (verb && en != "")
            en = string.Join(", ", en.Split(',').Select(x => x.Trim()).Select(x => x.StartsWith("to ") ? x : "to " + x));
        var b = Regex.Match(s, "\\{\\{Beispiele\\}\\}[^\\n]*\\n((?:[:*].*\\n?)+)");
        string ex = b.Success
            ? b.Groups[1]
                .Value.Split('\n')
                .Select(x =>
                    Regex.Replace(Clean(Regex.Replace(x, "^[:*]+\\s*", "")), "^\\[[^\\]]*\\]\\s*", "").Trim('„', '»', '«', ' ')
                )
                .Select(x => Regex.Replace(x, "[“”].*$", "").Trim())
                .Where(x => x.Length > 12 && x.Length < 110)
                .OrderBy(x => x.Length > 70 ? 1 : 0)
                .FirstOrDefault() ?? ""
            : "";
        return R(
            (
                noun ? Gender(s)
                : verb && Regex.IsMatch(w, "^sich ", RegexOptions.IgnoreCase) ? "sich "
                : ""
            ) + q,
            en,
            ru,
            ex,
            kind,
            w != q && deep == 0 ? ""
                : deep > 0 ? "form"
                : ""
        );
    }

    public static Dictionary<string, object> English(string w, int deep = 0, bool asVerb = false)
    {
        string q = Regex.Replace(w, "^(to|the|an?)\\s+", "", RegexOptions.IgnoreCase),
            t = Page("en", q),
            s = Section(t, "^==English==\\s*$");
        if (s == "" && q != Low(q))
        {
            q = Low(q);
            s = Section(Page("en", q), "^==English==\\s*$");
        }
        if (s == "")
            return null;
        asVerb |= Regex.IsMatch(w, "^to ", RegexOptions.IgnoreCase);
        bool sub = s.Contains("translation subpage") || s.Contains("see translation");
        if (sub)
            try
            {
                int at = s.IndexOf("translation subpage"),
                    tp = s.IndexOf("{{trans-top");
                var more = Section(Page("en", q + "/translations"), "^==English==\\s*$");
                s =
                    tp < 0 || at < tp
                        ? s.Substring(0, Math.Max(0, at)) + "\n" + more + "\n" + s.Substring(Math.Max(0, at))
                        : s + "\n" + more;
            }
            catch (WebException) { }
        var form = Regex.Match(s, "\\{\\{(?:en-)?[a-z\\- ]*\\bof\\|(?:en\\|)?([^|}]+)");
        if (form.Success && deep < 2 && !Regex.IsMatch(s, "\\{\\{tt?\\+?\\|"))
            return English(
                form.Groups[1].Value.Trim(),
                deep + 1,
                asVerb || Regex.IsMatch(form.Value, "past|participle|ing|third|verb")
            );
        int cut = s.IndexOf("{{trans-top");
        if (asVerb)
            foreach (Match v in Regex.Matches(s, "^===+Verb===+", RegexOptions.Multiline))
            {
                int c2 = s.IndexOf("{{trans-top", v.Index);
                if (c2 > 0)
                {
                    cut = c2;
                    break;
                }
            }
        string tt = cut < 0 ? s : s.Substring(cut);
        Func<string, List<Match>> all = l =>
            Regex.Matches(tt, "\\{\\{tt?\\+?\\|" + l + "\\|([^|}]+)((?:\\|[^|}]*)*)\\}\\}").Cast<Match>().ToList();
        var de = all("de").FirstOrDefault();
        string d = de == null ? "" : Clean(de.Groups[1].Value),
            g = de == null ? "" : de.Groups[2].Value,
            kind = "wiki";
        if (Regex.IsMatch(g, "\\|m\\b"))
            d = "der " + d;
        else if (Regex.IsMatch(g, "\\|f\\b"))
            d = "die " + d;
        else if (Regex.IsMatch(g, "\\|n\\b"))
            d = "das " + d;
        string ru = Join(all("ru").Select(x => x.Groups[1].Value), 3);
        bool verb =
            asVerb
            || Regex.IsMatch(s, "^===+Verb===+", RegexOptions.Multiline)
                && !Regex.IsMatch(
                    s.Substring(0, Math.Max(0, s.IndexOf("===Verb"))),
                    "^===+(Noun|Adjective)===+",
                    RegexOptions.Multiline
                );
        if (ru == "" && d == "")
            return null;
        if (ru == "")
        {
            ru = Machine(q, "en", "ru");
            kind = "mix";
        }
        if (d == "")
            d = Machine(q, "en", "de");
        if (ru == "" && d == "")
            return null;
        return R(d, (verb ? "to " : "") + q, ru, "", kind, deep > 0 ? "form" : "");
    }

    // Английское слово целиком: произношение, значения с русскими переводами, синонимы. Строки вида «вид, табуляция, данные»
    public static string EnglishInfo(string w)
    {
        bool verb = w.StartsWith("to ");
        string q = Regex.Replace(w, "^(to|the|an?)\\s+", ""),
            s = Section(Page("en", q), "^==English==\\s*$");
        if (s == "" && q.Contains(" "))
        {
            q =
                q.StartsWith("be ") ? q.Substring(3)
                : verb ? q.Split(' ')[0]
                : q;
            s = Section(Page("en", q), "^==English==\\s*$");
            if (q == "be")
                return "";
        }
        if (s == "")
            return "";
        if (Regex.IsMatch(s, "translation subpage|see translation"))
            try
            {
                s += "\n" + Section(Page("en", q + "/translations"), "^==English==\\s*$");
            }
            catch (WebException) { }
        return ParseEnglish(s, verb);
    }

    public static string ParseEnglish(string s, bool verb)
    {
        var o = new List<string>();
        var ipa = new List<string[]>();
        foreach (Match m in Regex.Matches(s, "\\{\\{IPA\\|en\\|([^{}]*)\\}\\}"))
        {
            var p = m.Groups[1].Value.Split('|');
            var t = p.Select(x => Regex.Replace(x, "<!--.*", "")).FirstOrDefault(x => x.StartsWith("/"));
            var a = p.FirstOrDefault(x => Regex.IsMatch(x, "^aa?=")) ?? "";
            if (t != null)
                ipa.Add(
                    new[]
                    {
                        Regex.IsMatch(a, "\\b(RP|UK|SSB|SSBE|British)\\b") && Regex.IsMatch(a, "\\b(GA|GenAm|US|American)\\b")
                            ? ""
                        : Regex.IsMatch(a, "\\b(RP|UK|SSB|SSBE|British|England)\\b") ? "брит."
                        : Regex.IsMatch(a, "\\b(GA|GenAm|US|American)\\b") ? "амер."
                        : a == "" ? ""
                        : "?",
                        t,
                    }
                );
        }
        var uk = ipa.FirstOrDefault(x => x[0] == "брит.");
        var us = ipa.FirstOrDefault(x => x[0] == "амер.");
        var any = ipa.FirstOrDefault(x => x[0] == "") ?? ipa.FirstOrDefault(x => !x[1].Contains("t̪"));
        if (uk != null && us != null && uk[1] == us[1] || uk == null && us == null)
        {
            if (any != null)
                o.Add("ipa\t\t" + (uk ?? any)[1]);
        }
        else
        {
            if (uk != null)
                o.Add("ipa\tбрит.\t" + uk[1]);
            if (us != null)
                o.Add("ipa\tамер.\t" + us[1]);
        }
        string pos = "",
            gloss = null;
        var ru = new List<string[]>();
        var syn = new List<string>();
        var def = new List<string>();
        foreach (var l in s.Split('\n'))
        {
            var hd = Regex.Match(l, "^(===+)\\s*([^=]+?)\\s*===+\\s*$");
            if (hd.Success)
            {
                if (
                    Regex.IsMatch(
                        hd.Groups[2].Value,
                        "^(Noun|Verb|Adjective|Adverb|Preposition|Conjunction|Pronoun|Interjection|Phrase|Prepositional phrase|Determiner|Particle)$"
                    )
                )
                    pos = hd.Groups[2].Value;
                gloss = null;
                continue;
            }
            var tt = Regex.Match(l, "^\\{\\{(?:trans-top|trans-top-also|trans-top-see)\\|(.*)\\}\\}\\s*$");
            if (tt.Success)
            {
                gloss = Clean(
                    Regex
                        .Replace(tt.Groups[1].Value, "\\{\\{[a-z]+\\|en\\|([^{}|]*)[^{}]*\\}\\}", "$1")
                        .Split('|')
                        .FirstOrDefault(x => !Regex.IsMatch(x, "^[a-z0-9]+=")) ?? ""
                );
                continue;
            }
            if (l.StartsWith("{{trans-bottom"))
            {
                gloss = null;
                continue;
            }
            if (gloss != null && Regex.IsMatch(l, "^\\*\\s*Russian:"))
            {
                var t = Join(
                    Regex
                        .Matches(
                            Regex.Replace(l, "\\[\\[(?:[^\\]|]*\\|)?([^\\]|]*)\\]\\]", "$1"),
                            "\\{\\{tt?\\+?\\|ru\\|([^|}]+)"
                        )
                        .Cast<Match>()
                        .Select(x => x.Groups[1].Value),
                    3
                );
                if (t != "" && !ru.Any(x => x[0] == pos && x[2] == t))
                    ru.Add(new[] { pos, gloss.Length > 90 ? gloss.Substring(0, 88) + "…" : gloss, t });
                continue;
            }
            var sy = Regex.Match(l, "\\{\\{syn(?:onyms)?\\|en\\|([^{}]*)\\}\\}");
            if (sy.Success && (!verb || pos == "Verb"))
                syn.AddRange(
                    sy.Groups[1]
                        .Value.Split('|')
                        .Where(x => x != "" && !x.Contains("=") && !x.Contains(":"))
                        .Select(x => Clean(x.Split('#')[0]))
                        .Where(x => x.Length > 1 && x.Length < 30)
                );
            if (Regex.IsMatch(l, "^#\\s") && (!verb || pos == "Verb"))
            {
                var t = Clean(l.Substring(1));
                if (t.Length > 8 && t.Length < 160)
                    def.Add(t);
            }
        }
        // У глаголов сначала глагольные значения, и только если их нет, остальные
        var r = verb ? ru.Where(x => x[0] == "Verb").ToList() : ru.Where(x => x[0] != "Verb").ToList();
        if (r.Count == 0)
            r = ru;
        foreach (var x in r.Take(8))
            o.Add("ru\t" + string.Join("\t", x));
        if (r.Count == 0)
            o.AddRange(def.Take(5).Select(x => "def\t" + x));
        o.AddRange(syn.Distinct().Take(8).Select(x => "syn\t" + x));
        return string.Join("\n", o);
    }

    public static Dictionary<string, object> Russian(string w)
    {
        w = w.ToLowerInvariant();
        string s = Page("ru", w);
        var b = Regex.Match(s, "(?:база|основа)\\s*=\\s*([а-яё-]+)");
        if (b.Success && !s.Contains("перев-блок"))
        {
            w = b.Groups[1].Value;
            s = Page("ru", w);
        }
        Func<string, List<string>> tr = l =>
        {
            var m = Regex.Match(
                s,
                "(?:^|\\|)\\s*" + l + "\\s*=([^\n]*?)(?=\n|\\|\\s*[a-z-]{2,}(?:\\.[a-z]+)?\\s*=)",
                RegexOptions.Multiline
            );
            return m.Success
                ? Regex
                    .Matches(m.Groups[1].Value, "\\[\\[([^\\]|#]+)")
                    .Cast<Match>()
                    .Select(x => x.Groups[1].Value.Trim())
                    .Where(x => x != "")
                    .ToList()
                : new List<string>();
        };
        var de = tr("de");
        if (de.Count == 0)
            de = Regex
                .Matches(s, "\\{\\{(?:t\\+?|перев|пер)\\|de\\|([^|}]+)")
                .Cast<Match>()
                .Select(x => x.Groups[1].Value.Trim())
                .ToList();
        string en = Join(tr("en"), 2),
            d = de.FirstOrDefault() ?? "",
            ex = "",
            kind = "wiki";
        if (s == "" && w.Contains(' '))
            return null;
        if (d == "")
        {
            d = Machine(w, "ru", "de");
            kind = "mix";
        }
        if (d == "" && en == "")
            return null;
        if (d != "" && !d.Contains(' '))
            try
            {
                var r = German(d);
                if (r != null)
                {
                    ex = (string)r["exDe"];
                    d = (string)r["de"];
                    if (en == "")
                        en = (string)r["en"];
                    string r1 = ((string)r["ru"]).Split(',')[0].Trim();
                    if (
                        r1 != ""
                        && (
                            s == ""
                            || r1 != w
                                && w.Length > 3
                                && r1.Length > 3
                                && r1.Substring(0, 3) == w.Substring(0, 3)
                                && !((string)r["ru"]).Split(',').Any(x => x.Trim() == w)
                        )
                    )
                        w = (string)r["ru"];
                }
            }
            catch (WebException) { }
        if (en == "")
        {
            en = Machine(w, "ru", "en");
            kind = "mix";
        }
        return R(d, en, w, ex, kind, "");
    }

    static readonly Regex DeWords = new Regex(
        "[äöüßÄÖÜ]|\\b(der|die|das|den|dem|ein|eine|einen|ich|du|er|sie|wir|ihr|ist|sind|nicht|und|mit|auf|für|zu|im|am|es|mich|dich|sich|was|wie|wo)\\b",
        RegexOptions.IgnoreCase
    );

    public static List<Dictionary<string, object>> Find(string w)
    {
        w = Regex.Replace(w, "\\s+", " ").Trim(' ', '.', ',', '?', '!');
        var a = new List<Dictionary<string, object>>();
        if (w.Length < 2 || w.Length > 200)
            return a;
        bool net = false;
        Action<Func<Dictionary<string, object>>> go = f =>
        {
            try
            {
                var r = f();
                if (r != null)
                    a.Add(r);
            }
            catch (WebException)
            {
                net = true;
            }
        };
        if (Regex.IsMatch(w, "[а-яё]", RegexOptions.IgnoreCase))
        {
            if (w.Split(' ').Length < 4)
                go(() => Russian(w));
            if (a.Count == 0)
            {
                string d = Machine(w, "ru", "de"),
                    e = Machine(w, "ru", "en");
                if (d != "" || e != "")
                    a.Add(R(d, e, w, "", "machine", ""));
            }
        }
        else
        {
            bool to = Regex.IsMatch(w, "^(to|the|an?) ", RegexOptions.IgnoreCase),
                art = Regex.IsMatch(w, "^(der|die|das|sich|ein|eine) ", RegexOptions.IgnoreCase);
            if (w.Split(' ').Length < 5)
            {
                if (!to)
                    go(() => German(w));
                if (!art)
                    go(() => English(w));
            }
            if (a.Count == 0 && w.Contains(' '))
            {
                bool de = DeWords.IsMatch(w);
                string ru = Machine(w, de ? "de" : "en", "ru"),
                    o = Machine(w, de ? "de" : "en", de ? "en" : "de");
                if (ru != "" || o != "")
                    a.Add(R(de ? w : o, de ? o : w, ru, "", "machine", ""));
            }
        }
        if (a.Count == 0 && net)
            throw new WebException();
        return a;
    }

    // Опечатка: что похожее есть в словаре
    public static string[] Similar(string w)
    {
        try
        {
            var d = (object[])
                new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(
                    Get(
                        "https://"
                            + (Regex.IsMatch(w, "[а-яё]", RegexOptions.IgnoreCase) ? "ru" : "de")
                            + ".wiktionary.org/w/api.php?action=opensearch&profile=fuzzy&limit=4&format=json&search="
                            + Uri.EscapeDataString(w)
                    )
                );
            return ((object[])d[1]).Cast<string>().Where(x => !x.Equals(w, StringComparison.OrdinalIgnoreCase)).Take(3).ToArray();
        }
        catch (Exception) { }
        return new string[0];
    }
}
