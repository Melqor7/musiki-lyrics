// lrc.red: has the real time of every word for most songs (TTML).
// The source and the matching idea come from lyrics.rs and ttml.rs in digit (github.com/altugcetin/digit, MIT).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml;

namespace MusikiLyrics
{
    public class RedLyrics { public string Lrc; public bool HasWords; public double Diff; }

    public static class LrcRed
    {
        const double Close = 2.5; // a duration further off than this means another recording

        // The recording that best fits the playing track; null if there is none or the server does not answer.
        public static async Task<RedLyrics> FindAsync(HttpClient http, string artist, string title, double duration)
        {
            if (artist.Length == 0 || title.Length == 0 || duration <= 0) return null;
            string first = Regex.Split(artist, ",|&|;")[0].Trim();
            string plain = Regex.Replace(title, "\\s+-\\s+[^-]*$|\\s*[\\(\\[](feat|ft|with)\\b[^\\)\\]]*[\\)\\]]", "", RegexOptions.IgnoreCase).Trim();
            if (plain.Length == 0) plain = title;
            var tries = new List<string> { plain };
            string curly = plain.Replace((char)39, (char)0x2019);
            if (curly != plain) tries.Add(curly); // the source writes apostrophes as curly ones
            foreach (string name in tries)
            {
                string json = await Get(http, "https://lrc.red/api/v1?track=" + Uri.EscapeDataString(name) + "&artist=" + Uri.EscapeDataString(first));
                if (json == null) return null;
                foreach (Hit h in Pick(json, first, plain, duration).Take(3))
                {
                    string page = await Get(http, h.Url);
                    string lrc = page == null ? null : ToLrc(page);
                    if (lrc != null) return new RedLyrics { Lrc = lrc, HasWords = lrc.IndexOf("]<", StringComparison.Ordinal) >= 0, Diff = h.Diff };
                }
            }
            return null;
        }

        static async Task<string> Get(HttpClient http, string url)
        {
            try
            {
                using (HttpResponseMessage r = await http.GetAsync(url))
                {
                    if (!r.IsSuccessStatusCode) return null;
                    byte[] b = await r.Content.ReadAsByteArrayAsync();
                    return b.Length > 4000000 ? null : Encoding.UTF8.GetString(b);
                }
            }
            catch (HttpRequestException) { return null; }
            catch (TaskCanceledException) { return null; }
        }

        class Hit { public string Url; public double Diff; public bool Word, Named; }

