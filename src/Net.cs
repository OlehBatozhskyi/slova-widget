using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

static class Net
{
    static string Plain(string s)
    {
        return Regex.Replace(s.ToLowerInvariant(), "[^\\p{L}\\d]+", " ").Trim();
    }

    public static string Best(string w, string json)
    {
        string d = Parse(json);
        try
        {
            var o =
                (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json);
            var m = ((object[])o["matches"]).Cast<Dictionary<string, object>>().ToList();
            Func<Dictionary<string, object>, string, string> g = (x, k) =>
            {
                object v;
                return x.TryGetValue(k, out v) && v != null ? WebUtility.HtmlDecode(v.ToString()).Trim() : "";
            };
            var same = m.Where(x =>
                    Plain(g(x, "segment")) == Plain(w) && g(x, "translation") != "" && !g(x, "created-by").StartsWith("MT")
                )
                .GroupBy(x => Plain(g(x, "translation")))
                .OrderByDescending(x => x.Count())
                .FirstOrDefault();
            if (same != null && (same.Count() > 1 || Plain(w).Split(' ').Length > 1))
                return g(same.First(), "translation");
            var mt = m.FirstOrDefault(x => g(x, "created-by").StartsWith("MT"));
            if (mt != null && g(mt, "translation") != "")
                return g(mt, "translation");
        }
        catch (Exception) { }
        return d;
    }

    public static string Parse(string json)
    {
        var st = Regex.Match(json, "\"responseStatus\"\\s*:\\s*\"?(\\d+)");
        var m = Regex.Match(json, "\"translatedText\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        if (!st.Success || st.Groups[1].Value != "200" || !m.Success)
            throw new Exception("сервис перевода не ответил или на сегодня лимит, попробуй позже.");
        return WebUtility.HtmlDecode(Regex.Unescape(m.Groups[1].Value.Replace("\\/", "/"))).Trim();
    }

    // Страница слова из немецкого Викисловаря. Один раз скачанное лежит на диске.
    public static string Wiki(string w)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "wiki");
        Directory.CreateDirectory(dir);
        var f = Path.Combine(dir, Updater.Sha(Encoding.UTF8.GetBytes(w)).Substring(0, 24) + ".txt");
        if (File.Exists(f))
            return File.ReadAllText(f);
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        string js;
        using (var c = new WebClient { Encoding = Encoding.UTF8 })
        {
            c.Headers[HttpRequestHeader.UserAgent] =
                "SlovaWidget/" + Updater.Current.ToString(3) + " (https://github.com/" + Updater.Repo + ")";
            js = c.DownloadString(
                "https://de.wiktionary.org/w/api.php?action=parse&prop=wikitext&format=json&formatversion=2&redirects=1&page="
                    + Uri.EscapeDataString(w)
            );
        }
        var t = WikiText(js);
        if (t != "")
            File.WriteAllText(f, t, Encoding.UTF8);
        return t;
    }

    public static string WikiText(string js)
    {
        var d =
            (Dictionary<string, object>)
                new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(js);
        return d.ContainsKey("parse") ? (string)((Dictionary<string, object>)d["parse"])["wikitext"] : "";
    }

    public static string Translate(string w, string a, string b)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var c = new WebClient { Encoding = Encoding.UTF8 })
            return Best(
                w,
                c.DownloadString(
                    "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(w) + "&langpair=" + a + "%7C" + b
                )
            );
    }
}
