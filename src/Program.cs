using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AiDeck
{
    static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        public const string Version = "0.6.4";
        public static readonly int ShowMessage = RegisterWindowMessage("AiDeck.Show.1"), QuitMessage = RegisterWindowMessage("AiDeck.Quit.1");

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--quit") { PostMessage(new IntPtr(0xFFFF), QuitMessage, IntPtr.Zero, IntPtr.Zero); return; }
            string data = null;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--data") data = Path.GetFullPath(args[i + 1]);
            bool first;
            using (var one = new Mutex(true, "AiDeck.Single." + Environment.UserName, out first))
            {
                if (!first && data == null) { PostMessage(new IntPtr(0xFFFF), ShowMessage, IntPtr.Zero, IntPtr.Zero); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Theme.Load();
                MainForm form = null;
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log(e.ExceptionObject as Exception); form?.ReturnWindows(); };
                Store.Init(AppDomain.CurrentDomain.BaseDirectory, data);
                form = new MainForm();
                Application.Run(form);
            }
        }
        public static void Note(string s) => Log(new Exception(s));
        static void Log(Exception e)
        {
            try { var f = Path.Combine(Store.Dir ?? Path.GetTempPath(), "error.log"); if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f); File.AppendAllText(f, DateTime.Now + " " + Version + "\r\n" + e + "\r\n\r\n"); }
            catch (IOException) { }
        }
    }
}
