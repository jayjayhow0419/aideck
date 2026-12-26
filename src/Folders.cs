using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AiDeck
{
    /// <summary>Folder windows of the Windows Explorer: which folder one shows, and how to open it again.</summary>
    static class Folders
    {
        public const string Exe = "explorer.exe";
        public static bool Is(Item i) => !i.IsWeb && i.AppId == "" && string.Equals(NameOf(i.Exe), Exe, StringComparison.OrdinalIgnoreCase);
        static string NameOf(string path) => (path ?? "").Substring((path ?? "").LastIndexOfAny(new[] { '\\', '/' }) + 1);

        /// <summary>The start command for a folder: a path, or a place such as "This PC" by its shell name.</summary>
        public static string Args(string place) => place.StartsWith("::") ? "shell:" + place : place.Length <= 3 ? place : "\"" + place.TrimEnd('\\') + "\"";   // no quote after a backslash: it would not end there
        public static string Place(string args) { var a = (args ?? "").Trim(); if (a.StartsWith("shell:::")) return a.Substring(6); return a.Trim('"'); }
        public static bool Missing(string args) { var p = Place(args); return p != "" && !p.StartsWith("::") && !Directory.Exists(p); }
        /// <summary>"F:\Music\New" → "New", "F:\" → "F:"</summary>
        public static string Title(string place) { var p = place.TrimEnd('\\'); return NameOf(p) == "" ? place : NameOf(p); }
        public static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>The folder that a window shows now, or null. With several tabs it is the one whose name is in the title bar.</summary>
        public static string Of(IntPtr h, out string name)
        {
            name = ""; string place = null;
            try
            {
                var title = Native.Title(h); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic all = shell.Windows(); int n = all.Count;
                for (int i = 0; i < n; i++)
                {
                    dynamic w = all.Item(i); if (w == null || Convert.ToInt64(w.HWND) != h.ToInt64()) continue;
                    string p = w.Document.Folder.Self.Path, t = w.LocationName; if (string.IsNullOrEmpty(p)) continue;
                    bool front = !string.IsNullOrEmpty(t) && title.StartsWith(t, StringComparison.OrdinalIgnoreCase) || title.StartsWith(p, StringComparison.OrdinalIgnoreCase);
                    if (place == null || front) { place = p; name = p.StartsWith("::") ? t ?? "" : Title(p); } if (front) break;
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException || e is ArgumentNullException || e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || e is FormatException || e is UnauthorizedAccessException) { }
            return place;
        }
    }
}
