using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AiDeck
{
    /// <summary>Where a service shows how much of the allowance is left. Page "" = it publishes none.</summary>
    class Provider
    {
        public string Key, Page; public string Home => Page != "" ? Page : "https://" + (hosts[0].Split('.').Length == 2 ? "www." : "") + hosts[0] + "/"; string[] hosts; Regex app;
        Provider(string key, string page, string app, params string[] hosts) { Key = key; Page = page; this.hosts = hosts; this.app = new Regex("^(" + app + ")(?![a-z])", RegexOptions.IgnoreCase); }
        public bool Muse => Key == "Muse";

        static readonly Provider[] All = {
            new Provider("Muse", "https://muse.ai/", "muse", "muse.ai"),
            new Provider("Claude", "https://claude.ai/new#settings/usage", "claude", "claude.ai"),
            new Provider("ChatGPT", "https://chatgpt.com/settings/usage?tab=overview", "chatgpt|codex", "chatgpt.com"),
            new Provider("Gemini", "https://gemini.google.com/usage", "gemini", "gemini.google.com"),
            new Provider("Antigravity", "https://antigravity.google.com/remote?settingsOpen=true&settingsScreen=Usage", "antigravity", "antigravity.google.com"),
            new Provider("Grok", "https://grok.com/dashboard", "grok", "grok.com"),
            new Provider("Perplexity", "https://www.perplexity.ai/settings/account", "perplexity|comet", "perplexity.ai"),
            new Provider("Cursor", "https://cursor.com/dashboard?tab=usage", "cursor", "cursor.com"),
            new Provider("Kimi", "https://www.kimi.com/settings/subscription", "kimi", "kimi.com"),
            new Provider("Qwen", "https://chat.qwen.ai/settings/usage-billing", "qwen", "chat.qwen.ai"),
            new Provider("豆包", "", "豆包|doubao", "doubao.com"), new Provider("千问", "", "千问|通义|qianwen|tongyi", "qianwen.com", "tongyi.com"), new Provider("元宝", "", "元宝|腾讯元宝|yuanbao", "yuanbao.tencent.com"),
            new Provider("DeepSeek", "", "deepseek", "chat.deepseek.com", "deepseek.com"), new Provider("智谱", "", "智谱|chatglm", "chatglm.cn", "z.ai", "bigmodel.cn"), new Provider("文心", "", "文心|文小言", "yiyan.baidu.com"),
            new Provider("MiniMax", "", "minimax", "agent.minimaxi.com", "minimaxi.com", "minimax.io"), new Provider("讯飞星火", "", "讯飞|星火", "xinghuo.xfyun.cn"), new Provider("夸克", "", "夸克|quark", "quark.cn"),
            new Provider("Copilot", "", "microsoft copilot|copilot", "copilot.microsoft.com"), new Provider("Mistral", "", "mistral|le chat", "chat.mistral.ai", "mistral.ai") };

        /// <summary>Any other web page can be shown the way to its usage page too.</summary>
        static readonly Dictionary<string, Provider> others = new Dictionary<string, Provider>();
        public static Provider Of(Item i)
        {
            if (i.IsWeb) { var h = Store.Host(i.Url); var k = All.FirstOrDefault(p => p.hosts.Any(x => h == x || h.EndsWith("." + x))); if (k != null || h == "") return k; if (!others.TryGetValue(h, out k)) others[h] = k = new Provider(h, "", "(?!)", h); return k; }
            if (Folders.Is(i)) return null; var n = Path.GetFileNameWithoutExtension(i.Exe); if (i.Args.Contains("claude") && AppTile.IsConsole(i.Exe)) n = "claude";
            return All.FirstOrDefault(p => p.app.IsMatch(n)) ?? All.FirstOrDefault(p => p.app.IsMatch(i.Name.Trim()));
        }
    }

    /// <summary>
    /// Opens a service's own usage page out of sight, in the account's own profile, and reads the text that a person would see there.
    /// One page at a time; it is closed again right away.
    /// </summary>
    static class QuotaReader
    {
        static readonly System.Threading.SemaphoreSlim one = new System.Threading.SemaphoreSlim(1);
        public static async Task<Usage> Read(MainForm main, string profile, Provider p)
        {
            Route route; main.State.Routes.TryGetValue(p.Key, out route);
            await one.WaitAsync(); WebView2 v = null;
            try
            {
                var env = await main.WebEnvironment(); var opt = env.CreateCoreWebView2ControllerOptions(); opt.ProfileName = profile;
                v = new WebView2 { Bounds = new Rectangle(-9000, 0, (int)(1280 * main.Scale), (int)(900 * main.Scale)), TabStop = false }; main.Canvas.Controls.Add(v);
                await v.EnsureCoreWebView2Async(env, opt); var c = v.CoreWebView2; c.IsMuted = true;
                c.NewWindowRequested += (s, e) => e.Handled = true; c.DownloadStarting += (s, e) => e.Cancel = true; c.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
                var last = new Usage { Error = "none" };
                if (route == null) return await Watch(main, v, p, p.Page, 35, last);
                // 先直接打开记住的那一页；看不到额度再从首页照着点一遍
                if (route.Url != "") { last = await Watch(main, v, p, route.Url, route.Sel.Count > 0 ? 12 : 30, last); if (last.Error == "" || last.Error == "login" || route.Sel.Count == 0) return last; }
                c.Navigate(route.Home); await Task.Delay(5000);
                for (int i = 0; i < route.Sel.Count; i++)
                {
                    bool done = false; var script = PageScript.Step.Replace("__S__", Store.ToJson(route.Sel[i])).Replace("__X__", Store.ToJson(route.Text[i]));
                    for (int k = 0; k < 8 && !done; k++) { if (v.IsDisposed || main.IsDisposed) return last; done = await c.ExecuteScriptAsync(script) == "true"; await Task.Delay(1000); }
                    if (!done) return new Usage { Error = SignIn(c.Source, p) ? "login" : "route" };
                }
                return await Watch(main, v, p, null, 12, last);
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException || e is WebView2RuntimeNotFoundException || e is ObjectDisposedException) { return new Usage { Error = "open" }; }
            finally { if (v != null) { main.Canvas.Controls.Remove(v); v.Dispose(); } one.Release(); }
        }
        static async Task<Usage> Watch(MainForm main, WebView2 v, Provider p, string open, int seconds, Usage last)
        {
            var c = v.CoreWebView2; if (open != null) c.Navigate(open); var end = DateTime.Now.AddSeconds(seconds); int good = 0, signIn = 0;
            while (DateTime.Now < end)
            {
                await Task.Delay(1500); if (v.IsDisposed || main.IsDisposed) return last;
                if (SignIn(c.Source, p)) { if (++signIn >= 3) return new Usage { Error = "login" }; continue; }
                var text = Store.FromJsonString(await c.ExecuteScriptAsync(TextOf)); var u = UsageText.Parse(text, DateTime.Now);
                if (u.Error == "" && ++good >= 2) return u;                          // 等页面数字稳定
                if (u.Error == "") last = u;
                else if (text.Length < 6000 && Regex.IsMatch(text, @"^\s*(sign in|log in|登录|登入|continue with google|使用 google)", RegexOptions.IgnoreCase | RegexOptions.Multiline) && ++signIn >= 5) return new Usage { Error = "login" };
            }
            return last;
        }
        public const string TextOf = "document.body?document.body.innerText.slice(0,60000):''";
        static bool SignIn(string url, Provider p)
        {
            Uri u, h; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !Uri.TryCreate(p.Home, UriKind.Absolute, out h) || u.Scheme == "about") return false;
            var path = u.AbsolutePath.ToLowerInvariant(); return u.Host.StartsWith("accounts.") || u.Host.StartsWith("auth.") || path.Contains("/login") || path.Contains("/signin") || path.Contains("/sign-in") || u.Query.Contains("onboarding");
        }

        /// <summary>The person signs in here, on the service's own page; the app never sees the password.</summary>
        public static async void SignInWindow(MainForm main, string profile, Provider p, string name, Action done)
        {
            var f = new Form { Text = L.F("{0}：登录后关掉这个窗口，就会显示额度", name), StartPosition = FormStartPosition.Manual, ClientSize = new Size(1050, 780), BackColor = Theme.Back, Icon = main.Icon, ShowInTaskbar = false, TopMost = true };
            var v = new WebView2 { Dock = DockStyle.Fill }; f.Controls.Add(v); f.FormClosed += (s, e) => { v.Dispose(); done(); }; main.Center(f); f.Show(main); f.TopMost = false; f.Activate();
            try { var env = await main.WebEnvironment(); var opt = env.CreateCoreWebView2ControllerOptions(); opt.ProfileName = profile; await v.EnsureCoreWebView2Async(env, opt); v.CoreWebView2.Navigate(p.Home); }
            catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException || e is WebView2RuntimeNotFoundException || e is ObjectDisposedException) { if (!f.IsDisposed) f.Close(); }
        }
    }
}
