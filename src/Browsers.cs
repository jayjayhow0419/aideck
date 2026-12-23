using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace AiDeck
{
    class Browser { public string Name, Exe; public bool Firefox; }

    /// <summary>The web browsers people use: which ones are installed, and which page a browser window shows.</summary>
    static class Browsers
    {
        // 夸克、豆包、Comet 既是浏览器也是 AI 软件，不放在这里：它们可以整个收进来
        static readonly HashSet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe", "arc.exe", "zen.exe", "librewolf.exe", "waterfox.exe", "chromium.exe", "thorium.exe", "browser.exe", "maxthon.exe",
            "360se.exe", "360se6.exe", "360chrome.exe", "360chromex.exe", "QQBrowser.exe", "SogouExplorer.exe", "2345Explorer.exe", "liebao.exe", "UCBrowser.exe" };
        public static bool Is(string exe) => Names.Contains(exe ?? "");

        static readonly string[][] Separate = { new[] { "Chrome", "chrome.exe" }, new[] { "Edge", "msedge.exe" }, new[] { "Brave", "brave.exe" }, new[] { "Vivaldi", "vivaldi.exe" }, new[] { "Firefox", "firefox.exe" } };
        /// <summary>Installed browsers that can keep a separate login in a folder of our choice.</summary>
        public static List<Browser> Installed() => Separate.Select(x => new Browser { Name = x[0], Exe = Find(x[1]), Firefox = x[0] == "Firefox" }).Where(b => b.Exe != "").ToList();
        static string Find(string exe)
        {
            foreach (var root in new[] { "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE" })
            {
                var p = (Registry.GetValue(root + @"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe, "", null) as string ?? "").Trim('"');
                if (p != "" && File.Exists(p)) return p;
            }
            return "";
        }
        public static string Args(Browser b, string id, string url)
        {
            var dir = "{data}\\" + (b.Name == "Chrome" ? "Chrome" : "Browser\\" + b.Name) + "\\" + id;
            return b.Firefox ? "-no-remote -profile \"" + dir + "\" -new-window \"" + url + "\"" : "--user-data-dir=\"" + dir + "\" --no-first-run --no-default-browser-check" + (b.Name == "Edge" ? " --disable-sync --disable-features=msImplicitSignin" : "") + " \"--app=" + url + "\"";
        }

        /// <summary>Creates the separate folder. Edge would otherwise sign in with the Windows account by itself.</summary>
        public static void Prepare(Browser b, string id)
        {
            if (b.Name == "Chrome") return;
            var dir = Path.Combine(Store.Dir, "Browser", b.Name, id); Directory.CreateDirectory(dir);
            if (b.Name != "Edge") return;
            var prefs = Path.Combine(dir, "Default", "Preferences"); if (File.Exists(prefs)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(prefs));
            File.WriteAllText(prefs, "{\"signin\":{\"allowed\":false,\"allowed_on_next_startup\":false},\"sync\":{\"requested\":false}}");
        }
        /// <summary>The folder with the login of a separate browser window, or "" for any other program.</summary>
        public static string Folder(string args)
        {
            var m = Regex.Match(args ?? "", "\"?\\{data\\}\\\\(Chrome|Browser\\\\[A-Za-z]+)\\\\([A-Za-z0-9]+)\"");
            return m.Success ? m.Groups[1].Value + "\\" + m.Groups[2].Value : "";
        }

        /// <summary>Reads the address bar of a window the user has just dropped on AiDeck. Never looks inside the page.</summary>
        public static void ReadAddress(IntPtr h, Action<string> done)
        {
            var t = new Thread(() =>
            {
                string url = null; var end = DateTime.Now.AddSeconds(3);
                try { while (url == null && DateTime.Now < end) { url = Address(h, end); if (url == null) Thread.Sleep(250); } }
                catch (Exception e) { Program.Note("读地址栏: " + e.GetType().Name); }
                done(url);
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.MTA); t.Start();
        }
        static string Address(IntPtr h, DateTime end)
        {
            var asm = Assembly.Load("UIAutomationClient, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
            var element = asm.GetType("System.Windows.Automation.AutomationElement");
            dynamic walker = asm.GetType("System.Windows.Automation.TreeWalker").GetField("ControlViewWalker").GetValue(null);
            dynamic value = asm.GetType("System.Windows.Automation.ValuePattern").GetField("Pattern").GetValue(null);
            var q = new Queue<object>(); q.Enqueue(element.GetMethod("FromHandle").Invoke(null, new object[] { h })); int n = 0;
            while (q.Count > 0 && n++ < 600 && DateTime.Now < end)
            {
                dynamic e = q.Dequeue(); string kind;
                try { kind = e.Current.ControlType.ProgrammaticName; } catch (Exception) { continue; }
                if (kind == "ControlType.Document") continue;          // 网页内容不看
                if (kind == "ControlType.Edit" || kind == "ControlType.ComboBox")
                {
                    string v = null; try { v = e.GetCurrentPattern(value).Current.Value; } catch (Exception) { }
                    var u = FromBar(v); if (u != null) return u;
                }
                try { for (dynamic c = walker.GetFirstChild(e); c != null; c = walker.GetNextSibling(c)) q.Enqueue(c); } catch (Exception) { }
            }
            return null;
        }
        /// <summary>The page address in what an address bar shows, or null for a search or an empty bar.</summary>
        public static string FromBar(string s)
        {
            var u = Store.CleanUrl(s); if (u == null) return null;
            var host = new Uri(u).Host; int dot = host.LastIndexOf('.');
            return dot > 0 && dot < host.Length - 1 && !(s.Contains("@") && !s.Contains("/")) ? u : null;
        }
    }
}
