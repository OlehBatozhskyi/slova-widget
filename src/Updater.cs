using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

class Release_
{
    public Version V;
    public string Url,
        Sha;
    public long Size;
}

// Обновление из выпусков на GitHub: скачать, сверить контрольную сумму, подменить файл, перезапуститься.
static class Updater
{
    public const string Repo = "OlehBatozhskyi/slova-widget";
    public static Version Current
    {
        get { return Assembly.GetExecutingAssembly().GetName().Version; }
    }
    public static string Exe
    {
        get { return Application.ExecutablePath; }
    }

    public static string Sha(byte[] b)
    {
        using (var h = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
    }

    public static Release_ Parse(string json)
    {
        var d = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json);
        var v = Version.Parse(((string)d["tag_name"]).TrimStart('v'));
        v = new Version(v.Major, v.Minor, Math.Max(0, v.Build), 0);
        foreach (Dictionary<string, object> a in (object[])d["assets"])
        {
            if ((string)a["name"] != "Slova.exe")
                continue;
            object g;
            var dg = a.TryGetValue("digest", out g) ? g as string : null;
            var url = (string)a["browser_download_url"];
            if (dg == null || !dg.StartsWith("sha256:") || !url.StartsWith("https://github.com/" + Repo + "/"))
                break;
            return new Release_
            {
                V = v,
                Url = url,
                Sha = dg.Substring(7).ToLowerInvariant(),
                Size = Convert.ToInt64(a["size"]),
            };
        }
        throw new Exception("в выпуске нет подходящего файла.");
    }

    static WebClient Client()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var c = new WebClient { Encoding = Encoding.UTF8 };
        c.Headers[HttpRequestHeader.UserAgent] = "SlovaWidget";
        return c;
    }

    // true, если новая версия уже лежит на месте старой и нужен перезапуск
    public static bool Fetch()
    {
        Release_ r;
        using (var c = Client())
            r = Parse(c.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest"));
        if (r.V <= Current)
            return false;
        byte[] b;
        using (var c = Client())
            b = c.DownloadData(r.Url);
        if (b.LongLength != r.Size || Sha(b) != r.Sha)
            throw new Exception("файл скачался с ошибкой, попробую позже.");
        Swap(Exe, b);
        return true;
    }

    public static void Swap(string exe, byte[] b)
    {
        string fresh = exe + ".new",
            old = exe + ".old";
        File.WriteAllBytes(fresh, b);
        if (File.Exists(old))
            File.Delete(old);
        File.Move(exe, old);
        try
        {
            File.Move(fresh, exe);
        }
        catch
        {
            File.Move(old, exe);
            throw;
        }
    }

    public static void Log(string t)
    {
        try
        {
            File.WriteAllText(
                Path.Combine(Store.Dir, "update.log"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  версия " + Current.ToString(3) + ": " + t + "\r\n"
            );
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void Clean()
    {
        try
        {
            File.Delete(Exe + ".old");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
