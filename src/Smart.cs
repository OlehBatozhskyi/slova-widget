using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

// Пример для слова на панели: по возможности с другим словом, которое уже попадалось и помнится плохо. Те же правила, что на странице
static class Smart
{
    class S
    {
        public string T,
            R;
        public int[] W;
    }

    static Dictionary<string, string> toRu,
        toEn;

    // Английское предложение с тем же смыслом
    public static string Twin(Card c, string de)
    {
        if (de == "" || de == c.ExDe)
            return c.ExEn;
        try
        {
            if (by == null)
                Load();
            string r,
                e;
            return toRu.TryGetValue(de, out r) && toEn.TryGetValue(r, out e) ? e : "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    static Dictionary<string, List<S>> by;
    static string[] keys;
    static Dictionary<string, object> rec;
    static DateTime stamp;
    static readonly Dictionary<string, int> seen = new Dictionary<string, int>();
    static int tick;

    static void Load()
    {
        by = new Dictionary<string, List<S>>();
        toRu = new Dictionary<string, string>();
        toEn = new Dictionary<string, string>();
        var L = Web.Text("sent.txt").Replace("\r", "").Split('\n');
        keys = L[0].Split('\t');
        foreach (var l in L.Skip(1))
        {
            var p = l.Split('|');
            if (p.Length != 4)
                continue;
            if (p[0] == "de")
                toRu[p[1]] = p[2];
            else if (!toEn.ContainsKey(p[2]))
                toEn[p[2]] = p[1];
            var s = new S { T = p[1], W = p[3].Split(';').Select(x => int.Parse(x.Split(':')[0])).ToArray() };
            foreach (var i in s.W)
            {
                List<S> q;
                string k = p[0] + keys[i];
                if (!by.TryGetValue(k, out q))
                    by[k] = q = new List<S>();
                q.Add(s);
            }
        }
    }

    static void Study_()
    {
        var f = new FileInfo(Store.StudyFile);
        if (!f.Exists)
        {
            rec = null;
            return;
        }
        if (rec != null && f.LastWriteTimeUtc == stamp)
            return;
        stamp = f.LastWriteTimeUtc;
        var d = Study.J.DeserializeObject(Store.ReadStudy()) as Dictionary<string, object>;
        object r;
        rec = d != null && d.TryGetValue("rec", out r) ? r as Dictionary<string, object> : null;
    }

    public static double Weak(Dictionary<string, object> r)
    {
        Func<string, double> n = k =>
        {
            object v;
            return r.TryGetValue(k, out v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : 0;
        };
        if (n("r") == 0 || n("i") >= 21 && n("s") >= 0)
            return 0;
        double w =
            n("s") == 0 ? 2.5
            : n("s") < 0 ? 3
            : n("s") == 1 ? 1.2
            : 0;
        w += Math.Min(n("l"), 4) * 0.7;
        if (n("e") < 2.35)
            w += 0.6;
        if (n("i") >= 8)
            w *= 0.5;
        return w >= 0.7 ? w : 0;
    }

    public static string Pick(Card c, string lang, string own)
    {
        try
        {
            if (by == null)
                Load();
            Study_();
            List<S> q;
            if (rec == null || !by.TryGetValue(lang + c.Key, out q))
                return own;
            string best = own;
            double top = 0;
            tick++;
            foreach (var s in q)
            {
                if (s.T.Length > 64)
                    continue;
                double v = 0;
                foreach (var i in s.W)
                {
                    object r;
                    if (keys[i] != c.Key && rec.TryGetValue(keys[i] + "#" + lang, out r) && r is Dictionary<string, object>)
                        v += Weak((Dictionary<string, object>)r);
                }
                int t;
                if (v > 0 && seen.TryGetValue(s.T, out t))
                    v -= 1.6 / (1 + (tick - t) / 12.0);
                if (v > top)
                {
                    top = v;
                    best = s.T;
                }
            }
            if (top > 0)
                seen[best] = tick;
            return best;
        }
        catch (Exception)
        {
            return own;
        }
    }
}
