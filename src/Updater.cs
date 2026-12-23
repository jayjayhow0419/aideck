using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AiDeck
{
    /// <summary>
    /// Looks on GitHub for a newer release and installs it over this copy. It only asks for the public "latest release" address;
    /// nothing about this computer or its accounts is sent. In a fork, change Repo.
    /// </summary>
    static class Updater
    {
        public const string Repo = "jayjayhow0419/aideck", Page = "https://github.com/" + Repo + "/releases/latest";
        /// <summary>A copy without the uninstaller came from the zip file and is replaced by hand.</summary>
        public static bool Installed => File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uninstall.exe"));

        static HttpWebRequest Ask(string url) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "AiDeck/" + Program.Version; q.Timeout = q.ReadWriteTimeout = 30000; return q; }

        /// <summary>The version in ".../releases/tag/v1.2.3", or "" for anything else.</summary>
        public static string FromTag(string url) { var m = Regex.Match(url ?? "", @"/releases/tag/v(\d{1,4}\.\d{1,4}\.\d{1,4})$"); return m.Success ? m.Groups[1].Value : ""; }
        public static bool Newer(string found, string mine) { Version a, b; return System.Version.TryParse(found, out a) && System.Version.TryParse(mine, out b) && a > b; }
        /// <summary>The checksum of one file in a SHA256.txt, or "".</summary>
        public static string Sum(string list, string file) { var m = Regex.Match(list ?? "", @"^([0-9a-fA-F]{64})\s+\*?" + Regex.Escape(file) + @"\s*$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.ToLowerInvariant() : ""; }

        /// <summary>The newest published version, "" when there is none.</summary>
        public static Task<string> Latest() => Task.Run(() => { var q = Ask(Page); q.Method = "HEAD"; q.AllowAutoRedirect = false; using (var r = q.GetResponse()) return FromTag(r.Headers["Location"]); });

        /// <summary>Downloads the installer of that version and checks it against the published checksum. Returns where it is.</summary>
        public static Task<string> Download(string version, Action<int> percent) => Task.Run(() =>
        {
            var from = "https://github.com/" + Repo + "/releases/download/v" + version + "/"; string list;
            using (var r = Ask(from + "SHA256.txt").GetResponse()) using (var s = new StreamReader(r.GetResponseStream())) list = s.ReadToEnd();
            var want = Sum(list, "AiDeck-Setup.exe"); if (want == "") throw new InvalidDataException(L.T("发布页缺少校验文件"));
            var dir = Path.Combine(Path.GetTempPath(), "aideck-update"); Directory.CreateDirectory(dir); var file = Path.Combine(dir, "AiDeck-Setup-" + version + ".exe");
            using (var r = Ask(from + "AiDeck-Setup.exe").GetResponse()) using (var i = r.GetResponseStream()) using (var o = File.Create(file))
            {
                var b = new byte[65536]; long n = 0; int k, last = -1; while ((k = i.Read(b, 0, b.Length)) > 0) { o.Write(b, 0, k); n += k; if (n > 200000000) throw new InvalidDataException(L.T("文件大小不对")); if (r.ContentLength > 0) { int p = (int)(100 * n / r.ContentLength); if (p != last) percent(last = p); } }
            }
            string have; using (var h = SHA256.Create()) using (var f = File.OpenRead(file)) have = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            if (have != want) { File.Delete(file); throw new InvalidDataException(L.T("下载的文件校验不通过，没有安装")); }
            return file;
        });
    }
}
