using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace AiDeck
{
    class Surface : Panel { public Surface() { DoubleBuffered = true; ResizeRedraw = true; } }

    class MainForm : Form
    {
        public State State; public readonly Surface Canvas = new Surface(); readonly Surface bar = new Surface();
        readonly List<Tile> tiles = new List<Tile>(); LayoutResult layout = new LayoutResult();
        readonly Timer tick = new Timer { Interval = 800 }, save = new Timer { Interval = 1500 }, follow = new Timer { Interval = 50 };
        readonly ToolTip tip = new ToolTip { InitialDelay = 500 }; string tipText = "";
        readonly Toast toast; readonly Native.WinEventProc hookProc; IntPtr hook1, hook2;
        public readonly System.Threading.SemaphoreSlim WebGate = new System.Threading.SemaphoreSlim(1); public bool Interactive;
        readonly Stopwatch pace = Stopwatch.StartNew(); readonly Queue<HashSet<IntPtr>> history = new Queue<HashSet<IntPtr>>(); DateTime usageBusy = DateTime.MinValue;
        /// <summary>One account reads its allowance at a time; the first finds the reader, the rest reuse it.</summary>
        public bool UsageStart() { if (DateTime.Now < usageBusy) return false; usageBusy = DateTime.Now.AddSeconds(30); return true; }
        public void UsageDone() { usageBusy = DateTime.MinValue; }
        /// <summary>Windows that already existed a few seconds ago.</summary>
        public HashSet<IntPtr> OlderWindows() => history.Count > 0 ? history.Peek() : new HashSet<IntPtr>();
        Tile big, pressBig; bool dragOut, raising; bool closing, dropReady, urlOver;
        public IntPtr MovingWindow = IntPtr.Zero; Rectangle moveStart; bool moveIsResize;
        Task<CoreWebView2Environment> env;
        public float Scale => DeviceDpi / 96f;
        int S(double v) => (int)Math.Round(v * Scale);
        Font fText, fBold, fIcon, fSmall;

        static readonly string[][] Presets = Catalog.Web.Where(x => x != null).ToArray();
        static readonly string[] CodeApps = { "cmd", "powershell", "pwsh", "windowsterminal", "conhost", "code", "cursor", "windsurf", "codex", "antigravity", "devenv", "idea64", "pycharm64", "trae", "qoder", "codebuddy", "kiro", "zed", "warp" };

        public MainForm()
        {
            Text = "AiDeck"; AutoScaleMode = AutoScaleMode.None; BackColor = Theme.Back; KeyPreview = true; MinimumSize = new Size(420, 320);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception e) when (e is ArgumentException || e is IOException) { }
            State = Store.Load(); L.Use(State.Lang); Theme.Load(State.Theme); BackColor = Theme.Back;
            foreach (var d in State.Docks.ToList()) AppTile.Restore(d);          // 上次异常退出时没放回去的窗口
            State.Docks.Clear();
            Controls.Add(Canvas); Controls.Add(bar);
            Fonts();
            var wa = Screen.PrimaryScreen.WorkingArea; var b = new Rectangle(State.X, State.Y, State.W, State.H);
            StartPosition = FormStartPosition.Manual;
            Bounds = State.W > 300 && Screen.AllScreens.Any(s => { var x = Rectangle.Intersect(s.WorkingArea, b); return x.Width > 150 && x.Height > 100; }) ? b
                : new Rectangle(wa.X + wa.Width / 12, wa.Y + wa.Height / 14, wa.Width * 5 / 6, wa.Height * 6 / 7);
            if (State.Max) WindowState = FormWindowState.Maximized;
            toast = new Toast(() => Canvas.RectangleToScreen(Canvas.ClientRectangle));

            Canvas.Paint += PaintCanvas; bar.Paint += PaintBar;
            Canvas.MouseDown += CanvasDown; Canvas.MouseMove += CanvasMove; Canvas.MouseUp += CanvasUp; Canvas.MouseDoubleClick += CanvasDouble; Canvas.MouseLeave += (s, e) => Hover(null, ""); Canvas.MouseCaptureChanged += (s, e) => { if (!Canvas.Capture && MouseButtons == MouseButtons.None) Later(() => { if (MouseButtons == MouseButtons.None) MouseLost(); }); };
            bar.MouseDown += BarDown; bar.MouseMove += (s, e) => { var h = HitBar(e.Location); if (h != barHover) { barHover = h; bar.Invalidate(); tip.SetToolTip(bar, L.T(h == "best" ? "一键优化布局" : h == "add" ? "添加" : h == "more" ? "菜单" : "")); } bar.Cursor = h == null ? Cursors.Default : Cursors.Hand; }; bar.MouseLeave += (s, e) => { barHover = null; bar.Invalidate(); };
            foreach (var p in new[] { Canvas, bar })
            {
                p.AllowDrop = true;
                p.DragEnter += (s, e) => { e.Effect = Droppable(e.Data) ? (e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.Link : DragDropEffects.None; urlOver = e.Effect != DragDropEffects.None; Canvas.Invalidate(); bar.Invalidate(); };
                p.DragLeave += (s, e) => { urlOver = false; Canvas.Invalidate(); bar.Invalidate(); };
                p.DragDrop += (s, e) => { urlOver = false; Canvas.Invalidate(); bar.Invalidate(); var d = Dropped(e.Data); Later(() => { if (d.Item1 != null) AddUrlDropped(d.Item1); else if (d.Item2 != null) AddProgram(d.Item2); }); };
            }
            foreach (var i in State.Items) tiles.Add(Make(i));
            tick.Tick += (s, e) => { if (DateTime.Now > nextLook) LookForUpdate(false); if (tiles.Any(t => !t.Item.IsWeb)) { history.Enqueue(new HashSet<IntPtr>(Native.AppWindows())); if (history.Count > 8) history.Dequeue(); } foreach (var t in tiles.ToArray()) t.Tick(); foreach (var t in tiles.OfType<AppTile>().Where(t => t.IdleSince < DateTime.Now.AddSeconds(-10) && !t.OnScreen).ToArray()) Merge(t); }; save.Tick += (s, e) => SaveNow(); follow.Tick += (s, e) => FollowDrag();
            hookProc = OnWinEvent; SystemEvents.UserPreferenceChanged += SystemThemeChanged;
            Shown += (s, e) =>
            {
                hook1 = Native.SetWinEventHook(Native.EV_MOVE_START, Native.EV_MOVE_END, IntPtr.Zero, hookProc, 0, 0, 2);
                hook2 = Native.SetWinEventHook(Native.EV_FOREGROUND, Native.EV_FOREGROUND, IntPtr.Zero, hookProc, 0, 0, 2);
                Relayout(); foreach (var t in tiles.OfType<AppTile>().ToArray()) t.StartOrFind(); tick.Start(); Catalog.Look(); nextLook = DateTime.Now.AddSeconds(20);
            };
        }
        Tile Make(Item i) => i.IsWeb ? (Tile)new WebTile(i, this) : new AppTile(i, this);
        void Fonts() { fText?.Dispose(); fBold?.Dispose(); fIcon?.Dispose(); fSmall?.Dispose(); fSmall = new Font(Theme.FontName, 11f * Scale, GraphicsUnit.Pixel); fText = new Font(Theme.FontName, 12f * Scale, GraphicsUnit.Pixel); fBold = new Font(Theme.FontName, 12.5f * Scale, FontStyle.Bold, GraphicsUnit.Pixel); fIcon = new Font(Theme.FontName, 15f * Scale, GraphicsUnit.Pixel); }

        // ---------- shared helpers ----------
        public void Later(Action a) { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); }
        public static void Open(string url) { try { using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) { } } catch (System.ComponentModel.Win32Exception) { } }
        public Task<CoreWebView2Environment> WebEnvironment() => env ?? (env = CoreWebView2Environment.CreateAsync(null, Path.Combine(Store.Dir, "WebView"), new CoreWebView2EnvironmentOptions("--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows")));
        public void ForgetEnvironment() { env = null; }
        public void Toast(string text, string arg, string button, Action act) => toast.Say(L.F(text, arg), button, act, button == "就是这页" ? 600000 : 7000);
        public void SaveSoon() { save.Stop(); save.Start(); }
        public void SaveNow()
        {
            save.Stop();
            State.Items = tiles.Select(t => t.Item).ToList();
            try { Store.Save(State); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { toast?.Say("保存失败：" + e.Message); }
        }
        public void Repaint(Tile t) => Canvas.Invalidate(t.Bounds);
        public IEnumerable<IntPtr> FreeWindows() { var used = new HashSet<IntPtr>(tiles.OfType<AppTile>().Select(t => t.Hwnd)); return Native.AppWindows().Where(h => !used.Contains(h)); }
        AppTile TileOf(IntPtr h) => h == IntPtr.Zero ? null : tiles.OfType<AppTile>().FirstOrDefault(t => t.Hwnd == h);
        Category Cat(string id) => State.Cats.FirstOrDefault(c => c.Id == id) ?? State.Cats[0];

        // ---------- layout ----------
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); if (State == null) return; int h = S(42); bar.Bounds = new Rectangle(0, 0, ClientSize.Width, h); Canvas.Bounds = new Rectangle(0, h, ClientSize.Width, Math.Max(0, ClientSize.Height - h)); Relayout(); }
        protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); Fonts(); PerformLayout(); }
        protected override void OnMove(EventArgs e) { base.OnMove(e); if (State != null) PlaceApps(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.ThemeTitleBar(Handle, Theme.Dark, Theme.Back); }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); focus++; RaiseApps(); }
        bool Minimized => WindowState == FormWindowState.Minimized;

        public void Relayout()
        {
            if (closing || !IsHandleCreated) return; layouts++;
            int gap = big != null ? 0 : S(6); var area = Rectangle.Inflate(Canvas.ClientRectangle, -gap, -gap);
            if (big != null && (!InView(big) || !tiles.Contains(big))) { SetBig(null); return; }
            List<Group> groups;
            if (big != null) groups = new List<Group> { new Group { Cat = big.Item.Cat, Ids = { big.Item.Id } } };
            else groups = GroupsNow();
            layout = Grids.Compute(area, big != null ? "big" : State.View, groups, State.Weights, gap, S(330), S(260));
            foreach (var t in tiles)
            {
                Rectangle r; bool on = layout.Tiles.TryGetValue(t.Item.Id, out r);
                if (on) { t.Bounds = r; int h = S(28); t.Body = new Rectangle(r.X + 1, r.Y + h, Math.Max(1, r.Width - 2), Math.Max(1, r.Height - h - 1)); }
                t.Place(on && !Minimized);
            }
            Canvas.Invalidate(); bar.Invalidate();
        }
        bool InView(Tile t) => State.View == "all" || t.Item.Cat == State.View;
        void PlaceApps() { foreach (var t in tiles.OfType<AppTile>()) if (t.Shown && t.Hwnd != MovingWindow) t.Place(!Minimized); }
        /// <summary>Docked windows sit right above this window, never above anything else.</summary>
        public void RaiseApps() { if (Minimized || closing) return; foreach (var t in tiles.OfType<AppTile>()) if (t.Shown && t.Alive && Native.IsWindowVisible(t.Hwnd)) Native.RaiseAbove(t.Hwnd, Handle); }
        /// <summary>Many events ask for this at once; do it a single time after they are through.</summary>
        public void RaiseSoon() { if (raising) return; raising = true; Later(async () => { await Task.Delay(60); raising = false; RaiseApps(); }); }
        /// <summary>Repairs the order when a docked window ended up behind us.</summary>
        public void KeepAbove(AppTile t)
        {
            if (Minimized || closing || MovingWindow != IntPtr.Zero || ordering || !Native.IsWindowVisible(t.Hwnd) || Native.IsAbove(t.Hwnd, Handle)) return;
            ordering = true;
            try
            {
                var f = Native.GetForegroundWindow(); if (f == Handle || TileOf(f) != null) { Native.RaiseAbove(t.Hwnd, Handle); return; }
                // 我们不在最前：把它插到本窗口正上方，不挡住别人的窗口
                Native.SlipAbove(t.Hwnd, Handle); if (Native.IsAbove(t.Hwnd, Handle)) return;
                bool tidy, front; IntPtr low; Native.Order(DockedNow(), Handle, out tidy, out front, out low); if (front) Native.ToTop(t.Hwnd);
            }
            finally { ordering = false; }
        }

        // ---------- windows dragged in and out ----------
        /// <summary>A docked program that is out of view was called up, by Alt+Tab or one of its notifications: show it.</summary>
        void Reveal(AppTile t)
        {
            if (closing || !tiles.Contains(t) || !t.Hidden) return;
            if (big != null && big != t) big = null; if (!InView(t)) State.View = "all";
            if (Minimized) Native.ShowWindowAsync(Handle, 9);
            Relayout(); t.Focus();
        }
        bool ordering; int layouts, paints, orders, focus;
        HashSet<IntPtr> DockedNow() => new HashSet<IntPtr>(tiles.OfType<AppTile>().Where(t => t.Shown && t.Alive && !Native.IsIconic(t.Hwnd) && Native.IsWindowVisible(t.Hwnd)).Select(t => t.Hwnd));
        /// <summary>Windows is about to bring this form forward: slip in below the docked windows instead of covering them for a moment.</summary>
        void BeforeOrder(IntPtr pos)
        {
            int flags = System.Runtime.InteropServices.Marshal.ReadInt32(pos, 32);
            var after = System.Runtime.InteropServices.Marshal.ReadIntPtr(pos, 8);
            if ((flags & 4) != 0 || after == new IntPtr(1)) return;
            orders++; var d = DockedNow(); if (d.Count == 0) return;
            bool tidy, front; IntPtr low; Native.Order(d, Handle, out tidy, out front, out low);
            // 弹出菜单、提示时 Windows 会顺带把本窗口往前提（after 是那个菜单）：已经排好就不动，否则会盖住软件闪一下
            if (tidy && (front || after != IntPtr.Zero)) { System.Runtime.InteropServices.Marshal.WriteInt32(pos, 32, flags | 4); return; }
            ordering = true;
            try { foreach (var h in d) Native.ToTop(h); Native.Order(d, Handle, out tidy, out front, out low); if (low != IntPtr.Zero && Native.IsAbove(low, Handle)) System.Runtime.InteropServices.Marshal.WriteIntPtr(pos, 8, low); }
            finally { ordering = false; }
        }
        void OnWinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (closing || obj != 0 || h == IntPtr.Zero) return;
            if (ev == Native.EV_FOREGROUND)
            {
                var t = TileOf(h) ?? TileOf(Native.GetAncestor(h, 3)); if (t == null) return;
                if (t.Hidden) { if (t.AwaySince < DateTime.Now.AddSeconds(-1) && !Native.IsIconic(t.Hwnd)) Later(() => Reveal(t)); return; }
                if (Minimized) return;
                Native.TaskbarButton(t.Hwnd, false);
                // 已经排好就什么都不动，否则每次点击都会闪
                bool tidy, front; IntPtr low; Native.Order(DockedNow(), Handle, out tidy, out front, out low); if (tidy) return;
                ordering = true;
                try { foreach (var o in DockedNow()) if (o != t.Hwnd) Native.ToTop(o); Native.SetWindowPos(Handle, t.Hwnd, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); }
                finally { ordering = false; }
            }
            else if (ev == Native.EV_MOVE_START)
            {
                MovingWindow = h; moveStart = Native.VisibleRect(h); var p = Cursor.Position; int m = S(5);
                moveIsResize = p.X < moveStart.Left + m || p.X > moveStart.Right - m || p.Y > moveStart.Bottom - m || p.Y < moveStart.Top + S(3);
                follow.Start();
            }
            else if (ev == Native.EV_MOVE_END) { follow.Stop(); var w = MovingWindow; MovingWindow = IntPtr.Zero; bool ready = dropReady; dropReady = false; Canvas.Invalidate(); if (w == h) Dropped(h, ready || Over(h)); }
        }
        bool Over(IntPtr h)
        {
            if (moveIsResize || Minimized || !Visible) return false;
            var p = Cursor.Position; if (!RectangleToScreen(ClientRectangle).Contains(p)) return false;
            var below = Native.NextWindowAt(h, p); return below == Handle || TileOf(below) != null;   // 只有直接拖在本窗口上面才算
        }
        void FollowDrag() { bool r = MovingWindow != IntPtr.Zero && TileOf(MovingWindow) == null && Native.IsAppWindow(MovingWindow) && Over(MovingWindow); if (r != dropReady) { dropReady = r; Canvas.Invalidate(); } }
        void Dropped(IntPtr h, bool over)
        {
            var t = TileOf(h);
            if (t != null)
            {
                bool outside = !moveIsResize && !RectangleToScreen(ClientRectangle).Contains(Cursor.Position);
                if (outside) Release(t, true, Cursor.Position); else t.Place(t.Shown);
                return;
            }
            if (!over || !Native.IsAppWindow(h)) return;
            var exe = Path.GetFileName(Native.ExePath(Native.Pid(h)));
            if (Browsers.Is(exe))
            {
                var title = Native.Title(h); var pre = Presets.FirstOrDefault(x => title.IndexOf(x[0], StringComparison.OrdinalIgnoreCase) >= 0);
Action<string> read = u => Later(() =>
                {
                    if (u != null) { Activate(); AddUrlDropped(u); }
                    else toast.Say("没读到网址：拖地址栏里的网址，或直接填", "填网址", () => AskUrl(pre?[0] ?? "", pre?[1] ?? ""), 9000);
                });
                Browsers.ReadAddress(h, read); return;
            }
            Adopt(h);
        }
        void Adopt(IntPtr h)
        {
            uint pid = Native.Pid(h); var path = Native.ExePath(pid);
            var appId = Native.ClassOf(h) == "ApplicationFrameWindow" ? "" : Native.AppId(pid);
            if (path == "") { toast.Say("这个窗口收不了，可能是以管理员身份运行的"); return; }
            // 同一个软件的格子空着（窗口关了或隐藏了）：放回那一格，不再多出一个
            if (Native.ClassOf(h) == "CabinetWClass" && Path.GetFileName(path).Equals(Folders.Exe, StringComparison.OrdinalIgnoreCase)) { AdoptFolder(h, path); return; }
            var idle = tiles.OfType<AppTile>().FirstOrDefault(x => x.Plain && !x.OnScreen && x.Matches(h));
            if (idle != null) { idle.Detach(); idle.Attach(h); return; }
            var name = Path.GetFileNameWithoutExtension(path); 
            try { var d = FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d) && d.Length < 40) name = d.Trim(); } catch (FileNotFoundException) { }
            var item = Store.Recall(State, new Item { Kind = "app", Name = name, Exe = path, AppId = appId, Cat = GuessCat(path, name) }); name = item.Name;
            var t = (AppTile)AddItem(item); t.Attach(h);
            toast.Say(L.F("已收入「{0}」", name), "撤销", () => Release(t, false));
        }
        /// <summary>A folder window: called after the folder, and opened there again next time.</summary>
        void AdoptFolder(IntPtr h, string exe)
        {
            string name, place = Folders.Of(h, out name); var args = place == null ? "" : Folders.Args(place);
            var idle = tiles.OfType<AppTile>().FirstOrDefault(x => Folders.Is(x.Item) && !x.Alive && args != "" && x.Item.Args == args); if (idle != null) { idle.Attach(h); return; }
            var item = new Item { Kind = "app", Name = name != "" ? name : L.T("文件夹"), Exe = exe, Args = args, Cat = GuessCat(exe, "") }; if (args != "") item = Store.Recall(State, item);
            var t = (AppTile)AddItem(item); t.Attach(h); toast.Say(L.F("已收入「{0}」", item.Name), "撤销", () => Release(t, false));
        }
        void AddFolder(string path)
        {
            var i = Store.Recall(State, new Item { Kind = "app", Name = Folders.Title(path), Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), Folders.Exe), Args = Folders.Args(path), Cat = GuessCat(Folders.Exe, "") });
            ((AppTile)AddItem(i)).StartOrFind();
        }
        void AskFolder()
        {
            using (var d = new FolderBrowserDialog { Description = L.T("选一个文件夹放进来"), ShowNewFolderButton = false }) if (d.ShowDialog(this) == DialogResult.OK && Directory.Exists(d.SelectedPath)) AddFolder(d.SelectedPath);
        }
        /// <summary>Another tile that already holds a window of the same program.</summary>
        public AppTile Twin(AppTile t) => tiles.OfType<AppTile>().FirstOrDefault(o => t.SameApp(o) && o.OnScreen);
        public void Merge(AppTile t) { var o = Twin(t); if (!tiles.Contains(t) || o == null) return; var n = t.Item.Name; if (t.Item.QuotaSignedIn && !o.Item.QuotaSignedIn) { Store.TakeSignIn(o.Item, t.Item); if (t.Usage != null) o.Recall(t.Usage); } Remove(t); toast.Say(L.F("「{0}」的另一个窗口已经关了，空格子已合并", n)); }
        /// <summary>The only web tile of the same service, if there is exactly one: most likely the same account.</summary>
        public Tile SameAccount(Tile t) { var l = tiles.Where(o => o != t && o.Item.IsWeb && o.Provider != null && o.Provider == t.Provider).Take(2).ToList(); return l.Count == 1 ? l[0] : null; }
        string GuessCat(string exe, string name)
        {
            var n = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant(); var id = CodeApps.Contains(n) ? "code" : Catalog.IsAi(n) || Catalog.IsAi(name) ? "app" : Store.OtherCat(State) ?? "app";
            return State.Cats.Any(c => c.Id == id) ? id : State.Cats[0].Id;
        }

        // ---------- adding and removing ----------
        readonly Dictionary<string, Usage> lastUsage = new Dictionary<string, Usage>();
        Tile AddItem(Item i)
        {
            if (State.Cats.All(c => c.Id != i.Cat)) i.Cat = State.Cats[0].Id;
            State.Programs.RemoveAll(p => p.Id == i.Id); var t = Make(i); Usage u; if (lastUsage.TryGetValue(i.Id, out u)) t.Recall(u); tiles.Add(t); SetBig(null); if (State.View != "all") State.View = i.Cat;
            SaveNow(); Relayout(); return t;
        }
        string FreshName(string n) { if (tiles.All(t => t.Item.Name != n)) return n; for (int i = 2; ; i++) if (tiles.All(t => t.Item.Name != n + " " + i)) return n + " " + i; }
        static string NameFor(string url)
        {
            var h = Store.Host(url); var p = Presets.Where(x => Store.Host(x[1]) == h && url.StartsWith(x[1].TrimEnd('/'), StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x[1].Length).FirstOrDefault();
            if (p != null) return p[0]; var parts = h.Split('.'); var s = parts.Length >= 2 ? parts[parts.Length - 2] : h; return s.Length == 0 ? h : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
        public void AddUrlDropped(string url)
        {
            var old = State.Released.Where(r => Store.Host(r.Url) == Store.Host(url)).ToList();
            if (old.Count > 0)
            {
                var m = NewMenu(); foreach (var o in old) { var x = o; Add(m.Items, L.F("放回「{0}」（登录还在）", x.Name), () => BringBack(x)); }
                Add(m.Items, "新账号", () => AddWeb(url, NameFor(url), 1)); m.Show(Cursor.Position); return;
            }
            AddWeb(url, NameFor(url), 1);
        }
        void BringBack(Item i) { State.Released.Remove(i); AddItem(i); }
        void AddWeb(string url, string name, int count)
        {
            var home = Store.Resumable(url, url); if (home == "" ) home = url;
            var added = new List<Tile>();
            for (int i = 1; i <= count; i++) added.Add(AddItem(new Item { Kind = "web", Url = home, Name = FreshName(count > 1 ? name + " " + i : name), Cat = "web" }));
            toast.Say(count > 1 ? L.F("已加入 {0} 个独立账号，各登录一次即可", count) : L.F("已收入「{0}」，登录一次即可", added[0].Item.Name), "撤销", () => { foreach (var t in added) if (tiles.Contains(t)) Remove(t); }, 7000);
        }
        void AskUrl(string name, string url)
        {
            if (url == "") try { url = Store.CleanUrl(Clipboard.GetText()) ?? ""; } catch (System.Runtime.InteropServices.ExternalException) { }
            using (var d = new Dialog("添加网页", Icon))
            {
                var u = d.Field("网址", url); var n = d.Field("名称", name); var c = d.Number("账号数量", 1, 12, 1);
                d.Note("每个账号一个独立窗口，登录互不影响。第一次要各登录一次，以后自动登录。");
                d.Check = () => Store.CleanUrl(u.Text) == null ? "网址不对，例如 muse.ai" : null;
                if (d.Ask(this, "添加")) { var clean = Store.CleanUrl(u.Text); AddWeb(clean, n.Text.Trim() == "" ? NameFor(clean) : n.Text.Trim(), (int)c.Value); }
            }
        }
        void AddFound(Found f)
        {
            var i = Store.Recall(State, new Item { Kind = "app", Name = f.Name, Exe = f.Exe, AppId = f.AppId, Args = f.Args, Cat = GuessCat(f.Exe != "" ? f.Exe : f.Name, f.Name) });
            ((AppTile)AddItem(i)).StartOrFind();
        }
        void AddProgram(string path)
        {
            var target = path; if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) target = ShortcutTarget(path) ?? path;
            if (Directory.Exists(target)) { AddFolder(target); return; }
            var i = Store.Recall(State, new Item { Kind = "app", Exe = target, Name = FreshName(Path.GetFileNameWithoutExtension(path)), Cat = GuessCat(target, Path.GetFileNameWithoutExtension(path)), Dir = Path.GetDirectoryName(target) ?? "" });
            ((AppTile)AddItem(i)).StartOrFind();
        }
        static string ShortcutTarget(string lnk)
        {
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); string t = sh.CreateShortcut(lnk).TargetPath; return string.IsNullOrEmpty(t) ? null : t; }
            catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is ArgumentNullException) { return null; }
        }
        void Remove(Tile t) { if (big == t) SetBig(null); tiles.Remove(t); t.Dispose(); SaveNow(); Relayout(); }
        void Release(Tile t, bool undo, Point? drop = null)
        {
            var i = t.Item; var h = (t as AppTile)?.Hwnd ?? IntPtr.Zero;
            if (i.IsWeb) { State.Released.RemoveAll(r => r.Id == i.Id); State.Released.Add(i); } else Store.Remember(State, i);
            if (t.Usage != null && t.Usage.Error == "") lastUsage[i.Id] = t.Usage;
            (t as AppTile)?.Detach(drop);
            Remove(t); if (drop != null && h != IntPtr.Zero) Native.SetForegroundWindow(h);
            if (i.IsWeb) { Open(i.LastUrl != "" ? i.LastUrl : i.Url); toast.Say("已释放到浏览器，以后不会自动打开", "撤销", () => BringBack(i)); }
            else if (undo) toast.Say(L.F("已释放「{0}」，以后不会自动打开", i.Name), "撤销", () => { var n = (AppTile)AddItem(i); if (Native.IsWindow(h)) n.Attach(h); else n.StartOrFind(); });
        }
        void DeleteForever(WebTile t)
        {
            if (MessageBox.Show(this, L.F("删除「{0}」和它在本机保存的登录？\n\n网站上的账号和聊天不受影响，但这里要重新登录。这一步不能撤销。", t.Item.Name), "AiDeck", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            try { if (!t.DeleteProfile()) { toast.Say("网页还没打开，先点“重试”再删除"); return; } } catch (Exception e) when (e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { toast.Say("删除登录失败：" + e.Message); return; }
            Remove(t);
        }
        /// <summary>Closes a separate browser window and deletes its own login folder, nothing else.</summary>
        void DeleteBrowser(AppTile t)
        {
            var part = Browsers.Folder(t.Item.Args); if (part == "") return;
            if (MessageBox.Show(this, L.F("删除「{0}」和它在本机保存的登录？\n\n网站上的账号和聊天不受影响，但这里要重新登录。这一步不能撤销。", t.Item.Name), "AiDeck", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            var h = t.Hwnd; var pid = h == IntPtr.Zero ? 0 : Native.Pid(h); t.Detach(); Remove(t);
            if (pid != 0) foreach (var w in Native.AppWindows().Where(w => Native.Pid(w) == pid).ToList()) Native.Close(w);   // 同一个独立浏览器的其他窗口也关掉，否则文件删不掉
            var id = part.Substring(part.LastIndexOf('\\') + 1); State.Released.RemoveAll(r => r.Id == id); SaveNow();
            var dir = Path.Combine(Store.Dir, part);
            new System.Threading.Thread(() =>
            {
                string error = "";
                for (int n = 0; n < 20; n++)            // 浏览器关掉后还会占用文件几秒
                {
                    System.Threading.Thread.Sleep(1000);
                    try { if (Directory.Exists(dir)) Directory.Delete(dir, true); error = ""; break; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { error = e.Message; }
                }
                Later(() => { if (error == "") toast.Say("登录已删除"); else toast.Say("删除登录失败：" + error); });
            }) { IsBackground = true }.Start();
        }
        void UseBrowser(WebTile t, Browser b)
        {
            // 独立的数据目录：不碰你平时用的浏览器，也能和其他账号分开
            var i = t.Item; var n = new Item { Kind = "app", Name = i.Name, Cat = i.Cat, Exe = b.Exe, KeepCaption = true, Args = Browsers.Args(b, i.Id, i.Url) };
            try { Browsers.Prepare(b, i.Id); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { toast.Say("打不开：" + e.Message); return; }
            State.Released.Add(i); Remove(t); ((AppTile)AddItem(n)).StartOrFind();
        }
        public void AddHide(string host, string sel)
        {
            List<string> l; if (!State.Hides.TryGetValue(host, out l)) State.Hides[host] = l = new List<string>();
            if (l.Count > 200 || l.Contains(sel)) return; l.Add(sel); SaveSoon(); PushHides();
            toast.Say("已隐藏，同一网站的窗口都生效", "撤销", () => { l.Remove(sel); SaveSoon(); PushHides(); });
        }
        void PushHides() { foreach (var t in tiles.OfType<WebTile>()) t.RefreshHides(); }

        static bool Droppable(IDataObject d) { var x = Dropped(d); return x.Item1 != null || x.Item2 != null; }
        static Tuple<string, string> Dropped(IDataObject d)
        {
            if (d.GetDataPresent(DataFormats.FileDrop))
            {
                var f = d.GetData(DataFormats.FileDrop) as string[]; if (f == null || f.Length != 1) return Tuple.Create<string, string>(null, null);
                if (Directory.Exists(f[0])) return Tuple.Create<string, string>(null, f[0]);
                var ext = Path.GetExtension(f[0]).ToLowerInvariant();
                if (ext == ".exe" || ext == ".lnk") return Tuple.Create<string, string>(null, f[0]);
                if (ext == ".url") try { var line = File.ReadAllLines(f[0]).FirstOrDefault(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)); if (line != null) return Tuple.Create<string, string>(Store.CleanUrl(line.Substring(4)), null); } catch (IOException) { }
            }
            foreach (var k in new[] { "UniformResourceLocatorW", "UniformResourceLocator" })
                if (d.GetDataPresent(k)) { var s = d.GetData(k) as Stream; if (s != null) { var b = new byte[Math.Min(8000, s.Length)]; int n = s.Read(b, 0, b.Length); var u = Store.CleanUrl((k.EndsWith("W") ? System.Text.Encoding.Unicode : System.Text.Encoding.Default).GetString(b, 0, n)); if (u != null) return Tuple.Create<string, string>(u, null); } }
            return Tuple.Create<string, string>(d.GetDataPresent(DataFormats.UnicodeText) ? Store.CleanUrl(d.GetData(DataFormats.UnicodeText) as string) : null, null);
        }

        // ---------- canvas painting ----------
        Tile hoverTile; string hoverPart = "";
        Rectangle BtnMore(Tile t) => new Rectangle(t.Bounds.Right - S(30), t.Bounds.Y + S(2), S(26), S(24));
        Rectangle BtnBig(Tile t) => new Rectangle(t.Bounds.Right - S(56), t.Bounds.Y + S(2), S(26), S(24));
        Rectangle ActionBox(Tile t) { int w = S(110), h = S(32); return new Rectangle(t.Body.X + (t.Body.Width - w) / 2, t.Body.Y + t.Body.Height / 2 + S(10), w, h); }
        const TextFormatFlags Left = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        const TextFormatFlags Mid = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix;

        // 量文字时不能带省略号，否则 Windows 会按省略后的宽度算
        static int Wide(Graphics g, string s, Font f) => TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 2;

        void PaintCanvas(object s, PaintEventArgs e)
        {
            paints++; var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var t in tiles.Where(t => layout.Tiles.ContainsKey(t.Item.Id) && t.Bounds.IntersectsWith(e.ClipRectangle))) PaintTile(g, t);
            if (layout.Tiles.Count == 0)
            {
                var r = Canvas.ClientRectangle; int cy = r.Height / 2;
                var box = Rectangle.Inflate(new Rectangle(r.Width / 2, cy, 0, 0), S(210), S(90)); Theme.Stroke(g, box, S(14), Theme.Line, S(2));
                TextRenderer.DrawText(g, L.T("把 AI 拖进来"), new Font(fBold.FontFamily, 20 * Scale, FontStyle.Bold, GraphicsUnit.Pixel), new Rectangle(0, cy - S(48), r.Width, S(34)), Theme.Text, Mid);
                TextRenderer.DrawText(g, L.T("软件：拖它的标题栏　　网页：拖地址栏里的网址\n也可以点右上角的 ＋"), fText, new Rectangle(0, cy - S(6), r.Width, S(48)), Theme.Dim, TextFormatFlags.HorizontalCenter);
            }
            if (dropReady || urlOver)
            {
                Theme.Stroke(g, Rectangle.Inflate(Canvas.ClientRectangle, -S(3), -S(3)), S(12), Theme.Accent, S(3));
            }
            if (dragTile != null && dragOver != null) Theme.Stroke(g, dragOver.Bounds, S(9), Theme.Accent, S(3));
        }
        void PaintTile(Graphics g, Tile t)
        {
            var r = t.Bounds; var c = Theme.C(Cat(t.Item.Cat).Color); int h = S(28);
            Theme.Fill(g, r, S(9), Theme.Card); Theme.Stroke(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), S(9), Theme.Line, 1);
            int x = r.X + S(10); var ic = new Rectangle(x, r.Y + S(6), S(16), S(16));
            if (t.Icon != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(t.Icon, ic); } else using (var b = new SolidBrush(c)) g.FillEllipse(b, new Rectangle(x + S(4), r.Y + S(10), S(8), S(8)));
            x = ic.Right + S(7); int right = BtnBig(t).X - S(6);
            var u = t.Usage; int nameW = Wide(g, t.Item.Name, fBold); t.QuotaRect = Rectangle.Empty; List<List<Chip>> ways;
            Func<bool, string[], List<List<Chip>>> say = (accent, q) => q.Select(z => new List<Chip> { new Chip { Label = L.T(z), Accent = accent } }).ToList();
            if (t.Asked) ways = say(false, new[] { "正在读额度…" });
            else if (u != null && (u.Tightest != null || u.Extra != "" || u.Count != "")) ways = QuotaBar.Ways(u, DateTime.Now);
            else if (t.Provider == null) ways = new List<List<Chip>>();
            else if (!t.Readable) ways = t.Item.IsWeb ? say(false, new[] { "点这里设置额度", "设置额度" }) : say(false, new[] { "没有额度信息" });
            else if (t.NeedsSignIn || (u != null && u.Error == "login")) ways = say(true, new[] { "登录后显示额度", "登录看额度" });
            else ways = u == null ? say(false, new[] { "正在读额度…" }) : say(false, new[] { "额度读不到，点击重试", "额度读不到" });
            int room = right - x - Math.Min(nameW, S(64)) - S(12); var way = ways.FirstOrDefault(q => QuotaBar.Width(g, q, fSmall, fBold, Scale) <= room);
            if (way != null) { t.QuotaRect = QuotaBar.Paint(g, way, right, r.Y, h, fSmall, fBold, Scale, hoverTile == t && hoverPart == "quota"); right = t.QuotaRect.X - S(8); }
            TextRenderer.DrawText(g, t.Item.Name, fBold, new Rectangle(x, r.Y, Math.Max(0, Math.Min(nameW + S(4), right - x)), h), Theme.Text, Left);
            if (hoverTile == t && hoverPart == "more") Theme.Fill(g, BtnMore(t), S(6), Theme.Hover);
            using (var b = new SolidBrush(Theme.Dim)) for (int i = -1; i <= 1; i++) { var m = BtnMore(t); g.FillEllipse(b, m.X + m.Width / 2f + i * S(5) - S(1.5), m.Y + m.Height / 2f - S(1.5), S(3), S(3)); }
            {
                // 放大：两个角朝外；缩回：两个角朝里
                var m = BtnBig(t); bool hot = hoverTile == t && hoverPart == "big"; if (hot) Theme.Fill(g, m, S(6), Theme.Hover);
                float cx = m.X + m.Width / 2f, cy = m.Y + m.Height / 2f, a = S(5), n = S(1.5), l = S(4);
                using (var p = new Pen(hot ? Theme.Text : Theme.Dim, Math.Max(1.4f, 1.5f * Scale)))
                    if (big != t) { g.DrawLines(p, new[] { new PointF(cx + a - l, cy - a), new PointF(cx + a, cy - a), new PointF(cx + a, cy - a + l) }); g.DrawLine(p, cx + a, cy - a, cx + n, cy - n); g.DrawLines(p, new[] { new PointF(cx - a + l, cy + a), new PointF(cx - a, cy + a), new PointF(cx - a, cy + a - l) }); g.DrawLine(p, cx - a, cy + a, cx - n, cy + n); }
                    else { g.DrawLines(p, new[] { new PointF(cx + n, cy - n - l), new PointF(cx + n, cy - n), new PointF(cx + n + l, cy - n) }); g.DrawLine(p, cx + n, cy - n, cx + a, cy - a); g.DrawLines(p, new[] { new PointF(cx - n, cy + n + l), new PointF(cx - n, cy + n), new PointF(cx - n - l, cy + n) }); g.DrawLine(p, cx - n, cy + n, cx - a, cy + a); }
            }
            if (t.Status != "")
            {
                TextRenderer.DrawText(g, L.T(t.Status), fText, new Rectangle(t.Body.X + S(12), t.Body.Y, t.Body.Width - S(24), t.Body.Height / 2), Theme.Dim, TextFormatFlags.Bottom | TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                if (t.Action != "") { var a = ActionBox(t); Theme.Fill(g, a, S(8), hoverTile == t && hoverPart == "act" ? Theme.Line : Theme.Hover); TextRenderer.DrawText(g, L.T(t.Action), fText, a, Theme.Text, Mid); }
            }
        }

        // ---------- canvas mouse ----------
        Splitter split; double[] splitStart; Point down; Tile downTile, dragTile, dragOver;
        Tile TileAt(Point p) => tiles.FirstOrDefault(t => layout.Tiles.ContainsKey(t.Item.Id) && t.Bounds.Contains(p));
        Splitter SplitAt(Point p) => layout.Splitters.Where(x => Rectangle.Inflate(x.Hit, S(1), S(1)).Contains(p)).OrderByDescending(x => x.Hit.Width * x.Hit.Height).FirstOrDefault();
        string PartAt(Tile t, Point p) => t == null ? "" : BtnMore(t).Contains(p) ? "more" : BtnBig(t).Contains(p) ? "big" : t.Status != "" && t.Action != "" && ActionBox(t).Contains(p) ? "act" : t.QuotaRect.Contains(p) ? "quota" : p.Y < t.Bounds.Y + S(28) ? "head" : "";
        void Hover(Tile t, string part)
        {
            if (t != hoverTile || part != hoverPart) { var o = hoverTile; hoverTile = t; hoverPart = part; if (o != null) Canvas.Invalidate(o.Bounds); if (t != null) Canvas.Invalidate(t.Bounds); }
            var u = t?.Usage; var s = part == "quota" ? (u != null && (u.Windows.Count > 0 || u.Extra != "" || u.Count != "") ? u.Full + "\n" + L.T("点击更新") : !t.Readable ? (t.Item.IsWeb ? "带 AiDeck 走一遍：点这里，再打开网站里显示剩余额度的那一页，以后自动更新" : "先添加它的网页版，在网页版里设置一次额度页，这里就能用") : t.NeedsSignIn || (u != null && u.Error == "login") ? L.F("软件自己的额度读不到。点一下，在 {0} 官网登录同一个账号，以后自动显示", t.Provider.Key) : u == null ? "正在读取" : "没读到。可能没登录，或网站改版了。点击重试") : part == "head" && t != null ? t.Item.Name + "\n" + L.T("拖动换位置，拖到窗口外就移出，双击放大") : part == "more" ? "菜单" : part == "big" ? (big == t ? "缩回" : "放大") : "";
            s = L.T(s); if (s != tipText) { tipText = s; tip.SetToolTip(Canvas, s); }
        }
        void CanvasDown(object s, MouseEventArgs e)
        {
            var t = TileAt(e.Location); var part = PartAt(t, e.Location);
            if (e.Button == MouseButtons.Right) { if (t != null) TileMenu(t).Show(Canvas, e.Location); return; }
            if (e.Button != MouseButtons.Left) return;
            if (part == "more") { TileMenu(t).Show(Canvas, new Point(BtnMore(t).X, BtnMore(t).Bottom)); return; }
            if (part == "big") { pressBig = t; return; }
            if (part == "act") { t.DoAction(); return; }
            if (part == "quota") pressQuota = t;
            split = t == null ? SplitAt(e.Location) : null; down = e.Location;
            if (split != null) splitStart = split.Weights; else if (part == "head" || part == "quota") downTile = t;
        }
        void CanvasMove(object s, MouseEventArgs e)
        {
            if (split != null) { if (pace.ElapsedMilliseconds < 15) return; pace.Restart(); Interactive = true; State.Weights[split.Key] = Grids.Drag(splitStart, split, split.Vertical ? e.X - down.X : e.Y - down.Y, S(120)); Relayout(); return; }
            if (downTile != null && dragTile == null && Math.Abs(e.X - down.X) + Math.Abs(e.Y - down.Y) > S(8)) { dragTile = downTile; Canvas.Cursor = Cursors.SizeAll; }
            if (dragTile != null)
            {
                bool outside = !RectangleToScreen(ClientRectangle).Contains(Cursor.Position);
                if (outside != dragOut) { dragOut = outside; if (outside) toast.Say(dragTile.Item.IsWeb ? "松开：移出 AiDeck，在浏览器里打开" : L.F("松开：把「{0}」放回桌面", dragTile.Item.Name), "", null, 60000); else toast.Hide(); }
                var o = TileAt(e.Location); if (o == dragTile) o = null; if (o != dragOver) { dragOver = o; Canvas.Invalidate(); }
                var h = HitBar(bar.PointToClient(Canvas.PointToScreen(e.Location))); if (h != barHover) { barHover = h; bar.Invalidate(); } return;
            }
            var t = TileAt(e.Location); var sp = t == null ? SplitAt(e.Location) : null;
            Canvas.Cursor = sp != null ? (sp.Vertical ? Cursors.SizeWE : Cursors.SizeNS) : Cursors.Default; Hover(t, PartAt(t, e.Location));
        }
        Tile pressQuota;
        void CanvasUp(object s, MouseEventArgs e)
        {
            if (pressQuota != null) { var q = pressQuota; pressQuota = null; if (dragTile == null && TileAt(e.Location) == q && PartAt(q, e.Location) == "quota") Later(() => { if (q.Readable) q.QuotaClick(); else (q as WebTile)?.Teach(); }); }
            // 等鼠标松开再放大：按住时切换焦点会让鼠标状态丢失，窗口就像卡住了
            if (pressBig != null) { var b = pressBig; pressBig = null; downTile = null; var at = PartAt(TileAt(e.Location), e.Location); if (TileAt(e.Location) == b && (at == "big" || at == "head")) Later(() => ToggleBig(b)); return; }
            if (split != null) { State.Weights[split.Key] = Grids.Drag(splitStart, split, split.Vertical ? e.X - down.X : e.Y - down.Y, S(120)); split = null; Interactive = false; SaveSoon(); Relayout(); }
            if (dragTile != null && dragOut)
            {
                var t = dragTile; dragTile = dragOver = downTile = null; dragOut = false; toast.Hide(); Canvas.Cursor = Cursors.Default; Release(t, true, Cursor.Position); return;
            }
            if (dragTile != null)
            {
                var pt = bar.PointToClient(Canvas.PointToScreen(e.Location)); var h = HitBar(pt);
                if (h != null && h.StartsWith("cat:") && h != "cat:all") { dragTile.Item.Cat = h.Substring(4); }
                else if (dragOver != null) { int a = tiles.IndexOf(dragTile), b = tiles.IndexOf(dragOver); tiles[a] = dragOver; tiles[b] = dragTile; var c = dragTile.Item.Cat; dragTile.Item.Cat = dragOver.Item.Cat; dragOver.Item.Cat = c; }
                SaveSoon(); dragTile = dragOver = null; barHover = null; Canvas.Cursor = Cursors.Default; Relayout();
            }
            downTile = null;
        }
        void CanvasDouble(object s, MouseEventArgs e) { var t = TileAt(e.Location); if (PartAt(t, e.Location) == "head") pressBig = t; }
        public void ToggleBig(Tile t) { if (!tiles.Contains(t)) return; SetBig(big == t ? null : t); Relayout(); Later(t.Focus); }
        /// <summary>Lets one tile fill this window (or puts everything back). The size of the window itself never changes.</summary>
        void SetBig(Tile t) { if (big == t) return; downTile = dragTile = dragOver = null; hoverTile = null; big = t; if (t == null) Relayout(); }
        void MouseLost() { if (split != null) { split = null; Interactive = false; Relayout(); } pressBig = downTile = null; if (dragTile != null) { dragTile = dragOver = null; if (dragOut) { dragOut = false; toast.Hide(); } Canvas.Cursor = Cursors.Default; Canvas.Invalidate(); } }

        // ---------- menus ----------
        ContextMenuStrip NewMenu() { var m = new ContextMenuStrip { Renderer = Theme.Menu, ShowImageMargin = false, Font = new Font(Theme.FontName, 9.5f), BackColor = Theme.Card, ForeColor = Theme.Text }; m.Closed += (s, e) => Later(m.Dispose); return m; }
        static ToolStripMenuItem Add(ToolStripItemCollection c, string text, Action a, bool? check = null)
        { var i = new ToolStripMenuItem((check == true ? "✓ " : "") + L.T(text).Replace("&", "&&")) { ForeColor = Theme.Text, Padding = new Padding(2, 4, 2, 4) }; if (a != null) i.Click += (s, e) => a(); c.Add(i); if (i.DropDown is ToolStripDropDownMenu) { ((ToolStripDropDownMenu)i.DropDown).ShowImageMargin = false; i.DropDown.BackColor = Theme.Card; i.DropDown.Renderer = Theme.Menu; } return i; }

        ContextMenuStrip TileMenu(Tile t)
        {
            var m = NewMenu(); var w = t as WebTile; var a = t as AppTile;
            Add(m.Items, "释放（以后不再自动打开）", () => Release(t, true)); m.Items.Add(new ToolStripSeparator());
            Add(m.Items, big == t ? "缩回" : "放大", () => ToggleBig(t)); Add(m.Items, "改名…", () => Rename(t));
            var cat = Add(m.Items, "移到分类", null); foreach (var c in State.Cats) { var x = c; Add(cat.DropDownItems, c.Name, () => { t.Item.Cat = x.Id; SaveSoon(); Relayout(); }, t.Item.Cat == c.Id); }
            if (t.Readable) Add(m.Items, t.NeedsSignIn ? "登录后显示额度…" : "更新额度", t.QuotaClick);
            if (w != null && t.Provider != null && !t.Provider.Muse) { Add(m.Items, "设置额度页…", w.Teach); if (t.Route != null) Add(m.Items, "忘掉设置的额度页", () => { State.Routes.Remove(t.Provider.Key); t.Usage = null; SaveSoon(); Canvas.Invalidate(); }); }
            if (a != null && t.Readable && !t.NeedsSignIn) Add(m.Items, "换额度账号…", () => { a.Item.QuotaSignedIn = false; a.Usage = null; a.QuotaClick(); });
            m.Items.Add(new ToolStripSeparator());
            if (w != null)
            {
                Add(m.Items, "刷新", w.Reload); Add(m.Items, "回到首页", w.Home);
                                Add(m.Items, "隐藏多余部分…", w.Pick);
                List<string> l; var host = Store.Host(t.Item.Url); if (State.Hides.TryGetValue(host, out l) && l.Count > 0) Add(m.Items, L.F("恢复隐藏的 {0} 处", l.Count), () => { State.Hides.Remove(host); SaveSoon(); PushHides(); });
                var z = Add(m.Items, "文字大小", null); foreach (var v in new[] { 0, 67, 75, 80, 90, 100, 110 }) { int q = v; Add(z.DropDownItems, v == 0 ? "自动" : v + "%", () => { t.Item.Zoom = q; w.ApplyZoom(); SaveSoon(); }, t.Item.Zoom == v); }
                m.Items.Add(new ToolStripSeparator()); var br = Browsers.Installed(); if (br.Count > 0) { var bm = Add(m.Items, "登录不了？改用浏览器窗口", null); foreach (var b in br) { var x = b; Add(bm.DropDownItems, x.Name, () => UseBrowser(w, x)); } } Add(m.Items, "删除账号窗口和登录…", () => DeleteForever(w));
            }
            else
            {
                Add(m.Items, "启动命令…", () => EditCommand(a));
                Add(m.Items, "画面不对？重新显示", a.Repaint);
                Add(m.Items, "保留它的标题栏", () => { a.Item.KeepCaption = !a.Item.KeepCaption; var h = a.Hwnd; a.Detach(); if (h != IntPtr.Zero) a.Attach(h); SaveSoon(); }, a.Item.KeepCaption);
                if (Browsers.Folder(a.Item.Args) != "") Add(m.Items, "删除账号窗口和登录…", () => DeleteBrowser(a));
            }
            return m;
        }
        void Rename(Tile t) { using (var d = new Dialog("改名", Icon)) { var n = d.Field("名称", t.Item.Name, 240); d.Check = () => n.Text.Trim() == "" ? "名称不能空" : null; if (d.Ask(this, "保存")) { t.Item.Name = n.Text.Trim(); SaveSoon(); Canvas.Invalidate(); } } }
        void EditCommand(AppTile t)
        {
            using (var d = new Dialog("启动命令", Icon))
            {
                var x = d.Field("程序", t.Item.AppId != "" ? L.T("（商店应用，自动识别）") : t.Item.Exe); x.ReadOnly = t.Item.AppId != ""; var g = d.Field("参数", t.Item.Args); var f = d.Field("文件夹", t.Item.Dir);
                d.Note("下次打开时按这里启动。"); d.Check = () => x.Text.Trim() == "" ? "程序不能空" : null;
                if (d.Ask(this, "保存")) { if (t.Item.AppId == "") t.Item.Exe = x.Text.Trim(); t.Item.Args = g.Text.Trim(); t.Item.Dir = f.Text.Trim(); SaveSoon(); }
            }
        }
        ContextMenuStrip AddMenu()
        {
            var m = NewMenu(); Add(m.Items, "网址…", () => AskUrl("", ""));
            var web = Add(m.Items, "网页 AI", null);
            foreach (var p in Catalog.Web) { if (p == null) { web.DropDownItems.Add(new ToolStripSeparator()); continue; } var x = p; Add(web.DropDownItems, x[0], () => AskUrl(x[0], x[1])); }
            m.Items.Add(new ToolStripSeparator());
            var apps = Catalog.Apps; var mine = Add(m.Items, apps == null ? "电脑上的 AI 软件（正在查找…）" : "电脑上的 AI 软件", null);
            if (apps != null) foreach (var a in apps.Where(a => !tiles.Any(t => !t.Item.IsWeb && (t.Item.Name == a.Name || (a.AppId != "" && t.Item.AppId == a.AppId) || (a.Exe != "" && string.Equals(Path.GetFileName(t.Item.Exe), Path.GetFileName(a.Exe), StringComparison.OrdinalIgnoreCase)))))) { var x = a; Add(mine.DropDownItems, x.Name, () => AddFound(x)); }
            mine.Enabled = mine.DropDownItems.Count > 0;
            Add(m.Items, "文件夹…", AskFolder);
            var run = Add(m.Items, "正在运行的软件", null);
            foreach (var h in FreeWindows().Where(h => !Browsers.Is(Path.GetFileName(Native.ExePath(Native.Pid(h))))).Take(25)) { var x = h; var n = Native.Title(h); Add(run.DropDownItems, n.Length > 42 ? n.Substring(0, 42) + "…" : n, () => { if (Native.IsWindow(x)) Adopt(x); }); }
            run.Enabled = run.DropDownItems.Count > 0;
            if (State.Released.Count > 0) { m.Items.Add(new ToolStripSeparator()); var r = Add(m.Items, "放回释放过的账号", null); foreach (var i in State.Released.ToList()) { var x = i; Add(r.DropDownItems, x.Name, () => BringBack(x)); } }
            return m;
        }
        void SetLang(string code) { State.Lang = code; L.Use(code); tipText = "?"; SaveSoon(); Canvas.Invalidate(); bar.Invalidate(); }
        void ApplyTheme()
        {
            Theme.Load(State.Theme); BackColor = Theme.Back; Native.ThemeTitleBar(Handle, Theme.Dark, Theme.Back);
            foreach (var t in tiles.OfType<WebTile>()) t.ApplyTheme(); Invalidate(true);
        }
        void SystemThemeChanged(object s, UserPreferenceChangedEventArgs e) { if (e.Category == UserPreferenceCategory.General && string.IsNullOrEmpty(State.Theme)) Later(() => { bool was = Theme.Dark; Theme.Load(""); if (was != Theme.Dark) ApplyTheme(); }); }
        /// <summary>Tries the possible arrangements of what is open now and keeps the one that suits the windows best.</summary>
        void Optimize()
        {
            SetBig(null); int gap = S(6); var area = Rectangle.Inflate(Canvas.ClientRectangle, -gap, -gap);
            var g = GroupsNow(); int n = g.Sum(x => x.Ids.Count); if (n == 0) return;
            Grids.Optimize(area, State.View, g, State.Weights, gap, Scale); SaveSoon(); Relayout(); toast.Say(L.F("已按 {0} 个窗口重新排好", n), "", null, 2500);
        }
        List<Group> GroupsNow() => State.Cats.Where(c => State.View == "all" || c.Id == State.View).Select(c => new Group { Cat = c.Id, Narrow = tiles.Any(t => t.Item.Cat == c.Id) && tiles.Where(t => t.Item.Cat == c.Id).All(t => t.Item.IsWeb), Ids = tiles.Where(t => t.Item.Cat == c.Id).Select(t => t.Item.Id).ToList() }).ToList();
        public void Center(Form f) { var a = Screen.FromControl(this).WorkingArea; f.Location = new Point(Math.Max(a.Left, Math.Min(a.Right - f.Width, Location.X + (Width - f.Width) / 2)), Math.Max(a.Top, Math.Min(a.Bottom - f.Height, Location.Y + (Height - f.Height) / 2))); }
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        // ---------- updates ----------
        DateTime nextLook = DateTime.MaxValue; string newVersion = ""; bool updating;
        /// <summary>Once after the start and then once a day, unless turned off in the menu; also when the person asks.</summary>
        async void LookForUpdate(bool asked)
        {
            nextLook = DateTime.Now.AddHours(24); if (!asked && State.NoUpdateCheck || updating) return; string v, bad = "";
            try { v = await Updater.Latest(); } catch (Exception e) when (e is System.Net.WebException || e is IOException) { v = ""; bad = e.Message; }
            if (closing || IsDisposed) return;
            if (Updater.Newer(v, Program.Version)) { bool told = newVersion == v; newVersion = v; bar.Invalidate(); if (asked || !told) toast.Say(L.F(Updater.Installed ? "有新版本 {0}，更新时会自动重开" : "有新版本 {0}", v), Updater.Installed ? "现在更新" : "打开下载页", UpdateNow, 15000); }
            else if (asked) toast.Say(v == "" ? "检查更新失败：" + bad : L.F("已经是最新版本 {0}", Program.Version));
        }
        async void UpdateNow()
        {
            if (updating || newVersion == "") return; if (!Updater.Installed) { Open(Updater.Page); return; }
            updating = true; try
            {
                toast.Say(L.F("正在下载 {0}%", 0), "", null, 120000); var file = await Updater.Download(newVersion, p => Later(() => { if (updating) toast.Say(L.F("正在下载 {0}%", p), "", null, 120000); }));
                if (closing || IsDisposed) return; SaveNow(); toast.Say("正在更新，马上重新打开", "", null, 60000);
                using (Process.Start(new ProcessStartInfo(file, "/S /RESTART") { UseShellExecute = false })) { }      // 安装程序会请 AiDeck 自己关闭，装好再打开
            }
            catch (Exception e) when (e is System.Net.WebException || e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception) { if (!closing && !IsDisposed) toast.Say("更新失败：" + e.Message, "打开下载页", () => Open(Updater.Page), 15000); }
            finally { updating = false; }
        }
        ContextMenuStrip MainMenu()
        {
            var m = NewMenu(); Add(m.Items, "全屏　F11", ToggleFull, full);
            bool auto; using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto = k?.GetValue("AiDeck") != null;
            Add(m.Items, "开机自动打开", () => { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (auto) k.DeleteValue("AiDeck", false); else k.SetValue("AiDeck", "\"" + Application.ExecutablePath + "\""); }, auto);
            var look = Add(m.Items, "外观", null); foreach (var v in new[] { new[] { "", "跟随系统" }, new[] { "light", "白天" }, new[] { "dark", "黑夜" } }) { var x = v[0]; Add(look.DropDownItems, v[1], () => { State.Theme = x; SaveSoon(); ApplyTheme(); }, (State.Theme ?? "") == x); }
            var lang = Add(m.Items, L.T("语言") == "Language" ? "语言" : L.T("语言") + " / Language", null); Add(lang.DropDownItems, "跟随系统", () => SetLang(""), string.IsNullOrEmpty(State.Lang)); foreach (var v in L.Names) { var x = v[0]; Add(lang.DropDownItems, v[1], () => SetLang(x), State.Lang == x); }
            var often = Add(m.Items, "额度更新间隔", null); foreach (var v in new[] { 5, 10, 15, 30, 60, 0 }) { int x = v; Add(often.DropDownItems, v == 0 ? "只在点击时更新" : L.F("每 {0} 分钟", v), () => { State.QuotaMinutes = x; foreach (var t in tiles) t.IntervalChanged(); SaveSoon(); }, State.QuotaMinutes == v); }
            Add(m.Items, "新建分类…", () => EditCat(null)); Add(m.Items, "恢复默认布局", () => { State.Weights.Clear(); SaveSoon(); Relayout(); });
            m.Items.Add(new ToolStripSeparator()); if (newVersion != "") Add(m.Items, L.F("更新到 {0}", newVersion), UpdateNow); else Add(m.Items, "检查更新", () => LookForUpdate(true)); Add(m.Items, "自动检查更新", () => { State.NoUpdateCheck = !State.NoUpdateCheck; SaveSoon(); }, !State.NoUpdateCheck);
            Add(m.Items, "打开数据文件夹（含登录，勿分享）", () => Open(Store.Dir)); Add(m.Items, "AiDeck " + Program.Version + ((ModifierKeys & Keys.Shift) == 0 ? "" : "　　层级 " + Native.Raised + "/" + orders + "　激活 " + focus + "　布局 " + layouts + "　重画 " + paints), null).Enabled = false; return m;
        }
        void EditCat(Category c)
        {
            using (var d = new Dialog(c == null ? "新建分类" : "分类改名", Icon))
            {
                var n = d.Field("名称", L.T(c?.Name ?? ""), 240); d.Check = () => n.Text.Trim() == "" ? "名称不能空" : null; if (!d.Ask(this, "保存")) return;
                if (c != null) c.Name = n.Text.Trim(); else { var cols = new[] { "#D66BA0", "#4FB3D9", "#B9A03E", "#9B7BE0", "#6FAF5A" }; State.Cats.Add(new Category { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Name = n.Text.Trim(), Color = cols[State.Cats.Count % cols.Length] }); }
                SaveSoon(); bar.Invalidate();
            }
        }

        // ---------- top bar ----------
        string barHover; readonly List<KeyValuePair<string, Rectangle>> barHits = new List<KeyValuePair<string, Rectangle>>();
        string HitBar(Point p) { foreach (var k in barHits) if (k.Value.Contains(p)) return k.Key; return null; }
        void PaintBar(object s, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; barHits.Clear(); int x = S(8), h = S(28), y = (bar.Height - h) / 2, limit = bar.Width - S(120);
            var pills = new List<Tuple<string, string, Color, int>> { Tuple.Create("all", L.T("全部"), Theme.Accent, tiles.Count) }; pills.AddRange(State.Cats.Select(c => Tuple.Create(c.Id, L.T(c.Name), Theme.C(c.Color), tiles.Count(t => t.Item.Cat == c.Id))));
            foreach (var p in pills)
            {
                var txt = p.Item4 > 0 ? p.Item2 + "  " + p.Item4 : p.Item2; int w = Wide(g, txt, fText) + S(34); if (x + w > limit) break;
                var r = new Rectangle(x, y, w, h); bool on = State.View == p.Item1; var key = "cat:" + p.Item1;
                if (on || barHover == key) Theme.Fill(g, r, h / 2, on ? Theme.Card : Theme.Hover); if (dragTile != null && barHover == key && p.Item1 != "all") Theme.Stroke(g, r, h / 2, Theme.Accent, S(2));
                using (var b = new SolidBrush(p.Item3)) g.FillEllipse(b, r.X + S(11), r.Y + (h - S(7)) / 2, S(7), S(7));
                TextRenderer.DrawText(g, txt, fText, new Rectangle(r.X + S(24), r.Y, w - S(26), h), on ? Theme.Text : Theme.Dim, Left); barHits.Add(new KeyValuePair<string, Rectangle>(key, r)); x += w + S(2);
            }
            var add = new Rectangle(bar.Width - S(76), y, S(32), h); var more = new Rectangle(bar.Width - S(40), y, S(32), h);
            var best = new Rectangle(bar.Width - S(112), y, S(32), h); if (barHover == "best") Theme.Fill(g, best, S(8), Theme.Hover); barHits.Add(new KeyValuePair<string, Rectangle>("best", best));
            { int k = S(16), bx = best.X + (best.Width - k) / 2, by = best.Y + (h - k) / 2, q = S(2), a = (int)(k * 0.42); var ink = barHover == "best" ? Theme.Text : Theme.Dim; Theme.Fill(g, new Rectangle(bx, by, a, k), S(2), ink); Theme.Fill(g, new Rectangle(bx + a + q, by, k - a - q, (k - q) / 2), S(2), ink); Theme.Fill(g, new Rectangle(bx + a + q, by + (k + q) / 2, k - a - q, k - (k + q) / 2), S(2), ink); }
            Theme.Fill(g, add, S(8), barHover == "add" || urlOver ? Theme.Accent : Theme.Card); if (barHover == "more") Theme.Fill(g, more, S(8), Theme.Hover);
            using (var p = new Pen(barHover == "add" || urlOver ? Theme.Back : Theme.Text, S(1.8))) { int cx = add.X + add.Width / 2, cy = add.Y + h / 2, k = S(6); g.DrawLine(p, cx - k, cy, cx + k, cy); g.DrawLine(p, cx, cy - k, cx, cy + k); }
            using (var p = new Pen(Theme.Dim, S(1.6))) for (int i = -1; i <= 1; i++) { int cy = more.Y + h / 2 + i * S(5); g.DrawLine(p, more.X + S(9), cy, more.Right - S(9), cy); }
            if (newVersion != "") using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, more.Right - S(10), more.Y + S(3), S(7), S(7));
            barHits.Add(new KeyValuePair<string, Rectangle>("add", add)); barHits.Add(new KeyValuePair<string, Rectangle>("more", more));
        }
        void BarDown(object s, MouseEventArgs e)
        {
            var h = HitBar(e.Location); if (h == null) return;
            if (h == "best") { Optimize(); return; }
            if (h == "add") { var m = AddMenu(); m.Show(bar, new Point(bar.Width - S(8), bar.Height), ToolStripDropDownDirection.BelowLeft); }
            else if (h == "more") { var m = MainMenu(); m.Show(bar, new Point(bar.Width - S(8), bar.Height), ToolStripDropDownDirection.BelowLeft); }
            else if (e.Button == MouseButtons.Right && h != "cat:all")
            {
                var c = Cat(h.Substring(4)); var m = NewMenu(); Add(m.Items, "改名…", () => EditCat(c));
                Add(m.Items, "删除分类", () => { if (State.Cats.Count < 2) return; State.Cats.Remove(c); foreach (var t in tiles) if (t.Item.Cat == c.Id) t.Item.Cat = State.Cats[0].Id; if (State.View == c.Id) State.View = "all"; SaveSoon(); Relayout(); }).Enabled = State.Cats.Count > 1; m.Show(bar, e.Location);
            }
            else { State.View = h.Substring(4); SetBig(null); SaveSoon(); Relayout(); }
        }

        // ---------- window ----------
        bool full; FormWindowState before;
        void ToggleFull()
        {
            full = !full;
            if (full) { before = WindowState; WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; }
            else { FormBorderStyle = FormBorderStyle.Sizable; WindowState = before; }
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.F11) { ToggleFull(); return true; } return base.ProcessCmdKey(ref m, k); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Program.ShowMessage && !closing) { if (Minimized) Native.ShowWindowAsync(Handle, 9); Activate(); }
            if (m.Msg == 0x46 && m.LParam != IntPtr.Zero && !ordering && !closing && State != null && IntPtr.Size == 8 && !Minimized) BeforeOrder(m.LParam);
            if (m.Msg == Program.QuitMessage && !closing) { Later(Close); return; }
            base.WndProc(ref m);
            if (m.Msg == 0x231) Interactive = true;
            else if (m.Msg == 0x232) { Interactive = false; if (!closing) Relayout(); }
            // 本窗口的层级变了：把收进来的软件重新放到它上面
            if (m.Msg == 0x47 && m.LParam != IntPtr.Zero && !closing && !ordering && State != null && IntPtr.Size == 8 && (System.Runtime.InteropServices.Marshal.ReadInt32(m.LParam, 32) & 4) == 0 && ActiveForm == this) RaiseSoon();
        }
        /// <summary>Gives every docked window back to the desktop.</summary>
        public void ReturnWindows() { closing = true; foreach (var t in tiles.OfType<AppTile>()) t.Detach(); }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e); if (e.Cancel || closing) return;
            SystemEvents.UserPreferenceChanged -= SystemThemeChanged; tick.Stop(); follow.Stop(); if (hook1 != IntPtr.Zero) Native.UnhookWinEvent(hook1); if (hook2 != IntPtr.Zero) Native.UnhookWinEvent(hook2);
            var b = full || WindowState != FormWindowState.Normal ? RestoreBounds : Bounds; State.X = b.X; State.Y = b.Y; State.W = b.Width; State.H = b.Height; State.Max = !full && WindowState == FormWindowState.Maximized;
            ReturnWindows(); SaveNow(); foreach (var t in tiles) t.Dispose();
        }
    }
}
