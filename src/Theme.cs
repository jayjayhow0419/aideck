using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AiDeck
{
    static class Theme
    {
        public static bool Dark;
        public static Color Back, Card, Hover, Line, Text, Dim, Accent, Soft;      // Soft = a hint of the accent, for what is in use
        public static Color Shelf, ShelfCard, ShelfHover, ShelfLine;                 // the file shelf has a colour of its own
        public static Color Ink;   // titles on the shelf
        public const string FontName = "Microsoft YaHei UI";
        public static readonly ToolStripRenderer Menu = new MenuRenderer();

        public static void Load(string mode = "")
        {
            Dark = true;
            try { var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0); Dark = !(v is int) || (int)v == 0; }
            catch (Exception e) when (e is System.Security.SecurityException || e is System.IO.IOException) { }
            if (mode == "dark") Dark = true; else if (mode == "light") Dark = false;
            if (Dark) { Back = C("#131418"); Card = C("#1F2127"); Hover = C("#2D3038"); Line = C("#30333C"); Text = C("#ECEDF1"); Dim = C("#9A9EAA"); Accent = C("#8492FF"); Soft = C("#272B45"); Shelf = C("#0F2A2C"); ShelfCard = C("#1B3D40"); ShelfHover = C("#275256"); ShelfLine = C("#2C5B5F"); }
            else { Back = C("#ECEFF5"); Card = C("#FFFFFF"); Hover = C("#E0E4ED"); Line = C("#D8DDE7"); Text = C("#1C1E24"); Dim = C("#626978"); Accent = C("#4B5CE0"); Soft = C("#EDF0FF"); Shelf = C("#D3EFEC"); ShelfCard = C("#FFFFFF"); ShelfHover = C("#EAF9F7"); ShelfLine = C("#9FD3CD"); }
            Ink = C(Dark ? "#6FD8CC" : "#0B6B62");
        }
        /// <summary>One colour for each window, so that several accounts of the same service can be told apart. White text is readable on all of them.</summary>
        public static readonly string[][] Tints = { new[] { "蓝", "#3458D4" }, new[] { "橙", "#B34A08" }, new[] { "绿", "#23763A" }, new[] { "紫", "#7A3CC2" }, new[] { "粉", "#BC2660" }, new[] { "青", "#0A7370" }, new[] { "棕", "#7B5028" }, new[] { "湖蓝", "#0B6E8F" }, new[] { "金", "#866000" }, new[] { "灰", "#4C5768" } };
        public static Color Tint(int n) => C(Tints[Math.Max(0, Math.Min(Tints.Length - 1, n - 1))][1]);
        public static Color Mix(Color a, Color b, double k) => Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        /// <summary>The first colour that is used least.</summary>
        public static int NextTint(System.Collections.Generic.IEnumerable<int> used) { var n = new int[Tints.Length]; foreach (var u in used) if (u >= 1 && u <= n.Length) n[u - 1]++; int best = 0; for (int i = 1; i < n.Length; i++) if (n[i] < n[best]) best = i; return best + 1; }
        public static Color C(string s) { try { return ColorTranslator.FromHtml(s); } catch (Exception) { return Color.Gray; } }

        public static GraphicsPath Round(Rectangle r, int rad, bool topOnly = false)
        {
            var p = new GraphicsPath(); int d = Math.Max(2, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            if (topOnly) { p.AddLine(r.Right, r.Bottom, r.Left, r.Bottom); }
            else { p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); }
            p.CloseFigure(); return p;
        }
        public static void Fill(Graphics g, Rectangle r, int rad, Color c, bool topOnly = false)
        { if (r.Width < 1 || r.Height < 1) return; using (var p = Round(r, rad, topOnly)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
        public static void Stroke(Graphics g, Rectangle r, int rad, Color c, float w)
        { if (r.Width < 2 || r.Height < 2) return; using (var p = Round(r, rad)) using (var n = new Pen(c, w)) g.DrawPath(n, p); }

        class MenuRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(Card)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(Line)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected || !e.Item.Enabled) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Fill(e.Graphics, new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2), 5, Hover);
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Tag is Color ? (Color)e.Item.Tag : e.Item.Enabled ? Text : Dim; base.OnRenderItemText(e); }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Dim; base.OnRenderArrow(e); }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(Line)) e.Graphics.DrawLine(p, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2); }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { TextRenderer.DrawText(e.Graphics, "✓", e.Item.Font, e.ImageRectangle, Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
        }
    }
}
