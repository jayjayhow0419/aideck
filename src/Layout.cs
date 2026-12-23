using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace AiDeck
{
    /// <summary>A gap between two neighbours that can be dragged.</summary>
    class Splitter { public Rectangle Hit; public bool Vertical; public string Key; public int Index, Count; public double[] Weights; public double Pixels; }
    class Group { public string Cat; public bool Narrow; public int Rows; public List<string> Ids = new List<string>(); public Rectangle Area; }

    class LayoutResult
    {
        public Dictionary<string, Rectangle> Tiles = new Dictionary<string, Rectangle>();
        public List<Splitter> Splitters = new List<Splitter>();
        public List<Group> Groups = new List<Group>();
    }

    /// <summary>Groups side by side, each one a grid. Tiles never overlap and always fill the area.</summary>
    static class Grids
    {
        const double TargetRatio = 0.85;   // width / height that suits a chat window

        public static LayoutResult Compute(Rectangle area, string view, List<Group> groups, Dictionary<string, double[]> weights, int gap, int narrow = 330, int minHeight = 260)
        {
            var res = new LayoutResult();
            groups = groups.Where(g => g.Ids.Count > 0).ToList();
            if (groups.Count == 0 || area.Width < 1 || area.Height < 1) return res;
            // 每个分类占一块；太挤时上下排。优化布局时可能选第三种：聊天网页在左，其余分类在右边上下叠
            bool side = area.Width / (double)groups.Count >= area.Height * 0.45 || groups.Count == 1; double[] o; int mode = side ? 1 : 2;
            if (groups.Count > 1 && weights.TryGetValue(SideKey(view, groups), out o) && o != null && o.Length == 1) mode = o[0] > 2.5 && CanStack(groups) ? 3 : o[0] > 1.5 ? 2 : 1;
            var sig = string.Join(",", groups.Select(g => g.Cat + g.Ids.Count));
            if (mode == 3)
            {
                var chat = groups.Where(g => g.Narrow).ToList(); var wide = groups.Where(g => !g.Narrow).ToList();
                var ko = view + "|x" + sig; var outer = Split(area, Get(weights, ko, Ones(chat.Count + 1)), true, gap * 2, ko, res);
                for (int i = 0; i < chat.Count; i++) chat[i].Area = outer[i];
                var ki = view + "|y" + sig; var inner = Split(outer[chat.Count], Get(weights, ki, Ones(wide.Count)), false, gap * 2, ki, res);
                for (int i = 0; i < wide.Count; i++) wide[i].Area = inner[i];
            }
            else
            {
                var key = view + "|" + (mode == 1 ? "n" : "v") + sig;
                var parts = Split(area, Get(weights, key, Defaults(area, groups, mode == 1, gap, narrow, minHeight)), mode == 1, gap * 2, key, res);
                for (int i = 0; i < groups.Count; i++) groups[i].Area = parts[i];
            }
            foreach (var g in groups)
            {
                if (weights.TryGetValue(RowKey(view, g), out o) && o != null && o.Length == 1 && o[0] >= 1 && o[0] <= g.Ids.Count) g.Rows = (int)o[0];
                res.Groups.Add(g); Grid(g, view, weights, gap, res);
            }
            return res;
        }

        static bool CanStack(List<Group> gs) => gs.Any(g => g.Narrow) && gs.Count(g => !g.Narrow) > 1;
        static string SideKey(string view, List<Group> gs) => "side:" + view + "|" + string.Join(",", gs.Select(g => g.Cat + g.Ids.Count));
        static string RowKey(string view, Group g) => "rows:" + view + "/" + g.Cat + "|" + g.Ids.Count;

        /// <summary>
        /// Finds the arrangement in which every window is as close as possible to a size that is comfortable for it:
        /// a chat page wants to be tall and about phone-wide, a program needs more width. Scores are multiplied,
        /// so one tiny window spoils an arrangement. All row counts are tried, side by side and one above the other.
        /// </summary>
        public static void Optimize(Rectangle area, string view, List<Group> groups, Dictionary<string, double[]> weights, int gap, double scale)
        {
            groups = groups.Where(g => g.Ids.Count > 0).ToList(); int G = groups.Count; if (G == 0) return;
            foreach (var k in weights.Keys.Where(k => k.StartsWith(view + "|") || k.StartsWith(view + "/") || k.StartsWith("side:" + view + "|") || k.StartsWith("rows:" + view + "/")).ToList()) weights.Remove(k);
            int deep = G <= 3 ? 6 : G <= 4 ? 4 : 2; double best = double.MinValue; int mode = 1; int[] rows = null; double[] one = null, two = null; var sig = string.Join(",", groups.Select(g => g.Cat + g.Ids.Count));
            var chat = groups.Where(g => g.Narrow).ToList(); var wide = groups.Where(g => !g.Narrow).ToList(); var r = Enumerable.Repeat(1, G).ToArray();
            while (true)
            {
                Func<Group, double, double, double> fit = (g, w, h) => Comfort(g, r[groups.IndexOf(g)], w, h, gap, scale);
                for (int m = 1; m <= (G == 1 ? 1 : CanStack(groups) ? 3 : 2); m++)
                {
                    double[] a, b = null; double total;
                    if (m == 1) total = Share(G, area.Width - gap * 2 * (G - 1), (i, len) => fit(groups[i], len, area.Height), out a);
                    else if (m == 2) total = Share(G, area.Height - gap * 2 * (G - 1), (i, len) => fit(groups[i], area.Width, len), out a);
                    else
                    {
                        double[] tmp; Func<double, double> column = w => { double[] x; return Share(wide.Count, area.Height - gap * 2 * (wide.Count - 1), (i, len) => fit(wide[i], w, len), out x); };
                        total = Share(chat.Count + 1, area.Width - gap * 2 * chat.Count, (i, len) => i < chat.Count ? fit(chat[i], len, area.Height) : column(len), out a);
                        Share(wide.Count, area.Height - gap * 2 * (wide.Count - 1), (i, len) => fit(wide[i], (area.Width - gap * 2 * chat.Count) * a[chat.Count] / a.Sum(), len), out tmp); b = tmp;
                    }
                    if (total > best + 1e-9) { best = total; rows = (int[])r.Clone(); mode = m; one = a; two = b; }
                }
                int at = 0; while (at < G && ++r[at] > Math.Min(deep, groups[at].Ids.Count)) r[at++] = 1; if (at == G) break;
            }
            for (int i = 0; i < G; i++) weights[RowKey(view, groups[i])] = new[] { (double)rows[i] };
            if (G == 1) return;
            weights[SideKey(view, groups)] = new[] { (double)mode }; weights[view + "|" + (mode == 1 ? "n" : mode == 2 ? "v" : "x") + sig] = one; if (two != null) weights[view + "|y" + sig] = two;
        }
        /// <summary>Divides a length among n parts, each step to the one that gains most. Returns the total score.</summary>
        static double Share(int n, double length, Func<int, double, double> score, out double[] share)
        {
            const int Units = 40; var s = new int[n]; var now = new double[n]; for (int i = 0; i < n; i++) { s[i] = n == 1 ? Units : 3; now[i] = score(i, length * s[i] / Units); }
            for (int u = s.Sum(); u < Units; u++)
            {
                int to = 0; double gain = double.MinValue, val = 0; for (int i = 0; i < n; i++) { double v = score(i, length * (s[i] + 1) / Units); if (v - now[i] > gain) { gain = v - now[i]; to = i; val = v; } }
                s[to]++; now[to] = val;
            }
            share = s.Select(x => (double)x).ToArray(); return now.Sum();
        }
        static double Comfort(Group g, int rows, double w, double h, int gap, double scale)
        {
            int n = g.Ids.Count; double sum = 0, th = (h - gap * (rows - 1)) / rows;
            for (int r = 0; r < rows; r++)
            {
                int cols = n / rows + (r < n % rows ? 1 : 0); double tw = (w - gap * (cols - 1)) / cols;
                sum += cols * (g.Narrow ? Ease(tw, 280 * scale, 400 * scale) + Ease(th, 300 * scale, 720 * scale) : Ease(tw, 480 * scale, 980 * scale) + Ease(th, 400 * scale, 760 * scale));
            }
            return sum - (n % rows == 0 ? 0 : 0.15 * n);
        }
        /// <summary>Log of how comfortable a length is: 1 at "good" and barely more above it, dropping fast below "min".</summary>
        static double Ease(double v, double min, double good)
        { v = Math.Max(v, 20); return Math.Log(v >= good ? 1 + 0.08 * Math.Log(v / good) : v >= min ? 0.45 + 0.55 * (v - min) / (good - min) : 0.45 * Math.Pow(v / min, 3)); }

        /// <summary>Chat pages get phone-width columns; desktop programs share what is left.</summary>
        static double[] Defaults(Rectangle area, List<Group> groups, bool side, int gap, int narrow, int minHeight)
        {
            var w = groups.Select(g => Math.Max(1.0, Math.Pow(g.Ids.Count, 0.85))).ToArray();
            foreach (var g in groups) g.Rows = 0;
            if (!side || groups.Count < 2 || groups.All(g => g.Narrow)) return w;
            double left = area.Width - gap * 2 * (groups.Count - 1), slim = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i]; if (!g.Narrow) continue;
                int n = g.Ids.Count, cols = Math.Max(1, Math.Min(n, (int)(left * 0.55 / narrow))), maxRows = Math.Max(1, area.Height / minHeight);
                cols = Math.Max(cols, (int)Math.Ceiling(n / (double)maxRows));
                g.Rows = (int)Math.Ceiling(n / (double)cols); w[i] = Math.Min(cols * narrow + (cols - 1) * gap, left * 0.7); slim += w[i];
            }
            double wide = Enumerable.Range(0, w.Length).Where(i => !groups[i].Narrow).Sum(i => w[i]);
            if (slim >= left * 0.85) return groups.Select(g => (double)g.Ids.Count).ToArray();
            for (int i = 0; i < w.Length; i++) if (!groups[i].Narrow) w[i] = w[i] / wide * (left - slim);
            return w;
        }

        static void Grid(Group g, string view, Dictionary<string, double[]> weights, int gap, LayoutResult res)
        {
            int n = g.Ids.Count, rows = g.Rows > 0 ? g.Rows : BestRows(n, g.Area.Width, g.Area.Height, g.Narrow ? 0.45 : TargetRatio);
            var key = view + "/" + g.Cat + "|" + n + "x" + rows;
            var bands = Split(g.Area, Get(weights, key, Ones(rows)), false, gap, key, res);
            int at = 0;
            for (int r = 0; r < rows; r++)
            {
                int cols = n / rows + (r < n % rows ? 1 : 0);
                var ck = key + "|" + r;
                foreach (var cell in Split(bands[r], Get(weights, ck, Ones(cols)), true, gap, ck, res)) res.Tiles[g.Ids[at++]] = cell;
            }
        }

        public static int BestRows(int n, double w, double h, double target = TargetRatio)
        {
            int best = 1; double score = double.MaxValue;
            for (int r = 1; r <= n; r++)
            {
                double cols = Math.Ceiling(n / (double)r), ratio = w / cols / Math.Max(1, h / r);
                double s = Math.Abs(Math.Log(ratio / target)) + (n % r == 0 ? 0 : 0.15);
                if (s < score - 1e-9) { score = s; best = r; }
            }
            return best;
        }

        static double[] Ones(int n) => Enumerable.Repeat(1.0, n).ToArray();
        static double[] Get(Dictionary<string, double[]> d, string k, double[] def)
        {
            double[] v;
            return d.TryGetValue(k, out v) && v != null && v.Length == def.Length && v.All(x => x > 0 && x < 1e6) ? v : def;
        }

        static Rectangle[] Split(Rectangle a, double[] w, bool vertical, int gap, string key, LayoutResult res)
        {
            int n = w.Length; double total = w.Sum(), len = Math.Max(n, (vertical ? a.Width : a.Height) - gap * (n - 1)), acc = 0;
            var r = new Rectangle[n];
            int start = vertical ? a.Left : a.Top;
            for (int i = 0; i < n; i++)
            {
                int p0 = start + i * gap + (int)Math.Round(len * acc / total); acc += w[i];
                int p1 = start + i * gap + (int)Math.Round(len * acc / total);
                r[i] = vertical ? Rectangle.FromLTRB(p0, a.Top, p1, a.Bottom) : Rectangle.FromLTRB(a.Left, p0, a.Right, p1);
                if (i < n - 1)
                    res.Splitters.Add(new Splitter { Key = key, Index = i, Count = n, Vertical = vertical, Pixels = len, Weights = w,
                        Hit = vertical ? new Rectangle(p1, a.Top, gap, a.Height) : new Rectangle(a.Left, p1, a.Width, gap) });
            }
            return r;
        }

        /// <summary>Moves a splitter by delta pixels, starting from the sizes at the moment the drag began.</summary>
        public static double[] Drag(double[] start, Splitter s, int delta, int minPixels)
        {
            var w = (double[])start.Clone();
            double unit = w.Sum() / Math.Max(1, s.Pixels), pair = w[s.Index] + w[s.Index + 1], min = Math.Min(minPixels * unit, pair / 2);
            double a = Math.Max(min, Math.Min(pair - min, w[s.Index] + delta * unit));
            w[s.Index] = a; w[s.Index + 1] = pair - a;
            return w;
        }
    }
}
