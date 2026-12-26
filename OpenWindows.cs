// Is another app open or opening? Listens to window events instead of waiting for a poll.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace MusikiLyrics
{
    public static class OpenWindows
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Box Full, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public int X, Y; }

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo info);
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr instance, IntPtr id);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, EventProc cb, int pid, int thread, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

        static readonly int Own = System.Diagnostics.Process.GetCurrentProcess().Id;
        static readonly IntPtr StartingCursor = LoadCursor(IntPtr.Zero, new IntPtr(32650)); // arrow + spinning ring
        static EventProc callback; // held so that the garbage collector does not take it
        static readonly System.Collections.Generic.List<IntPtr> hooks = new System.Collections.Generic.List<IntPtr>();
        static DateTime comingUntil, busyUntil;
        static HashSet<IntPtr> known; // app windows known to be open
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string name);

        // A window is coming over the text; its opening animation is still running.
        public static bool Coming { get { return DateTime.UtcNow < comingUntil; } }
        // No window is opening, closing or changing.
        public static bool Still { get { return DateTime.UtcNow >= busyUntil && !Coming; } }

        // The window state may have changed. Raised on the thread that called Watch.
        public static event Action Changed;

        // Required on exit: an event arriving while .NET shuts down crashes the app.
        public static void Unwatch()
        {
            foreach (IntPtr h in hooks) UnhookWinEvent(h);
            hooks.Clear();
        }

        public static void Watch()
        {
            if (callback != null) return;
            callback = OnEvent;
            // Coming to the front; minimizing and restoring; destroyed, shown, hidden; cloaked.
            foreach (uint[] range in new[] { new uint[] { 3, 3 }, new uint[] { 0xB, 0xB }, new uint[] { 0x16, 0x17 }, // 0xB: a window was moved or resized
                                             new uint[] { 0x8001, 0x8003 }, new uint[] { 0x8017, 0x8018 } })
                hooks.Add(SetWinEventHook(range[0], range[1], IntPtr.Zero, callback, 0, 0, 2)); // skip our own process
        }

        static void OnEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (h == IntPtr.Zero || obj != 0 || child != 0) return;
            Action a = Changed;
            if (a != null) a();
        }

        static string ClassOf(IntPtr h)
        {
            var s = new StringBuilder(64);
            GetClassName(h, s, 64);
            return s.ToString();
        }

        static bool IsShell(string c)
        {
            return c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd"
                || c == "ForegroundStaging" || c == "XamlExplorerHostIslandWindow" || c == "TopLevelWindowForOverflowXamlIsland";
        }

        public static bool IsApp(IntPtr h)
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return false;
            // The title of a newly opened window arrives late; if it came to the front, its title is not waited for.
            if (GetWindowTextLength(h) == 0 && h != GetForegroundWindow()) return false;

            // Tool and overlay windows such as in-game indicators do not count as apps.
            const int Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x8000000;
            if ((GetWindowLong(h, -20) & (Transparent | ToolWindow | NoActivate)) != 0) return false;

            // Suspended Store apps and other virtual desktops report "visible" but are cloaked.
            int cloaked;
            if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;

            Box r;
            if (!GetWindowRect(h, out r) || r.R - r.L < 100 || r.B - r.T < 60) return false;

            int pid;
            GetWindowThreadProcessId(h, out pid);
            return pid != Own && !IsShell(ClassOf(h));
        }

        // The first app window; IntPtr.Zero if none.
        public static IntPtr First()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsApp(h)) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        // No window yet but on its way: being restored, or just started from the desktop or taskbar.
        static bool Arriving()
        {
            var c = new CursorInfo { Size = Marshal.SizeOf(typeof(CursorInfo)) };
            return GetCursorInfo(ref c) && c.Cursor == StartingCursor && IsShell(ClassOf(GetForegroundWindow()));
        }

        public static bool Busy() { return Arriving() || First() != IntPtr.Zero; }

        // How much of the given area lies outside app windows (0-1). The area and the windows are in physical pixels.
        // inset: the margin of the window outside the text area.
        public static double Seen(IntPtr own, double inset)
        {
            Box me;
            if (!GetWindowRect(own, out me)) return 1;
            int side = (int)inset;
            me.L += side; me.T += side; me.R -= side; me.B -= side;
            // The text is in the middle of the area; the margins do not count.
            double w = me.R - me.L, h = me.B - me.T, left = me.L + w * 0.15, top = me.T + h * 0.25;
            w *= 0.7; h *= 0.5;
            const int Cols = 20, Rows = 6;
            var hit = new bool[Cols * Rows];
            int free = hit.Length;
            DateTime now = DateTime.UtcNow;
            bool first = known == null;
            var open = new HashSet<IntPtr>();
            EnumWindows(delegate(IntPtr win, IntPtr l)
            {
                Box r;
                if (!IsWindowVisible(win) || !GetWindowRect(win, out r)) return true;
                bool over = r.R > left && r.L < left + w && r.B > top && r.T < top + h;
                // A window animation mod (Windhawk) hides the real window and draws a temporary one in its place.
                if (over && (GetWindowLong(win, -20) & 0x88) == 0x88 && GetWindowTextLength(win) == 0) // topmost tool window
                {
                    bool swap = GetProp(win, "windows-animations.SwitchAnimationGhostV1") != IntPtr.Zero;
                    IntPtr real = GetProp(win, "windows-animations.AnimationGhostV1");
                    if (swap || real != IntPtr.Zero) busyUntil = now.AddMilliseconds(120);
                    if (!swap) return true;
                }
                else
                {
                    bool seen = known != null && known.Contains(win);
                    if ((!over && seen && !IsIconic(win)) || !IsApp(win)) { if (!over && seen && !IsIconic(win)) open.Add(win); return true; }
                    open.Add(win);
                    if (!first && !seen) { busyUntil = now.AddMilliseconds(350); if (over) comingUntil = busyUntil; }
                    if (!over) return true;
                }
                Box frame;
                if (DwmGetWindowAttribute(win, 9, out frame, 16) == 0 && frame.R > frame.L) r = frame; // without the invisible borders
                for (int i = 0; i < hit.Length; i++)
                {
                    double x = left + w * (i % Cols + 0.5) / Cols, y = top + h * (i / Cols + 0.5) / Rows;
                    if (hit[i] || x < r.L || x >= r.R || y < r.T || y >= r.B) continue;
                    hit[i] = true;
                    free--;
                }
                return true;
            }, IntPtr.Zero);
            known = open;
            if (Coming && now < busyUntil) comingUntil = busyUntil; // extended as long as the animation window exists
            return free / (double)hit.Length;
        }

        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Box value, int size);

        // Is a window of another app in front? Not the desktop, the taskbar or our own windows.
        public static bool Working { get { IntPtr h = GetForegroundWindow(); return h != IntPtr.Zero && IsApp(h); } }

        // Game or full-screen video: draw nothing on top of it.
        public static bool FullScreen()
        {
            IntPtr h = GetForegroundWindow();
            const int Caption = 0xC00000;
            if (h == IntPtr.Zero || !IsApp(h) || (GetWindowLong(h, -16) & Caption) == Caption) return false;
            Box r;
            var m = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            return GetWindowRect(h, out r) && GetMonitorInfo(MonitorFromWindow(h, 2), ref m)
                && r.L <= m.Full.L && r.T <= m.Full.T && r.R >= m.Full.R && r.B >= m.Full.B;
        }
    }
}
