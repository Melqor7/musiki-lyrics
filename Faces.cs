// Fonts for the lyrics. The files are in the fonts folder next to the program and are not installed on the computer. All are free (Google Fonts).
// The main font draws Latin letters; a separate font can be chosen for each of the other scripts.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Markup;
using System.Windows.Media;

namespace MusikiLyrics
{
    public static class Faces
    {
        public class Face
        {
            public string Folder, Name; public double Size;
            public bool Here { get { return Folder.Length > 0 && File.Exists(Path.Combine(Root, Folder, Folder + ".ttf")); } }
            public string Target { get { return new Uri(Path.Combine(Root, Folder) + "\\").AbsoluteUri + "#" + Name; } }
        }

        public class Script { public string Key, Title, Sample, Range; public Face[] Fonts; public int Picked; }

        const string Usual = "Segoe UI Variable Display, Segoe UI"; // letters that none of them have come from here

        // folder|name|size: brings the lowercase heights close to each other
        static readonly Face[] main = Parse("|Segoe UI|1;Montserrat|Montserrat|0.96;Nunito|Nunito|1.03;Oswald|Oswald|0.94;PlayfairDisplay|Playfair Display|1;Caveat|Caveat|1.28;"
            + "Inter|Inter|0.95;Poppins|Poppins|0.94;Roboto|Roboto|0.97;OpenSans|Open Sans|0.97;Manrope|Manrope|0.96;Raleway|Raleway|0.98;Outfit|Outfit|1.02;Quicksand|Quicksand|1;Comfortaa|Comfortaa|0.93;Rubik|Rubik|0.97;Exo2|Exo 2|1.01;"
            + "SpaceGrotesk|Space Grotesk|1.02;JosefinSans|Josefin Sans|1.14;ArchivoBlack|Archivo|0.92;Righteous|Righteous|0.97;Merriweather|Merriweather 18pt|0.93;Lora|Lora|1;Bitter|Bitter|0.95;CormorantGaramond|Cormorant Garamond|1.18;AbrilFatface|Abril Fatface|1;"
            + "Lobster|Lobster|1.06;Pacifico|Pacifico|0.98;DancingScript|Dancing Script|1.24;KaushanScript|Kaushan Script|1.06;GreatVibes|Great Vibes|1.28;Kalam|Kalam|1;JetBrainsMono|JetBrains Mono|0.92;PressStart2P|Press Start 2P|0.62");

