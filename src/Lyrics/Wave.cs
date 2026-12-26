// Lastwave Lyrics (clashgram.org): has word times for many songs that lrc.red only has line by line.
// Its terms ask for a User-Agent that names the app, a link where its lyrics are used, and a pause when it answers 429.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MusikiLyrics
{
    public class WaveLyrics { public string Lrc, ByLine, Artist, Title; public bool HasWords; public double Diff; }

    public static class Lastwave
    {
        static DateTime quietUntil;

        // Answered is false if the service could not be asked; then it is worth trying again another day.
        public static async Task<KeyValuePair<bool, WaveLyrics>> FindAsync(HttpClient http, string artist, string title, double duration)
        {
            var none = new KeyValuePair<bool, WaveLyrics>(false, null);
            if (artist.Length == 0 || title.Length == 0 || DateTime.UtcNow < quietUntil) return none;
            try
            {
                string url = "https://clashgram.org/v1/lyrics?title=" + Uri.EscapeDataString(title) + "&artist=" + Uri.EscapeDataString(artist)
                    + (duration > 0 ? "&tolerance=3&duration=" + Math.Round(duration).ToString(CultureInfo.InvariantCulture) : "");
                using (HttpResponseMessage resp = await http.GetAsync(url))
                {
                    int code = (int)resp.StatusCode;
                    if (code == 404) return new KeyValuePair<bool, WaveLyrics>(true, null);
                    if (code == 429 || code >= 500)
                    {
                        var after = resp.Headers.RetryAfter;
                        double wait = after != null && after.Delta.HasValue ? after.Delta.Value.TotalSeconds : 60;
                        quietUntil = DateTime.UtcNow.AddSeconds(Math.Max(5, Math.Min(3600, wait)));
                    }
                    if (!resp.IsSuccessStatusCode) return none;
                    return new KeyValuePair<bool, WaveLyrics>(true, Read(await resp.Content.ReadAsStringAsync(), duration));
                }
            }
            catch (HttpRequestException) { return none; }
            catch (OperationCanceledException) { return none; }
            catch (ArgumentException) { return none; } // not JSON
            catch (InvalidOperationException) { return none; }
        }

        static string Str(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }
        static double Ms(Dictionary<string, object> d, string key)
        {
            double v;
            return double.TryParse(Str(d, key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v / 1000 : -1;
        }
        static string Safe(string s) { return s.Replace("<", "").Replace(">", "").Replace("[", "").Replace("]", "").Replace("\n", " ").Replace("\r", ""); }
        static List<Dictionary<string, object>> List(Dictionary<string, object> d, string key)
        {
            object v;
            var all = d.TryGetValue(key, out v) ? v as IEnumerable : null;
            return all == null ? new List<Dictionary<string, object>>() : all.OfType<Dictionary<string, object>>().ToList();
        }

        public static WaveLyrics Read(string json, double duration)
        {
            var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as Dictionary<string, object>;
            if (d == null) return null;
            var lines = List(d, "lines").Where(l => Str(l, "isBg") != "True" && Ms(l, "start") >= 0 && Str(l, "text").Trim().Length > 0).OrderBy(l => Ms(l, "start")).ToList();
            if (lines.Count == 0) return null;
            var full = new StringBuilder(); var plain = new StringBuilder();
            int timed = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                double start = Ms(lines[i], "start"), next = i + 1 < lines.Count ? Ms(lines[i + 1], "start") : double.MaxValue;
                string stamp = "[" + LyricsService.Clock(start) + "]", text = Safe(Str(lines[i], "text")).Trim();
                plain.Append(stamp).Append(text).Append('\n');
                string words = Words(List(lines[i], "words"), text, next);
                if (words != null) timed++;
                full.Append(stamp).Append(words ?? text).Append('\n');
            }
            double length = Ms(d, "durationMs");
            bool good = timed >= 0.5 * lines.Count; // some songs are called word by word although whole lines are one word
            return new WaveLyrics { Lrc = good ? full.ToString() : plain.ToString(), ByLine = plain.ToString(), HasWords = good, Artist = Str(d, "artist"), Title = Str(d, "title"), Diff = duration > 0 && length > 0 ? Math.Abs(length - duration) : 0 };
        }

        // The words of a line with their times; null if they are missing or make no sense.
        static string Words(List<Dictionary<string, object>> parts, string text, double next)
        {
            // Where pieces carry their own spaces, two without one between them are syllables of the same word.
            bool spaced = parts.Any(p => Str(p, "text").Trim().Length > 0 && Str(p, "text").Trim().Length < Str(p, "text").Length), open = false;
            var words = new List<LyricLine>();
            foreach (var p in parts)
            {
                string s = Safe(Str(p, "text"));
                if (s.Trim().Length == 0) { open = false; continue; }
                double at = Ms(p, "start"), end = Ms(p, "end");
                if (at < 0) return null;
                if (open && spaced && !char.IsWhiteSpace(s[0]) && !LyricsService.Glued(words[words.Count - 1].Text, s.Trim()))
                {
                    words[words.Count - 1].Text += s.Trim();
                    words[words.Count - 1].End = end;
                }
                else
                {
                    if (words.Count > 0 && at < words[words.Count - 1].Time) return null;
                    words.Add(new LyricLine { Time = at, End = end, Text = s.Trim() });
                }
                open = !char.IsWhiteSpace(s[s.Length - 1]);
            }
            int expected = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (words.Count == 0 || words.Count == 1 && expected > 1 || words[words.Count - 1].Time >= next) return null;
            if (words.Count > 2 && words[words.Count - 1].Time - words[0].Time < 0.05) return null; // all at the same moment
            var sb = new StringBuilder();
            foreach (LyricLine w in words) sb.Append('<').Append(LyricsService.Clock(w.Time)).Append('>').Append(w.Text).Append(' ');
            LyricLine last = words[words.Count - 1];
            if (last.End > last.Time) sb.Append('<').Append(LyricsService.Clock(last.End)).Append('>');
            return sb.ToString();
        }
    }
}