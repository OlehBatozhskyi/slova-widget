using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static class Web
{
    static System.Threading.Tasks.Task<Microsoft.Web.WebView2.Core.CoreWebView2Environment> env;

    public static System.Threading.Tasks.Task<Microsoft.Web.WebView2.Core.CoreWebView2Environment> Env()
    {
        if (env == null || env.IsFaulted)
        {
            Libs.Loader();
            env = Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(
                null,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SlovaWidget", "web"),
                new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions(
                    "--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion"
                )
            );
        }
        return env;
    }

    public static void Lock(Microsoft.Web.WebView2.Core.CoreWebView2 c)
    {
        c.Settings.AreDefaultContextMenusEnabled = false;
        c.Settings.AreDevToolsEnabled = false;
        c.Settings.IsStatusBarEnabled = false;
        c.Settings.IsGeneralAutofillEnabled = false;
        c.Settings.AreBrowserAcceleratorKeysEnabled = false;
        bool first = true;
        c.NavigationStarting += (s, e) =>
        {
            if (!first)
                e.Cancel = true;
            first = false;
        };
        c.NewWindowRequested += (s, e) => e.Handled = true;
    }

    // Адрес выдуманный (зона .example ничья): запрос до сети не доходит, страницу отдаёт сама программа.
    // У NavigateToString был предел 2 МБ, здесь его нет
    const string Address = "https://slova.example/";

    public static void Open(Microsoft.Web.WebView2.Core.CoreWebView2 c, string page)
    {
        c.AddWebResourceRequestedFilter(Address + "*", Microsoft.Web.WebView2.Core.CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += (s, e) =>
        {
            bool main = e.Request.Uri == Address;
            e.Response = c.Environment.CreateWebResourceResponse(
                main ? new MemoryStream(Encoding.UTF8.GetBytes(page)) : new MemoryStream(),
                main ? 200 : 404,
                main ? "OK" : "Not Found",
                "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store"
            );
        };
        c.Navigate(Address);
    }

    public static string Text(string n)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
        using (var r = new StreamReader(s, Encoding.UTF8))
            return r.ReadToEnd();
    }

    // Страница просит статью: ищем в фоне и отвечаем ей же
    public static void Wiki(Dictionary<string, object> m, Control c, Action<object> post)
    {
        var w = m["word"] as string;
        if (string.IsNullOrEmpty(w) || w.Length > 80)
            return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var o = new Dictionary<string, object> { { "t", "wiki" }, { "word", w } };
            try
            {
                var t = w.StartsWith("en:") ? Dict.EnglishInfo(w.Substring(3)) : Net.Wiki(w);
                if (t == "")
                    o["err"] = "none";
                else
                    o["text"] = t;
            }
            catch (Exception)
            {
                o["err"] = "net";
            }
            try
            {
                c.BeginInvoke((Action)(() => post(o)));
            }
            catch (InvalidOperationException) { }
        });
    }

    // Перевод примера из своих слов
    public static void Example(Dictionary<string, object> m, Control c, Action<object> post)
    {
        string w = m["text"] as string,
            from = (string)m["from"] == "en" ? "en" : "de";
        if (string.IsNullOrEmpty(w) || w.Length > 400)
            return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var o = new Dictionary<string, object> { { "t", "trex" }, { "word", w } };
            try
            {
                o["text"] = Net.Translate(w, from, "ru");
            }
            catch (Exception) { }
            try
            {
                c.BeginInvoke((Action)(() => post(o)));
            }
            catch (InvalidOperationException) { }
        });
    }

    // Страница собирается из частей: метка вида /*@core.js*/ заменяется файлом, пустые строки с метками данных наборами слов
    static string Assemble(string name)
    {
        var page = Regex.Replace(Text(name), @"/\*@([\w.-]+)\*/", m => Text(m.Groups[1].Value));
        page = Regex.Replace(page, "^[ \t]+", "", RegexOptions.Multiline); // отступы нужны только в исходниках
        foreach (var data in new[] { "info", "sent", "ex" })
        {
            var mark = "/*" + data.ToUpperInvariant() + "*/ \"\"";
            if (!page.Contains(mark))
                throw new InvalidOperationException("Нет метки " + mark);
            page = page.Replace(mark, Study.J.Serialize(Text(data + ".txt").Replace("\r", "")));
        }
        return page;
    }

    // Большое окно
    public static string WindowPage()
    {
        return Assemble("window.html");
    }

    // Стеклянные карточки. Правила повторения (core.js) у них с большим окном общие
    public static string CardPage()
    {
        return Assemble("card.html");
    }
}