        // The first one is used unless the user picks another. Empty folder: the main font's own letters.
        static readonly Script[] scripts =
        {
            Make("cyrl", "Кириллица", "Музыка", "0400-052F, 1C80-1C8F, 2DE0-2DFF, A640-A69F", "||1;RussoOne|Russo One|0.96;YesevaOne|Yeseva One|1;Pangolin|Pangolin|0.98;Neucha|Neucha|1.05;MarckScript|Marck Script|1.2;BadScript|Bad Script|1"),
            Make("grek", "Ελληνικά", "Τραγούδι", "0370-03FF, 1F00-1FFF", "||1;Commissioner|Commissioner|1;Alegreya|Alegreya|1.1;GFSDidot|GFS Didot|1.06;GFSNeohellenic|GFS Neohellenic|1.18"),
            Make("arab", "العربية", "أغنية", "0600-06FF, 0750-077F, 08A0-08FF, FB50-FDFF, FE70-FEFF", "Cairo|Cairo|1;Vazirmatn|Vazirmatn|1;Amiri|Amiri|1.12;Lalezar|Lalezar|1.08;ReemKufi|Reem Kufi|1.06;ArefRuqaa|Aref Ruqaa|1.12;NotoNastaliqUrdu|Noto Nastaliq Urdu|0.78"),
            Make("hebr", "עברית", "שיר אהבה", "0590-05FF, FB1D-FB4F", "Heebo|Heebo|1;SecularOne|Secular One|1;FrankRuhlLibre|Frank Ruhl Libre|1.04;SuezOne|Suez One|1;AmaticSC|Amatic SC|1.3"),
            Make("kana", "日本語", "愛の歌", "3040-30FF, 31F0-31FF, FF00-FFEF", "NotoSansJP|Noto Sans JP|0.95;ZenMaruGothic|Zen Maru Gothic|0.95;MPLUSRounded1c|Rounded Mplus 1c|0.95;YuseiMagic|Yusei Magic|0.95;ShipporiMincho|Shippori Mincho|0.95"),
            Make("hani", "中文", "爱的歌", "", "NotoSansSC|Noto Sans SC|0.95;ZCOOLKuaiLe|ZCOOL KuaiLe|0.98;ZCOOLXiaoWei|ZCOOL XiaoWei|0.98;MaShanZheng|Ma Shan Zheng|1.04;LongCang|Long Cang|1.08"),
            Make("hang", "한국어", "사랑 노래", "1100-11FF, 3130-318F, A960-A97F, AC00-D7FF", "NotoSansKR|Noto Sans KR|0.95;Jua|Jua|1;DoHyeon|Do Hyeon|1.02;BlackHanSans|Black Han Sans|0.98;Gaegu|Gaegu|1.14;NanumMyeongjo|NanumMyeongjo|0.96"),
            Make("deva", "देवनागरी", "प्रेम गीत", "0900-097F, A8E0-A8FF", "Hind|Hind|1;Baloo2|Baloo 2|1;Mukta|Mukta|1;TiroDevanagariHindi|Tiro Devanagari Hindi|1;YatraOne|Yatra One|1"),
            Make("beng", "বাংলা", "গান", "0980-09FF", "HindSiliguri|Hind Siliguri|1;BalooDa2|Baloo Da 2|1;Galada|Galada|1"),
            Make("guru", "ਗੁਰਮੁਖੀ", "ਗੀਤ", "0A00-0A7F", "MuktaMahee|Mukta Mahee|1;BalooPaaji2|Baloo Paaji 2|1"),
            Make("gujr", "ગુજરાતી", "ગીત", "0A80-0AFF", "HindVadodara|Hind Vadodara|1;BalooBhai2|Baloo Bhai 2|1;Rasa|Rasa|1.08"),
            Make("orya", "ଓଡ଼ିଆ", "ଗୀତ", "0B00-0B7F", "NotoSansOriya|Noto Sans Oriya|1;BalooBhaina2|Baloo Bhaina 2|1"),
            Make("taml", "தமிழ்", "பாடல்", "0B80-0BFF", "MuktaMalar|Mukta Malar|1;Catamaran|Catamaran|1;BalooThambi2|Baloo Thambi 2|1"),
            Make("telu", "తెలుగు", "పాట", "0C00-0C7F", "HindGuntur|Hind Guntur|1;BalooTammudu2|Baloo Tammudu 2|1;Ramabhadra|Ramabhadra|1"),
            Make("knda", "ಕನ್ನಡ", "ಹಾಡು", "0C80-0CFF", "NotoSansKannada|Noto Sans Kannada|1;BalooTamma2|Baloo Tamma 2|1"),
            Make("mlym", "മലയാളം", "പാട്ട്", "0D00-0D7F", "Manjari|Manjari|1;BalooChettan2|Baloo Chettan 2|1;Chilanka|Chilanka|1"),
            Make("sinh", "සිංහල", "ගීතය", "0D80-0DFF", "NotoSansSinhala|Noto Sans Sinhala|1;AbhayaLibre|Abhaya Libre|1.06;StickNoBills|Stick No Bills|1"),
            Make("thai", "ไทย", "เพลงรัก", "0E00-0E7F", "Kanit|Kanit|1;Prompt|Prompt|0.96;Mitr|Mitr|0.96;Itim|Itim|1.06;Sriracha|Sriracha|1;Charm|Charm|1.06"),
            Make("laoo", "ລາວ", "ເພງ", "0E80-0EFF", "NotoSansLao|Noto Sans Lao|1;NotoSerifLao|Noto Serif Lao|1"),
            Make("khmr", "ខ្មែរ", "ចម្រៀង", "1780-17FF, 19E0-19FF", "KantumruyPro|Kantumruy Pro|1;Battambang|Battambang|1;Moul|Moul|0.9"),
            Make("mymr", "မြန်မာ", "သီချင်း", "1000-109F, A9E0-A9FF, AA60-AA7F", "NotoSansMyanmar|Noto Sans Myanmar|1;Padauk|Padauk|1"),
            Make("tibt", "བོད་ཡིག", "གླུ", "0F00-0FFF", "NotoSerifTibetan|Noto Serif Tibetan|0.9;Jomolhari|Jomolhari|1"),
            Make("geor", "ქართული", "სიმღერა", "10A0-10FF, 1C90-1CBF, 2D00-2D2F", "NotoSansGeorgian|Noto Sans Georgian|0.98;NotoSerifGeorgian|Noto Serif Georgian|0.98"),
            Make("armn", "Հայերեն", "երգ", "0530-058F, FB13-FB17", "NotoSansArmenian|Noto Sans Armenian|0.98;NotoSerifArmenian|Noto Serif Armenian|0.98"),
            Make("ethi", "አማርኛ", "ዘፈን", "1200-139F, 2D80-2DDF", "NotoSansEthiopic|Noto Sans Ethiopic|0.96;NotoSerifEthiopic|Noto Serif Ethiopic|0.96"),
        };

