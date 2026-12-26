using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AiDeck
{
    /// <summary>The folder behind the shelf. Everything in it is a download or a copy, never somebody's original.</summary>
    static class ShelfFiles
    {
        public const string Name = "AiDeck 中转";
        static readonly string[] Partial = { ".crdownload", ".tmp", ".part" };

        /// <summary>"" = next to the user data on another drive, or else in Downloads.</summary>
        public static string Folder(string chosen, string dataDir)
        {
            var at = chosen ?? "";
            if (at == "")
            {
                var root = Path.GetPathRoot(dataDir ?? "") ?? "";
                at = root != "" && string.Equals(dataDir, Path.Combine(root, "AiDeck-UserData"), StringComparison.OrdinalIgnoreCase) ? root : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
            return Path.GetFileName(at.TrimEnd('\\', '/')) == Name ? at : Path.Combine(at, Name);
        }
        public static bool IsPartial(string path) => Partial.Contains(Path.GetExtension(path).ToLowerInvariant());
        public static List<FileInfo> List(string dir)
        {
            try { return new DirectoryInfo(dir).GetFiles().Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !IsPartial(f.Name)).OrderByDescending(f => f.CreationTimeUtc).ThenBy(f => f.Name).ToList(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { return new List<FileInfo>(); }
        }
        public static string Clean(string name)
        {
            var bad = "\\/:*?\"<>|"; var s = new string((name ?? "").Select(c => c < 32 || bad.IndexOf(c) >= 0 ? '_' : c).ToArray()).Trim().TrimEnd('.', ' ');
            if (s.Length > 120) { var x = Path.GetExtension(s); if (x.Length > 12) x = ""; s = s.Substring(0, 120 - x.Length) + x; }
            if (s == "" || System.Text.RegularExpressions.Regex.IsMatch(s, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) s = "_" + s; return s;
        }
        /// <summary>A path in dir that is not taken: "a.png", "a (2).png", …</summary>
        public static string Free(string dir, string name, Func<string, bool> taken = null)
        {
            name = Clean(name); var stem = Path.GetFileNameWithoutExtension(name); var ext = Path.GetExtension(name);
            for (int i = 1; ; i++) { var p = Path.Combine(dir, i == 1 ? name : stem + " (" + i + ")" + ext); if (!File.Exists(p) && !Directory.Exists(p) && (taken == null || !taken(p))) return p; }
        }
        /// <summary>A finished file: it is there, it has not grown since the last look, and nobody is writing to it any more.</summary>
        public static bool Settled(string path, ref long seen)
        {
            try { var n = new FileInfo(path).Length; bool same = n > 0 && n == seen; seen = n; if (!same) return false; using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }
        public static string Size(long n) => n < 1024 ? n + " B" : n < 1024 * 1024 ? (n / 1024.0).ToString("0") + " KB" : n < 1024L * 1024 * 1024 ? (n / 1048576.0).ToString("0.0") + " MB" : (n / 1073741824.0).ToString("0.00") + " GB";

        /// <summary>The kind of picture by its first bytes: extension and type, or null.</summary>
        public static string[] Picture(byte[] b)
        {
            if (b == null || b.Length < 12) return null;
            if (b[0] == 0x89 && b[1] == 'P') return new[] { ".png", "image/png" }; if (b[0] == 0xFF && b[1] == 0xD8) return new[] { ".jpg", "image/jpeg" }; if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return new[] { ".gif", "image/gif" };
            if (b[0] == 'R' && b[1] == 'I' && b[8] == 'W' && b[9] == 'E') return new[] { ".webp", "image/webp" }; if (b[4] == 'f' && b[5] == 't' && b[6] == 'y' && b[7] == 'p' && b[8] == 'a' && b[9] == 'v') return new[] { ".avif", "image/avif" };
            var head = System.Text.Encoding.UTF8.GetString(b, 0, Math.Min(300, b.Length)); return head.Contains("<svg") ? new[] { ".svg", "image/svg+xml" } : null;
        }
        public static string PictureName(string url, string ext, string fallback)
        {
            Uri u; var n = ""; if (Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme.StartsWith("http")) n = Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(u.AbsolutePath.Substring(u.AbsolutePath.LastIndexOf('/') + 1)));
            return Clean((n.Length >= 3 && n.Length <= 60 ? n : fallback) + ext);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileOp { public IntPtr Hwnd; public uint Func; public string From, To; public ushort Flags; public bool Aborted; public IntPtr Names; public string Title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref FileOp op);
        /// <summary>Into the recycle bin; Windows asks first where a drive has none.</summary>
        public static bool Recycle(IntPtr owner, IEnumerable<string> paths)
        {
            var l = paths.Where(File.Exists).ToList(); if (l.Count == 0) return true;
            var op = new FileOp { Hwnd = owner, Func = 3, From = string.Join("\0", l) + "\0\0", Flags = 0x40 | 0x10 | 0x4 | 0x400 | 0x4000 }; return SHFileOperation(ref op) == 0 && !op.Aborted;
        }
    }

    /// <summary>A file on its way to the shelf.</summary>
    class Coming { public string Path = "", Name = ""; public double Part = -1; public object Keep; public Action Cancel; public long Seen = -1;
        /// <summary>Asks a download how it is: null = still coming, "" = finished, or what went wrong.</summary>
        public Func<string> Look; }

    /// <summary>The strip at the bottom: files wait here until they are dragged into a chat.</summary>
    class ShelfBar : Surface
    {
        readonly MainForm main; List<FileInfo> files = new List<FileInfo>(); string sign = ""; public readonly List<Coming> Coming = new List<Coming>();
        readonly HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, Image> icons = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        readonly List<KeyValuePair<string, Rectangle>> hits = new List<KeyValuePair<string, Rectangle>>(); readonly ToolTip tip = new ToolTip { InitialDelay = 500 };
        string hover = "", tipFor = ""; Point down; string pressed; int scroll, span; bool all; Font text, small, bold; float fontsFor;
        public ShelfBar(MainForm m) { main = m; }
        public string Dir => ShelfFiles.Folder(main.State.ShelfDir, Store.Dir);
        public bool Wanted => !main.State.ShelfClosed;   // open until the person closes it, whatever else is on the screen
        public bool On;
        public bool Empty => files.Count == 0;
        int S(double v) => (int)Math.Round(v * main.Scale);

        /// <summary>Looks what is in the folder now.</summary>
        public void Reload()
        {
            // 有的网页开个小窗口来下载，窗口一关就没有“下载完成”的通知了：自己去看
            foreach (var c in Coming.Where(c => c.Look != null).ToList())
            {
                var how = c.Look(); if (how == null && !ShelfFiles.Settled(c.Path, ref c.Seen)) continue;
                Coming.Remove(c); sign = "?"; Told(c, how);
            }
            var l = ShelfFiles.List(Dir).Where(f => Coming.All(c => !Same(c.Path, f.FullName))).ToList(); var s = string.Join("|", l.Select(f => f.FullName + f.Length)); bool was = On;
            if (s != sign) { sign = s; files = l; chosen.IntersectWith(l.Select(f => f.FullName)); foreach (var k in icons.Keys.Where(k => l.All(f => !Same(f.FullName, k))).ToList()) { icons[k]?.Dispose(); icons.Remove(k); } Invalidate(); }
            else if (Coming.Count > 0) Invalidate();
            if (Wanted != was) main.PerformLayout();
        }
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        bool Ready() { try { Directory.CreateDirectory(Dir); return true; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { main.Toast("中转文件夹用不了：{0}", e.Message, "", null); return false; } }
        string Free(string name) => ShelfFiles.Free(Dir, name, p => Coming.Any(c => Same(c.Path, p)));

        /// <summary>A place for a download, or null when the folder can't be used.</summary>
        public Coming Expect(string name) { if (!Ready()) return null; var p = Free(name); var c = new Coming { Path = p, Name = Path.GetFileName(p) }; Coming.Add(c); Reload(); return c; }
        public void Done(Coming c)
        {
            if (Coming.Remove(c)) { sign = "?"; Reload(); Told(c, null); }
        }
        void Told(Coming c, string wrong)
        {
            if (!string.IsNullOrEmpty(wrong)) main.Toast("「{0}」没下载成功", c.Name, "", null); else if (!Wanted && File.Exists(c.Path)) main.Toast("「{0}」在中转条里", c.Name, "打开中转条", () => main.ShowShelf(true));
        }

        /// <summary>Copies files here; the originals stay where they are.</summary>
        public async void Take(string[] paths)
        {
            foreach (var p in paths.Where(p => File.Exists(p) && !Same(Path.GetDirectoryName(p), Dir)))
            {
                var c = Expect(Path.GetFileName(p)); if (c == null) return;
                try { await Task.Run(() => { File.Copy(p, c.Path, false); File.SetCreationTimeUtc(c.Path, DateTime.UtcNow); var a = File.GetAttributes(c.Path); if ((a & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly)) != 0) File.SetAttributes(c.Path, FileAttributes.Normal); }); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { main.Toast("没放进来：{0}", e.Message, "", null); }
                if (IsDisposed) return; Done(c);
            }
        }
        /// <summary>Moves a file here that a docked program has just downloaded. Returns where it is now, or null.</summary>
        public async void Fetch(string from, Action<string> moved)
        {
            var c = Expect(Path.GetFileName(from)); if (c == null) return; string to = null;
            try { await Task.Run(() => { File.Move(from, c.Path); File.SetCreationTimeUtc(c.Path, DateTime.UtcNow); }); to = c.Path; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { if (File.Exists(c.Path) && !File.Exists(from)) to = c.Path; else Program.Note("中转: " + e.Message); }
            if (IsDisposed) return; if (Coming.Remove(c)) { sign = "?"; Reload(); } if (to != null) moved(to);
        }
        public string Put(string name, byte[] data)
        {
            var c = Expect(name); if (c == null) return null;
            try { File.WriteAllBytes(c.Path, data); return c.Path; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { main.Toast("没放进来：{0}", e.Message, "", null); return null; } finally { Done(c); }
        }
        void Delete(List<string> paths)
        {
            bool ok = ShelfFiles.Recycle(FindForm().Handle, paths); sign = "?"; Reload(); if (!ok) main.Toast("有文件正在使用，没删掉", "", "", null);
        }
        public void Clear()
        {
            var all = files.Select(f => f.FullName).ToList(); int n = all.Count; if (n == 0) return;
            try { all.AddRange(Directory.GetFiles(Dir).Where(p => ShelfFiles.IsPartial(p) && Coming.Count == 0)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            Delete(all); if (files.Count == 0) main.Toast("已清空 {0} 个文件，在回收站里还能找回", n.ToString(), "", null);
        }
        /// <summary>Uses another drive or folder from now on and takes the files along.</summary>
        public async void Move(string place)
        {
            if (Coming.Count > 0) { main.Toast("还有文件没下载完，等一下再换", "", "", null); return; }
            var old = Dir; var was = main.State.ShelfDir; var l = files.Select(f => f.FullName).ToList(); main.State.ShelfDir = place; if (Same(old, Dir)) return;
            if (!Ready()) { main.State.ShelfDir = was; return; } main.SaveSoon(); var now = Dir; int left = 0;
            await Task.Run(() => { foreach (var p in l) try { File.Move(p, ShelfFiles.Free(now, Path.GetFileName(p))); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { left++; } try { if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } });
            if (IsDisposed) return; sign = "?"; Reload(); main.Toast(left == 0 ? "以后放在 {0}" : "以后放在 {0}。有文件没搬过来，还在原来的文件夹", now, "", null);
        }
        public void OpenFolder(string file = null) { if (!Ready()) return; try { using (System.Diagnostics.Process.Start("explorer.exe", file == null ? "\"" + Dir + "\"" : "/select,\"" + file + "\"")) { } } catch (System.ComponentModel.Win32Exception) { } }

        // ---------- mouse ----------
        string Hit(Point p) { foreach (var h in hits) if (h.Value.Contains(p)) return h.Key; return ""; }
        List<string> Drag(string path) => chosen.Contains(path) ? files.Select(f => f.FullName).Where(chosen.Contains).ToList() : new List<string> { path };
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); var h = Hit(e.Location); pressed = null;
            if (h == "clear" && e.Button == MouseButtons.Left) { Clear(); return; }
            if (h == "close") { main.ShowShelf(false); return; }
            if (h == "folder") { OpenFolder(); return; }
            if (h == "older") { all = !all; scroll = 0; Invalidate(); return; }
            if (h == "more") { main.ShelfMenu(null).Show(this, new Point(Width - S(42), 0), ToolStripDropDownDirection.AboveLeft); return; }
            if (h.StartsWith("x:")) { if (e.Button == MouseButtons.Left) { var c = Coming.FirstOrDefault(k => k.Path == h.Substring(2)); if (c != null) c.Cancel?.Invoke(); else Delete(new List<string> { h.Substring(2) }); } return; }
            if (!h.StartsWith("f:")) { if (chosen.Count > 0) { chosen.Clear(); Invalidate(); } return; }
            var p = h.Substring(2);
            if (e.Button == MouseButtons.Right) { main.ShelfMenu(p).Show(this, e.Location, ToolStripDropDownDirection.AboveRight); return; }
            if ((ModifierKeys & Keys.Control) != 0) { if (!chosen.Remove(p)) chosen.Add(p); Invalidate(); return; }
            down = e.Location; pressed = p;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); var h = Hit(e.Location); if (h != hover) { hover = h; Invalidate(); Cursor = h == "" ? Cursors.Default : Cursors.Hand; }
            var t = h.StartsWith("f:") ? Path.GetFileName(h.Substring(2)) + "\n" + L.T("按住拖进聊天框；按 Ctrl 点可以多选；双击打开所在文件夹") : h.StartsWith("x:") ? L.T("删除（放进回收站）") : h == "folder" ? Dir : h == "close" ? L.T("关闭中转条") : h == "clear" ? L.T("清空全部（放进回收站）") : ""; if (t != tipFor) { tipFor = t; tip.SetToolTip(this, t); }
            if (pressed == null || e.Button != MouseButtons.Left || Math.Abs(e.X - down.X) + Math.Abs(e.Y - down.Y) < S(6)) return;
            var l = Drag(pressed).Where(File.Exists).ToArray(); pressed = null; if (l.Length > 0) DoDragDrop(new DataObject(DataFormats.FileDrop, l), DragDropEffects.Copy);
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (pressed != null && chosen.Count > 0) { chosen.Clear(); Invalidate(); } pressed = null; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = ""; Invalidate(); }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); var h = Hit(e.Location); if (h.StartsWith("f:")) OpenFolder(h.Substring(2)); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); scroll = Math.Max(0, Math.Min(span, scroll - e.Delta)); Invalidate(); }
        public void SaveAs(string path)
        {
            using (var d = new SaveFileDialog { FileName = Path.GetFileName(path), Filter = "*" + Path.GetExtension(path) + "|*" + Path.GetExtension(path) + "|*.*|*.*" })
                if (d.ShowDialog(FindForm()) == DialogResult.OK) try { File.Copy(path, d.FileName, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { main.Toast("保存失败：{0}", e.Message, "", null); }
        }
        public void Drop(string path) => Delete(new List<string> { path });

        // ---------- painting ----------
        Image IconOf(FileInfo f)
        {
            Image i; if (icons.TryGetValue(f.FullName, out i)) return i;
            try { using (var a = Icon.ExtractAssociatedIcon(f.FullName)) i = a?.ToBitmap(); } catch (Exception e) when (e is ArgumentException || e is IOException || e is System.ComponentModel.Win32Exception || e is UnauthorizedAccessException) { }
            icons[f.FullName] = i; if (new[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp" }.Contains(f.Extension.ToLowerInvariant()) && f.Length < 30000000) Thumb(f.FullName, S(24)); return i;
        }
        async void Thumb(string path, int size)
        {
            Image t = null;
            try { t = await Task.Run(() => { using (var m = new MemoryStream(File.ReadAllBytes(path))) using (var i = Image.FromStream(m)) { int side = Math.Min(i.Width, i.Height); var b = new Bitmap(size, size); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, new Rectangle(0, 0, size, size), new Rectangle((i.Width - side) / 2, (i.Height - side) / 2, side, side), GraphicsUnit.Pixel); } return (Image)b; } }); }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is OutOfMemoryException || e is ExternalException) { return; }
            main.Later(() => { if (IsDisposed || !icons.ContainsKey(path)) { t.Dispose(); return; } icons[path]?.Dispose(); icons[path] = t; Invalidate(); });
        }
        const TextFormatFlags Fmt = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        static int Wide(Graphics g, string s, Font f) => TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(Theme.Shelf); hits.Clear(); using (var edge = new Pen(Theme.ShelfLine, S(1))) g.DrawLine(edge, 0, 0, Width, 0);
            if (fontsFor != main.Scale) { fontsFor = main.Scale; text?.Dispose(); small?.Dispose(); bold?.Dispose(); text = new Font(Theme.FontName, 12f * main.Scale, GraphicsUnit.Pixel); small = new Font(Theme.FontName, 10.5f * main.Scale, GraphicsUnit.Pixel); bold = new Font(Theme.FontName, 12.5f * main.Scale, FontStyle.Bold, GraphicsUnit.Pixel); }
            int h = S(38), y = (Height - h) / 2 + S(1), x = S(12);
            // 左边：图标、名字和一行小字说明
            var box = new Rectangle(x, y + S(3), S(32), S(32)); Theme.Fill(g, box, S(9), Theme.Ink); using (var p = new Pen(Theme.Shelf, S(1.8)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
            { int cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2; g.DrawLine(p, cx, cy - S(8), cx, cy + S(1)); g.DrawLines(p, new[] { new Point(cx - S(4), cy - S(3)), new Point(cx, cy + S(1)), new Point(cx + S(4), cy - S(3)) }); g.DrawLines(p, new[] { new Point(cx - S(8), cy + S(3)), new Point(cx - S(8), cy + S(7)), new Point(cx + S(8), cy + S(7)), new Point(cx + S(8), cy + S(3)) }); }
            x = box.Right + S(9); var title = L.T("文件中转条"); var use = L.T("下载的文件放在这里，按住拖进聊天框就能发"); bool roomy = Width > S(900); int tw = Math.Max(Wide(g, title, bold), roomy ? Wide(g, use, small) : 0);
            if (Width > S(560)) { TextRenderer.DrawText(g, title, bold, new Rectangle(x, y + (roomy ? S(2) : 0), tw + 2, roomy ? S(18) : h), Theme.Ink, Fmt); if (roomy) TextRenderer.DrawText(g, use, small, new Rectangle(x, y + S(20), tw + 2, S(16)), Theme.Dim, Fmt); x += tw + S(14); }
            var shut = new Rectangle(Width - S(40), y + S(3), S(30), h - S(6)); if (hover == "close") Theme.Fill(g, shut, S(8), Theme.ShelfHover); hits.Add(new KeyValuePair<string, Rectangle>("close", shut));
            using (var p = new Pen(hover == "close" ? Theme.Text : Theme.Dim, S(1.6))) { int cx = shut.X + shut.Width / 2, cy = shut.Y + shut.Height / 2 - S(2), a = S(5); g.DrawLines(p, new[] { new Point(cx - a, cy), new Point(cx, cy + a), new Point(cx + a, cy) }); }
            var more = new Rectangle(shut.X - S(30), shut.Y, S(30), shut.Height); if (hover == "more") Theme.Fill(g, more, S(8), Theme.ShelfHover); using (var b = new SolidBrush(Theme.Dim)) for (int i = -1; i <= 1; i++) g.FillEllipse(b, more.X + more.Width / 2f + i * S(5) - S(1.5), more.Y + more.Height / 2f - S(1.5), S(3), S(3)); hits.Add(new KeyValuePair<string, Rectangle>("more", more));
            int right = more.X - S(6);
            if (files.Count > 0) right = Button(g, "clear", L.T("清空"), right, y, h) - S(6);
            right = Button(g, "folder", L.T("打开目录"), right, y, h) - S(6);
            if (files.Count == 0 && Coming.Count == 0)
            {
                var hole = new Rectangle(x, y + S(2), right - x - S(4), h - S(4)); if (hole.Width < S(60)) return; using (var p = new Pen(Theme.ShelfLine, S(1.4)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) using (var r = Theme.Round(hole, S(9))) g.DrawPath(p, r);
                TextRenderer.DrawText(g, L.T("还没有文件。在网页里点下载，或把文件拖到这里"), text, Rectangle.Inflate(hole, -S(8), 0), Theme.Dim, Fmt | TextFormatFlags.HorizontalCenter); return;
            }
            // 平时只看最新的两个；更早的点一下再展开
            if (files.Count > 2) right = Button(g, "older", all ? L.T("收起") : L.F("更早 {0} 个", files.Count - 2), right, y, h) - S(6); else all = false;
            var shown = all ? files : files.Take(2).ToList();
            var area = new Rectangle(x, 0, Math.Max(0, right - x), Height); g.SetClip(area); int gap = S(6), count = shown.Count + Coming.Count, cw = Math.Max(S(150), Math.Min(S(all ? 196 : 300), (area.Width - gap * (count - 1)) / Math.Max(1, count))), total = count * (cw + gap) - gap; span = Math.Max(0, total - area.Width); scroll = Math.Min(scroll, span); x -= scroll;
            foreach (var c in Coming.ToList()) { var r = new Rectangle(x, y, cw, h); Theme.Fill(g, r, S(9), Theme.ShelfCard); if (c.Part > 0) Theme.Fill(g, new Rectangle(r.X, r.Bottom - S(3), (int)(r.Width * Math.Min(1, c.Part)), S(3)), S(1.5), Theme.Ink); Chip(g, r, null, c.Name, c.Part < 0 ? L.T("正在放进来…") : (int)(c.Part * 100) + "%", c.Path, area, c.Cancel != null, false); x += cw + gap; }
            int at = 0; foreach (var f in shown) { at++; var tag = at == 1 ? L.T("当前") + " · " : at == 2 ? L.T("上一个") + " · " : ""; var r = new Rectangle(x, y, cw, h); if (r.Right > area.X && r.X < area.Right) { bool on = chosen.Contains(f.FullName); Theme.Fill(g, r, S(9), hover == "f:" + f.FullName ? Theme.ShelfHover : Theme.ShelfCard); if (on || at == 1) Theme.Stroke(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), S(9), on ? Theme.Ink : Theme.ShelfLine, S(on ? 1.8 : 1.2)); Chip(g, r, IconOf(f), f.Name, tag + ShelfFiles.Size(f.Length), f.FullName, area, true, true); } x += cw + gap; }
            g.ResetClip();
        }
        int Button(Graphics g, string key, string s, int right, int y, int h)
        {
            int w = Wide(g, s, text) + S(20); var r = new Rectangle(right - w, y + S(4), w, h - S(8)); bool hot = hover == key, red = hot && key == "clear"; Theme.Fill(g, r, S(8), red ? Theme.C(Theme.Dark ? "#5A2A24" : "#FCE7E3") : hot ? Theme.ShelfHover : Theme.ShelfCard); TextRenderer.DrawText(g, s, text, r, red ? Theme.C(Theme.Dark ? "#FFB3A6" : "#B3301F") : Theme.Text, Fmt | TextFormatFlags.HorizontalCenter); hits.Add(new KeyValuePair<string, Rectangle>(key, r)); return r.X;
        }
        void Chip(Graphics g, Rectangle r, Image icon, string name, string info, string path, Rectangle area, bool x, bool file)
        {
            int tx = r.X + S(8); if (icon != null) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(icon, new Rectangle(tx, r.Y + (r.Height - S(22)) / 2, S(22), S(22))); tx += S(28); }
            var X = new Rectangle(r.Right - S(26), r.Y + (r.Height - S(22)) / 2, S(22), S(22)); int w = X.X - tx - S(2);
            TextRenderer.DrawText(g, name, text, new Rectangle(tx, r.Y + S(3), w, S(18)), Theme.Text, Fmt | TextFormatFlags.PreserveGraphicsClipping); TextRenderer.DrawText(g, info, small, new Rectangle(tx, r.Y + S(20), w, S(15)), Theme.Dim, Fmt | TextFormatFlags.PreserveGraphicsClipping);
            if (x) { bool hot = hover == "x:" + path; if (hot) Theme.Fill(g, X, S(6), Theme.ShelfLine); using (var p = new Pen(hot ? Theme.Text : Theme.Dim, Math.Max(1.2f, 1.4f * main.Scale))) { float cx = X.X + X.Width / 2f, cy = X.Y + X.Height / 2f, a = S(3.5); g.DrawLine(p, cx - a, cy - a, cx + a, cy + a); g.DrawLine(p, cx - a, cy + a, cx + a, cy - a); } var hit = Rectangle.Intersect(X, area); if (hit.Width > 0) hits.Add(new KeyValuePair<string, Rectangle>("x:" + path, hit)); }
            var body = Rectangle.Intersect(r, area); if (file && body.Width > 0) hits.Add(new KeyValuePair<string, Rectangle>("f:" + path, body));
        }
    }
}
