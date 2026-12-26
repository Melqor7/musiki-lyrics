// Recognizes color words in lyrics (25+ languages). The same spelling can mean something else in another language,
// so the language of the song is detected first; entries starting with ! count only if the song is in that language.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public class Tint
    {
        public Brush Fill;  // color of the sung part
        public Brush Light; // light spreading around it
        public Color Glow;
        public bool Shines;
    }

    public static class Tints
    {
        // ---- Colors ----

        static readonly Dictionary<string, Tint> Palette = new Dictionary<string, Tint>
        {
            { "", Make(0xA88BFF, 0xA88BFF, false) },
            { "red", Make(0xFF4646, 0xFF2020, true) },
            { "crimson", Make(0xE0304E, 0xC8102E, true) },
            { "orange", Make(0xFF9A3C, 0xFF7A00, true) },
            { "yellow", Make(0xFFE14A, 0xFFD000, true) },
            { "gold", Make(0xFFCF5A, 0xFFB000, true) },
            { "green", Make(0x56E07E, 0x18D050, true) },
            { "turquoise", Make(0x4FE3D8, 0x00D0C0, true) },
            { "blue", Make(0x5AA9FF, 0x1E80FF, true) },
            { "navy", Make(0x5B78E8, 0x2A48D0, true) },
            { "purple", Make(0xC27BFF, 0x9A30FF, true) },
            { "pink", Make(0xFF86C2, 0xFF4FA8, true) },
            { "brown", Make(0xC98F5E, 0xA8652E, true) },
            { "gray", Make(0xB4BAC6, 0x98A0B0, true) },
            { "silver", Make(0xDDE4F0, 0xC8D8F8, true) },
            { "white", Make(0xFFFFFF, 0xFFFFFF, true) },
            { "black", Make(0x0B0B10, 0xF0F0FF, true) }, // black cannot glow: black text with a white halo around it
            { "fire", Make(0xFF9A3C, 0xFF5A00, true) },
            { "love", Make(0xFF7BB5, 0xFF3F8E, true) },
            { "water", Make(0x5AB9FF, 0x1E90FF, true) },
            { "ice", Make(0x9AE8FF, 0x60D0FF, true) },
            { "sun", Make(0xFFD14A, 0xFFB800, true) },
            { "rainbow", Rainbow() },
        };

        static Color Rgb(int c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }

        static Tint Make(int fill, int glow, bool shines)
        {
            Brush f = new SolidColorBrush(Rgb(fill)), l = new SolidColorBrush(Rgb(glow));
            f.Freeze(); l.Freeze();
            return new Tint { Fill = f, Light = l, Glow = Rgb(glow), Shines = shines };
        }

        static Tint Rainbow()
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            int[] c = { 0xFF4646, 0xFF9A3C, 0xFFE14A, 0x56E07E, 0x5AA9FF, 0xC27BFF };
            for (int i = 0; i < c.Length; i++) b.GradientStops.Add(new GradientStop(Rgb(c[i]), i / 5.0));
            b.Freeze();
            return new Tint { Fill = b, Light = b, Glow = Colors.White, Shines = true };
        }

        // ---- Dictionary: language / color / patterns ----

        // Turkish suffixes: maviye, mavisi, mavilerin, kırmızıyla...
        const string TrEnd = "(?:l[ae]r)?(?:y?[ıiuü]|s[ıiuü]|y?[ae])?(?:m|n|m[ıiuü]z|n[ıiuü]z)?(?:n?d[ae]n?|t[ae]n?|n?[ıiuü]n?|[ae]|yl[ae])?";
        const string DeEnd = "(?:e|er|es|en|em)?";
        const string RuEnd = "(?:ый|ий|ой|ая|яя|ое|ее|ые|ие|ого|его|ому|ему|ым|им|ом|ем|ую|юю|ых|их|ыми|ими|ою|ої|а|о|ы|і|я|є|е)";
        const string PlEnd = "(?:y|i|a|e|ie|ego|iego|ej|iej|ą|ą|ych|ich|ym|im|emu|iemu)";

        static readonly string[] Table =
        {
            "tr/red/kırmızı~ kıpkırmızı~ kızıl~ al", "tr/crimson/bordo~ vişneçürüğü", "tr/orange/turuncu~", "tr/yellow/sarı~ sapsarı~", "tr/gold/!altın altından altınlar~",
            "tr/green/yeşil~ yemyeşil~", "tr/turquoise/turkuaz~ camgöbeği", "tr/blue/mavi~ masmavi~", "tr/navy/lacivert~", "tr/purple/!mor~ mosmor~ eflatun~ !lila~ menekşe~", "tr/pink/pembe~ pespembe~ toz-pembe",
            "tr/brown/kahverengi~", "tr/gray/!gri~ gümüşi", "tr/silver/gümüş~", "tr/white/beyaz~ bembeyaz~ !ak", "tr/black/siyah~ simsiyah~ !kara kapkara~ !karanlık~", "tr/rainbow/gökkuşağı~ rengarenk renk renkler~ renkli renklerle renkten renkte renksiz reng(?:i|im|in|imiz|iniz)(?:n?[ei]|n?d[ae]n?|n?in|yle)? renge",
            "tr/fire/!ateş~ !alev~ !yanıyor !yanıyorum !yanar !yandım !yangın~", "tr/love/!aşk~ !sevgi~ !sevgilim !kalp~ !kalbim !kalbin !kalbi !kalbime !seviyorum !sevdim", "tr/water/!deniz~ !yağmur~", "tr/ice/!buz~ !kar !kış", "tr/sun/!güneş~",

            "en/red/!reds? redder scarlet ruby", "en/crimson/crimson burgundy maroon", "en/orange/orange amber", "en/yellow/yellow", "en/gold/gold golden", "en/green/greener greens? emerald", "en/turquoise/turquoise teal cyan",
            "en/blue/blue blues bluer azure sapphire", "en/navy/navy indigo", "en/purple/purple violet lavender lilac magenta", "en/pink/pink !roses? rosy", "en/brown/brown bronze chestnut", "en/gray/gr[ae]y", "en/silver/silver silvery",
            "en/white/white whiter ivory", "en/black/black blacker ebony", "en/rainbow/rainbows? colou?rs? colou?rful colou?red multicolou?red",
            "en/fire/!fires? !burn !burning !burns !flames? !hot", "en/love/!love !lover !heart !hearts", "en/water/!sea !ocean !rain !water", "en/ice/!ice !cold !snow !frozen", "en/sun/!sun !sunshine !sunlight",

            "es/red/roj[oa]s? colorad[oa]s? escarlatas?", "es/crimson/carmes[ií] granate", "es/orange/naranjas? anaranjad[oa]s?", "es/yellow/amarill[oa]s?", "es/gold/dorad[oa]s? !oro", "es/green/verdes?", "es/turquoise/turquesas?", "es/blue/azul(?:es)? celestes?",
            "es/purple/morad[oa]s? púrpuras? violetas? lila", "es/pink/rosad[oa]s? !rosas?", "es/brown/marr[oó]n(?:es)?", "es/gray/gris(?:es)?", "es/silver/platead[oa]s? !plata", "es/white/blanc[oa]s?", "es/black/negr[oa]s?", "es/rainbow/arco[ií]ris color(?:es)? colorid[oa]s?",

            "pt/red/vermelh[oa]s?", "pt/orange/laranjas? alaranjad[oa]s?", "pt/yellow/amarel[oa]s?", "pt/gold/dourad[oa]s? !ouro", "pt/green/verdes?", "pt/blue/azu(?:l|is)", "pt/purple/rox[oa]s?", "pt/pink/!rosas? cor-de-rosa", "pt/brown/marrom marrons castanh[oa]s?",
            "pt/gray/cinzas? cinzent[oa]s?", "pt/silver/pratead[oa]s? !prata", "pt/white/branc[oa]s?", "pt/black/!pret[oa]s? negr[oa]s?", "pt/rainbow/arco-íris !cor !cores colorid[oa]s?",

            "fr/red/rouges? écarlates?", "fr/crimson/!bordeaux", "fr/orange/oranges?", "fr/yellow/jaunes?", "fr/gold/!or dorée?s?", "fr/green/!vert(?:e|s|es)?", "fr/turquoise/turquoise", "fr/blue/bleu(?:e|s|es)?", "fr/purple/violet(?:te|s|tes)? pourpres? mauves?", "fr/pink/!roses?",
            "fr/brown/marrons? !brun(?:e|s|es)?", "fr/gray/gris(?:e|es)?", "fr/silver/argentée?s?", "fr/white/!blanc(?:s|he|hes)? blanche", "fr/black/noir(?:e|s|es)?", "fr/rainbow/arc-en-ciel couleurs? coloré(?:e|s|es)?",

            "de/red/!rot^", "de/orange/!orange^", "de/yellow/gelb^", "de/gold/gold golden^", "de/green/grün^", "de/turquoise/türkis^", "de/blue/blau^", "de/purple/lila violett^", "de/pink/!rosa rosarot^ pink", "de/brown/braun^", "de/gray/grau^", "de/silver/silber silbern^",
            "de/white/weiße[rsnm]? schneeweiß^", "de/black/schwarz^", "de/rainbow/regenbogen !bunt^ farben? farbig^",

            "it/red/ross[oaie] scarlatt[oaie]", "it/orange/arancion[ei]", "it/yellow/giall[oaie]", "it/gold/dorat[oaie] !oro", "it/green/verd[ei]", "it/turquoise/turchese", "it/blue/!blu azzurr[oaie] celeste", "it/purple/!viola", "it/pink/!rosa", "it/brown/!marron[ei]",
            "it/gray/grigi[oae]? ", "it/silver/argent(?:o|at[oaie])", "it/white/bianc(?:o|a|hi|he)", "it/black/!ner[oaie]", "it/rainbow/arcobaleno color[ei] colorat[oaie]",

            "nl/red/!rood !rode", "nl/orange/oranje", "nl/yellow/!geel !gele", "nl/gold/!goud gouden", "nl/green/groene?", "nl/blue/blauwe?", "nl/purple/paarse?", "nl/pink/!roze", "nl/brown/!bruine? ", "nl/gray/grijze? grijs", "nl/silver/!zilver zilveren", "nl/white/!wit !witte", "nl/black/zwarte?", "nl/rainbow/regenboog kleur(?:en|rijk)?",
            "sv/red/röd[at]? rød[et]? ", "sv/yellow/!gul[ate]?", "sv/gold/!guld !gull", "sv/green/grön[at]? grøn[nt]?e? ", "sv/blue/blå[a]? blått", "sv/pink/!rosa", "sv/gray/grå[a]? ", "sv/silver/!silver !sølv", "sv/white/!vit[at]? hvite? hvide? hvidt", "sv/black/svart[ae]? !sorte?", "sv/rainbow/regnbåge regnbue !färg(?:er|en|erna)? !farver? !farger? ",
            "pl/red/czerwon%", "pl/orange/pomarańczow%", "pl/yellow/żółt%", "pl/gold/złot% złoto", "pl/green/zielon%", "pl/blue/niebiesk% błękitn%", "pl/purple/fioletow%", "pl/pink/różow%", "pl/brown/brązow%", "pl/gray/szar%", "pl/silver/srebrn%", "pl/white/biał%", "pl/black/czarn%", "pl/rainbow/tęcz[aęy] !kolor(?:y|u|ów|em|ami|ach)? kolorow%",
            "ro/red/roș(?:u|ie|ii)", "ro/yellow/galben[ăei]?", "ro/green/!verde", "ro/blue/albastr[uăie]", "ro/purple/!mov", "ro/gold/auri[ue]", "ro/white/!alb[ăie]?", "ro/black/negru neagr[ăe]", "ro/rainbow/curcubeu culoare culori(?:le)?",
            "hu/red/piros vörös", "hu/yellow/sárga", "hu/green/zöld", "hu/blue/kék", "hu/purple/!lila", "hu/pink/rózsaszín", "hu/gold/!arany", "hu/gray/szürke", "hu/silver/ezüst", "hu/brown/!barna", "hu/white/fehér", "hu/black/fekete", "hu/rainbow/szivárvány !szín(?:ek|es)?",
            "hr/red/crven[aoeiu]?", "hr/yellow/žut[aoeiu]?", "hr/green/!zelen[aoeiu]?", "hr/blue/!plav[aoeiu]?", "hr/purple/ljubičast[aoeiu]?", "hr/gold/zlatn[aoeiu]? !zlato", "hr/white/!bel[aoeiu] bijel[aoeiu]?", "hr/black/!crn[aoeiu]?",
            "id/red/merah", "id/orange/jingga", "id/yellow/kuning", "id/gold/!emas", "id/green/hijau", "id/blue/biru", "id/purple/ungu", "id/silver/!perak", "id/white/putih", "id/black/hitam", "id/rainbow/pelangi warna warna-warni",
            "vi/red/đỏ", "vi/yellow/vàng", "vi/green/xanh", "vi/purple/tím", "vi/pink/hồng", "vi/white/trắng", "vi/black/đen",
            "az/red/qırmızı", "az/green/yaşıl", "az/purple/bənövşəyi", "az/pink/çəhrayı", "az/black/!qara", "ku/red/!sor", "ku/blue/!şîn", "ku/green/!kesk", "ku/black/!reş", "ku/white/!spî",
            "in/red/!laal", "in/blue/neela neeli", "in/pink/gulabi", "in/black/kaala kaali", "in/white/safed",

            "ru/red/красн# ал# червон# рыж#", "ru/crimson/багров# бордов#", "ru/orange/оранжев#", "ru/yellow/ж[её]лт# жовт#", "ru/gold/золот# золотист# золото", "ru/green/зел[её]н#", "ru/turquoise/бирюзов#", "ru/blue/син# голуб# синева блакитн#", "ru/purple/фиолетов# лилов# сиренев# фіолетов#",
            "ru/pink/розов# рожев#", "ru/brown/коричнев#", "ru/gray/сер# сір#", "ru/silver/серебрян# серебрист# срібн# серебро", "ru/white/бел# біл# белоснежн#", "ru/black/ч[её]рн# чорн#", "ru/rainbow/радуга радуги радугу разноцветн# веселка цвет цвета цветов цветом цветами колір кольори",
            "el/red/κόκκιν(?:ο|η|ος|α|οι|ες)", "el/orange/πορτοκαλί", "el/yellow/κίτριν(?:ο|η|ος|α)", "el/gold/χρυσ(?:ό|ή|ός|ά|αφένιο)", "el/green/πράσιν(?:ο|η|ος|α)", "el/blue/μπλε γαλάζι(?:ο|α|ος) γαλανά?", "el/purple/μωβ μοβ", "el/pink/ροζ", "el/gray/γκρι", "el/silver/ασημ(?:ί|ένιο|ένια)", "el/white/άσπρ(?:ο|η|ος|α) λευκ(?:ό|ή|ός|ά)", "el/black/μαύρ(?:ο|η|ος|α|οι|ες)",
            "ar/red/أحمر حمراء احمر قرمز سرخ", "ar/orange/برتقالي نارنجی", "ar/yellow/أصفر صفراء اصفر زرد", "ar/gold/ذهبي ذهبية طلایی", "ar/green/أخضر خضراء اخضر سبز", "ar/turquoise/فيروزي فیروزه‌ای", "ar/blue/أزرق زرقاء ازرق آبی", "ar/purple/بنفسجي أرجواني بنفش", "ar/pink/وردي وردية صورتی",
            "ar/gray/رمادي خاکستری", "ar/silver/فضي فضية نقره‌ای", "ar/white/أبيض بيضاء ابيض سفید", "ar/rainbow/لون ألوان الوان رنگ رنگی رنگین‌کمان", "he/rainbow/צבע צבעים קשת", "hi/rainbow/रंग रंगों रंगीन इंद्रधनुष", "el/rainbow/χρώμα χρώματα", "vi/rainbow/màu", "az/rainbow/rəng rəngli", "in/rainbow/rang !rangeela", "hr/rainbow/!boja !boje",
            "ar/black/أسود سوداء اسود سیاه مشکی",
            "he/red/אדום אדומה אדומים", "he/yellow/צהוב צהובה", "he/gold/זהב", "he/green/ירוק ירוקה", "he/blue/כחול כחולה", "he/purple/סגול סגולה", "he/pink/ורוד ורודה", "he/white/לבן לבנה", "he/black/שחור שחורה",
            "hi/red/लाल", "hi/orange/नारंगी", "hi/yellow/पीला पीली पीले", "hi/gold/सुनहरा सुनहरी सुनहरे", "hi/green/हरा हरी", "hi/blue/नीला नीली नीले", "hi/purple/बैंगनी जामुनी", "hi/pink/गुलाबी", "hi/white/सफ़ेद सफेद", "hi/black/काला काली काले",
        };

        // Scripts that do not separate words with spaces or that attach suffixes: searched inside the text.
        static readonly string[][] Inside =
        {
            new[] { "pink", "ピンク", "桃色", "粉色", "粉红", "粉紅", "분홍", "핑크", "ชมพู" }, // 粉红 before 红
            new[] { "rainbow", "虹", "彩虹", "七色", "무지개", "สายรุ้ง", "颜色", "顏色", "色彩", "彩色", "カラー", "カラフル", "색깔", "컬러", "สีสัน" },
            new[] { "gold", "金色", "黄金", "金黄", "금빛", "황금", "สีทอง" },
            new[] { "silver", "銀色", "银色", "銀の", "은빛", "สีเงิน" },
            new[] { "gray", "灰色", "グレー", "회색", "잿빛", "สีเทา" },
            new[] { "brown", "茶色", "褐色", "棕色", "갈색", "สีน้ำตาล" },
            new[] { "orange", "オレンジ", "橙", "주황", "สีส้ม" },
            new[] { "red", "赤", "紅", "红", "빨간", "빨강", "빨갛", "붉은", "붉게", "สีแดง" },
            new[] { "blue", "青", "蒼", "蓝", "藍", "ブルー", "파란", "파랑", "파랗", "푸른", "สีฟ้า", "สีน้ำเงิน" },
            new[] { "yellow", "黄色", "黃色", "노란", "노랑", "노랗", "สีเหลือง" },
            new[] { "green", "緑", "绿", "綠", "초록", "녹색", "สีเขียว" },
            new[] { "purple", "紫", "보라색", "보랏빛", "สีม่วง" },
            new[] { "white", "白", "하얀", "하얗", "흰", "สีขาว" },
            new[] { "black", "黒", "黑", "검은", "검정", "까만", "까맣", "สีดำ" },
        };
        // Words that contain a color character but are not colors: to understand, funny, confession, youth...
        static readonly string[] NotColors = { "明白", "面白", "告白", "坦白", "空白", "白天", "白日", "青春", "青年", "赤ちゃん", "真っ赤な嘘", "黑客" };

        // ---- Language ----

        static readonly string[] Common =
        {
            "tr/bir ve bu ben sen seni beni bana sana için ne çok gibi değil var yok ama her o da de kadar daha gel artık böyle", "en/the you and i to it my me is in that your we of on don't i'm for be with all",
            "es/que de no la el y en mi yo tu te lo me un una es por con para como si", "pt/que não de eu você o a e em meu minha um uma é pra com se mais", "fr/je de la le et les tu que pas mon dans un une est pour moi toi des on ne", "de/ich und die der du das nicht ist mir mich dich ein wir es in mit auf so den",
            "it/che di non la il e un una mi ti io per sono più ma come con del nel sei", "nl/ik de het een en je niet van dat is me mijn met voor maar jij wat", "sv/jag och det att du en som är inte på i jeg det er ikke og til", "pl/nie się i w to na że ja mnie jest ty mi jak z co",
            "ro/și să nu de în mă te eu un că ce la mai cu e", "hu/a az nem és egy hogy ha én te is de csak mint", "hr/je i da ne se u na sam si ja ti mi sve što", "id/yang aku kau dan di tak ini itu kamu dengan untuk ku ada cinta", "vi/em anh là không và của một cho người yêu trong", "az/mən sən bir və bu üçün nə var deyil", "ku/ez tu min te li ji bi di dil", "in/hai mein tera mera dil ke ki ka na tu",
        };
        static readonly Dictionary<string, HashSet<string>> CommonWords = Common.ToDictionary(x => x.Substring(0, 2), x => new HashSet<string>(x.Substring(3).Split(' ')));

        public class Rule { public string Language, Color; public Regex Safe, Own; }
        static readonly List<Rule> Rules = Table.Select(x => Parse(x, false)).ToList();
        static readonly Dictionary<string, Tint> Known = new Dictionary<string, Tint>(); // those found for this song

        public static string Language { get; private set; }

        // onlyOwn: every word counts only if the song is in that language
        // A final k softens before a vowel in Turkish: uçak, uçağım.
        public static Rule Parse(string row, bool onlyOwn)
        {
            string[] p = row.Split(new[] { '/' }, 3);
            var words = p[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => Regex.Replace(w, "([aeıioöuü][^aeıioöuü~]*[aeıioöuü])k~", "$1(?:k|ğ(?=[aeıiuü]))~").Replace("~", TrEnd).Replace("^", DeEnd).Replace("#", RuEnd).Replace("%", PlEnd)).ToList();
            return new Rule { Language = p[0], Color = p[1], Safe = Any(words.Where(w => !onlyOwn && w[0] != '!')), Own = Any(words.Select(w => w.TrimStart('!'))) };
        }

        static Regex Any(IEnumerable<string> words)
        {
            string all = string.Join("|", words);
            return all.Length == 0 ? null : new Regex("^(?:" + all + ")$", RegexOptions.CultureInvariant);
        }

        // Called for a new song: detects the language of the lyrics from the most frequent small words.
        public static void Learn(IEnumerable<string> lines)
        {
            Known.Clear();
            var score = CommonWords.Keys.ToDictionary(k => k, k => 0);
            int turkish = 0; bool azeri = false; // ı and ğ: for short Turkish songs with few small words
            foreach (string line in lines)
                foreach (string w in line.Split(' '))
                {
                    string x = Lower(w);
                    if (x.IndexOf('ı') >= 0 || x.IndexOf('ğ') >= 0) turkish++;
                    if (x.IndexOf('ə') >= 0) azeri = true;
                    foreach (var c in CommonWords) if (c.Value.Contains(x)) score[c.Key]++;
                }
            var best = score.OrderByDescending(x => x.Value).First();
            Language = best.Value >= 3 ? best.Key : turkish >= 3 && !azeri ? "tr" : "";
        }

        static readonly char[] Edges = " .,!?;:\"'()[]{}…-“”‘’«»¿¡、。，！？~*".ToCharArray();

        static string Lower(string w) { return w.Trim(Edges).Replace("İ", "i").Replace('’', '\'').ToLowerInvariant(); }

        public static Tint Of(string text)
        {
            Tint t;
            if (Known.TryGetValue(text, out t)) return t;
            string name = "";
            foreach (string w in text.Split(' '))
            {
                name = Find(w);
                if (name.Length > 0) break;
            }
            return Known[text] = Palette[name];
        }

        // Color of a word on screen: that color for a color word, the main color of the effect if it has one. This way both look like one color.
        public static Tint Word(string text)
        {
            Tint t = Of(text);
            if (t != Palette[""]) return t;
            string kind = Effects.Find(text);
            if (kind.Length == 0) return Plain;
            int hue = Effects.HueOf(kind);
            return Own(hue);
        }

        static readonly Dictionary<int, Tint> ByHue = new Dictionary<int, Tint>();

        static string Find(string word)
        {
            string x = Lower(word);
            if (x == "色" || x == "いろ" || x == "색") return "rainbow";
            return Match(Rules, Inside, word);
        }

        // What the word maps to in the table (name of a color or effect); empty if none.
        public static string Match(List<Rule> rules, string[][] inside, string word)
        {
            string raw = word.Trim(Edges), x = Lower(word);
            if (x.Length == 0) return "";
            if (x[0] > 0x0DFF && x.Length <= 12)
            {
                foreach (string no in NotColors) x = x.Replace(no, "");
                foreach (string[] c in inside)
                    for (int i = 1; i < c.Length; i++) if (x.Contains(c[i])) return c[0];
                return "";
            }
            var forms = new List<string> { x };
            if (Language == "tr" || Language == "az") forms.Add(raw.Replace('I', 'ı').Replace("İ", "i").ToLowerInvariant()); // KIRMIZI
            int cut = x.IndexOf('\'');
            if (cut > 0) { forms.Add(x.Substring(0, cut)); if (cut <= 2) forms.Add(x.Substring(cut + 1)); } // Mavi'nin, l'or
            if (x.StartsWith("ال", StringComparison.Ordinal)) forms.Add(x.Substring(2));
            foreach (Rule r in rules)
                if (r.Language == Language && r.Own != null && forms.Any(f => r.Own.IsMatch(f))) return r.Color;
            foreach (Rule r in rules)
                if (r.Language != Language && r.Safe != null && forms.Any(f => r.Safe.IsMatch(f))) return r.Color;
            return "";
        }

        public static Tint Plain { get { return Scene.On || Scene.OwnFill >= 0 ? Own(Scene.Sung) : Palette[""]; } }

        public static Tint Own(int hue)
        {
            Tint t;
            if (!ByHue.TryGetValue(hue, out t)) ByHue[hue] = t = Make(hue, hue, false);
            return t;
        }
    }
}
