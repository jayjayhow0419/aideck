using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace AiDeck
{
    public class Item
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 12);
        public string Kind = "web";           // web | app
        public string Name = "", Cat = "web";
        public string Url = "", LastUrl = "";
        public string Exe = "", Args = "", Dir = "", AppId = "";
        public bool KeepCaption;
        public bool QuotaSignedIn;              // the person signed in to see this program's allowance
        public string QuotaId = "";             // whose sign-in is used for that, "" = its own
        public long LastHwnd, LastPid;         // window used last time, to find it again
        public int Tint;                      // colour of its title bar, 1… ; 0 = none chosen yet
        public int Zoom;                      // percent, 0 = follow the tile's width
        public bool IsWeb => Kind == "web";
    }
    public class Category { public string Id = "", Name = "", Color = ""; }
    /// <summary>A desktop window we changed, so that it can be put back even after a crash.</summary>
    /// <summary>The way to a site's usage page, as the person showed it.</summary>
    public class Route { public string Url = "", Home = ""; public List<string> Sel = new List<string>(), Text = new List<string>(); }
    public class Docked { public long Hwnd; public long Pid; public string Exe = ""; public long Style; public int X, Y, W, H; }

    public class State
    {
        public List<Item> Items = new List<Item>();
        public List<Item> Released = new List<Item>();   // web accounts taken out; their login is kept for next time
        public List<Item> Programs = new List<Item>();   // desktop programs taken out, so that they come back with their name and the sign-in for the allowance
        public List<Category> Cats = new List<Category>(); public bool OtherAdded;   // "其他" is offered once; whoever deletes it is not given it again
        public Dictionary<string, double[]> Weights = new Dictionary<string, double[]>();
        public Dictionary<string, List<string>> Hides = new Dictionary<string, List<string>>();
        public List<Docked> Docks = new List<Docked>();
        public int X, Y, W, H; public bool Max;
        public Dictionary<string, Route> Routes = new Dictionary<string, Route>();
        public int QuotaMinutes = 5;               // 0 = only when clicked
        public string ShelfDir = ""; public bool ShelfClosed, NoShelfDownloads;   // where files wait, "" = the usual place
        public string SeenVersion = "";            // the version whose news were shown
        public bool NoNewMark, Nudge;              // no red dot for new messages; wake pages every minute
        public bool NoUpdateCheck; public string Lang = "", Theme = "";     // "" = like Windows
        public string View = "all";
        public string MuseAction = "";         // where muse.ai keeps its usage reader; found once, shared by all accounts
    }

    static class Store
    {
        public static string Dir { get; private set; }
        static string FilePath => Path.Combine(Dir, "deck.json");
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 20000000 };

        /// <summary>Personal data never lives in the program folder, so that folder is always safe to share.</summary>
        public static void Init(string appDir, string overrideDir = null)
        {
            var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AiDeck");
            var root = Path.GetPathRoot(appDir) ?? "";
            bool otherDrive = overrideDir == null && root.Length > 0 && !string.Equals(root, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);
            var wanted = overrideDir ?? (otherDrive && File.Exists(Path.Combine(appDir, "Uninstall.exe")) ? Path.Combine(root, "AiDeck-UserData") : local);
            foreach (var d in new[] { wanted, local })
                try
                {
                    Directory.CreateDirectory(d);
                    var probe = Path.Combine(d, ".write"); File.WriteAllText(probe, ""); File.Delete(probe);
                    Dir = d; return;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            throw new IOException("找不到可以保存数据的文件夹");
        }

        public static State Load()
        {
            State s = null;
            if (File.Exists(FilePath))
                try { s = Json.Deserialize<State>(File.ReadAllText(FilePath, Encoding.UTF8)); }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
                { File.Copy(FilePath, FilePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true); }
            return Repair(s ?? new State());
        }

        public static State Repair(State s)
        {
            s.Items = (s.Items ?? new List<Item>()).Where(i => i != null && !string.IsNullOrEmpty(i.Id)).ToList();
            s.Released = (s.Released ?? new List<Item>()).Where(i => i != null && !string.IsNullOrEmpty(i.Id)).ToList();
            s.Programs = (s.Programs ?? new List<Item>()).Where(i => i != null && !string.IsNullOrEmpty(i.Id) && !i.IsWeb).ToList();
            s.Cats = s.Cats ?? new List<Category>();
            s.Weights = s.Weights ?? new Dictionary<string, double[]>();
            s.Hides = s.Hides ?? new Dictionary<string, List<string>>();
            if (!System.Text.RegularExpressions.Regex.IsMatch(s.MuseAction ?? "", "^[0-9a-f]{40,64}$")) s.MuseAction = "";
            s.Routes = s.Routes ?? new Dictionary<string, Route>(); foreach (var k in s.Routes.Where(r => r.Value == null || r.Value.Sel == null || r.Value.Text == null || r.Value.Sel.Count != r.Value.Text.Count).Select(r => r.Key).ToList()) s.Routes.Remove(k);
            if (s.QuotaMinutes < 0 || s.QuotaMinutes > 1440) s.QuotaMinutes = 5; else if (s.QuotaMinutes > 0 && s.QuotaMinutes < 5) s.QuotaMinutes = 5;
            s.Docks = s.Docks ?? new List<Docked>();
            if (s.Cats.Count == 0)
            {
                s.Cats.Add(new Category { Id = "web", Name = "网页 AI", Color = "#7C8CFF" });
                s.Cats.Add(new Category { Id = "app", Name = "桌面软件", Color = "#3FB68B" });
                s.Cats.Add(new Category { Id = "code", Name = "编程", Color = "#E59A4C" });
            }
            if (!s.OtherAdded)
            {
                s.OtherAdded = true; if (s.Cats.All(c => c.Id != "other" && c.Name != "其他")) s.Cats.Add(new Category { Id = "other", Name = "其他", Color = "#8A93A6" });
                foreach (var i in s.Items) if (Folders.Is(i) && i.Cat == "app") i.Cat = OtherCat(s);
            }
            foreach (var i in s.Items) if (s.Cats.All(c => c.Id != i.Cat)) i.Cat = s.Cats[0].Id;
            if (s.View != "all" && s.Cats.All(c => c.Id != s.View)) s.View = "all";
            return s;
        }

        /// <summary>The group for what is neither AI nor for programming, or null when it was deleted.</summary>
        public static string OtherCat(State s) => (s.Cats.FirstOrDefault(c => c.Id == "other") ?? s.Cats.FirstOrDefault(c => c.Name == "其他"))?.Id;

        /// <summary>The same program, started the same way. A console or browser window only counts with its own command.</summary>
        public static bool SameProgram(Item a, Item b)
        {
            if (a.IsWeb || b.IsWeb || a.Args != b.Args) return false; if (a.AppId != "" && a.AppId == b.AppId) return true;
            string x = Path.GetFileName(a.Exe), y = Path.GetFileName(b.Exe); return x != "" && string.Equals(x, y, StringComparison.OrdinalIgnoreCase) && (a.Args != "" || !AppTile.IsConsole(a.Exe));
        }
        /// <summary>Remembers a program that is taken out: the last one of a kind wins, unless only the older one is signed in.</summary>
        public static void Remember(State s, Item i)
        {
            if (i.IsWeb) return; var old = s.Programs.FirstOrDefault(p => p.Id != i.Id && SameProgram(p, i)); if (old != null && old.QuotaSignedIn && !i.QuotaSignedIn) TakeSignIn(i, old);
            s.Programs.RemoveAll(p => p.Id == i.Id || SameProgram(p, i)); s.Programs.Add(i); if (s.Programs.Count > 60) s.Programs.RemoveAt(0);
        }
        /// <summary>The remembered entry for a program that is added again, with its present location, or the new one.</summary>
        public static Item Recall(State s, Item i)
        {
            var old = s.Programs.LastOrDefault(p => SameProgram(p, i)); if (old == null) return i; s.Programs.Remove(old);
            if (i.Exe != "") old.Exe = i.Exe; if (i.AppId != "") old.AppId = i.AppId; if (i.Dir != "") old.Dir = i.Dir; return old;
        }
        public static void TakeSignIn(Item to, Item from) { to.QuotaId = from.QuotaId != "" ? from.QuotaId : from.Id; to.QuotaSignedIn = true; }

        public static void Save(State s)
        {
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, Json.Serialize(s), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
        }

        public static string ToJson(object o) => Json.Serialize(o);
        public static string FromJsonString(string s) { try { return Json.Deserialize<string>(s) ?? ""; } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { return ""; } }
        public static Dictionary<string, object> FromJson(string s) => Json.Deserialize<Dictionary<string, object>>(s);

        /// <summary>Adds https:// when missing; null when it is not a web address.</summary>
        public static string CleanUrl(string s)
        {
            s = (s ?? "").Trim();
            int nl = s.IndexOfAny(new[] { '\r', '\n', '\0' });
            if (nl >= 0) s = s.Substring(0, nl).Trim();
            if (s.Length == 0 || s.Length > 4000 || s.Contains(" ")) return null;
            if (!s.Contains("://")) { if (!s.Contains(".") && !s.StartsWith("localhost")) return null; s = "https://" + s; }
            Uri u;
            return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") && u.Host.Length > 0 ? u.AbsoluteUri : null;
        }

        /// <summary>Page to reopen next time. Query and fragment are dropped: they can hold sign-in codes.</summary>
        public static string Resumable(string current, string home)
        {
            Uri c, h;
            if (!Uri.TryCreate(current, UriKind.Absolute, out c) || !Uri.TryCreate(home, UriKind.Absolute, out h)) return "";
            if (c.Host != h.Host || c.Scheme != h.Scheme) return "";
            var p = c.AbsolutePath.ToLowerInvariant();
            foreach (var bad in new[] { "login", "signin", "sign-in", "oauth", "auth", "logout", "callback" }) if (p.Contains(bad)) return "";
            return c.GetLeftPart(UriPartial.Path);
        }

        /// <summary>
        /// Many programs live in a folder that changes with every update (…\app-1.2.3\x.exe). Returns the exe to start today, or "" when it is gone.
        /// </summary>
        public static string FindExe(string exe)
        {
            if (string.IsNullOrEmpty(exe) || !Path.IsPathRooted(exe)) return exe ?? "";
            var name = Path.GetFileName(exe); var dir = Path.GetDirectoryName(exe) ?? ""; var parent = Path.GetDirectoryName(dir) ?? "";
            var m = System.Text.RegularExpressions.Regex.Match(Path.GetFileName(dir), @"^(app-|v)?\d+(\.\d+)+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success && Directory.Exists(parent))
            {
                var stub = Path.Combine(parent, name); if (File.Exists(stub)) return stub;
                try
                {
                    var newest = Directory.GetDirectories(parent).Select(d => Path.Combine(d, name)).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                    if (newest != null) return newest;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            return File.Exists(exe) ? exe : "";
        }

        public static string Host(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host.ToLowerInvariant() : ""; }
    }
}
