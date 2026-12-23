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
        public static Color Back, Card, Hover, Line, Text, Dim, Accent;
        public const string FontName = "Microsoft YaHei UI";
        public static readonly ToolStripRenderer Menu = new MenuRenderer();

        public static void Load(string mode = "")
        {
            Dark = true;
            try { var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0); Dark = !(v is int) || (int)v == 0; }
            catch (Exception e) when (e is System.Security.SecurityException || e is System.IO.IOException) { }
            if (mode == "dark") Dark = true; else if (mode == "light") Dark = false;
            if (Dark) { Back = C("#15161A"); Card = C("#202228"); Hover = C("#2D3038"); Line = C("#31343D"); Text = C("#ECEDF1"); Dim = C("#9A9EAA"); Accent = C("#7C8CFF"); }
            else { Back = C("#E9EBF0"); Card = C("#FFFFFF"); Hover = C("#E3E6EE"); Line = C("#D3D7E0"); Text = C("#1C1E24"); Dim = C("#646A78"); Accent = C("#4B5CE0"); }
        }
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
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Text : Dim; base.OnRenderItemText(e); }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Dim; base.OnRenderArrow(e); }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(Line)) e.Graphics.DrawLine(p, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2); }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { TextRenderer.DrawText(e.Graphics, "✓", e.Item.Font, e.ImageRectangle, Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
        }
    }
}
