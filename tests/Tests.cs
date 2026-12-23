using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq;
namespace AiDeck { static class Tests {
  static int bad; static void Ok(bool c, string n) { if (!c) { bad++; Console.WriteLine("FAIL " + n); } }
  static int Main() {
    var rnd = new Random(1);
    for (int k = 0; k < 3000; k++) {
      var groups = new List<Group>(); int id = 0; for (int g = 0; g < rnd.Next(1, 5); g++) groups.Add(new Group { Cat = "c" + g, Narrow = rnd.Next(2) == 0, Ids = Enumerable.Range(0, rnd.Next(0, 8)).Select(_ => "" + id++).ToList() });
      var area = new Rectangle(6, 6, rnd.Next(300, 3800), rnd.Next(250, 2100)); var w = new Dictionary<string, double[]>();
      var r = Grids.Compute(area, "all", groups, w, 6);
      if (r.Splitters.Count > 0) { var s = r.Splitters[rnd.Next(r.Splitters.Count)]; w[s.Key] = Grids.Drag(s.Weights, s, rnd.Next(-5000, 5000), 60); r = Grids.Compute(area, "all", groups, w, 6); }
      Ok(r.Tiles.Count == id, "count"); var l = r.Tiles.Values.ToList();
      foreach (var t in l) Ok(area.Contains(t) && t.Width > 0 && t.Height > 0, "inside");
      for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) Ok(!l[i].IntersectsWith(l[j]), "overlap");
    }
    { var r = Grids.Compute(new Rectangle(6, 6, 1590, 1100), "all", new List<Group> { new Group { Cat = "web", Narrow = true, Ids = { "a", "b", "c", "d" } }, new Group { Cat = "app", Ids = { "x" } } }, new Dictionary<string, double[]>(), 6); Console.WriteLine(string.Join(" ", r.Tiles.Select(t => t.Key + "=" + t.Value.Width + "x" + t.Value.Height))); }
    { var r = Grids.Compute(new Rectangle(6, 6, 1590, 1100), "web", new List<Group> { new Group { Cat = "web", Narrow = true, Ids = { "a", "b", "c", "d" } } }, new Dictionary<string, double[]>(), 6); Console.WriteLine(string.Join(" ", r.Tiles.Select(t => t.Key + "=" + t.Value.Width + "x" + t.Value.Height))); }
    foreach (var size in new[] { new Size(1590, 1100), new Size(3430, 1330), new Size(1900, 950), new Size(1080, 1800) }) foreach (var n in new[] { new[] { 4, 1, 1 }, new[] { 4, 0, 0 }, new[] { 1, 1, 0 }, new[] { 6, 2, 2 } }) {
      var gs = new List<Group> { new Group { Cat = "web", Narrow = true, Ids = Enumerable.Range(0, n[0]).Select(i => "w" + i).ToList() }, new Group { Cat = "app", Ids = Enumerable.Range(0, n[1]).Select(i => "a" + i).ToList() }, new Group { Cat = "code", Ids = Enumerable.Range(0, n[2]).Select(i => "c" + i).ToList() } };
      var ws = new Dictionary<string, double[]>(); var ar = new Rectangle(6, 6, size.Width, size.Height); var sw = System.Diagnostics.Stopwatch.StartNew(); Grids.Optimize(ar, "all", gs, ws, 6, 1); var r = Grids.Compute(ar, "all", gs, ws, 6);
      Ok(r.Tiles.Count == n.Sum() && r.Tiles.Values.All(t => ar.Contains(t)), "opt"); Console.WriteLine("OPT " + size.Width + "x" + size.Height + " " + string.Join("+", n) + ": " + string.Join(" ", r.Tiles.Select(t => t.Key + "=" + t.Value.Width + "x" + t.Value.Height).Where((x, i) => i == 0 || !x.StartsWith("w"))) + " " + sw.ElapsedMilliseconds + "ms"); }
    foreach (var c in new[] { "en", "zht", "ja", "ko" }) { L.Use(c); foreach (var row in L.Rows) { var t = L.T(row[0]); Ok(t.Trim().Length > 0 && Enumerable.Range(1, 2).All(k => row[0].Contains("{" + k + "}") == t.Contains("{" + k + "}")), "lang " + c + " " + row[0]); if (c == "en") Ok(!t.Any(ch => ch >= 0x4e00 && ch < 0xa000), "english " + t); } } L.Use("en"); Ok(Usage.When(new DateTime(2026, 12, 30, 10, 5, 0), new DateTime(2026, 12, 23)) == "30 Dec 10:05", "en date"); L.Use("zh");
    Ok(Store.CleanUrl("muse.ai") == "https://muse.ai/", "url1"); Ok(Store.CleanUrl("hello world") == null, "url2"); Ok(Store.CleanUrl("javascript:alert(1)") == null, "url3"); Ok(Store.CleanUrl("file:///c:/x") == null, "url4"); Ok(Store.CleanUrl("https://a.com/x\nTitle") == "https://a.com/x", "url5");
    Ok(Store.Resumable("https://muse.ai/c/1?code=abc#t", "https://muse.ai/") == "https://muse.ai/c/1", "res1"); Ok(Store.Resumable("https://evil.com/", "https://muse.ai/") == "", "res2"); Ok(Store.Resumable("https://muse.ai/oauth/callback", "https://muse.ai/") == "", "res3");
    var d = Store.FromJson("{\"d\":{\"pct\":37.4,\"resets\":1797517201,\"plan\":\"Muse Free\",\"extra\":\"0% used (29.9B tokens left)\"}}");
    var u = Usage.Parse(d["d"] as Dictionary<string, object>); Ok(Math.Abs(u.Tightest.Left - 62.6) < 0.01 && u.Extra == "29.9B" && u.Tightest.Resets.Value.Year == 2026, "muse");
    var now = new DateTime(2026, 12, 23, 11, 30, 0);   // 周三
    Action<string, string, string> T = (name, text, want) => { var q = UsageText.Parse(text, now); var got = string.Join(" | ", q.Windows.Select(w => w.Name + " " + w.Left + " " + (w.Resets == null ? "-" : w.Resets.Value.ToString("MM-dd HH:mm")))); if (got != want) Console.WriteLine(name + ": " + got); Ok(got == want, name); };
    T("gemini", "用量限额\n方案的用量限额决定你\n刚刚更新\n当前用量\ninfo\n已使用 3%\n重置时间：12:59\n每周限额\n重置时间：12月27日14:59\n已使用 10%\n使用 AI Plus，用量限额是原来的 2 倍\nAU$7.99", "5 小时 97 12-23 12:59 | 每周 90 12-27 14:59");
    T("claude-en", "Settings\nUsage\nPlan usage limits\nCurrent session\nResets in 3 hr 12 min\n45% used\nWeekly limits\nAll models\nResets Mon 9:00 AM\n12% used\nLast updated: less than a minute ago", "5 小时 55 12-23 14:42 | 每周 88 12-28 09:00");
    T("claude-zh", "您的使用量\nPro\n目前工作階段\n於 上午9:50 重設\n22%\n本週\n星期一上午9:00 重設\n20%\n由我們為您負擔的使用量\nClaude Duet 額度\n週一上午9:00 重設\n已使用 US$9.88 / US$500", "5 小时 78 12-24 09:50 | 每周 80 12-28 09:00");
    T("claude-cn", "设置\n用量\n当前会话\n2 倍\n14:50 重置\n现在：4 小时 4 分钟 / 5 小时\n71%\n本周\n2 倍\n12月30日 13:00 重置\n4%\n由我们为您承担的用量\n节日用量\n1月3日 结束\n用得久一倍\nClaude Duet 额度\n12月30日 13:00 重置\n已使用 US$0 / US$500", "5 小时 29 12-23 14:50 | 每周 96 12-30 13:00");
    { var q = UsageText.Parse("Current session\nResets in 3 hr 12 min\n71% used\nAll models\nResets Mon 9:00 AM\n4% used", now); var ways = QuotaBar.Ways(q, now); Func<List<Chip>, string> S = c => string.Join(" + ", c.Select(z => (z.Label + " " + z.Value + " " + z.Tail).Trim())); foreach (var w in ways) Console.WriteLine("  " + S(w));
      Ok(S(ways[0]) == "5小时 29% 今天 14:42 重置 + 每周 96% 周一 09:00 重置", "way0"); Ok(ways.Take(ways.Count - 3).All(w => w.Count == 2) && ways.Last().Count == 1 && ways.Last()[0].Value == "29%", "both"); }
    Ok(QuotaBar.Pick(new Usage { Windows = { new Window { Name = "每周", Left = 50 }, new Window { Name = "每周", Left = 20 }, new Window { Name = "5 小时", Left = 90 } } }).Select(w => w.Left).SequenceEqual(new[] { 90.0, 20 }), "pick");
    Ok(Updater.FromTag("https://github.com/a/b/releases/tag/v0.10.2") == "0.10.2" && Updater.FromTag("https://github.com/a/b/releases") == "" && Updater.FromTag(null) == "", "tag"); Ok(Updater.Newer("0.10.0", "0.9.9") && !Updater.Newer("0.5.0", "0.5.0") && !Updater.Newer("", "0.5.0"), "newer");
    { var h = new string('a', 64); Ok(Updater.Sum(h + "  AiDeck-Setup.exe\r\n" + new string('b', 64) + "  AiDeck-Portable.zip\r\n", "AiDeck-Setup.exe") == h && Updater.Sum("xx", "AiDeck-Setup.exe") == "", "sum"); }
    T("chatgpt", "方案限制\n5 小時用量上限\n3 小時 27 分鐘 後重設\n剩餘 96%\n每週上限\n1 天 17 小時 後重設\n剩餘 94%\n用量上限重設\n可用 2", "5 小时 96 12-23 14:57 | 每周 94 12-25 04:30");
    T("antigravity", "Models & Usage\nGemini Models\nWeekly Limit Remaining\n5 days, 4 hours until fully refresh\n80%\nFive Hour Limit Remaining\nfully refresh in 2 hours, 10 minutes\n35%", "每周 80 12-28 15:30 | 5 小时 35 12-23 13:40");
    T("grok", "Premium\n1%\nused\nResets Dec 26, 2026\nGrok Bot 1%\nWeekly included usage\nAdditional usage\n$0.00", " 99 12-26 00:00");
    T("doubao", "订阅与额度管理\n标准套餐\n7 天用量\n已用 35%\n12月28日 09:30 重置\n本月额度消耗\n62%\n1月10日 重置", "每周 65 12-28 09:30 | 每月 38 01-10 00:00");
    T("ratio", "本月积分\n已用 500 / 2,000\n1月1日 00:00 重置", "每月 75 01-01 00:00");
    T("ratio-left", "剩余额度\n1,200 / 2,000 积分", "剩余额度 60 -");
    T("dates", "12/23/2026\n第 3 / 10 页\n¥99 / 月", "");
    Ok(UsageText.Parse("我的会员\n剩余积分：300\n充值", now).Count == "300", "count");
    T("nothing", "Home\nChat\n50% off annual plans\nHello", "");
    Ok(UsageText.Reset("Resets at 2:00 PM UTC", now) != null && UsageText.Reset("重置时间：1月3日 09:00", now) == new DateTime(2027, 1, 3, 9, 0, 0), "newyear");
    Ok(Usage.When(new DateTime(2026, 12, 23, 18, 0, 0), now) == "今天 18:00" && Usage.When(new DateTime(2026, 12, 24, 9, 0, 0), now) == "明天 09:00" && Usage.When(new DateTime(2026, 12, 27, 14, 59, 0), now) == "周日 14:59" && Usage.When(new DateTime(2027, 1, 3, 9, 0, 0), now) == "1月3日 09:00", "when");
    Ok(Usage.Tokens("已用 3%（剩余 28亿 token）") == "28亿", "zh"); Ok(Usage.Tokens("") == "", "empty"); Ok(Usage.Parse(null).Error != "", "null"); Ok(Usage.Parse(Store.FromJson("{\"error\":\"id\"}")).Error == "id", "err");
    var tmp = Path.Combine(Path.GetTempPath(), "aideck-t" + rnd.Next()); Store.Init(tmp, tmp); var st = Store.Load(); st.Items.Add(new Item { Url = "https://muse.ai/", Name = "Muse 1" }); st.Weights["a"] = new[] { 1.5, 2 }; st.Hides["muse.ai"] = new List<string> { "nav" }; st.Docks.Add(new Docked { Hwnd = 5, Style = 0x14CF0000 }); Store.Save(st); Store.Save(st);
    var b = Store.Load(); Ok(b.Items.Count == 1 && b.Items[0].Name == "Muse 1" && b.Weights["a"][0] == 1.5 && b.Hides["muse.ai"][0] == "nav" && b.Docks[0].Style == 0x14CF0000 && b.Cats.Count == 3, "roundtrip");
    File.WriteAllText(Path.Combine(tmp, "deck.json"), "{broken"); Ok(Store.Load().Items.Count == 0 && Directory.GetFiles(tmp, "*.corrupt-*").Length == 1, "corrupt"); Directory.Delete(tmp, true);
    var root = Path.Combine(Path.GetTempPath(), "aideck-x" + rnd.Next()); Directory.CreateDirectory(Path.Combine(root, "app-1.29.2")); Directory.CreateDirectory(Path.Combine(root, "app-1.30.0")); File.WriteAllText(Path.Combine(root, "app-1.30.0", "g.exe"), "");
    Ok(Store.FindExe(Path.Combine(root, "app-1.29.2", "g.exe")) == Path.Combine(root, "app-1.30.0", "g.exe"), "versioned"); File.WriteAllText(Path.Combine(root, "g.exe"), ""); Ok(Store.FindExe(Path.Combine(root, "app-1.29.2", "g.exe")) == Path.Combine(root, "g.exe"), "stub");
    Ok(Store.FindExe(Path.Combine(root, "none.exe")) == "" && Store.FindExe("conhost.exe") == "conhost.exe", "missing"); Directory.Delete(root, true);
    Ok(Browsers.FromBar("claude.ai/new") == "https://claude.ai/new", "bar1"); Ok(Browsers.FromBar("https://www.doubao.com/chat/") == "https://www.doubao.com/chat/", "bar2");
    foreach (var n in new[] { "", null, "how to cook", "localhost", "edge://settings", "chrome://newtab", "about:blank", "a@b.com", "3.", "file:///C:/a.html" }) Ok(Browsers.FromBar(n) == null, "bar " + n);
    foreach (var br in new[] { "Chrome", "Edge", "Firefox" }) Ok(Browsers.Folder(Browsers.Args(new Browser { Name = br, Exe = "x", Firefox = br == "Firefox" }, "ab12", "https://a.com/")) == (br == "Chrome" ? "Chrome" : "Browser\\" + br) + "\\ab12", "folder " + br);
    foreach (var a in new[] { "", null, "--x", "\"{data}\\Chrome\\..\"", "\"{data}\\Browser\\Edge\"", "\"C:\\Chrome\\ab\"" }) Ok(Browsers.Folder(a) == "", "nofolder " + a);
    Ok(Browsers.Is("MSEDGE.EXE") && Browsers.Is("firefox.exe") && !Browsers.Is("claude.exe") && !Browsers.Is("quark.exe"), "browsers");
    foreach (var n in new[] { "Claude", "Codex", "豆包", "DeepSeek", "Kimi", "千问", "通义千问", "腾讯元宝", "夸克", "Grok Bot", "ChatGPT", "LM Studio", "Cursor", "Muse", "MiniMax Agent" }) Ok(Catalog.IsAi(n), "ai " + n);
    foreach (var n in new[] { "Uninstall Claude", "卸载豆包", "Museum", "Janet", "PyCharm", "WeChat", "Steam", "Geminist" }) Ok(!Catalog.IsAi(n), "notai " + n);
    Console.WriteLine(bad == 0 ? "ALL PASS" : bad + " failed"); return bad; } } }