        static readonly Dictionary<int, FontFamily> made = new Dictionary<int, FontFamily>();
        static string han = "hani"; // which language's font draws Chinese characters: depends on the language of the song

        public static int Stamp { get; private set; } // increases whenever the font changes; checked by code that caches letter shapes
        public static Script[] Scripts { get { return scripts; } }
        public static int Count { get { return main.Length; } }
        public static string NameOf(int i) { return i == ArchivoBlack ? "Archivo Black" : main[i].Name.Replace(" 18pt", ""); }
        const int ArchivoBlack = 19;
        // Fine strokes: a thick outline would fill the letters.
        public static bool Thin(int i) { return main[i].Here && Array.IndexOf(new[] { "Caveat", "DancingScript", "GreatVibes", "CormorantGaramond", "KaushanScript", "Lobster", "Pacifico" }, main[i].Folder) >= 0; }
        public static double Size(int i) { return main[i].Here ? main[i].Size : 1; }
        static string Root { get { return Path.Combine(Path.GetDirectoryName(typeof(Faces).Assembly.Location), "fonts"); } }

        static Face[] Parse(string all)
        {
            var r = new List<Face>();
            foreach (string s in all.Split(';'))
            {
                string[] p = s.Split('|');
                r.Add(new Face { Folder = p[0], Name = p[1], Size = double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) });
            }
            return r.ToArray();
        }

        static Script Make(string key, string title, string sample, string range, string fonts) { return new Script { Key = key, Title = title, Sample = sample, Range = range, Fonts = Parse(fonts) }; }

        // Sample on the settings screen: the font alone.
        public static FontFamily Alone(Face f) { return new FontFamily(f.Here ? f.Target + ", " + Usual : Usual); }
        public static FontFamily Alone(int i) { return Alone(main[i]); }

        // spin: which font the other scripts take, for random fonts; -1: the chosen ones.
        public static FontFamily Of(int i, int spin = -1)
        {
            FontFamily f;
            int key = i + (spin + 1) * 1000;
            if (made.TryGetValue(key, out f)) return f;
            FontFamily own = Alone(i);
            f = new FontFamily { LineSpacing = own.LineSpacing, Baseline = own.Baseline };
            f.FamilyNames[XmlLanguage.GetLanguage("en-us")] = "Sozler";
            double back = 1 / Size(i); // keep the main font's size correction from resizing the other scripts
            foreach (Script s in scripts)
            {
                string range = s.Key == han ? (s.Range.Length > 0 ? s.Range + ", " : "") + "2E80-2FDF, 3000-303F, 3400-4DBF, 4E00-9FFF, F900-FAFF" : s.Range;
                Face pick = s.Fonts[spin < 0 ? s.Picked : spin % s.Fonts.Length];
                if (range.Length == 0 || !pick.Here) continue;
                f.FamilyMaps.Add(new FontFamilyMap { Unicode = range.Replace(" ", ""), Target = pick.Target + ", " + Usual, Scale = pick.Size * back });
            }
            f.FamilyMaps.Add(new FontFamilyMap { Target = own.Source });
            return made[key] = f;
        }

        public static void Touch() { made.Clear(); Stamp++; }

        public static void Pick(Script s, int i) { s.Picked = i; Touch(); }

        // Looks at the language of the song: Chinese characters in Japanese and Korean songs use that language's font. true if it changed.
        public static bool Read(IEnumerable<string> lines)
        {
            int kana = 0, hangul = 0;
            foreach (string l in lines) foreach (char c in l) { if (c >= 0x3041 && c <= 0x30FF) kana++; else if (c >= 0xAC00 && c <= 0xD7A3) hangul++; }
            string now = kana > 5 && kana >= hangul ? "kana" : hangul > 5 ? "hang" : "hani";
            if (now == han) return false;
            han = now;
            Touch();
            return true;
        }

        // Form in the settings file: "arab=Amiri;thai=Itim". Only changed ones are written.
        public static string Choices
        {
            get
            {
                var r = new List<string>();
                foreach (Script s in scripts) if (s.Picked > 0) r.Add(s.Key + "=" + s.Fonts[s.Picked].Folder);
                return string.Join(";", r.ToArray());
            }
            set
            {
                foreach (string part in value.Split(';'))
                    foreach (Script s in scripts)
                        for (int i = 0; i < s.Fonts.Length; i++)
                            if (part == s.Key + "=" + s.Fonts[i].Folder) s.Picked = i;
                Touch();
            }
        }
    }
}