        static List<Hit> Pick(string json, string artist, string title, double duration)
        {
            var hits = new List<Hit>();
            var top = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as Dictionary<string, object>;
            object list;
            if (top == null || !top.TryGetValue("results", out list) || !(list is object[])) return hits;
            string wantTitle = LyricsService.Norm(LyricsService.CleanTitle(title)), wantArtist = LyricsService.Norm(artist);
            foreach (object o in (object[])list)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;
                string kind = Str(d, "timing_type"), url = Str(d, "lyricsUrl"), name = Str(d, "track_name");
                double len;
                if (kind != "word" && kind != "line") continue;
                if (!Regex.IsMatch(url, "^https://lrc\\.red/[A-Za-z0-9/._-]+$")) continue;
                if (!double.TryParse(Str(d, "duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out len)) continue;
                string found = LyricsService.Norm(name), bare = LyricsService.Norm(Regex.Replace(name, "\\s*[\\(\\[].*$", ""));
                bool same = Regex.Split(Str(d, "artist_name"), ",|&|;").Any(a => LyricsService.Norm(a) == wantArtist);
                double diff = Math.Abs(len - duration);
                if (!same || (found != wantTitle && bare != wantTitle) || diff > Close) continue;
                hits.Add(new Hit { Url = url, Diff = diff, Word = kind == "word", Named = found == wantTitle });
            }
            return hits.OrderByDescending(h => h.Word).ThenBy(h => h.Diff > 1.2).ThenByDescending(h => h.Named).ThenBy(h => h.Diff).ToList();
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        }

        const string Meta = "http://www.w3.org/ns/ttml#metadata";

        class Piece { public string Text; public double Time, End; }

        // "9.5", "1:09.5" or "1:01:09.5"; -1 if it cannot be read.
        static double Seconds(XmlNode n, string key)
        {
            XmlAttribute a = n.Attributes == null ? null : n.Attributes[key];
            if (a == null) return -1;
            double all = 0, part;
            foreach (string s in a.Value.Trim().TrimEnd('s').Split(':'))
            {
                if (!double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out part)) return -1;
                all = all * 60 + part;
            }
            return all;
        }

        static bool Backing(XmlNode n) { return n.Attributes != null && n.Attributes["role", Meta] != null; }

        // Converts TTML to LRC with word stamps. Backing vocals become separate lines in parentheses.
        public static string ToLrc(string ttml)
        {
            var doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            try
            {
                using (var r = XmlReader.Create(new StringReader(ttml.TrimStart((char)0xFEFF)), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    doc.Load(r);
            }
            catch (XmlException) { return null; }
            var lines = new List<KeyValuePair<double, string>>();
            foreach (XmlNode p in doc.GetElementsByTagName("p", "*"))
            {
                double start = Seconds(p, "begin");
                if (start < 0) continue;
                var main = Pieces(p.ChildNodes.Cast<XmlNode>().Where(n => !Backing(n)));
                string text = Regex.Replace(string.Concat(p.ChildNodes.Cast<XmlNode>().Where(n => !Backing(n)).Select(n => n.InnerText)), "\\s+", " ").Trim();
                if (main.Count > 0) lines.Add(Line(main));
                else if (text.Length > 0) lines.Add(new KeyValuePair<double, string>(start, "[" + LyricsService.Clock(start) + "]" + Safe(text)));
                foreach (XmlNode b in p.ChildNodes.Cast<XmlNode>().Where(Backing))
                {
                    var back = Pieces(b.ChildNodes.Cast<XmlNode>());
                    foreach (Piece w in back) w.Text = Regex.Replace(w.Text, "[()]", "");
                    back.RemoveAll(w => w.Text.Trim().Length == 0);
                    if (back.Count == 0) continue;
                    back[0].Text = "(" + back[0].Text;
                    back[back.Count - 1].Text += ")";
                    lines.Add(Line(back));
                }
            }
            return lines.Count == 0 ? null : string.Join("\n", lines.OrderBy(l => l.Key).Select(l => l.Value));
        }

        static string Safe(string s) { return Regex.Replace(s, "[<>\\[\\]]", ""); }

        // Pieces with no space between them are syllables of the same word.
        static List<Piece> Pieces(IEnumerable<XmlNode> nodes)
        {
            var words = new List<Piece>();
            bool open = false;
            foreach (XmlNode n in nodes)
            {
                string text = n.InnerText;
                double t = Seconds(n, "begin");
                if (t < 0)
                {
                    if (text.Trim().Length > 0 && words.Count > 0) words[words.Count - 1].Text += text.Trim();
                    if (text.Length > 0 && char.IsWhiteSpace(text[text.Length - 1])) open = false;
                    continue;
                }
                if (text.Trim().Length == 0) continue;
                double end = Seconds(n, "end");
                if (open && !char.IsWhiteSpace(text[0]) && !LyricsService.Glued(words[words.Count - 1].Text, text)) { words[words.Count - 1].Text += text.Trim(); words[words.Count - 1].End = end; }
                else words.Add(new Piece { Text = text.Trim(), Time = t, End = end });
                open = !char.IsWhiteSpace(text[text.Length - 1]);
            }
            for (int i = 1; i < words.Count; i++) if (words[i].Time < words[i - 1].Time) return new List<Piece>(); // broken times
            return words;
        }

        static KeyValuePair<double, string> Line(List<Piece> words)
        {
            var sb = new StringBuilder("[" + LyricsService.Clock(words[0].Time) + "]");
            foreach (Piece w in words) sb.Append('<').Append(LyricsService.Clock(w.Time)).Append('>').Append(Safe(w.Text)).Append(' ');
            Piece last = words[words.Count - 1];
            if (last.End > last.Time) sb.Append('<').Append(LyricsService.Clock(last.End)).Append('>');
            return new KeyValuePair<double, string>(words[0].Time, sb.ToString());
        }
    }
}