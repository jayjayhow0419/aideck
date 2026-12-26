using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AiDeck
{
    abstract class Tile : IDisposable
    {
        public readonly Item Item; protected readonly MainForm Main;
        public Rectangle Bounds, Body; public bool Shown;
        public Image Icon; public string Status = "", Action = "";
        public virtual bool InUse => false;   // the keyboard goes to this one
        public bool Fresh;      // a message came that nobody has looked at yet
        public Usage Usage; public Rectangle QuotaRect, NameRect; public int HeadH; public bool TwoRows; public readonly Provider Provider; protected DateTime nextUsage = DateTime.Now.AddSeconds(12); protected int fails; bool reading;
        protected Tile(Item i, MainForm m) { Item = i; Main = m; Provider = Provider.Of(i); }
        /// <summary>The sign-in that the allowance is read with: a web tile's own, or a separate one for a desktop program.</summary>
        protected string QuotaProfile => Item.IsWeb ? "p" + Item.Id : "q" + (Item.QuotaId != "" ? Item.QuotaId : Item.Id);
        public Route Route { get { Route x; return Provider != null && Main.State.Routes.TryGetValue(Provider.Key, out x) ? x : null; } }
        /// <summary>There is a page that can be read for this service.</summary>
        public bool Readable => Provider != null && (Provider.Page != "" || Route != null);
        protected DateTime Next(bool ok) { int m = Main.State.QuotaMinutes; return m == 0 ? DateTime.MaxValue : DateTime.Now.AddMinutes(ok ? m : Math.Min(120, Math.Max(m, 5) * Math.Pow(2, Math.Min(fails, 5) - 1))); }
        public void IntervalChanged() { if (Usage != null && Usage.Error == "") nextUsage = Main.State.QuotaMinutes == 0 ? DateTime.MaxValue : Usage.Read.AddMinutes(Main.State.QuotaMinutes); else if (Main.State.QuotaMinutes > 0 && nextUsage == DateTime.MaxValue) nextUsage = DateTime.Now; }
        /// <summary>Shows what was read before the tile was taken out, until it is time to read again.</summary>
        public void Recall(Usage u) { Usage = u; IntervalChanged(); }
        public bool NeedsSignIn => !Item.IsWeb && !Item.QuotaSignedIn && Readable && (Usage == null || Usage.Windows.Count == 0);
        public virtual void ReadUsageNow() { nextUsage = DateTime.MinValue; fails = 0; ReadPage(); Asked = reading; }
        /// <summary>The person clicked and the answer is not there yet.</summary>
        public bool Asked;
        public void QuotaClick() { if (NeedsSignIn || (Usage != null && Usage.Error == "login" && !Item.IsWeb)) QuotaReader.SignInWindow(Main, QuotaProfile, Provider, Item.Name, () => { Item.QuotaSignedIn = true; Main.SaveSoon(); Usage = null; ReadUsageNow(); Main.Repaint(this); }); else { ReadUsageNow(); Main.Repaint(this); } }
        protected async void ReadPage()
        {
            if (reading || !Readable || (Provider.Muse && Item.IsWeb)) return;
            if (Usage != null && Usage.Stale && Usage.Read < DateTime.Now.AddMinutes(-2)) nextUsage = DateTime.MinValue;
            if (DateTime.Now < nextUsage) return;
            // 同一家的网页已经在 AiDeck 里登录：直接用它的数字
            if (!Item.IsWeb && !Item.QuotaSignedIn) { var o = Main.SameAccount(this); if (o != null && o.Usage != null && o.Usage.Error == "" && o.Usage != Usage) { Usage = o.Usage; Main.Repaint(this); } return; }
            reading = true;
            try
            {
                var u = await QuotaReader.Read(Main, QuotaProfile, Provider);
                if (u.Error == "") { Usage = u; fails = 0; } else { fails++; if (Usage == null || Usage.Error != "" || Usage.Read < DateTime.Now.AddHours(-3)) Usage = u; Program.Note(Provider.Key + " 额度: " + u.Error); }
                nextUsage = Next(u.Error == "");
                if (Asked && u.Error != "" && u.Error != "login" && !Item.IsWeb) Main.Toast("还是没读到「{0}」的额度。可以打开它的额度页看看", Item.Name, "打开额度页", () => QuotaReader.SignInWindow(Main, QuotaProfile, Provider, Item.Name, () => { ReadUsageNow(); Main.Repaint(this); }));
            }
            finally { reading = Asked = false; Main.Repaint(this); }
        }
        /// <summary>Puts the content at Body, or hides it.</summary>
        public abstract void Place(bool visible);
        public abstract void DoAction();
        public virtual void Tick() { }
        public virtual void Focus() { }
        protected void Say(string status, string action) { if (Status == status && Action == action) return; Status = status; Action = action; Main.Repaint(this); }
        public virtual void Dispose() { Icon?.Dispose(); Icon = null; }
    }

    class WebTile : Tile
    {
        WebView2 view; bool starting, disposed; string scriptId; int usageFails; readonly string token = Guid.NewGuid().ToString("N");
        public string ProfileName => "p" + Item.Id;
        public bool IsMuse => Provider != null && Provider.Muse;
        public WebTile(Item i, MainForm m) : base(i, m) { }
        public override bool InUse => view != null && !view.IsDisposed && view.ContainsFocus;
        CoreWebView2 Core => view == null || view.IsDisposed ? null : view.CoreWebView2;

        public override void Place(bool visible)
        {
            Shown = visible;
            if (view == null) { if (visible && !starting && Status == "") Start(); return; }
            if (visible)
            {
                if (view.Bounds != Body) view.Bounds = Body;
                ApplyZoom();
                if (!view.Visible && Status == "") view.Visible = true;
            }
            else if (view.Visible) view.Visible = false;
        }

        async void Start()
        {
            starting = true; bool gate = false;
            try
            {
                await Main.WebGate.WaitAsync(); gate = true;       // 一个接一个打开，启动时不卡
                if (disposed) return;
                var env = await Main.WebEnvironment();
                if (disposed) return;
                view = new WebView2 { Bounds = Body, Visible = false, DefaultBackgroundColor = Theme.Card };
                Main.Canvas.Controls.Add(view);
                var opt = env.CreateCoreWebView2ControllerOptions();
                opt.ProfileName = ProfileName;                        // 每个窗口独立的登录
                await view.EnsureCoreWebView2Async(env, opt);
                if (disposed) return;
                var c = Core;
                ApplyTheme();
                c.Settings.IsStatusBarEnabled = false;
                c.Settings.IsPasswordAutosaveEnabled = false;
                c.NewWindowRequested += OnNewWindow;
                c.WebMessageReceived += OnMessage;
                c.FaviconChanged += async (s, e) => await LoadIcon();
                c.SourceChanged += (s, e) => { var u = Store.Resumable(c.Source, Item.Url); if (u != "" && u != Item.LastUrl) { Item.LastUrl = u; Main.SaveSoon(); } };
                c.NavigationCompleted += (s, e) => { if (teach != null) RunLearn(true); if (nextUsage < DateTime.Now.AddSeconds(8)) nextUsage = DateTime.Now.AddSeconds(8); };
                c.ProcessFailed += (s, e) => Main.Later(() => Failed(e.ProcessFailedKind));
                await c.AddScriptToExecuteOnDocumentCreatedAsync(PageScript.Drag.Replace("__T__", token));   // before Boot, which turns dropped addresses into windows
                if (disposed) return;
                c.DownloadStarting += Main.Download;
                scriptId = await c.AddScriptToExecuteOnDocumentCreatedAsync(BootScript());
                if (disposed) return;
                await c.AddScriptToExecuteOnDocumentCreatedAsync(PageScript.Watch.Replace("__T__", token));
                if (disposed) return;
                c.Navigate(Item.LastUrl != "" ? Item.LastUrl : Item.Url);
                Say("", "");
                Place(Shown);
            }
            catch (WebView2RuntimeNotFoundException) { Drop(); Say("缺少 Microsoft Edge WebView2", "去下载"); }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Drop(); if (!disposed) Say("网页打不开：" + e.Message.Split('\n')[0], "重试"); }
            finally { starting = false; if (gate) Main.WebGate.Release(); }
        }

        public void ApplyTheme() { try { if (Core != null) Core.Profile.PreferredColorScheme = Theme.Dark ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light; } catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { } }
        void Drop() { if (view != null) { Main.Canvas.Controls.Remove(view); view.Dispose(); view = null; } }

        void Failed(CoreWebView2ProcessFailedKind k)
        {
            if (disposed) return;
            if (k == CoreWebView2ProcessFailedKind.BrowserProcessExited) { Main.ForgetEnvironment(); Drop(); Say("网页组件意外退出", "重新打开"); }
            else if (k == CoreWebView2ProcessFailedKind.RenderProcessExited) { if (view != null) view.Visible = false; Say("这个网页崩溃了", "重新加载"); }
        }

        string BootScript() => PageScript.Boot.Replace("__T__", token).Replace("__H__", Store.ToJson(Main.State.Hides));

        public async void RefreshHides()
        {
            var c = Core; if (c == null) return;
            try
            {
                if (scriptId != null) c.RemoveScriptToExecuteOnDocumentCreated(scriptId);
                scriptId = await c.AddScriptToExecuteOnDocumentCreatedAsync(BootScript());
                await c.ExecuteScriptAsync("window.__aideck&&window.__aideck.hides(" + Store.ToJson(Main.State.Hides) + ")");
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { }
        }
        public async void Pick() { var c = Core; if (c == null) return; view.Focus(); await c.ExecuteScriptAsync("window.__aideck&&window.__aideck.pick()"); }

        void OnMessage(object s, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> d;
            try { d = Store.FromJson(e.WebMessageAsJson); } catch (Exception x) when (x is ArgumentException || x is InvalidOperationException) { return; }
            object k, t, v;
            if (d == null || !d.TryGetValue("k", out k) || !token.Equals(k) || !d.TryGetValue("t", out t)) return;
            if ("new".Equals(t)) { if (!Main.State.NoNewMark && Catalog.IsChat(e.Source)) Main.MarkNew(this, true); return; }
            if ("seen".Equals(t)) { Main.MarkNew(this, false); return; }
            if ("img".Equals(t)) { if (d.TryGetValue("src", out v) && v is string) Main.PictureStarts(this, (string)v); return; }
            if ("imgend".Equals(t)) { Main.PictureEnds(this); return; }
            if ("dropimg".Equals(t)) { object px, py; d.TryGetValue("x", out px); d.TryGetValue("y", out py); Main.PictureDropped(this, Number(px), Number(py)); return; }
            if ("grab".Equals(t)) { d.TryGetValue("d", out v); grabbed?.TrySetResult(v as string ?? ""); return; }
            if ("usage".Equals(t))
            {
                if (!IsMuse || !Store.Host(e.Source).EndsWith("muse.ai")) return;
                d.TryGetValue("d", out v);
                var u = Usage.Parse(v as Dictionary<string, object>); Main.UsageDone();
                object id; var du = v as Dictionary<string, object>;
                if (u.Error == "" && du != null && du.TryGetValue("id", out id) && id is string && System.Text.RegularExpressions.Regex.IsMatch((string)id, "^[0-9a-f]{40,64}$") && Main.State.MuseAction != (string)id) { Main.State.MuseAction = (string)id; Main.SaveSoon(); }
                if (u.Error == "" || Usage == null || (DateTime.Now - Usage.Read).TotalHours > 2) Usage = u;
                if (u.Error == "") usageFails = 0; else Program.Note("Muse 余额: " + u.Error);
                nextUsage = u.Error == "" ? Next(true) : DateTime.Now.AddMinutes(++usageFails < 4 ? 1 : 30);
                Main.Repaint(this);
            }
            else if ("step".Equals(t) && teach != null)
            {
                object x; d.TryGetValue("sel", out v); d.TryGetValue("text", out x); var sel = v as string; if (string.IsNullOrEmpty(sel) || sel.Length > 1000 || teach.Sel.Count >= 12) return;
                teach.Sel.Add(sel); teach.Text.Add(x as string ?? ""); LookForUsage();
            }
            else if ("hide".Equals(t) && d.TryGetValue("sel", out v) && v is string && ((string)v).Length < 2000) Main.AddHide(Store.Host(e.Source), (string)v);
            else if ("drop".Equals(t) && d.TryGetValue("url", out v)) { var u = Store.CleanUrl(v as string); if (u != null) Main.Later(() => Main.AddUrlDropped(u)); }
        }

        static double Number(object o) => o is int ? (int)o : o is decimal ? (double)(decimal)o : o is double ? (double)o : 0;
        TaskCompletionSource<string> grabbed;
        /// <summary>The bytes of a picture that this page shows, or null: from the page's own cache, or else loaded by the page.</summary>
        public async Task<byte[]> Picture(string src)
        {
            var c = Core; if (c == null) return null;
            try
            {
                if (src.StartsWith("data:")) return FromData(src);
                if (!src.StartsWith("blob:")) try
                {
                    await c.CallDevToolsProtocolMethodAsync("Page.enable", "{}"); var tree = Store.FromJson(await c.CallDevToolsProtocolMethodAsync("Page.getFrameTree", "{}"));
                    var id = ((tree["frameTree"] as Dictionary<string, object>)["frame"] as Dictionary<string, object>)["id"] as string;
                    var r = Store.FromJson(await c.CallDevToolsProtocolMethodAsync("Page.getResourceContent", Store.ToJson(new Dictionary<string, object> { { "frameId", id }, { "url", src } })));
                    var s = r["content"] as string; if (!string.IsNullOrEmpty(s)) return true.Equals(r["base64Encoded"]) ? Convert.FromBase64String(s) : System.Text.Encoding.UTF8.GetBytes(s);
                }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is KeyNotFoundException || e is NullReferenceException || e is FormatException || e is System.Runtime.InteropServices.COMException) { }
                var w = grabbed = new TaskCompletionSource<string>(); await c.ExecuteScriptAsync("window.__aidrag&&window.__aidrag.grab(" + Store.ToJson(src) + ")");
                return await Task.WhenAny(w.Task, Task.Delay(12000)) == w.Task ? FromData(w.Task.Result) : null;
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { return null; }
        }
        static byte[] FromData(string s) { int i = s.IndexOf(','); if (i < 0) return null; try { return s.Substring(0, i).EndsWith(";base64") ? Convert.FromBase64String(s.Substring(i + 1)) : System.Text.Encoding.UTF8.GetBytes(Uri.UnescapeDataString(s.Substring(i + 1))); } catch (FormatException) { return null; } }
        public async void ExpectPicture(bool on) { try { if (Core != null) await Core.ExecuteScriptAsync("window.__aidrag&&(window.__aidrag.on=" + (on ? "true" : "false") + ")"); } catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { } }
        /// <summary>Hands a file to the page as if it had been dropped there. False when the page does not take it.</summary>
        public async Task<bool> Give(byte[] data, string name, string type, double x, double y)
        {
            if (Core == null || data.Length > 12000000) return false; Focus(); var at = System.Globalization.CultureInfo.InvariantCulture;
            try { var r = await Core.ExecuteScriptAsync("window.__aidrag?window.__aidrag.give('" + Convert.ToBase64String(data) + "'," + Store.ToJson(name) + "," + Store.ToJson(type) + "," + x.ToString(at) + "," + y.ToString(at) + "):''"); return r != null && r != "null" && r.Length > 2; }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { return false; }
        }

        public override void ReadUsageNow() { if (IsMuse) { nextUsage = DateTime.MinValue; Tick(); } else base.ReadUsageNow(); }

        // ---------- 学习去额度页的路线 ----------
        Route teach; HashSet<string> before;
        void RunLearn(bool on) { try { var _ = Core?.ExecuteScriptAsync("window.__aideck&&window.__aideck.learn(" + (on ? "true" : "false") + ")"); } catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { } }
        static string Mark(Window w) => w.Group + w.Name + "|" + w.Left + "|" + w.Resets;
        async Task<Usage> UsageHere() { try { return UsageText.Parse(Store.FromJsonString(await Core.ExecuteScriptAsync(QuotaReader.TextOf)), DateTime.Now); } catch (Exception e) when (e is InvalidOperationException || e is NullReferenceException || e is System.Runtime.InteropServices.COMException) { return new Usage { Error = "open" }; } }
        public async void Teach()
        {
            if (Core == null || Provider == null) return;
            var now = await UsageHere(); teach = new Route { Home = Item.Url }; before = new HashSet<string>(now.Windows.Select(Mark)); RunLearn(true); AskTeach();
        }
        void AskTeach() { Main.Toast("请在「{0}」里点开能看到剩余额度的那一页，看到后点“就是这页”", Item.Name, "就是这页", FinishTeach); }
        /// <summary>After each click: if an allowance has just appeared, the page is found.</summary>
        async void LookForUsage()
        {
            for (int i = 0; i < 4 && teach != null; i++) { await Task.Delay(900); if (teach == null) return; var u = await UsageHere(); if (teach != null && u.Windows.Any(w => w.Resets != null && !before.Contains(Mark(w)))) { Keep(u); return; } }
        }
        async void FinishTeach()
        {
            if (teach == null) return; var u = await UsageHere(); if (teach == null) return;
            if (u.Error != "") { teach = null; RunLearn(false); Main.Toast("这一页没找到额度数字（要有百分比，或“已用 / 总量”）", "", "再试一次", Teach); return; }
            Keep(u);
        }
        void Keep(Usage u)
        {
            var r = teach; teach = null; RunLearn(false); if (r == null) return;
            var url = Core?.Source ?? ""; if (Store.Host(url) == Store.Host(Item.Url) || Store.Host(url).EndsWith("." + Store.Host(Item.Url))) r.Url = url.Split('?')[0].TrimEnd('/') != Item.Url.TrimEnd('/') && !url.Contains("token=") && !url.Contains("code=") ? url : "";
            Main.State.Routes[Provider.Key] = r; Usage = u; fails = 0; nextUsage = Next(true); Main.SaveSoon(); Main.Repaint(this);
            Main.Toast("记住了，以后会自动更新额度", "", "", null);
        }

        void OnNewWindow(object s, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // 登录弹窗必须和原网页共用登录，所以在同一个账号里开小窗
            var def = e.GetDeferral(); e.Handled = true;
            var f = e.WindowFeatures;
            Popup(e, def, f.HasSize ? new Size((int)f.Width, (int)f.Height) : new Size(1000, 720));
        }
        async void Popup(CoreWebView2NewWindowRequestedEventArgs e, CoreWebView2Deferral def, Size size)
        {
            var w = new Form { Text = Item.Name, StartPosition = FormStartPosition.Manual, ClientSize = new Size(Math.Max(420, Math.Min(1400, size.Width)), Math.Max(420, Math.Min(1000, size.Height))), BackColor = Theme.Back, Icon = Main.Icon, ShowInTaskbar = false };
            var v = new WebView2 { Dock = DockStyle.Fill };
            w.Controls.Add(v);
            try
            {
                Main.Center(w); w.Show(Main);
                var env = await Main.WebEnvironment(); var opt = env.CreateCoreWebView2ControllerOptions(); opt.ProfileName = ProfileName;
                await v.EnsureCoreWebView2Async(env, opt);
                v.CoreWebView2.WindowCloseRequested += (a, b) => Main.Later(w.Close);
                v.CoreWebView2.DocumentTitleChanged += (a, b) => w.Text = v.CoreWebView2.DocumentTitle + " — " + Store.Host(v.CoreWebView2.Source);
                v.CoreWebView2.NewWindowRequested += OnNewWindow; v.CoreWebView2.DownloadStarting += Main.Download;
                e.NewWindow = v.CoreWebView2;
            }
            catch (Exception) when (w.IsDisposed || v.IsDisposed || v.CoreWebView2 == null) { if (!w.IsDisposed) w.Close(); }
            finally { def.Complete(); }
            w.FormClosed += (a, b) => v.Dispose();
        }

        async Task LoadIcon()
        {
            try
            {
                using (var st = await Core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
                {
                    if (st == null || disposed) return;
                    var ms = new MemoryStream(); await st.CopyToAsync(ms); if (ms.Length == 0) return;
                    ms.Position = 0; Icon?.Dispose(); using (var i = Image.FromStream(ms)) Icon = new Bitmap(i); Main.Repaint(this);
                }
            }
            catch (Exception e) when (e is ArgumentException || e is NullReferenceException || e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { }
        }

        public void ApplyZoom()
        {
            if (Core == null) return;
            double w = view.Width / Main.Scale;
            double z = Item.Zoom > 0 ? Item.Zoom / 100.0 : w < 380 ? 0.75 : w < 560 ? 0.8 : w < 800 ? 0.9 : 1;
            if (Math.Abs(view.ZoomFactor - z) > 0.001) view.ZoomFactor = z;
        }

        public override async void Tick()
        {
            var c = Core; if (c == null) return; ReadPage();
            if (IsMuse && Usage != null && Usage.Stale && Usage.Read < DateTime.Now.AddMinutes(-2)) nextUsage = DateTime.MinValue;
            try
            {
                if (IsMuse && Status == "" && DateTime.Now >= nextUsage && Main.UsageStart())
                {
                    nextUsage = DateTime.Now.AddMinutes(20); await c.ExecuteScriptAsync(PageScript.MuseUsage.Replace("__ID__", Main.State.MuseAction)); }
                if (busyTick || Status != "" || teach != null) return; busyTick = true;
                try
                {
                    if (DateTime.Now >= reloadAt)
                    {
                        if (DateTime.Now > reloadUntil) reloadAt = DateTime.MaxValue;
                        else if (await c.ExecuteScriptAsync("!window.__aiwatch||window.__aiwatch.free()") == "true") { reloadAt = DateTime.MaxValue; c.Reload(); }
                        else reloadAt = DateTime.Now.AddSeconds(20);
                    }
                    else if (Main.State.Nudge && DateTime.Now >= nextNudge) { nextNudge = DateTime.Now.AddSeconds(60); await c.ExecuteScriptAsync("window.__aiwatch&&window.__aiwatch.nudge()"); }
                }
                finally { busyTick = false; }
                // 看不见的网页不休眠：一休眠，和网站的连接会断，AI 的回复就收不到了
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException || e is ObjectDisposedException) { }
        }

        bool busyTick; DateTime reloadAt = DateTime.MaxValue, reloadUntil, nextNudge = DateTime.Now.AddSeconds(60);
        /// <summary>The connection was gone: loads the page again as soon as nobody is using it.</summary>
        public void ReloadWhenFree() { reloadAt = DateTime.Now.AddSeconds(10); reloadUntil = DateTime.Now.AddHours(1); }
        public void Reload() { reloadAt = DateTime.MaxValue; if (Core != null) { if (Status != "") { Say("", ""); } Core.Reload(); Place(Shown); } else { Say("", ""); Place(Shown); } }
        public void Home() { if (Core != null) Core.Navigate(Item.Url); }
        public override void DoAction()
        {
            if (Action == "去下载") { MainForm.Open("https://developer.microsoft.com/microsoft-edge/webview2/"); Say("装好后点重试", "重试"); return; }
            Reload();
        }
        public override void Focus() { if (view != null && view.Visible) view.Focus(); }
        /// <summary>Deletes this account's cookies and storage for good.</summary>
        public bool DeleteProfile() { if (Core == null) return false; Core.Profile.Delete(); return true; }
        public override void Dispose() { disposed = true; Drop(); base.Dispose(); }
    }

    class AppTile : Tile
    {
        public IntPtr Hwnd; Docked saved; uint launched; HashSet<IntPtr> before; DateTime waitUntil = DateTime.MinValue; int seen; IntPtr candidate; Rectangle lastTarget, lastResult; Padding edge; bool edgeKnown; bool small; int corrections; Rectangle fastTarget; DateTime fastAt, attachedAt; public DateTime IdleSince = DateTime.MaxValue;
        public AppTile(Item i, MainForm m) : base(i, m) { }
        public override bool InUse => Hwnd != IntPtr.Zero && Native.GetForegroundWindow() == Hwnd;
        public bool Alive => Hwnd != IntPtr.Zero && Native.IsWindow(Hwnd);
        static readonly HashSet<string> Consoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe", "OpenConsole.exe", "WindowsTerminal.exe", "wt.exe", "wsl.exe", "explorer.exe" };
        public static bool IsConsole(string exe) => Consoles.Contains(Path.GetFileName(exe ?? ""));
        string ExeName => Path.GetFileName(Item.Exe);

        /// <summary>Takes over a window that is already open.</summary>
        public void Attach(IntPtr h)
        {
            Hwnd = h; away = Away.No; AwaySince = DateTime.MaxValue; lastTarget = Rectangle.Empty; edgeKnown = small = false; corrections = 0; attachedAt = DateTime.Now;
            if (Item.Exe == "") Item.Exe = Native.ExePath(Native.Pid(h));
            var r = Native.Rect(h);
            saved = new Docked { Hwnd = h.ToInt64(), Pid = Native.Pid(h), Exe = ExeName, Style = Native.Style(h), X = r.X, Y = r.Y, W = r.Width, H = r.Height };
            Item.LastHwnd = saved.Hwnd; Item.LastPid = saved.Pid;
            Main.State.Docks.RemoveAll(d => d.Hwnd == saved.Hwnd); Main.State.Docks.Add(saved); Main.SaveNow();
            if (Native.IsZoomed(h) || Native.IsIconic(h)) Native.ShowWindowAsync(h, Native.SW_SHOWNOACTIVATE);
            if (!Item.KeepCaption && Native.HasSystemCaption(h, (int)(20 * Main.Scale))) Native.StripCaption(h);
            if (Icon == null) LoadIcon(saved.Pid);
            folderTitle = null; folderTries = 0; FollowFolder();
            Native.TaskbarButton(h, false);
            Say("", "");
            Main.Relayout();
        }
        string folderTitle;
        /// <summary>Keeps up with the folder that the window shows, so that the same one opens next time. A name given by the person stays.</summary>
        void FollowFolder()
        {
            if (!Folders.Is(Item) || !Alive) return; var title = Native.Title(Hwnd); if (title == folderTitle) return;
            string name, place = Folders.Of(Hwnd, out name); if (place == null && ++folderTries < 6) return;     // the Explorer may be busy: ask again
            folderTitle = title; folderTries = 0; if (place == null || Item.Args == Folders.Args(place)) return;
            if (name != "" && (Item.Args == "" || Item.Name == Folders.Title(Folders.Place(Item.Args)) || Item.Name == folderName)) Item.Name = name;
            folderName = name; Item.Args = Folders.Args(place); Main.SaveSoon(); Main.Repaint(this);
        }
        string folderName; int folderTries;
        void LoadIcon(long pid)
        {
            try { var p = Native.ExePath((uint)pid); if (p != "") using (var i = System.Drawing.Icon.ExtractAssociatedIcon(p)) Icon = i?.ToBitmap(); }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is System.ComponentModel.Win32Exception) { }
        }

        /// <summary>Puts the window back the way it was.</summary>
        /// <param name="drop">Where it was dropped, or null for its old place.</param>
        public void Detach(Point? drop = null)
        {
            var h = Hwnd; Hwnd = IntPtr.Zero; bool was = Hidden; away = Away.No;
            if (saved != null && h != IntPtr.Zero && drop != null)
            {
                var a = Screen.FromPoint(drop.Value).WorkingArea; saved.W = Math.Min(Math.Max(saved.W, 300), a.Width); saved.H = Math.Min(Math.Max(saved.H, 200), a.Height);
                saved.X = Math.Max(a.Left, Math.Min(a.Right - saved.W, drop.Value.X - saved.W / 2)); saved.Y = Math.Max(a.Top, Math.Min(a.Bottom - saved.H, drop.Value.Y - 12));
            }
            if (saved != null) { if (h != IntPtr.Zero) Restore(saved, was || Native.IsWindowVisible(h)); Main.State.Docks.Remove(saved); saved = null; }
        }
        public static void Restore(Docked d, bool show = true)
        {
            var h = new IntPtr(d.Hwnd);
            if (!Native.IsWindow(h) || Native.Pid(h) != d.Pid) return;
            if (Native.Style(h) != d.Style && d.Style != 0) Native.SetStyle(h, (d.Style & ~0x31000000L) | (Native.Style(h) & 0x31000000L)); // keep current visible/min/max bits
            if (Native.IsIconic(h) && show) Native.ShowWindowAsync(h, Native.SW_SHOWNOACTIVATE);
            if (d.W > 50 && d.H > 50) Native.MoveFast(h, new Rectangle(d.X, d.Y, d.W, d.H), false);
            if (show) { Native.ShowWindowAsync(h, Native.SW_SHOWNA); Native.TaskbarButton(h, true); }
        }

        public void StartOrFind()
        {
            if (Alive) return;
            var last = new IntPtr(Item.LastHwnd);                 // 上次用的窗口还开着就接着用
            if (Item.LastHwnd != 0 && Native.IsWindow(last) && Native.Pid(last) == Item.LastPid && Main.FreeWindows().Contains(last)) { Attach(last); return; }
            if (Plain)
            {
                var h = Main.FreeWindows().OrderByDescending(Area).FirstOrDefault(Matches);
                if (h != IntPtr.Zero) { Attach(h); return; }
                if (Main.Twin(this) != null) { Main.Later(() => Main.Merge(this)); return; }   // 同一个软件的窗口已经在里面了
            }
            if (Folders.Is(Item) && Item.Args != "")
            {
                if (Folders.Missing(Item.Args)) { Say("找不到这个文件夹，可能已删除或搬走", "重试"); return; }
                var w = Main.FreeWindows().FirstOrDefault(ShowsFolder); if (w != IntPtr.Zero) { Attach(w); return; }
            }
            Launch();
        }
        bool ShowsFolder(IntPtr h)
        {
            if (Native.ClassOf(h) != "CabinetWClass") return false; string name, place = Folders.Of(h, out name); return place != null && Folders.Same(place, Folders.Place(Item.Args));
        }
        /// <summary>An ordinary program that is started without a command of its own.</summary>
        public bool Plain => Item.Args == "" && !IsConsole(Item.Exe);
        public bool OnScreen => Alive && (Hidden || Native.IsWindowVisible(Hwnd));
        public bool SameApp(AppTile o) => o != this && Plain && o.Plain && ((ExeName != "" && string.Equals(ExeName, o.ExeName, StringComparison.OrdinalIgnoreCase)) || (Item.AppId != "" && Item.AppId == o.Item.AppId));
        public bool Matches(IntPtr h)
        {
            var pid = Native.Pid(h);
            if (Item.AppId.Contains("!") && Native.AppId(pid) == Item.AppId) return true;
            return ExeName != "" && string.Equals(Path.GetFileName(Native.ExePath(pid)), ExeName, StringComparison.OrdinalIgnoreCase);
        }
        public void Launch()
        {
            before = new HashSet<IntPtr>(Native.AppWindows()); launched = 0; var exe = Store.FindExe(Item.Exe);
            if (exe == "" && Item.AppId == "") { Say("找不到这个软件，可能已卸载或搬走", "重试"); return; } seen = 0; candidate = IntPtr.Zero;
            try
            {
                var si = Item.AppId != "" ? new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + Item.AppId)
                                          : new ProcessStartInfo(exe, Item.Args.Replace("{data}", Store.Dir)) { UseShellExecute = true };
                if (Item.AppId == "" && Item.Dir != "" && Directory.Exists(Item.Dir)) si.WorkingDirectory = Item.Dir;
                using (var p = Process.Start(si)) if (p != null && Item.AppId == "") launched = (uint)p.Id;
                waitUntil = DateTime.Now.AddSeconds(40); Say("正在打开…", "");
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException || e is IOException)
            { waitUntil = DateTime.MinValue; Say("打不开：" + e.Message, "重试"); }
        }

        static long Area(IntPtr h) { var r = Native.Rect(h); return (long)r.Width * r.Height; }
        uint samePid;
        public override void Tick()
        {
            ReadPage();
            if (Hwnd == IntPtr.Zero)
            {
                if (waitUntil == DateTime.MinValue) return;
                if (DateTime.Now > waitUntil) { waitUntil = DateTime.MinValue; if (samePid != 0) { samePid = 0; Say("已关闭", "打开"); return; } Say("没等到它的窗口。你也可以把窗口直接拖进来", "重试"); return; }
                var h = Main.FreeWindows().OrderByDescending(Area).FirstOrDefault(w => { var r = Native.Rect(w); if (r.Width < 240 || r.Height < 160) return false;
                    if (Folders.Is(Item) && Item.Args != "") return !before.Contains(w) && ShowsFolder(w);
                    if (samePid != 0) return Native.Pid(w) == samePid && !before.Contains(w);
                    if (Item.Exe == "" && !before.Contains(w)) return true;       // 第一次打开：认它新开的窗口
                    if (launched != 0 && !before.Contains(w) && Native.IsDescendant(Native.Pid(w), launched)) return true;
                    return Matches(w) && (!before.Contains(w) || (Item.Args == "" && !IsConsole(Item.Exe))); });
                if (h == IntPtr.Zero || h != candidate) { candidate = h; seen = 0; return; }
                if (++seen >= 1) { samePid = 0; Attach(h); }                       // 连续两次看到同一个窗口，避开一闪而过的启动画面
                return;
            }
            if (!Native.IsWindow(Hwnd))
            {
                uint pid = saved != null ? (uint)saved.Pid : 0; Main.State.Docks.Remove(saved); saved = null; Hwnd = IntPtr.Zero;
                if (DateTime.Now < waitUntil) { candidate = IntPtr.Zero; Say("正在打开…", ""); } else if (pid != 0 && !Folders.Is(Item) && Native.ExePath(pid) != "")
                { // 很多软件登录后会关掉登录窗、换一个主窗口：等 6 秒，把新窗口接上
                    samePid = pid; before = Main.OlderWindows(); candidate = IntPtr.Zero; seen = 0; waitUntil = DateTime.Now.AddSeconds(6); Say("正在切换窗口…", ""); }
                else { waitUntil = DateTime.MinValue; Say("已关闭", "打开"); }
                return;
            }
            if (Main.MovingWindow == Hwnd) return; FollowFolder();
            // 按了软件自己的“最大化”：当作在 AiDeck 里放大 / 缩回
            if (Shown && Native.IsZoomed(Hwnd) && !Native.IsIconic(Hwnd) && (DateTime.Now - attachedAt).TotalSeconds > 3)
            { Native.ShowWindowAsync(Hwnd, Native.SW_SHOWNOACTIVATE); Main.ToggleBig(this); return; }
            if (Hidden) { if (Status != "") Say("", ""); }
            else if (Native.IsIconic(Hwnd)) Say("已最小化", "恢复");
            else if (!Hidden && !Native.IsWindowVisible(Hwnd)) { if (Status != "正在打开…" || DateTime.Now > waitUntil) Say("在后台运行", "打开"); }
            else { if (Shown) { Main.KeepAbove(this); Native.TaskbarButton(Hwnd, false); } if (Status != "") Say("", ""); if (Shown) Settle(); }
            if (Status == "") IdleSince = DateTime.MaxValue; else if (IdleSince == DateTime.MaxValue) IdleSince = DateTime.Now;
        }

        // 不在画面里的软件从不“隐藏”：Claude 这类软件被外部隐藏再显示，内容会变成一片白。
        // 切换分类 / 放大别的窗口时挪到屏幕外；AiDeck 最小化时跟着最小化，这两种它们自己都能正常处理
        enum Away { No, Parked, Minimized }
        Away away = Away.No; public DateTime AwaySince = DateTime.MaxValue;
        public bool Hidden => away != Away.No;

        public override void Place(bool visible)
        {
            Shown = visible;
            if (!Alive) return;
            if (!visible)
            {
                var want = Main.WindowState == FormWindowState.Minimized ? Away.Minimized : Away.Parked;
                if (away == want || (away == Away.No && (Native.IsIconic(Hwnd) || !Native.IsWindowVisible(Hwnd)))) return;
                if (want == Away.Minimized) Native.ShowWindowAsync(Hwnd, 7);
                else
                {
                    if (away == Away.Minimized) Native.ShowWindowAsync(Hwnd, Native.SW_SHOWNOACTIVATE);
                    var r = Native.Rect(Hwnd); Native.Park(Hwnd, r.X, SystemInformation.VirtualScreen.Bottom + 300);
                }
                away = want; AwaySince = DateTime.Now; return;
            }
            if (away == Away.No && Native.IsIconic(Hwnd)) return;
            var from = away; away = Away.No; AwaySince = DateTime.MaxValue;
            if (from == Away.Minimized || Native.IsZoomed(Hwnd)) Native.ShowWindowAsync(Hwnd, Native.SW_SHOWNOACTIVATE);
            var target = Main.Canvas.RectangleToScreen(Body);
            if (edgeKnown)
            {
                // 不等对方响应：它忙的时候 AiDeck 也不会卡。0.8 秒一次的检查会补正没到位的
                if (from != Away.No || target != fastTarget || Native.VisibleRect(Hwnd) != target)
                { Native.MoveFast(Hwnd, Frame(target), small); if (target != fastTarget) corrections = 0; fastTarget = target; fastAt = DateTime.Now; lastTarget = Rectangle.Empty; }
            }
            else Settle();
            if (from != Away.No) { Native.TaskbarButton(Hwnd, false); Main.RaiseSoon(); Repaint(); }
        }
        Rectangle Frame(Rectangle t) => Rectangle.FromLTRB(t.Left - edge.Left, t.Top - edge.Top, t.Right + edge.Right, t.Bottom + edge.Bottom);
        /// <summary>A one-pixel resize makes the program draw its whole content again.</summary>
        public async void Repaint()
        {
            await Task.Delay(350); if (!Alive || !Shown || !edgeKnown || Main.Interactive) return;
            var h = Hwnd; var r = Frame(Main.Canvas.RectangleToScreen(Body)); Native.MoveFast(h, new Rectangle(r.X, r.Y, r.Width, r.Height - 1), small); fastAt = DateTime.Now;
            await Task.Delay(80); if (!Alive || h != Hwnd || !Shown) return;
            Native.MoveFast(h, Frame(Main.Canvas.RectangleToScreen(Body)), small); fastAt = DateTime.Now;
        }
        /// <summary>Checks that the window is where it belongs and corrects it once.</summary>
        void Settle()
        {
            if (!Alive || Native.IsIconic(Hwnd) || Main.Interactive || (DateTime.Now - fastAt).TotalMilliseconds < 500) return;
            var target = Main.Canvas.RectangleToScreen(Body); var now = Native.VisibleRect(Hwnd); bool ok = true;
            // 终端按字符格取整、有的软件有最小尺寸：放过一次就不再反复推它
            if (now != target && corrections < 4 && (target != lastTarget || now != lastResult)) { corrections++; ok = Native.Fit(Hwnd, target, ref small); lastTarget = target; lastResult = Native.VisibleRect(Hwnd); }
            var o = Native.Outer(Hwnd, target); edge = new Padding(target.Left - o.Left, target.Top - o.Top, o.Right - target.Right, o.Bottom - target.Bottom); edgeKnown = true;
            if (!ok) { Detach(); Say("Windows 不让移动它，可能是以管理员身份运行的", "重试"); }
        }
        public override void DoAction()
        {
            if (Action == "恢复" && Alive) { Native.ShowWindowAsync(Hwnd, Native.SW_SHOWNOACTIVATE); Say("", ""); }
            else if (Status == "在后台运行") Wake();
            else StartOrFind();
        }
        /// <summary>Closed to the tray: starting the program again makes it show its window.</summary>
        void Wake() { var h = Hwnd; var s = saved; Launch(); if (waitUntil == DateTime.MinValue) return; Hwnd = h; saved = s; Say("正在打开…", ""); }
        public override void Focus() { if (Alive && Shown) Native.SetForegroundWindow(Hwnd); }
        public override void Dispose() { Detach(); base.Dispose(); }
    }
}
