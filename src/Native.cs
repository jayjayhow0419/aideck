using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace AiDeck
{
    /// <summary>Win32 calls. Windows are only moved, never re-parented or injected into.</summary>
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public Rectangle ToRect() => Rectangle.FromLTRB(L, T, R, B); }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID; public IntPtr heap; public uint module, threads, parent; public int pri; public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe;
        }
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc cb, uint pid, uint tid, uint flags);
        [StructLayout(LayoutKind.Sequential)] struct FlashInfo { public uint Size; public IntPtr Hwnd; public uint Flags, Count, Timeout; }
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FlashInfo f);
        /// <summary>Flashes the taskbar button; it stays lit until the window comes to the front.</summary>
        public static void Flash(IntPtr h) { var f = new FlashInfo { Size = (uint)Marshal.SizeOf(typeof(FlashInfo)), Hwnd = h, Flags = 2 | 12, Count = 3 }; FlashWindowEx(ref f); }
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        public static void Close(IntPtr h) => PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetLong(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] public static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetInt(IntPtr h, int a, out int r, int n);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int n, StringBuilder s);
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint f, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref PROCESSENTRY32 e);

        public const uint EV_FOREGROUND = 0x0003, EV_MOVE_START = 0x000A, EV_MOVE_END = 0x000B;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20, SWP_NOSENDCHANGING = 0x400, SWP_ASYNC = 0x4000;
        public const int SW_HIDE = 0, SW_SHOWNOACTIVATE = 4, SW_SHOWNA = 8;
        const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        const long WS_CAPTION = 0xC00000, WS_THICKFRAME = 0x40000;

        static readonly HashSet<string> ShellClasses = new HashSet<string> { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow" };

        public static string Title(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        public static string ClassOf(IntPtr h) { var s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
        public static Rectangle Rect(IntPtr h) { RECT r; return GetWindowRect(h, out r) ? r.ToRect() : Rectangle.Empty; }
        public static uint Pid(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
        /// <summary>True when h is somewhere above other in the z-order.</summary>
        public static bool IsAbove(IntPtr h, IntPtr other)
        {
            for (int i = 0; i < 3000 && (other = GetWindow(other, 3)) != IntPtr.Zero; i++) if (other == h) return true;
            return false;
        }
        /// <summary>How the docked windows and our form lie on top of each other right now.</summary>
        public static void Order(HashSet<IntPtr> docked, IntPtr form, out bool tidy, out bool front, out IntPtr lowest)
        {
            tidy = true; front = true; lowest = IntPtr.Zero; int seen = 0; bool formSeen = false; uint me = (uint)Process.GetCurrentProcess().Id; var area = Rect(form);
            var h = GetWindow(form, 0);
            for (int i = 0; i < 3000 && h != IntPtr.Zero; i++, h = GetWindow(h, 2))
            {
                if (h == form) { formSeen = true; if (seen < docked.Count) tidy = false; if (seen == docked.Count) return; continue; }
                if (docked.Contains(h)) { seen++; lowest = h; if (formSeen && seen == docked.Count) return; continue; }
                if (formSeen || !IsWindowVisible(h) || IsIconic(h) || (GetLong(h, GWL_EXSTYLE).ToInt64() & 0x8) != 0 || Pid(h) == me || Cloaked(h)) continue;
                var o = GetWindow(h, 4); if (o != IntPtr.Zero && docked.Contains(o)) continue;       // a docked program's own dialog
                if (!Rect(h).IntersectsWith(area)) continue;
                if (seen == 0) front = false; else tidy = false;                                     // somebody else's window in front or in between
            }
        }
        /// <summary>Directly above the form, below everything that is in front of it.</summary>
        public static void SlipAbove(IntPtr h, IntPtr form) { var up = GetWindow(form, 3); if (up != h) SetWindowPos(h, up, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); }
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        /// <summary>To the top of the normal windows, wherever it is now.</summary>
        public static void ToTop(IntPtr h)
        {
            if (IsHungAppWindow(h)) return; Raised++;
            const uint f = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE; bool top = (GetLong(h, GWL_EXSTYLE).ToInt64() & 8) != 0;
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, f); if (!top) SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, f);
        }

        /// <summary>
        /// Puts another program's window at the top of the normal windows without activating it. Windows silently ignores
        /// a plain HWND_TOP for a background program, so it goes through "topmost" for an instant.
        /// </summary>
        public static void RaiseAbove(IntPtr h, IntPtr form)
        {
            if (IsAbove(h, form)) return; Raised++;
            const uint f = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE;
            bool top = (GetLong(h, GWL_EXSTYLE).ToInt64() & 8) != 0;
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, f);
            if (!top) SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, f);
            if (!IsAbove(h, form)) SetWindowPos(form, h, 0, 0, 0, 0, f);     // last resort: step behind it ourselves
        }
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();

        public static bool Cloaked(IntPtr h) { int v; return DwmGetInt(h, 14, out v, 4) == 0 && v != 0; }

        /// <summary>The part of the window people can see: Windows adds invisible resize borders around it.</summary>
        public static Rectangle VisibleRect(IntPtr h)
        {
            RECT r;
            if (DwmGetWindowAttribute(h, 9, out r, 16) == 0 && r.R > r.L) return r.ToRect();
            return Rect(h);
        }

        public static bool IsAppWindow(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindow(h) || !IsWindowVisible(h) || GetAncestor(h, 2) != h) return false;
            if (GetWindow(h, 4) != IntPtr.Zero) return false;                         // owned dialog
            if ((GetLong(h, GWL_EXSTYLE).ToInt64() & 0x80) != 0 || Cloaked(h)) return false; // tool window
            if (ShellClasses.Contains(ClassOf(h)) || Pid(h) == (uint)Process.GetCurrentProcess().Id) return false;
            return Title(h).Length > 0;
        }

        public static List<IntPtr> AppWindows()
        {
            var l = new List<IntPtr>();
            EnumWindows((h, _) => { if (IsAppWindow(h)) l.Add(h); return true; }, IntPtr.Zero);
            return l;
        }

        /// <summary>First visible window below h that covers p.</summary>
        public static IntPtr NextWindowAt(IntPtr h, Point p)
        {
            for (int i = 0; i < 2000 && (h = GetWindow(h, 2)) != IntPtr.Zero; i++)
                if (IsWindowVisible(h) && !IsIconic(h) && !Cloaked(h) && (GetLong(h, GWL_EXSTYLE).ToInt64() & 0x20) == 0 && VisibleRect(h).Contains(p)) return h;
            return IntPtr.Zero;
        }

        public static string ExePath(uint pid)
        {
            var h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return "";
            try { int n = 1024; var s = new StringBuilder(n); return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; }
            finally { CloseHandle(h); }
        }

        /// <summary>Store-style (MSIX) apps must be started by this id: their exe path changes with every update.</summary>
        public static string AppId(uint pid)
        {
            var h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return "";
            try { int n = 512; var s = new StringBuilder(n); return GetApplicationUserModelId(h, ref n, s) == 0 ? s.ToString() : ""; }
            catch (EntryPointNotFoundException) { return ""; }
            finally { CloseHandle(h); }
        }

        public static bool IsDescendant(uint pid, uint root)
        {
            if (pid == root) return true;
            var parents = new Dictionary<uint, uint>();
            var snap = CreateToolhelp32Snapshot(2, 0);
            if (snap == new IntPtr(-1)) return false;
            try
            {
                var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                for (bool ok = Process32FirstW(snap, ref e); ok; ok = Process32NextW(snap, ref e)) parents[e.th32ProcessID] = e.parent;
            }
            finally { CloseHandle(snap); }
            for (int i = 0; i < 20 && parents.TryGetValue(pid, out pid); i++) if (pid == root) return true;
            return false;
        }

        public static long Style(IntPtr h) => GetLong(h, GWL_STYLE).ToInt64();

        public static bool HasSystemCaption(IntPtr h, int minHeight)
        {
            if ((Style(h) & WS_CAPTION) != WS_CAPTION) return false;
            RECT c; var p = new POINT();
            if (!GetClientRect(h, out c) || !ClientToScreen(h, ref p)) return false;
            return p.Y - VisibleRect(h).Top >= minHeight;   // apps that draw their own title bar have ~0 here
        }

        public static void StripCaption(IntPtr h) => SetStyle(h, Style(h) & ~(WS_CAPTION | WS_THICKFRAME));
        public static void SetStyle(IntPtr h, long style)
        {
            SetLong(h, GWL_STYLE, new IntPtr(style));
            SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList { [PreserveSig] int HrInit(); [PreserveSig] int AddTab(IntPtr h); [PreserveSig] int DeleteTab(IntPtr h); }
        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarList { }
        public static int Raised, Fitted;   // shown in the menu, to find out what causes flicker
        static ITaskbarList bar;
        /// <summary>Shows or hides the window's button on the taskbar. The window itself is not touched.</summary>
        public static void TaskbarButton(IntPtr h, bool show)
        {
            try { if (bar == null) { bar = (ITaskbarList)new TaskbarList(); bar.HrInit(); } if (show) bar.AddTab(h); else bar.DeleteTab(h); }
            catch (COMException) { bar = null; } catch (InvalidCastException) { bar = null; }
        }

        /// <summary>How far the real window reaches beyond its visible edges.</summary>
        public static Rectangle Outer(IntPtr h, Rectangle target)
        {
            Rectangle w = Rect(h), v = VisibleRect(h);
            return Rectangle.FromLTRB(target.Left - (v.Left - w.Left), target.Top - (v.Top - w.Top), target.Right + (w.Right - v.Right), target.Bottom + (w.Bottom - v.Bottom));
        }
        public static void Park(IntPtr h, int x, int y) => SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNC);
        /// <summary>Moves without waiting for the other program, for smooth dragging.</summary>
        public static void MoveFast(IntPtr h, Rectangle r, bool small) => SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNC | (small ? SWP_NOSENDCHANGING : 0));

        /// <summary>Moves h so that its visible part fills target. False when Windows refuses (app runs as administrator).</summary>
        public static bool Fit(IntPtr h, Rectangle target, ref bool small)
        {
            var want = Outer(h, target);
            if (Rect(h) == want) return true;
            const uint f = SWP_NOZORDER | SWP_NOACTIVATE;
            if (!SetWindowPos(h, IntPtr.Zero, want.X, want.Y, want.Width, want.Height, small ? f | SWP_NOSENDCHANGING : f)) return false;
            var got = Rect(h);
            if (!small && (small = got.Width > want.Width || got.Height > want.Height))   // app enforces a minimum size: remember, so it never jumps again
                SetWindowPos(h, IntPtr.Zero, want.X, want.Y, want.Width, want.Height, f | SWP_NOSENDCHANGING);
            return true;
        }

        public static void ThemeTitleBar(IntPtr h, bool dark, Color c)
        {
            try
            {
                int on = dark ? 1 : 0, rgb = c.R | c.G << 8 | c.B << 16;
                DwmSetWindowAttribute(h, 20, ref on, 4);
                DwmSetWindowAttribute(h, 35, ref rgb, 4);
                SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            }
            catch (DllNotFoundException) { }
        }
    }
}
