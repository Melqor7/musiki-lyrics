// Is the browser playing a song or an ordinary video? Clips and uploads on YouTube Music come without an album name, like any
// video, so the titles of the browser's windows are looked at. They are only compared here; they are never saved or sent.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MusikiLyrics
{
    public static class Page
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);

        static bool music; // the browser was last seen playing from YouTube Music

        static string asked;    // the title looked at last
        static DateTime again;

        // Called from a background thread, one call at a time.
        public static bool IsSong(string title, string artist)
        {
            if (Regex.IsMatch(artist ?? "", " - Topic$|VEVO$")) return true; // YouTube's own channels for songs
            // Looking at the windows takes a while, so the answer is kept for two seconds.
            if (title == asked && DateTime.UtcNow < again) return music;
            asked = title; again = DateTime.UtcNow.AddSeconds(2);
            return music = Judge(title, Titles(), music);
        }

        // before: the last answer; it holds while the page is in a background tab, where its title cannot be seen.
        public static bool Judge(string title, List<string> windows, bool before)
        {
            bool page = false, video = false;
            foreach (string w in windows)
            {
                string s = Regex.Replace(w, "^(\\(\\d+\\)|\u25B6|\\s)+", "");
                if (Regex.IsMatch(s, "YouTube Music(?!.* - YouTube\\b)")) { page = true; continue; }
                if (s.StartsWith(title.Trim(), StringComparison.OrdinalIgnoreCase)) return false; // this very title is open on another page
                if (Regex.IsMatch(s, " - YouTube\\b")) video = true;
            }
            return page || before && !video;
        }

        static List<string> Titles()
        {
            var found = new List<string>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                var s = new StringBuilder(400);
                GetClassName(h, s, s.Capacity);
                string kind = s.ToString();
                if (!kind.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal) && kind != "MozillaWindowClass") return true;
                if (GetWindowText(h, s, s.Capacity) == 0 || !OfBrowser(h)) return true;
                found.Add(s.ToString());
                return true;
            }, IntPtr.Zero);
            return found;
        }

        // Many other programs are built on Chromium and have the same kind of window.
        static bool OfBrowser(IntPtr h)
        {
            int pid;
            GetWindowThreadProcessId(h, out pid);
            try { using (Process p = Process.GetProcessById(pid)) return Regex.IsMatch(p.ProcessName, "chrome|msedge|opera|firefox|brave|vivaldi|^browser$", RegexOptions.IgnoreCase); }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }
    }
}