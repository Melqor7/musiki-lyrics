// Lyrics search (lrc.red first, then LRCLIB and Lastwave together), matching, LRC parsing and the disk cache.
// Note: the compiler built into Windows supports C# 5; $"" and ?. are not used.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MusikiLyrics
{
    public class LyricLine
    {
        public bool Guess;       // a single word whose time is only estimated
        public double Time;
        public double End; // the moment singing ends; 0 if unknown
        public string Text;
        public List<LyricLine> Words; // real word times; null if the source has none
        public int Line;     // index of the line the word is in
        public string Full; // in word mode, the line the word is in
    }

    public class LyricsResult
    {
        public bool Synced;
        public string Raw = "";
        public double Duration;  // the duration it was searched for
        public bool Loose;       // no recording with a matching duration was found; timing may drift
        public bool Dated;       // read from the cache a while ago; worth searching again
        public bool Asked;       // every source that may have word times has answered
        public bool Checked;     // word times were compared with the other source
        public double Offset; // seconds; a positive value moves the lyrics earlier
        public List<LyricLine> Lines = new List<LyricLine>();
    }

    public static class LyricsService
    {
        static readonly HttpClient Http = CreateClient();

        static readonly string CacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Musiki-Lyrics", "cache");

        static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient();
            c.Timeout = TimeSpan.FromSeconds(20);
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Musiki-Lyrics/1.1.4 (https://github.com/Melqor7/musiki-lyrics)");
            return c;
        }

        // ---- Cleaning text ----

        const string Noise = "official|video|audio|lyric|klip|clip|visuali[sz]er|remaster|sözleri|explicit|\\bhd\\b|\\bhq\\b|\\b4k\\b|\\bmv\\b|\\bm/v\\b|\\bfeat|\\bft\\b";

        public static string CleanTitle(string s)
        {
            s = s ?? "";
            s = Regex.Replace(s, "[\\(\\[][^\\)\\]]*(" + Noise + ")[^\\)\\]]*[\\)\\]]", " ",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            s = Regex.Replace(s, "\\s\\|.*$", " ");
            s = Regex.Replace(s, "\\s+(official\\s+(music\\s+|lyrics?\\s+)?(video|audio|clip)|lyrics?\\s+video|resmi\\s+klip)\\s*$", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            s = s.Replace('–', '-').Replace('—', '-');
            return Regex.Replace(s, "\\s+", " ").Trim(' ', '-');
        }

        public static string CleanArtist(string s)
        {
            s = Regex.Replace(s ?? "", "\\s*-\\s*Topic$|VEVO$", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return s.Trim();
        }

        // For comparison: lowercase, no accents, only letters and digits.
        public static string Norm(string s)
        {
            s = (s ?? "").Replace('ı', 'i').Replace('İ', 'i').ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char ch in s)
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        // ---- Search ----

        // YouTube Music joins the artists with "and" in the language of its page. The full name is tried first: some bands have it in their name.
        public static string FirstArtist(string s)
        {
            return Regex.Split(CleanArtist(s), ",|;|&|\u2022| (?:ve|and|und|et|y|e|en|i|og|och|\u0438|\u0456|feat\\.?|ft\\.?|x) ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)[0].Trim();
        }

        public static async Task<LyricsResult> FindAsync(string artist, string title, string album, double duration)
        {
            LyricsResult r = await FindOne(artist, title, album, duration);
            string first = FirstArtist(artist);
            if (r != null && r.Synced || first.Length < 2 || first == CleanArtist(artist)) return r;
            return await FindOne(first, title, album, duration) ?? r;
        }

        static async Task<LyricsResult> FindOne(string artist, string title, string album, double duration)
        {
            string a = CleanArtist(artist), t = CleanTitle(title);
            if (t.Length == 0) return null;

            var queries = new List<string>();
            int dash = t.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0)
            {
                string left = t.Substring(0, dash).Trim(), right = t.Substring(dash + 3).Trim();
                queries.Add(Fields(left, right));               // YouTube: "Artist - Song"
                if (a.Length > 0) queries.Add(Fields(a, left)); // Spotify: "Song - Remastered"
                queries.Add("q=" + Uri.EscapeDataString(t));
            }
            else
            {
                if (a.Length > 0) queries.Add(Fields(a, t));
                queries.Add("q=" + Uri.EscapeDataString((a + " " + t).Trim()));
            }

            // Also search with the album to see other recordings of the song (a search returns 20 results at most).
            if (a.Length > 0 && !string.IsNullOrWhiteSpace(album))
                queries.Add(Fields(a, dash > 0 ? t.Substring(0, dash).Trim() : t) + "&album_name=" + Uri.EscapeDataString(album));

            if (a.Length > 0 && duration > 0) // ask directly for a recording within 2 s of the duration; searches are limited to 20 results
                queries.Add("GET" + Fields(a, dash > 0 ? t.Substring(0, dash).Trim() : t)
                    + (string.IsNullOrWhiteSpace(album) ? "" : "&album_name=" + Uri.EscapeDataString(album))
                    + "&duration=" + Math.Round(duration).ToString(CultureInfo.InvariantCulture));

            // With real word times no other source is needed; the others are asked only if the first one is slow or has none.
            Task<RedLyrics> first = LrcRed.FindAsync(Http, a, t, duration);
            Task<Answers> asked = null;
            Task<KeyValuePair<bool, WaveLyrics>> wave = null;
            string bare = dash > 0 ? t.Substring(0, dash).Trim() : t;
            int turn = Interlocked.Increment(ref latest);
            if (await Task.WhenAny(first, Task.Delay(1500)) != first) { asked = AskAll(queries, turn); wave = Lastwave.FindAsync(Http, a, bare, duration); }
            RedLyrics red = await first;
            if (red != null && red.HasWords)
            {
                LyricsResult r = Build(true, red.Lrc, 0);
                r.Duration = duration;
                r.Asked = true;
                if (r.Lines.Count > 0) return r;
            }

            string normTitle = Norm(t), haystack = Norm(a) + "|" + normTitle;
            var found = new List<Candidate>();
            if (red != null) found.Add(new Candidate { Synced = red.Lrc, Plain = "", Match = 1, Diff = red.Diff, Trusted = true });
            asked = asked ?? AskAll(queries, turn);
            wave = wave ?? Lastwave.FindAsync(Http, a, bare, duration);
            Answers answers = await asked;
            Exception error = answers.Error;
            foreach (string json in answers.Json)
            {
                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                object parsed = ser.DeserializeObject(json);
                var items = parsed as object[] ?? new[] { parsed };
                foreach (object o in items)
                {
                    var c = Candidate.From(o as Dictionary<string, object>, normTitle, haystack, duration);
                    if (c != null) found.Add(c);
                }
            }
            await Task.WhenAny(wave, Task.Delay(5000));
            bool answered = wave.IsCompleted && wave.Result.Key;
            WaveLyrics extra = answered ? wave.Result.Value : null;
            if (extra != null)
            {
                string track = Norm(CleanTitle(extra.Title)), by = Norm(Regex.Split(extra.Artist, ",|&|;| feat| ft\\.| x ", RegexOptions.IgnoreCase)[0]);
                if (track.Length > 0 && by.Length > 0 && normTitle.Contains(track) && haystack.Contains(by))
                    found.Add(new Candidate { Synced = extra.Lrc, ByLine = extra.ByLine, Plain = "", HasWords = extra.HasWords, Match = Math.Min(1.0, (double)track.Length / normTitle.Length), Diff = extra.Diff });
            }
            if (found.Count == 0 && error != null) throw error; // "none" is only true if every search was answered

            bool loose;
            string fused = Fuse(found, out loose);
            if (fused != null)
            {
                LyricsResult r = Build(true, fused, 0);
                r.Duration = duration;
                r.Loose = duration <= 0 || loose;
                r.Asked = answered;
                return r;
            }
            Candidate best = found.Where(c => c.Plain.Length > 0).OrderByDescending(c => c.Match).ThenBy(c => c.Diff).FirstOrDefault();
            return best == null ? null : Build(false, best.Plain, 0);
        }

        // Now and then the source with word times is late or early as a whole. If the many recordings on LRCLIB agree with each
        // other on a different time, the lyrics are moved there. Returns null if they are fine as they are.
        public static async Task<LyricsResult> CheckAsync(LyricsResult r, string artist, string title, double duration)
        {
            string a = CleanArtist(artist), t = CleanTitle(title);
            int dash = t.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0) t = t.Substring(0, dash).Trim();
            if (a.Length == 0 || t.Length == 0 || duration <= 0) return null;
            Answers answers = await AskAll(new List<string> { Fields(a, t) }, latest);
            if (answers.Json.Count == 0) throw answers.Error;
            double move = Lateness(r.Raw, answers.Json[0], Norm(t), Norm(a) + "|" + Norm(t), duration);
            if (move == 0) return null;
            List<LyricLine> lines = Build(true, r.Raw, 0).Lines;
            foreach (LyricLine l in lines)
            {
                l.Time += move;
                if (l.Words != null) foreach (LyricLine w in l.Words) { w.Time += move; if (w.End > 0) w.End += move; }
            }
            LyricsResult moved = Build(true, Write(lines), 0);
            moved.Duration = r.Duration;
            return moved;
        }

        // How far to move the lyrics; 0 unless the other recordings clearly agree.
        static double Lateness(string raw, string json, string normTitle, string haystack, double duration)
        {
            var items = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as object[];
            if (items == null) return 0;
            Func<string, Version> read = text =>
            {
                var v = new Version { Lines = Build(true, text, 0).Lines };
                v.Keys = v.Lines.Select(l => Norm(l.Text)).ToArray();
                return v;
            };
            Version mine = read(raw);
            var gaps = items.Select(i => Candidate.From(i as Dictionary<string, object>, normTitle, haystack, duration))
                .Where(c => c != null && c.ByLine.Length > 0 && c.Diff <= 1).GroupBy(c => c.ByLine).Select(g => Compare(mine, read(g.Key)))
                .Where(g => g.Lines >= 5 && g.Spread <= 0.15).Select(g => g.Offset).ToList();
            if (gaps.Count < 4) return 0;
            double m = Median(gaps);
            bool agree = gaps.Count(g => Math.Abs(g - m) <= 0.15) >= 0.8 * gaps.Count && !gaps.Any(g => Math.Abs(g) < 0.3);
            return agree && Math.Abs(m) >= 0.5 ? m : 0;
        }

        class Answers { public readonly List<string> Json = new List<string>(); public Exception Error; }

        static int latest; // the newest search; older ones stop asking, for example while songs are being skipped
        static DateTime quietUntil; // the server asked us to wait until then

        // LRCLIB asks its clients to send requests one after another with a short pause, and to wait when it says so.
        static async Task<Answers> AskAll(List<string> queries, int turn)
        {
            var r = new Answers();
            for (int i = 0; i < queries.Count; i++)
            {
                if (i > 0) await Task.Delay(200);
                try
                {
                    if (turn != latest) throw new OperationCanceledException();
                    if (DateTime.UtcNow < quietUntil) throw new HttpRequestException("LRCLIB asked for a pause");
                    r.Json.Add(await Search(queries[i]));
                }
                catch (OperationCanceledException ex) { r.Error = ex; if (turn != latest) break; }
                catch (HttpRequestException ex) { r.Error = ex; }
            }
            return r;
        }

        static async Task<string> Search(string query)
        {
            string path = query.StartsWith("GET", StringComparison.Ordinal) ? "get?" + query.Substring(3) : "search?" + query;
            using (var resp = await Http.GetAsync("https://lrclib.net/api/" + path))
            {
                if (resp.StatusCode == HttpStatusCode.NotFound) return "[]"; // no such recording
                if ((int)resp.StatusCode == 429 || (int)resp.StatusCode == 503)
                {
                    var after = resp.Headers.RetryAfter;
                    double wait = after == null ? 60 : after.Delta.HasValue ? after.Delta.Value.TotalSeconds : after.Date.HasValue ? (after.Date.Value.UtcDateTime - DateTime.UtcNow).TotalSeconds : 60;
                    quietUntil = DateTime.UtcNow.AddSeconds(Math.Max(5, Math.Min(3600, wait)) * (1 + 0.3 * new Random().NextDouble()));
                }
                resp.EnsureSuccessStatusCode();
                return await resp.Content.ReadAsStringAsync();
            }
        }

        // LRCLIB has many entries for the same song whose timing differs by 1-5 seconds. Instead of trusting a single one
        // they are merged: entries that best match the playing track's duration and agree with each other set the common time,
        // the one with word times is aligned to it, and lines that are off on their own are corrected by the majority.
        class Version
        {
            public Candidate C;
            public List<LyricLine> Lines;
            public string[] Keys;
            public double Weight;
        }

        struct Gap { public double Offset, Spread; public int Lines; }

        // How many seconds is recording b behind a? Found from the most common difference between lines with the same text.
        static Gap Compare(Version a, Version b)
        {
            const double Far = 8, Near = 1.2;
            var all = new List<double>();
            for (int i = 0; i < a.Lines.Count; i++)
                for (int k = 0; k < b.Lines.Count; k++)
                    if (a.Keys[i].Length > 0 && a.Keys[i] == b.Keys[k] && Math.Abs(b.Lines[k].Time - a.Lines[i].Time) <= Far)
                        all.Add(b.Lines[k].Time - a.Lines[i].Time);
            if (all.Count == 0) return new Gap();
            double mode = all.OrderByDescending(x => all.Count(y => Math.Abs(x - y) <= 0.3)).ThenBy(x => Math.Abs(x)).First();
            var near = new List<double>();
            for (int i = 0; i < a.Lines.Count; i++)
            {
                double t = TimeOf(b, a.Keys[i], a.Lines[i].Time + mode, Near);
                if (!double.IsNaN(t)) near.Add(t - a.Lines[i].Time);
            }
            if (near.Count == 0) return new Gap();
            double m = Median(near);
            return new Gap { Offset = m, Spread = Median(near.Select(x => Math.Abs(x - m))), Lines = near.Count };
        }

        // The time nearest to the given moment at which this text occurs in the recording; NaN if none.
        static double TimeOf(Version v, string key, double around, double within)
        {
            double best = double.NaN;
            if (key.Length == 0) return best;
            for (int i = 0; i < v.Lines.Count; i++)
            {
                double far = Math.Abs(v.Lines[i].Time - around);
                if (v.Keys[i] == key && far <= within && (double.IsNaN(best) || far < Math.Abs(best - around))) best = v.Lines[i].Time;
            }
            return best;
        }

        static string Fuse(List<Candidate> found, out bool loose)
        {
            loose = true;
            var synced = found.Where(c => c.Synced.Length > 0 && c.Diff <= 12).OrderBy(c => c.Diff).ThenByDescending(c => c.Match).ToList();
            if (synced.Count == 0) return null;
            double limit = Math.Max(2.5, synced[0].Diff + 1);
            var pool = new List<Version>();
            foreach (Candidate c in synced.Where(c => c.Diff <= limit).GroupBy(c => c.Synced).Select(g => g.First()).Take(16))
            {
                var v = new Version { C = c, Lines = Build(true, c.Synced, 0).Lines };
                v.Keys = v.Lines.Select(l => Norm(l.Text)).ToArray();
                v.Weight = c.Trusted ? 6 : c.Diff <= 0.6 ? 3 : c.Diff <= 1.1 ? 1.5 : 0.7;
                if (v.Lines.Count > 0) pool.Add(v);
            }
            if (pool.Count == 0) return null;
            int n = pool.Count;
            var gap = new Gap[n, n];
            for (int a = 0; a < n; a++)
                for (int b = 0; b < n; b++)
                    if (a != b) gap[a, b] = Compare(pool[a], pool[b]);
            // Recordings that are copies of each other do not count as separate votes.
            var copy = new bool[n];
            for (int b = 1; b < n; b++)
                for (int a = 0; a < b; a++)
                    if (!copy[a] && gap[a, b].Lines >= 5 && Math.Abs(gap[a, b].Offset) < 0.02 && gap[a, b].Spread < 0.02) copy[b] = true;

            Func<int, int, bool> related = (a, b) => a == b || (gap[a, b].Lines >= 5 && gap[a, b].Spread <= 0.5);
            int main = 0;
            double bestVote = -1;
            for (int a = 0; a < n; a++)
            {
                double vote = 0;
                for (int b = 0; b < n; b++)
                    if (related(a, b)) vote += pool[b].Weight * (copy[b] && a != b ? 0.2 : 1) * Math.Exp(-Math.Pow((a == b ? 0 : gap[a, b].Offset) / 0.35, 2));
                if (vote > bestVote + 1e-6) { bestVote = vote; main = a; }
            }
            var agree = Enumerable.Range(0, n).Where(b => related(main, b) && (b == main || Math.Abs(gap[main, b].Offset) <= 0.4)).ToList();
            double total = agree.Sum(b => pool[b].Weight);
            double target = agree.Sum(b => pool[b].Weight * (b == main ? 0 : gap[main, b].Offset)) / total; // common time relative to main
            loose = pool[main].C.Diff > 2.5;

            // Base: the recording with word times whose lines agree best with the common time.
            int basis = -1;
            double bestFit = double.MaxValue;
            for (int b = 0; b < n; b++)
            {
                if (!pool[b].C.HasWords || !related(main, b)) continue;
                if (b != main && gap[main, b].Lines < 0.6 * pool[main].Lines.Count) continue;
                double fit = (b == main ? 0 : gap[main, b].Spread) + 0.1 * pool[b].C.Diff;
                if (fit < bestFit) { bestFit = fit; basis = b; }
            }
            if (basis < 0) basis = main;
            double move = target - (basis == main ? 0 : gap[main, basis].Offset);

            var lines = pool[basis].Lines;
            var voters = Enumerable.Range(0, n).Where(b => b != basis && !copy[b] && related(basis, b)).ToList();
            var shift = new double[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                shift[i] = move;
                string key = Norm(lines[i].Text);
                var seen = new List<double>(); // the other recordings with their overall shift removed
                foreach (int b in voters)
                {
                    double t = TimeOf(pool[b], key, lines[i].Time + gap[basis, b].Offset, 1.5);
                    if (!double.IsNaN(t)) seen.Add(t - gap[basis, b].Offset - lines[i].Time);
                }
                if (seen.Count < 2) continue;
                double m = Median(seen);
                if (Math.Abs(m) > 0.25 && Median(seen.Select(x => Math.Abs(x - m))) <= 0.15 && seen.Count(x => Math.Abs(x - m) <= 0.25) >= 2) shift[i] += m;
            }
            // A correction is skipped for a line if it would break the order of the lines.
            for (int i = 1; i < lines.Count; i++)
                if (lines[i].Time + shift[i] < lines[i - 1].Time + shift[i - 1] + 0.1) shift[i] = shift[i - 1] = move;
            for (int i = 0; i < lines.Count; i++)
            {
                lines[i].Time += shift[i];
                if (lines[i].Words != null) foreach (LyricLine w in lines[i].Words)
                {
                    w.Time += shift[i];
                    if (w.End > 0) w.End += shift[i];
                }
            }
            BorrowWords(lines, found);
            return Write(lines);
        }

        static string Write(List<LyricLine> lines)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                sb.Append('[').Append(Clock(lines[i].Time)).Append(']');
                if (lines[i].Words == null) sb.Append(lines[i].Text);
                else
                {
                    foreach (LyricLine w in lines[i].Words)
                        sb.Append('<').Append(Clock(w.Time)).Append('>').Append(w.Text).Append(' ');
                    double end = lines[i].Words[lines[i].Words.Count - 1].End;
                    if (end > 0) sb.Append('<').Append(Clock(end)).Append('>');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
        // Gives lines without word times the rhythm of the same lyrics from other recordings of the song.
        // Recordings can split lines at different places, so a sequence of words is searched for, not a line.
        static void BorrowWords(List<LyricLine> lines, List<Candidate> found)
        {
            var donors = new List<List<LyricLine>>();
            foreach (Candidate c in found.Where(c => c.HasWords).OrderBy(c => c.Diff).GroupBy(c => c.Synced).Select(g => g.First()).Take(5))
                donors.Add(Build(true, c.Synced, 0).Lines.Where(l => l.Words != null && (WordPace(l) < 0 || WordPace(l) >= Broken))
                    .SelectMany(l => l.Words).Where(w => Norm(w.Text).Length > 0).ToList());
            if (donors.Count == 0) return;
            var keys = donors.Select(x => x.Select(w => Norm(w.Text)).ToArray()).ToList();

            for (int i = 0; i < lines.Count; i++)
            {
                LyricLine l = lines[i];
                string[] text = l.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => Norm(w).Length > 0).ToArray();
                if (l.Words != null || text.Length == 0) continue;
                string[] want = text.Select(Norm).ToArray();
                double room = i + 1 < lines.Count ? lines[i + 1].Time - l.Time : double.MaxValue;
                double bestFar = double.MaxValue;
                for (int d = 0; d < donors.Count; d++)
                    for (int at = 0; at + want.Length <= keys[d].Length; at++)
                    {
                        int n = 0;
                        while (n < want.Length && keys[d][at + n] == want[n]) n++;
                        if (n < want.Length) continue;
                        double start = donors[d][at].Time, far = Math.Abs(start - l.Time) + d; // recordings with a similar duration come first
                        if (far >= bestFar || donors[d][at + n - 1].Time - start >= room) continue;
                        bestFar = far;
                        l.Words = text.Select((w, k) => new LyricLine { Text = w, Time = l.Time + donors[d][at + k].Time - start,
                            End = donors[d][at + k].End > 0 && k == want.Length - 1 ? l.Time + donors[d][at + k].End - start : 0 }).ToList();
                    }
            }
        }
        internal static string Clock(double t)
        {
            int ms = (int)Math.Round(Math.Max(0, t) * 1000);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}.{2:000}", ms / 60000, ms / 1000 % 60, ms % 1000);
        }

        // Converts the word times in LRCLIB's "lyricsfile" field (YAML) to LRC with word stamps:
        // [01:02.300]<01:02.300>hello <01:02.800>world
        // Returns null if there are no word times or the format is unexpected.
        static string WordLrc(string yaml)
        {
            if (yaml.IndexOf("words:", StringComparison.Ordinal) < 0) return null;
            var sb = new StringBuilder();
            bool inLines = false, any = false, glue = false;
            string line = null, word = null;
            double start = -1, end = 0;
            var words = new List<LyricLine>();
            Action flush = delegate
            {
                if (line != null && start >= 0)
                {
                    sb.Append('[').Append(Clock(start)).Append(']');
                    if (words.Count == 0) sb.Append(line.Trim());
                    foreach (LyricLine w in words)
                        sb.Append('<').Append(Clock(w.Time)).Append('>').Append(w.Text.Trim()).Append(' ');
                    if (words.Count > 0 && end > words[words.Count - 1].Time) sb.Append('<').Append(Clock(end)).Append('>');
                    sb.Append('\n');
                    any |= words.Count > 0;
                }
                line = word = null; start = -1; end = 0; glue = false; words = new List<LyricLine>();
            };
            foreach (string s in yaml.Replace("\r", "").Split('\n'))
            {
                if (!inLines) { inLines = s == "lines:"; continue; }
                if (s.Length > 0 && s[0] != ' ' && s[0] != '-') break; // next section
                Match m = Regex.Match(s, "^(\\s*)(- )?(text|start_ms|end_ms): ?(.*)$");
                if (!m.Success) continue;
                bool top = m.Groups[1].Length + m.Groups[2].Length <= 2 && (m.Groups[2].Success || word == null);
                string v = m.Groups[4].Value;
                if (m.Groups[3].Value == "text")
                {
                    if (top) { flush(); line = Scalar(v); }
                    else word = Scalar(v);
                    continue;
                }
                double ms;
                if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out ms)) return null;
                if (m.Groups[3].Value == "end_ms") { if (word == null) end = ms / 1000; continue; }
                if (word == null) { start = ms / 1000; continue; }
                if (word.Trim().Length > 0)
                {
                    // Pieces not separated by a space are syllables of the same word (except in scripts such as Chinese and Japanese).
                    if (glue && word[0] != ' ' && word[0] < 0x2E80) words[words.Count - 1].Text += word;
                    else words.Add(new LyricLine { Time = ms / 1000, Text = word });
                    glue = word[word.Length - 1] != ' ';
                }
                else glue = false;
                word = "";
            }
            flush();
            return any ? sb.ToString() : null;
        }

        static string Scalar(string v)
        {
            v = v.Trim();
            const char Q = (char)39; // single quote; in YAML two in a row stand for one quote
            if (v.Length >= 2 && v[0] == Q && v[v.Length - 1] == Q)
                v = v.Substring(1, v.Length - 2).Replace(new string(Q, 2), Q.ToString());
            else if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"') v = v.Substring(1, v.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            return v.Replace("<", "").Replace(">", "");
        }

        // Line text + which repetition -> its time
        static Dictionary<string, double> LineTimes(string lrc)
        {
            var result = new Dictionary<string, double>();
            var seen = new Dictionary<string, int>();
            foreach (LyricLine l in Build(true, lrc, 0).Lines)
            {
                string k = Norm(l.Text);
                if (k.Length == 0) continue;
                int n;
                seen.TryGetValue(k, out n);
                seen[k] = n + 1;
                result[k + "#" + n] = l.Time;
            }
            return result;
        }

        static double Median(IEnumerable<double> values)
        {
            var v = values.OrderBy(x => x).ToList();
            return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
        }

        static string Fields(string artist, string track)
        {
            return "track_name=" + Uri.EscapeDataString(track) + "&artist_name=" + Uri.EscapeDataString(artist);
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        }

        class Candidate
        {
            public string Synced, Plain;
            public string ByLine; // the plain line times, also when Synced holds word times
            public bool HasWords, Trusted; // Trusted: a source whose line times were entered by hand
            public double Diff;  // difference in duration, seconds
            public double Match; // how much of the title was matched

            // The result is rejected unless both song and artist match; showing wrong lyrics is worse than showing none.
            public static Candidate From(Dictionary<string, object> d, string normTitle, string haystack, double duration)
            {
                if (d == null) return null;
                string track = Norm(CleanTitle(Str(d, "trackName")));
                string artist = Norm(Regex.Split(Str(d, "artistName"), ",|&|;| feat| ft\\.| x ", RegexOptions.IgnoreCase)[0]);
                if (track.Length == 0 || artist.Length == 0) return null;
                if (!normTitle.Contains(track) || !haystack.Contains(artist)) return null;

                var c = new Candidate { Synced = Str(d, "syncedLyrics"), Plain = Str(d, "plainLyrics") };
                c.ByLine = c.Synced;
                string words = WordLrc(Str(d, "lyricsfile"));
                if (words != null) { c.Synced = words; c.HasWords = true; }
                if (c.Synced.Length == 0 && c.Plain.Length == 0) return null;
                c.Match = Math.Min(1.0, (double)(track.Length + (normTitle.Contains(artist) ? artist.Length : 0)) / normTitle.Length);
                double len;
                if (duration > 0 && double.TryParse(Str(d, "duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out len))
                    c.Diff = Math.Abs(len - duration);
                return c;
            }
        }

        // ---- LRC ----

        static readonly Regex WordStamp = new Regex("<(\\d{1,4}):(\\d{1,4}(?:\\.\\d+)?)>([^<]*)");
        static readonly Regex Stamp = new Regex("\\[(\\d{1,4}):(\\d{1,4}(?:[.:]\\d+)?)\\]");

        public static LyricsResult Build(bool synced, string raw, double offset)
        {
            var r = new LyricsResult { Synced = synced, Raw = raw, Offset = offset };
            foreach (string line in raw.Replace("\r", "").Split('\n'))
            {
                if (line.Contains("\u6CA1\u6709\u586B\u8BCD") || line.Contains("\u7EAF\u97F3\u4E50\uFF0C\u8BF7")) continue; // a Chinese note saying that the piece is instrumental, not lyrics
                if (!synced)
                {
                    r.Lines.Add(new LyricLine { Text = line.Trim() });
                    continue;
                }
                var ms = Stamp.Matches(line);
                if (ms.Count == 0) continue;
                string text = Stamp.Replace(line, "").Trim();
                List<LyricLine> words = null;
                if (text.StartsWith("<", StringComparison.Ordinal))
                {
                    words = new List<LyricLine>();
                    foreach (Match w in WordStamp.Matches(text))
                    {
                        double at = int.Parse(w.Groups[1].Value, CultureInfo.InvariantCulture) * 60
                            + double.Parse(w.Groups[2].Value, CultureInfo.InvariantCulture);
                        string part = w.Groups[3].Value.Trim();
                        if (part.Length > 0) words.Add(new LyricLine { Time = at, Text = part });
                        else if (words.Count > 0) words[words.Count - 1].End = at; // empty stamp at the end: the moment the line ends
                    }
                    text = Joined(words.Select(w => w.Text));
                    if (words.Count == 0) words = null;
                }
                foreach (Match m in ms)
                {
                    double sec = double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);
                    r.Lines.Add(new LyricLine
                    {
                        Time = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60 + sec,
                        Text = text.Length > 0 ? text : "♪",
                        Words = words
                    });
                }
            }
            if (synced) r.Lines.Sort(delegate(LyricLine x, LyricLine y) { return x.Time.CompareTo(y.Time); });
            return r;
        }

        // Splits lines into single words. Without real word times, the times within a line
        // are estimated from the number of syllables and the song's own singing speed.
        public static List<LyricLine> SplitWords(List<LyricLine> lines) { return Readable(Tokens(lines)); }

        // Separates what is in parentheses (backing vocals) from the main lyrics. mains: lines without parentheses, units: their words,
        // echoes: parts to show below. Nothing is separated if all the lyrics are in parentheses.
        public static void Split(List<LyricLine> lines, out List<LyricLine> mains, out List<LyricLine> units, out List<LyricLine> echoes)
        {
            mains = new List<LyricLine>();
            echoes = new List<LyricLine>();
            var kept = new List<LyricLine>();
            foreach (var group in Tokens(lines).GroupBy(w => w.Line).OrderBy(g => g.Key))
            {
                var main = new List<LyricLine>();
                LyricLine echo = null;
                foreach (LyricLine w in group)
                {
                    string text = w.Text.Replace('（', '(').Replace('）', ')');
                    if (echo == null && text.StartsWith("(", StringComparison.Ordinal))
                    {
                        echo = new LyricLine { Time = w.Time, Text = "" };
                        echoes.Add(echo);
                        if (main.Count > 0 && main[main.Count - 1].End <= 0) main[main.Count - 1].End = w.Time;
                    }
                    if (echo == null) { main.Add(w); continue; }
                    echo.Text = (echo.Text + " " + text.Replace("(", "").Replace(")", "")).Trim();
                    echo.End = w.End > 0 ? w.End : w.Time + 0.5;
                    if (text.IndexOf(')') >= 0) echo = null;
                }
                if (main.Count == 0) continue;
                string full = Joined(main.Select(w => w.Text));
                LyricLine source = lines[group.Key];
                mains.Add(new LyricLine { Time = main[0] == group.First() ? source.Time : main[0].Time, Text = full });
                foreach (LyricLine w in main) { w.Line = mains.Count - 1; w.Full = full; kept.Add(w); }
            }
            echoes.RemoveAll(e => Norm(e.Text).Length == 0);
            if (echoes.Count > 0 && !mains.Any(l => l.Text != "♪"))
            {
                mains = lines; units = SplitWords(lines); echoes.Clear();
                return;
            }
            echoes = echoes.OrderBy(e => e.Time).ToList();
            units = Readable(kept.OrderBy(w => w.Time).ToList());
        }

        static List<LyricLine> Tokens(List<LyricLine> lines)
        {
            // If there are lines with real times, the speed is known from them.
            var known = lines.Select(WordPace).Where(p => p >= Broken).ToList();
            double pace = known.Count >= 4 ? Median(known) : Pace(lines);
            var result = new List<LyricLine>();
            for (int i = 0; i < lines.Count; i++)
            {
                LyricLine l = lines[i];
                double own = WordPace(l);
                if (l.Words != null && (own < 0 || own >= Broken))
                {
                    foreach (LyricLine w in Group(l.Words))
                        result.Add(new LyricLine { Time = w.Time, End = w.End, Text = w.Text, Full = l.Text, Line = i });
                    continue;
                }
                string[] words = l.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).SelectMany(Chunks).ToArray();
                double[] weights = words.Select(Weight).ToArray();
                double total = weights.Sum(), span = total * pace;
                if (i + 1 < lines.Count) span = Math.Min(span, (lines[i + 1].Time - l.Time) * 0.92 * total / (total + Tail));
                double t = l.Time;
                for (int k = 0; k < words.Length; k++)
                {
                    result.Add(new LyricLine { Time = t, Text = words[k], Full = l.Text, Line = i, Guess = true });
                    t += span * weights[k] / total;
                }
            }
            return result.OrderBy(x => x.Time).ToList();
        }

        const double Tail = 1;       // the last word of a line is usually held for about one syllable longer
        const double Broken = 0.055; // cannot be sung faster than this: the word times overlap in the source

        // Speed of the line from its real word times; -1 if it cannot be measured.
        static double WordPace(LyricLine l)
        {
            if (l.Words == null || l.Words.Count < 4) return -1;
            double weight = l.Words.Take(l.Words.Count - 1).Sum(w => Weight(w.Text));
            return (l.Words[l.Words.Count - 1].Time - l.Words[0].Time) / weight;
        }

        // Makes words that show too briefly readable: first the gaps to their neighbors are widened by up to Shift,
        // then those that still do not fit are shown together with the next word of the same line. This way it never falls behind the song.
        static List<LyricLine> Readable(List<LyricLine> words)
        {
            const double Wanted = 0.2, Shortest = 0.15, Shift = 0.12;
            double[] real = words.Select(w => w.Time).ToArray(), t = (double[])real.Clone();
            for (int pass = 0; pass < 30; pass++)
                for (int i = 0; i + 1 < t.Length; i++)
                {
                    double missing = Wanted - (t[i + 1] - t[i]);
                    if (missing <= 0) continue;
                    t[i] = Math.Max(real[i] - Shift, t[i] - missing / 2);
                    t[i + 1] = Math.Min(real[i + 1] + Shift, t[i + 1] + missing / 2);
                }

            var result = new List<LyricLine>();
            for (int i = 0; i < words.Count; i++)
            {
                var unit = new LyricLine { Time = t[i], Text = words[i].Text, Full = words[i].Full, Line = words[i].Line, Guess = words[i].Guess };
                int first = i;
                while (i + 1 < words.Count && i - first < 3 && t[i + 1] - unit.Time < Shortest
                    && words[i + 1].Full == unit.Full)
                { i++; unit.Text = Joined(new[] { unit.Text, words[i].Text }); }
                unit.End = words[i].End;
                result.Add(unit);
            }
            return result;
        }

        // Estimated word times are often off by a word or two. Shown up to three at a time, such words are on screen while they are sung
        // about twice as often. Words with real times and those with an effect stay alone. kinds: the effect of each word.
        public static List<LyricLine> Together(List<LyricLine> words, ref string[] kinds)
        {
            const int Most = 3, Letters = 22;
            var result = new List<LyricLine>();
            var effects = new List<string>();
            for (int i = 0; i < words.Count; )
            {
                int run = i; // how far words go that may be joined
                while (run < words.Count && words[run].Guess && kinds[run].Length == 0 && words[run].Line == words[i].Line) run++;
                int n = Math.Max(1, Math.Min(Most, run - i));
                if (n == Most && run - i == Most + 1) n--; // two and two rather than three and one
                while (n > 1 && Wide(words, i, n) > Letters) n--;
                if (n == Most && ",.;:!?".IndexOf(words[i + 1].Text[words[i + 1].Text.Length - 1]) >= 0) n--;
                LyricLine first = words[i];
                result.Add(n == 1 ? first : new LyricLine { Time = first.Time, End = words[i + n - 1].End, Text = Joined(words.Skip(i).Take(n).Select(w => w.Text)), Full = first.Full, Line = first.Line, Guess = true });
                effects.Add(kinds[i]);
                i += n;
            }
            kinds = effects.ToArray();
            return result;
        }

        static int Wide(List<LyricLine> words, int from, int n)
        {
            int sum = n - 1;
            for (int k = from; k < from + n; k++) foreach (char c in words[k].Text) sum += Cjk(c) || c >= 0xAC00 && c <= 0xD7A3 ? 2 : 1;
            return sum;
        }

        // How long a word takes to sing: 0.4 plus its syllables. Vowels tell the syllables in Latin, Cyrillic and Greek;
        // other scripts are counted by their letters.
        public static double Weight(string word)
        {
            double n = Regex.Matches(Norm(word), "[aeiouyæøœ]+").Count;
            foreach (char c in word.ToLowerInvariant())
            {
                if (c < 0x370) continue;
                if ("аеёиоуыэюяіїєўαεηιουωάέήίόύώ".IndexOf(c) >= 0) n++;
                else if (c < 0x590) continue;                                    // the consonants of those scripts
                else if ("ゃゅょっぁぃぅぇぉャュョッァィゥェォ".IndexOf(c) >= 0) continue; // these belong to the letter before
                else if (Cjk(c)) n += char.IsLetter(c) ? 1 : 0;
                else if (c >= 0xAC00 && c <= 0xD7A3) n++;                        // one Korean letter block is one syllable
                else if (char.IsLetter(c)) n += 0.5;                             // Arabic, Hebrew, Thai, Indian scripts: consonants mostly
            }
            return 0.4 + Math.Max(1, n);
        }

        // ---- Scripts written without spaces between words: Chinese and Japanese ----

        static bool Kana(char c) { return c >= 0x3041 && c <= 0x30FF && c != 0x30FB; }
        static bool Cjk(char c) { return c >= 0x3000 && c <= 0x30FF || c >= 0x3400 && c <= 0x9FFF || c >= 0xF900 && c <= 0xFAFF || c >= 0xFF01 && c <= 0xFF60; }

        // Do these two follow each other without a space?
        public static bool Glued(string a, string b) { return a.Length > 0 && b.Length > 0 && Cjk(a[a.Length - 1]) && Cjk(b[0]); }

        public static string Joined(IEnumerable<string> words)
        {
            var sb = new StringBuilder();
            string last = "";
            foreach (string w in words)
            {
                if (sb.Length > 0 && !Glued(last, w)) sb.Append(' ');
                sb.Append(w);
                last = w;
            }
            return sb.ToString();
        }

        // Cuts such a text into pieces about as long as a word. In Japanese a word usually begins where the kind of letter changes
        // and carries its hiragana ending along; Chinese is cut into twos.
        public static IEnumerable<string> Chunks(string s)
        {
            if (!s.Any(c => Cjk(c) && char.IsLetter(c))) { yield return s; yield break; }
            bool japanese = s.Any(Kana);
            const string Opens = "（「『【［〈《〔(\"“", Particles = "をはがにでともの";
            int from = 0, size = 0; // size: letters in the piece so far
            for (int i = 0; i < s.Length; i++)
            {
                int kind = KindOf(s[i]);
                if (i > from && size > 0)
                {
                    int before = i - 1;
                    while (before > from && KindOf(s[before]) == 0) before--;
                    int last = KindOf(s[before]);
                    bool cut = Opens.IndexOf(s[i]) >= 0;
                    if (kind == 1) cut = last != 1 || (!japanese && size >= 2 && Rest(s, i) != 1) || size >= 4;
                    else if (kind == 2) cut = last == 1 && s[before] == 'を' || last == 2 && (s[before] == 'を' || size >= 5 && Particles.IndexOf(s[before]) >= 0 || size >= 8) && "ゃゅょっーん".IndexOf(s[i]) < 0;
                    else if (kind == 3) cut = last != 3 || size >= 9;
                    else if (kind == 4) cut = last != 4;
                    if (cut) { yield return s.Substring(from, i - from); from = i; size = 0; }
                }
                if (kind != 0) size++;
            }
            if (from < s.Length) yield return s.Substring(from);
        }

        // How many Chinese characters in a row start here?
        static int Rest(string s, int i) { int n = 0; while (i + n < s.Length && KindOf(s[i + n]) == 1) n++; return n; }

        // 1: Chinese character, 2: hiragana, 3: katakana, 4: a letter or digit of another script, 0: anything else
        static int KindOf(char c)
        {
            if (c >= 0x3041 && c <= 0x3096) return 2;
            if (c >= 0x30A1 && c <= 0x30FE && c != 0x30FB) return 3;
            if (c >= 0x3400 && c <= 0x9FFF || c >= 0xF900 && c <= 0xFAFF || c == 0x3005) return 1;
            return char.IsLetterOrDigit(c) ? 4 : 0;
        }

        // Sources time such texts letter by letter; brings them together into the same pieces and finds when each piece begins.
        static List<LyricLine> Group(List<LyricLine> words)
        {
            var result = new List<LyricLine>();
            for (int i = 0; i < words.Count; )
            {
                int to = i + 1;
                while (to < words.Count && Glued(words[to - 1].Text, words[to].Text)) to++;
                string all = string.Concat(words.Skip(i).Take(to - i).Select(w => w.Text));
                int at = 0, k = i, start = 0; // start: where words[k] begins in the text
                var pieces = Chunks(all).ToList();
                if (to == i + 1 && pieces.Count == 1) { result.Add(words[i]); i = to; continue; }
                foreach (string p in pieces)
                {
                    while (at >= start + words[k].Text.Length) start += words[k++].Text.Length;
                    LyricLine w = words[k];
                    double next = k + 1 < words.Count ? words[k + 1].Time : w.End > w.Time ? w.End : w.Time + 0.2 * w.Text.Length;
                    result.Add(new LyricLine { Text = p, Time = w.Time + Math.Max(0, next - w.Time) * (at - start) / w.Text.Length });
                    at += p.Length;
                }
                result[result.Count - 1].End = words[to - 1].End;
                i = to;
            }
            return result;
        }

        // Speed of the song (seconds per syllable weight): measured from the fuller lines, those with a short pause at the end.
        static double Pace(List<LyricLine> lines)
        {
            var rates = new List<double>();
            for (int i = 0; i + 1 < lines.Count; i++)
            {
                double w = lines[i].Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Sum(x => Weight(x));
                double gap = lines[i + 1].Time - lines[i].Time;
                if (w >= 4 && gap > 0.3) rates.Add(gap / w);
            }
            if (rates.Count < 4) return 0.22;
            rates.Sort();
            return Math.Max(0.07, Math.Min(0.5, rates[(int)(rates.Count * 0.35)]));
        }

        // ---- Cache: first line "version|synced|offset|duration|loose|checked|asked", the rest is the raw lyrics ----

        // Increase when the selection method changes; old entries are searched again.
        static string CacheVersion(string text) { return text.Any(Cjk) ? "8" : "7"; }

        static string CachePath(string key)
        {
            using (var sha = SHA1.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
                return Path.Combine(CacheDir, BitConverter.ToString(h).Replace("-", "") + ".txt");
            }
        }

        public static LyricsResult Load(string key, double duration)
        {
            try
            {
                string p = CachePath(key);
                if (!File.Exists(p)) return null;
                string s = File.ReadAllText(p);
                int nl = s.IndexOf('\n');
                string[] head = s.Substring(0, nl).Split('|');
                if (head.Length < 5 || head[0] != CacheVersion(s)) return null;
                var c = CultureInfo.InvariantCulture;
                LyricsResult r = Build(head[1] == "1", s.Substring(nl + 1), double.Parse(head[2], c));
                r.Duration = double.Parse(head[3], c);
                r.Loose = head[4] == "1";
                r.Checked = head.Length > 5 && head[5] == "1";
                // Lyrics without timing, or with timing that does not quite fit: something better may have been added since.
                r.Dated = (!r.Synced || r.Loose || !r.Lines.Any(l => l.Words != null)) && r.Offset == 0 && DateTime.UtcNow - File.GetLastWriteTimeUtc(p) > TimeSpan.FromDays(r.Synced ? 14 : 3);
                // Saved before this source was added, or while it could not be reached.
                if (r.Synced && r.Offset == 0 && !r.Lines.Any(l => l.Words != null) && (head.Length < 7 || head[6] != "1" && DateTime.UtcNow - File.GetLastWriteTimeUtc(p) > TimeSpan.FromDays(1))) r.Dated = true;
                // Another recording with the same name (album / single / concert): search again.
                return r.Synced && Math.Abs(r.Duration - duration) > 1.5 ? null : r;
            }
            catch (Exception) { return null; } // corrupt cache: searched again
        }

        public static void Save(string key, LyricsResult r)
        {
            try
            {
                Directory.CreateDirectory(CacheDir);
                Disk.Write(CachePath(key),
                    CacheVersion(r.Raw) + "|" + (r.Synced ? "1" : "0") + "|" + r.Offset.ToString(CultureInfo.InvariantCulture)
                    + "|" + r.Duration.ToString(CultureInfo.InvariantCulture) + "|" + (r.Loose ? "1" : "0") + "|" + (r.Checked ? "1" : "0") + "|" + (r.Asked ? "1" : "0") + "\n" + r.Raw);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
