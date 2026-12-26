// Removing the app: deletes what it left on the computer, then shows the program's own folder.
// That folder is left to the user, because it may have been extracted into a place that holds other files.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace MusikiLyrics
{
    static class Remover
    {
        public static bool Wanted; // set by the settings screen; the work is done after everything has closed

        public static void Run()
        {
            try { AutoStart.Set(false); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            string folder = Path.GetDirectoryName(SongClock.LogPath);
            bool gone = false;
            for (int i = 0; i < 5 && !(gone = Clear(folder)); i++) Thread.Sleep(100); // a song search may still be saving
            try
            {
                if (!gone) Process.Start("explorer.exe", "\"" + folder + "\""); // something is left: let the user see it
                Process.Start("explorer.exe", "/select,\"" + Assembly.GetExecutingAssembly().Location + "\"");
            }
            catch (System.ComponentModel.Win32Exception) { }
        }

        // Deletes only the files the app writes; a folder goes only if nothing else is in it. True if the folder is gone.
        public static bool Clear(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return true;
                string cache = Path.Combine(folder, "cache");
                if (Directory.Exists(cache))
                {
                    Delete(cache, "*.txt*");
                    if (Directory.GetFileSystemEntries(cache).Length == 0) Directory.Delete(cache);
                }
                foreach (string name in new[] { "ayarlar.txt", "ritim.txt", "zaman.log", "hata.log" }) Delete(folder, name + "*");
                if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return !Directory.Exists(folder);
        }

        static void Delete(string folder, string pattern)
        {
            foreach (string path in Directory.GetFiles(folder, pattern))
            {
                try { File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
