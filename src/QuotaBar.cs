using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AiDeck
{
    /// <summary>One coloured capsule in a title bar. Left = percent that is still there, or -1 for a plain one.</summary>
    class Chip { public string Label = "", Value = "", Tail = ""; public double Left = -1; public bool Accent; }

    /// <summary>
    /// Draws the allowances of one account as small capsules, one for each limit. A capsule fills up like a battery:
    /// green = plenty, amber = 40 % or less, red = 15 % or less.
    /// </summary>
    static class QuotaBar
    {
        static readonly string[] Order = { "5 小时", "每日", "每周", "每月" };
        static int Rank(Window w) { int i = Array.IndexOf(Order, w.Name); return i < 0 ? Order.Length : i; }
        static string Short(string name) => name == "5 小时" ? "5时" : name == "每日" ? "日" : name == "每周" ? "周" : name == "每月" ? "月" : name;

        /// <summary>The limits worth showing: the short one first, at most three, and of two with the same name the tighter one.</summary>
        public static List<Window> Pick(Usage u)
        {
            var l = u.Windows.GroupBy(w => w.Name).Select(g => g.OrderBy(w => w.Left).First()).ToList();
            if (l.Count > 3) l = l.OrderBy(w => w.Left).Take(3).ToList(); return l.OrderBy(Rank).ToList();
        }
        /// <summary>The ways to show them, from the most to the least detailed. The first one that fits is used.</summary>
        public static List<List<Chip>> Ways(Usage u, DateTime now)
        {
            var all = Pick(u); var o = new List<List<Chip>>(); var t = u.Tightest; var extra = new List<Chip>();
            if (all.Count == 0) { if (u.Count != "") extra.Add(new Chip { Label = L.T("剩余"), Value = u.Count }); else if (u.Extra != "") extra.Add(new Chip { Label = L.T("额外"), Value = u.Extra }); if (extra.Count > 0) o.Add(extra); return o; }
            if (u.Extra != "") extra.Add(new Chip { Label = L.T("额外"), Value = u.Extra });
            Func<Window, int, bool, Chip> one = (w, time, small) => new Chip { Label = L.T(small ? Short(w.Name) : w.Name == "5 小时" ? "5小时" : w.Name), Value = Usage.Pct(w.Left), Left = w.Left,
                Tail = time == 0 || w.Resets == null ? "" : time == 2 ? L.F("{0} 重置", Usage.When(w.Resets.Value, now)) : w.Resets.Value.Date == now.Date ? w.Resets.Value.ToString("HH:mm") : Usage.When(w.Resets.Value, now) };
            if (u.Windows.Select(w => w.Group).Distinct().Count() > 1) return Grouped(u, one);
            o.Add(all.Select(w => one(w, 2, false)).Concat(extra).ToList()); o.Add(all.Select(w => one(w, 1, false)).Concat(extra).ToList()); if (extra.Count > 0) o.Add(all.Select(w => one(w, 1, false)).ToList());
            if (all.Count > 1) o.Add(all.Select(w => one(w, w.Name == t.Name ? 1 : 0, false)).ToList());
            o.Add(all.Select(w => one(w, 0, false)).ToList()); o.Add(all.Select(w => one(w, 0, true)).ToList());
            if (all.Count > 1) o.Add(all.Select(w => new Chip { Value = Usage.Pct(w.Left), Left = w.Left }).ToList());
            if (all.Count > 1) { o.Add(new List<Chip> { one(t, 0, false) }); o.Add(new List<Chip> { one(t, 0, true) }); }
            o.Add(new List<Chip> { new Chip { Value = Usage.Pct(t.Left), Left = t.Left } }); return o;
        }

        /// <summary>The same for a service that counts some models apart: every limit, or else the tighter one of each group.</summary>
        static List<List<Chip>> Grouped(Usage u, Func<Window, int, bool, Chip> one)
        {
            var groups = u.Windows.GroupBy(w => w.Group).Take(3).Select(g => g.GroupBy(w => w.Name).Select(n => n.OrderBy(w => w.Left).First()).OrderBy(Rank).ToList()).ToList();
            var tight = groups.Select(g => g.OrderBy(w => w.Left).First()).ToList(); var t = u.Tightest;
            Func<Window, int, bool, bool, Chip> named = (w, time, small, name) => { var c = one(w, time, small); c.Label = ((name ? w.Group : "") + " " + c.Label).Trim(); return c; };
            Func<int, List<Chip>> full = time => groups.SelectMany(g => g.Select((w, i) => named(w, time, false, i == 0))).ToList();
            Func<Window, Chip> bare = w => new Chip { Label = w.Group, Value = Usage.Pct(w.Left), Left = w.Left };
            return new List<List<Chip>> { full(2), full(1), full(0), groups.SelectMany(g => g.Select((w, i) => named(w, 0, true, i == 0))).ToList(), tight.Select(w => named(w, 1, true, true)).ToList(), tight.Select(w => named(w, 0, true, true)).ToList(), tight.Select(bare).ToList(),
                new List<Chip> { named(t, 0, true, true) }, new List<Chip> { bare(t) }, new List<Chip> { new Chip { Value = Usage.Pct(t.Left), Left = t.Left } } };
        }

        static int Wide(Graphics g, string s, Font f) => s == "" ? 0 : TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), Flat).Width;
        const TextFormatFlags Flat = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        static int Px(double v, float k) => (int)Math.Round(v * k);
        static int Width(Graphics g, Chip c, Font small, Font bold, float k)
        {
            int n = new[] { c.Label, c.Value, c.Tail }.Count(x => x != ""); return Wide(g, c.Label, small) + Wide(g, c.Value, bold) + Wide(g, c.Tail, small) + Px(4, k) * (n - 1) + Px(16, k);
        }
        public static int Width(Graphics g, List<Chip> way, Font small, Font bold, float k) => way.Sum(c => Width(g, c, small, bold, k)) + Px(4, k) * (way.Count - 1);

        /// <summary>The capsules get larger in a wide window and smaller in a narrow one.</summary>
        public static double Best(double width) => Math.Max(1, Math.Min(1.3, 1 + (width - 260) / 900));
        /// <summary>
        /// Picks a way and a size so that nothing is ever cut off. First the most detailed way that is easy to read, then all limits
        /// in small print, and only then fewer of them. wide(way, size) = its width.
        /// </summary>
        public static bool Fit(List<List<Chip>> ways, double room, double best, Func<List<Chip>, double, double> wide, out List<Chip> way, out double size)
        {
            way = null; size = 1; if (ways.Count == 0) return false; int all = ways.Max(w => w.Count(c => c.Left >= 0));
            foreach (var step in new[] { new { Low = 0.95, All = true }, new { Low = 0.7, All = true }, new { Low = 0.85, All = false }, new { Low = 0.55, All = false } })
                foreach (var w in ways) { if (step.All && w.Count(c => c.Left >= 0) < all) continue; for (double z = best; z >= step.Low - 0.001; z -= 0.05) if (wide(w, z) <= room) { way = w; size = z; return true; } }
            return false;
        }
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        /// <summary>Kept, because a title bar is painted often and there are only a few sizes.</summary>
        public static Font At(double px, bool bold)
        {
            float s = (float)(Math.Round(px * 4) / 4); var key = s + (bold ? "b" : ""); Font f; if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(Theme.FontName, s, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); return f;
        }

        /// <summary>Paints one way so that it ends at x = right, in a title bar that starts at y and is h high.</summary>
        public static Rectangle Paint(Graphics g, List<Chip> way, int right, int y, int h, Font small, Font bold, float k, bool hot)
        {
            int total = Width(g, way, small, bold, k), x = right - total, ch = Px(20, k); var all = new Rectangle(x, y, total, h);
            foreach (var c in way)
            {
                Color back, fill, ink; Colors(c, out back, out fill, out ink); int w = Width(g, c, small, bold, k); var r = new Rectangle(x, y + (h - ch) / 2, w, ch);
                Theme.Fill(g, r, ch / 2, back);
                if (c.Left > 0) { var old = g.Save(); g.SetClip(new Rectangle(r.X, r.Y, Math.Max(Px(3, k), (int)Math.Round(w * Math.Min(100, c.Left) / 100)), ch), System.Drawing.Drawing2D.CombineMode.Intersect); Theme.Fill(g, r, ch / 2, fill); g.Restore(old); }
                if (hot) Theme.Stroke(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), ch / 2, ink, Math.Max(1, k));
                int tx = x + Px(8, k); foreach (var p in new[] { new { S = c.Label, F = small }, new { S = c.Value, F = bold }, new { S = c.Tail, F = small } })
                { if (p.S == "") continue; int tw = Wide(g, p.S, p.F); TextRenderer.DrawText(g, p.S, p.F, new Rectangle(tx, r.Y, tw + 2, ch), ink, Flat); tx += tw + Px(4, k); }
                x += w + Px(4, k);
            }
            return all;
        }
        static void Colors(Chip c, out Color back, out Color fill, out Color ink)
        {
            var p = c.Accent ? Theme.Dark ? "#2A2F4C #2A2F4C #B4BDFF" : "#E8EBFF #E8EBFF #3A49C4"
                : c.Left < 0 ? Theme.Dark ? "#2D3038 #2D3038 #C3C7D2" : "#ECEEF3 #ECEEF3 #4A5060"
                : c.Left <= 15 ? Theme.Dark ? "#43231F #8A3A2E #FFD3CA" : "#FCE7E3 #F6B7AB #8E1F10"
                : c.Left <= 40 ? Theme.Dark ? "#3D3018 #735718 #FFE3A8" : "#FCF0D8 #F6D28C #6E4300"
                : Theme.Dark ? "#1D332A #2B6148 #C4F2DB" : "#E3F4EB #B2E3C8 #0F5236";
            var s = p.Split(' '); back = Theme.C(s[0]); fill = Theme.C(s[1]); ink = Theme.C(s[2]);
        }
    }
}
