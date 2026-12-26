// Current position of the song. The player reports it every few seconds; the time in between is computed here.
using System;
using System.Globalization;
using System.IO;

namespace MusikiLyrics
{
    public static class Disk
    {
        // Writes to a temporary file first: if the computer is switched off meanwhile, the old file stays whole.
        public static void Write(string path, string text)
        {
            string fresh = path + ".new";
            File.WriteAllText(fresh, text);
            if (File.Exists(path)) File.Replace(fresh, path, null); else File.Move(fresh, path);
        }
    }

    public class SongClock
    {
        // slip: how far a correction still has to go. The lyrics run a fifth faster or slower until it is made up for, instead of jumping or halting.
        double anchorPos, rate = 1, lastRaw = -1, slip;
        const double Largest = 0.7, Catch = 0.2;
        DateTime anchorTime = DateTime.UtcNow, lastStamp;
        string key;
        bool playing, autoStarted;

        // Do the duration and position really belong to this song? When the song changes, the title can arrive before the timing.
        public bool Fresh { get; private set; }

        public double At(DateTime now) 
        {
            return anchorPos + (playing ? (now - anchorTime).TotalSeconds * rate : 0) + Left(now);
        }

        double Left(DateTime now)
        {
            return playing ? Math.Sign(slip) * Math.Max(0, Math.Abs(slip) - Math.Max(0, (now - anchorTime).TotalSeconds) * Catch) : slip;
        }

        // Starts counting from now on without losing what is left of the correction.
        void Rebase(DateTime now) { double left = Left(now), pos = At(now) - left; Anchor(pos, now); slip = left; }

        public void Stop() { Rebase(Pace.UtcNow); playing = false; }

        public void Update(string newKey, double raw, DateTime stamp, double duration, bool isPlaying, double newRate, DateTime now)
        {
            bool newSong = newKey != key, reported = raw != lastRaw || stamp != lastStamp;
            double age = (now - stamp).TotalSeconds;
            // Some players report an invalid timestamp; then the reported position is the position right now.
            bool ageOk = isPlaying && age > 0 && age < 7200 && (duration <= 0 || raw + age < duration + 5);
            double told = raw + (ageOk ? age : 0);

            if (newSong)
            {
                autoStarted = key != null && playing;
                // New title but old, advanced timing: left over from the previous song. Assume the song has just started.
                Fresh = key == null || reported || told < 5;
                Anchor(Fresh ? told : 0, now);
            }
            else if (reported)
            {
                if (Fresh) Log(told - At(now), isPlaying);
                Fresh = true;
                double off = At(now) - told;
                Anchor(told, now);
                if (playing && isPlaying && Math.Abs(off) < Largest) slip = off;
            }
            else if (isPlaying != playing || newRate != rate) Rebase(now);

            key = newKey; lastRaw = raw; lastStamp = stamp;
            playing = isPlaying; rate = newRate;
        }

        void Anchor(double pos, DateTime now) { anchorPos = pos; anchorTime = now; slip = 0; }

        // The time Spotify reports can drift when songs change on their own; pausing brings the right one.
        // The difference is kept only on this computer, so that a correction can be made later.
        public static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Musiki-Lyrics", "zaman.log");
        public static bool Logging = true;

        void Log(double jump, bool isPlaying)
        {
            if (!Logging || (Math.Abs(jump) < 0.05 && isPlaying == playing)) return;
            try
            {
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 200000) File.Delete(LogPath);
                File.AppendAllText(LogPath, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss} fark={1:+0.000;-0.000} {2} {3}\n",
                    DateTime.Now, jump, isPlaying == playing ? "bildirim" : isPlaying ? "devam" : "duraklat",
                    autoStarted ? "kendiliginden-gecis" : "ilk-sarki"));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}