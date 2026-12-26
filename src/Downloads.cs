using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace AiDeck
{
    /// <summary>
    /// Desktop programs save their downloads themselves, usually in the Downloads folder. This notices a new file there that began
    /// while one of the docked AI programs was in use. It looks at names and sizes only.
    /// </summary>
    class AppDownloads : IDisposable
    {
        class Waiting { public string Path; public long Seen = -1; public DateTime Since = DateTime.Now; }
        FileSystemWatcher watch; readonly Func<bool> ours; readonly Action<string> arrived; readonly Dictionary<string, bool> began = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); readonly List<Waiting> waiting = new List<Waiting>();
        public readonly string Dir;
        /// <param name="ours">Whether a docked AI program is in use right now.</param>
        /// <param name="arrived">Called with a finished file.</param>
        public AppDownloads(string dir, Func<bool> ours, Action<string> arrived, System.ComponentModel.ISynchronizeInvoke on)
        {
            Dir = dir; this.ours = ours; this.arrived = arrived;
            try
            {
                watch = new FileSystemWatcher(dir) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.FileName, SynchronizingObject = on };
                watch.Created += (s, e) => Began(e.FullPath); watch.Renamed += (s, e) => Renamed(e.OldFullPath, e.FullPath); watch.EnableRaisingEvents = true;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is PlatformNotSupportedException || e is System.ComponentModel.Win32Exception) { watch?.Dispose(); watch = null; }
        }
        public void Began(string path)
        {
            // 谁在用，只看开始下载的那一刻：下到一半切走，或者浏览器在后台下完，都不会弄错
            bool mine = ours(); if (began.Count > 500) began.Clear(); began[path] = mine; if (mine && !ShelfFiles.IsPartial(path)) Wait(path);
        }
        public void Renamed(string old, string now)
        {
            bool mine; if (!began.TryGetValue(old, out mine)) return; began.Remove(old); began[now] = mine; waiting.RemoveAll(w => Same(w.Path, old)); if (mine && !ShelfFiles.IsPartial(now)) Wait(now);
        }
        void Wait(string path) { if (!waiting.Any(w => Same(w.Path, path))) waiting.Add(new Waiting { Path = path }); }
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        public bool Busy => waiting.Count > 0;
        /// <summary>Looks whether the files that began are complete.</summary>
        public void Look()
        {
            foreach (var w in waiting.ToList())
            {
                if (!File.Exists(w.Path) || Directory.Exists(w.Path)) { if (w.Since < DateTime.Now.AddMinutes(-2)) waiting.Remove(w); continue; }
                if (File.Exists(w.Path + ".crdownload") || File.Exists(w.Path + ".part") || !ShelfFiles.Settled(w.Path, ref w.Seen)) { if (w.Since < DateTime.Now.AddHours(-6)) waiting.Remove(w); continue; }
                waiting.Remove(w); began.Remove(w.Path); arrived(w.Path);
            }
        }
        public void Dispose() { watch?.Dispose(); watch = null; }

        /// <summary>The person's Downloads folder, also when it was moved to another drive.</summary>
        public static string Folder()
        {
            try { var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null) as string; if (!string.IsNullOrEmpty(v)) { v = Environment.ExpandEnvironmentVariables(v); if (Directory.Exists(v)) return v; } }
            catch (Exception e) when (e is System.Security.SecurityException || e is IOException || e is ArgumentException) { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }
}
