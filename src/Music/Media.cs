// Reads the playing song of music apps from the Windows media sessions.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;

namespace MusikiLyrics
{
    public class NowPlaying
    {
        public string Artist = "", Title = "", Album = "", Source = ""; // Source: the app that is playing
        public double Duration;
        public bool Playing;
        public string Key { get { return Artist + "\n" + Title; } }
    }

    public class MediaWatcher
    {
        GlobalSystemMediaTransportControlsSessionManager manager;

        readonly SongClock clock = new SongClock();

        public double Position { get { return clock.At(Pace.UtcNow); } }

        // Parts looked for in the id Windows gives an app. The two long codes are YouTube Music and Spotify installed from a browser.
        static readonly string[] Players = { "spotify", "applemusic", "itunes", "tidal", "deezer", "amazonmusic", "amazon music", "youtube-music", "youtube music", "youtubemusic", "ytmdesktop", "music.youtube", "cinhimbnkkaeohfgghhklpknlkffjgod", "pjibgclleladliembfgfagdaldikeohf",
            "zunemusic", "mediaplayer", "soundcloud", "qobuz", "yandex.music", "yandex.desktop.music", "fizy", "muud", "pandora", "napster", "plexamp", "cider", "vlc", "videolan", "foobar2000", "musicbee", "aimp", "winamp", "mediamonkey", "dopamine", "strawberry", "feishin", "nuclear" };
        static readonly string[] Browsers = { "chrome", "msedge", "microsoftedge", "opera", "firefox", "308046b0af4a39cb", "brave", "vivaldi", "yandex" };

        public const int Unknown = 0, Browser = 1, Player = 2;

        public static int KindOf(string id)
        {
            id = (id ?? "").ToLowerInvariant();
            foreach (string p in Players) if (id.Contains(p)) return Player;
            foreach (string b in Browsers) if (id.Contains(b)) return Browser;
            return Unknown;
        }

        string source; // the app listened to last

        // A playing one comes first; if several play, the one already listened to, then music apps, browsers last.
        List<GlobalSystemMediaTransportControlsSession> Ranked()
        {
            var found = new List<GlobalSystemMediaTransportControlsSession>();
            foreach (var s in manager.GetSessions()) if (KindOf(s.SourceAppUserModelId) != Unknown) found.Add(s);
            return found.OrderByDescending(s => (IsPlaying(s) ? 8 : 0) + (s.SourceAppUserModelId == source ? 4 : 0) + KindOf(s.SourceAppUserModelId)).ToList();
        }

        // Extras that apps add to the title and artist.
        public static void Tidy(NowPlaying np)
        {
            np.Artist = np.Artist.Trim(); np.Title = np.Title.Trim();
            int dash = np.Artist.IndexOf(" \u2014 ", StringComparison.Ordinal);
            if (np.Source.ToLowerInvariant().Contains("applemusic") && dash > 0) // Apple Music: "Artist — Album"
            {
                if (np.Album.Length == 0) np.Album = np.Artist.Substring(dash + 3).Trim();
                np.Artist = np.Artist.Substring(0, dash).Trim();
            }
            if (np.Artist.EndsWith(" - Topic", StringComparison.Ordinal)) np.Artist = np.Artist.Substring(0, np.Artist.Length - 8); // YouTube's artist channels
        }

        static async Task<T> Wait<T>(IAsyncOperation<T> op)
        {
            var info = (IAsyncInfo)op;
            DateTime until = DateTime.UtcNow.AddSeconds(4);
            while (info.Status == AsyncStatus.Started)
            {
                if (DateTime.UtcNow > until) throw new TimeoutException(); // an answer that never comes must not stop the app from following the music
                await Task.Delay(15);
            }
            return op.GetResults();
        }

        static bool IsPlaying(GlobalSystemMediaTransportControlsSession s)
        {
            var info = s.GetPlaybackInfo();
            return info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }

        // The connection breaks when Windows restarts its media service, for example after sleep; the next poll makes a new one.
        public void Reconnect() { manager = null; }

        public async Task<NowPlaying> PollAsync()
        {
            if (manager == null) manager = await Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());

            foreach (var session in Ranked())
            {
                var props = await Wait(session.TryGetMediaPropertiesAsync());
                if (props == null || string.IsNullOrWhiteSpace(props.Title)) continue;
                // In a browser, music sites also report an album name; ordinary videos do not, and neither do clips on YouTube Music.
                if (KindOf(session.SourceAppUserModelId) == Browser && string.IsNullOrWhiteSpace(props.AlbumTitle) && !await Task.Run(() => Page.IsSong(props.Title, props.Artist))) continue;
                return Read(session, props);
            }
            clock.Stop();
            return null;
        }

        NowPlaying Read(GlobalSystemMediaTransportControlsSession session, GlobalSystemMediaTransportControlsSessionMediaProperties props)
        {
            var tl = session.GetTimelineProperties();
            var np = new NowPlaying
            {
                Artist = props.Artist ?? "",
                Title = props.Title,
                Album = props.AlbumTitle ?? "",
                Source = source = session.SourceAppUserModelId,
                Playing = IsPlaying(session),
                Duration = Math.Max(0, (tl.EndTime - tl.StartTime).TotalSeconds)
            };
            Tidy(np);
            double? rate = session.GetPlaybackInfo().PlaybackRate;
            clock.Update(np.Source + "\n" + np.Key, tl.Position.TotalSeconds, tl.LastUpdatedTime.UtcDateTime, np.Duration, np.Playing,
                rate.HasValue && rate.Value > 0 ? rate.Value : 1, Pace.UtcNow);
            if (!clock.Fresh) np.Duration = 0; // the duration still belongs to the previous song
            return np;
        }
    }
}
