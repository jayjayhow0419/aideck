using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AiDeck
{
    /// <summary>What a version brought and how to use it. Shown once after an update, and any time from the menu. The texts are keys in Lang.cs.</summary>
    static class News
    {
        public class Entry { public string Since, Title, What, How; }
        static Entry E(string since, string title, string what, string how) => new Entry { Since = since, Title = title, What = what, How = how };
        public static readonly Entry[] All = {
            E("0.6.7", "点名字直接改", "不用再打开菜单。", "点一下格子顶部的名字，直接打字；点其他地方或按回车就自动保存，按 Esc 放弃。"),
            E("0.6.6", "每一格一个颜色，名字更大", "同一个 AI 开了好几个，也能一眼分清哪个是哪个。正在用的那一格是实色。", "颜色自动分好。想换：点那一格的 ⋯ → 颜色；改名字：⋯ → 改名。换位置：按住标题，拖到另一格上松手，两格就互换。"),
            E("0.6.6", "额度始终显示完整", "额度的字随格子宽窄变大变小，不会被截断。", "不用设置。格子窄的时候，额度单独占名字下面一行；点额度可以马上重新读取。"),
            E("0.6.0", "文件中转条", "网页里下载的文件，会出现在窗口最下面。", "1. 在网页里点下载\n2. 按住中转条里的文件，拖进任何一格的聊天框\n3. × 删除一个，“清空”删除全部，都在回收站里\n关闭点它最右边的箭头，再打开点右上角的中转条按钮。换存放的盘：⋯ → 存放位置。"),
            E("0.6.5", "桌面软件下载的文件也进中转条", "Claude 这类桌面软件放在 AiDeck 里用时，点下载，文件会自动进中转条。", "不用设置。文件会先出现在“下载”文件夹，下完一两秒后挪过来。把软件拖出 AiDeck，就照它自己的方式存。不想要：中转条的 ⋯ → 下载的文件放进中转条。"),
            E("0.6.0", "图片直接拖给另一个 AI", "不用先存到电脑里。", "按住一个网页里的图片，拖到另一个网页的聊天框里松手。"),
            E("0.6.0", "新消息提醒", "没在看的 AI 网页来了消息，格子上出现红点，分类上的红色数字是有几格。", "鼠标移到那一格，红点就消失。不想要：☰ → 消息 → 新消息提醒。"),
            E("0.6.0", "断线后自动补上", "电脑睡醒或断网恢复后，网页会自己刷新，把漏掉的消息补上。", "不用操作。等你一分钟没动那一格、没有打了一半的字，才会刷新。还是觉得慢：☰ → 消息 → 每分钟叫醒网页（试用）。"),
            E("0.5.6", "可以放文件夹了", "多了“其他”分类，放文件夹和不是 AI 的软件。", "把文件夹直接拖进来，或点 ＋ → 文件夹。里面的文件可以拖进聊天框。"),
            E("0.5.6", "额度更准", "Claude 显示下次重置时间；Antigravity 的 Gemini 和 Claude/GPT 分开显示。", "软件的额度要登录一次才有。登错了账号：点那一格的 ⋯ → 换额度账号。"),
            E("0.5.0", "彩色额度条", "每一格顶部显示还剩多少：绿色充足，橙色剩 40% 以下，红色剩 15% 以下。", "鼠标放上去看全部和重置时间；点一下马上更新。多久更新一次：☰ → 额度更新间隔。"),
            E("0.5.0", "在软件里更新", "有新版本会提示，布局和登录都保留。", "☰ → 检查更新 → 现在更新，会自动下载、安装、重新打开。"),
            E("0.6.0", "其他小改进", "窗口大小和位置拖完马上保存；切到别的分类，网页也照常收消息；桌面软件拖出去再放回来，不用重新登录额度。", "都是自动的，不用设置。"),
            E("0.6.4", "更新说明", "每次更新后自动出现一次，写明最近几版的全部功能和用法，新的标着“新”。", "想再看，点右上角 ☰ → 更新说明。"),
        };
        /// <summary>All of them, the new ones first.</summary>
        public static List<Entry> Sorted(string seen) { var n = After(seen); return n.Concat(All.Where(e => !n.Contains(e))).ToList(); }
        /// <summary>Entries that are new to somebody who last used that version; "" = before this list existed.</summary>
        public static List<Entry> After(string seen) => All.Where(e => seen == "" || Updater.Newer(e.Since, seen)).ToList();

        public static void Show(MainForm main, string seen, bool updated)
        {
            var f = new NewsForm(main, Sorted(seen), updated ? After(seen) : new List<Entry>(), updated); main.Center(f); f.Show(main);
        }
    }

    class NewsForm : Form
    {
        readonly List<News.Entry> list, fresh; readonly bool updated; readonly float k; readonly Surface page = new Surface(); readonly Panel view = new Panel { AutoScroll = true };
        readonly Font head, title, text, small; int total;
        int S(double v) => (int)Math.Round(v * k);
        public NewsForm(MainForm main, List<News.Entry> list, List<News.Entry> fresh, bool updated)
        {
            this.list = list; this.fresh = fresh; this.updated = updated; k = main.Scale; AutoScaleMode = AutoScaleMode.None; Text = L.T("更新说明"); Icon = main.Icon; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; BackColor = Theme.Card; KeyPreview = true;
            head = new Font(Theme.FontName, 18f * k, FontStyle.Bold, GraphicsUnit.Pixel); title = new Font(Theme.FontName, 14f * k, FontStyle.Bold, GraphicsUnit.Pixel); text = new Font(Theme.FontName, 13f * k, GraphicsUnit.Pixel); small = new Font(Theme.FontName, 12f * k, GraphicsUnit.Pixel);
            ClientSize = new Size(S(560), S(620)); view.SetBounds(0, S(78), S(560), S(620 - 78 - 60)); view.BackColor = Theme.Card; page.BackColor = Theme.Card; page.Width = S(560) - SystemInformation.VerticalScrollBarWidth - 2; page.Paint += (s, e) => Draw(e.Graphics, true); view.Controls.Add(page); Controls.Add(view);
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) Draw(g, false); page.Height = total; if (total < view.Height) { int less = view.Height - total; view.Height = total; ClientSize = new Size(S(560), S(620) - less); }
            var ok = Btn(L.T("知道了"), true); ok.Click += (s, e) => Close(); var more = Btn(L.T("完整更新日志"), false); more.Click += (s, e) => MainForm.Open("https://github.com/" + Updater.Repo + "/blob/main/" + (L.IsChinese ? "CHANGELOG.md" : "CHANGELOG.en.md"));
            Controls.Add(ok); Controls.Add(more); ok.Location = new Point(ClientSize.Width - ok.Width - S(20), ClientSize.Height - ok.Height - S(14)); more.Location = new Point(ok.Left - more.Width - S(8), ok.Top); AcceptButton = ok; page.MouseEnter += (s, e) => view.Focus();
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.ThemeTitleBar(Handle, Theme.Dark, Theme.Card); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Escape) Close(); }
        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); foreach (var f in new[] { head, title, text, small }) f.Dispose(); }
        Button Btn(string s, bool main)
        {
            var b = new Button { Text = s, Font = text, FlatStyle = FlatStyle.Flat, BackColor = main ? Theme.Accent : Theme.Hover, ForeColor = main ? Theme.Dark ? Color.FromArgb(16, 17, 22) : Color.White : Theme.Text, UseVisualStyleBackColor = false }; b.FlatAppearance.BorderSize = 0;
            b.Size = new Size(TextRenderer.MeasureText(s, text).Width + S(32), S(34)); return b;
        }
        public string Heading => updated ? L.F("AiDeck 已更新到 {0}", Program.Version) : L.T("更新说明");
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); var g = e.Graphics; TextRenderer.DrawText(g, Heading, head, new Rectangle(S(22), S(16), ClientSize.Width - S(44), S(28)), Theme.Text, One); TextRenderer.DrawText(g, L.T("多了什么，怎么用："), small, new Rectangle(S(22), S(46), ClientSize.Width - S(44), S(20)), Theme.Dim, One);
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, 0, ClientSize.Height - S(60), ClientSize.Width, ClientSize.Height - S(60));
        }
        const TextFormatFlags One = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis, Many = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak;
        /// <summary>One card for each entry; without paint it only adds up the height.</summary>
        void Draw(Graphics g, bool paint)
        {
            if (paint) g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; int y = 0, x = S(20), w = page.Width - S(30), pad = S(14), inner = w - pad * 2;
            foreach (var e in list)
            {
                string what = L.T(e.What), how = L.T(e.How); int hw = Tall(g, what, text, inner), hh = Tall(g, how, small, inner - S(24)), h = pad + S(20) + S(4) + hw + S(9) + hh + S(16) + pad;
                if (paint)
                {
                    var r = new Rectangle(x, y, w, h); Theme.Fill(g, r, S(12), Theme.Back); int tx = x + pad; if (fresh.Contains(e)) { var tag = L.T("新"); int tw = TextRenderer.MeasureText(g, tag, small, Size.Empty, One).Width + S(12); var t = new Rectangle(tx, y + pad + S(1), tw, S(18)); Theme.Fill(g, t, S(6), Theme.Accent); TextRenderer.DrawText(g, tag, small, t, Theme.Dark ? Color.FromArgb(16, 17, 22) : Color.White, One | TextFormatFlags.HorizontalCenter); tx = t.Right + S(8); }
                    TextRenderer.DrawText(g, L.T(e.Title), title, new Rectangle(tx, y + pad, x + pad + inner - S(50) - tx, S(20)), Theme.Text, One); TextRenderer.DrawText(g, e.Since, small, new Rectangle(x + w - pad - S(50), y + pad, S(50), S(20)), Theme.Dim, One | TextFormatFlags.Right);
                    TextRenderer.DrawText(g, what, text, new Rectangle(x + pad, y + pad + S(24), inner, hw + S(2)), Theme.Text, Many);
                    var box = new Rectangle(x + pad, y + pad + S(24) + hw + S(9), inner, hh + S(16)); Theme.Fill(g, box, S(8), Theme.Card); Theme.Fill(g, new Rectangle(box.X, box.Y + S(8), S(3), box.Height - S(16)), S(1.5), Theme.Accent); TextRenderer.DrawText(g, how, small, new Rectangle(box.X + S(12), box.Y + S(8), inner - S(24), hh + S(2)), Theme.Text, Many);
                }
                y += h + S(10);
            }
            total = y;
        }
        static int Tall(Graphics g, string s, Font f, int w) => TextRenderer.MeasureText(g, s, f, new Size(w, int.MaxValue), Many).Height;
    }
}
