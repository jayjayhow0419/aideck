using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AiDeck
{
    class Window { public string Name = "", Group = "";   // Group = the models it is for, when a service counts them apart
         public double Left; public DateTime? Resets; }

    /// <summary>What is left of one account's allowance. All times are in this computer's time zone.</summary>
    class Usage
    {
        public List<Window> Windows = new List<Window>(); public string Extra = "", Plan = "", Error = "", Count = ""; public DateTime Read = DateTime.Now;
        public Window Tightest => Windows.OrderBy(w => w.Left).ThenBy(w => w.Resets ?? DateTime.MaxValue).FirstOrDefault();
        public bool Stale => Windows.Any(w => w.Resets != null && w.Resets < DateTime.Now);

        /// <summary>The usage of a Muse account, as PageScript.MuseUsage reports it.</summary>
        public static Usage Parse(Dictionary<string, object> d)
        {
            var u = new Usage();
            if (d == null) { u.Error = "reply"; return u; }
            u.Error = Str(d, "error"); if (u.Error != "") return u;
            var t = Num(d, "resets", 0); if (t > 1e12) t /= 1000;
            var w = new Window { Name = "每周", Left = 100 - Math.Max(0, Math.Min(100, Num(d, "pct", 0))) };
            if (t > 1e9 && t < 1e11) w.Resets = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t).ToLocalTime();
            if (Num(d, "pct", -1) >= 0) u.Windows.Add(w);
            u.Extra = Tokens(Str(d, "extra")); u.Plan = Str(d, "plan"); return u;
        }
        static string Str(Dictionary<string, object> d, string k) { object v; var s = d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; return s.Length > 120 ? s.Substring(0, 120) : s; }
        static double Num(Dictionary<string, object> d, string k, double def)
        { object v; if (!d.TryGetValue(k, out v) || v == null) return def; double r; return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out r) && !double.IsNaN(r) ? r : def; }

        /// <summary>"3% used (2.8B tokens left)" → "2.8B"; other languages: the amount inside the brackets.</summary>
        public static string Tokens(string label)
        {
            var m = Regex.Match(label ?? "", @"([\d.,]+\s*(?:[KMBT](?![a-zA-Z])|万|萬|亿|億|兆)?)\s*(?:tokens? left)", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(label ?? "", @"[(（][^\d)）]*([\d.,]+\s*(?:[KMBT](?![a-zA-Z])|万|萬|亿|億|兆)?)", RegexOptions.IgnoreCase);
            return m.Success ? Regex.Replace(m.Groups[1].Value, @"\s+", "") : "";
        }

        public static string When(DateTime t, DateTime now)
        {
            int days = (t.Date - now.Date).Days; var time = t.ToString("HH:mm");
            return days == 0 ? L.F("今天 {0}", time) : days == 1 ? L.F("明天 {0}", time) : days > 1 && days < 7 ? L.F("周" + "日一二三四五六"[(int)t.DayOfWeek] + " {0}", time) : L.F("{0}月{1}日 {2}", t.Month, t.Day, time, t.ToString("MMM", CultureInfo.InvariantCulture));
        }
        public static string Pct(double p) => (p > 0 && p < 1 ? "<1" : Math.Floor(p + 1e-6).ToString("0")) + "%";

        public string Full
        {
            get
            {
                var s = Plan;
                foreach (var w in Windows) s += (s == "" ? "" : "\n") + L.F("{0}：剩余 {1}", (w.Group == "" ? "" : w.Group + " · ") + L.T(w.Name == "" ? "额度" : w.Name), Pct(w.Left)) + (w.Resets != null ? " · " + L.F("{0} 重置", When(w.Resets.Value, DateTime.Now)) : "");
                if (Count != "" && Windows.Count == 0) s += L.F("剩 {0}", Count);
                if (Extra != "") s += "\n" + L.F("额外 token 剩余 {0}", Extra);
                return s + "\n" + L.F("本地时间，读取于 {0}", Read.ToString("HH:mm"));
            }
        }
    }

    /// <summary>Understands the text of a service's own usage page, in Chinese or English.</summary>
    static class UsageText
    {
        const RegexOptions I = RegexOptions.IgnoreCase;
        static readonly Regex Pct = new Regex(@"(?<![\d.])(\d{1,3}(?:\.\d+)?)\s*%", I), LeftWord = new Regex(@"remaining|\bleft\b|剩余|剩餘", I), UsedWord = new Regex(@"\bused\b|已用|已使用|使用了", I);
        static readonly Regex ResetWord = new Regex(@"reset|refresh|renew|重置|重设|重設|恢复|恢復", I), Offer = new Regex(@"折|优惠|優惠|\boff\b|discount|save|倍", I);

        public static Usage Parse(string text, DateTime now)
        {
            var u = new Usage(); var L = (text ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); var used = new HashSet<int>();
            var hits = Enumerable.Range(0, L.Count).Where(i => L[i].Length <= 60 && Pct.IsMatch(L[i]) && !Offer.IsMatch(L[i])).ToList();
            foreach (var i in hits)
            {
                double p = Math.Min(100, double.Parse(Pct.Match(L[i]).Groups[1].Value, CultureInfo.InvariantCulture));
                bool? left = null;
                foreach (var k in new[] { 0, 1, -1, -2 })
                {
                    int j = i + k; if (j < 0 || j >= L.Count || L[j].Length > 60 || (k != 0 && hits.Contains(j))) continue;
                    if (LeftWord.IsMatch(L[j])) left = true; else if (UsedWord.IsMatch(L[j])) left = false; if (left != null) break;
                }
                DateTime? at = null; int from = -1;
                foreach (var k in new[] { 0, -1, 1, -2, -3, -4, -5, 2 })     // Claude puts up to two lines between the time and the percentage
                {
                    int j = i + k; if (j < 0 || j >= L.Count || used.Contains(j) || L[j].Length > 90) continue;
                    if (k != 0 && hits.Any(h => h != i && (k > 0 ? h > i && h <= j : h < i && h >= j))) continue;
                    if (k == 2 && Name(L[i + 1]) != "" && Name(L[j]) == "") continue;       // the next limit starts there
                    if (k < -2 && (L[j].Length > 40 || !Regex.IsMatch(L[j], @"\d"))) continue;
                    at = Reset(L[j], now); if (at != null) { from = j; break; }
                }
                if (from >= 0) used.Add(from);
                var name = ""; for (int j = i; j >= Math.Max(0, i - 6) && name == ""; j--) { if (j != i && hits.Contains(j)) break; name = Name(L[j]); }
                if (name == "" && at == null) continue;
                var group = ""; for (int j = i - 1; j >= 0 && group == ""; j--) group = Group(L[j]);
                if (u.Windows.Any(w => w.Name == name && w.Group == group && w.Resets == at)) continue;
                u.Windows.Add(new Window { Name = name, Group = group, Left = left == true ? p : 100 - p, Resets = at });
                if (u.Windows.Count >= 8) break;
            }
            // "已用 300 / 2100 额度" 这样的写法
            for (int i = 0; i < L.Count && u.Windows.Count < 8; i++)
            {
                var m = L[i].Length <= 60 ? Regex.Match(L[i], @"(?<![\d/.$¥￥])([\d,]+(?:\.\d+)?)\s*/\s*([\d,]+(?:\.\d+)?)(?![\d/])", I) : Match.Empty; if (!m.Success || Regex.IsMatch(L[i], @"[$¥￥]")) continue;
                var near = string.Join(" ", L.Skip(Math.Max(0, i - 2)).Take(4).Where(x => x.Length <= 60)); if (!Regex.IsMatch(near, "额度|額度|积分|積分|次数|次數|用量|credit|quota|token|usage", I)) continue;
                double a, b; if (!double.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out a) || !double.TryParse(m.Groups[2].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out b) || b <= 0 || a > b) continue;
                DateTime? at = null; foreach (var k in new[] { 0, 1, -1, 2, -2 }) if (at == null && i + k >= 0 && i + k < L.Count) at = Reset(L[i + k], now);
                var name = ""; for (int j = i; j >= Math.Max(0, i - 3) && name == ""; j--) name = Name(L[j]);
                double p = 100 * a / b; bool rest = LeftWord.IsMatch(L[i]) || (i > 0 && L[i - 1].Length <= 20 && LeftWord.IsMatch(L[i - 1]));
                if (!u.Windows.Any(w => w.Name == name && w.Resets == at)) u.Windows.Add(new Window { Name = name, Left = rest ? p : 100 - p, Resets = at });
            }
            if (u.Windows.Count == 0)
            {
                var m = Regex.Match(string.Join("\n", L.Where(x => x.Length <= 40)), @"(?:剩余|剩餘|可用)\s*(?:积分|積分|额度|額度|次数|次數)?\s*[:：]?\s*\n?\s*([\d,]+)\s*(积分|積分|额度|額度|次|点|點)?(?![\d%])", I);
                if (m.Success) u.Count = m.Groups[1].Value + (m.Groups[2].Value != "" ? " " + m.Groups[2].Value : "");
            }
            if (u.Windows.Count == 0 && u.Count == "") u.Error = "none"; return u;
        }

        /// <summary>"Claude and GPT models" → "Claude/GPT": the heading of limits that only count for some models.</summary>
        static string Group(string s)
        {
            var m = Regex.Match(s, @"^((?:Gemini|Claude|GPT|OpenAI|Google|Anthropic)(?:\s*(?:,|&|/|and|和|与|、)\s*(?:Gemini|Claude|GPT|OpenAI|Google|Anthropic))*)\s*(?:models|模型)$", I);
            return m.Success ? Regex.Replace(m.Groups[1].Value, @"\s*(?:,|&|/|\band\b|和|与|、)\s*", "/", I) : "";
        }
        static string Name(string s)
        {
            if (s.Length > 40 || ResetWord.IsMatch(s) && !Regex.IsMatch(s, "limit|限额|上限", I)) return "";
            if (Regex.IsMatch(s, @"(?<![\d.])5\s*(小时|小時|-?\s*hour|hrs?\b|h\b)|five[- ]hour|session|工作阶段|工作階段|当前会话|目前会话|当前用量|目前用量|current usage", I)) return "5 小时";
            if (Regex.IsMatch(s, @"week|每周|每週|本周|本週|\bday \d of 7\b|(近\s*)?7\s*天|周额度|all models|所有模型", I)) return "每周";
            if (Regex.IsMatch(s, @"month|每月|本月|当月|月度", I)) return "每月";
            if (Regex.IsMatch(s, @"daily|\bday\b|每日|每天|今日", I)) return "每日";
            return Regex.IsMatch(s, @"limit|usage|用量|限额|限額|额度|額度", I) && !Pct.IsMatch(s) && s.Length <= 14 ? s : "";
        }

        static readonly string[] Mon = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };
        static readonly string[] Day = { "sun", "mon", "tue", "wed", "thu", "fri", "sat" };
        /// <summary>When a line such as "重置时间：12月27日14:59", "Resets in 3 hr 12 min" or "Resets Mon 9:00 AM" falls due.</summary>
        public static DateTime? Reset(string s, DateTime now)
        {
            if (!ResetWord.IsMatch(s) || Regex.IsMatch(s, @"重置前|重設前|\bbefore\b", I)) return null;   // a forecast, not a time
            var t = Regex.Match(s, @"(上午|下午|晚上|凌晨|中午|早上)?\s*(\d{1,2})[:：](\d{2})(?:[:：]\d{2})?\s*(am|pm|a\.m\.|p\.m\.)?", I);
            if (!t.Success) t = Regex.Match(s, @"(上午|下午|晚上|凌晨|中午|早上)?\b(\d{1,2})()\s*(am|pm|点)", I);
            if (!Regex.IsMatch(s, @"[:：]\d{2}"))
            {
                double min = 0; bool any = false;
                foreach (Match m in Regex.Matches(s, @"(\d+)\s*(天|days?|d\b|小时|小時|个小时|hours?|hrs?|h\b|分钟|分鐘|minutes?|mins?|m\b)", I))
                { any = true; var c = m.Groups[2].Value.ToLowerInvariant(); int n = Math.Min(10000, int.Parse(m.Groups[1].Value.Length > 5 ? "9999" : m.Groups[1].Value)); min += n * (c[0] == 'd' || c == "天" ? 1440 : c[0] == 'h' || c.Contains("时") || c.Contains("時") ? 60 : 1); }
                if (any) return now.AddMinutes(min);
            }
            int hour = 0, minute = 0; bool timed = t.Success;
            if (timed)
            {
                hour = int.Parse(t.Groups[2].Value); minute = t.Groups[3].Value == "" ? 0 : int.Parse(t.Groups[3].Value); var h = (t.Groups[1].Value + t.Groups[4].Value).ToLowerInvariant();
                if ((h.Contains("p") || h.Contains("下午") || h.Contains("晚上") || h.Contains("中午")) && hour < 12 && !(h.Contains("中午") && hour >= 11)) hour += 12;
                if ((h.Contains("a") || h.Contains("上午") || h.Contains("凌晨") || h.Contains("早上")) && hour == 12) hour = 0;
                if (hour > 23 || minute > 59) return null;
            }
            bool utc = Regex.IsMatch(s, @"\bUTC\b|\bGMT\b(?![+-])", I); var here = utc ? now.ToUniversalTime() : now; DateTime? r = null;
            int month = 0, day = 0, year = here.Year;
            var d = Regex.Match(s, @"(?:(\d{4})\s*年\s*)?(\d{1,2})\s*月\s*(\d{1,2})\s*[日号]");
            if (d.Success) { if (d.Groups[1].Success) year = int.Parse(d.Groups[1].Value); month = int.Parse(d.Groups[2].Value); day = int.Parse(d.Groups[3].Value); }
            else if ((d = Regex.Match(s, @"(\d{4})[/-](\d{1,2})[/-](\d{1,2})")).Success) { year = int.Parse(d.Groups[1].Value); month = int.Parse(d.Groups[2].Value); day = int.Parse(d.Groups[3].Value); }
            else if ((d = Regex.Match(s, @"\b(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?\s+(\d{1,2})\b(?:,?\s*(\d{4}))?", I)).Success) { month = Array.IndexOf(Mon, d.Groups[1].Value.ToLowerInvariant()) + 1; day = int.Parse(d.Groups[2].Value); if (d.Groups[3].Success) year = int.Parse(d.Groups[3].Value); }
            else if ((d = Regex.Match(s, @"\b(\d{1,2})\s+(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*", I)).Success) { month = Array.IndexOf(Mon, d.Groups[2].Value.ToLowerInvariant()) + 1; day = int.Parse(d.Groups[1].Value); }
            if (month > 0)
            {
                if (month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
                r = new DateTime(year, month, day, hour, minute, 0); if (r < here.AddDays(-2) && year == here.Year) r = r.Value.AddYears(1);
            }
            else
            {
                int wd = -1; var w = Regex.Match(s, @"(?:星期|周|週|礼拜|禮拜)([一二三四五六日天])"); if (w.Success) wd = "日一二三四五六".IndexOf(w.Groups[1].Value == "天" ? "日" : w.Groups[1].Value, StringComparison.Ordinal);
                else if ((w = Regex.Match(s, @"\b(sun|mon|tue|wed|thu|fri|sat)[a-z]*\b", I)).Success) wd = Array.IndexOf(Day, w.Groups[1].Value.ToLowerInvariant());
                if (wd >= 0) { r = here.Date.AddDays(((wd - (int)here.DayOfWeek) + 7) % 7).AddHours(hour).AddMinutes(minute); if (r <= here) r = r.Value.AddDays(7); }
                else if (timed) { r = here.Date.AddHours(hour).AddMinutes(minute); if (Regex.IsMatch(s, "tomorrow|明天", I)) r = r.Value.AddDays(1); else if (r <= here) r = r.Value.AddDays(1); }
            }
            return r == null ? (DateTime?)null : utc ? DateTime.SpecifyKind(r.Value, DateTimeKind.Utc).ToLocalTime() : r;
        }
    }
}
