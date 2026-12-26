// Effects for common words: police -> siren, song -> notes, search -> magnifying glass...
// Every frame is computed only from the song position: freezes on pause, follows seeking.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MusikiLyrics
{
    public class LiveEffect
    {
        public string Kind, Text = "";
        public FontFamily Font;
        public Rect Word;      // place of the word on screen
        public double Age, Span; // seconds since it started, and how many seconds the word lasts
        public int Seed;
        public double Seen = 1; // fades out together with the leaving line
    }

    // The motion applied to the word itself.
    public struct Pose { public double X, Y, Turn, Size; }

    public static partial class Effects
    {
        public const double Linger = 0.9; // time for the particles to disappear after the word ends

        // ---- Dictionary: language / effect / patterns (~ : Turkish noun suffixes, ! : only if the song is in that language) ----

        static readonly string[] Table =
        {
            "en/snap/snaps? snapping snappin fingersnaps? finger-snaps?", "tr/snap/şıklat\\w* şıkırdat\\w*", "de/snap/schnipsen? schnipse",
            "tr/nazar/maşallah~ masallah~ maşşallah maaşallah nazar~ nazarlık~ nazarlığ\\w*", "en/nazar/mashallah masha\\w?allah", "de/nazar/maşallah mashallah maschallah", "fr/nazar/mashallah machallah", "ar/nazar/ماشاءالله ماشالله",
            "tr/voice/ses~ sesler~ sesli", "en/voice/voices? sounds? noises?", "es/voice/voz voces sonidos? ruidos?", "fr/voice/voix", "de/voice/stimmen? geräusche?", "it/voice/!voc[ei]", "pt/voice/voz vozes", "ru/voice/голос\\w*", "nl/voice/!stem !stemmen", "el/voice/φων[ήέ]ς?", "ar/voice/صوت صوتك",
            "tr/honey/bal bal[ıa] balda baldan balla balım(?:sın)? balın balsın ballar~ ballı", "en/honey/honeys?", "es/honey/miel", "fr/honey/miel", "de/honey/honig", "it/honey/miele", "pt/honey/!mel", "nl/honey/honing", "sv/honey/honung", "pl/honey/miód miod(?:u|em|zie)", "hu/honey/méz", "ru/honey/м[её]д(?:а|ом|у)? медов\\w*", "el/honey/μέλι", "ar/honey/عسل العسل",
            "tr/dice/zar~ zarlar~", "en/dice/dice", "es/dice/dados", "pt/dice/!dados", "fr/dice/!dés", "de/dice/würfeln?", "it/dice/!dadi", "nl/dice/dobbelst\\w+", "ru/dice/!кубик\\w*", "el/dice/ζάρια?", "ar/dice/نرد النرد",
            "en/onering/rings? frodo gollum sauron mordor", "ru/onering/кольц[оае]", "tr/superman/süpermen~ süperman~ superman~", "en/superman/superman supergirl", "ru/superman/супермен\\w*", "tr/hulk/hulk~", "en/hulk/hulk", "ru/hulk/халк",
            "tr/hero/kahraman~ kahramanlar~ hero", "en/hero/hero heroes heroic superhero superheroes heroine", "es/hero/héroes? heroínas?", "fr/hero/héros héroïnes?", "de/hero/!helden? !held heldin", "it/hero/!ero[ei]", "pt/hero/heróis? heroínas?", "ru/hero/геро[йяюие]\\w* героем", "nl/hero/!helden? !held", "pl/hero/bohater\\w*", "el/hero/ήρωας ήρωες ήρωα", "ar/hero/بطل البطل أبطال",
            "tr/thor/thor~", "en/thor/thor mjolnir mjölnir", "ru/thor/!тор !тора", "tr/loki/loki~", "en/loki/loki", "ru/loki/!локи", "tr/zeus/zeus~", "en/zeus/zeus olympus", "ru/zeus/зевс\\w*", "el/zeus/δίας", "pl/zeus/zeusa?",
            "tr/ironman/ironman~", "en/ironman/iron-?man", "tr/spider/örümcek~ örümcekler~ örümce[ğ]\\w*", "en/spider/spiders? spider-?man cobwebs? spiderwebs?", "es/spider/arañas?", "fr/spider/araignées?", "de/spider/spinne", "it/spider/ragn[oi]", "pt/spider/aranhas?", "ru/spider/паук паука пауки", "el/spider/αράχνη",
            "en/batman/batman", "tr/batman/yarasa~ yarasalar~", "ru/batman/бэтмен\\w*", "tr/trident/poseidon~", "en/trident/poseidon trident", "fr/trident/poséidon", "ru/trident/посейдон\\w*", "el/trident/ποσειδώνας", "tr/medusa/medusa~", "en/medusa/medusa gorgon", "fr/medusa/méduse", "ru/medusa/горгон\\w*", "el/medusa/μέδουσα",
            "tr/zombie/zombi~ zombiler~", "en/zombie/zombies? undead", "es/zombie/zombis", "pt/zombie/zumbis?", "ru/zombie/зомби", "el/zombie/ζόμπι", "ar/zombie/زومبي",
            "tr/robot/robot~ robotlar~ robotik", "en/robot/robots? robotic androids? cyborgs?", "de/robot/roboter[ns]?", "pt/robot/robôs?", "pl/robot/roboty", "hu/robot/robotok", "ru/robot/робот\\w*", "el/robot/ρομπότ", "ar/robot/روبوت",
            "tr/paradise/cennet~ cennetler~", "en/paradise/heavens? heavenly paradise", "es/paradise/paraísos?", "fr/paradise/paradis", "de/paradise/paradies", "it/paradise/paradiso", "ru/paradise/рай рая раю раем", "pl/paradise/!raj !raju !rajem", "nl/paradise/paradijs !hemel", "hu/paradise/mennyország\\w*", "sv/paradise/paradiset", "el/paradise/παράδεισο\\w*", "ar/paradise/الجنة جنة",
            "tr/hell/cehennem~ cehennemler~", "en/hell/!hell hellfire", "es/hell/infiernos?", "fr/hell/enfers?", "de/hell/hölle", "it/hell/inferno", "ru/hell/ад аду адом", "pl/hell/piekł[oaue]\\w* piekle", "nl/hell/!hel", "hu/hell/pokol\\w* pokl\\w*", "sv/hell/helvete\\w*", "el/hell/κόλαση\\w*", "ar/hell/جهنم الجحيم",
            "tr/police/polis~ siren~ polisler~ karakol~", "tr/music/şarkı~ müzik~ müzi[ğk]\\w* nota~ melodi~ türkü~ gitar~ piyano~ keman~ beste~ şarkılar~ ezgi~ davul~",
            "tr/love/aşk~ aşık~ âşık~ sevgi~ sevgili~ sevda~ kalp~ kalpli kalpsiz\\w* kalb[ie]\\w* yüre[kğ]\\w* sevi?yor\\w* seviyorum sevdim sevdiğim", "tr/kiss/öp\\w* buse~ dudak~ duda[ğ]\\w*",
            "tr/cigar/sigara~ sigaralar~ tütün~ izmarit~", "tr/smoke/duman~ dumanlar~", "tr/fog/sis~ sisler~ sisli pus~ puslu", "tr/cloud/bulut~", "tr/coffee/kahve~ kahveler~ espresso~ latte~", "tr/tea/çay~ çaylar~ demli~", "tr/search/ara aramak arıyor\\w* aradı\\w* ararım arar ararken ararsan bul buldu\\w* bulur\\w* bulama\\w* bulmak bulsam bulaca\\w* nerede nerdesin neredesin",
            "tr/tear/ağla\\w* gözyaş\\w* ağlı?yor\\w* hüzün~ hüzn\\w*", "tr/rain/yağmur~ yağıyor\\w*", "tr/snow/kar karlar\\w* karda kardan karlı kartanesi kardanadam kış~", "tr/cold/soğuk~ soğuklar~ soğu[ğ]\\w* soğudu\\w* üşü\\w* buz~ buzlar~ donuyor\\w* dondu\\w* ayaz~", "tr/hot/sıcak~ sıcaklar~ sıca[ğ]\\w* sıcacık ısın\\w* ısıt\\w* terle\\w*", "tr/fire/ateş~ alev~ yan yanmak yanma yanmam yanmaz\\w* yanmış\\w* yanıyo\\w* yanar\\w* yanarken yandı\\w* yandık\\w* yanan\\w* yanaca\\w* yansın\\w* yansam yansa yanayım yanalım yanarak yanık~ yangın~ yak yakmak yakma yakar\\w* yakan\\w* yakaca\\w* yaksın yakıyo\\w* yaktı\\w* yaktın\\w* tutuş\\w* kül küller\\w*",
            "tr/star/yıldız~ yıldızlar~", "tr/soul/ruh~ ruhlar~ ruhsuz\\w* ruhani", "en/soul/souls? spirits?", "es/soul/!almas? espíritus?", "fr/soul/!âmes? !esprits?", "de/soul/seelen?", "it/soul/!anima !anime !spiriti?", "pt/soul/!almas? espíritos?", "ru/soul/душа души душе душу душой душою душам душами душах", "pl/soul/!dusz[aęyąo]", "nl/soul/!ziel !zielen", "ar/soul/روح الروح روحي أرواح", "tr/universe/evren~ evrenler~ evrensel k[aâ]inat~ kozmos~ kozmik galaksi~ galaksiler~ samanyolu\\w* uzay~", "en/universe/univers(?:e|es|al) galax(?:y|ies) cosmos cosmic", "tr/donkey/!apo~", "tr/spark/kıvılcım~ kıvılcımlar~", "en/spark/sparks?", "tr/life/hayat~ hayatlar~ yaşam~ yaşamlar~ ömür~ ömürler~ ömr\\w*", "en/life/life lifetime", "tr/doom/kıyamet~ kıyametler~ mahşer~", "en/doom/apocalypse apocalyptic armageddon doomsday", "tr/sky/gökyüzü\\w* gök gökler\\w* göğ[eü]\\w* sema~", "tr/day/gün~ günler~ gündüz~ gündüzler~ bugün~ günaydın", "tr/moon/ay gece~ geceler~ geceleyin akşam~ akşamüstü karanlık~ karanlı[ğ]\\w* dolunay~ mehtap mehtab\\w* ayışığı", "tr/sun/güneş~ ışık~ ışı[ğ]\\w* sabah~ sabahleyin gündoğumu şafak~ aydınlı\\w*", "tr/phone/telefon~ telefonu\\w* zil~ alo", "tr/letter/mektup~ mektub\\w*", "tr/message/mesaj~ mesajlar~ sms~", "es/message/mensajes?", "pt/message/mensage(?:m|ns)", "fr/message/!messages?", "de/message/nachricht", "it/message/messaggi[oi]?", "ru/message/сообщени\\w*", "nl/message/bericht(?:en|je|jes)?", "tr/news/haber~ gazete~ gazeteci~ manşet~ müjde~", "es/news/noticias? periódicos?", "fr/news/!journal journaux", "de/news/nachrichten zeitung(?:en)?", "it/news/notizi[ae] giornal[ei]", "pt/news/notícias? jornal jornais", "ru/news/новост\\w* газет\\w*", "nl/news/nieuws krant(?:en)?", "pl/news/wiadomości gazet\\w*", "id/news/!berita", "el/news/εφημερίδ\\w* ειδήσεις",
            "es/letter/!cartas?", "pt/letter/!cartas?", "fr/letter/lettres?", "de/letter/!briefe?", "it/letter/letter[ae]", "ru/letter/письм\\w*", "nl/letter/!brief !brieven",
            "tr/break/kırık~ kırıl\\w* kırdı\\w* kırar\\w* kırma paramparça parça~ yıkıl\\w* yıktı\\w*", "tr/money/para~ paralar~ zengin~ milyon~ dolar~ lira~", "tr/speed/koş koşar\\w* koştu\\w* koşuyor\\w* kaçar\\w* kaçtı\\w* kaçıyor\\w* hızlı araba~ yol~ yollar~ gaz",
            "tr/fly/uç uçuyor\\w* uçar\\w* uçtu\\w* uçmak uçma uçmam uçsam uçsak uçalım uçurtma~ uçak~", "tr/wings/kanat~ kanad\\w*", "tr/bird/kuş~ martı~ serçe~ güvercin~", "tr/wind/rüzg[aâ]r~ fırtına~ esiyor\\w* eser", "tr/bolt/şimşek~ yıldırım~ elektrik~", "tr/bang/silah~ kurşun~ tabanca~ bomba~ patla\\w*",
            "tr/clock/saat~ saatler~ zaman~ dakika~ saniye~ yıllar~ bekle\\w*", "tr/party/dans~ oyna\\w* parti~ eğlen\\w* bayram~ düğün~", "tr/drink/şarap~ şarab\\w* rakı~ bira~ içki~ içkili viski~ votka~ tekila~ şampanya~ kadeh~ kade[hğ]\\w* meyhane~ alkol~ alkollü içiyor\\w* içelim şerefe", "tr/drink/bar barda bardan bara barlar~ barmen~ bardak~ barda[ğ]\\w*", "tr/bard/bard bardı bardın bardlar\\w* bard'\\w* ozan~ ozanlar~", "en/bard/bards? minstrels? troubadour", "tr/death/ölüm~ ölümler~ ölümsüz\\w* ölmek ölme ölmem ölmez\\w* öldü(?!r)\\w* ölür\\w* ölen ölece\\w* ölmü[şs]\\w* ölse\\w* ölesiye öleyim ölüyor\\w* ölü ölüler~ mezar~ tabut~ cenaze~ ecel~ azrail~ kefen~", "tr/drunk/sarhoş~ sarhoşu\\w* sarhoşluk~ ayyaş~ dumanlı çakırkeyif",
            "tr/petal/çiçek~ çiçe[ğ]\\w* çiçekler~ bahar~ bahçe~", "tr/eye/göz~ gözler~ bak baktı\\w* bakıyor\\w* bakar\\w* bakış\\w* gör gördü\\w*", "tr/wave/deniz~ dalga~ dalgalar~ okyanus~ sahil~ gemi~ yüz(?:üyor\\w*|erken)",
            "tr/sleep/uyku~ uyuyor\\w* uyur\\w* uyudu\\w* uyuma\\w* uyu yorgun~", "tr/dream/düş düşü düşüm düşümü düşüme düşümde düşümden düşümle düşümün düşünde düşünden düşümüz\\w* düşte düşten düşle\\w* rüya~ rüyalar~ hülya~ hülyalar~ hülyalı~ hayal~ hayaller~ dilek~", "tr/hope/umut~ umud\\w*", "tr/crown/kral~ krallar~ krallı[kğ]\\w* kraliçe~ kraliçeler~ prenses~ taç taçlar\\w* tacı\\w*", "tr/god/tanrı~ allah~ rabbim\\w* ilahi ilahım kutsal~ dua~ duam\\w*", "tr/rap/rap rapçi~ mikrofon~", "tr/rock/rak rakçı~", "tr/jazz/caz~ saksafon~", "tr/techno/tekno elektronik", "tr/kill/öldür\\w* katil~ katiller~ cinayet~", "en/kill/kill(?:s|ed|ing|er|ers)? murder(?:s|ed|er|ers)? assassins?", "es/kill/!matar !mato !matas asesin\\w*", "fr/kill/!tuer !tue !tué tueurs? meurtres?", "de/kill/töten tötet getötet mörder !mord", "it/kill/uccid\\w* ucciso", "pt/kill/!matar !matou assassin[oa]s?", "ru/kill/уби(?:ть|л|ла|ли|вать|ваешь|вает|йца|йцы|йство) убей", "tr/torture/işkence~ işkenceler~ eziyet~", "en/torture/tortur(?:e|es|ed|ing) torment\\w*", "es/torture/torturas? tormento", "de/torture/folter\\w* !qual !qualen", "ru/torture/пытк\\w* мучи\\w* мучен\\w*", "tr/poison/zehir~ zehirler~ zehirli\\w* zehirle\\w* zehirsiz\\w* zehr[ie]\\w* zıkkım~", "az/poison/zəhər\\w*", "en/poison/poison(?:s|ed|ous|ing)? venom venomous toxic toxins?", "es/poison/venenos? venenos[oa]s? tóxic[oa]s?", "fr/poison/!poisons? venin toxiques? empoisonn\\w*", "de/poison/!gift giftig\\w* vergift\\w*", "it/poison/velen[oi] velenos[oa] tossic[oa]", "pt/poison/venenos? tóxic[oa]s?", "ru/poison/яд яда яду ядом ядовит\\w* отрав\\w*", "pl/poison/trucizn\\w*", "nl/poison/vergif vergiftig\\w*", "ar/poison/السم سموم", "tr/chem/kimya~ kimyasal~ kimyasallar~ kimyager~ formül~ deney~ molekül~", "tr/angel/mele[kğ]\\w*", "tr/devil/şeytan~ şeytanlar~ günah~ günahlar~ günahk[aâ]r~ günahk[aâ]rlar~", "tr/bye/elveda hoşçakal hoşça veda~ güle",
            "tr/shake/kork\\w* titre\\w* deprem~", "tr/crazy/deli deliler\\w* delisi\\w* deliy\\w* delir\\w* çılgın~ divane~", "tr/shout/bağır\\w* çığlık~ haykır\\w* seslen\\w*", "tr/quiet/sus sustu\\w* susma\\w* sessiz\\w*", "tr/drop/düştü\\w* düşer\\w* düşüyor\\w* düşsem düşen",
            "tr/diamond/elmas~ pırlanta~ inci~", "tr/onering/yüzük~ yüzükler~", "tr/gleam/güzel~ güzeller~ güzelim güzelli\\w* parla\\w* parlı?yor\\w* harika~ mükemmel~ muhteşem~ kusursuz~ şahane~ olağanüstü eşsiz~ büyüleyici~", "tr/magic/büyü büyüsü\\w* büyünün büyüyle büyülü büyülen\\w* büyüled\\w* büyüler sihir~ sihr\\w* sihirli sihirbaz~ tılsım~ tılsımlı fantastik~ fantezi~ masal~ masallar~ peri~ periler~ mucize~ mucizeler~", "tr/camera/fotoğraf~ resim~ resmin\\w* film~", "tr/world/dünya~ dünyalar~ cihan~ [aâ]lem~ evren~ yeryüzü\\w*", "tr/butterfly/kelebek~ kelebe[ğ]\\w*", "tr/smile/gülümse\\w* gülüyor\\w* güldü\\w* gülüş\\w* mutlu\\w*", "tr/drip/kan kanı kanım kanımı\\w* kanın kanında\\w* kanla kanlar\\w* kanda kandan kanıyor\\w* kanlı yara~",
            "tr/pulse/nabız nabz\\w* doktor~ hastane~ nefes~", "tr/jail/hapis~ hapishane~ zindan~ parmaklık~ tutsak~ esir~ mahkum~ mahkûm~",

            "en/police/police cops? sirens?", "en/music/music songs? sing singing sings sang melody melodies guitars? piano violin drums? radio beats? rhythm", "en/love/love loved loves lovers? loving hearts? !baby", "en/kiss/kiss kisses kissed kissing lips",
            "en/cigar/smoking smoked cigarettes? cigars? tobacco", "en/smoke/smok(?:e|es|ey|y)", "en/fog/fog foggy mist misty haze hazy", "en/cloud/clouds?", "en/coffee/coffee espresso latte", "en/tea/!tea", "en/search/search searching searched !find finding !found !seek seeking !where", "en/tear/cry crying cried cries tears? teardrops? weep\\w*", "en/rain/!rain raining raindrops? storm",
            "en/snow/snow snowing winter", "en/cold/!cold !colder !ice frozen freezing", "en/hot/!hot !hotter !heat", "es/cold/frí[oa] hielo", "es/hot/calor caliente", "fr/cold/froid froide", "fr/hot/chaud chaude chaleur", "de/cold/kalt kalte kälte eis", "de/hot/heiß heiss hitze", "it/cold/fredd[oa]", "it/hot/cald[oa]", "pt/cold/fri[oa]", "pt/hot/calor quente", "ru/cold/холод\\w*", "ru/hot/жар\\w*", "en/fire/!fires? !burn burning burned flames?", "en/star/stars? space", "en/sky/!sky skies horizon", "en/day/!days? daylight", "en/moon/moon moonlight !nights? tonight midnight evening darkness", "en/sun/!sun sunshine sunlight sunrise !lights? morning mornings shine shining",
            "en/phone/phone telephone !call calling called ringing", "en/letter/letters?", "en/message/messages?", "en/news/news newspapers? headlines?", "en/break/break breaking broken !broke breaks shattered crash crashing", "en/money/money cash dollars? rich bills million", "en/speed/!run running runaway !fast faster !drive driving !cars? !road highway race racing",
            "en/fly/fly flying flies !flew airplanes? planes?", "en/wings/wings?", "en/bird/birds?", "en/wind/wind winds blowing", "en/bolt/lightning thunder electric electricity", "en/bang/!guns? !shot bullets? bomb bang boom explode", "en/clock/!time clock hours? minutes? !wait waiting forever", "en/party/dance dancing danced party parties celebrate disco",
            "en/drink/wine whiskey whisky !beer champagne drinks? drinking !bar tequila vodka alcohol liquor", "en/death/death !die dies died dying dead !grave funeral coffin", "es/death/muerte morir muero muert[oa]", "fr/death/mort mourir meurs", "de/death/tod sterben tot", "it/death/morte morire muoio", "pt/death/morte morrer", "ru/death/смерть смерти умер\\w* умр\\w*", "en/gleam/beautiful perfect wonderful amazing gorgeous !pretty brilliant !bright brighter lovely fabulous", "es/gleam/hermos[oa] bell[oa] perfect[oa] lind[oa]", "fr/gleam/beau belle magnifique parfaite? merveilleu\\w*", "de/gleam/schön\\w* wunderbar perfekt", "it/gleam/bell[oa] bellissim[oa] perfett[oa]", "pt/gleam/lind[oa] perfeit[oa]", "ru/gleam/красив\\w* прекрасн\\w*", "en/drunk/drunk wasted tipsy hungover", "en/petal/flowers? garden !spring bloom", "en/eye/eyes? look looking looked watching stare staring", "en/wave/!sea ocean waves? beach river swim swimming ship", "en/sleep/sleep sleeping asleep tired",
            "en/dream/dreams? dreaming dreamed dreamer wish", "en/hope/hopes? hoping hoped hopeful", "es/hope/esperanzas?", "fr/hope/espoirs? espère", "de/hope/hoffnung(?:en)? hoffe", "it/hope/speranz[ae]", "pt/hope/esperanças?", "ru/hope/надежд\\w*", "en/magic/magic magical magically magicians? fantastic fantasy fantasies fairy fairies fairytales? miracles? wizards? witch witches enchanted", "es/magic/magia mágic[oa] fantástic[oa] hada milagro", "fr/magic/magie magique fantastique fée miracle", "de/magic/magie magisch\\w* zauber\\w* fantastisch\\w* wunder", "it/magic/magia magic[oa] fantastic[oa] miracolo", "pt/magic/magia mágic[oa] fantástic[oa] milagre", "ru/magic/маги\\w* волшеб\\w* чуд[оа]", "en/crown/kings? queens? crown princess throne", "en/god/gods? goddess lord almighty holy hallelujah pray prayers? praying", "en/rap/rap raps rapper rappers rapping microphone mic hip-hop hiphop", "en/pop/pop", "en/portal/portals?", "tr/portal/portal~", "en/rock/rock rockin rocking rocker rockstar metal guitarist", "en/jazz/jazz jazzy blues saxophone sax", "en/techno/techno edm dubstep electro trance dj deejay", "en/chem/chemistry chemicals? chemist chemists molecules? formulas? potions?", "es/chem/química", "fr/chem/chimie chimique", "de/chem/chemie chemisch", "it/chem/chimica", "en/angel/angels?", "en/devil/devils? devilish satan lucifer demons? !sin !sins sinners?", "en/bye/bye(?:-bye)+ goodbye bye farewell", "en/shake/shake shaking scared afraid fear tremble earthquake", "en/crazy/crazy insane mad madness", "en/shout/scream screaming shout shouting !loud louder yell",
            "en/quiet/silence silent !quiet hush whisper", "en/drop/!fall falling fell !down drop dropped", "en/diamond/diamonds? jewels? pearls? sparkle glitter", "en/camera/picture pictures photographs? photo camera movies?", "en/world/world universe planet earth", "en/butterfly/butterfly butterflies",
            "en/smile/smile smiling smiles laugh laughing laughter happy", "en/drip/blood bleed bleeding", "en/pulse/heartbeat pulse breathe breathing doctor hospital", "en/jail/jail prison prisoner cage locked",

            "es/coffee/café", "fr/coffee/café", "de/coffee/kaffee", "it/coffee/caff[eè]", "pt/coffee/café", "ru/coffee/кофе", "de/tea/tee", "ru/tea/чай", "es/police/policía sirenas?", "es/music/canción canciones música cantar canta canto guitarra", "es/love/amor(?:es)? corazón(?:es)? quiero amo amar enamorad[oa]", "es/kiss/besos? besar bésame labios", "es/cigar/cigarros? cigarrillos? fumar", "es/smoke/humo", "es/fog/niebla neblina", "es/search/buscar busco buscando encontrar dónde", "es/tear/llorar lloro llorando lágrimas?", "es/rain/lluvia", "es/fire/fuego arde quema",
            "es/star/estrellas?", "es/sky/cielos?", "es/day/días?", "es/moon/luna noches?", "es/sun/sol luz mañana", "es/phone/teléfono llama llamar", "es/break/rot[oa] romper", "es/money/dinero plata", "es/fly/volar vuela", "es/wings/alas", "es/bird/pájaros?", "es/wind/viento", "es/clock/tiempo horas? reloj", "es/party/bailar baila bailando fiesta", "es/drink/vino tequila cerveza copas?", "es/drunk/borrach[oa]", "es/petal/flor(?:es)?", "es/eye/ojos mirar mira mirada", "es/wave/mar playa olas?", "es/dream/sueños? soñar", "es/crown/rey reina", "es/god/dios", "es/angel/ángel(?:es)?", "es/devil/diablo", "es/bye/adiós", "es/crazy/loc[oa]", "es/world/mundo", "es/butterfly/mariposas?",
            "fr/police/police sirènes?", "fr/music/chansons? musique chanter chante guitare", "fr/love/amour(?:s)? cœurs? coeurs? aime aimer", "fr/kiss/baisers? embrasse lèvres", "fr/cigar/cigarettes? fumer", "fr/smoke/fumées?", "fr/fog/brouillard brume", "fr/search/chercher cherche trouver", "fr/tear/pleurer pleure larmes?", "fr/rain/pluie", "fr/snow/neige hiver", "fr/fire/feu brûle flammes?", "fr/star/étoiles? ciel", "fr/moon/lune nuits? soir", "fr/sun/soleil jours? matin lumière", "fr/money/argent", "fr/fly/voler vole", "fr/wings/ailes?", "fr/bird/oiseaux?", "fr/wind/vent", "fr/clock/temps heures?", "fr/party/danser danse fête", "fr/drink/vin verre", "fr/petal/fleurs?", "fr/eye/yeux regarde regard", "fr/wave/mer vagues?", "fr/dream/rêves? rêver", "fr/crown/roi reine", "fr/god/dieu", "fr/angel/anges?", "fr/bye/adieu", "fr/crazy/fou folle", "fr/world/monde", "fr/butterfly/papillons?",
            "de/police/polizei sirenen?", "de/music/lied lieder musik singen singt", "de/love/liebe liebst lieb herz herzen", "de/kiss/kuss küsse küssen", "de/cigar/zigaretten? rauchen", "de/smoke/rauch", "de/fog/nebel", "it/cigar/sigarett[ae] fumare", "it/smoke/fumo", "it/fog/nebbia", "pt/cigar/cigarros? fumar", "pt/smoke/fumaça", "pt/fog/neblina névoa", "de/search/suche suchen finden", "de/tear/weinen weine tränen?", "de/rain/regen", "de/snow/schnee winter", "de/fire/feuer brennt flammen?", "de/star/sterne? himmel", "de/moon/mond nacht nächte abend", "de/sun/sonne tage? morgen licht", "de/money/geld", "de/fly/fliegen flieg", "de/wings/flügel", "de/bird/vogel vögel", "de/wind/wind", "de/clock/zeit stunden? uhr", "de/party/tanzen tanz party", "de/drink/wein bier", "de/petal/blumen?", "de/eye/augen blick", "de/wave/meer wellen?", "de/dream/träume? träumen", "de/crown/könig königin", "de/god/gott", "it/god/dio", "pt/god/deus", "ru/god/бог бога боже господ\\w*", "de/angel/engel", "de/devil/teufel", "de/crazy/verrückt", "de/world/welt",
            "it/music/canzon[ei] musica cantare canta", "it/love/amor[ei] cuor[ei] amo", "it/kiss/baci[o]? labbra", "it/tear/piangere piango lacrim[ae]", "it/rain/pioggia", "it/fire/fuoco", "it/star/stell[ae]", "it/sky/cielo", "it/day/giorn[oi]", "it/moon/luna notte notti sera", "it/sun/sole mattina luce", "it/fly/volare vola", "it/wings/!ali", "de/butterfly/schmetterlinge?", "it/butterfly/farfall[ae]", "pt/butterfly/borboletas?", "ru/butterfly/бабочк\\w*", "it/wind/vento", "it/clock/tempo", "it/party/ballare balla festa", "it/drink/vino", "it/petal/fior[ei]", "it/eye/occhi guardare guarda", "it/wave/mare onde", "it/dream/sogn[oi] sognare", "it/world/mondo", "it/bye/addio ciao",
            "pt/music/canção música cantar samba", "pt/love/amor(?:es)? coração corações amo", "pt/kiss/beijos? beijar boca", "pt/tear/chorar choro lágrimas?", "pt/rain/chuva", "pt/fire/fogo", "pt/star/estrelas?", "pt/sky/céu", "pt/moon/lua noites?", "pt/sun/sol dias? manhã luz", "pt/money/dinheiro", "pt/fly/voar", "pt/wings/asas", "pt/clock/tempo horas?", "pt/party/dançar dança festa", "pt/petal/flor(?:es)?", "pt/eye/olhos olhar", "pt/wave/mar praia ondas?", "pt/dream/sonhos? sonhar", "pt/crazy/louc[oa]", "pt/world/mundo",
            "ru/police/полиция", "ru/music/песн[яюие] музык[аиу] гитар[аыу]", "ru/love/любовь любви люблю любишь сердц[еау]", "ru/kiss/поцелу[йи]\\w* губы", "ru/cigar/сигарет\\w*", "ru/smoke/дым\\w*", "ru/fog/туман\\w*", "ru/search/ищу искать найти найду", "ru/tear/плач[уь]\\w* сл[её]з[ыа]?", "ru/rain/дождь дожд[яи]", "ru/snow/снег\\w* зим[аыу]", "ru/fire/огонь огн[яие]\\w*", "ru/star/зв[её]зд\\w* небо", "ru/moon/луна луны ночь ночи ночью вечер\\w*", "ru/sun/солнц[еа] день дня утро\\w* свет", "ru/money/деньги", "ru/fly/лета\\w+", "ru/wings/крыль\\w+", "ru/bird/птиц\\w*", "ru/wind/вет[её]?р\\w*", "ru/clock/время времени час\\w*", "ru/party/танц\\w*", "ru/drink/вино водк\\w*", "ru/petal/цвет[ыо]\\w*", "ru/eye/глаза глаз смотри\\w*", "ru/wave/море моря волн\\w*", "ru/dream/сны мечт\\w*", "ru/world/мир мира",
            "tr/candle/şamdan~ şamdanlar~ mum~ mumlar~", "en/candle/candles? candlelight candlesticks? candelabra", "es/candle/velas? candelabro", "fr/candle/bougies? chandeliers? chandelles?", "de/candle/kerzen? kerzenlicht", "it/candle/candel[ae]", "pt/candle/!velas?", "ru/candle/свеч[аиу]\\w*",
            "tr/sultan/sultan~ sultanlar~ padişah~ padişahlar~ hünk[aâ]r~", "en/sultan/sultans?", "es/sultan/sultán", "fr/sultan/sultans?", "de/sultan/sultan", "it/sultan/sultano", "pt/sultan/sultão", "ru/sultan/султан\\w*", "ar/sultan/سلطان السلطان",
            "it/crown/!re !regina corona", "pt/crown/!rei rainha coroa", "ru/crown/корол[ьяюе] королев\\w* корон\\w*",
            "es/universe/universo galaxias?", "fr/universe/univers galaxies?", "de/universe/universum weltall galaxien?", "it/universe/universo galassi[ae]", "pt/universe/universo galáxias?", "ru/universe/вселенн\\w* галактик\\w* космос\\w*",
            "es/life/vidas?", "fr/life/vies?", "de/life/leben", "it/life/vit[ae]", "pt/life/vidas?", "ru/life/жизн\\w*",
            "es/spark/chispas?", "fr/spark/étincelles?", "de/spark/funken?", "it/spark/scintill[ae]", "pt/spark/faíscas?", "ru/spark/искр\\w*",
            "es/doom/apocalipsis", "fr/doom/apocalypse", "de/doom/apokalypse weltuntergang", "it/doom/apocalisse", "pt/doom/apocalipse", "ru/doom/апокалипсис\\w*",
            // flowers (at the end, so that "güle güle" does not count as a rose)
            "tr/rose/gül~ güller~", "en/rose/!roses?", "es/rose/!rosas?", "fr/rose/!roses?", "de/rose/!rosen?", "it/rose/!ros[ae]", "pt/rose/!rosas?", "ru/rose/роз[ыауе] розой розам\\w*", "pl/rose/róż[aeyęą]\\w*", "nl/rose/!roos rozen", "hu/rose/rózs[aá]\\w*", "sv/rose/!ros rosor\\w*", "el/rose/τριαντάφυλλ\\w*", "ar/rose/وردة الوردة ورد الورد",
            "tr/tulip/lale~ laleler~", "en/tulip/tulips?", "es/tulip/tulipán tulipanes", "fr/tulip/tulipes?", "de/tulip/tulpen?", "it/tulip/tulipan[oi]", "pt/tulip/tulipas?", "ru/tulip/тюльпан\\w*", "pl/tulip/tulipan\\w*", "nl/tulip/tulp(?:en)?", "hu/tulip/tulipán\\w*", "sv/tulip/tulpan(?:er)?", "el/tulip/τουλίπ\\w*",
            "tr/poppy/gelincik~ gelincikler~ gelinci[ğ]\\w*", "en/poppy/poppy poppies", "es/poppy/amapolas?", "fr/poppy/coquelicots?", "de/poppy/mohn mohnblumen?", "it/poppy/papaver[oi]", "pt/poppy/papoulas?", "ru/poppy/мак маки маков", "pl/poppy/!maki? !maków", "nl/poppy/klaproos klaprozen", "hu/poppy/pipacs\\w*", "sv/poppy/vallmo\\w*", "el/poppy/παπαρούν\\w*",
            "tr/lotus/nilüfer~ nilüferler~ lotus~ zambak~ zamba[ğ]\\w*", "en/lotus/lotus !lily lilies water-?lil(?:y|ies)", "es/lotus/nenúfar(?:es)? !loto lirios?", "fr/lotus/nénuphars? nénufars? !lys", "de/lotus/seerosen? lilien?", "it/lotus/ninfe[ae] !loto !gigli?o?", "pt/lotus/!lótus nenúfar(?:es)? lírios?", "ru/lotus/кувшинк\\w* лотос\\w* лили[яию]", "pl/lotus/lili[aeię] !lotos\\w*", "nl/lotus/waterlelies? lelies?", "hu/lotus/liliom\\w* tündérrózsa", "sv/lotus/näckros(?:or)? liljor", "el/lotus/νούφαρ\\w* κρίν[οα]",
            "tr/dandelion/karahindiba~ karahindibalar~", "en/dandelion/dandelions?", "fr/dandelion/pissenlits?", "de/dandelion/löwenzahn pusteblumen?", "it/dandelion/soffion[ei]", "pt/dandelion/dentes?-de-leão", "es/dandelion/dientes?-de-león", "ru/dandelion/одуванчик\\w*", "pl/dandelion/dmuchaw\\w*", "nl/dandelion/paardenbloem(?:en)?", "hu/dandelion/pitypang\\w*", "sv/dandelion/maskros(?:or)?",
            "tr/daisy/papatya~ papatyalar~", "en/daisy/daisy daisies", "es/daisy/margaritas?", "fr/daisy/marguerites? pâquerettes?", "de/daisy/gänseblümchen", "it/daisy/margherit[ae]", "pt/daisy/margaridas?", "ru/daisy/ромашк\\w*", "pl/daisy/stokrotk\\w*", "nl/daisy/madeliefjes?", "hu/daisy/margaréta", "sv/daisy/tusensköna", "el/daisy/μαργαρίτ\\w*",
            "tr/sunflower/ayçiçe\\w* günebakan~", "en/sunflower/sunflowers?", "es/sunflower/girasol(?:es)?", "fr/sunflower/tournesols?", "de/sunflower/sonnenblumen?", "it/sunflower/girasol[ei]", "pt/sunflower/girassol girassóis", "ru/sunflower/подсолнух\\w*", "pl/sunflower/słonecznik\\w*", "nl/sunflower/zonnebloem(?:en)?", "hu/sunflower/napraforgó\\w*", "sv/sunflower/solros(?:or)?", "el/sunflower/ηλιοτρόπι\\w*",
        };

        static readonly string[][] Inside =
        {
            new[] { "honey", "蜂蜜", "ハチミツ", "はちみつ", "벌꿀" }, new[] { "voice", "声", "聲", "목소리" }, new[] { "dice", "サイコロ", "骰子", "주사위" }, new[] { "message", "メッセージ", "短信", "메시지" }, new[] { "superman", "スーパーマン", "超人", "슈퍼맨" }, new[] { "hulk", "ハルク", "浩克", "헐크" }, new[] { "hero", "ヒーロー", "英雄", "히어로", "영웅" }, new[] { "thor", "トール", "雷神", "托尔", "索爾", "토르" }, new[] { "loki", "ロキ", "洛基", "로키" }, new[] { "zeus", "ゼウス", "宙斯", "제우스" }, new[] { "ironman", "アイアンマン", "钢铁侠", "鋼鐵人", "아이언맨" }, new[] { "spider", "スパイダー", "蜘蛛", "거미" }, new[] { "batman", "バットマン", "蝙蝠", "배트맨" }, new[] { "trident", "ポセイドン", "波塞冬", "포세이돈" }, new[] { "medusa", "メデューサ", "美杜莎", "메두사" },
            new[] { "zombie", "ゾンビ", "丧尸", "喪屍", "僵尸", "殭屍", "좀비" }, new[] { "robot", "ロボット", "机器人", "機器人", "로봇" }, new[] { "paradise", "天国", "天國", "天堂", "楽園", "천국", "낙원" }, new[] { "hell", "地獄", "地狱", "지옥" },
            new[] { "love", "愛", "爱", "恋", "사랑" }, new[] { "music", "歌", "音楽", "音乐", "노래", "음악" }, new[] { "tear", "涙", "泪", "泣", "눈물" }, new[] { "star", "星", "별빛", "하늘" }, new[] { "moon", "夜", "月光", "月亮", "お月", "달빛" },
            new[] { "kill", "殺す", "殺し", "杀死", "죽여" }, new[] { "torture", "拷問", "折磨", "고문" }, new[] { "city", "城市", "都市", "도시" }, new[] { "news", "ニュース", "新聞", "新闻", "뉴스", "신문" }, new[] { "letter", "手紙", "情书", "편지" }, new[] { "poison", "毒", "독약" }, new[] { "soul", "魂", "灵魂", "靈魂", "영혼" }, new[] { "universe", "宇宙", "銀河", "银河", "우주" }, new[] { "doom", "終末", "末日", "종말" }, new[] { "spark", "火花", "불꽃" }, new[] { "life", "人生", "인생" }, new[] { "dream", "夢", "梦", "꿈" }, new[] { "rose", "薔薇", "バラ", "玫瑰", "장미" }, new[] { "tulip", "チューリップ", "郁金香", "튤립" }, new[] { "poppy", "ひなげし", "ポピー", "罂粟", "양귀비" }, new[] { "lotus", "睡蓮", "睡莲", "蓮", "莲", "荷花", "百合", "연꽃", "백합" }, new[] { "dandelion", "たんぽぽ", "タンポポ", "蒲公英", "민들레" }, new[] { "daisy", "ひなぎく", "雛菊", "雏菊", "데이지" }, new[] { "sunflower", "ひまわり", "向日葵", "해바라기" }, new[] { "petal", "花", "桜", "꽃" }, new[] { "wave", "海", "바다" }, new[] { "rain", "雨" }, new[] { "snow", "雪", "冬" }, new[] { "wind", "風", "风", "바람" }, new[] { "fire", "炎", "火", "불꽃" }, new[] { "eye", "瞳", "眼", "눈빛" }, new[] { "sun", "太陽", "太阳", "태양" }, new[] { "kiss", "キス", "키스" }, new[] { "party", "ダンス", "춤" },
        };

        static readonly List<Tints.Rule> Rules = Table.Concat(Cities.Table).Select(row => Tints.Parse(row, !row.StartsWith("en/", StringComparison.Ordinal) && !row.StartsWith("ru/", StringComparison.Ordinal) && !row.StartsWith("el/", StringComparison.Ordinal) && !row.StartsWith("ar/", StringComparison.Ordinal))).ToList();

        internal static string Find(string text)
        {
            foreach (string w in text.Split(' '))
            {
                string kind = Tints.Match(Rules, Inside, w);
                if (kind.Length > 0) return kind;
            }
            return "";
        }

        static readonly System.Text.RegularExpressions.Regex NotDice = new System.Text.RegularExpressions.Regex(@"\bzar[\s,]+(?:zor|zar)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant),
            Fall = new System.Text.RegularExpressions.Regex(@"\bdüş[\s,]+(?:yaka|peşi|önü|yola|yollara)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        // Which piece has which effect? The same effect does not repeat within a short time, as that strains the eyes.
        public static string[] Assign(List<LyricLine> units)
        {
            var result = new string[units.Count];
            var last = new Dictionary<string, double>();
            for (int i = 0; i < units.Count; i++)
            {
                string kind = Find(units[i].Text);
                if (kind == "fire" && i + 1 < units.Count && units[i].Text.Trim().ToLowerInvariant() == "yan" && units[i + 1].Text.Trim().ToLowerInvariant().StartsWith("yana", StringComparison.Ordinal)) kind = ""; // "yan yana" (side by side) is not burning
                if (i + 1 < units.Count && units[i + 1].Text.Length < 12) // "iron man" and "demir adam" are written as two words
                {
                    string pair = (units[i].Text.Trim() + " " + units[i + 1].Text.Trim()).ToLowerInvariant();
                    if (pair.StartsWith("iron man", StringComparison.Ordinal) || pair.StartsWith("demir adam", StringComparison.Ordinal)) kind = "ironman";
                }
                string around = (i > 0 ? units[i - 1].Text.Trim() : "") + " " + units[i].Text.Trim() + " " + (i + 1 < units.Count ? units[i + 1].Text.Trim() : "");
                if (kind == "dice" && NotDice.IsMatch(around)) kind = ""; // "zar zor" (barely) and "zar zar" (weeping)
                if (kind == "dream" && Fall.IsMatch(around)) kind = "drop"; // "düş yakamdan" (get off my back) is the verb, not a dream
                double before;
                if (kind.Length > 0 && kind != "bye" && last.TryGetValue(kind, out before) && units[i].Time - before < 2.5) kind = ""; // in "bye bye" every word crumbles
                if (kind.Length > 0) last[kind] = units[i].Time;
                result[i] = kind;
            }
            return result;
        }

        // ---- Motion of the word itself ----

        public static bool MovesWord(string kind) { return "shake crazy drop quiet shout dream smile phone break bang fly love pulse drunk wave cold doom kill torture wings thor superman hulk".Split(' ').Contains(kind); }

        public static Pose PoseOf(string kind, double age, double span, double s)
        {
            var p = new Pose { Size = 1 };
            double end = Math.Max(span, 0.5), on = C(age / 0.12) * (1 - C((age - end) / 0.25));
            if (age < 0 || on <= 0) return p;
            switch (kind)
            {
                case "shake": case "break": case "bang":
                    double fade = kind == "shake" ? 1 : Math.Exp(-age * 5);
                    p.X = Math.Sin(age * 71) * 0.07 * s * on * fade; p.Y = Math.Sin(age * 57 + 1) * 0.05 * s * on * fade; break;
                case "kill": double hit = age - 0.2; if (hit > 0) { p.Y = 0.13 * s * Math.Exp(-hit * 7) * Math.Cos(hit * 26) * on; p.X = Math.Sin(hit * 70) * 0.05 * s * Math.Exp(-hit * 8) * on; } break; // jolts when the dagger hits
                case "superman": p.Y = (0.35 * Math.Pow(1 - C(age / 0.3), 2) - 0.12 * Ease(C(age / 0.5)) + 0.06 * Math.Sin(age * 4)) * s * on; p.Turn = -2.5 * on; break; // takes off
                case "hulk": double punch = age % 0.75 - 0.16; if (punch > 0) { p.Y = -0.1 * s * Math.Exp(-punch * 8) * Math.Cos(punch * 24) * on; p.X = Math.Sin(punch * 66) * 0.05 * s * Math.Exp(-punch * 7) * on; } break; // every punch rattles it
                case "thor": double blow = age - 0.3; if (blow > 0) { p.Y = 0.16 * s * Math.Exp(-blow * 7) * Math.Cos(blow * 22) * on; p.Turn = 1.8 * Math.Exp(-blow * 6) * Math.Sin(blow * 30) * on; } break; // sinks under the hammer
                case "torture": double pull = Tug(age); p.X = Math.Sin(age * 64) * 0.03 * s * pull * on; p.Turn = Math.Sin(age * 5.2) * 1.6 * pull * on; p.Size = 1 + 0.05 * pull * on; break; // trembles as the chains tighten
                case "cold": p.X = Math.Sin(age * 60) * 0.022 * s * on; break; // shivers
                case "doom": p.X = Math.Sin(age * 43) * 0.028 * s * on; p.Y = Math.Sin(age * 37 + 1) * 0.022 * s * on; break; // the ground shakes
                case "phone": p.Turn = Math.Sin(age * 45) * 5 * on * (Math.Sin(age * 7) > -0.3 ? 1 : 0.2); break;
                case "drunk": p.Turn = Math.Sin(age * 3.6) * 9 * on; p.X = Math.Sin(age * 2.3) * 0.22 * s * on; p.Y = Math.Sin(age * 5.1) * 0.06 * s * on; break; // staggers
                case "crazy": p.Turn = Math.Sin(age * 11) * 11 * on; p.Size = 1 + 0.1 * Math.Sin(age * 17) * on; break;
                case "wave": p.Y = Math.Sin(age * 2.4) * 0.09 * s * on; p.Turn = Math.Sin(age * 1.9 + 0.6) * 2.6 * on; break; // floats on the water
                case "drop": double f = C(age / 0.45); p.Y = -0.9 * s * (1 - Bounce(f)) * C(1 - age / 0.45 * 0); break;
                case "smile": p.Y = -Math.Pow(Math.Sin(age * 10), 2) * (0.55 + 0.45 * Math.Sin(age * 3.2)) * 0.075 * s * on; break; // shakes with laughter
                case "dream": p.Y = Math.Sin(age * 1.9) * 0.07 * s * on; break; // drifts along with the cloud
                case "quiet": p.Size = 1 - 0.22 * on; break;
                case "shout": p.Size = 1 + (0.16 + 0.04 * Math.Sin(age * 40)) * on; break;
                case "wings": p.Y = (-0.14 * Ease(C(age / 0.5)) + 0.09 * Math.Sin(age * 5 + 0.9)) * s * on; break; // lifted by every flap
                case "fly": p.Y = (-0.3 * Ease(C(age / 0.5)) + 0.08 * Math.Sin(age * 6)) * s * on; break;
                case "love": case "pulse": p.Size = 1 + 0.13 * Math.Pow(Math.Max(0, Math.Sin(age * 8.5)), 4) * on; break;
            }
            return p;
        }

        // ---- Drawing ----

        static double C(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        static double Soft(double x) { x = C(x); return x * x * (3 - 2 * x); }
        static double Ease(double x) { return x < 0.5 ? 2 * x * x : 1 - 2 * (1 - x) * (1 - x); }
        static double Bounce(double x) { return x < 0.6 ? x * x / 0.36 : 1 - 0.18 * Math.Sin((x - 0.6) / 0.4 * Math.PI); }
        static double Rnd(int seed, int i, int k)
        {
            double v = Math.Sin(seed * 12.9898 + i * 78.233 + k * 37.719) * 43758.5453;
            return v - Math.Floor(v);
        }

        // ---- Single color: every effect is drawn in shades of its own main color ----

        const int Violet = 0xA88BFF;
        static readonly Dictionary<string, int> Hues = MakeHues();
        internal static int Hue = -1; // main color of the effect being drawn; -1: colors as they are

        static Dictionary<string, int> MakeHues()
        {
            var h = new Dictionary<string, int>();
            foreach (string row in new[]
            {
                "FF5C8A love kiss petal", "E0507A drink", "FF7A30 fire bang hot", "F03A4C devil drip pulse", "FFB848 sun crown money smile angel", "FFB060 drunk bard death",
                "FF9248 shout", "F23A56 rose", "F272B6 tulip", "FF4B3A poppy", "F4A0D4 lotus", "EFE6C4 dandelion", "FFD65A daisy", "FFBE2E sunflower",
                "9E90FF universe", "4FE0C4 voice", "4AA8FF nazar", "FFC447 snap", "E8304A dice", "4DB8FF message", "A8E6E4 soul", "84D93A poison", "FFD27A paradise", "FFDC96 hell", "FFBE3C honey", "5FD8F0 robot", "7FBDFF thor", "F2B23C onering", "4A8CFF superman", "6CC04A hulk", "FFC23D hero", "3FD07E loki", "FFD24A zeus", "E8443A ironman", "EE4B5E spider", "FFDB66 batman", "34C6C8 trident", "7CCB5E medusa", "8FC46A zombie", "E5484F kill", "D08A66 torture", "F4482E doom", "A9A4A0 donkey", "93D46C life", "FFB73D spark", "FFC060 candle", "F2BE4E sultan", "8CD8FF cold", "5AA8FF tear rain wave world police diamond bolt", "FF9A3C butterfly", "C4D2EE snow cloud wind fly bird wings smoke cigar fog jail break camera speed", "EBC98A letter", "E8E2D0 news", "A6E05A chem", "FFC24A day", "7CC4FF sky", "F0D8A0 moon sleep star clock bye", "D09A6C coffee", "E4602C tea", "D070FF magic", "5CB8D0 eye", "8CD878 hope", "4FD69A phone", "FFD98A god", "F2B84B rap", "FF74B8 pop", "F2553F rock", "EDB04C jazz", "58CFFF techno", "86EE3A portal", "B9A4FF dream"
            })
            {
                string[] p = row.Split(' ');
                for (int i = 1; i < p.Length; i++) h[p[i]] = int.Parse(p[0], NumberStyles.HexNumber);
            }
            return h;
        }

        internal static int HueOf(string kind)
        {
            int own;
            int hue = Cities.Has(kind) ? 0xF0B870 : Hues.TryGetValue(kind, out own) ? own : Violet;
            if (hue == Violet && (Scene.On || Scene.OwnFill >= 0)) return Scene.Sung;
            if (!Scene.On) return hue;
            if (kind == "hell" && Scene.Bright) hue = 0xA01008; // the pale glow of the letters would turn muddy there
            hue = Mix(hue, Scene.Fill, 0.15); // let the light of the scene touch the effects a little
            while (Scene.Bright && Scene.Light(hue) > 0.42) hue = Mix(hue, 0x000000, 0.08); // stay visible on a bright background
            return hue;
        }

        // Plain look: no gradients, shadows or shine. Every color maps to one of the effect's three flat tones.
        static int Tint(int rgb)
        {
            if (Hue < 0) return rgb;
            double l = (0.3 * (rgb >> 16 & 255) + 0.59 * (rgb >> 8 & 255) + 0.11 * (rgb & 255)) / 255;
            return l < 0.3 ? Deep(0.68) : l > 0.72 ? Mix(Hue, 0xFFFFFF, 0.72) : Hue;
        }

        // Darker shade of the main color; darker as k grows.
        internal static int Deep(double k) { return Mix(Hue, 0x0C1018, k); }
        static readonly Dictionary<int, Brush> Inks = new Dictionary<int, Brush>();
        internal static Brush Ink(int rgb, double alpha) { return Flat(Tint(rgb), alpha); }
        internal static Brush Flat(int rgb, double alpha)
        {
            int a = (int)Math.Round(C(alpha) * 127), key = a << 24 | rgb;
            if (Inks.Count > 6000) Inks.Clear();
            Brush b;
            if (!Inks.TryGetValue(key, out b))
            {
                b = new SolidColorBrush(Color.FromArgb((byte)(a * 255 / 127), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
                b.Freeze();
                Inks[key] = b;
            }
            return b;
        }

        internal static Pen Line(int rgb, double alpha, double width)
        {
            var p = new Pen(Ink(rgb, alpha), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            return p;
        }

        // A glyph from the font, centered at zero and one unit high.
        static readonly Dictionary<string, Geometry> Shapes = new Dictionary<string, Geometry>();
        static Geometry Shape(string glyph)
        {
            Geometry g;
            if (Shapes.TryGetValue(glyph, out g)) return g;
#pragma warning disable 618
            var t = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol, Segoe UI Emoji"), 100, Brushes.White);
#pragma warning restore 618
            Geometry raw = t.BuildGeometry(new Point());
            Rect b = raw.Bounds;
            double k = 1 / Math.Max(1, Math.Max(b.Width, b.Height));
            var m = new Matrix();
            m.Translate(-b.X - b.Width / 2, -b.Y - b.Height / 2);
            m.Scale(k, k);
            g = PathGeometry.CreateFromGeometry(raw);
            g = Geometry.Combine(g, Geometry.Empty, GeometryCombineMode.Union, new MatrixTransform(m), 0.002, ToleranceType.Absolute);
            g.Freeze();
            return Shapes[glyph] = g;
        }

        static void Draw(DrawingContext dc, string glyph, double x, double y, double size, double turn, int rgb, double alpha, double flat = 1)
        {
            if (alpha <= 0.02 || size <= 0.5) return;
            var m = new Matrix();
            m.Scale(size * flat, size); m.Rotate(turn); m.Translate(x, y);
            dc.PushTransform(new MatrixTransform(m));
            dc.DrawGeometry(Ink(rgb, alpha), null, Shape(glyph));
            dc.Pop();
        }

        static void Dot(DrawingContext dc, double x, double y, double r, int rgb, double alpha)
        {
            if (alpha > 0.02) dc.DrawEllipse(Ink(rgb, alpha), null, new Point(x, y), r, r);
        }

        // Soft light behind the shapes: the single color of the effect, fading toward the edge.
        static readonly Dictionary<int, Brush> Lights = new Dictionary<int, Brush>();
        internal static void Glow(DrawingContext dc, double x, double y, double rx, double ry, double alpha) { Glow(dc, x, y, rx, ry, Hue, alpha); }
        // Text turns dark on a bright background; darkened light would look like a shadow, so its bright version is used.
        internal static int Lift(int rgb)
        {
            if (!Scene.On || !Scene.Bright) return rgb;
            double top = Math.Max(1, Math.Max(rgb >> 16 & 255, Math.Max(rgb >> 8 & 255, rgb & 255))) / 255.0;
            return Mix((int)((rgb >> 16 & 255) / top) << 16 | (int)((rgb >> 8 & 255) / top) << 8 | (int)((rgb & 255) / top), 0xFFFFFF, 0.12);
        }
        static void Glow(DrawingContext dc, double x, double y, double rx, double ry, int rgb, double alpha)
        {
            rgb = Lift(rgb);
            int a = (int)Math.Round(C(alpha) * 127), key = a << 24 | rgb;
            if (Lights.Count > 3000) Lights.Clear();
            if (a < 1 || rx <= 0 || ry <= 0) return;
            Brush b;
            if (!Lights.TryGetValue(key, out b))
            {
                var g = new RadialGradientBrush();
                foreach (double r in new[] { 0, 0.2, 0.4, 0.6, 0.8, 1 }) g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a / 127.0 * 255 * (1 - r) * (1 - r) * (1 + 2 * r)), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb), r));
                g.Freeze();
                Lights[key] = b = g;
            }
            dc.DrawEllipse(b, null, new Point(x, y), rx, ry);
        }

        // Particles: spawn while the word lasts, each living for life seconds. draw(index, fraction of its life 0..1)
        static void Emit(LiveEffect e, double rate, double life, Action<int, double> draw)
        {
            if (rate > 3) rate = 3 + (rate - 3) * 0.55; // keep it plain: few but distinct particles
            double warm = Math.Min(0.4 * life, 0.6); // some are already on their way at the start, in time for a short word
            int n = (int)Math.Ceiling((Math.Min(Math.Max(e.Span, 0.55), 2.5) + warm) * rate);
            for (int i = 0; i < n; i++)
            {
                double p = (e.Age + warm - i / rate) / life;
                if (p > 0 && p < 1) draw(i, p);
            }
        }

        static double Fade(double p) { return Soft(p / 0.15) * Soft((1 - p) / 0.4); } // appear, live, fade

        // Flat version of the old two-color paints: the average of both.
        internal static Brush Paint(int light, int dark, double alpha) { return Ink(Mix(light, dark, 0.5), alpha); }

        static void Solid(DrawingContext dc, Geometry g, int light, int dark, double alpha)
        {
            if (alpha > 0.02) dc.DrawGeometry(Paint(light, dark, alpha), null, g);
        }
        // How different two colors look, 0 to 765.
        internal static int Apart(int a, int b) { return Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)); }
        internal static int Mix(int a, int b, double k)
        {
            Func<int, int> at = s => (int)(((a >> s) & 255) * (1 - k) + ((b >> s) & 255) * k);
            return at(16) << 16 | at(8) << 8 | at(0);
        }

        static void Neon(DrawingContext dc, Geometry g, int rgb, double alpha, double width)
        {
            if (alpha > 0.02) dc.DrawGeometry(null, Line(rgb, alpha, width * 1.2), g);
        }
        static Geometry Ball(double x, double y, double rx, double ry) { return new EllipseGeometry(new Point(x, y), rx, ry); }

        // A shape made of Bezier curves: the first two numbers are the start, then six at a time.
        static Geometry Path(bool closed, params double[] n)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(n[0], n[1]), closed, closed);
                for (int i = 2; i + 5 < n.Length; i += 6) c.BezierTo(new Point(n[i], n[i + 1]), new Point(n[i + 2], n[i + 3]), new Point(n[i + 4], n[i + 5]), true, true);
            }
            g.Freeze();
            return g;
        }

        // One-unit shapes; built once.
        static readonly Geometry
            Heart = Path(true, 0, 0.45, -0.1, 0.33, -0.5, 0.1, -0.5, -0.17, -0.5, -0.46, -0.13, -0.5, 0, -0.22, 0.13, -0.5, 0.5, -0.46, 0.5, -0.17, 0.5, 0.1, 0.1, 0.33, 0, 0.45),
            Gloss = Path(true, -0.38, -0.15, -0.38, -0.33, -0.26, -0.4, -0.14, -0.34, -0.26, -0.3, -0.31, -0.22, -0.38, -0.15),
            Petal = Path(true, 0, 0.5, -0.42, 0.25, -0.4, -0.3, -0.08, -0.5, -0.04, -0.4, 0.04, -0.4, 0.08, -0.5, 0.4, -0.3, 0.42, 0.25, 0, 0.5),
            PetalVein = Path(false, 0, 0.45, -0.03, 0.2, -0.02, 0, 0, -0.3),
            Tear = Path(true, 0, -0.6, 0.12, -0.25, 0.32, -0.02, 0.32, 0.18, 0.32, 0.38, 0.17, 0.5, 0, 0.5, -0.17, 0.5, -0.32, 0.38, -0.32, 0.18, -0.32, -0.02, -0.12, -0.25, 0, -0.6),
            WingTop = Path(true, 0, 0.02, 0.1, -0.35, 0.42, -0.62, 0.62, -0.5, 0.75, -0.4, 0.55, -0.02, 0, 0.06),
            WingLow = Path(true, 0, 0.04, 0.3, 0, 0.5, 0.12, 0.46, 0.32, 0.42, 0.52, 0.16, 0.5, 0, 0.1);

        static void At(DrawingContext dc, double x, double y, double size, double turn, double flat, Action draw)
        {
            var m = new Matrix();
            m.Scale(size * flat, size); m.Rotate(turn); m.Translate(x, y);
            dc.PushTransform(new MatrixTransform(m));
            draw();
            dc.Pop();
        }

        // Rising particles; those in the back are small and faint for depth.
        static void Drift(LiveEffect e, double s, double rate, double life, double size, Action<int, double, double, double, double, double> draw)
        {
            Rect w = e.Word;
            Emit(e, rate, life, (i, p) =>
            {
                double depth = 0.5 + 0.5 * Rnd(e.Seed, i, 1);
                draw(i, p, w.X + w.Width * ((i * 0.618 + Rnd(e.Seed, i, 0) * 0.3) % 1) + Math.Sin(p * 5 + i) * 0.16 * s, w.Y + w.Height * 0.3 - (1 - (1 - p) * (1 - p)) * 1.7 * s * depth, size * s * depth * Math.Min(1, 0.5 + p * 4), Fade(p) * (0.45 + 0.55 * depth));
            });
        }

        // Small four-pointed star.
        static void Glint(DrawingContext dc, double x, double y, double r, double alpha)
        {
            if (alpha <= 0.03 || r < 0.5) return;
            double q = r * 0.16;
            Glow(dc, x, y, r * 0.9, r * 0.9, alpha * 0.45);
            dc.DrawGeometry(Ink(0xFFFFFF, alpha), null, Poly(x, y - r, x + q, y - q, x + r * 0.7, y, x + q, y + q, x, y + r, x - q, y + q, x - r * 0.7, y, x - q, y - q));
        }

        // A few thin lines curling upward side by side: steam, smoke, hot air.
        static void Steam(DrawingContext dc, double age, double s, double x, double y, int lines, double on)
        {
            for (int k = 0; k < lines; k++)
            {
                double x0 = x + (k - (lines - 1) / 2.0) * s * 0.24, tall = s * (k % 2 == 0 ? 0.62 : 0.8) * Ease(C(age / 0.5));
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(x0, y), false, false);
                    for (int i = 1; i <= 16; i++) { double u = i / 16.0; c.LineTo(new Point(x0 + Math.Sin(u * 6.5 - age * 3.5 + k) * s * 0.09 * Math.Min(1, u * 3) * Ease(C(age / 0.6)), y - u * tall), true, true); } // curls more as it gets taller
                }
                g.Freeze();
                dc.DrawGeometry(null, Line(0xFFFFFF, on * 0.75, s * 0.05), g);
            }
        }
        // A standing icon comes with the word: appears while growing slightly.
        static double Pop(double t) { double u = C(t / 0.28); return 0.6 + 0.4 * (1 - Math.Pow(1 - u, 3)) + 0.06 * Math.Sin(u * Math.PI); }

        static readonly HashSet<string> Solids = new HashSet<string> { "thor", "loki", "zeus", "ironman", "spider", "batman", "trident", "medusa", "superman", "hulk", "hero", "hell", "honey" };

        // s: text size. front: is this the layer in front of the text?
        public static void Render(DrawingContext dc, LiveEffect e, double s, bool front)
        {
            Rect w = e.Word;
            double cx = w.X + w.Width / 2, cy = w.Y + w.Height / 2, t = e.Age, end = Math.Max(e.Span, 0.7);
            double on = Soft(t / 0.18) * (1 - Soft((t - end) / 0.4)); // parts that stand like objects come and go with the word
            bool inFront = "search crown jail devil gleam kill".Split(' ').Contains(e.Kind);
            if (front != inFront) return;
            Hue = HueOf(e.Kind);
            double left = Soft(t / 0.16) * (1 - Soft((t - end) / 0.6));
            if (Solids.Contains(e.Kind)) { left *= on; on = 1; } // drawn from many overlapping parts: fades as one picture, so that no seams show through
            if (left <= 0) { Hue = -1; return; }
            if (left < 1) dc.PushOpacity(left); // when the word ends the rest clears quickly, so as not to mix with the next word
            try { Sketch(dc, e, s, front, w, cx, cy, t, end, on); }
            finally { Hue = -1; if (left < 1) dc.Pop(); }
        }

        static void Sketch(DrawingContext dc, LiveEffect e, double s, bool front, Rect w, double cx, double cy, double t, double end, double on)
        {
            if (Cities.Has(e.Kind)) { Glow(dc, cx, w.Y - s * 0.3, w.Width / 2 + s * 1.5, s * 1.9, on * 0.34 * Ease(C(t / 0.6))); /* light behind the city */ Cities.Draw(dc, e.Kind, cx, w.Bottom + s * 0.3, s * 2.45, w.Width / 2 / (s * 2.45), t, on); return; }
            switch (e.Kind)
            {
                case "police": Siren(dc, w, cx, s, t, on); break;
                case "music":
                    for (int k = 0; k < 3; k++) // waving staff lines
                        dc.DrawGeometry(null, Line(0xA88BFF, on * 0.5, s * 0.022), Wavy(w.X - s, w.Right + s, cy - s * 0.75 + k * s * 0.13, s * 0.14, 2.2 / s, t * 3));
                    string[] signs = { "\u266A", "\u266B", "\u2669", "\u266C" };
                    Drift(e, s, 6, 1.5, 0.62, (i, p, x, y, r, a) => At(dc, x, y, r, Math.Sin(p * 5 + i) * 14, 1, () => Solid(dc, Shape(signs[i % 4]), 0xFFFFFF, 0x9A78FF, a)));
                    break;
                case "love":
                    // A big heart in the middle with a double beat like a real one; small ones scatter to both sides.
                    double lub = t * 1.35 % 1, thump = Math.Exp(-Math.Pow((lub - 0.1) / 0.055, 2)) + 0.6 * Math.Exp(-Math.Pow((lub - 0.3) / 0.07, 2)), heartY = w.Y - s * 0.4;
                    Glow(dc, cx, cy - s * 0.5, w.Width / 2 + s * 1.2, s * 1.6, on * (0.18 + 0.16 * thump));
                    Emit(e, 6, 1.5, (i, p) =>
                    {
                        double flown = 1 - (1 - p) * (1 - p), far = Rnd(e.Seed, i, 0), up = Rnd(e.Seed, i, 1), side = i % 2 == 0 ? 1 : -1;
                        Love(dc, cx + side * (s * 0.3 + flown * (w.Width * 0.45 + s * 0.4) * (0.45 + 0.75 * far)) + Math.Sin(p * 6 + i) * s * 0.06, heartY - flown * s * (0.1 + 1.05 * up) + p * p * s * 0.25, s * (0.17 + 0.2 * Rnd(e.Seed, i, 2)) * Math.Min(1, 0.3 + p * 5), side * (8 + 14 * Math.Sin(p * 5 + i)), Fade(p) * on * 0.9);
                    });
                    Love(dc, cx, heartY, s * 0.98 * Pop(t) * (1 + 0.13 * thump), Math.Sin(t * 1.7) * 4, on);
                    break;
                case "kiss": Lips(dc, w, cx, s, t, on); break;
                case "smile": Laugh(dc, e, w, cx, s, t, on); break;
                case "sleep":
                    Moon(dc, w.X - s * 0.1, cy - s * 0.95, s, on);
                    Emit(e, 1.55, 2.1, (i, p) => At(dc, w.Right - s * 0.15 + p * 0.9 * s + Math.Sin(p * 5) * s * 0.14, w.Y + s * 0.15 - p * 1.8 * s, s * (0.2 + 0.42 * p), 10 * Math.Sin(p * 5 + 1), 1, () => Solid(dc, Shape("Z"), 0xFFFFFF, 0x7C94F0, Fade(p))));
                    break;
                case "letter": Written(dc, e, w, cx, s, t, on); break;
                case "news": Newspaper(dc, w, cx, s, t, on); break;
                case "message": Chat(dc, w, cx, s, t, on); break;
                case "nazar": Nazar(dc, e, w, cx, cy, s, t, on); break;
                case "voice": Voice(dc, e, w, cx, cy, s, t, on); break;
                case "snap": Snap(dc, w, cx, s, t, on); break;
                case "honey": Honey(dc, e, w, cx, s, t, on); break;
                case "dice": Dice(dc, e, w, cx, s, t, on); break;
                case "money": Coins(dc, e, w, cx, s, t, on); break;
                case "rose": case "tulip": case "poppy": case "dandelion": case "daisy": case "sunflower": Flowers(dc, e, w, cx, s, t, on); break;
                case "lotus": Lotus(dc, w, cx, s, t, on); break;
                case "petal": Petals(dc, e, w, cx, s, t, on); break;
                case "snow":
                    // The flakes appear all at once with the word: "kar" (snow) is very short, they would be late one by one.
                    Glow(dc, cx, cy - s * 0.2, w.Width / 2 + s * 1.3, s * 1.5, on * 0.28);
                    double heap = Ease(C(t / 0.8)), wide = w.Width / 2 + s * 0.55, floor = w.Bottom + s * 0.2; // snow piling up below
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.8), on), null, Path(true, cx - wide, floor, cx - wide * 0.7, floor - s * 0.34 * heap, cx - wide * 0.4, floor - s * 0.12 * heap, cx - wide * 0.1, floor - s * 0.26 * heap,
                        cx + wide * 0.25, floor - s * 0.42 * heap, cx + wide * 0.7, floor - s * 0.3 * heap, cx + wide, floor));
                    int flakes = 9 + (int)(w.Width / (s * 0.5));
                    for (int i = 0; i < flakes; i++)
                    {
                        double p = (Rnd(e.Seed, i, 0) + t * (0.26 + 0.16 * Rnd(e.Seed, i, 1))) % 1, near = 0.5 + 0.5 * Rnd(e.Seed, i, 2);
                        double fx = cx - w.Width / 2 - s * 0.7 + (w.Width + s * 1.4) * ((i * 0.618 + 0.2) % 1) + Math.Sin(t * 1.8 + i * 2) * s * 0.14, fy = w.Y - s * 1.25 + p * (floor - w.Y + s * 1.15);
                        double a = on * C(p / 0.12) * C((1 - p) / 0.12) * (0.6 + 0.4 * near);
                        if (i % 3 != 2) Flake(dc, fx, fy, s * 0.46 * near, i * 25 + t * 40, a); else Dot(dc, fx, fy, s * 0.06 * near, 0xFFFFFF, a);
                    }
                    break;
                case "cold": // icicles hanging from the letters; the word shivers
                    int ice = Math.Max(4, (int)(w.Width / (s * 0.27))); double rim = w.Bottom - s * 0.26, grown = Ease(C(t / 0.35));
                    int frost = Mix(Hue, 0xFFFFFF, 0.72);
                    for (int i = 0; i < ice; i++) // thick at the root, thin at the tip: as if it dripped while freezing
                    {
                        double x = w.X + w.Width * (i + 0.5) / ice, b = s * (0.12 + 0.03 * Rnd(e.Seed, i, 1)), l = s * (i % 2 == 0 ? 0.42 + 0.42 * Rnd(e.Seed, i, 0) : 0.2 + 0.16 * Rnd(e.Seed, i, 0)) * Ease(C((t - 0.03 * i) / 0.6));
                        if (l <= 1) continue;
                        dc.DrawGeometry(Flat(i % 2 == 0 ? frost : Hue, on), null, Path(true, x - b, rim, x - b * 0.35, rim + l * 0.22, x - b * 0.3, rim + l * 0.6, x, rim + l, x + b * 0.3, rim + l * 0.6, x + b * 0.35, rim + l * 0.22, x + b, rim));
                        if (i % 2 == 0) dc.DrawLine(Round(0xFFFFFF, on * 0.9, s * 0.022), new Point(x - b * 0.2, rim + l * 0.12), new Point(x - b * 0.1, rim + l * 0.5));
                    }
                    for (int i = 0; i < 3; i++) // the drop falling from the tip of the longest icicles
                    {
                        double p = (t * 0.8 + i * 0.37) % 1, x = w.X + w.Width * (Math.Floor(ice * (0.2 + 0.3 * i) / 2) * 2 + 0.5) / ice;
                        if (t > 0.5) dc.DrawEllipse(Flat(frost, on * Fade(p)), null, new Point(x, rim + s * (0.72 + 0.7 * p * p)), s * 0.035, s * 0.045);
                    }
                    dc.DrawLine(Round(frost, on, s * 0.075), new Point(w.X + s * 0.02, rim), new Point(w.X + s * 0.02 + (w.Width - s * 0.04) * grown, rim));
                    Flake(dc, w.X - s * 0.1, w.Y - s * 0.12, s * 0.5, t * 30, on);
                    Flake(dc, w.Right + s * 0.15, w.Y - s * 0.3, s * 0.7, -t * 24, on);
                    break;
                case "hot": // rising thermometer and hot air
                    double warm = Ease(C(t / Math.Max(0.6, Math.Min(end, 1.4)))), shiver = warm > 0.95 ? Math.Sin(t * 38) * 1.6 : 0; // trembles when full
                    Glow(dc, cx, w.Bottom, w.Width / 2 + s * 1.1, s * 1.7, on * (0.18 + 0.4 * warm));
                    Steam(dc, t, s * 1.25, cx - s * 0.1, w.Y + s * 0.02, Math.Max(3, (int)(w.Width / (s * 0.6))), on);
                    Glow(dc, w.Right + s * 0.25, cy - s * 0.35, s * 0.9, s * 0.9, on * 0.6 * warm);
                    At(dc, w.Right + s * 0.3, cy - s * 0.75, s * 1.35 * Pop(t), 8 + shiver, 1, () =>
                    {
                        double level = 0.24 - 0.62 * warm;
                        dc.DrawGeometry(Ink(0xFFFFFF, on), null, Thermometer);
                        dc.DrawEllipse(Flat(Hue, on), null, new Point(0, 0.34), 0.115, 0.115);
                        dc.DrawLine(Line(Hue, on, 0.085), new Point(0, 0.3), new Point(0, level));
                        for (int i = 0; i < 5; i++) dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.5), on, 0.025), new Point(0.15, 0.1 - i * 0.115), new Point(i % 2 == 0 ? 0.23 : 0.2, 0.1 - i * 0.115));
                        dc.DrawEllipse(Flat(0xFFFFFF, on * 0.75), null, new Point(-0.04, 0.3), 0.022, 0.03);
                    });
                    break;
                case "party": Disco(dc, e, w, cx, cy, s, t, on); break;
                case "smoke": Smoke(dc, e, w, cx, s, t, on, false); break;
                case "fog": Smoke(dc, e, w, cx, s, t, on, true); break;
                case "cigar":
                    double heat = 0.5 + 0.5 * Math.Pow(Math.Max(0, Math.Sin(t * 2.6 - 0.5)), 2), tx = w.Right + s * 0.02, ty = w.Y + s * 0.12; // the tip glows with every puff
                    Steam(dc, t, s * 1.35, tx, ty - s * 0.06, 1, on);
                    Glow(dc, tx, ty, s * 0.7, s * 0.6, 0xFF7A2A, on * 0.6 * heat);
                    At(dc, tx, ty, s * 1.15, 14, 1, () => // cigarette
                    {
                        dc.DrawRoundedRectangle(Flat(Mix(Hue, 0xFFFFFF, 0.85), on), null, new Rect(0.02, -0.055, 0.62, 0.11), 0.015, 0.015);
                        dc.DrawRectangle(Flat(Deep(0.12), on * 0.55), null, new Rect(0.02, 0.018, 0.62, 0.037)); // shaded underneath
                        dc.DrawRoundedRectangle(Flat(0xD99A5B, on), null, new Rect(0.62, -0.055, 0.25, 0.11), 0.02, 0.02);
                        dc.DrawRectangle(Flat(0xF1C48E, on), null, new Rect(0.62, -0.055, 0.02, 0.11));
                        dc.DrawRoundedRectangle(Flat(0x8D8D96, on), null, new Rect(-0.07, -0.05, 0.08, 0.1), 0.03, 0.03);
                        dc.DrawRoundedRectangle(Flat(Mix(0xC8401A, 0xFFB050, heat), on), null, new Rect(-0.02, -0.055, 0.05, 0.11), 0.02, 0.02);
                    });
                    for (int i = 0; i < 2; i++) // falling ash
                    {
                        double p = (t * 0.55 + i * 0.5) % 1;
                        if (t > 0.35) dc.DrawEllipse(Flat(0x9A9AA4, on * 0.8 * Fade(p)), null, new Point(tx + Math.Sin(p * 7 + i) * s * 0.07, ty + s * (0.08 + 0.75 * p * p)), s * 0.022, s * 0.016);
                    }
                    break;
                case "cloud": Clouds(dc, w, cx, s, t, on); break;
                case "death": // a candle going out: the flame flickers, dies, then thin smoke rises
                    double outAt = Math.Min(0.75, end * 0.55), alive = 1 - C((t - outAt) / 0.18), mxc = w.Right + s * 0.32, myc = cy - s * 0.75;
                    Glow(dc, mxc, myc - s * 0.5, s * (1.1 + 0.05 * Math.Sin(t * 17)), s * 1.1, on * alive * 0.55);
                    At(dc, mxc, myc, s * Pop(t), 0, 1, () => Candle(dc, t, on, alive));
                    if (t > outAt) Steam(dc, t - outAt, s, mxc, myc - s * 0.42, 1, on);
                    break;
                case "bard": // a lute with vibrating strings and notes rising from it
                    double lx = w.Right + s * 0.2, lyy = cy - s * 1.0;
                    At(dc, lx, lyy, s * 1.35 * Pop(t), 38 + Math.Sin(t * 5) * 3, 1, () => Lute(dc, t, on));
                    Drift(e, s, 5, 1.5, 0.5, (i, p, x, y, r, a) => At(dc, Math.Min(x, lx - s * 0.75), y, r, Math.Sin(p * 5 + i) * 14, 1, () => Solid(dc, Shape(i % 2 == 0 ? "\u266A" : "\u266B"), 0xFFF4D0, 0xD08A28, a)));
                    break;
                case "magic": // a star-tipped wand swings once; sparkles pour from its tip onto the text
                    double cast = Ease(C(t / 0.45)), swing = (48 - 82 * cast + Math.Sin(t * 2.6) * 7 * cast) * Math.PI / 180;
                    double hx = w.Right + s * 0.62, hy0 = w.Y + s * 0.28, tipX = hx + Math.Sin(swing) * s * 0.95, tipY = hy0 - Math.Cos(swing) * s * 0.95;
                    dc.DrawLine(Line(Hue, on, s * 0.085), new Point(hx, hy0), new Point(tipX, tipY));
                    dc.DrawLine(Line(0xFFFFFF, on, s * 0.085), new Point(hx + (tipX - hx) * 0.8, hy0 + (tipY - hy0) * 0.8), new Point(tipX, tipY));
                    Glow(dc, tipX, tipY, s * 1.1, s * 1.1, on * (0.5 + 0.08 * Math.Sin(t * 6)));
                    At(dc, tipX, tipY, s * 0.52 * Pop(t), Math.Sin(t * 2.6) * 14, 1, () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.8), on), null, StarShape));
                    for (int i = 0; i < 9; i++)
                    {
                        double u = (i + 0.5) / 9, p = (t - 0.12 - u * 0.55) / 0.95;
                        if (p > 1) p = (p + Rnd(e.Seed, i, 2)) % 1; // after the first swing they keep twinkling slowly
                        if (p <= 0) continue;
                        double gx = tipX + (w.X - s * 0.2 - tipX) * u, gy = w.Y + s * (0.02 - 0.75 * Math.Sin(Math.PI * (0.25 + 0.7 * u)) * (0.75 + 0.4 * Rnd(e.Seed, i, 0))) + p * s * 0.3;
                        Glint(dc, gx, gy, s * (0.13 + 0.12 * Rnd(e.Seed, i, 1)) * Math.Sin(p * Math.PI), on * Math.Sin(p * Math.PI));
                    }
                    break;
                case "gleam": // a few small sparkles
                    for (int i = 0; i < 4; i++)
                    {
                        double u = (i + 0.3 + 0.5 * Rnd(e.Seed, i, 0)) / 4, p = (t - u * 0.5) / 0.6;
                        if (p > 0 && p < 1) Glint(dc, w.X + w.Width * u, i % 2 == 0 ? w.Y + s * (0.12 + 0.15 * Rnd(e.Seed, i, 1)) : w.Bottom - s * (0.3 + 0.15 * Rnd(e.Seed, i, 1)), s * (0.24 + 0.14 * Rnd(e.Seed, i, 2)) * Math.Sin(p * Math.PI), Math.Sin(p * Math.PI));
                    }
                    break;
                case "coffee":
                    double fx0 = w.Right + s * 0.3, fy0 = cy - s * 1.05;
                    Glow(dc, fx0, fy0 - s * 0.35, s * 1.3, s * 1.1, on * (0.36 + 0.06 * Math.Sin(t * 2.2)));
                    Steam(dc, t, s * 1.0, fx0, fy0 - s * 0.5, 3, on);
                    At(dc, fx0, fy0, s * 1.12 * Pop(t), 2.2 * Math.Sin(t * 2.4), 1, () => Cup(dc, on));
                    break;
                case "tea":
                    double tx0 = w.Right + s * 0.3, ty0 = cy - s * 1.1;
                    Glow(dc, tx0, ty0 + s * 0.05, s * 1.15, s * 1.2, on * (0.42 + 0.07 * Math.Sin(t * 2.2)));
                    Steam(dc, t, s * 1.0, tx0, ty0 - s * 0.72, 2, on);
                    At(dc, tx0, ty0, s * 1.2 * Pop(t), 2 * Math.Sin(t * 2.4), 1, () => TeaGlass(dc, on));
                    break;
                case "search":
                    double go = Ease(C(t / Math.Max(0.8, Math.Min(end, 1.6)))), mx = w.X + w.Width * go, my = cy + Math.Sin(t * 5) * s * 0.1;
                    Glow(dc, mx, my, s * 0.95, s * 0.95, on * 0.45); // bright under the lens
                    At(dc, mx, my, s, 0, 1, () =>
                    {
                        dc.DrawLine(Line(0xA88BFF, on, 0.15), new Point(0.46, 0.46), new Point(0.86, 0.86));
                        dc.DrawEllipse(null, Line(0xFFFFFF, on, 0.08), new Point(), 0.52, 0.52);
                    });
                    break;
                case "tear": Weep(dc, e, w, s, t); break;
                case "drip":
                    for (int i = 0; i < 5; i++) // blood running down from the letters
                    {
                        double x = w.X + w.Width * ((i * 0.618 + 0.12) % 1), l = Ease(C((t - i * 0.1) / 1.1)) * s * (0.5 + 0.7 * Rnd(e.Seed, i, 0)), y0 = w.Bottom - s * 0.42, r = s * (0.045 + 0.03 * Rnd(e.Seed, i, 1));
                        if (l < 1) continue;
                        double a = C(t / 0.15) * (1 - C((t - end) / 0.9));
                        dc.DrawGeometry(Flat(Hue, a), null, Path(true, x - r * 0.8, y0, x - r * 0.7, y0 + l * 0.2, x - r * 0.6, y0 + l * 0.6, x - r, y0 + l, x - r * 1.1, y0 + l + r * 2.2, x + r * 1.1, y0 + l + r * 2.2, x + r, y0 + l, x + r * 0.6, y0 + l * 0.6, x + r * 0.7, y0 + l * 0.2, x + r * 0.8, y0));
                    }
                    break;
                case "rain": Rain(dc, e, w, cx, s, t, on); break;
                case "fire": Blaze(dc, e, w, cx, s, t, on); break;
                case "star": Stars(dc, e, w, cx, s, t, on); break;
                case "hope": Sprout(dc, w, s, t, on); break;
                case "dream": Dream(dc, e, w, cx, s, t, on); break;
                case "diamond":
                    Glow(dc, cx, w.Y - s * 0.5, s * 1.9, s * 1.3, on * 0.45);
                    At(dc, cx, w.Y - s * 0.5, s * 1.4 * Pop(t), Math.Sin(t * 2) * 5, 1, () => Gem(dc, on, t));
                    Emit(e, 7, 0.8, (i, p) => // sparkles around the stone, not on the text
                    {
                        double a = -Math.PI * ((i * 0.618 + 0.08 * Rnd(e.Seed, i, 0)) % 1), far = 0.95 + 0.35 * Rnd(e.Seed, i, 1);
                        Glint(dc, cx + Math.Cos(a) * s * far * 1.15, w.Y - s * 0.32 + Math.Sin(a) * s * far * 0.85, s * (0.16 + 0.2 * Rnd(e.Seed, i, 2)), on * Math.Sin(p * Math.PI));
                    });
                    break;
                case "moon":
                    Moon(dc, w.Right + s * 0.15, cy - s * 0.95, s, on);
                    for (int i = 0; i < 9; i++)
                        Glint(dc, w.X - s * 0.6 + (w.Width + s * 0.1) * ((i * 0.618 + 0.1) % 1), cy - s * (0.7 + 1.0 * Rnd(e.Seed, i, 0)), s * (0.08 + 0.14 * Rnd(e.Seed, i, 2)), on * (0.55 + 0.45 * Math.Sin(t * 3 + i * 2)));
                    break;
                case "sun": Sunrise(dc, w, cx, s, t, on); break;
                case "phone": Ringing(dc, w, cx, s, t, on); break;
                case "shout": Shout(dc, w, cx, cy, s, t, on); break;
                case "break":
                    for (int i = 0; i < 7; i++) // cracks in glass
                    {
                        double a = i * 0.9 + Rnd(e.Seed, i, 0), x = cx, y = cy, grow = C(t / 0.12);
                        for (int k = 0; k < 4; k++)
                        {
                            double b = a + (Rnd(e.Seed, i * 5 + k, 1) - 0.5) * 0.9, l = s * (0.3 + 0.35 * Rnd(e.Seed, i * 5 + k, 2)) * grow, x1 = x + Math.Cos(b) * l * 1.5, y1 = y + Math.Sin(b) * l;
                            dc.DrawLine(Line(0xFFFFFF, on * (0.75 - k * 0.15), s * (0.03 - k * 0.005)), new Point(x, y), new Point(x1, y1));
                            x = x1; y = y1;
                        }
                    }
                    Emit(e, 40, 1.0, (i, p) =>
                    {
                        if (i > 15) return;
                        double a = Rnd(e.Seed, i, 0) * 2 * Math.PI, v = 0.7 + Rnd(e.Seed, i, 1) * 1.4, q = 0.6 + Rnd(e.Seed, i, 2) * 0.8;
                        At(dc, cx + (Rnd(e.Seed, i, 3) - 0.5) * w.Width + Math.Cos(a) * v * s * p, cy + Math.Sin(a) * v * s * p * 0.7 + 1.8 * s * p * p, s * 0.26 * q, i * 70 + p * 260, 0.4 + 0.6 * Math.Abs(Math.Cos(p * 7 + i)), () => Solid(dc, Poly(0, -0.5, 0.36, 0.1, 0.1, 0.45, -0.32, 0.2), 0xFFFFFF, 0x5A8AB8, Fade(p) * 0.85));
                    });
                    break;
                case "speed": Rush(dc, e, w, cx, cy, s, t, on); break;
                case "wind": Gust(dc, e, w, cx, cy, s, t, on); break;
                case "fly": PaperPlane(dc, e, w, cx, s, t, on); break;
                case "wings":
                    Glow(dc, cx, cy, w.Width / 2 + s * 1.7, s * 1.5, on * 0.3);
                    foreach (int side in new[] { -1, 1 })
                    {
                        dc.PushTransform(new MatrixTransform(side, 0, 0, 1, side < 0 ? w.X - s * 0.08 : w.Right + s * 0.08, cy + s * 0.22));
                        SpreadWing(dc, s * 1.3, Ease(C(t / 0.4)), 1.5 * Math.Sin(t * 5), on);
                        dc.Pop();
                    }
                    break;
                case "bird":
                    for (int i = 0; i < 6; i++) // seagulls that flap a few times and glide; distant ones are small and faint
                    {
                        double near = (i * 0.618 + 0.3) % 1, way = (i * 0.19 + t * (0.13 + 0.12 * near)) % 1.1, edge = Soft(way / 0.14) * Soft((1.1 - way) / 0.14);
                        double beats = 0.25 + 0.75 * Soft(0.5 + 0.9 * Math.Sin(t * 1.9 + i * 2.1)), flap = Math.Sin(t * 10 + i * 1.7) * beats + 0.25 * (1 - beats);
                        Gull(dc, w.X - s * 0.5 + way * (w.Width + s), cy - s * (0.95 + 0.27 * (i * 2 % 5)) + Math.Sin(t * 1.6 + i) * s * 0.08 - flap * s * 0.03, s * (0.2 + 0.24 * near), flap, Mix(Hue, 0xFFFFFF, 0.25 + 0.65 * near), on * edge * (0.6 + 0.4 * near));
                    }
                    break;
                case "bolt": // forking lightning from the sky; each strike in a different place and shape
                    for (int i = 0; i < 2; i++)
                    {
                        double struck = t - i * 0.42;
                        if (struck < 0) continue;
                        int round = (int)(struck / 0.84);
                        double p = struck - round * 0.84, side = i == 0 ? 1 : -1;
                        double lit = C(p / 0.04) * (0.72 + 0.28 * Math.Cos(p * 38)) * (1 - Soft((p - 0.22) / 0.4));
                        if (lit < 0.01) continue;
                        double foot = cx + side * (w.Width / 2 + s * (0.1 + 0.25 * Rnd(e.Seed, round * 2 + i, 5)));
                        Glow(dc, foot, cy - s * 0.6, s * 1.7, s * 1.9, on * lit * 0.55);
                        Glow(dc, foot, w.Bottom, s * 0.8, s * 0.3, on * lit * 0.8);
                        Lightning(dc, e.Seed + round * 7 + i * 3, foot + side * s * 0.35, w.Y - s * 1.55, foot, w.Bottom, s, C(p / 0.09), on * lit);
                    }
                    break;
                case "bang":
                    double blast = 1 - Math.Pow(1 - C(t / 0.35), 3), gone = 1 - C((t - 0.3) / 0.4);
                    Glow(dc, cx, cy, w.Width / 2 + s * (0.8 + 1.4 * blast), s * (0.8 + 1.4 * blast), on * 0.55 * (1 - Soft(t / 0.75)));
                    double shock = C(t / 0.55); // shock ring that thins as it expands
                    if (shock < 1) dc.DrawEllipse(null, Line(Mix(Hue, 0xFFFFFF, 0.5), 1 - shock, Math.Max(0.5, s * 0.11 * (1 - shock))), new Point(cx, cy), w.Width / 2 + s * (0.1 + 1.5 * (1 - (1 - shock) * (1 - shock))), s * (0.4 + 1.3 * (1 - (1 - shock) * (1 - shock))));
                    for (int i = 0; i < 16; i++) // embers flying off and falling
                    {
                        double p = C(t / (0.7 + 0.5 * Rnd(e.Seed, i, 0))), a = (i + Rnd(e.Seed, i, 1)) * Math.PI / 8, v = 0.8 + 0.9 * Rnd(e.Seed, i, 2);
                        if (p >= 1) continue;
                        double run = 1 - (1 - p) * (1 - p);
                        Dot(dc, cx + Math.Cos(a) * (w.Width / 2 + s * v * run), cy + Math.Sin(a) * s * (0.3 + v * run) + s * 1.1 * p * p, s * (0.035 + 0.04 * Rnd(e.Seed, i, 3)) * (1 - 0.6 * p), i % 3 == 0 ? 0xFFE0B0 : 0xFF7A2A, on * Soft((1 - p) / 0.5));
                    }
                    for (int i = 0; i < 18; i++) // rays opening around the word
                    {
                        double a = i * Math.PI / 9 + 0.17, reach = i % 2 == 0 ? 1 : 0.62, ux = Math.Cos(a), uy = Math.Sin(a);
                        double x0 = cx + ux * (w.Width / 2 + s * (0.1 + 0.35 * blast)), y0 = cy + uy * s * (0.5 + 0.35 * blast), l = s * 0.75 * reach * Math.Sin(Math.PI * (0.15 + 0.6 * blast)), b = s * 0.055;
                        dc.DrawGeometry(Flat(i % 2 == 0 ? Hue : Mix(Hue, 0xFFFFFF, 0.6), gone), null, Poly(x0 - uy * b, y0 + ux * b, x0 + ux * l, y0 + uy * l, x0 + uy * b, y0 - ux * b));
                    }
                    break;
                case "clock": Glow(dc, cx, cy - s * 1.22, s * 1.25, s * 1.1, on * 0.42); At(dc, cx, cy - s * 1.22, s * 1.12 * Pop(t), 0, 1, () => Watch(dc, t, on)); break;
                case "drunk": Dizzy(dc, e, w, cx, s, t, on); break;
                case "drink":
                    Glow(dc, w.Right + s * 0.28, cy - s * 1.25, s * 1.1, s * 1.2, on * (0.4 + 0.06 * Math.Sin(t * 3)));
                    At(dc, w.Right + s * 0.28, cy - s * 1.15, s * 1.05 * Pop(t), Math.Sin(t * 3) * 5, 1, () => WineGlass(dc, t, on, Ease(C(t / Math.Max(0.6, Math.Min(end, 1.2))))));
                    break;
                case "eye": Iris(dc, cx, cy, s, t, on, Math.Max(0.02, Ease(C(t / 0.35)) * (1 - Ease(C((t - end) / 0.35))))); break;
                case "wave": Sea(dc, w, cx, s, t, on); break;
                case "crown": King(dc, e, w, cx, s, t, on); break;
                case "soul": Soul(dc, e, w, cx, cy, s, t, on); break;
                case "universe": Galaxy(dc, e, w, cx, cy, s, t, on); break;
                case "doom": Doom(dc, e, w, cx, cy, s, t, on); break;
                case "life": Lifetime(dc, e, w, cx, s, t, end, on); break;
                case "spark": Sparks(dc, e, w, cy, s, t, end, on); break;
                case "donkey": Donkey(dc, cx, cy, s, t, on); break;
                case "candle": Candelabra(dc, w, cx, s, t, on); break;
                case "sultan": Turban(dc, w, cx, s, t, on); break;
                case "god": Heaven(dc, e, w, cx, s, t, on); break;
                case "rap": Mic(dc, w, cx, s, t, on); break;
                case "pop": Bubbles(dc, e, w, s, t, on); break;
                case "rock": Rock(dc, w, cx, s, t, on); break;
                case "jazz": Jazz(dc, e, w, s, t, on); break;
                case "portal": Portal(dc, e, w, cx, cy, s, t, on); break;
                case "day": Day(dc, w, cx, s, t, end, on); break;
                case "sky": Sky(dc, e, w, cx, s, t, on); break;
                case "kill": Dagger(dc, e, w, cx, s, t, on); break;
                case "torture": Chains(dc, w, cy, s, t, on); break;
                case "onering": OneRing(dc, e, w, cx, cy, s, t, end, on); break;
                case "superman": Cape(dc, e, w, cx, cy, s, t, on); break;
                case "hero": Honor(dc, e, w, cx, cy, s, t, on); break;
                case "hulk": Smash(dc, e, w, cx, cy, s, t, on); break;
                case "thor": Hammer(dc, e, w, cx, s, t, on); break;
                case "loki": Trickster(dc, e, w, cx, s, t, on); break;
                case "zeus": Olympus(dc, e, w, cx, s, t, on); break;
                case "ironman": Reactor(dc, e, w, cx, s, t, on); break;
                case "spider": Web(dc, e, w, cx, s, t, on); break;
                case "batman": NightSignal(dc, e, w, cx, s, t, on); break;
                case "trident": Trident(dc, e, w, cx, s, t, on); break;
                case "medusa": Serpents(dc, e, w, cx, s, t, on); break;
                case "zombie": Zombie(dc, e, w, cx, s, t, on); break;
                case "robot": Robot(dc, w, cx, s, t, on); break;
                case "paradise": Paradise(dc, e, w, cx, s, t, on); break;
                case "hell": Hell(dc, e, w, cx, s, t, on); break;
                case "poison": Poison(dc, e, w, cx, s, t, end, on); break;
                case "chem": Flask(dc, e, w, cx, s, t, on); break;
                case "techno": Bars(dc, w, cx, s, t, on); break;
                case "angel":
                    double hy = w.Y - s * 0.12 + Math.Sin(t * 3) * s * 0.05;
                    Neon(dc, Ball(cx, hy, s * 0.5, s * 0.13), 0xFFFFFF, on, s * 0.065);
                    Glow(dc, cx, hy, s * 1.5, s * 0.9, on * 0.45);
                    foreach (int side in new[] { -1, 1 }) // wings flapping slowly on both sides of the word
                    {
                        dc.PushTransform(new MatrixTransform(side, 0, 0, 1, side < 0 ? w.X - s * 0.1 : w.Right + s * 0.1, cy + s * 0.2));
                        SpreadWing(dc, s, Ease(C(t / 0.4)), Math.Sin(t * 4), on);
                        dc.Pop();
                    }
                    break;
                case "devil": Devil(dc, e, w, cx, s, t, on); break;
                case "bye": Dust(dc, e, w, s, t); break;
                case "camera":
                    double shot = t % 0.85, flash = Math.Exp(-shot * 5) * C(shot / 0.05); // shoots several in a row
                    Glow(dc, cx + s * 0.42, cy - s * 1.5, s * 1.5, s * 1.2, 0xFFFFFF, on * 0.6 * flash);
                    At(dc, cx, cy - s * 1.2, s * 1.05 * Pop(t), -4, 1, () => Camera(dc, on, flash));
                    break;
                case "world": Globe(dc, cx, cy, s * 1.6 * (0.7 + 0.3 * Ease(C(t / 0.3))), t * 60, on); break;
                case "butterfly": Butterflies(dc, w, cx, s, t, on); break;
                case "pulse":
                    double pw = w.Width + 2 * s, head = C(t / 1.1), py0 = w.Bottom + s * 0.45;
                    var beatLine = new StreamGeometry();
                    Point tip = new Point(w.X - s, py0);
                    using (var c = beatLine.Open())
                    {
                        c.BeginFigure(tip, false, false);
                        for (int i = 1; i <= 180 * head; i++)
                        {
                            double u = i / 180.0, h = Trace(u * 3 % 1);
                            tip = new Point(w.X - s + pw * u, py0 + h * s * 0.5);
                            c.LineTo(tip, true, true);
                        }
                    }
                    beatLine.Freeze();
                    Neon(dc, beatLine, 0xFF3050, on, s * 0.045);
                    double jump = C(Math.Abs(tip.Y - py0) / (s * 0.4)), since = ((head * 3 - 0.45) % 1 + 1) % 1, after = head * 3 > 0.45 ? 1.5 * Soft(since / 0.2) * Math.Exp(-4.5 * since) : 0;
                    Glow(dc, cx, cy, w.Width / 2 + s, s * 1.2, on * 0.45 * after); // the space behind the word warms up on every beat
                    Glow(dc, tip.X, tip.Y, s * (0.4 + 0.3 * jump), s * (0.4 + 0.3 * jump), on * 0.8);
                    Dot(dc, tip.X, tip.Y, s * 0.07, 0xFFFFFF, on);
                    break;
                case "jail":
                    double down = Bounce(C(t / 0.35));
                    int bars = Math.Max(4, (int)(w.Width / (s * 0.6)) + 1);
                    double top = cy - s * 1.05 - (1 - down) * 2.5 * s, l0 = w.X - s * 0.3, l1 = w.Width + s * 0.6; // the bars are darker than the text to keep the lyrics readable
                    Action<Rect> rod = q => // round iron: dark body, light along one edge
                    {
                        bool tall = q.Height > q.Width; double r = Math.Min(q.Width, q.Height) / 2;
                        dc.DrawRoundedRectangle(Flat(Deep(0.5), on * 0.92), null, q, r, r);
                        dc.DrawLine(Round(Deep(0.12), on * 0.8, r * 0.5), tall ? new Point(q.X + r * 0.7, q.Y + r * 1.5) : new Point(q.X + r * 1.5, q.Y + r * 0.7), tall ? new Point(q.X + r * 0.7, q.Bottom - r * 1.5) : new Point(q.Right - r * 1.5, q.Y + r * 0.7));
                    };
                    for (int i = 0; i <= bars; i++) rod(new Rect(l0 + l1 * i / bars - s * 0.055, top - s * 0.06, s * 0.11, s * 2.22));
                    foreach (double y in new[] { 0.1, 1.88 })
                    {
                        rod(new Rect(l0 - s * 0.16, top + y * s, l1 + s * 0.32, s * 0.15));
                        for (int i = 0; i <= bars; i++) dc.DrawEllipse(Flat(Deep(0.08), on), null, new Point(l0 + l1 * i / bars, top + y * s + s * 0.075), s * 0.035, s * 0.035); // rivets
                    }
                    break;
                case "drop": case "shake": case "crazy": case "quiet": break; // only the word moves
            }
        }

        // ---- Solid icons (on a one-unit canvas) ----

        static readonly Geometry StarShape = MakeStar();

        static Geometry MakeStar()
        {
            var n = new double[20];
            for (int i = 0; i < 10; i++) { double a = i * Math.PI / 5, r = i % 2 == 0 ? 0.5 : 0.23; n[i * 2] = Math.Sin(a) * r; n[i * 2 + 1] = -Math.Cos(a) * r; }
            return Poly(n);
        }

        // Half size of a glyph from the font (for the sign on the coin).
        static readonly Dictionary<string, Geometry> Halves = new Dictionary<string, Geometry>();
        static Geometry Half(string glyph)
        {
            Geometry g;
            if (Halves.TryGetValue(glyph, out g)) return g;
            g = Geometry.Combine(Shape(glyph), Geometry.Empty, GeometryCombineMode.Union, new ScaleTransform(0.46, 0.46), 0.002, ToleranceType.Absolute);
            g.Freeze();
            return Halves[glyph] = g;
        }

        // Flat cloud: the union of a few circles and a base.
        static readonly Geometry CloudShape = MakeCloud();
        static Geometry MakeCloud()
        {
            Geometry g = new RectangleGeometry(new Rect(-0.62, -0.16, 1.24, 0.32), 0.16, 0.16);
            foreach (double[] q in new[] { new[] { -0.3, -0.16, 0.22 }, new[] { 0.06, -0.28, 0.32 }, new[] { 0.36, -0.12, 0.2 } })
                g = Geometry.Combine(g, new EllipseGeometry(new Point(q[0], q[1]), q[2], q[2]), GeometryCombineMode.Union, null, 0.002, ToleranceType.Absolute);
            g.Freeze();
            return g;
        }
        static void Puff(DrawingContext dc, double x, double y, double size, int rgb, double alpha) { At(dc, x, y, size, 0, 1, () => dc.DrawGeometry(Flat(rgb, alpha), null, CloudShape)); }

        static readonly Geometry Thermometer = MakeThermometer();
        static Geometry MakeThermometer()
        {
            Geometry g = Geometry.Combine(new RectangleGeometry(new Rect(-0.1, -0.52, 0.2, 0.9), 0.1, 0.1), new EllipseGeometry(new Point(0, 0.34), 0.18, 0.18), GeometryCombineMode.Union, null, 0.002, ToleranceType.Absolute);
            g.Freeze();
            return g;
        }

        static readonly Geometry BoltShape = Poly(0.1, -0.5, -0.26, 0.08, -0.02, 0.08, -0.12, 0.5, 0.28, -0.12, 0.04, -0.12, 0.22, -0.5);
        static Geometry WingFeather(double l) { return Path(true, 0, 0, l * 0.2, -l * 0.26, l * 0.75, -l * 0.26, l, -l * 0.04, l * 0.7, l * 0.1, l * 0.25, l * 0.12, 0, 0); }

        static Geometry Wavy(double x0, double x1, double y, double height, double pace, double phase)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x0, y + Math.Sin(x0 * pace + phase) * height), false, false);
                double step = Math.Max(3, (x1 - x0) / 60);
                for (double x = x0 + step; x <= x1; x += step) c.LineTo(new Point(x, y + Math.Sin(x * pace + phase) * height), true, true);
            }
            g.Freeze();
            return g;
        }

        // Shouting: thick crescents of sound on both sides, thinner outward.
        static void Shout(DrawingContext dc, Rect w, double cx, double cy, double s, double t, double on)
        {
            double push = 0.5 + 0.5 * Math.Sin(t * 13);
            Glow(dc, cx, cy, w.Width / 2 + s * 1.7, s * 1.5, on * (0.3 + 0.14 * push));
            for (int i = 0; i < 4; i++)
            {
                double p = (t * 1.35 + i / 4.0) % 1, a = on * Soft(p / 0.12) * Soft((1 - p) / 0.55), r = s * (0.42 + 1.25 * p), thick = s * (0.2 - 0.13 * p), half = 0.62 + 0.12 * p;
                foreach (int side in new[] { -1, 1 })
                {
                    double x = (side < 0 ? w.X : w.Right) - side * s * 0.18;
                    var g = new StreamGeometry();
                    using (var c = g.Open()) // crescent from a large outer arc and a small inner one
                    {
                        for (int k = 0; k <= 12; k++)
                        {
                            double b = -half + 2 * half * k / 12; Point q = new Point(x + side * Math.Cos(b) * r, cy + Math.Sin(b) * r);
                            if (k == 0) c.BeginFigure(q, true, true); else c.LineTo(q, true, true);
                        }
                        for (int k = 11; k > 0; k--)
                        {
                            double b = -half + 2 * half * k / 12, into = r - thick * Math.Cos(b / half * Math.PI / 2);
                            c.LineTo(new Point(x + side * Math.Cos(b) * into, cy + Math.Sin(b) * into), true, true);
                        }
                    }
                    g.Freeze();
                    dc.DrawGeometry(Flat(i % 2 == 0 ? Hue : Mix(Hue, 0xFFFFFF, 0.45), a), null, g);
                }
            }
        }

        // Three flat waves below the text flowing against each other; the lower ones are shorter and darker.
        // Sea: three rows of waves, dark and slow in the back, light and fast in front. Sharp crests with foam, wide troughs.
        static void Sea(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double swell = Ease(C(t / 0.5));
            int foam = Mix(Hue, 0xFFFFFF, 0.8);
            for (int k = 2; k >= 0; k--)
            {
                double half = (w.Width / 2 + s * (1.05 - k * 0.18)) * swell, y0 = w.Bottom + s * (0.24 - k * 0.15), length = s * (1.35 + 0.3 * k), run = t * (1.15 - 0.25 * k) + k * 0.37, high = s * (0.4 - 0.02 * k), deep = s * (k == 0 ? 0.36 : 0.2);
                if (half < s * 0.3) continue;
                Func<double, double> side = x => { double u = Math.Abs(x) / half; return Soft((1 - u) / 0.6); };
                Func<double, double> crest = x => { double u = 0.5 + 0.5 * Math.Sin((x / length - run) * 2 * Math.PI); return u * u * (0.75 + 0.25 * Math.Sin(x / s * 0.9 + k * 2)); };
                const int N = 56;
                var water = new StreamGeometry(); var top = new StreamGeometry();
                using (var c = water.Open()) using (var f = top.Open())
                {
                    c.BeginFigure(new Point(cx - half, y0), true, true);
                    bool up = false;
                    for (int i = 0; i <= N; i++)
                    {
                        double x = -half + 2 * half * i / N, m = crest(x), a = side(x);
                        var p = new Point(cx + x, y0 - high * m * a);
                        c.LineTo(p, true, true);
                        bool white = m * a > 0.16;
                        if (white && up) f.LineTo(p, true, true); else if (white) f.BeginFigure(p, false, false);
                        up = white;
                    }
                    for (int i = N; i >= 0; i--) { double x = -half + 2 * half * i / N; double u = x / half, bow = 1 - u * u; c.LineTo(new Point(cx + x, y0 + deep * bow * (0.8 + 0.2 * Math.Sin(x / s * 3.1 - t * 1.6))), true, true); }
                }
                water.Freeze(); top.Freeze();
                dc.DrawGeometry(Flat(k == 0 ? Hue : Deep(0.2 + 0.2 * k), on * (k == 0 ? 0.92 : 0.85)), null, water);
                dc.DrawGeometry(null, Round(foam, on * (1 - 0.35 * k), s * (0.055 - 0.012 * k)), top);
                if (k > 0) continue;
                for (int i = 0; i < 7; i++) // drops splashing from the front wave
                {
                    double q = (t * 0.95 + i * 0.37) % 1, x0 = (Rnd(i, 5, 0) * 1.5 - 0.75) * half, r = s * (0.03 + 0.03 * Rnd(i, 5, 1)) * (1 - 0.5 * q);
                    dc.DrawEllipse(Flat(foam, on * swell * Fade(q)), null, new Point(cx + x0 + s * 0.35 * q, y0 - high * 0.6 - s * 1.5 * q * (1 - q)), r, r);
                }
            }
        }

        static void Ripple(DrawingContext dc, double x, double y, double r, int rgb, double alpha)
        {
            if (alpha <= 0.02 || r <= 0) return;
            dc.DrawEllipse(null, Line(rgb, alpha, Math.Max(0.6, r * 0.07)), new Point(x, y), r, r * 0.28);
            dc.DrawEllipse(null, Line(rgb, alpha * 0.5, Math.Max(0.5, r * 0.05)), new Point(x, y), r * 0.6, r * 0.17);
        }

        // Roof light: the bulb turns inside the glass; its light sweeps both sides and flares when it faces us.
        static void Siren(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double foot = w.Y - s * 0.02, up = Pop(t), r = s * 0.36 * up, high = s * 0.62 * up, y = foot - s * 0.14 - high * 0.42, turn = t * 5.2;
            int pale = Mix(Hue, 0xFFFFFF, 0.78);
            foreach (double a in new[] { turn, turn + Math.PI })
            {
                double way = Math.Cos(a), far = way * s * 3.1, open = s * (0.2 + 0.5 * Math.Abs(way)), lit = Math.Abs(way) * (0.75 + 0.25 * Math.Sin(a));
                if (lit < 0.03) continue;
                byte red = (byte)(Hue >> 16), green = (byte)(Hue >> 8), blue = (byte)Hue; // beam fading toward its end
                var ray = new LinearGradientBrush(Color.FromArgb((byte)(150 * C(on * lit)), red, green, blue), Color.FromArgb(0, red, green, blue), new Point(cx, y), new Point(cx + far, y)) { MappingMode = BrushMappingMode.Absolute };
                ray.Freeze();
                dc.DrawGeometry(ray, null, Poly(cx, y - s * 0.05, cx + far, y - open, cx + far, y + open, cx, y + s * 0.05));
            }
            double flash = Math.Pow(Math.Max(0, Math.Sin(turn)), 6) + Math.Pow(Math.Max(0, -Math.Sin(turn)), 6);
            Glow(dc, cx, y, s * 2, s * 1.6, on * (0.4 + 0.5 * flash));
            dc.DrawGeometry(Flat(Mix(Deep(0.3), Hue, 0.4 + 0.6 * flash), on), null, Path(true, cx - r, foot - s * 0.12, cx - r, foot - high * 0.8, cx - r * 0.75, foot - s * 0.12 - high, cx, foot - s * 0.12 - high, cx + r * 0.75, foot - s * 0.12 - high, cx + r, foot - high * 0.8, cx + r, foot - s * 0.12));
            dc.DrawEllipse(Flat(pale, on * (0.45 + 0.55 * flash)), null, new Point(cx + Math.Cos(turn) * r * 0.45, y), r * (0.2 + 0.16 * flash), high * 0.24);
            dc.DrawLine(Round(0xFFFFFF, on * 0.65, s * 0.05), new Point(cx - r * 0.62, foot - s * 0.26), new Point(cx - r * 0.55, foot - high * 0.82));
            dc.DrawRoundedRectangle(Flat(pale, on), null, new Rect(cx - s * 0.5 * up, foot - s * 0.15, s * up, s * 0.15), s * 0.05, s * 0.05);
        }
        // Flying seagull. flap: wings down at -1, up at 1.
        // Butterfly: flutters in and settles on the word, opening and closing its wings; two small ones circle around.
        static void Butterflies(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double way = Soft(t / 0.75), loose = 1 - way, land = w.Right - Math.Min(w.Width * 0.25, s * 0.8);
            double x = w.X - s * 0.3 + (land - w.X + s * 0.3) * way + Math.Sin(t * 9) * s * 0.12 * loose, y = w.Y - s * (0.3 + 0.75 * loose) + Math.Sin(t * 13) * s * 0.14 * loose;
            Glow(dc, x, y, s * 1.2, s * 0.95, on * 0.34);
            for (int i = 0; i < 2; i++)
            {
                double a = t * (1.3 + i * 0.35) + i * 3.4 + 2.6;
                Monarch(dc, cx + Math.Cos(a) * (w.Width / 2 + s * 0.3), w.Y - s * (0.62 + i * 0.12) + Math.Sin(a * 1.7) * s * 0.3, s * (0.5 - i * 0.08), 16 * Math.Sin(a * 2), 0.62 + 0.38 * Math.Sin(t * 15 + i * 2), on * Soft(t / 0.25) * 0.85);
            }
            Monarch(dc, x, y, s * 1.05, 14 + 16 * loose * Math.Sin(t * 8), (0.6 + 0.4 * Math.Sin(t * 17)) * loose + (0.74 + 0.26 * Math.Cos((t - 0.75) * 3.2)) * way, on);
        }
        // flap: visible width of the wings, 1 when fully open.
        static void Monarch(DrawingContext dc, double x, double y, double size, double turn, double flap, double on)
        {
            int dark = Deep(0.82);
            foreach (int side in new[] { -1, 1 })
                At(dc, x, y, size, turn, side * Math.Max(0.12, flap), () =>
                {
                    Pen edge = Round(dark, on, 0.065), vein = Round(dark, on, 0.024);
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.25), on), edge, WingLow);
                    dc.DrawGeometry(Flat(Hue, on), edge, WingTop);
                    foreach (double[] v in new[] { new[] { 0.5, -0.5 }, new[] { 0.6, -0.33 }, new[] { 0.5, -0.12 }, new[] { 0.42, 0.18 }, new[] { 0.28, 0.36 } })
                        dc.DrawLine(vein, new Point(0.05, v[1] > 0 ? 0.06 : -0.02), new Point(v[0], v[1]));
                    foreach (double[] v in new[] { new[] { 0.5, -0.56 }, new[] { 0.62, -0.47 }, new[] { 0.67, -0.36 }, new[] { 0.62, -0.24 }, new[] { 0.46, 0.24 }, new[] { 0.41, 0.36 } })
                        dc.DrawEllipse(Flat(0xFFFFFF, on), null, new Point(v[0], v[1]), 0.022, 0.022);
                });
            At(dc, x, y, size, turn, 1, () =>
            {
                dc.DrawGeometry(Flat(dark, on), null, Ball(0, 0.04, 0.045, 0.25));
                dc.DrawGeometry(Flat(dark, on), null, Ball(0, -0.23, 0.055, 0.055));
                Pen feeler = Round(dark, on, 0.022);
                foreach (int side in new[] { -1, 1 }) dc.DrawGeometry(null, feeler, Path(false, 0, -0.25, side * 0.02, -0.36, side * 0.08, -0.44, side * 0.16, -0.46));
            });
        }

        // Flying: a paper plane loops over the word, leaving a dashed trail.
        static Point PlaneAt(double u, Rect w, double s)
        {
            double loop = C((u - 0.3) / 0.4), a = loop * Math.PI * 2, r = s * 0.52;
            double way = u < 0.3 ? u * 1.5 : u < 0.7 ? 0.45 + (u - 0.3) * 0.25 : 0.55 + (u - 0.7) * 1.5;
            return new Point(w.X - s * 0.7 + (w.Width + s * 1.4) * way + r * Math.Sin(a), w.Y - s * (0.28 + 0.25 * way) - r * (1 - Math.Cos(a)));
        }
        static void PaperPlane(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double time = Math.Max(1.2, Math.Min(2.6, e.Span)), u = (0.06 + t / time) % 1.25;
            Pen dash = null;
            for (int i = 2; i < 34; i++)
            {
                double back = (Math.Floor(u / 0.014) - i) * 0.014;
                if (((int)Math.Round(back / 0.014) & 1) != 0 || back < 0 || back > 1) continue;
                dash = Round(Hue, on * (1 - i / 34.0) * 0.9 * Soft((1 - back) / 0.1), s * 0.04);
                dc.DrawLine(dash, PlaneAt(back, w, s), PlaneAt(back + 0.011, w, s));
            }
            if (u > 1.05) return;
            Point p = PlaneAt(u, w, s), q = PlaneAt(u + 0.004, w, s);
            double seen = on * Soft(u / 0.05) * Soft((1.05 - u) / 0.1);
            Glow(dc, p.X, p.Y, s * 0.95, s * 0.8, seen * 0.36);
            At(dc, p.X, p.Y, s * 0.78, Math.Atan2(q.Y - p.Y, q.X - p.X) * 180 / Math.PI, 1, () =>
            {
                dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.45), seen), null, Poly(0.52, 0, -0.5, -0.36, -0.3, -0.03));
                dc.DrawGeometry(Flat(Deep(0.5), seen), null, Poly(0.52, 0, -0.3, -0.03, -0.24, 0.3, -0.12, 0.09));
                dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.9), seen), null, Poly(0.52, 0, -0.16, 0.06, -0.52, 0.2, -0.3, -0.03));
            });
        }
        internal static void Gull(DrawingContext dc, double x, double y, double size, double flap, int rgb, double alpha)
        {
            At(dc, x, y, size, -5, 1, () =>
            {
                Brush b = Flat(rgb, alpha);
                foreach (int k in new[] { -1, 1 })
                    dc.DrawGeometry(b, null, Path(true, 0.1 * k, -0.02, 0.2 * k, -0.22 - 0.2 * flap, 0.55 * k, -0.36 - 0.34 * flap, k, -0.06 - 0.55 * flap, 0.68 * k, -0.2 - 0.3 * flap, 0.36 * k, -0.08 - 0.1 * flap, 0.08 * k, 0.1));
                dc.DrawGeometry(b, null, Path(true, 0.34, 0.02, 0.2, -0.1, -0.1, -0.08, -0.34, 0.09, -0.12, 0.14, 0.14, 0.14, 0.34, 0.02));
            });
        }
        // Kiss: lipstick marks pressed around the word one after another.
        static void Lips(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            bool wide = w.Width > s * 2.4;
            Print(dc, w.Right - s * 0.02, w.Y - s * 0.12, s * 1.15, 16, t - 0.04, s, on);
            Print(dc, w.X + s * 0.05, w.Y - s * 0.2, s * 0.85, -20, t - 0.42, s, on);
            if (wide) Print(dc, cx - s * 0.1, w.Y - s * 0.42, s * 0.68, -6, t - 0.8, s, on);
        }
        static void Print(DrawingContext dc, double x, double y, double size, double turn, double t, double s, double on)
        {
            if (t <= 0) return;
            double press = Soft(t / 0.16), ring = C((t - 0.12) / 0.4);
            Glow(dc, x, y, size * 1.05, size * 0.85, on * press * 0.3);
            At(dc, x, y, size * (1.45 - 0.45 * press - 0.06 * Math.Sin(C((t - 0.16) / 0.2) * Math.PI)), turn, 1, () => dc.DrawGeometry(Flat(Hue, on * press), null, KissMark));
            if (ring > 0 && ring < 1) // a few dashes fly out as the lips touch
                for (int i = 0; i < 8; i++)
                {
                    double a = (i + 0.5) * Math.PI / 4 + turn * Math.PI / 180, r0 = size * (0.56 + 0.16 * Soft(ring)), r1 = r0 + size * 0.11 * (1 - ring);
                    dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.45), on * (1 - ring), s * 0.035), new Point(x + Math.Cos(a) * r0, y + Math.Sin(a) * r0 * 0.8), new Point(x + Math.Cos(a) * r1, y + Math.Sin(a) * r1 * 0.8));
                }
        }
        static readonly Geometry KissMark = MakeKiss();
        static Geometry MakeKiss()
        {
            Geometry upper = Path(true, -0.5, -0.05, -0.38, -0.12, -0.27, -0.33, -0.14, -0.33, -0.07, -0.33, -0.03, -0.27, 0, -0.23, 0.03, -0.27, 0.07, -0.33, 0.14, -0.33, 0.27, -0.33, 0.38, -0.12, 0.5, -0.05,
                0.36, -0.045, 0.24, -0.075, 0.13, -0.075, 0.07, -0.075, 0.04, -0.05, 0, -0.05, -0.04, -0.05, -0.07, -0.075, -0.13, -0.075, -0.24, -0.075, -0.36, -0.045, -0.5, -0.05);
            Geometry lower = Path(true, -0.43, 0.0, -0.32, 0.23, -0.17, 0.33, 0, 0.33, 0.17, 0.33, 0.32, 0.23, 0.43, 0.0, 0.3, 0.035, 0.16, 0.065, 0, 0.065, -0.16, 0.065, -0.3, 0.035, -0.43, 0.0);
            Geometry g = Geometry.Combine(upper, lower, GeometryCombineMode.Union, null, 0.001, ToleranceType.Absolute);
            foreach (double k in new[] { -0.26, -0.17, -0.08, 0.08, 0.17, 0.26 }) g = Cut(g, Crease(k, -0.115, k * 0.9, Math.Abs(k) > 0.2 ? -0.2 : -0.275, 0.009));
            foreach (double k in new[] { -0.24, -0.12, 0, 0.12, 0.24 }) g = Cut(g, Crease(k, 0.115, k * 0.9, 0.27 - k * k * 1.3, 0.009));
            g.Freeze();
            return g;
        }
        // The fine lines of the lips: pointed at both ends, away from the edges.
        static Geometry Crease(double x0, double y0, double x1, double y1, double half)
        {
            double mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
            return Path(true, x0, y0, mx - half * 2, my, mx - half * 2, my, x1, y1, mx + half * 2, my, mx + half * 2, my, x0, y0);
        }
        static void Love(DrawingContext dc, double x, double y, double size, double turn, double a)
        {
            At(dc, x, y, size, turn, 1, () => { Solid(dc, Heart, 0xFF7AA4, 0xB00C48, a); dc.DrawGeometry(Ink(0xFFFFFF, a * 0.6), null, Gloss); });
        }

        static void Face(DrawingContext dc, double x, double y, double size, double turn, double a)
        {
            At(dc, x, y, size, turn, 1, () =>
            {
                Solid(dc, Ball(0, 0, 0.5, 0.5), 0xFFF08A, 0xE88A10, a);
                foreach (int side in new[] { -1, 1 }) dc.DrawGeometry(null, Line(0x5A2C08, a, 0.065), Path(false, side * 0.18 - 0.09, -0.06, side * 0.18 - 0.05, -0.16, side * 0.18 + 0.05, -0.16, side * 0.18 + 0.09, -0.06));
                dc.DrawGeometry(Paint(0x6A1808, 0xA83020, a), null, Path(true, -0.29, 0.07, -0.12, 0.12, 0.12, 0.12, 0.29, 0.07, 0.26, 0.42, -0.26, 0.42, -0.29, 0.07));
                dc.DrawGeometry(Ink(0xFFFFFF, a), null, Path(true, -0.25, 0.085, -0.1, 0.125, 0.1, 0.125, 0.25, 0.085, 0.2, 0.19, -0.2, 0.19, -0.25, 0.085));
            });
        }

        static void Flake(DrawingContext dc, double x, double y, double size, double turn, double a)
        {
            At(dc, x, y, size, turn, 1, () =>
            {
                Pen main = Line(0xFFFFFF, a, 0.055), thin = Line(0xE0F4FF, a, 0.04);
                for (int i = 0; i < 6; i++)
                {
                    double c = Math.Cos(i * Math.PI / 3), z = Math.Sin(i * Math.PI / 3);
                    Func<double, double, Point> at = (u, v) => new Point(c * u - z * v, z * u + c * v);
                    dc.DrawLine(main, at(0, 0), at(0.5, 0));
                    foreach (double k in new[] { 0.2, 0.34 }) foreach (int side in new[] { -1, 1 }) dc.DrawLine(thin, at(k, 0), at(k + 0.11, side * 0.12));
                }
            });
        }

        // Letter: a sheet of old paper unfolds, a quill writes it line by line, and a wax seal closes it.
        static readonly double[] Rows = { 0.62, 0.7, 0.66, 0.34 };
        static readonly Geometry QuillFeather = Path(true, 0.05, -0.1, -0.02, -0.34, 0.12, -0.68, 0.42, -0.84, 0.52, -0.56, 0.36, -0.24, 0.05, -0.1);
        static void Written(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double unfold = Ease(C(t / 0.35)), write = C((t - 0.2) / Math.Max(0.5, Math.Min(1.8, e.Span - 0.35)));
            Glow(dc, cx, w.Y - s * 0.62, s * 1.6, s * 1.25, on * 0.32);
            At(dc, cx, w.Y - s * 0.62, s * 1.35, -4 + Math.Sin(t * 1.7) * 1.5, 1, () =>
            {
                double foot = -0.44 + 0.88 * unfold;
                dc.DrawGeometry(Flat(Hue, on), null, Path(true, -0.45, -0.44, -0.15, -0.48, 0.15, -0.4, 0.45, -0.44, 0.47, -0.2, 0.43, foot - 0.2, 0.45, foot, 0.15, foot + 0.04, -0.15, foot - 0.04, -0.45, foot, -0.43, foot - 0.2, -0.47, -0.2, -0.45, -0.44));
                dc.DrawGeometry(Flat(Deep(0.3), on), null, Path(true, -0.45, foot, -0.15, foot - 0.04, 0.15, foot + 0.04, 0.45, foot, 0.3, foot - 0.09, 0.15, foot - 0.05, 0, foot - 0.07, -0.15, foot - 0.1, -0.3, foot - 0.09, -0.45, foot)); // curled edge
                Pen ink = Round(Deep(0.72), on, 0.026);
                var tip = new Point(-0.34, -0.27);
                for (int row = 0; row < Rows.Length; row++)
                {
                    double part = C(write * Rows.Length - row), q = C(part / 0.78), back = row < Rows.Length - 1 ? Soft((part - 0.78) / 0.22) : 0;
                    if (q <= 0) break;
                    var line = new StreamGeometry();
                    using (var c = line.Open())
                        for (int i = 0; i <= 64 * Rows[row] * q; i++)
                        {
                            double u = i / (64 * Rows[row]);
                            tip = new Point(-0.34 + Rows[row] * u, -0.27 + row * 0.155 + 0.03 * Math.Sin(i * 1.9) * (0.55 + 0.45 * Math.Sin(i * 0.7 + row * 2)));
                            if (i == 0) c.BeginFigure(tip, false, false); else c.LineTo(tip, (i + row * 5) % 13 != 0, true); // gaps between words
                        }
                    line.Freeze();
                    dc.DrawGeometry(null, ink, line);
                    tip = new Point(tip.X + (-0.34 - tip.X) * back, tip.Y + (-0.27 + (row + 1) * 0.155 - tip.Y) * back - 0.05 * Math.Sin(back * Math.PI)); // the quill returns to the next line
                }
                double seal = C((write - 0.96) / 0.04) * Soft((t - 0.2) / 0.4);
                if (seal > 0) { dc.DrawEllipse(Flat(0xD8404E, on * seal), null, new Point(0.27, 0.27), 0.1, 0.1); At(dc, 0.27, 0.275, 0.1, 0, 1, () => dc.DrawGeometry(Flat(0xFFC4C4, on * seal), null, Heart)); }
                double lift = Soft((write - 0.95) / 0.05);
                At(dc, tip.X + 0.1 * lift, tip.Y - 0.05 * lift, 0.85, 4 * Math.Sin(t * 23) * (1 - lift), 1, () =>
                {
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.8), on * unfold), null, QuillFeather);
                    dc.DrawLine(Round(Deep(0.5), on * unfold, 0.028), new Point(), new Point(0.31, -0.62));
                });
            });
        }

        // News: a newspaper spins in like in old films and lands above the word.
        static void Newspaper(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double fly = 1 - Math.Pow(1 - C(t / 0.5), 3), land = C((t - 0.5) / 0.3), y = w.Y - s * 0.72;
            Glow(dc, cx, y, s * 1.6, s * 1.35, on * fly * 0.3);
            At(dc, cx, y, s * 1.42 * (0.08 + 0.92 * fly + 0.05 * Math.Sin(land * Math.PI)), -7 - 540 * (1 - fly) + Math.Sin(t * 1.8) * 1.2 * land, 1, () =>
            {
                int print = Deep(0.72), soft = Deep(0.42);
                At(dc, 0.035, 0.02, 1, 4, 1, () => dc.DrawRectangle(Flat(soft, on), null, new Rect(-0.42, -0.5, 0.84, 1))); // the pages behind
                dc.DrawRectangle(Flat(Hue, on), null, new Rect(-0.42, -0.5, 0.84, 1));
                At(dc, 0, -0.375, 0.6, 0, 1, () => dc.DrawGeometry(Flat(print, on), Round(print, on, 0.02), Shape("NEWS")));
                dc.DrawRectangle(Flat(print, on), null, new Rect(-0.35, -0.26, 0.7, 0.02));
                dc.DrawRectangle(Flat(print, on), null, new Rect(-0.35, -0.2, 0.7, 0.075)); // headline
                dc.DrawRectangle(Flat(soft, on), null, new Rect(-0.35, -0.08, 0.38, 0.29)); // photo
                dc.DrawEllipse(Flat(Hue, on), null, new Point(-0.06, -0.005), 0.038, 0.038);
                dc.DrawGeometry(Flat(print, on), null, Poly(-0.35, 0.21, -0.23, 0.03, -0.14, 0.14, -0.08, 0.08, 0.03, 0.21));
                for (int i = 0; i < 4; i++) dc.DrawRectangle(Flat(soft, on), null, new Rect(0.08, -0.08 + i * 0.083, i == 3 ? 0.18 : 0.27, 0.035));
                for (int i = 0; i < 6; i++) dc.DrawRectangle(Flat(soft, on), null, new Rect(i % 2 == 0 ? -0.35 : 0.02, 0.265 + i / 2 * 0.07, i == 5 ? 0.2 : 0.33, 0.03));
            });
        }
        static void Disco(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double by = cy - s * 1.35, r = s * 0.42 * Pop(t);
            dc.DrawLine(Line(0xC0C8D8, on, s * 0.02), new Point(cx, by - s), new Point(cx, by - r));
            dc.DrawEllipse(Flat(Hue, on), null, new Point(cx, by), r, r);
            dc.PushClip(Ball(cx, by, r, r));
            Pen seam = new Pen(Flat(Deep(0.6), on), s * 0.025); seam.Freeze();
            for (int k = -2; k <= 2; k++) dc.DrawLine(seam, new Point(cx - r, by + k * r * 0.4), new Point(cx + r, by + k * r * 0.4));
            for (int k = 0; k < 6; k++) { double a = ((k + t * 0.8) % 6) / 6 * Math.PI; dc.DrawEllipse(null, seam, new Point(cx, by), Math.Abs(Math.Cos(a)) * r, r); } // as if spinning
            dc.Pop();
            for (int k = 0; k < 6; k++) // turning beams of light from the ball
            {
                double a = Math.Sin(t * 0.9 + k * 1.05) * 1.25, far = s * 2.1, spread = 0.09, lit = on * (0.1 + 0.07 * Math.Sin(t * 5 + k * 2));
                int glow = Mix(Hue, 0xFFFFFF, 0.45);
                var beam = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(cx, by), GradientOrigin = new Point(cx, by), RadiusX = far, RadiusY = far };
                beam.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(lit * 1.7)), (byte)(glow >> 16), (byte)(glow >> 8), (byte)glow), 0.2));
                beam.GradientStops.Add(new GradientStop(Color.FromArgb(0, (byte)(glow >> 16), (byte)(glow >> 8), (byte)glow), 1));
                beam.Freeze();
                dc.DrawGeometry(beam, null, Poly(cx + Math.Sin(a) * r, by + Math.Cos(a) * r, cx + Math.Sin(a - spread) * far, by + Math.Cos(a - spread) * far, cx + Math.Sin(a + spread) * far, by + Math.Cos(a + spread) * far));
            }
            int bits = 14 + (int)(w.Width / (s * 0.5));
            for (int i = 0; i < bits; i++) // confetti
            {
                double p = (Rnd(e.Seed, i, 0) + t * (0.32 + 0.2 * Rnd(e.Seed, i, 1))) % 1, wide = w.Width / 2 + s * 0.8, x = cx - wide + 2 * wide * ((i * 0.618 + 0.1) % 1) + Math.Sin(t * 3 + i * 2) * s * 0.1, y = by - s * 0.3 + p * s * 2.5;
                double seen = on * Soft(p / 0.12) * Soft((1 - p) / 0.2);
                int tone = i % 3 == 0 ? Mix(Hue, 0xFFFFFF, 0.75) : i % 3 == 1 ? Hue : Mix(Hue, 0xFFFFFF, 0.35);
                At(dc, x, y, s * (0.13 + 0.06 * Rnd(e.Seed, i, 2)), i * 50 + t * 130, 0.25 + 0.75 * Math.Abs(Math.Cos(t * 5 + i)), () => dc.DrawRoundedRectangle(Flat(tone, seen), null, new Rect(-0.5, -0.32, 1, 0.64), 0.12, 0.12));
            }
        }

        static void Candle(DrawingContext dc, double t, double on, double alive)
        {
            Solid(dc, Ball(0, 0.47, 0.32, 0.075), 0xF0D088, 0x6A4410, on);
            Solid(dc, Path(true, -0.13, -0.24, -0.11, -0.2, -0.13, 0.2, -0.13, 0.46, -0.06, 0.49, 0.06, 0.49, 0.13, 0.46, 0.13, 0.2, 0.13, -0.05, 0.13, -0.22, 0.06, -0.28, -0.06, -0.28, -0.13, -0.24), Mix(0xF4EEE0, 0xFFD890, alive * 0.5), 0x9A8E78, on);
            dc.DrawGeometry(null, Line(0x201818, on, 0.025), Path(false, 0, -0.25, 0.01, -0.3, -0.01, -0.33, 0.015, -0.37));
            Dot(dc, 0.015, -0.37, 0.018, 0xFF6020, on * (alive > 0 ? 1 : Math.Max(0, Math.Sin(t * 5)) * 0.8));
            if (alive <= 0.02) return;
            double sway = Math.Sin(t * 11) * 0.03 + Math.Sin(t * 23) * 0.015, h = 0.42 * alive * (1 + 0.08 * Math.Sin(t * 19));
            foreach (int k in new[] { 0, 1 })
            {
                double b = (k == 0 ? 0.095 : 0.05) * (0.4 + 0.6 * alive), y0 = -0.3, hh = h * (k == 0 ? 1 : 0.62);
                dc.DrawGeometry(k == 0 ? Paint(0xFFC850, 0xFF7818, on * 0.9) : Paint(0xFFFFFF, 0xFFE890, on), null, Path(true, 0, y0, -b * 1.4, y0 - hh * 0.15, -b * 0.9, y0 - hh * 0.55, sway, y0 - hh, b * 0.9, y0 - hh * 0.55, b * 1.4, y0 - hh * 0.15, 0, y0));
            }
        }

        static readonly Geometry LuteBody = Path(true, 0, -0.16, -0.12, -0.08, -0.3, 0.08, -0.3, 0.26, -0.3, 0.44, -0.16, 0.54, 0, 0.54, 0.16, 0.54, 0.3, 0.44, 0.3, 0.26, 0.3, 0.08, 0.12, -0.08, 0, -0.16);

        static readonly Geometry Leaf = Path(true, 0, 0, 0.02, -0.3, 0.26, -0.5, 0.62, -0.46, 0.6, -0.14, 0.34, 0.06, 0, 0),
            LeafVein = Path(false, 0.04, -0.03, 0.18, -0.12, 0.32, -0.24, 0.46, -0.35);

        // Hope: a thin sprout grows between the letters, its leaves open one by one and morning light falls behind it.
        static void Sprout(DrawingContext dc, Rect w, double s, double t, double on)
        {
            double grow = Ease(C(t / 0.45)), sway = Math.Sin(t * 1.8) * 0.05 * grow, x = w.X + w.Width / 2, y = w.Y + s * 0.3, h = s * 1.05 * grow;
            Point foot = new Point(x, y), tip = new Point(x + s * (0.06 + sway), y - h), bend = new Point(x - s * 0.13, y - h * 0.55);
            Glow(dc, tip.X, tip.Y + s * 0.05, s * 1.3 * grow, s * 0.95 * grow, on * 0.42);
            var stem = new StreamGeometry();
            using (var c = stem.Open()) { c.BeginFigure(foot, false, false); c.QuadraticBezierTo(bend, tip, true, true); }
            stem.Freeze();
            dc.DrawGeometry(null, new Pen(Flat(Deep(0.22), on), s * 0.055) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, stem);
            // side: 1 right leaf, -1 left. Points up while closed and lowers sideways as it opens.
            Action<double, double, double, double, int> leaf = (px, py, size, late, side) =>
            {
                double open = Ease(C((t - late) / 0.45));
                if (open <= 0) return;
                At(dc, px, py, s * size * (0.25 + 0.75 * open), side * (-46 * (1 - open) + Math.Sin(t * 1.8 + late * 4) * 4), side, () =>
                {
                    dc.DrawGeometry(Flat(side > 0 ? Hue : Deep(0.14), on), null, Leaf);
                    dc.DrawGeometry(null, new Pen(Flat(Mix(Hue, 0xFFFFFF, 0.5), on * 0.8), 0.028) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, LeafVein);
                });
            };
            leaf(x - s * 0.055, y - h * 0.5, 0.52, 0.18, -1);
            leaf(tip.X, tip.Y, 0.62, 0.36, -1);
            leaf(tip.X, tip.Y, 0.78, 0.28, 1);
        }

        static void Lute(DrawingContext dc, double t, double on)
        {
            Solid(dc, Poly(-0.045, -0.02, -0.035, -0.6, 0.035, -0.6, 0.045, -0.02), 0x8A5A34, 0x2A140A, on);
            Solid(dc, Poly(-0.05, -0.6, 0.05, -0.6, 0.15, -0.78, 0.06, -0.8), 0x9A6438, 0x3A1C0C, on); // headstock tilted back
            for (int i = 0; i < 3; i++) { dc.DrawLine(Line(0xF0E0C0, on, 0.022), new Point(0.03 + i * 0.03, -0.64 - i * 0.05), new Point(-0.05 + i * 0.03, -0.66 - i * 0.05)); }
            Solid(dc, LuteBody, 0xF4BC70, 0x8A4214, on);
            dc.PushClip(LuteBody);
            for (int i = -3; i <= 3; i++) dc.DrawLine(Line(0x7A3A10, on * 0.25, 0.008), new Point(i * 0.085, -0.2), new Point(i * 0.085, 0.6)); // wood grain
            dc.Pop();
            dc.DrawGeometry(null, Line(0x5A2A0C, on * 0.8, 0.02), LuteBody);
            dc.DrawEllipse(Paint(0x1C0C06, 0x50280E, on), Line(0xFFE0A0, on * 0.9, 0.018), new Point(0, 0.16), 0.1, 0.1); // sound hole
            for (int i = 0; i < 6; i++) { double a = i * Math.PI / 3; dc.DrawEllipse(null, Line(0xD89A50, on * 0.8, 0.01), new Point(Math.Cos(a) * 0.045, 0.16 + Math.Sin(a) * 0.045), 0.04, 0.04); }
            dc.DrawLine(Line(0x3A1A08, on, 0.04), new Point(-0.12, 0.4), new Point(0.12, 0.4));
            for (int i = 0; i < 5; i++)
            {
                double x = (i - 2) * 0.03, hum = Math.Sin(t * 60 + i * 2) * 0.012 * Math.Max(0, Math.Sin(t * 7 - i * 0.8));
                dc.DrawGeometry(null, Line(0xFFF8E0, on * 0.9, 0.009), Path(false, x * 0.5, -0.6, x * 0.7 + hum, -0.25, x + hum * 1.5, 0.1, x * 1.4, 0.4));
            }
            for (int i = 0; i < 6; i++) dc.DrawLine(Line(0xE8D8B0, on * 0.7, 0.01), new Point(-0.04, -0.54 + i * 0.075), new Point(0.04, -0.54 + i * 0.075));
            dc.DrawGeometry(null, Line(0xFFFFFF, on * 0.5, 0.025), Path(false, -0.24, 0.2, -0.24, 0.1, -0.18, 0.03, -0.12, -0.03));
        }

        static void Cup(DrawingContext dc, double on)
        {
            Solid(dc, Ball(0, 0.4, 0.6, 0.11), 0xFFFFFF, 0xA8A098, on);
            dc.DrawEllipse(Paint(0xC8C0B4, 0xF4F0E8, on), null, new Point(0, 0.385), 0.4, 0.06);
            var ear = new Pen(Paint(0xFFFFFF, 0xB0A698, on), 0.085); ear.Freeze();
            dc.DrawGeometry(null, ear, Path(false, 0.36, -0.16, 0.66, -0.24, 0.66, 0.16, 0.28, 0.14));
            Solid(dc, Path(true, -0.42, -0.28, -0.42, 0.1, -0.28, 0.38, 0, 0.38, 0.28, 0.38, 0.42, 0.1, 0.42, -0.28), 0xFFFFFF, 0xB4A898, on);
            dc.DrawGeometry(Ink(0xFFFFFF, on * 0.75), null, Path(true, -0.34, -0.14, -0.34, 0.06, -0.28, 0.2, -0.2, 0.26, -0.26, 0.12, -0.28, 0, -0.28, -0.13));
            dc.DrawEllipse(Paint(0xE8E0D4, 0xFFFFFF, on), null, new Point(0, -0.28), 0.42, 0.115);
            dc.DrawEllipse(Paint(0x3A1C0C, 0x8A5028, on), null, new Point(0, -0.265), 0.37, 0.085);
            dc.DrawGeometry(null, Line(0xD8A870, on * 0.9, 0.025), Path(false, -0.26, -0.27, -0.1, -0.33, 0.05, -0.23, 0.24, -0.28)); // foam
        }

        // Turkish tea glass: wide mouth, narrow waist, full bottom.
        static readonly Geometry TeaOuter = Tulip(1, 1), TeaInner = Tulip(0.74, 0.88);
        static Geometry Tulip(double k, double v)
        {
            return Path(true, 0.27 * k, -0.52 * v, 0.25 * k, -0.34 * v, 0.14 * k, -0.27 * v, 0.14 * k, -0.1 * v, 0.14 * k, 0.05 * v, 0.27 * k, 0.09 * v, 0.27 * k, 0.26 * v, 0.27 * k, 0.4 * v, 0.2 * k, 0.48 * v, 0.1 * k, 0.48 * v,
                0.03 * k, 0.48 * v, -0.03 * k, 0.48 * v, -0.1 * k, 0.48 * v, -0.2 * k, 0.48 * v, -0.27 * k, 0.4 * v, -0.27 * k, 0.26 * v, -0.27 * k, 0.09 * v, -0.14 * k, 0.05 * v, -0.14 * k, -0.1 * v, -0.14 * k, -0.27 * v, -0.25 * k, -0.34 * v, -0.27 * k, -0.52 * v);
        }

        static void TeaGlass(DrawingContext dc, double on)
        {
            int glass = Mix(Hue, 0xFFFFFF, 0.8);
            dc.DrawEllipse(Flat(glass, on), null, new Point(0, 0.53), 0.5, 0.085); // saucer
            dc.DrawEllipse(Flat(Deep(0.25), on), null, new Point(0, 0.515), 0.33, 0.045);
            dc.DrawGeometry(Flat(glass, on * 0.22), null, TeaOuter);
            dc.PushClip(new RectangleGeometry(new Rect(-0.4, -0.31, 0.8, 1))); // top edge of the tea
            dc.DrawGeometry(Flat(Hue, on), null, TeaInner);
            dc.Pop();
            dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.35), on), null, new Point(0, -0.31), 0.183, 0.03);
            var rim = new Pen(Flat(glass, on), 0.04) { LineJoin = PenLineJoin.Round }; rim.Freeze();
            dc.DrawGeometry(null, rim, TeaOuter);
            dc.DrawGeometry(null, Line(0xFFFFFF, on * 0.9, 0.035), Path(false, -0.13, 0.2, -0.145, 0.27, -0.13, 0.33, -0.1, 0.36)); // a single sparkle
        }

        static readonly Geometry Bowl = Path(true, -0.27, -0.6, -0.36, -0.2, -0.28, 0.1, 0, 0.12, 0.28, 0.1, 0.36, -0.2, 0.27, -0.6);

        static void WineGlass(DrawingContext dc, double t, double on, double full)
        {
            dc.DrawGeometry(Paint(0xFFFFFF, 0x8898B8, on * 0.75), null, Path(true, -0.035, 0.1, -0.015, 0.3, -0.02, 0.5, -0.09, 0.57, 0.09, 0.57, 0.09, 0.57, 0.09, 0.57, 0.02, 0.5, 0.015, 0.3, 0.035, 0.1));
            dc.DrawEllipse(Paint(0xFFFFFF, 0x7888A8, on * 0.7), Line(0xFFFFFF, on * 0.6, 0.015), new Point(0, 0.59), 0.24, 0.05);
            double level = 0.1 - 0.42 * full, slosh = Math.Sin(t * 5) * 0.035;
            dc.PushClip(Bowl);
            dc.DrawGeometry(Flat(Hue, on), null, Poly(-0.4, level + slosh, 0.4, level - slosh, 0.4, 0.2, -0.4, 0.2));
            dc.PushTransform(new RotateTransform(-slosh * 140, 0, level));
            dc.DrawEllipse(Flat(Deep(0.3), on), null, new Point(0, level), 0.33, 0.045);
            dc.Pop();
            dc.Pop();
            dc.DrawGeometry(Ink(0xFFFFFF, on * 0.07), Line(0xFFFFFF, on * 0.8, 0.024), Bowl);
            dc.DrawEllipse(null, Line(0xFFFFFF, on * 0.8, 0.02), new Point(0, -0.6), 0.27, 0.045);
            dc.DrawGeometry(null, Line(0xFFFFFF, on * 0.75, 0.045), Path(false, -0.22, -0.42, -0.26, -0.25, -0.24, -0.1, -0.17, -0.02));
        }

        static void Gem(DrawingContext dc, double on, double t)
        {
            Geometry stone = Poly(-0.3, -0.3, 0.3, -0.3, 0.5, -0.06, 0, 0.46, -0.5, -0.06);
            dc.DrawGeometry(Flat(Hue, on), null, stone);
            dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.62), on), null, Poly(-0.3, -0.3, 0, -0.3, -0.2, -0.06)); // each face has its own tone
            dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.35), on), null, Poly(0, -0.3, 0.2, -0.06, -0.2, -0.06));
            dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.35), on), null, Poly(-0.5, -0.06, -0.2, -0.06, 0, 0.46));
            dc.DrawGeometry(Flat(Deep(0.25), on), null, Poly(0.5, -0.06, 0.2, -0.06, 0, 0.46));
            double sweep = -1.1 + 2.2 * Soft(t % 1.3 / 0.6); // a gleam passing over it
            dc.PushClip(stone);
            dc.DrawGeometry(Ink(0xFFFFFF, on * 0.6), null, Poly(sweep, -0.4, sweep + 0.16, -0.4, sweep - 0.14, 0.5, sweep - 0.3, 0.5));
            dc.Pop();
            Pen cut = new Pen(Flat(Deep(0.55), on), 0.025); cut.Freeze();
            dc.DrawLine(cut, new Point(-0.5, -0.06), new Point(0.5, -0.06));
            foreach (int k in new[] { -1, 1 }) { dc.DrawLine(cut, new Point(k * 0.2, -0.06), new Point(0, 0.46)); dc.DrawLine(cut, new Point(k * 0.2, -0.06), new Point(k * 0.3, -0.3)); dc.DrawLine(cut, new Point(k * 0.2, -0.06), new Point(0, -0.3)); }
        }

        static Pen Round(int rgb, double alpha, double width) { return new Pen(Flat(rgb, alpha), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }

        // God: light falling on the word from above. The beams drift slowly and bright dust floats through them.
        static void Heaven(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double open = Ease(C(t / 0.5)), top = w.Y - s * 1.75, foot = w.Bottom + s * 0.1, reach = w.Width / 2 + s * 0.75;
            Glow(dc, cx, w.Y + w.Height * 0.5, reach * 1.15, s * 1.25, on * 0.34 * open);
            Glow(dc, cx, top + s * 0.35, s * 1.5, s * 0.7, on * 0.55 * open);
            for (int i = 0; i < 7; i++)
            {
                double at = (i - 3) / 3.0 + Math.Sin(t * 0.7 + i * 2.1) * 0.06, half = (0.075 + 0.05 * Rnd(e.Seed, i, 0)) * reach, x = cx + at * reach * open;
                double a = on * open * (0.2 + 0.14 * Math.Sin(t * 1.6 + i * 1.7));
                var beam = new StreamGeometry();
                using (var c = beam.Open())
                {
                    c.BeginFigure(new Point(cx + at * s * 0.35 - s * 0.03, top), true, true);
                    c.LineTo(new Point(cx + at * s * 0.35 + s * 0.03, top), true, false);
                    c.LineTo(new Point(x + half, foot), true, false);
                    c.LineTo(new Point(x - half, foot), true, false);
                }
                int ray = Lift(Hue);
                Color tone = Color.FromRgb((byte)(ray >> 16), (byte)(ray >> 8), (byte)ray);
                var fall = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; // the light fades as it reaches the ground
                fall.GradientStops.Add(new GradientStop(Color.FromArgb(0, tone.R, tone.G, tone.B), 0));
                fall.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(a)), tone.R, tone.G, tone.B), 0.3));
                fall.GradientStops.Add(new GradientStop(Color.FromArgb(0, tone.R, tone.G, tone.B), 1));
                dc.DrawGeometry(fall, null, beam);
            }
            for (int i = 0; i < 9; i++)
            {
                double p = (t * 0.28 + Rnd(e.Seed, i, 3)) % 1;
                Dot(dc, cx + (Rnd(e.Seed, i, 1) - 0.5) * 1.7 * reach * (0.35 + 0.65 * p) + Math.Sin(t * 1.3 + i) * s * 0.06, top + (foot - top) * (0.15 + 0.8 * p), s * (0.018 + 0.018 * Rnd(e.Seed, i, 2)), 0xFFFFFF, on * open * Math.Sin(p * Math.PI) * 0.9);
            }
        }

        // Rap: a microphone swinging down from above; lines shoot from its head with the stress of the lyrics.
        static void Mic(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double y = w.Y - s * 0.56, swing = Math.Sin(t * 5.4) * 9, hit = Math.Pow(Math.Max(0, Math.Cos(t * 10.8)), 3);
            Glow(dc, cx, y, s * 1.6, s * 1.15, on * (0.3 + 0.2 * hit));
            At(dc, cx, y, s * 1.65 * Pop(t) * (1 + 0.05 * hit), 38 + swing, 1, () =>
            {
                dc.DrawGeometry(Flat(Deep(0.55), on), null, Poly(-0.085, -0.13, 0.085, -0.13, 0.055, 0.46, -0.055, 0.46)); // handle
                dc.DrawGeometry(Flat(Deep(0.3), on), null, Poly(-0.05, -0.13, 0.0, -0.13, -0.008, 0.46, -0.04, 0.46)); // the lit side of the handle
                dc.DrawRoundedRectangle(Flat(Deep(0.78), on), null, new Rect(-0.028, 0.02, 0.056, 0.11), 0.02, 0.02); // button
                dc.DrawEllipse(Flat(Hue, on), null, new Point(0, -0.29), 0.175, 0.185);
                dc.PushClip(Ball(0, -0.29, 0.175, 0.185));
                for (int k = -4; k <= 4; k++) // wire mesh
                {
                    dc.DrawLine(Round(Deep(0.4), on * 0.75, 0.013), new Point(k * 0.07 - 0.2, -0.5), new Point(k * 0.07 + 0.2, -0.08));
                    dc.DrawLine(Round(Deep(0.4), on * 0.75, 0.013), new Point(k * 0.07 + 0.2, -0.5), new Point(k * 0.07 - 0.2, -0.08));
                }
                dc.Pop();
                dc.DrawRoundedRectangle(Flat(Mix(Hue, 0xFFFFFF, 0.6), on), null, new Rect(-0.125, -0.165, 0.25, 0.055), 0.025, 0.025); // ring
                for (int k = -2; k <= 2; k++)
                {
                    double a = k * 0.5, r0 = 0.25 + 0.05 * hit, r1 = r0 + 0.05 + 0.1 * hit;
                    dc.DrawLine(Round(Hue, on * (0.3 + 0.7 * hit), 0.03), new Point(Math.Sin(a) * r0, -0.29 - Math.Cos(a) * r0), new Point(Math.Sin(a) * r1, -0.29 - Math.Cos(a) * r1));
                }
            });
        }

        // Pop: bubbles that swell around the word and burst with a "pop".
        static void Bubbles(DrawingContext dc, LiveEffect e, Rect w, double s, double t, double on)
        {
            for (int i = 0; i < 9; i++)
            {
                double life = 0.95, clock = t + 0.55 - i * 0.13;
                if (clock < 0) continue;
                int turn = (int)(clock / life); double p = clock / life - turn; int k = i * 7 + turn;
                double x = w.X - s * 0.45 + (w.Width + s * 0.9) * ((i * 0.618 + 0.08 * Rnd(e.Seed, k, 0)) % 1), size = s * (0.13 + 0.15 * Rnd(e.Seed, k, 2));
                double y = (i % 3 == 2 ? w.Bottom + s * 0.05 : w.Y - s * (0.05 + 0.55 * Rnd(e.Seed, k, 1))) - p * s * 0.18;
                if (p < 0.78)
                {
                    double burst = Soft((p - 0.72) / 0.06), r = size * Math.Sin(C(p / 0.6) * Math.PI / 2) * (1 + 0.18 * burst);
                    dc.DrawEllipse(Flat(Hue, on * 0.3 * (1 - burst)), Round(Hue, on * (1 - burst), s * 0.028), new Point(x, y), r, r);
                    dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.8), on * (1 - burst)), null, new Point(x - r * 0.38, y - r * 0.4), r * 0.17, r * 0.13);
                }
                if (p > 0.72)
                    for (int n = 0; n < 8; n++) // eight drops when it bursts
                    {
                        double q = (p - 0.72) / 0.28, a = n * Math.PI / 4 + i, r0 = size * (1 + 0.35 * q), r1 = size * (1.12 + 0.75 * Math.Sqrt(q));
                        dc.DrawLine(Round(Hue, on * (1 - q) * Soft(q / 0.2), s * 0.032), new Point(x + Math.Cos(a) * r0, y + Math.Sin(a) * r0), new Point(x + Math.Cos(a) * r1, y + Math.Sin(a) * r1));
                    }
            }
        }

        static readonly Geometry GuitarBody = Path(true, 0.055, 0.06, 0.09, 0.02, 0.17, -0.07, 0.215, -0.02, 0.26, 0.04, 0.16, 0.1, 0.165, 0.19, 0.17, 0.26, 0.26, 0.28, 0.25, 0.38, 0.24, 0.48, 0.12, 0.5, 0, 0.5, -0.13, 0.5, -0.25, 0.47, -0.25, 0.37, -0.25, 0.28, -0.17, 0.27, -0.17, 0.19, -0.17, 0.11, -0.3, 0.06, -0.265, -0.05, -0.23, -0.12, -0.12, -0.02, -0.055, 0.06, -0.02, 0.09, 0.02, 0.09, 0.055, 0.06),
            GuitarHead = Path(true, -0.035, -0.4, -0.05, -0.43, -0.06, -0.47, -0.05, -0.53, -0.02, -0.56, 0.05, -0.55, 0.07, -0.51, 0.06, -0.47, 0.04, -0.44, 0.035, -0.4, 0.01, -0.4, -0.01, -0.4, -0.035, -0.4);

        // Rock: an electric guitar being struck; lightning bolts leave its body on every hit.
        static void Rock(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double beat = t % 0.55, hit = Soft(beat / 0.05) * Math.Exp(-beat * 7), y = w.Y - s * 0.52;
            Glow(dc, cx, y, s * 1.4, s * 0.95, on * (0.22 + 0.25 * hit));
            foreach (int side in new[] { -1, 1 })
                for (int k = 0; k < 2; k++)
                {
                    double x = cx + side * s * (0.92 + 0.16 * k + 0.12 * (1 - hit)), top = y - s * (0.28 - 0.3 * k);
                    var bolt = new StreamGeometry();
                    using (var c = bolt.Open()) { c.BeginFigure(new Point(x, top), false, false); c.LineTo(new Point(x + side * s * 0.12, top + s * 0.05), true, true); c.LineTo(new Point(x + side * s * 0.06, top + s * 0.13), true, true); c.LineTo(new Point(x + side * s * 0.22, top + s * 0.17), true, true); }
                    dc.DrawGeometry(null, Round(Mix(Hue, 0xFFFFFF, 0.45), on * hit, s * 0.045), bolt);
                }
            At(dc, cx, y, s * 1.68 * Pop(t), 52 + 5 * hit * Math.Sin(t * 60), 1, () =>
            {
                dc.DrawGeometry(Flat(Hue, on), null, GuitarBody);
                dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.82), on), null, Path(true, -0.09, 0.12, -0.02, 0.1, 0.08, 0.08, 0.12, 0.13, 0.1, 0.2, 0.14, 0.3, 0.15, 0.36, 0.09, 0.4, 0.05, 0.34, 0, 0.35, -0.06, 0.36, -0.1, 0.3, -0.08, 0.2, -0.09, 0.12)); // pickguard
                dc.DrawRectangle(Flat(Deep(0.6), on), null, new Rect(-0.03, -0.42, 0.06, 0.58));
                dc.DrawGeometry(Flat(Deep(0.25), on), null, GuitarHead);
                for (int k = 0; k < 7; k++) dc.DrawRectangle(Flat(Mix(Hue, 0xFFFFFF, 0.6), on), null, new Rect(-0.03, -0.36 + k * 0.066, 0.06, 0.007)); // frets
                foreach (double p in new[] { 0.2, 0.29 }) dc.DrawRoundedRectangle(Flat(Deep(0.75), on), null, new Rect(-0.065, p, 0.13, 0.04), 0.01, 0.01);
                dc.DrawRoundedRectangle(Flat(Deep(0.75), on), null, new Rect(-0.06, 0.385, 0.12, 0.026), 0.01, 0.01);
                for (int k = -1; k <= 1; k++) dc.DrawLine(Round(0xFFFFFF, on * 0.9, 0.006), new Point(k * 0.016, -0.41), new Point(k * 0.022 + Math.Sin(t * 110 + k) * 0.004 * hit, 0.39));
                dc.DrawEllipse(Flat(Deep(0.75), on), null, new Point(0.17, 0.4), 0.02, 0.02);
            });
        }

        static readonly Geometry SaxBody = Path(true, -0.055, -0.4, -0.075, -0.1, -0.12, 0.08, -0.12, 0.24, -0.12, 0.45, 0.06, 0.5, 0.15, 0.48, 0.28, 0.45, 0.31, 0.33, 0.315, 0.2, 0.32, 0.1, 0.37, 0.04, 0.44, -0.02, 0.32, -0.08, 0.2, -0.08, 0.1, -0.03, 0.16, 0.03, 0.17, 0.1, 0.165, 0.2, 0.16, 0.28, 0.13, 0.31, 0.09, 0.31, 0.05, 0.31, 0.045, 0.27, 0.045, 0.22, 0.03, 0.05, 0.015, -0.2, 0.005, -0.4),
            SaxNeck = Path(false, -0.025, -0.4, -0.03, -0.5, -0.09, -0.54, -0.17, -0.5, -0.22, -0.475, -0.26, -0.44, -0.3, -0.39);

        // Jazz: a gently swaying saxophone with notes floating from its bell.
        static void Jazz(DrawingContext dc, LiveEffect e, Rect w, double s, double t, double on)
        {
            double x = w.X + w.Width / 2 - s * 0.12, y = w.Y - s * 0.42;
            Glow(dc, x + s * 0.1, y, s * 1.3, s * 0.95, on * 0.32);
            At(dc, x, y, s * 1.22 * Pop(t), 8 + Math.Sin(t * 2.6) * 6, 1, () =>
            {
                dc.DrawGeometry(null, Round(Hue, on, 0.05), SaxNeck);
                dc.DrawLine(Round(Deep(0.72), on, 0.055), new Point(-0.29, -0.405), new Point(-0.35, -0.32)); // mouthpiece
                dc.DrawGeometry(Flat(Hue, on), null, SaxBody);
                dc.PushTransform(new RotateTransform(5, 0.27, -0.03));
                dc.DrawEllipse(Flat(Deep(0.6), on), Round(Mix(Hue, 0xFFFFFF, 0.55), on, 0.022), new Point(0.27, -0.035), 0.165, 0.042); // opening of the bell
                dc.Pop();
                for (int k = 0; k < 5; k++) dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.65), on), Round(Deep(0.4), on, 0.012), new Point(-0.032 - k * 0.006, -0.27 + k * 0.105), 0.032, 0.032); // keys
                dc.DrawLine(Round(Deep(0.35), on, 0.016), new Point(0.045, -0.2), new Point(0.075, 0.16));
            });
            string[] signs = { "\u266A", "\u266B", "\u2669" };
            for (int i = 0; i < 3; i++)
            {
                double p = (t * 0.55 + i / 3.0) % 1;
                Draw(dc, signs[i], x + s * (0.45 + p * 0.75), y - s * (0.12 + p * 0.55) + Math.Sin(p * 7 + i) * s * 0.07, s * (0.2 + 0.12 * p), Math.Sin(p * 6) * 12, 0xFFFFFF, on * Math.Sin(p * Math.PI) * C(t / 0.3));
            }
        }

        // Techno: sound bars above the word rising and falling with the beat, with slowly falling markers on top.
        static void Bars(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double step = s * 0.17, floor = w.Y + s * 0.12;
            int n = Math.Max(7, Math.Min(21, (int)((w.Width + s * 0.5) / step) | 1));
            Glow(dc, cx, floor - s * 0.25, n * step * 0.62, s * 0.7, on * 0.28);
            Func<int, double, double> level = (i, at) => { double beat = at % 0.47, kick = Soft(beat / 0.05) * Math.Exp(-beat * 5) + (1 - Soft(beat / 0.05)) * 0.095, mid = 1 - Math.Abs(i - n / 2) / (n * 0.62); return mid * (0.3 + 0.4 * kick + 0.3 * Math.Abs(Math.Sin(at * (5 + i % 5) + i * 1.9))); };
            for (int i = 0; i < n; i++)
            {
                double x = cx + (i - n / 2) * step, high = Math.Max(0.08, level(i, t)) * Ease(C(t / 0.25)), peak = high;
                for (int k = 1; k <= 5; k++) if (t > k * 0.06) peak = Math.Max(peak, level(i, t - k * 0.06) - k * 0.045);
                double cells = high * 8;
                for (int k = 0; k < cells; k++)
                    dc.DrawRoundedRectangle(Flat(k >= 5 ? Mix(Hue, 0xFFFFFF, 0.6) : k < 2 ? Deep(0.25) : Hue, on * C(cells - k)), null, new Rect(x - step * 0.38, floor - (k + 1) * s * 0.105, step * 0.76, s * 0.075), s * 0.018, s * 0.018);
                dc.DrawRoundedRectangle(Flat(0xFFFFFF, on * 0.85), null, new Rect(x - step * 0.38, floor - (peak * 8 + 0.75) * s * 0.105, step * 0.76, s * 0.028), s * 0.01, s * 0.01);
            }
        }
        // Portal: a green vortex with a churning edge that opens behind the word.
        static void Portal(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double grow = C(t / 0.42), open = Math.Max(0.02, 1 - Math.Pow(1 - grow, 3) * (1 - 1.6 * grow)), rx = (w.Width / 2 + s * 0.75) * open, ry = s * 1.02 * open;
            Glow(dc, cx, cy, rx * 1.4, ry * 1.65, on * 0.6);
            Func<double, double, Geometry> blob = (k, wob) =>
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                    for (int i = 0; i <= 72; i++)
                    {
                        double a = i * Math.PI / 36, r = k + wob * (Math.Sin(a * 5 + t * 4.2) * 0.5 + Math.Sin(a * 8 - t * 5.6) * 0.3 + Math.Sin(a * 13 + t * 7) * 0.2);
                        var q = new Point(cx + Math.Cos(a) * rx * r, cy + Math.Sin(a) * ry * r);
                        if (i == 0) c.BeginFigure(q, true, true); else c.LineTo(q, true, true);
                    }
                g.Freeze();
                return g;
            };
            dc.DrawGeometry(Flat(Hue, on), null, blob(1, 0.05));
            dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.62), on), null, blob(0.94, 0.035));
            Geometry inside = blob(0.89, 0.045);
            dc.DrawGeometry(Flat(Deep(0.62), on), null, inside);
            dc.PushClip(inside);
            for (int arm = 0; arm < 4; arm++) // arms curling inward
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                    for (int i = 0; i <= 40; i++)
                    {
                        double r = 1 - i / 40.0 * 0.92, a = arm * Math.PI / 2 + t * 2.6 + (1 - r) * 5.2;
                        var q = new Point(cx + Math.Cos(a) * rx * r, cy + Math.Sin(a) * ry * r);
                        if (i == 0) c.BeginFigure(q, false, false); else c.LineTo(q, true, true);
                    }
                g.Freeze();
                dc.DrawGeometry(null, Round(Deep(arm % 2 == 0 ? 0.42 : 0.52), on, s * (arm % 2 == 0 ? 0.17 : 0.1)), g);
            }
            dc.Pop();
            for (int i = 0; i < 10; i++) // droplets thrown off the edge
            {
                double p = (t * 0.8 + Rnd(e.Seed, i, 0)) % 1, a = i * 0.628 + t * 0.9, r = 1.02 + 0.32 * p;
                Dot(dc, cx + Math.Cos(a) * rx * r, cy + Math.Sin(a) * ry * r, s * 0.05 * (1 - p) * open, Hue, on);
            }
        }
        static readonly Geometry Horn = Path(true, -0.15, 0.05, -0.13, -0.15, 0.05, -0.22, 0.08, -0.38, 0.1, -0.5, 0.06, -0.62, 0, -0.72, 0.22, -0.62, 0.36, -0.42, 0.33, -0.22, 0.31, -0.08, 0.22, 0.04, 0.13, 0.08, 0.04, 0.1, -0.08, 0.1, -0.15, 0.05),
            HornShade = Path(true, 0, -0.72, 0.22, -0.62, 0.36, -0.42, 0.33, -0.22, 0.31, -0.08, 0.22, 0.04, 0.13, 0.08, 0.16, -0.05, 0.26, -0.2, 0.24, -0.36, 0.22, -0.52, 0.12, -0.63, 0, -0.72),
            TailTip = Path(true, 0, -0.24, 0.06, -0.12, 0.13, -0.05, 0.19, 0.04, 0.1, 0.02, 0.05, 0.03, 0, 0.09, -0.05, 0.03, -0.1, 0.02, -0.19, 0.04, -0.13, -0.05, -0.06, -0.12, 0, -0.24);

        // Devil: horns growing from the letters, an arrow-tipped tail curling from the last one, red light and embers from below.
        static void Devil(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double grow = Ease(C(t / 0.28)), flick = 0.85 + 0.15 * Math.Sin(t * 13) * Math.Sin(t * 7.3);
            Glow(dc, cx, w.Bottom - s * 0.15, w.Width / 2 + s * 1.1, s * 1.05, on * 0.55 * flick);
            foreach (int side in new[] { -1, 1 })
                At(dc, cx + side * Math.Min(w.Width * 0.36, s * 0.85), w.Y + s * 0.28, s * Math.Max(0.05, grow) * 1.05, 0, side, () =>
                {
                    dc.DrawGeometry(Flat(Hue, on), null, Horn);
                    dc.DrawGeometry(Flat(Deep(0.34), on), null, HornShade);
                });
            double wag = Math.Sin(t * 3.4), x = w.Right - s * 0.06, y = w.Bottom - s * 0.42;
            Point tip = new Point(x + s * (0.62 + 0.1 * wag), y - s * (0.62 + 0.05 * wag));
            var tail = new StreamGeometry();
            using (var c = tail.Open())
            {
                c.BeginFigure(new Point(x, y), false, false);
                c.BezierTo(new Point(x + s * 0.5, y + s * 0.55), new Point(x + s * (0.95 + 0.12 * wag), y - s * 0.05), new Point(x + s * (0.6 + 0.06 * wag), y - s * 0.2), true, true);
                c.BezierTo(new Point(x + s * (0.36 + 0.02 * wag), y - s * 0.3), new Point(x + s * (0.5 + 0.08 * wag), y - s * 0.48), tip, true, true);
            }
            tail.Freeze();
            double come = C((t - 0.12) / 0.3);
            dc.PushClip(new RectangleGeometry(new Rect(x - s * 0.1, y - s * 1.3, s * 1.6 * Math.Max(0.01, come), s * 2.2)));
            dc.DrawGeometry(null, Round(Hue, on, s * 0.07), tail);
            At(dc, tip.X, tip.Y + s * 0.02, s * 0.85 * Math.Max(0.01, Pop(t - 0.3)), 14 + 12 * wag, 1, () => dc.DrawGeometry(Flat(Hue, on), null, TailTip));
            dc.Pop();
            Emit(e, 16, 1.1, (i, p) => Dot(dc, w.X - s * 0.3 + (w.Width + s * 0.6) * Rnd(e.Seed, i, 0) + Math.Sin(p * 8 + i) * s * 0.14, w.Bottom - p * 1.9 * s, s * (0.022 + 0.026 * Rnd(e.Seed, i, 2)) * (1 - 0.5 * p), 0xFF5020, Fade(p) * 0.9));
        }

        // Dream: the word floats on slowly drifting clouds; a crescent and stars come down swinging on strings.
        static void Dream(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double rise = Ease(C(t / 0.5)), half = w.Width / 2 + s * 0.55, pale = 0.62;
            Glow(dc, cx, w.Y - s * 0.1, half * 1.25, s * 1.35, on * 0.36);
            for (int row = 0; row < 2; row++) // the back row is dark, the front one light; they drift in opposite directions
            {
                int n = Math.Max(3, (int)Math.Round(half * 2 / (s * 0.62))) - row;
                for (int i = 0; i < n; i++)
                {
                    double x = cx + (n == 1 ? 0 : (i / (n - 1.0) - 0.5) * 2) * half * (row == 0 ? 1 : 0.8) + Math.Sin(t * 0.8 + i + row * 2) * s * 0.07 * (row == 0 ? 1 : -1);
                    double y = w.Bottom + s * (0.08 + 0.16 * row) + Math.Sin(t * 1.3 + i * 1.8) * s * 0.03 + (1 - rise) * s * 0.35;
                    Puff(dc, x, y, s * (0.86 - 0.2 * row + 0.16 * Rnd(e.Seed, i, row)), Deep(row == 0 ? 0.6 : 0.42), on * rise);
                }
            }
            const int Count = 5;
            for (int i = 0; i < Count; i++)
            {
                double drop = Ease(C((t - i % 3 * 0.09) / 0.55)), at = i - (Count - 1) / 2.0, x = cx + at * half * 0.44, top = w.Y - s * 1.5;
                double length = s * (at == 0 ? 1.0 : new[] { 0.95, 0.62, 0, 0.74, 1.08 }[i]) * drop, turn = Math.Sin(t * 1.7 + i * 1.3) * 7;
                if (drop <= 0) continue;
                double seen = on * Soft((t - i % 3 * 0.09) / 0.3);
                dc.PushTransform(new RotateTransform(turn, x, top)); // like a pendulum, from the end of the string
                Color c = Color.FromRgb((byte)(Mix(Hue, 0xFFFFFF, pale) >> 16), (byte)(Mix(Hue, 0xFFFFFF, pale) >> 8), (byte)Mix(Hue, 0xFFFFFF, pale));
                var thread = new LinearGradientBrush(Color.FromArgb(0, c.R, c.G, c.B), Color.FromArgb((byte)(150 * seen), c.R, c.G, c.B), 90); // the string becomes invisible at the top
                dc.DrawRectangle(thread, null, new Rect(x - s * 0.009, top, s * 0.018, Math.Max(0.1, length)));
                double glow = 0.6 + 0.4 * Math.Sin(t * 3 + i * 1.9), size = at == 0 ? s * 0.52 : s * (0.25 + 0.07 * Rnd(e.Seed, i, 3)), y = top + length + size * (at == 0 ? 0.46 : 0.42);
                Glow(dc, x, y, size * 1.25, size * 1.25, seen * 0.5 * glow);
                if (at == 0) At(dc, x, y, size, -18, 1, () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, pale), seen), null, Crescent));
                else At(dc, x, y, size, 0, 1, () => dc.DrawGeometry(Flat(i % 2 == 0 ? Mix(Hue, 0xFFFFFF, pale) : Hue, seen), null, StarShape));
                dc.Pop();
            }
        }

        // ---- Farewell: the letters turn to dust and blow away in the wind ----

        static void CrumbleTimes(double span, out double from, out double lasts)
        {
            from = Math.Max(0.12, Math.Min(0.8, span * 0.35)); // let it be read first
            lasts = Math.Max(0.45, Math.Min(1.6, span * 0.62));
        }

        // The part of the word that has not crumbled yet; crumbling moves left to right with a jagged edge.
        public static Geometry Crumble(double age, double span, int seed, Size box)
        {
            double from, lasts;
            CrumbleTimes(span, out from, out lasts);
            double u = (age - from) / lasts;
            if (u <= 0) return null;
            const int Rows = 22;
            double wide = box.Width - 20, edge = Math.Max(4, box.Height * 0.12);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(box.Width + 400, -200), true, true);
                for (int i = 0; i <= Rows; i++)
                {
                    double x = 10 + wide * (u * 1.12 - 0.06) + (Rnd(seed, i, 7) - 0.5) * 2 * edge, y = -10 + (box.Height + 20) * i / Rows;
                    if (i == 0) c.LineTo(new Point(x, -200), true, false);
                    c.LineTo(new Point(x, y), true, false);
                    if (i == Rows) c.LineTo(new Point(x, box.Height + 200), true, false);
                }
                c.LineTo(new Point(box.Width + 400, box.Height + 200), true, false);
            }
            g.Freeze();
            return g;
        }

        static readonly Dictionary<string, Point[]> Grains = new Dictionary<string, Point[]>();

        // Dust grains from inside the text: each one is a 0-1 position in the word's box.
        static Point[] GrainsOf(LiveEffect e)
        {
            Point[] found;
            if (Grains.TryGetValue(Faces.Stamp + "|" + e.Text, out found)) return found;
            if (Grains.Count > 20) Grains.Clear();
#pragma warning disable 618
            var ft = new FormattedText(e.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(e.Font ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 40, Brushes.White);
#pragma warning restore 618
            int w = Math.Max(1, (int)Math.Ceiling(ft.WidthIncludingTrailingWhitespace)), h = Math.Max(1, (int)Math.Ceiling(ft.Height));
            var v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen()) dc.DrawText(ft, new Point());
            var b = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            var px = new int[w * h];
            b.CopyPixels(px, w * 4, 0);
            var inside = new List<Point>();
            for (int y = 0; y < h; y += 2)
                for (int x = 0; x < w; x += 2)
                    if ((px[y * w + x] >> 24 & 255) > 110) inside.Add(new Point((x + 0.5 + (Rnd(5, x, y) - 0.5) * 2.6) / w, (y + 0.5 + (Rnd(6, x, y) - 0.5) * 2.6) / h));
            var few = new List<Point>();
            double keep = Math.Min(1, 520.0 / Math.Max(1, inside.Count));
            for (int i = 0; i < inside.Count; i++) if (Rnd(3, i, 5) < keep) few.Add(inside[i]);
            return Grains[Faces.Stamp + "|" + e.Text] = few.ToArray();
        }

        static void Dust(DrawingContext dc, LiveEffect e, Rect w, double s, double t)
        {
            double from, lasts;
            CrumbleTimes(e.Span, out from, out lasts);
            Point[] grains = GrainsOf(e);
            const int Tones = 6;
            var shapes = new StreamGeometry[Tones * 2];
            var pens = new StreamGeometryContext[Tones * 2];
            for (int k = 0; k < pens.Length; k++) { shapes[k] = new StreamGeometry(); pens[k] = shapes[k].Open(); }
            for (int i = 0; i < grains.Length; i++)
            {
                double r1 = Rnd(e.Seed, i, 1), r2 = Rnd(e.Seed, i, 2), r3 = Rnd(e.Seed, i, 3), life = 0.55 + 0.6 * r3;
                double a = t - from - lasts * ((grains[i].X + 0.06) / 1.12 + (r1 - 0.5) * 0.08);
                if (a < 0 || a > life) continue;
                double p = a / life, gone = Soft(p); // first seems to rest on the letter, then the wind takes it
                double x = w.X + grains[i].X * w.Width + s * (0.12 * a + (1.5 + 1.3 * r2) * a * a) + Math.Sin(a * 6 + r1 * 6 + grains[i].Y * 5) * s * 0.1 * gone;
                double y = w.Y + grains[i].Y * w.Height - s * ((0.1 + 0.95 * r1) * a * a + 0.12 * a) + Math.Cos(a * 5 + r2 * 6) * s * 0.07 * gone;
                double size = s * (0.022 + 0.016 * r3) * (1 - 0.55 * p);
                int tone = Math.Min(Tones - 1, (int)((1 - Soft((p - 0.25) / 0.75)) * Tones));
                StreamGeometryContext c = pens[tone + (r2 > 0.72 ? Tones : 0)];
                c.BeginFigure(new Point(x, y - size), true, true);
                c.LineTo(new Point(x + size, y), false, false); c.LineTo(new Point(x, y + size), false, false); c.LineTo(new Point(x - size, y), false, false);
            }
            for (int k = 0; k < pens.Length; k++)
            {
                pens[k].Close();
                shapes[k].Freeze();
                dc.DrawGeometry(Flat(k < Tones ? Hue : Mix(Hue, 0xFFFFFF, 0.6), (k % Tones + 1.0) / Tones), null, shapes[k]);
            }
        }

        // Day: the sun rises left of the word, passes over it and sets on the right. The day lasts as long as the word.
        static void Day(DrawingContext dc, Rect w, double cx, double s, double t, double end, double on)
        {
            double p = Soft(t / (end + 0.35)), wide = Math.Max(s * 1.1, w.Width / 2 + s * 0.35), tall = s * 1.05, ground = w.Y + s * 0.28;
            double a = Math.PI * (1.02 - 1.04 * p), x = cx + Math.Cos(a) * wide, y = ground - Math.Sin(a) * tall, high = C(Math.Sin(a)), r = s * 0.3;
            Glow(dc, cx, ground - s * 0.35, wide + s * 1.3, s * 1.35, on * (0.14 + 0.26 * high)); // the sky brightens toward noon
            for (int i = 1; i < 24; i++) // path of the sun; the part it has passed stays bright
            {
                double q = i / 24.0, b = Math.PI * (1 - q);
                dc.DrawEllipse(Flat(q < p ? Hue : Mix(Hue, 0xFFFFFF, 0.6), on * (q < p ? 0.9 : 0.35)), null, new Point(cx + Math.Cos(b) * wide, ground - Math.Sin(b) * tall), s * 0.02, s * 0.02);
            }
            double seen = on * Soft(high * 3.5);
            Glow(dc, x, y, s * 1.35, s * 1.35, seen * 0.75);
            for (int i = 0; i < 8; i++)
            {
                double b = i * Math.PI / 4 + t * 0.9, r0 = r * 1.35, r1 = r * (i % 2 == 0 ? 1.85 : 1.65);
                dc.DrawLine(Round(Hue, seen, s * 0.05), new Point(x + Math.Cos(b) * r0, y + Math.Sin(b) * r0), new Point(x + Math.Cos(b) * r1, y + Math.Sin(b) * r1));
            }
            dc.DrawEllipse(Flat(Mix(Lift(Hue), 0xFFFFFF, 0.3), seen), null, new Point(x, y), r, r);
        }

        // Sky: a sky brightening above the word, slowly passing clouds and flapping birds.
        static void Sky(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 0.9, open = Ease(C(t / 0.5));
            Glow(dc, cx, w.Y - s * 0.55, wide * 1.4, s * 1.35, on * 0.5); // the light stays above the text to keep it readable
            for (int i = 0; i < 5; i++) // distant ones are small, faint and slow
            {
                double near = new[] { 0.45, 0.7, 1, 0.6, 0.85 }[i], home = new[] { -0.55, 0.62, -0.95, 0.12, 0.98 }[i], up = new[] { 1.02, 0.86, 0.3, 0.72, 0.26 }[i];
                double x = cx + home * wide + (t - 0.6) * s * 0.3 * near + (1 - open) * s * 0.5 * Math.Sign(home), y = w.Y - up * s + Math.Sin(t * 0.9 + i) * s * 0.02;
                Puff(dc, x, y, s * (0.42 + 0.5 * near), Mix(Hue, 0xFFFFFF, 0.45 + 0.45 * near), on * open * (0.55 + 0.45 * near));
            }
            for (int i = 0; i < 4; i++) // flock of birds
            {
                double way = t * s * 0.62 - s * 0.2, x = cx - wide * 0.5 + way - i * s * 0.3, y = w.Y - s * (0.62 + 0.13 * (i % 2 == 0 ? i : -i)) - way * 0.16 + Math.Sin(t * 2 + i) * s * 0.03;
                double span = s * (0.17 - 0.015 * i), flap = Math.Sin(t * 9 + i * 1.3), lift = span * (0.62 + 0.34 * flap);
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(x - span, y - lift * 0.5), false, false);
                    c.QuadraticBezierTo(new Point(x - span * 0.5, y - lift), new Point(x, y), true, true);
                    c.QuadraticBezierTo(new Point(x + span * 0.5, y - lift), new Point(x + span, y - lift * 0.5), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, Round(Deep(0.72), on * open, s * 0.035), g);
            }
        }

        static readonly Geometry LaughMouth = Path(true, -0.27, 0.05, -0.12, 0.09, 0.12, 0.09, 0.27, 0.05, 0.31, 0.04, 0.32, 0.07, 0.31, 0.12, 0.26, 0.3, 0.13, 0.38, 0, 0.38, -0.13, 0.38, -0.26, 0.3, -0.31, 0.12, -0.32, 0.07, -0.31, 0.04, -0.27, 0.05),
            LaughEye = Path(false, -0.1, 0.05, -0.07, -0.08, 0.07, -0.08, 0.1, 0.05);

        // Laughing: a face shaking with laughter, tears of joy flying from its eyes.
        static void Laugh(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double burst = 0.55 + 0.45 * Math.Sin(t * 3.2), shake = Math.Pow(Math.Sin(t * 10), 2) * burst, size = s * 1.02 * Pop(t);
            double y = w.Y - s * (0.44 + 0.09 * shake), turn = -10 + Math.Sin(t * 5) * 7, squash = 1 + 0.05 * (0.5 - shake);
            Glow(dc, cx, y, s * 1.35, s * 0.95, on * 0.36);
            At(dc, cx, y, size, turn, squash, () =>
            {
                dc.DrawEllipse(Flat(Hue, on), null, new Point(), 0.5, 0.5);
                foreach (int side in new[] { -1, 1 })
                {
                    dc.PushTransform(new MatrixTransform(1, side * 0.18, 0, 1, side * 0.21, -0.1 - 0.015 * shake));
                    dc.DrawGeometry(null, Round(Deep(0.72), on, 0.06), LaughEye);
                    dc.Pop();
                }
                dc.PushTransform(new ScaleTransform(1, 0.82 + 0.25 * shake, 0, 0.06)); // the mouth opens and closes with every "ha"
                dc.DrawGeometry(Flat(Deep(0.72), on), null, LaughMouth);
                dc.PushClip(LaughMouth);
                dc.DrawRectangle(Flat(0xFFFFFF, on), null, new Rect(-0.4, -0.05, 0.8, 0.185));
                dc.DrawEllipse(Flat(Mix(Hue, 0xE0405C, 0.6), on), null, new Point(0, 0.4), 0.17, 0.12);
                dc.Pop(); dc.Pop();
            });
            Emit(e, 7, 0.7, (i, p) =>
            {
                int side = i % 2 == 0 ? -1 : 1;
                double x = cx + side * (size * 0.44 + p * s * (0.5 + 0.35 * Rnd(e.Seed, i, 0))), q = y - size * 0.06 - s * (0.75 + 0.3 * Rnd(e.Seed, i, 1)) * p + s * 1.35 * p * p;
                double lean = Math.Atan2(side * (0.5 + 0.35 * Rnd(e.Seed, i, 0)), 0.75 - 2.7 * p) * 180 / Math.PI;
                At(dc, x, q, s * 0.17 * (1 - 0.4 * p), lean, 1, () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.72), on * Fade(p)), null, Tear));
            });
        }

        // Rain: a heavy cloud above the word; drops fall between the letters and make ripples on the ground.
        static void Rain(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 0.35, roof = w.Y - s * 0.52, floor = w.Bottom + s * 0.18;
            Glow(dc, cx, w.Y, wide * 1.4, s * 1.5, on * 0.22);
            int drops = 10 + (int)(w.Width / (s * 0.32));
            for (int i = 0; i < drops; i++)
            {
                double near = 0.45 + 0.55 * Rnd(e.Seed, i, 1), p = (Rnd(e.Seed, i, 0) + t * (1.25 + 0.5 * near)) % 1, home = (i * 0.618 + 0.13) % 1;
                double x = cx - wide + 2 * wide * home - p * s * 0.18, y = roof + p * (floor - roof), l = s * (0.16 + 0.2 * near);
                double seen = on * Soft(p / 0.12) * Soft((1 - p) / 0.06) * (0.35 + 0.65 * near);
                dc.DrawLine(Round(near > 0.75 ? Mix(Hue, 0xFFFFFF, 0.5) : Hue, seen, s * (0.022 + 0.028 * near)), new Point(x, y - l), new Point(x - l * 0.1, y));
                if (near < 0.7) continue;
                double ring = p + 0.72 > 1 ? (p + 0.72 - 1) / 0.72 : 0; // the ripple left on the ground by the previous drop
                double r = s * (0.05 + 0.24 * ring);
                if (ring > 0) dc.DrawEllipse(null, Round(Hue, on * Soft(ring / 0.15) * (1 - ring) * 0.9, s * 0.025), new Point(cx - wide + 2 * wide * home - s * 0.18, floor), r, r * 0.3);
            }
            int puffs = Math.Max(2, (int)Math.Round(wide * 2 / (s * 1.05)));
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < puffs - row; i++)
                {
                    int n = puffs - row;
                    double x = cx + (n == 1 ? 0 : (i / (n - 1.0) - 0.5) * 2) * (wide - s * 0.42) * (row == 0 ? 1 : 0.86) + Math.Sin(t * 0.9 + i + row) * s * 0.05;
                    Puff(dc, x, roof - s * (row == 0 ? 0.2 : 0.06), s * (row == 0 ? 1.12 : 0.98), row == 0 ? Deep(0.6) : Deep(0.36), on);
                }
        }

        // Star: stars spread above the word and twinkle in turn; one shooting star passes between them.
        static void Stars(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 0.8;
            Glow(dc, cx, w.Y - s * 0.3, wide * 1.2, s * 1.3, on * 0.24);
            int n = 9 + (int)(w.Width / (s * 0.9));
            for (int i = 0; i < n; i++)
            {
                double u = ((i * 0.618 + 0.08) % 1) * 2 - 1, high = s * (0.12 + 0.95 * Rnd(e.Seed, i, 0)) * (1 - 0.35 * u * u), born = Soft((t - 0.25 * Rnd(e.Seed, i, 3)) / 0.25);
                double blink = 0.55 + 0.45 * Math.Sin(t * (2.6 + 2 * Rnd(e.Seed, i, 1)) + i * 2.3), size = s * (0.07 + 0.2 * Math.Pow(Rnd(e.Seed, i, 2), 2.2)) * (0.8 + 0.3 * blink) * born;
                Glint(dc, cx + u * wide, w.Y - high, size, on * born * (0.35 + 0.65 * blink));
            }
            double p = (t - 0.18) / 0.62;
            if (p <= 0 || p >= 1) return;
            double go = Tweens.InOut(p), x = cx + wide * (0.95 - 1.75 * go), y = w.Y - s * (1.35 - 0.95 * go), seen = on * Math.Sin(p * Math.PI), tail = s * 1.5 * Math.Sin(p * Math.PI);
            double len = Math.Sqrt(1.75 * wide * 1.75 * wide + 0.95 * s * 0.95 * s), dx = 1.75 * wide / len, dy = -0.95 * s / len;
            dc.DrawGeometry(Flat(Hue, seen * 0.55), null, Poly(x - dy * s * 0.05, y + dx * s * 0.05, x + dy * s * 0.05, y - dx * s * 0.05, x + dx * tail, y + dy * tail)); // thinning tail
            Glow(dc, x, y, s * 0.6, s * 0.6, seen * 0.7);
            At(dc, x, y, s * 0.3, t * 200, 1, () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.7), seen), null, StarShape));
        }

        // Flower: petals gliding and turning in the wind; large and bright in front, dark in the back.
        static void Petals(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 0.75, top = w.Y - s * 1.15, floor = w.Bottom + s * 0.45;
            Glow(dc, cx, w.Y + s * 0.1, wide * 1.2, s * 1.3, on * 0.26);
            int n = 11 + (int)(w.Width / (s * 0.6));
            for (int i = 0; i < n; i++)
            {
                double near = (i + 0.5) / n, p = (Rnd(e.Seed, i, 0) + t * (0.2 + 0.2 * near)) % 1, way = t * (1.6 + Rnd(e.Seed, i, 1)) + i * 2.4;
                double x = cx - wide + 2 * wide * ((i * 0.618 + 0.21) % 1) + Math.Sin(way) * s * 0.24, y = top + p * (floor - top) + Math.Cos(way * 1.3) * s * 0.06;
                double seen = on * Soft(p / 0.14) * Soft((1 - p) / 0.16), flip = 0.42 + 0.58 * Math.Abs(Math.Cos(way * 0.7));
                int tone = near < 0.35 ? Deep(0.35) : near < 0.7 ? Hue : Mix(Hue, 0xFFFFFF, 0.42);
                At(dc, x, y, s * (0.2 + 0.26 * near), i * 80 + Math.Sin(way) * 50 + t * 35, flip, () =>
                {
                    dc.DrawGeometry(Flat(tone, seen), null, Petal);
                    if (near > 0.35) dc.DrawGeometry(null, Round(near < 0.7 ? Deep(0.25) : Hue, seen * 0.7, 0.045), PetalVein);
                });
            }
        }

        // A trail with a pointed end: thins from start to finish.
        static void Streak(DrawingContext dc, double x, double y, double length, double thick, int rgb, double a)
        {
            dc.DrawGeometry(Flat(rgb, a), null, Path(true, x, y - thick, x + thick * 1.6, y - thick, x + thick * 1.6, y + thick, x, y + thick, x - length * 0.4, y + thick * 0.6, x - length * 0.8, y + thick * 0.1, x - length, y, x - length * 0.8, y - thick * 0.1, x - length * 0.4, y - thick * 0.6, x, y - thick));
        }

        // Speed: streaks darting above and below the word.
        static void Rush(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 1.7;
            for (int i = 0; i < 13; i++)
            {
                double near = Rnd(e.Seed, i, 0), p = (Rnd(e.Seed, i, 1) + t * (1.1 + 0.9 * near)) % 1, long1 = s * (0.7 + 1.3 * near);
                double x = cx - wide + p * (2 * wide + long1), y = i % 2 == 0 ? w.Y + s * 0.12 - s * 0.62 * Rnd(e.Seed, i, 2) : w.Bottom - s * 0.02 + s * 0.46 * Rnd(e.Seed, i, 2);
                double seen = on * Soft(p / 0.2) * Soft((1 - p) / 0.25) * (0.35 + 0.65 * near);
                Streak(dc, x, y, long1, s * (0.012 + 0.028 * near), near > 0.55 ? Mix(Hue, 0xFFFFFF, 0.7) : Hue, seen);
            }
        }

        // Wind: blowing lines with curled ends and flying leaves.
        static void Gust(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 1.1;
            for (int i = 0; i < 6; i++)
            {
                double p = (i * 0.29 + t * (0.42 + 0.1 * Rnd(e.Seed, i, 0))) % 1, head = Tweens.InOut(C(p / 0.75)), tail = Tweens.InOut(C((p - 0.32) / 0.68));
                double y = i % 2 == 0 ? w.Y - s * (0.12 + 0.2 * i / 2) : w.Bottom + s * (0.02 + 0.13 * i / 2), x0 = cx - wide + s * 0.5 * Rnd(e.Seed, i, 1), length = 2 * wide - s * 1.1, r = s * (0.17 + 0.05 * (i % 3)), turn = i % 2 == 0 ? -1 : 1, curl = 4.6 * r;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    bool first = true;
                    for (int k = 0; k <= 34; k++)
                    {
                        double u = (tail + (head - tail) * k / 34.0) * (length + curl), q = (u - length) / r;
                        Point at = q <= 0 ? new Point(x0 + u, y + Math.Sin(u / s * 1.7 + i) * s * 0.07 * C((length - u) / s))
                                          : new Point(x0 + length + Math.Sin(q) * r * (1 - q * 0.09), y + turn * r * (1 - Math.Cos(q) * (1 - q * 0.09)));
                        if (first) c.BeginFigure(at, false, false); else c.LineTo(at, true, true);
                        first = false;
                    }
                }
                g.Freeze();
                dc.DrawGeometry(null, Round(i % 3 == 0 ? Mix(Hue, 0xFFFFFF, 0.6) : Hue, on * Soft(p / 0.1) * Soft((1 - p) / 0.15), s * 0.045), g);
            }
            for (int i = 0; i < 7; i++)
            {
                double p = (Rnd(e.Seed, i, 2) + t * (0.5 + 0.25 * Rnd(e.Seed, i, 3))) % 1, x = cx - wide + 2 * wide * p, y = cy + (Rnd(e.Seed, i, 4) - 0.5) * 2.3 * s + Math.Sin(p * 8 + i) * s * 0.22;
                At(dc, x, y, s * 0.24, i * 60 + t * 260, 0.35 + 0.6 * Math.Abs(Math.Cos(t * 5 + i)), () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.3), on * Soft(p / 0.15) * Soft((1 - p) / 0.15)), null, Petal));
            }
        }

        // Money: thick-edged gold coins raining and spinning.
        static void Coins(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 0.6, top = w.Y - s * 1.35, floor = w.Bottom + s * 0.35;
            Glow(dc, cx, w.Y - s * 0.2, wide * 1.25, s * 1.2, on * 0.26);
            int n = 9 + (int)(w.Width / (s * 0.8));
            for (int i = 0; i < n; i++)
            {
                double near = (i + 0.5) / n, p = (Rnd(e.Seed, i, 0) + t * (0.42 + 0.25 * near)) % 1, x = cx - wide + 2 * wide * ((i * 0.618 + 0.3) % 1), y = top + (0.25 * p + 0.75 * p * p) * (floor - top);
                double face = Math.Cos(t * 5.5 + i * 1.7), size = s * (0.24 + 0.24 * near), seen = on * Soft(p / 0.12) * Soft((1 - p) / 0.14), flat = Math.Max(0.1, Math.Abs(face));
                At(dc, x, y, size, 14 * Math.Sin(i * 3.0), 1, () =>
                {
                    double edge = 0.09 * Math.Sqrt(Math.Max(0, 1 - face * face)) * (face > 0 ? 1 : -1);
                    dc.DrawEllipse(Flat(Deep(0.38), seen), null, new Point(edge, 0), 0.5 * flat, 0.5);
                    dc.DrawEllipse(Flat(near < 0.35 ? Deep(0.18) : Hue, seen), null, new Point(-edge * 0.5, 0), 0.5 * flat, 0.5);
                    dc.DrawEllipse(null, Round(Mix(Hue, 0xFFFFFF, 0.5), seen, 0.05), new Point(-edge * 0.5, 0), 0.37 * flat, 0.37);
                    if (flat > 0.35) dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.5), seen, 0.1 * flat), new Point(-edge * 0.5, -0.17), new Point(-edge * 0.5, 0.17));
                });
            }
        }

        // Cloud: clusters drifting above the word at different speeds; dark in the back, light in front.
        static void Clouds(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double wide = w.Width / 2 + s * 0.35, y = w.Y - s * 0.24;
            Glow(dc, cx, y - s * 0.2, wide + s * 1.2, s * 1.2, on * 0.26);
            double[] rows = { -0.75, -0.34, 0.78, 0, 0.15, -0.5, 0.92, 1, 0.82, -0.26, 0.7, 0, -0.42, 0.02, 1.02, 2, 0.5, -0.06, 1.18, 2 }; // position, height, size, layer
            for (int i = 0; i < rows.Length; i += 4)
            {
                double depth = rows[i + 3], come = Soft((t - i * 0.022) / 0.4);
                double x = cx + rows[i] * wide + (t - 0.6) * s * (0.1 + 0.12 * depth) - (1 - come) * s * 0.35, bob = Math.Sin(t * 1.5 + i) * s * 0.03;
                Puff(dc, x, y + rows[i + 1] * s + bob, s * rows[i + 2] * (0.8 + 0.2 * come), depth == 0 ? Deep(0.42) : depth == 1 ? Deep(0.16) : Mix(Hue, 0xFFFFFF, 0.7), on * come);
            }
        }

        // Drunk: stars circling the word and bubbles rising as if from a glass.
        static void Dizzy(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double rx = w.Width / 2 + s * 0.45, y0 = w.Y - s * 0.28;
            Glow(dc, cx, y0, rx * 1.15, s * 1.0, on * 0.28);
            for (int i = 0; i < 9; i++)
            {
                double p = (Rnd(e.Seed, i, 0) + t * (0.42 + 0.25 * Rnd(e.Seed, i, 1))) % 1, r = s * (0.06 + 0.1 * Rnd(e.Seed, i, 2)) * (0.6 + 0.4 * p), x = cx + ((i * 0.618 + 0.15) % 1 - 0.5) * (w.Width + s * 0.4) + Math.Sin(p * 7 + i * 2) * s * 0.12, y = w.Y + s * 0.25 - p * s * 1.6;
                double seen = on * Soft(p / 0.15) * Soft((1 - p) / 0.25);
                dc.DrawEllipse(Flat(Hue, seen * 0.28), Round(Hue, seen, s * 0.026), new Point(x, y), r, r);
                dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.8), seen), null, new Point(x - r * 0.36, y - r * 0.38), r * 0.2, r * 0.2);
            }
            double tilt = Math.Sin(t * 1.3) * 0.16;
            for (int pass = 0; pass < 2; pass++) // those in the back first
                for (int i = 0; i < 6; i++)
                {
                    double a = t * 2.7 + i * Math.PI / 3, near = 0.5 + 0.5 * Math.Sin(a);
                    if ((near >= 0.5) != (pass == 1)) continue;
                    double x = cx + Math.Cos(a) * rx, y = y0 + Math.Sin(a) * s * 0.24 + Math.Cos(a) * rx * tilt;
                    At(dc, x, y, s * (0.2 + 0.2 * near), t * 70 + i * 30, 1, () => dc.DrawGeometry(Flat(Mix(Deep(0.3), Mix(Hue, 0xFFFFFF, 0.6), near), on * (0.55 + 0.45 * near)), null, StarShape));
                }
        }

        static readonly Dictionary<string, Geometry> Ghosts = new Dictionary<string, Geometry>();
        // Letters of the word at text size 100. Their margins match those of the text itself.
        static Geometry GhostOf(LiveEffect e, out Size size)
        {
            var font = e.Font ?? new FontFamily("Segoe UI");
            string key = Faces.Stamp + "|" + e.Text;
            Geometry g;
            if (!Ghosts.TryGetValue(key, out g))
            {
                var ft = new FormattedText(e.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 100, Brushes.White);
                if (Ghosts.Count > 40) Ghosts.Clear();
                var both = new GeometryGroup { FillRule = FillRule.Nonzero };
                both.Children.Add(ft.BuildGeometry(new Point(0, 0)));
                both.Children.Add(new LineGeometry(new Point(0, 0), new Point(ft.WidthIncludingTrailingWhitespace, ft.Height))); // only for measuring; invisible in the fill
                both.Freeze();
                Ghosts[key] = g = both;
            }
            var ruler = (LineGeometry)((GeometryGroup)g).Children[1];
            size = new Size(ruler.EndPoint.X, ruler.EndPoint.Y);
            return ((GeometryGroup)g).Children[0];
        }

        // Soul: a spirit slips out of the word and floats above it, its tail waving; small ones drift up on both sides.
        static void Soul(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double rise = Ease(C(t / 0.6)), hy = w.Y + s * 0.15 - s * 0.95 * rise + Math.Sin(t * 2.2) * s * 0.06, hx = cx + Math.Sin(t * 1.5) * s * 0.12;
            Glow(dc, hx, hy + s * 0.15, s * 1.5, s * 1.25, on * rise * 0.4);
            for (int i = 0; i < 4; i++)
            {
                double p = (t - 0.12 - i * 0.42) / 1.7;
                if (p <= 0) continue;
                p %= 1;
                double x = cx + (i % 2 == 0 ? -1 : 1) * (Math.Max(w.Width * 0.36, s * 0.75) + (i > 1 ? s * 0.28 : 0)) + Math.Sin(p * 5 + i) * s * 0.1;
                Spirit(dc, x, w.Y + s * 0.1 - s * 1.15 * p, s * (0.1 + 0.03 * (i % 3)), s * 0.55, t, i * 1.9, on * Fade(p) * 0.75, false);
            }
            Spirit(dc, hx, hy, s * 0.34 * (0.55 + 0.45 * rise), s * (0.35 + 0.8 * rise), t, 0, on * Soft(t / 0.2), true);
        }

        // A round head whose body thins into a waving tail. r: radius of the head, tail: length below its center.
        static void Spirit(DrawingContext dc, double x, double y, double r, double tail, double t, double phase, double alpha, bool face)
        {
            if (alpha <= 0.02) return;
            for (int layer = 0; layer < 2; layer++) // the light core inside the body
            {
                double big = layer == 0 ? r : r * 0.68, low = layer == 0 ? tail : tail * 0.62;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(x, y - big), true, true);
                    for (int side = 1; side >= -1; side -= 2)
                        for (int k = side > 0 ? 1 : 29; k > 0 && k <= 30; k += side)
                        {
                            double a = Math.Min(1, k / 10.0) * Math.PI / 2, q = Math.Max(0, k - 10) / 20.0;
                            double half = k <= 10 ? big * Math.Sin(a) : big * Math.Pow(1 - q, 1.25), down = k <= 10 ? -big * Math.Cos(a) : low * q;
                            double v = Math.Max(0, down / tail); // both layers follow the same wave
                            c.LineTo(new Point(x + side * half + Math.Sin(v * 5 - t * 4 + phase) * r * 0.62 * v, y + down), true, true);
                        }
                }
                g.Freeze();
                dc.DrawGeometry(Flat(layer == 0 ? Hue : Mix(Hue, 0xFFFFFF, 0.6), alpha * (layer == 0 ? 0.62 : 0.85)), null, g);
            }
            if (!face) return;
            Pen lid = Round(Deep(0.62), alpha, r * 0.1); // peacefully closed eyes
            foreach (int side in new[] { -1, 1 })
                dc.DrawGeometry(null, lid, Path(false, x + side * r * 0.27 - r * 0.13, y - r * 0.05, x + side * r * 0.27 - r * 0.07, y + r * 0.09, x + side * r * 0.27 + r * 0.07, y + r * 0.09, x + side * r * 0.27 + r * 0.13, y - r * 0.05));
        }

        // Universe: a spiral galaxy turning slowly behind the word, with stars and a ringed planet around it.
        static void Galaxy(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double grow = Soft(t / 0.6), rx = (w.Width / 2 + s * 1.45) * (0.55 + 0.45 * grow), ry = Math.Min(rx * 0.46, s * 1.45), tilt = -0.2, ct = Math.Cos(tilt), st = Math.Sin(tilt);
            // The middle, where the text runs, stays dim; the arms shine around it.
            Func<double, double, double> hush = (x, y) => 0.16 + 0.84 * Soft((Math.Max(Math.Abs(x) / (w.Width / 2 + s * 0.45), Math.Abs(y) / (s * 0.75)) - 0.6) / 0.6);
            Glow(dc, cx, cy, rx * 1.15, ry * 1.5, on * 0.22);
            for (int i = 0; i < 26; i++) // nebula filling the arms
            {
                double rr = 0.16 + 0.8 * (i / 2) / 12.0, a = (i % 2) * Math.PI + rr * 4.4 - t * (0.95 - 0.45 * rr) - (1 - grow) * 1.6, x = Math.Cos(a) * rr * rx, y = Math.Sin(a) * rr * ry;
                Glow(dc, cx + x * ct - y * st, cy + x * st + y * ct, s * (0.62 + 0.2 * rr), s * (0.4 + 0.12 * rr), i % 4 < 2 ? Hue : Mix(Hue, 0xFFFFFF, 0.3), on * hush(x * ct - y * st, x * st + y * ct) * (0.24 + 0.16 * Math.Sin(rr * Math.PI)));
            }
            int n = 300;
            for (int i = 0; i < n; i++)
            {
                double u = (i + 0.5) / n, rr = 0.1 + 0.9 * Math.Sqrt(u), stray = (Rnd(5, i, 0) - 0.5) * (0.75 + 0.5 * (1 - rr));
                double a = (i % 2) * Math.PI + rr * 4.4 + stray - t * (0.95 - 0.45 * rr) - (1 - grow) * 1.6; // the inner part turns faster
                double x = Math.Cos(a) * rr * rx, y = Math.Sin(a) * rr * ry, size = s * (0.016 + 0.034 * Math.Pow(Rnd(5, i, 1), 3)) * (1.15 - 0.3 * rr);
                double seen = on * hush(x * ct - y * st, x * st + y * ct) * (1 - 0.35 * rr) * (0.6 + 0.4 * Math.Sin(t * 3 + i * 1.9));
                int tone = i % 5 == 0 ? Mix(Hue, 0xFFFFFF, 0.85) : i % 5 < 3 ? Hue : Mix(Hue, 0xFFFFFF, 0.45);
                dc.DrawEllipse(Flat(tone, seen), null, new Point(cx + x * ct - y * st, cy + x * st + y * ct), size, size);
            }
            for (int i = 0; i < 8; i++)
            {
                double blink = 0.5 + 0.5 * Math.Sin(t * (2 + 2 * Rnd(5, i, 3)) + i * 2.1), side = i % 2 == 0 ? -1 : 1;
                Glint(dc, cx + side * rx * (0.25 + 0.75 * Rnd(5, i, 4)), cy + (i % 4 < 2 ? -1 : 1) * s * (0.95 + 0.55 * Rnd(5, i, 5)), s * (0.1 + 0.12 * Rnd(5, i, 6)) * (0.7 + 0.3 * blink), on * (0.25 + 0.75 * blink));
            }
            double px = cx + w.Width / 2 + s * 0.55, py = cy - s * 1.12 + Math.Sin(t * 1.4) * s * 0.05, come = Soft((t - 0.12) / 0.35);
            At(dc, px, py, s * 0.62 * (0.4 + 0.6 * come), -20, 1, () =>
            {
                double a = on * come;
                Pen ring = Round(Mix(Hue, 0xFFFFFF, 0.6), a, 0.055);
                dc.DrawGeometry(null, ring, Path(false, -0.52, 0, -0.52, -0.17, 0.52, -0.17, 0.52, 0)); // back of the ring
                dc.DrawEllipse(Flat(Hue, a), null, new Point(), 0.29, 0.29);
                dc.PushClip(Ball(0, 0, 0.29, 0.29));
                dc.DrawEllipse(Flat(Deep(0.28), a), null, new Point(0.12, 0.13), 0.29, 0.25);
                dc.DrawEllipse(Flat(Hue, a), null, new Point(-0.05, -0.05), 0.27, 0.25);
                dc.Pop();
                dc.DrawGeometry(null, ring, Path(false, -0.52, 0, -0.52, 0.17, 0.52, 0.17, 0.52, 0)); // its front
            });
        }

        // Life: the lifetime of a tree within the duration of the word. It sprouts, blooms, turns green, turns yellow and sheds its leaves; a new sprout grows where a leaf fell.
        static readonly List<double[]> Boughs = new List<double[]>(); // x0 y0 x1 y1 level; the tree is about 1 high
        static void Bough(double x, double y, double turn, double length, int level)
        {
            double x1 = x + Math.Sin(turn) * length, y1 = y - Math.Cos(turn) * length;
            Boughs.Add(new[] { x, y, x1, y1, level });
            if (level == 3) return;
            int n = Boughs.Count;
            double wide = level == 0 ? 0.62 : 0.46;
            Bough(x1, y1, turn - wide - 0.12 * Rnd(3, n, 0), length * (0.66 + 0.1 * Rnd(3, n, 1)), level + 1);
            Bough(x1, y1, turn + wide + 0.12 * Rnd(3, n, 2), length * (0.66 + 0.1 * Rnd(3, n, 3)), level + 1);
            if (level == 0) Bough(x1, y1, 0.04, length * 0.72, 1);
        }

        static void Lifetime(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double end, double on)
        {
            if (Boughs.Count == 0) Bough(0, 0, 0, 0.4, 0);
            double whole = Math.Max(end, 1.1) + 0.1, q = t / whole, tall = s * 1.75, foot = w.Y + s * 0.3, wind = Math.Sin(t * 1.9) * 0.05;
            Func<double, double, Point> at = (x, y) => new Point(cx + (x - y * y * wind * (y < 0 ? -1 : 1)) * tall, foot + y * tall);
            const int Bark = 0x9A7356, Bloom = 0xF7A9C4, Autumn = 0xF2A03D;
            double full = Soft((q - 0.1) / 0.2) * (1 - Soft((q - 0.68) / 0.3));
            Glow(dc, cx, foot - tall * 0.68, s * 1.7, s * 1.25, q < 0.5 ? Hue : Mix(Hue, Autumn, Soft((q - 0.5) / 0.15)), on * 0.28 * full);
            double[] thick = { 0.15, 0.09, 0.055, 0.035 };
            foreach (double[] b in Boughs)
            {
                double g = Soft((q - b[4] * 0.045) / 0.09);
                if (g <= 0) continue;
                dc.DrawLine(Round(Bark, on, s * thick[(int)b[4]] * (0.5 + 0.5 * g)), at(b[0], b[1]), at(b[0] + (b[2] - b[0]) * g, b[1] + (b[3] - b[1]) * g));
            }
            int i = 0;
            foreach (double[] b in Boughs)
            {
                if (b[4] < 2) continue;
                for (int k = 0; k < (b[4] == 3 ? 3 : 1); k++, i++)
                {
                    double r0 = Rnd(7, i, 0), r1 = Rnd(7, i, 1), r2 = Rnd(7, i, 2), along = b[4] == 3 ? 0.35 + 0.35 * k : 0.6;
                    double open = Pop01((q - 0.18 - 0.08 * r0) / 0.09), green = Soft((q - 0.32 - 0.08 * r1) / 0.07), gold = Soft((q - 0.55 - 0.1 * r2) / 0.08);
                    if (open <= 0) continue;
                    Point p = at(b[0] + (b[2] - b[0]) * along + (r0 - 0.5) * 0.09, b[1] + (b[3] - b[1]) * along + (r1 - 0.5) * 0.09);
                    double fall = C((q - 0.67 - 0.2 * r1) / 0.24), turn = r2 * 360 + Math.Sin(t * 2.4 + i) * 9, seen = on;
                    if (fall > 0)
                    {
                        double down = fall * fall * (1.6 - 0.6 * fall);
                        p = new Point(p.X + (Math.Sin(fall * 7 + i) * 0.16 * fall + (p.X - cx) / s * 0.45 * fall) * s, p.Y + (foot + s * 0.05 * r0 - p.Y) * down);
                        turn += fall * 260 * (i % 2 == 0 ? 1 : -1);
                        seen *= 1 - Soft((fall - 0.8) / 0.2);
                    }
                    if (seen <= 0) continue;
                    if (green < 1) dc.DrawEllipse(Flat(i % 3 == 0 ? Mix(Bloom, 0xFFFFFF, 0.4) : Bloom, seen * (1 - green)), null, p, s * 0.095 * open, s * 0.095 * open);
                    if (green <= 0) continue;
                    int tone = Mix(i % 3 == 0 ? Mix(Hue, 0x2E7A3A, 0.3) : Hue, i % 3 == 0 ? 0xDB6B30 : Autumn, gold);
                    At(dc, p.X, p.Y, s * (0.3 + 0.08 * r0) * (0.5 + 0.5 * green), turn, 1, () => dc.DrawGeometry(Flat(tone, seen * green), null, Leaf));
                }
            }
            // The cycle: a new sprout where the leaf fell.
            double born = Soft((q - 0.72) / 0.16);
            if (born <= 0) return;
            double nx = cx + s * 0.95, ny = w.Y + s * 0.22, h = s * 0.55 * born;
            dc.DrawLine(Round(Mix(Hue, 0x2E7A3A, 0.3), on, s * 0.05), new Point(nx, ny), new Point(nx, ny - h));
            for (int side = -1; side <= 1; side += 2) At(dc, nx, ny - h, s * 0.42 * born, side * -20 * (1 - born), side, () => dc.DrawGeometry(Flat(Hue, on), null, Leaf));
        }

        static double Pop01(double x) { x = C(x); return x <= 0 ? 0 : Soft(x) + 0.25 * Math.Sin(x * Math.PI) * x; }

        // Spark: a flint strikes the letters as the lyrics advance; each strike scatters sparks that fall with gravity.
        static void Sparks(DrawingContext dc, LiveEffect e, Rect w, double cy, double s, double t, double end, double on)
        {
            const double Every = 0.19, Life = 0.75;
            int pale = Mix(Hue, 0xFFFFFF, 0.8);
            for (int k = 0; k * Every < Math.Min(end, 6); k++)
            {
                double age = t - k * Every;
                if (age < 0) break;
                if (age > Life * 1.3) continue;
                double x0 = w.X + w.Width * C((k * Every + 0.05) / end), y0 = cy - s * (0.28 + 0.2 * Rnd(e.Seed, k, 0)), flash = Math.Exp(-age * 13) * Soft(age / 0.025);
                Glow(dc, x0, y0, s * 1.15, s * 1.0, on * (0.6 * flash + 0.16 * (1 - C(age / Life))));
                if (flash > 0.04) dc.DrawEllipse(Flat(pale, on * flash), null, new Point(x0, y0), s * 0.13 * (0.5 + flash), s * 0.13 * (0.5 + flash));
                for (int i = 0; i < 15; i++)
                {
                    int n = k * 15 + i;
                    double life = Life * (0.55 + 0.7 * Rnd(e.Seed, n, 1)), p = age / life;
                    if (p >= 1) continue;
                    double turn = -Math.PI / 2 + (Rnd(e.Seed, n, 2) - 0.5) * 3.7, v = s * (2.6 + 5.6 * Rnd(e.Seed, n, 3)), back = Math.Max(0, age - 0.1 * (1 - 0.45 * p));
                    Func<double, Point> at = q => { double go = (1 - Math.Exp(-2.6 * q)) / 2.6; return new Point(x0 + Math.Cos(turn) * v * go, y0 + Math.Sin(turn) * v * go + 3.4 * s * q * q); };
                    double seen = on * (1 - p * p) * (p > 0.6 ? 0.65 + 0.35 * Math.Sin(t * 45 + n * 2) : 1), wide = s * (0.062 - 0.03 * p); // flickers before going out
                    Point head = at(age);
                    dc.DrawLine(Round(p < 0.35 ? pale : p < 0.7 ? Hue : Mix(Hue, 0xF0501E, 0.6), seen, wide), at(back), head);
                }
            }
        }

        // A donkey peeking out from behind the word: wiggles its ears, blinks and chews.
        static void Donkey(DrawingContext dc, double cx, double cy, double s, double t, double on)
        {
            double rise = Soft(t / 0.35), chew = Math.Sin(t * 9), blink = (t + 1.6) % 2.2 < 0.13 ? 0.12 : 1;
            At(dc, cx, cy - s * 1.12 + (1 - rise) * s * 0.7, s * 1.45, Math.Sin(t * 2.6) * 4, 1, () =>
            {
                for (int k = -1; k <= 1; k += 2) // long ears; twitch in turn
                {
                    double flick = Math.Max(0, Math.Sin(t * 4.2 + (k > 0 ? 0 : Math.PI))), lean = k * (16 + 15 * Math.Pow(flick, 3));
                    dc.PushTransform(new RotateTransform(lean, k * 0.15, -0.3));
                    dc.DrawGeometry(Flat(Hue, on), null, Path(true, k * 0.05, -0.28, k * 0.02, -0.55, k * 0.06, -0.85, k * 0.17, -0.98, k * 0.29, -0.82, k * 0.32, -0.52, k * 0.26, -0.24));
                    dc.DrawGeometry(Flat(Deep(0.45), on), null, Path(true, k * 0.11, -0.34, k * 0.09, -0.55, k * 0.11, -0.76, k * 0.17, -0.86, k * 0.24, -0.74, k * 0.26, -0.54, k * 0.22, -0.32));
                    dc.Pop();
                }
                dc.DrawGeometry(Flat(Hue, on), null, Path(true, 0, -0.42, 0.24, -0.42, 0.34, -0.26, 0.31, -0.04, 0.28, 0.14, 0.27, 0.3, 0.24, 0.4, 0.12, 0.5, -0.12, 0.5, -0.24, 0.4, -0.27, 0.3, -0.28, 0.14, -0.31, -0.04, -0.34, -0.26, -0.24, -0.42, 0, -0.42));
                dc.DrawGeometry(Flat(Deep(0.55), on), null, Path(true, -0.13, -0.42, -0.1, -0.56, 0.06, -0.58, 0.14, -0.44, 0.1, -0.34, 0.05, -0.24, 0.02, -0.18, -0.02, -0.26, -0.1, -0.32, -0.13, -0.42)); // forelock
                int pale = Mix(Hue, 0xFFFFFF, 0.72);
                for (int k = -1; k <= 1; k += 2)
                {
                    dc.DrawEllipse(Flat(pale, on), null, new Point(k * 0.175, -0.1), 0.085, 0.1); // light patch around the eye
                    dc.DrawEllipse(Flat(Deep(0.88), on), null, new Point(k * 0.17, -0.09), 0.048, 0.062 * blink);
                    if (blink == 1) dc.DrawEllipse(Ink(0xFFFFFF, on), null, new Point(k * 0.17 + 0.017, -0.115), 0.015, 0.015);
                }
                double jaw = 0.025 * chew;
                dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.45), on), null, new Point(jaw, 0.4), 0.19, 0.11); // moving lower jaw
                dc.DrawEllipse(Flat(pale, on), null, new Point(0, 0.28), 0.27, 0.165);
                for (int k = -1; k <= 1; k += 2) dc.DrawEllipse(Flat(Deep(0.65), on), null, new Point(k * 0.11, 0.24), 0.032, 0.042);
                dc.DrawGeometry(null, Round(Deep(0.65), on, 0.022), Path(false, -0.12, 0.35, -0.05, 0.4 + jaw * 0.6, 0.05, 0.4 + jaw * 0.6, 0.12, 0.35));
            });
        }

        // Doomsday: a cracked red sun, raining meteors and a ruined city.
        static void Doom(DrawingContext dc, LiveEffect e, Rect w, double cx, double cy, double s, double t, double on)
        {
            double rise = Soft(t / 0.45), beat = 0.5 + 0.5 * Math.Sin(t * 5), r = s * 1.42 * (0.8 + 0.2 * rise), y0 = cy - s * 0.22 + (1 - rise) * s * 0.4, wide = w.Width / 2 + s * 1.7, ground = w.Bottom + s * 0.42;
            Glow(dc, cx, y0, wide * 1.15, s * 2.2, on * (0.4 + 0.07 * beat));
            dc.DrawEllipse(Flat(Deep(0.7), on), null, new Point(cx, y0), r, r);
            dc.DrawEllipse(null, Round(Hue, on * 0.9, s * 0.05), new Point(cx, y0), r, r);
            Pen lava = Round(Mix(Hue, 0xFFC060, 0.35), on * (0.75 + 0.25 * beat), s * 0.045), thin = Round(Hue, on * 0.9, s * 0.028);
            for (int i = 0; i < 7; i++) // cracks creeping inward from the edge
            {
                double a = i * 0.9 + 0.3 * Rnd(5, i, 7), at = 1, crack = Soft((t - 0.12) / 0.5);
                Point from = new Point(cx + Math.Cos(a) * r, y0 + Math.Sin(a) * r);
                for (int k = 0; k < 3; k++)
                {
                    at -= (0.17 + 0.09 * Rnd(5, i * 3 + k, 8)) * crack;
                    double b = a + (k % 2 == 0 ? 1 : -1) * 0.17 * crack;
                    Point to = new Point(cx + Math.Cos(b) * r * at, y0 + Math.Sin(b) * r * at);
                    dc.DrawLine(k == 0 ? lava : thin, from, to);
                    from = to;
                }
            }
            for (int i = 0; i < 6; i++) // meteors falling from top right to bottom left
            {
                double p = (i * 0.37 + t * (0.8 + 0.25 * Rnd(5, i, 9))) % 1, size = s * (0.075 + 0.07 * Rnd(5, i, 10)), land = cx - wide * 0.95 + wide * 1.75 * ((i * 0.618 + 0.1) % 1);
                double fall = C(p / 0.74), far = (1 - fall) * s * 3.1, x = land + far * 0.62, y = ground - far;
                double seen = on * Soft(p / 0.16);
                if (p < 0.74)
                {
                    double tail = s * (0.7 + 0.5 * Rnd(5, i, 11)), ux = 0.527, uy = -0.85;
                    dc.DrawGeometry(Flat(Hue, seen * 0.8), null, Poly(x - uy * size, y + ux * size, x + uy * size, y - ux * size, x + ux * tail, y + uy * tail));
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFD070, 0.6), seen), null, Poly(x - uy * size * 0.6, y + ux * size * 0.6, x + uy * size * 0.6, y - ux * size * 0.6, x + ux * tail * 0.55, y + uy * tail * 0.55));
                    dc.DrawEllipse(Flat(Mix(Hue, 0xFFF0C0, 0.8), seen), null, new Point(x, y), size, size);
                }
                else
                {
                    double q = (p - 0.74) / 0.26, hit = on * (1 - q) * Soft(q / 0.12), o = s * (0.12 + 0.42 * q);
                    Glow(dc, land, ground, s * 0.7, s * 0.5, hit * 0.8);
                    dc.DrawEllipse(null, Round(Mix(Hue, 0xFFD070, 0.6), hit, s * 0.045), new Point(land, ground), o, o * 0.32);
                }
            }
            // Silhouette of the ruined city
            double[] tops = { 0.1, 0.34, 0.26, 0.5, 0.18, 0.4, 0.3, 0.14, 0.46, 0.22, 0.36, 0.56, 0.2, 0.42, 0.28, 0.12 };
            var city = new StreamGeometry();
            using (var c = city.Open())
            {
                double step = 2 * wide / tops.Length, bottom = ground + s * 0.26;
                c.BeginFigure(new Point(cx - wide, bottom), true, true);
                for (int i = 0; i < tops.Length; i++)
                {
                    double x = cx - wide + i * step, edge = Math.Sin((i + 0.5) / tops.Length * Math.PI), h = s * tops[i] * (0.08 + 0.92 * edge) * rise;
                    c.LineTo(new Point(x + step * 0.08, bottom - h), true, false);
                    c.LineTo(new Point(x + step * 0.4, bottom - h * (i % 3 == 0 ? 0.72 : 1.08)), true, false); // broken roof
                    c.LineTo(new Point(x + step * 0.62, bottom - h * (i % 2 == 0 ? 1.02 : 0.8)), true, false);
                    c.LineTo(new Point(x + step * 0.92, bottom - h * 0.86), true, false);
                    c.LineTo(new Point(x + step * 0.92, bottom - h * 0.1), true, false);
                }
                c.LineTo(new Point(cx + wide, bottom), true, false);
            }
            city.Freeze();
            dc.DrawGeometry(Flat(Deep(0.74), on), null, city);
        }

        // Smoke: soft clusters that curl up from the letters and disperse. Fog: the same clusters drift sideways along the ground.
        static void Smoke(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on, bool fog)
        {
            int pale = Mix(Hue, 0xFFFFFF, 0.55);
            if (fog)
            {
                double wide = w.Width / 2 + s * 1.5;
                int n = 12 + (int)(w.Width / (s * 0.4));
                for (int i = 0; i < n; i++)
                {
                    double way = (i * 0.618 + t * (0.05 + 0.07 * Rnd(e.Seed, i, 0))) % 1, x = cx - wide + 2 * wide * way, y = w.Y + s * (0.05 + 1.35 * Rnd(e.Seed, i, 1)) + Math.Sin(t * 0.9 + i * 2) * s * 0.06;
                    double r = s * (0.75 + 0.6 * Rnd(e.Seed, i, 2)), seen = on * Math.Sin(way * Math.PI) * Soft(t / 0.5);
                    Glow(dc, x, y, r * 1.7, r * 0.55, i % 3 == 0 ? Hue : pale, seen * 0.2);
                }
                return;
            }
            int plumes = Math.Max(2, (int)Math.Round(w.Width / (s * 1.1)));
            for (int k = 0; k < plumes; k++)
            {
                double root = w.X + w.Width * (k + 0.5) / plumes, high = s * (1.65 + 0.35 * Rnd(e.Seed, k, 5));
                for (int i = 0; i < 16; i++)
                {
                    double p = (i / 16.0 + t * 0.42) % 1, up = 1 - Math.Pow(1 - p, 1.35), born = Soft((t - p * 0.45 + 0.12) / 0.25); // smoke fills from the bottom up
                    double curl = Math.Sin(p * 6.2 - t * 1.6 + k * 2.1) * s * (0.05 + 0.3 * p) + Math.Sin(p * 11 - t * 2.3 + k) * s * 0.07 * p;
                    double r = s * (0.14 + 0.5 * p), seen = on * born * Soft(p / 0.12) * Math.Pow(1 - p, 0.9);
                    Glow(dc, root + curl, w.Y + s * 0.42 - up * high, r, r * 0.92, i % 2 == 0 ? pale : Hue, seen * 0.62);
                }
            }
        }

        // Fire: a single flame rising between the letters. Three flat tones inside each other; its base blends into the letters.
        static void Blaze(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double rise = Soft(t / 0.35), flick = 0.5 + 0.5 * Math.Sin(t * 9.1) * Math.Sin(t * 5.3 + 1);
            Glow(dc, cx, w.Y - s * 0.05, w.Width / 2 + s * 1.5, s * 1.6, on * rise * (0.42 + 0.08 * flick));
            double foot = w.Y + s * 0.6;
            int n = Math.Max(3, (int)Math.Round(w.Width / (s * 0.58)));
            for (int layer = 0; layer < 3; layer++)
            {
                double tall = layer == 0 ? 1 : layer == 1 ? 0.64 : 0.34, slim = layer == 0 ? 1 : layer == 1 ? 0.72 : 0.42;
                int rgb = layer == 0 ? Hue : layer == 1 ? Mix(Hue, 0xFFC850, 0.5) : Mix(Hue, 0xFFEFB0, 0.8);
                var g = new StreamGeometry { FillRule = FillRule.Nonzero };
                using (var c = g.Open())
                    for (int i = 0; i < n; i++) // each tongue curls on its own; neighbors merge at the base
                    {
                        double u = (i + 0.5) / n * 2 - 1, q = i * 2.399, late = t - layer * 0.05;
                        double dance = 0.5 + 0.24 * Math.Sin(late * 5.3 + q) + 0.16 * Math.Sin(late * 8.9 + q * 1.9) + 0.1 * Math.Sin(late * 13.7 + q * 3.1);
                        double h = s * (0.55 + (0.62 + 0.4 * Rnd(e.Seed, i, 3)) * (0.45 + 0.75 * dance) * (1 - 0.42 * u * u)) * tall * rise;
                        double b = w.Width / n * (0.72 + 0.16 * Rnd(e.Seed, i, 4)) * slim, x = cx + u * w.Width / 2 * 0.96;
                        double lean = s * (0.17 * Math.Sin(late * 3.7 + q * 0.8) + 0.07 * Math.Sin(late * 7.3 + q) - 0.1 * u) * tall, belly = -lean * 0.75;
                        Point tip = new Point(x + lean, foot - h);
                        c.BeginFigure(new Point(x - b * 0.62, foot), true, true);
                        c.BezierTo(new Point(x - b * 1.12, foot - h * 0.34), new Point(x + belly - b * 0.3, foot - h * 0.62), tip, true, true);
                        c.BezierTo(new Point(x + belly + b * 0.62, foot - h * 0.66), new Point(x + b * 1.12, foot - h * 0.3), new Point(x + b * 0.62, foot), true, true);
                    }
                g.Freeze();
                var fade = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, foot), EndPoint = new Point(0, foot - s * 0.5) };
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb), 0.1));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * C(on * rise)), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb), 1));
                fade.Freeze();
                dc.DrawGeometry(fade, null, g);
            }
            int sparks = 6 + (int)(w.Width / s);
            for (int i = 0; i < sparks; i++) // flying sparks
            {
                double p = (Rnd(e.Seed, i, 0) + t * (0.55 + 0.4 * Rnd(e.Seed, i, 1))) % 1, x = cx + ((i * 0.618 + 0.2) % 1 - 0.5) * (w.Width + s * 0.3) + Math.Sin(p * 7 + i * 2) * s * 0.16, y = w.Y - s * (0.1 + 1.55 * p);
                double seen = on * rise * Soft(p / 0.15) * Soft((1 - p) / 0.5), r = s * (0.022 + 0.026 * Rnd(e.Seed, i, 2)) * (1 - 0.5 * p);
                dc.DrawEllipse(Flat(Mix(Hue, 0xFFE090, 0.6), seen), null, new Point(x, y), r, r);
            }
        }

        // King: a five-pointed crown with beams of light behind it comes down and settles on the word.
        static readonly Geometry CrownBody = Poly(-0.56, 0, -0.7, -0.46, -0.5, -0.22, -0.37, -0.62, -0.19, -0.25, 0, -0.76, 0.19, -0.25, 0.37, -0.62, 0.5, -0.22, 0.7, -0.46, 0.56, 0),
            CrownBack = Poly(-0.52, 0, -0.55, -0.5, -0.36, -0.3, -0.19, -0.6, 0, -0.3, 0.19, -0.6, 0.36, -0.3, 0.55, -0.5, 0.52, 0);

        static void King(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double land = Bounce(C(t / 0.42)), lit = Soft((t - 0.25) / 0.35), y = w.Y + s * 0.12 - (1 - land) * s * 1.5, a = on * Soft(t / 0.12), eye = y - s * 0.4;
            Glow(dc, cx, eye, s * 1.7, s * 1.4, a * (0.2 + 0.24 * lit));
            int ray = Mix(Hue, 0xFFFFFF, 0.35);
            var beam = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(cx, eye), GradientOrigin = new Point(cx, eye), RadiusX = s * 1.75, RadiusY = s * 1.75 };
            beam.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(120 * C(a * lit)), (byte)(ray >> 16), (byte)(ray >> 8), (byte)ray), 0.3));
            beam.GradientStops.Add(new GradientStop(Color.FromArgb(0, (byte)(ray >> 16), (byte)(ray >> 8), (byte)ray), 1));
            beam.Freeze();
            for (int k = 0; k < 12; k++)
            {
                double q = k * Math.PI / 6 + t * 0.22, half = k % 2 == 0 ? 0.1 : 0.055, far = s * 1.75;
                dc.DrawGeometry(beam, null, Poly(cx, eye, cx + Math.Cos(q - half) * far, eye + Math.Sin(q - half) * far, cx + Math.Cos(q + half) * far, eye + Math.Sin(q + half) * far));
            }
            At(dc, cx, y, s * 1.08, (1 - land) * 14, 1, () =>
            {
                int pale = Mix(Hue, 0xFFFFFF, 0.55);
                dc.DrawGeometry(Flat(Deep(0.42), a), null, CrownBack);
                dc.DrawGeometry(Flat(Hue, a), null, CrownBody);
                double[] tips = { -0.7, -0.46, -0.37, -0.62, 0, -0.76, 0.37, -0.62, 0.7, -0.46 };
                for (int k = 0; k < tips.Length; k += 2) dc.DrawEllipse(Flat(pale, a), null, new Point(tips[k], tips[k + 1]), k == 4 ? 0.075 : 0.058, k == 4 ? 0.075 : 0.058);
                dc.DrawRoundedRectangle(Flat(pale, a), null, new Rect(-0.6, -0.1, 1.2, 0.17), 0.05, 0.05);
                dc.DrawGeometry(Flat(Deep(0.5), a), null, Poly(0, -0.085, 0.085, -0.015, 0, 0.055, -0.085, -0.015));
                foreach (int side in new[] { -1, 1 }) { dc.DrawEllipse(Flat(Deep(0.5), a), null, new Point(side * 0.25, -0.015), 0.042, 0.042); dc.DrawEllipse(Flat(Deep(0.5), a), null, new Point(side * 0.45, -0.015), 0.032, 0.032); }
                dc.DrawGeometry(Flat(pale, a * 0.75), null, Poly(0, -0.56, 0.075, -0.4, 0, -0.24, -0.075, -0.4));
            });
            for (int k = 0; k < 3; k++) // a glint that flashes from jewel to jewel
            {
                double p = (t - 0.4 - k * 0.27) % 1.1 / 0.45;
                if (t > 0.4 + k * 0.27 && p < 1) Glint(dc, cx + s * new[] { 0, -0.4, 0.4 }[k], y - s * new[] { 0.82, 0.66, 0.66 }[k], s * 0.3 * Math.Sin(p * Math.PI), on * Math.Sin(p * Math.PI));
            }
        }

        // Candlestick: three arms; the candles light up in turn and each flame flickers on its own.
        static readonly Geometry CandleArms = Path(false, -0.5, -0.62, -0.5, -0.3, -0.12, -0.34, 0, -0.3, 0.12, -0.34, 0.5, -0.3, 0.5, -0.62);

        static void Candelabra(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double y = w.Y + s * 0.1, a = on * Soft(t / 0.16), size = s * (0.82 + 0.18 * Soft(t / 0.3));
            int metal = Deep(0.22), wax = Mix(Hue, 0xFFFFFF, 0.82);
            for (int i = 0; i < 3; i++)
            {
                double fire = Soft((t - 0.1 - 0.13 * i) / 0.2);
                Glow(dc, cx + (i - 1) * 0.5 * size, y - size * (i == 1 ? 1.32 : 1.12), s * 0.95, s * 0.95, a * fire * (0.36 + 0.04 * Math.Sin(t * 9 + i * 2)));
            }
            At(dc, cx, y, size, 0, 1, () =>
            {
                dc.DrawGeometry(null, Round(metal, a, 0.06), CandleArms);
                dc.DrawLine(Round(metal, a, 0.075), new Point(0, -0.8), new Point(0, -0.06));
                foreach (double k in new[] { -0.52, -0.3, -0.16 }) dc.DrawEllipse(Flat(Hue, a), null, new Point(0, k), 0.07, 0.05);
                dc.DrawGeometry(Flat(metal, a), null, Poly(-0.31, 0.03, -0.27, -0.045, -0.07, -0.075, -0.045, -0.14, 0.045, -0.14, 0.07, -0.075, 0.27, -0.045, 0.31, 0.03));
                for (int i = 0; i < 3; i++)
                {
                    double x = (i - 1) * 0.5, foot = i == 1 ? -0.8 : -0.62, high = i == 1 ? 0.34 : 0.32;
                    dc.DrawRoundedRectangle(Flat(wax, a), null, new Rect(x - 0.062, foot - high, 0.124, high), 0.025, 0.025);
                    dc.DrawGeometry(Flat(Hue, a), null, Path(true, x - 0.14, foot - 0.03, x - 0.1, foot + 0.07, x + 0.1, foot + 0.07, x + 0.14, foot - 0.03));
                    double fire = Soft((t - 0.1 - 0.13 * i) / 0.2), h = 0.27 * fire * (1 + 0.1 * Math.Sin(t * 13 + i * 2) + 0.06 * Math.Sin(t * 21 + i)), lean = 0.035 * Math.Sin(t * 5.5 + i * 1.4) + 0.015 * Math.Sin(t * 12 + i);
                    if (fire <= 0.02) continue;
                    double wick = foot - high - 0.015;
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFF7A20, 0.4), a), null, Path(true, x, wick, x - 0.1, wick - h * 0.12, x - 0.08, wick - h * 0.5, x + lean, wick - h, x + 0.08, wick - h * 0.5, x + 0.1, wick - h * 0.12, x, wick));
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.75), a), null, Path(true, x, wick, x - 0.05, wick - h * 0.1, x - 0.04, wick - h * 0.35, x + lean * 0.6, wick - h * 0.62, x + 0.04, wick - h * 0.35, x + 0.05, wick - h * 0.1, x, wick));
                }
            });
        }

        // Sultan: a turban with a plume; the feather sways and the jewel sparkles.
        static readonly Geometry TurbanBody = Path(true, -0.44, -0.04, -0.8, -0.16, -0.78, -0.56, -0.4, -0.66, -0.26, -0.86, 0.26, -0.86, 0.4, -0.66, 0.78, -0.56, 0.8, -0.16, 0.44, -0.04, 0.2, 0.02, -0.2, 0.02, -0.44, -0.04),
            TurbanCap = Path(true, -0.3, -0.6, -0.26, -0.98, -0.12, -1.02, 0, -1.02, 0.12, -1.02, 0.26, -0.98, 0.3, -0.6),
            Plume = Path(true, 0, 0, -0.16, -0.14, -0.2, -0.42, -0.02, -0.72, 0.06, -0.84, 0.2, -0.84, 0.24, -0.74, 0.16, -0.76, 0.12, -0.7, 0.14, -0.6, 0.18, -0.36, 0.12, -0.12, 0, 0);

        static void Turban(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double land = Bounce(C(t / 0.42)), y = w.Y + s * 0.16 - (1 - land) * s * 1.1, a = on * Soft(t / 0.12);
            Glow(dc, cx, y - s * 0.5, s * 1.8, s * 1.3, a * 0.36);
            At(dc, cx, y, s * 0.98, (1 - land) * -10, 1, () =>
            {
                int cloth = Mix(Hue, 0xFFFFFF, 0.86), fold = Mix(Hue, 0xFFFFFF, 0.42);
                dc.DrawGeometry(Flat(Deep(0.3), a), null, TurbanCap);
                dc.DrawGeometry(Flat(cloth, a), null, TurbanBody);
                foreach (int side in new[] { -1, 1 }) // the folds of the turban meet at the jewel in the middle
                {
                    dc.DrawGeometry(null, Round(fold, a, 0.035), Path(false, 0, -0.36, side * 0.2, -0.56, side * 0.44, -0.58, side * 0.6, -0.5));
                    dc.DrawGeometry(null, Round(fold, a, 0.035), Path(false, 0, -0.32, side * 0.26, -0.42, side * 0.52, -0.38, side * 0.7, -0.3));
                    dc.DrawGeometry(null, Round(fold, a, 0.035), Path(false, 0, -0.28, side * 0.2, -0.22, side * 0.42, -0.16, side * 0.6, -0.15));
                }
                At(dc, 0, -0.42, 0.92, 5 + Math.Sin(t * 2.4) * 5, 1, () =>
                {
                    dc.DrawGeometry(Flat(Hue, a), null, Plume);
                    dc.DrawGeometry(null, Round(Mix(Hue, 0xFFFFFF, 0.6), a, 0.03), Path(false, 0, -0.04, -0.02, -0.3, 0, -0.5, 0.12, -0.72));
                });
                dc.DrawGeometry(Flat(Hue, a), null, Path(true, 0, -0.56, -0.2, -0.42, -0.18, -0.2, 0, -0.14, 0.18, -0.2, 0.2, -0.42, 0, -0.56));
                dc.DrawGeometry(Flat(Deep(0.5), a), null, Path(true, 0, -0.45, -0.1, -0.36, -0.1, -0.24, 0, -0.21, 0.1, -0.24, 0.1, -0.36, 0, -0.45));
            });
            double p = (t - 0.35) % 1.2 / 0.5;
            if (t > 0.35 && p < 1) Glint(dc, cx + s * 0.04, y - s * 0.36, s * 0.42 * Math.Sin(p * Math.PI), on * Math.Sin(p * Math.PI));
        }

        // ---- Flowers: petals in one color, stem and leaves in green ----

        static readonly Geometry
            RoundPetal = Path(true, 0, 0, -0.32, -0.25, -0.55, -1, 0, -1, 0.55, -1, 0.32, -0.25, 0, 0),
            PointPetal = Path(true, 0, 0, -0.42, -0.35, -0.34, -0.7, 0, -1, 0.34, -0.7, 0.42, -0.35, 0, 0),
            TulipSide = Path(true, 0, 0.04, -0.4, 0.04, -0.46, -0.42, -0.33, -0.84, -0.18, -0.68, 0, -0.45, 0, 0.04),
            TulipFront = Path(true, 0, 0.04, -0.33, 0, -0.32, -0.45, 0, -0.74, 0.32, -0.45, 0.33, 0, 0, 0.04);

        static void Whorl(DrawingContext dc, Geometry petal, int n, double len, double wide, double turn, int rgb, double a, double open)
        {
            for (int i = 0; i < n; i++)
            {
                double o = Soft(open * 1.35 - 0.35 * i / n);
                At(dc, 0, 0, len * (0.45 + 0.55 * o), i * 360.0 / n * (0.75 + 0.25 * o) + turn, wide, () => dc.DrawGeometry(Flat(rgb, a), null, petal));
            }
        }

        // A rose seen from the side: petals wrapped around a coiled heart, the outer ones curling away as it opens. It sits on the tip of its stem.
        static void RoseHead(DrawingContext dc, double open, double a)
        {
            int dark = Deep(0.42), low = Deep(0.24), light = Mix(Hue, 0xFFFFFF, 0.28), green = Mix(0x3F9A5C, Hue, 0.06);
            Pen line = Round(Deep(0.55), a, 0.026), lip = Round(light, a, 0.045);
            double slim = 0.62 + 0.38 * open;
            dc.PushTransform(new MatrixTransform(slim, 0, 0, 1, 0, -0.42));
            foreach (int side in new[] { -1, 1 }) // outer petals behind, bent outward
            {
                dc.PushTransform(new RotateTransform(side * (-26 + 26 * open), 0, 0.45));
                dc.PushTransform(new ScaleTransform(side, 1));
                dc.DrawGeometry(Flat(low, a), line, Path(true, 0, 0.48, 0.36, 0.5, 0.72, 0.2, 0.68, -0.12, 0.62, -0.24, 0.44, -0.2, 0.32, -0.06, 0.16, 0.12, 0.06, 0.3, 0, 0.48));
                dc.DrawGeometry(null, lip, Curve(0.64, -0.12, 0.58, -0.17, 0.46, -0.14, 0.37, -0.05));
                dc.Pop(); dc.Pop();
            }
            foreach (int side in new[] { -1, 1 }) // tall petals at the back of the cup
                dc.DrawGeometry(Flat(low, a), line, Path(true, side * -0.08, 0.3, side * 0.02, -0.1, side * -0.02, -0.5, side * 0.2, -0.56, side * 0.42, -0.58, side * 0.52, -0.3, side * 0.42, 0.1, side * 0.3, 0.3, side * 0.1, 0.34, side * -0.08, 0.3));
            dc.DrawEllipse(Flat(dark, a), null, new Point(0, -0.28), 0.36, 0.2);
            dc.DrawGeometry(Flat(Hue, a), line, Path(true, -0.27, -0.2, -0.3, -0.42, -0.14, -0.54, 0.02, -0.53, 0.2, -0.52, 0.3, -0.38, 0.26, -0.18, 0.12, -0.04, -0.14, -0.04, -0.27, -0.2)); // the heart
            dc.DrawGeometry(null, Round(dark, a, 0.036), Path(false, 0.02, -0.33, -0.06, -0.38, -0.1, -0.28, -0.01, -0.26, 0.12, -0.24, 0.15, -0.42, 0, -0.44, -0.2, -0.46, -0.24, -0.24, -0.08, -0.17, 0.1, -0.11, 0.24, -0.2, 0.26, -0.32));
            dc.DrawGeometry(null, Round(light, a, 0.03), Curve(-0.17, -0.42, -0.1, -0.5, 0.06, -0.51, 0.14, -0.45));
            dc.DrawGeometry(Flat(Hue, a), line, Path(true, 0.47, -0.27, 0.56, 0.08, 0.4, 0.47, 0, 0.49, -0.16, 0.36, -0.16, 0.12, -0.02, -0.01, 0.12, -0.14, 0.32, -0.12, 0.47, -0.27)); // front petals, one over the other
            dc.DrawGeometry(null, lip, Curve(0.43, -0.2, 0.32, -0.09, 0.14, -0.1, 0.02, 0.02));
            dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.08), a), line, Path(true, -0.47, -0.27, -0.58, 0.08, -0.42, 0.48, 0, 0.49, 0.22, 0.38, 0.26, 0.2, 0.17, 0.09, 0.06, -0.08, -0.3, -0.06, -0.47, -0.27));
            dc.DrawGeometry(null, lip, Curve(-0.43, -0.19, -0.3, -0.03, 0.02, -0.03, 0.13, 0.11));
            dc.DrawGeometry(null, Round(low, a, 0.028), Curve(-0.34, 0.12, -0.32, 0.26, -0.22, 0.36, -0.1, 0.41));
            foreach (int k in new[] { -1, 1, 0 }) // sepals
                At(dc, 0, 0.45, 0.34, k * (62 - 14 * open), 1, () => dc.DrawGeometry(Flat(green, a), Round(Mix(green, 0x0C1018, 0.45), a, 0.06), Path(true, -0.16, 0, -0.2, 0.2, -0.06, 0.38, 0, 0.62, 0.06, 0.38, 0.2, 0.2, 0.16, 0, 0.1, -0.1, -0.1, -0.1, -0.16, 0)));
            dc.Pop();
        }

        static void Bloom(DrawingContext dc, string kind, double open, double t, double a)
        {
            switch (kind)
            {
                case "rose":
                    RoseHead(dc, open, a);
                    break;
                case "poppy":
                    Whorl(dc, RoundPetal, 2, 0.58, 1.85, 90, Deep(0.24), a, open);
                    Whorl(dc, RoundPetal, 2, 0.56, 1.8, 0, Hue, a, open);
                    for (int i = 0; i < 12; i++) { double q = i * Math.PI / 6; dc.DrawEllipse(Flat(Deep(0.8), a * open), null, new Point(Math.Cos(q) * 0.21, Math.Sin(q) * 0.21), 0.026, 0.026); }
                    dc.DrawEllipse(Flat(Deep(0.8), a), null, new Point(), 0.125, 0.125);
                    break;
                case "daisy":
                    Whorl(dc, RoundPetal, 13, 0.56, 0.44, 0, Mix(Hue, 0xFFFFFF, 0.88), a, open);
                    dc.DrawEllipse(Flat(Hue, a), null, new Point(), 0.17, 0.17);
                    break;
                case "sunflower":
                    Whorl(dc, PointPetal, 14, 0.64, 0.6, 0, Deep(0.2), a, open);
                    Whorl(dc, PointPetal, 14, 0.57, 0.6, 12.9, Hue, a, open);
                    dc.DrawEllipse(Flat(Deep(0.68), a), null, new Point(), 0.27, 0.27);
                    for (int i = 0; i < 16; i++) { double q = i * 2.4, r = 0.055 * Math.Sqrt(i); dc.DrawEllipse(Flat(Deep(0.4), a), null, new Point(Math.Cos(q) * r, Math.Sin(q) * r), 0.018, 0.018); }
                    break;
                case "tulip":
                    double lid = 1 + 0.16 * open;
                    At(dc, 0, 0.3, 1, 0, 0.82, () => dc.DrawGeometry(Flat(Deep(0.3), a), null, TulipFront));
                    foreach (int side in new[] { -1, 1 }) At(dc, 0, 0.3, 1, side * (7 * open - 4), side * -lid, () => dc.DrawGeometry(Flat(Hue, a), null, TulipSide));
                    At(dc, 0, 0.3, 0.86, 0, 1, () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.26), a), null, TulipFront));
                    break;
                case "dandelion":
                    for (int i = 0; i < 30; i++)
                    {
                        double q = i * 2.399, r = (i % 3 == 0 ? 0.36 : 0.54) * (0.4 + 0.6 * open), x = Math.Cos(q) * r, y = Math.Sin(q) * r, l = Math.Sqrt(x * x + y * y);
                        dc.DrawLine(Round(Hue, a * 0.55, 0.014), new Point(), new Point(x, y));
                        for (int k = -1; k <= 1; k++) { double z = q + k * 0.6; dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.6), a * 0.9, 0.018), new Point(x, y), new Point(x + Math.Cos(z) * 0.09, y + Math.Sin(z) * 0.09)); }
                    }
                    dc.DrawEllipse(Flat(Deep(0.4), a), null, new Point(), 0.085, 0.085);
                    break;
            }
        }

        static void Flowers(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            int green = Mix(0x62BC7C, Hue, 0.1);
            double gap = Math.Max(s * 0.8, Math.Min(w.Width * 0.36, s * 1.5));
            Glow(dc, cx, w.Y - s * 0.4, gap + s * 1.2, s * 1.2, on * 0.3);
            foreach (int i in new[] { -1, 1, 0 }) // small ones on the sides, a big one in the middle
            {
                double late = i == 0 ? 0 : 0.13 + 0.03 * i, grow = Soft((t - late) / 0.42), open = Soft((t - late - 0.1) / 0.5), seen = on * Soft((t - late) / 0.15);
                if (grow <= 0) continue;
                double size = i == 0 ? 1 : 0.7, sway = (Math.Sin(t * 1.9 + i * 0.6) * 0.085 + Math.Sin(t * 3.1 + i * 1.7) * 0.03) * grow, h = s * (i == 0 ? 1.12 : 0.78) * grow, x = cx + i * gap, y = w.Y + s * 0.34;
                Point tip = new Point(x + s * (i * 0.12 + sway), y - h), bend = new Point(x - s * 0.1 * (i == 0 ? 1 : i), y - h * 0.5);
                var stem = new StreamGeometry();
                using (var c = stem.Open()) { c.BeginFigure(new Point(x, y), false, false); c.QuadraticBezierTo(bend, tip, true, true); }
                stem.Freeze();
                dc.DrawGeometry(null, Round(green, seen, s * 0.055 * size), stem);
                bool rose = e.Kind == "rose";
                if (rose)
                    for (int k = 0; k < 3; k++) // thorns, left and right by turns
                    {
                        double q = 0.16 + 0.2 * k, r = 1 - q, px = r * r * x + 2 * q * r * bend.X + q * q * tip.X, py = r * r * y + 2 * q * r * bend.Y + q * q * tip.Y, way = k % 2 == 0 ? 1 : -1, z = s * 0.075 * size * grow;
                        dc.DrawGeometry(Flat(green, seen), null, Poly(px, py - z * 0.7, px + way * z * 1.5, py - z * 0.75, px, py + z * 0.7));
                    }
                int hand = i == 0 ? -1 : i;
                if (rose) At(dc, x - s * 0.03 * (i == 0 ? 1 : i), y - h * 0.3, s * 0.34 * size * open, -hand * Math.Sin(t * 1.8 + i + 1) * 4, -hand, () => dc.DrawGeometry(Flat(green, seen), null, Leaf)); // a second leaf on the other side
                At(dc, x - s * 0.045 * (i == 0 ? 1 : i), y - h * 0.42, s * 0.42 * size * open, hand * Math.Sin(t * 1.8 + i) * 4, hand, () => dc.DrawGeometry(Flat(green, seen), null, Leaf));
                At(dc, tip.X, tip.Y, s * 0.92 * size * (0.35 + 0.65 * open), i * 10 + sway * 110, 1, () => Bloom(dc, e.Kind, open, t, seen));
            }
            if (e.Kind != "dandelion")
            {
                for (int i = 0; i < 7; i++) // a few petals carried off by the breeze
                {
                    double p = (t - 0.5 - 0.13 * i) / 1.2;
                    if (p <= 0 || p >= 1) continue;
                    double from = (i % 3 - 1) * gap, x = cx + from + s * (i % 3 == 1 ? 0.44 : 0.32) + s * p * (1.0 + 0.9 * Rnd(e.Seed, i, 0)), y = w.Y - s * (i % 3 == 1 ? 0.75 : 0.42) + s * (0.95 * p * p - 0.25 * p) + Math.Sin(p * 7 + i) * s * 0.09;
                    At(dc, x, y, s * (0.15 + 0.06 * Rnd(e.Seed, i, 1)), p * 260 + i * 70, 0.45 + 0.55 * Math.Abs(Math.Cos(p * 6 + i)), () => dc.DrawGeometry(Flat(e.Kind == "daisy" ? 0xFFFFFF : Mix(Hue, 0xFFFFFF, i % 2 * 0.3), on * Math.Sin(p * Math.PI)), null, Petal));
                }
                return;
            }
            for (int i = 0; i < 12; i++) // seeds that fly when blown
            {
                double p = (t - 0.3 - 0.08 * i) / 1.3;
                if (p <= 0 || p >= 1) continue;
                double x = cx + s * (0.25 + 2.3 * p * (0.6 + 0.6 * Rnd(e.Seed, i, 0))), y = w.Y - s * (0.75 + 0.7 * p * (Rnd(e.Seed, i, 1) - 0.25)) + Math.Sin(p * 6 + i) * s * 0.08;
                At(dc, x, y, s * 0.22, 40 + 25 * Math.Sin(p * 5 + i), 1, () =>
                {
                    double a = on * Math.Sin(p * Math.PI);
                    dc.DrawLine(Round(Hue, a, 0.07), new Point(0, 0.5), new Point(0, 0));
                    for (int k = -2; k <= 2; k++) dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.6), a, 0.06), new Point(), new Point(Math.Sin(k * 0.45) * 0.42, -Math.Cos(k * 0.45) * 0.42));
                });
            }
        }

        // Water lily: floats on the water with its leaf; ripples spread as it opens.
        static void Lotus(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double open = Soft(t / 0.55), y = w.Y + s * (0.08 + 0.03 * Math.Sin(t * 2)), size = s * 0.98 * (0.5 + 0.5 * open), a = on * Soft(t / 0.15);
            Glow(dc, cx, y - s * 0.35, s * 1.9, s * 1.1, a * 0.34);
            for (int i = 0; i < 3; i++)
            {
                double p = (t * 0.45 + i / 3.0) % 1, r = s * (0.7 + 1.1 * p);
                dc.DrawEllipse(null, Round(Hue, a * Soft(p / 0.2) * (1 - p) * 0.7, s * 0.03), new Point(cx, y), r, r * 0.16);
            }
            dc.DrawEllipse(Flat(Mix(0x4E9C68, Hue, 0.08), a), null, new Point(cx, y), size * 0.92, size * 0.13);
            At(dc, cx, y, size, Math.Sin(t * 1.4) * 2, 1, () =>
            {
                double fan = 0.3 + 0.7 * open;
                foreach (int q in new[] { -58, 58, -30, 30, 0 }) At(dc, 0, 0, 0.9, q * fan, 0.62, () => dc.DrawGeometry(Flat(Deep(0.3), a), null, PointPetal));
                foreach (int q in new[] { -76, 76, -45, 45, -15, 15 }) At(dc, 0, 0, 0.8, q * fan, 0.6, () => dc.DrawGeometry(Flat(Hue, a), null, PointPetal));
                foreach (int q in new[] { -62, 62, -31, 31, 0 }) At(dc, 0, 0, 0.58, q * fan, 0.66, () => dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.5), a), null, PointPetal));
            });
        }

        static readonly Geometry FlaskShape = Path(true, -0.11, -0.5, -0.11, -0.35, -0.11, -0.25, -0.11, -0.16, -0.2, 0.06, -0.3, 0.22, -0.38, 0.36, -0.42, 0.45, -0.36, 0.5, -0.27, 0.5, -0.1, 0.5, 0.1, 0.5, 0.27, 0.5, 0.36, 0.5, 0.42, 0.45, 0.38, 0.36, 0.3, 0.22, 0.2, 0.06, 0.11, -0.16, 0.11, -0.25, 0.11, -0.35, 0.11, -0.5);

        // Chemistry: a flask of foaming, sloshing liquid; bubbles spill from its mouth.
        // Tension of the chains: pulls, lets go a little, pulls again.
        static double Tug(double t) { double p = t / 0.7 % 1; return Soft(t / 0.25) * (0.35 + 0.65 * Soft(p / 0.25) * Soft((1 - p) / 0.45)); }

        // Kill: a dagger plunges into the word from above; its handle quivers and settles.
        static void Dagger(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            const double Fall = 0.2;
            double p = C(t / Fall), after = Math.Max(0, t - Fall), tip = w.Y + s * 0.66, y = tip - (1 - p * p * p) * s * 1.7, struck = Math.Exp(-after * 6);
            double turn = 14 + (t > Fall ? Math.Sin(after * 34) * 9 * Math.Exp(-after * 5) : 0);
            int steel = Mix(Hue, 0xEEF2F8, 0.86), shade = Mix(Hue, 0x8C94A4, 0.8);
            Glow(dc, cx, w.Y, s * 1.6, s * 1.2, on * (0.28 + 0.3 * (t > Fall ? struck : 0)));
            if (p < 1) dc.DrawLine(Round(steel, on * 0.35 * p, s * 0.05), new Point(cx + s * 0.36, y - s * 2.1), new Point(cx + s * 0.2, y - s * 1.3)); // trace of its speed
            At(dc, cx, y, s * 1.45, turn, 1, () => // tip at the origin, handle on top
            {
                dc.DrawGeometry(Flat(steel, on), null, Poly(0, 0, -0.075, -0.16, -0.075, -0.62, 0, -0.62));
                dc.DrawGeometry(Flat(shade, on), null, Poly(0, 0, 0.075, -0.16, 0.075, -0.62, 0, -0.62));
                dc.DrawRoundedRectangle(Flat(Deep(0.25), on), null, new Rect(-0.2, -0.69, 0.4, 0.075), 0.035, 0.035);
                dc.DrawRoundedRectangle(Flat(Deep(0.55), on), null, new Rect(-0.052, -0.96, 0.104, 0.28), 0.03, 0.03);
                for (int i = 0; i < 3; i++) dc.DrawLine(Round(Deep(0.25), on, 0.022), new Point(-0.045, -0.88 + i * 0.07), new Point(0.045, -0.9 + i * 0.07));
                dc.DrawEllipse(Flat(Hue, on), null, new Point(0, -0.99), 0.062, 0.062);
            });
            if (after <= 0) return;
            for (int i = 0; i < 8; i++) // lines thrown off by the impact
            {
                double q = C(after / 0.35), a = Math.PI * (1.08 + 0.84 * (i + 0.5) / 8), near = s * (0.25 + 0.75 * Ease(q)), far = near + s * 0.28 * (1 - q);
                if (q < 1) dc.DrawLine(Round(i % 2 == 0 ? Hue : steel, on * (1 - q), s * 0.045 * (1 - q * 0.5)), new Point(cx + Math.Cos(a) * near, tip + Math.Sin(a) * near * 0.7), new Point(cx + Math.Cos(a) * far, tip + Math.Sin(a) * far * 0.7));
            }
            for (int side = -1; side <= 1; side += 2) // crack spreading from where it struck
            {
                double x = cx, z = tip, grow = Ease(C(after / 0.16));
                for (int k = 0; k < 3; k++)
                {
                    double x1 = x + side * s * (0.12 + 0.1 * Rnd(e.Seed, k, side + 1)) * grow, z1 = z + s * (0.1 + 0.08 * Rnd(e.Seed, k, side + 4)) * (k == 1 ? -0.4 : 1) * grow;
                    dc.DrawLine(Round(Deep(0.6), on * 0.9, s * (0.04 - 0.01 * k)), new Point(x, z), new Point(x1, z1));
                    x = x1; z = z1;
                }
            }
        }

        // Torture: the word is clamped at both ends; rusty chains tighten and slacken.
        static void Chains(DrawingContext dc, Rect w, double cy, double s, double t, double on)
        {
            double pull = Tug(t), come = Soft(t / 0.3);
            Glow(dc, w.X + w.Width / 2, cy, w.Width / 2 + s * 1.1, s * 1.1, on * (0.16 + 0.16 * pull));
            Pen clamp = Round(Deep(0.45), on * come, s * 0.13), edge = Round(Deep(0.12), on * come, s * 0.03);
            foreach (int side in new[] { -1, 1 })
            {
                double x0 = (side < 0 ? w.X : w.Right) + side * s * (0.2 + 0.05 * pull + 0.5 * (1 - come));
                foreach (int up in new[] { -1, 1 })
                {
                    double y0 = cy + up * s * 0.46, x1 = x0 + side * s * 1.75, y1 = y0 + up * s * 0.6, length = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
                    double sag = s * 0.2 * (1 - pull), slide = (1 - come) * 2.2 - pull * 0.35; // the links slide outward while pulling
                    int n = (int)(length / (s * 0.19));
                    for (int i = 0; i <= n; i++)
                    {
                        double u = (i + 1 - slide + Math.Floor(slide)) / n;
                        if (u > 1) continue;
                        double hang = Math.Sin(Math.PI * u) * sag, x = x0 + (x1 - x0) * u, y = y0 + (y1 - y0) * u + hang, angle = Math.Atan2(y1 - y0 + Math.PI * Math.Cos(Math.PI * u) * sag, x1 - x0) * 180 / Math.PI;
                        double seen = Soft((1 - u) / 0.45) * Soft(u / 0.12) * come; // fades into the dark with distance
                        dc.PushTransform(new MatrixTransform(Turned(angle, x, y)));
                        if ((i + (int)Math.Floor(slide)) % 2 == 0) dc.DrawEllipse(null, Round(Hue, on * seen, s * 0.052), new Point(), s * 0.135, s * 0.078);
                        else dc.DrawLine(Round(Deep(0.35), on * seen, s * 0.07), new Point(-s * 0.1, 0), new Point(s * 0.1, 0));
                        dc.Pop();
                    }
                }
                // Clamp: an iron bracket gripping the end of the word from above and below.
                double hook = x0 - side * s * 0.2;
                foreach (Pen pen in new[] { clamp, edge })
                {
                    double shift = pen == edge ? -s * 0.03 : 0;
                    dc.DrawLine(pen, new Point(x0 + shift, cy - s * 0.52), new Point(x0 + shift, cy + s * 0.52));
                    foreach (int up in new[] { -1, 1 }) dc.DrawLine(pen, new Point(x0, cy + up * s * 0.52 + shift), new Point(hook, cy + up * s * 0.52 + shift));
                }
                foreach (int up in new[] { -1, 1 }) dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.45), on * come), null, new Point(x0, cy + up * s * 0.3), s * 0.035, s * 0.035); // rivet
                if (pull > 0.8) Glint(dc, x0 + side * s * 0.04, cy - s * 0.52, s * 0.2 * (pull - 0.8) * 5, on * (pull - 0.8) * 5);
            }
        }

        static Matrix Turned(double degrees, double x, double y) { var m = new Matrix(); m.Rotate(degrees); m.Translate(x, y); return m; }

        static readonly Geometry SkullTop = MakeSkull(), SkullJaw = MakeJaw();
        static Geometry Cut(Geometry from, Geometry part) { return Geometry.Combine(from, part, GeometryCombineMode.Exclude, null, 0.002, ToleranceType.Absolute); }
        static Geometry MakeSkull()
        {
            Geometry g = Geometry.Combine(new EllipseGeometry(new Point(0, -0.14), 0.43, 0.38), new RectangleGeometry(new Rect(-0.25, 0.02, 0.5, 0.26), 0.07, 0.07), GeometryCombineMode.Union, null, 0.002, ToleranceType.Absolute);
            foreach (int side in new[] { -1, 1 }) g = Cut(g, new EllipseGeometry(new Point(side * 0.175, -0.07), 0.12, 0.115, new RotateTransform(side * -14, side * 0.175, -0.07)));
            g = Cut(g, Poly(0, 0.04, -0.055, 0.14, 0.055, 0.14));
            foreach (double x in new[] { -0.12, 0, 0.12 }) g = Cut(g, new RectangleGeometry(new Rect(x - 0.012, 0.2, 0.024, 0.1)));
            g.Freeze();
            return g;
        }
        static Geometry MakeJaw()
        {
            Geometry g = new RectangleGeometry(new Rect(-0.2, 0.31, 0.4, 0.16), 0.07, 0.07);
            foreach (double x in new[] { -0.1, 0, 0.1 }) g = Cut(g, new RectangleGeometry(new Rect(x - 0.012, 0.29, 0.024, 0.08)));
            g.Freeze();
            return g;
        }

        // Zombie: a rotten head lolls behind the word, groaning, while hands claw their way out of the ground on both sides.
        static void Zombie(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            int skin = Mix(Hue, 0xC8D8A8, 0.3), rot = Mix(Hue, 0x1E2C16, 0.62), dark = 0x18200F, soil = Mix(Hue, 0x2A1C12, 0.86);
            double rise = Ease(C(t / 0.45)), loll = Math.Sin(t * 1.9) * 9 + Math.Sin(t * 5.3) * 2.5, y = w.Y + s * (0.95 - 1.1 * rise) + Math.Abs(Math.Sin(t * 1.9)) * s * 0.06;
            Glow(dc, cx, y, w.Width / 2 + s * 1.1, s * 1.4, on * 0.36);
            Emit(e, 5, 1.8, (i, p) => // mist creeping over the ground
                dc.DrawEllipse(Flat(Hue, on * Fade(p) * 0.14), null, new Point(cx + (Rnd(e.Seed, i, 0) - 0.5) * (w.Width + s * 1.6) + (p - 0.5) * s * 0.6, w.Bottom - s * (0.1 + 0.25 * p)), s * (0.4 + 0.35 * p), s * 0.16));
            At(dc, cx + Math.Sin(t * 1.9) * s * 0.1, y, s * 1.3, loll, 1, () =>
            {
                Pen edge = Round(rot, on, 0.04);
                foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Flat(skin, on), edge, new Point(side * 0.42, 0.02), 0.08, 0.12); // ears
                dc.DrawGeometry(Flat(skin, on), edge, Path(true, -0.4, 0.02, -0.42, -0.3, -0.24, -0.52, 0.02, -0.52, 0.28, -0.52, 0.42, -0.3, 0.4, 0.02, 0.39, 0.24, 0.26, 0.46, 0.02, 0.46, -0.24, 0.46, -0.38, 0.26, -0.4, 0.02));
                foreach (double h in new[] { -0.26, -0.12, 0.05, 0.2 }) dc.DrawLine(Round(rot, on, 0.05), new Point(h, -0.47), new Point(h * 1.25 + Math.Sin(t * 4 + h * 9) * 0.02, -0.62)); // the last few hairs
                dc.DrawEllipse(Flat(rot, on), null, new Point(-0.17, -0.1), 0.15, 0.16); // one eye wide open, the other half shut
                dc.DrawEllipse(Flat(0xF6F3D8, on), null, new Point(-0.17, -0.1), 0.115, 0.125);
                dc.DrawEllipse(Flat(dark, on), null, new Point(-0.17 + Math.Sin(t * 2.7) * 0.05, -0.09 + Math.Cos(t * 2.1) * 0.03), 0.035, 0.035);
                dc.DrawEllipse(Flat(rot, on), null, new Point(0.18, -0.07), 0.12, 0.09);
                dc.DrawEllipse(Flat(0xF6F3D8, on), null, new Point(0.18, -0.05), 0.08, 0.045);
                dc.DrawEllipse(Flat(dark, on), null, new Point(0.18 + Math.Sin(t * 2.2 + 1) * 0.03, -0.045), 0.028, 0.028);
                Pen thread = Round(dark, on * 0.85, 0.025); // a stitched scar on the forehead
                dc.DrawLine(thread, new Point(0.06, -0.38), new Point(0.3, -0.27));
                for (int k = 0; k < 3; k++) dc.DrawLine(thread, new Point(0.11 + k * 0.07, -0.41 + k * 0.032), new Point(0.09 + k * 0.07, -0.31 + k * 0.032));
                double gape = 0.07 + 0.07 * (0.5 + 0.5 * Math.Sin(t * 3.1)); // the jaw drops with every groan
                dc.DrawRoundedRectangle(Flat(dark, on), null, new Rect(-0.2, 0.15, 0.4, gape + 0.05), 0.06, 0.06);
                dc.DrawRectangle(Flat(0xE4E0B8, on), null, new Rect(-0.12, 0.15, 0.07, 0.055));
                dc.DrawRectangle(Flat(0xE4E0B8, on), null, new Rect(0.05, 0.15, 0.06, 0.045));
                dc.DrawRectangle(Flat(0xE4E0B8, on), null, new Rect(-0.03, 0.15 + gape, 0.065, 0.05));
            });
            double ground = w.Bottom + s * 0.12;
            foreach (int side in new[] { -1, 1 })
            {
                double up = Bounce(C((t - (side < 0 ? 0.08 : 0.22)) / 0.45)), x = cx + side * (w.Width / 2 + s * 0.6), reach = Math.Sin(t * 2.6 + side) * 7, claw = 0.5 + 0.5 * Math.Sin(t * 4.4 + side * 1.3);
                dc.PushClip(new RectangleGeometry(new Rect(x - s * 1.2, ground - s * 2.4, s * 2.4, s * 2.4)));
                At(dc, x, ground + s * 1.15 * (1 - up), s, -side * 10 + reach, side, () =>
                {
                    dc.DrawGeometry(null, Round(rot, on, 0.25), Path(false, 0, 0.1, 0.02, -0.2, 0.05, -0.4, 0, -0.62)); // the outline first, the arm over it
                    dc.DrawGeometry(null, Round(skin, on, 0.18), Path(false, 0, 0.1, 0.02, -0.2, 0.05, -0.4, 0, -0.62));
                    for (int pass = 0; pass < 2; pass++)
                    {
                        Pen finger = Round(pass == 0 ? rot : skin, on, pass == 0 ? 0.145 : 0.08);
                        for (int f = 0; f < 4; f++)
                        {
                            double lean = (f - 1.5) * 0.3, px = lean * 0.36, l = 0.3 - 0.04 * Math.Abs(f - 1.5), bend = (0.09 + 0.12 * claw) * -1;
                            dc.DrawGeometry(null, finger, Path(false, px, -0.72, px + lean * 0.3, -0.72 - l * 0.6, px + lean * 0.5, -0.74 - l, px + lean * 0.5 + bend, -0.72 - l * (1.05 - 0.3 * claw)));
                        }
                        dc.DrawGeometry(null, finger, Path(false, -0.08, -0.64, -0.18, -0.68, -0.24, -0.74, -0.27, -0.83));
                        dc.DrawEllipse(Flat(pass == 0 ? rot : skin, on), null, new Point(0, -0.68), pass == 0 ? 0.205 : 0.17, pass == 0 ? 0.175 : 0.14);
                    }
                });
                dc.Pop();
                for (int k = 0; k < 5; k++) // loose soil around the arm
                    dc.DrawEllipse(Flat(k % 2 == 0 ? soil : Mix(soil, 0x000000, 0.25), on * Soft(t / 0.2)), null, new Point(x + (k - 2) * s * 0.17, ground + s * 0.02), s * 0.15, s * (0.11 - 0.02 * Math.Abs(k - 2)));
                for (int k = 0; k < 4; k++) // clods thrown up as the hand breaks through
                {
                    double p = (t - (side < 0 ? 0.08 : 0.22)) / 0.6;
                    if (p <= 0 || p >= 1) continue;
                    dc.DrawEllipse(Flat(soil, on * (1 - p * p)), null, new Point(x + (k - 1.5) * s * 0.45 * p, ground - s * (3.4 * p * (1 - p)) * (0.5 + 0.4 * Rnd(e.Seed, k, 5))), s * 0.05, s * 0.045);
                }
            }
        }

        // Robot: an old tin robot rises behind the word and talks; its shutters blink, its arms lift on both sides and snap their claws.
        static void Robot(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            Func<double, double> hold = v => { double k = Math.Floor(v); return k + Ease(C((v - k) / 0.25)); }; // moves fast, then stands still
            Func<double, double> spot = v => new[] { 0.0, -1, 0.6, 1, -0.4, 0 }[(int)Math.Max(0, v) % 6];
            double beat = hold(t * 2.2), at = Math.Floor(beat), look = spot(at) + (spot(at + 1) - spot(at)) * (beat - at);
            double rise = Ease(C(t / 0.4)), y = w.Y + s * (0.95 - 1.12 * rise);
            int tin = Mix(Hue, 0x9FB4C4, 0.62), pale = Mix(tin, 0xFFFFFF, 0.5), shade = Mix(tin, 0x1E2A38, 0.42), dark = 0x18222E, amber = 0xFFB52E;
            double talk = Math.Abs(Math.Sin(t * 9.5) * Math.Sin(t * 3.7 + 0.6)), lit = t * 2.2 % 1 < 0.5 ? 1 : 0.25;
            Glow(dc, cx, y, w.Width / 2 + s * 1.1, s * 1.4, on * 0.34);

            foreach (int side in new[] { -1, 1 }) // the arms: two rods with joints, lifted like a crane
            {
                double up = Ease(C((t - (side < 0 ? 0.05 : 0.18)) / 0.4)), wave = hold(t * 1.7 + (side < 0 ? 0 : 0.5)) % 2, nod = Math.Abs(1 - wave);
                double snap = Math.Pow(Math.Abs(Math.Sin(t * 4.6 + side)), 0.6);
                dc.PushClip(new RectangleGeometry(new Rect(cx + side * (w.Width / 2 + s * 0.62) - s * 1.3, w.Bottom - s * 2.6, s * 2.6, s * 2.65)));
                At(dc, cx + side * (w.Width / 2 + s * 0.62), w.Bottom + s * (0.05 + 1.3 * (1 - up)), s, 0, side, () =>
                {
                    Point foot = new Point(-0.1, 0.1), elbow = new Point(0.14 + 0.05 * nod, -0.42), hand = new Point(-0.04 - 0.1 * nod, -0.86 + 0.06 * nod);
                    foreach (var rod in new[] { new[] { foot, elbow }, new[] { elbow, hand } })
                    {
                        dc.DrawLine(Round(dark, on, 0.21), rod[0], rod[1]);
                        dc.DrawLine(Round(tin, on, 0.135), rod[0], rod[1]);
                        dc.DrawLine(Round(pale, on * 0.8, 0.035), new Point(rod[0].X - 0.025, rod[0].Y), new Point(rod[1].X - 0.025, rod[1].Y));
                    }
                    dc.DrawEllipse(Flat(shade, on), Round(dark, on, 0.04), elbow, 0.125, 0.125);
                    dc.DrawEllipse(Flat(pale, on), null, elbow, 0.045, 0.045);
                    dc.PushTransform(new TranslateTransform(hand.X, hand.Y));
                    foreach (int jaw in new[] { -1, 1 })
                    {
                        dc.PushTransform(new RotateTransform(jaw * (6 + 24 * snap)));
                        dc.PushTransform(new ScaleTransform(jaw, 1));
                        dc.DrawGeometry(Flat(tin, on), Round(dark, on, 0.04), Path(true, 0, 0.02, 0.2, -0.02, 0.32, -0.24, 0.05, -0.46, 0.02, -0.42, 0.02, -0.38, 0.05, -0.36, 0.16, -0.26, 0.14, -0.14, 0, -0.1, 0, -0.06, 0, -0.02, 0, 0.02));
                        dc.Pop(); dc.Pop();
                    }
                    dc.DrawEllipse(Flat(shade, on), Round(dark, on, 0.04), new Point(0, 0), 0.115, 0.115);
                    dc.DrawEllipse(Flat(pale, on), null, new Point(0, 0), 0.04, 0.04);
                    dc.Pop();
                });
                dc.Pop();
            }

            for (int k = 0; k < 2; k++) // the neck: short, so that the letters in front stay easy to read
                dc.DrawRoundedRectangle(Flat(k % 2 == 0 ? shade : tin, on), Round(dark, on, s * 0.035), new Rect(cx - s * 0.26, y + s * (0.56 + k * 0.13), s * 0.52, s * 0.13), s * 0.05, s * 0.05);

            At(dc, cx, y, s * 1.4, look * 6, 1, () =>
            {
                Pen edge = Round(dark, on, 0.035);
                double turn = look * 0.05;
                // Antenna on a dome, flashing.
                dc.DrawLine(Round(dark, on, 0.05), new Point(0, -0.46), new Point(-look * 0.06, -0.72));
                dc.DrawEllipse(Flat(0xFF5A3C, on * 0.35 * lit), null, new Point(-look * 0.06, -0.76), 0.15, 0.15);
                dc.DrawEllipse(Flat(lit > 0.5 ? 0xFF5A3C : 0x8A3428, on), edge, new Point(-look * 0.06, -0.76), 0.065, 0.065);
                dc.DrawGeometry(Flat(shade, on), edge, Path(true, -0.24, -0.38, -0.24, -0.58, 0.24, -0.58, 0.24, -0.38, 0.1, -0.38, -0.1, -0.38, -0.24, -0.38));
                foreach (int side in new[] { -1, 1 }) // big bolts for ears
                {
                    dc.DrawRoundedRectangle(Flat(shade, on), edge, new Rect(side * 0.53 - 0.06, -0.17, 0.12, 0.28), 0.03, 0.03);
                    dc.DrawRoundedRectangle(Flat(tin, on), edge, new Rect(side * 0.62 - 0.045, -0.12, 0.09, 0.18), 0.03, 0.03);
                }
                // The jaw hangs below the head and moves as it talks.
                double low = 0.05 * talk + 0.01;
                dc.DrawRoundedRectangle(Flat(dark, on), null, new Rect(-0.36, 0.05, 0.72, 0.22 + low), 0.05, 0.05);
                dc.DrawRoundedRectangle(Flat(shade, on), edge, new Rect(-0.38, 0.2 + low, 0.76, 0.2), 0.08, 0.08);
                dc.DrawRoundedRectangle(Flat(tin, on), edge, new Rect(-0.5, -0.42, 1.0, 0.57), 0.13, 0.13);
                dc.DrawRoundedRectangle(Flat(pale, on * 0.55), null, new Rect(-0.43, -0.385, 0.86, 0.07), 0.035, 0.035); // light on the metal
                for (int k = 0; k < 6; k++) // teeth of the grille, glowing with the voice
                    dc.DrawRoundedRectangle(Flat(Mix(shade, amber, 0.25 + 0.75 * talk), on), null, new Rect(-0.29 + k * 0.1 + turn * 0.5, 0.26 + low, 0.06, 0.085), 0.015, 0.015);
                foreach (int side in new[] { -1, 1 }) foreach (double ry in new[] { -0.27, 0.07 }) dc.DrawEllipse(Flat(shade, on), null, new Point(side * 0.445, ry), 0.026, 0.026); // rivets
                double shut = t % 1.5 > 1.36 ? 1 : 0;
                foreach (int side in new[] { -1, 1 }) // lens eyes with metal shutters; one is a little larger
                {
                    double x = side * 0.2 + turn, ey = -0.11, r = side < 0 ? 0.16 : 0.135;
                    dc.DrawEllipse(Flat(dark, on), null, new Point(x, ey), r + 0.035, r + 0.035);
                    dc.DrawEllipse(Flat(amber, on), null, new Point(x, ey), r, r);
                    dc.DrawEllipse(Flat(Mix(amber, 0xFFFFFF, 0.65), on), null, new Point(x + look * 0.045, ey), r * 0.62, r * 0.62);
                    dc.DrawEllipse(Flat(dark, on), null, new Point(x + look * 0.06, ey), r * 0.3, r * 0.3);
                    dc.DrawEllipse(Flat(0xFFFFFF, on), null, new Point(x + look * 0.05 - r * 0.3, ey - r * 0.35), r * 0.15, r * 0.15);
                    double lid = r * (shut > 0 ? 2 : 0.45 + 0.2 * Math.Max(0, side * look));
                    dc.PushClip(Ball(x, ey, r + 0.01, r + 0.01));
                    dc.DrawRectangle(Flat(shade, on), Round(dark, on, 0.03), new Rect(x - r * 1.3, ey - r * 1.3, r * 2.6, lid + r * 0.3));
                    dc.Pop();
                }
            });
        }
        // Paradise: two golden gates open above the clouds and light pours out from between them.
        static void Paradise(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double come = Ease(C(t / 0.3)), open = Ease(C((t - 0.15) / 0.75)), foot = w.Y + s * 0.34, tall = s * 1.5 * (0.7 + 0.3 * come), wide = s * 0.78;
            Glow(dc, cx, foot - tall * 0.5, s * (1.2 + 0.9 * open), s * (1.1 + 0.4 * open), on * (0.3 + 0.35 * open));
            Glow(dc, cx, w.Bottom - s * 0.4, w.Width / 2 + s * 0.9, s * 0.8, on * 0.25 * open);
            for (int i = 0; i < 9; i++) // rays turning slowly behind the gates
            {
                double a = (-90 + (i - 4) * 21 + Math.Sin(t * 0.8 + i) * 3) * Math.PI / 180, far = s * (1.75 + 0.35 * Math.Sin(t * 1.9 + i * 2.1)) * open, y = foot - s * 0.45;
                if (far < 1) continue;
                double dx = Math.Cos(a), dy = Math.Sin(a) * 0.82, half = s * 0.11;
                dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.5), on * open * 0.2), null, Path(true, cx, y, cx + dx * far - dy * half, y + dy * far + dx * half, cx + dx * far + dy * half, y + dy * far - dx * half));
            }
            int gold = Hue, dark = Mix(Hue, 0x6A3E08, 0.45);
            foreach (int side in new[] { -1, 1 })
            {
                dc.PushTransform(new MatrixTransform(-side * (1 - 0.68 * open), side * 0.1 * open, 0, 1, cx + side * wide, foot)); // hinged at the outer post; x runs from the hinge to the middle
                Pen bar = Round(gold, on * come, s * 0.045), frame = Round(gold, on * come, s * 0.075);
                Func<double, double> top = x => -tall * (0.62 + 0.3 * Math.Sin(x / wide * Math.PI / 2));
                for (int k = 1; k < 5; k++)
                {
                    double x = wide * k / 5;
                    dc.DrawLine(bar, new Point(x, 0), new Point(x, top(x) - s * 0.09));
                    dc.DrawEllipse(Flat(Mix(gold, 0xFFFFFF, 0.5), on * come), null, new Point(x, top(x) - s * 0.12), s * 0.045, s * 0.065);
                }
                var arch = new StreamGeometry();
                using (var c = arch.Open())
                {
                    c.BeginFigure(new Point(0, 0), false, true);
                    for (int k = 0; k <= 12; k++) c.LineTo(new Point(wide * k / 12, top(wide * k / 12)), true, true);
                    c.LineTo(new Point(wide, 0), true, true);
                }
                arch.Freeze();
                dc.DrawGeometry(null, frame, arch);
                dc.DrawLine(bar, new Point(0, -tall * 0.34), new Point(wide, -tall * 0.34));
                dc.DrawEllipse(null, bar, new Point(wide * 0.5, -tall * 0.34), s * 0.13, s * 0.13);
                dc.Pop();
                double post = cx + side * (wide + s * 0.05);
                dc.DrawRectangle(Flat(dark, on * come), null, new Rect(post - s * 0.055, foot - tall * 0.74, s * 0.11, tall * 0.74));
                dc.DrawEllipse(Flat(gold, on * come), null, new Point(post, foot - tall * 0.78), s * 0.095, s * 0.095);
            }
            double reach = Math.Max(w.Width / 2 + s * 0.3, s * 1.35);
            int n = Math.Max(5, (int)Math.Round(reach * 2 / (s * 0.6)));
            for (int row = 0; row < 2; row++) // clouds hide the foot of the gates
                for (int i = 0; i < n - row; i++)
                {
                    double u = (i + row * 0.5) / (n - 1.0) * 2 - 1, x = cx + u * reach + Math.Sin(t * 0.7 + i * 1.7 + row) * s * 0.07;
                    Puff(dc, x, foot + s * (0.02 + 0.12 * row + 0.05 * Math.Sin(t * 1.1 + i)), s * (0.95 - 0.25 * Math.Abs(u)) * (0.6 + 0.4 * come), Mix(Hue, 0xFFFFFF, row == 0 ? 0.62 : 0.88), on * come * (row == 0 ? 0.75 : 0.9));
                }
            Emit(e, 7, 1.6, (i, p) => // specks of light rising out of the gates
                Glint(dc, cx + (Rnd(e.Seed, i, 0) - 0.5) * s * (0.8 + 2.2 * p), foot - s * (0.3 + 1.5 * p), s * (0.07 + 0.06 * Rnd(e.Seed, i, 1)), Fade(p) * on * open));
        }

        // One layer of a wall of fire: tongues of uneven height that curl at the tip. high: height at a place from -1 (left end) to 1.
        static Geometry Blaze(int seed, double cx, double foot, double reach, double step, double t, Func<double, double> high)
        {
            int n = Math.Max(3, (int)Math.Round(reach * 2 / step));
            step = reach * 2 / n;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double x = cx - reach;
                c.BeginFigure(new Point(x, foot), true, true);
                for (int i = 0; i < n; i++, x += step)
                {
                    double u = (i + 0.5) / n * 2 - 1, beat = Math.Sin(t * (5 + 3 * Rnd(seed, i, 1)) + i * 2.4), h = high(u) * (0.62 + 0.6 * Rnd(seed, i, 0)) * (1 + 0.16 * beat);
                    double lean = step * (0.35 * Math.Sin(t * 3.1 + i * 1.3) + 0.5 * (Rnd(seed, i, 2) - 0.5)), tip = x + step / 2 + lean, next = i == n - 1 ? 0 : 0.2 * high((i + 1.0) / n * 2 - 1);
                    c.BezierTo(new Point(x - step * 0.12, foot - h * 0.42), new Point(x + step * 0.42 - lean * 0.5, foot - h * 0.62), new Point(tip, foot - h), true, true);
                    c.BezierTo(new Point(tip - lean * 0.2 + step * 0.08, foot - h * 0.66), new Point(x + step * 1.12, foot - h * 0.5), new Point(x + step, foot - next), true, true);
                }
            }
            g.Freeze();
            return g;
        }

        static readonly Geometry DevilHorn = Path(true, -0.17, 0.06, -0.12, -0.2, 0.02, -0.34, 0.2, -0.44, 0.38, -0.54, 0.44, -0.72, 0.4, -0.98, 0.62, -0.72, 0.6, -0.42, 0.42, -0.24, 0.28, -0.1, 0.2, 0, 0.19, 0.1, 0.06, 0.16, -0.08, 0.14, -0.17, 0.06);

        // Hell: a wall of fire stands behind the word, the rock below it splits and glows, and horns grow out of its two ends.
        static void Hell(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double wake = Ease(C(t / 0.4)), solid = C(t / 0.12) * on, flick = 0.88 + 0.12 * Math.Sin(t * 11) * Math.Sin(t * 7.3), reach = w.Width / 2 + s * 0.75, foot = w.Bottom + s * 0.12;
            Glow(dc, cx, foot - s * 0.35, reach + s * 0.9, s * 2, 0xFF3A10, on * wake * 0.5 * flick);
            if (!Scene.Bright) Emit(e, 5, 1.9, (i, p) => // smoke above the fire
                Glow(dc, cx + (Rnd(e.Seed, i, 0) - 0.5) * reach * 1.7 + Math.Sin(p * 3 + i) * s * 0.2, foot - s * (1.5 + 1.1 * p), s * (0.6 + 0.6 * p), s * (0.4 + 0.5 * p), 0x1C0C0C, Fade(p) * on * wake * 0.6));
            // Tall at both ends and low in the middle: the letters stay readable.
            Func<double, double> rise = u => s * wake * (0.4 + 1.3 * Math.Pow(Math.Abs(u), 3)) * (1 - 0.55 * Math.Pow(Math.Abs(u), 14));
            dc.DrawGeometry(Flat(0x7A0E08, solid), null, Blaze(e.Seed, cx, foot, reach, s * 0.5, t, u => rise(u) * 1.25));
            dc.DrawGeometry(Flat(0xC4230C, solid), null, Blaze(e.Seed + 11, cx, foot, reach - s * 0.05, s * 0.42, t * 1.1 + 2, u => rise(u) * 0.95));
            dc.DrawGeometry(Flat(0xF26A14, solid), null, Blaze(e.Seed + 23, cx, foot, reach - s * 0.12, s * 0.34, t * 1.25 + 4, u => rise(u) * 0.6));
            dc.DrawGeometry(Flat(0xFFC83C, solid), null, Blaze(e.Seed + 37, cx, foot, reach - s * 0.18, s * 0.27, t * 1.4 + 1, u => rise(u) * 0.3));

            // The rock: an uneven slab, its cracks open and glow.
            double half = reach + s * 0.12;
            int n = Math.Max(6, (int)Math.Round(half * 2 / (s * 0.3)));
            var rock = new StreamGeometry();
            using (var c = rock.Open())
            {
                c.BeginFigure(new Point(cx - half, foot + s * 0.04), true, true);
                for (int i = 1; i < n; i++) c.LineTo(new Point(cx - half + half * 2 * (i + 0.4 * (Rnd(e.Seed, i, 4) - 0.5)) / n, foot - s * (0.02 + 0.13 * Rnd(e.Seed, i, 5))), true, true);
                c.LineTo(new Point(cx + half, foot + s * 0.04), true, true);
                for (int i = n - 1; i > 0; i--)
                {
                    double u = (double)i / n * 2 - 1;
                    c.LineTo(new Point(cx + half * u, foot + s * (0.08 + (0.2 + 0.14 * Rnd(e.Seed, i, 6)) * (1 - u * u))), true, true);
                }
            }
            rock.Freeze();
            dc.DrawGeometry(Flat(0x1E0B0A, solid), Round(0x5A1A10, solid, s * 0.025), rock);
            dc.PushClip(rock);
            double open = Soft((t - 0.1) / 0.45);
            for (int i = 0; i < n; i += 2) // jagged, forking and of uneven length
            {
                double x = cx - half + half * 2 * (i + 0.3 + 0.9 * Rnd(e.Seed, i, 7)) / n, y = foot - s * 0.14, heat = 0.75 + 0.25 * Math.Sin(t * 5 + i * 1.9);
                var crack = new StreamGeometry();
                using (var c = crack.Open())
                    for (int fork = 0; fork < 2; fork++)
                    {
                        double px = x, py = y;
                        c.BeginFigure(new Point(px, py), false, false);
                        for (int k = 0; k < 4; k++)
                        {
                            px += s * ((k % 2 == 0 ? 0.09 : -0.05) * (fork == 0 ? 1 : -1.5) + 0.1 * (Rnd(e.Seed, i * 7 + k, 8 + fork) - 0.5)) * open;
                            py += s * (0.06 + 0.07 * Rnd(e.Seed, i * 7 + k, 10)) * open;
                            c.LineTo(new Point(px, py), true, true);
                        }
                    }
                crack.Freeze();
                dc.DrawGeometry(null, Round(0xD8300A, on * open * heat, s * 0.075), crack);
                dc.DrawGeometry(null, Round(0xFFB43C, on * open * heat, s * 0.03), crack);
            }
            dc.Pop();

            // Horns behind the first and the last letter.
            double grow = Pop01((t - 0.15) / 0.45);
            foreach (int side in new[] { -1, 1 })
                At(dc, cx + side * (w.Width / 2 - s * 0.02), w.Y + s * 0.36, s * 0.85 * Math.Max(0.01, grow), side * 8, side, () =>
                {
                    dc.DrawGeometry(Flat(0x3A0A0A, on * C(grow * 3)), Round(0xFF6A2A, on * C(grow * 3) * flick, 0.045), DevilHorn);
                    foreach (double k in new[] { 0.0, 0.13, 0.26 }) dc.DrawGeometry(null, Round(0xA02A14, on * C(grow * 3), 0.03), Curve(-0.1 + k * 0.75, -0.06 - k * 1.1, 0 + k * 0.8, 0.01 - k, 0.1 + k * 0.85, 0.01 - k * 0.95, 0.19 + k * 0.9, -0.04 - k * 0.9));
                });
            Emit(e, 16, 1.4, (i, p) => // embers
                Dot(dc, cx + (Rnd(e.Seed, i, 0) - 0.5) * 2 * reach + Math.Sin(p * 7 + i) * s * 0.14, foot - p * s * (1.6 + 1.2 * Rnd(e.Seed, i, 1)), s * (0.02 + 0.028 * Rnd(e.Seed, i, 2)) * (1 - 0.6 * p), Mix(0xFFD060, 0xFF4A10, p), Fade(p) * on));
        }

        // Poison: sticky drops run down from the letters; a skull rises from the fumes and rattles its jaw.
        static void Poison(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double end, double on)
        {
            int pale = Mix(Hue, 0xFFFFFF, 0.55);
            double rise = Soft(t / 0.55), sway = Math.Sin(t * 1.7), x0 = cx + sway * s * 0.08, y0 = w.Y + s * (0.15 - 0.72 * rise) - t * s * 0.04, size = s * (0.75 + 0.55 * rise);
            Glow(dc, cx, w.Y - s * 0.3, w.Width / 2 + s * 0.9, s * 1.3, on * 0.36);
            Emit(e, 6, 1.5, (i, p) => // fumes rising from the word
            {
                double u = (i * 0.618 + 0.2) % 1, x = w.X + w.Width * u + Math.Sin(p * 4 + i * 2) * s * 0.14, r = s * (0.09 + 0.17 * p);
                dc.DrawEllipse(Flat(Hue, on * Fade(p) * 0.24), null, new Point(x, w.Y + s * 0.2 - p * s * 1.05), r * 1.15, r);
            });
            double bite = Math.Max(0, Math.Sin(t * 9)) * 0.075 * Soft((t - 0.35) / 0.3);
            At(dc, x0, y0, size, sway * 6, 1, () =>
            {
                dc.DrawGeometry(Flat(pale, on * rise), null, SkullTop);
                dc.PushTransform(new TranslateTransform(0, bite - 0.02));
                dc.DrawGeometry(Flat(pale, on * rise), null, SkullJaw);
                dc.Pop();
                double lit = 0.6 + 0.4 * Math.Sin(t * 5);
                foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Flat(Hue, on * rise * lit), null, new Point(side * 0.175, -0.06), 0.045, 0.045); // glint in the eye socket
            });
            int n = Math.Max(4, Math.Min(8, (int)(w.Width / (s * 0.42))));
            double seen = C(t / 0.15) * (1 - C((t - end) / 0.8)), foot = w.Bottom - s * 0.42;
            for (int i = 0; i < n; i++)
            {
                double u = (i + 0.25 + 0.5 * Rnd(e.Seed, i, 0)) / n, x = w.X + w.Width * u, r = s * (0.045 + 0.03 * Rnd(e.Seed, i, 1));
                double l = Ease(C((t - i * 0.618 % 1 * 0.3) / 0.9)) * s * (0.22 + 0.42 * Rnd(e.Seed, i, 2));
                if (l < 1) continue;
                dc.DrawGeometry(Flat(Hue, seen), null, Path(true, x - r * 1.5, foot, x - r * 0.7, foot + l * 0.15, x - r * 0.6, foot + l * 0.6, x - r, foot + l, x - r * 1.1, foot + l + r * 2.2, x + r * 1.1, foot + l + r * 2.2, x + r, foot + l, x + r * 0.6, foot + l * 0.6, x + r * 0.7, foot + l * 0.15, x + r * 1.5, foot));
                dc.DrawEllipse(Flat(0xFFFFFF, seen * 0.8 * Soft(l / (s * 0.2))), null, new Point(x - r * 0.35, foot + l + r * 0.3), r * 0.22, r * 0.34);
                double p = (t - 0.75 - i * 0.618 % 1 * 0.5) / 0.55; // drop breaking off the tip
                if (i % 2 == 0 && p > 0 && p < 1) At(dc, x, foot + l + r * 1.5 + p * p * s * 0.6, r * 2.6, 0, 1, () => dc.DrawGeometry(Flat(Hue, seen * Soft((1 - p) / 0.35)), null, Tear));
            }
        }

        static void Flask(DrawingContext dc, LiveEffect e, Rect w, double cx, double s, double t, double on)
        {
            double y = w.Y - s * 0.42, tilt = Math.Sin(t * 3.1) * 7, size = s * 1.12 * Pop(t);
            Glow(dc, cx, y + s * 0.15, s * 1.25, s * 0.9, on * 0.36);
            At(dc, cx, y, size, tilt, 1, () =>
            {
                dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.8), on * 0.2), null, FlaskShape);
                dc.PushClip(FlaskShape);
                dc.PushTransform(new RotateTransform(-tilt * 1.7, 0, 0.12)); // the liquid surface stays level and sloshes gently
                var liquid = new StreamGeometry();
                using (var c = liquid.Open())
                {
                    c.BeginFigure(new Point(-0.7, 0.9), true, true);
                    for (int i = 0; i <= 24; i++) { double x = -0.7 + 1.4 * i / 24; c.LineTo(new Point(x, 0.1 + Math.Sin(x * 11 + t * 6) * 0.018), true, true); }
                    c.LineTo(new Point(0.7, 0.9), true, true);
                }
                liquid.Freeze();
                dc.DrawGeometry(Flat(Hue, on), null, liquid);
                for (int i = 0; i < 7; i++) // bubbles in the liquid
                {
                    double p = (t * (0.7 + 0.4 * Rnd(e.Seed, i, 1)) + Rnd(e.Seed, i, 0)) % 1;
                    dc.DrawEllipse(Flat(Mix(Hue, 0xFFFFFF, 0.65), on * Soft((1 - p) * 5)), null, new Point((Rnd(e.Seed, i, 2) - 0.5) * 0.46 * (1.15 - 0.6 * p) + Math.Sin(t * 5 + i) * 0.015, 0.47 - p * 0.36), 0.018 + 0.022 * Rnd(e.Seed, i, 3), 0.018 + 0.022 * Rnd(e.Seed, i, 3));
                }
                dc.Pop(); dc.Pop();
                dc.DrawGeometry(null, Round(Mix(Hue, 0xFFFFFF, 0.8), on, 0.04), FlaskShape);
                dc.DrawLine(Round(Mix(Hue, 0xFFFFFF, 0.8), on, 0.075), new Point(-0.15, -0.5), new Point(0.15, -0.5));
                dc.DrawLine(Round(0xFFFFFF, on * 0.75, 0.035), new Point(-0.17, 0.12), new Point(-0.27, 0.32)); // gleam of the glass
            });
            double turn = tilt * Math.PI / 180, mx = cx + Math.Sin(turn) * size * 0.5, my = y - Math.Cos(turn) * size * 0.5;
            Emit(e, 7, 1.0, (i, p) =>
            {
                double r = s * (0.045 + 0.055 * Rnd(e.Seed, i, 1)) * (0.5 + 0.5 * Soft(p * 3)) * (p > 0.9 ? 1 + (p - 0.9) * 4 : 1);
                var q = new Point(mx + (Rnd(e.Seed, i, 0) - 0.5) * s * (0.12 + 0.8 * p) + Math.Sin(p * 7 + i) * s * 0.05, my - s * 0.03 - p * s * 0.6);
                dc.DrawEllipse(Flat(Hue, on * Fade(p) * 0.35), Round(Hue, on * Fade(p), s * 0.022), q, r, r);
                dc.DrawEllipse(Flat(0xFFFFFF, on * Fade(p) * 0.9), null, new Point(q.X - r * 0.35, q.Y - r * 0.4), r * 0.18, r * 0.18);
            });
        }

        static readonly Geometry Receiver = Path(true, -0.5, 0.12, -0.44, -0.36, 0.44, -0.36, 0.5, 0.12, 0.5, 0.26, 0.42, 0.3, 0.32, 0.28, 0.2, 0.25, 0.19, 0.18, 0.19, 0.04, 0.08, -0.02, -0.08, -0.02, -0.19, 0.04, -0.19, 0.18, -0.2, 0.25, -0.32, 0.28, -0.42, 0.3, -0.5, 0.26, -0.5, 0.12);

        // Incoming call screen: picture and name of the caller and the answer button. ring: the phone is ringing right now (0-1).
        static void Handset(DrawingContext dc, double t, double ring, double on)
        {
            int pale = Mix(Hue, 0xFFFFFF, 0.78);
            dc.DrawRoundedRectangle(Flat(Deep(0.1), on), null, new Rect(-0.27, -0.5, 0.54, 1), 0.115, 0.115); // frame
            dc.DrawRoundedRectangle(Flat(Deep(0.72), on), null, new Rect(-0.245, -0.475, 0.49, 0.95), 0.095, 0.095);
            dc.DrawRoundedRectangle(Flat(Deep(0.1), on), null, new Rect(-0.065, -0.445, 0.13, 0.028), 0.014, 0.014); // front camera
            dc.DrawEllipse(Flat(Hue, on), null, new Point(0, -0.19), 0.115, 0.115);
            dc.PushClip(Ball(0, -0.19, 0.115, 0.115));
            dc.DrawEllipse(Flat(pale, on), null, new Point(0, -0.215), 0.042, 0.046);
            dc.DrawEllipse(Flat(pale, on), null, new Point(0, -0.075), 0.082, 0.082);
            dc.Pop();
            dc.DrawRoundedRectangle(Flat(pale, on), null, new Rect(-0.11, -0.03, 0.22, 0.036), 0.018, 0.018);
            dc.DrawRoundedRectangle(Flat(Hue, on * 0.7), null, new Rect(-0.07, 0.035, 0.14, 0.026), 0.013, 0.013);
            double p = t * 1.4 % 1; // ring spreading from the answer button
            dc.DrawEllipse(Flat(Hue, on * ring * 0.6 * (1 - p)), null, new Point(0, 0.27), 0.095 + 0.1 * p, 0.095 + 0.1 * p);
            dc.DrawEllipse(Flat(Hue, on), null, new Point(0, 0.27), 0.095, 0.095);
            At(dc, 0, 0.27, 0.115, -135, 1, () => dc.DrawGeometry(Flat(0xFFFFFF, on), null, Receiver));
        }

        // The phone vibrates above the word, "ring, ring"; sound waves spread from it.
        static void Ringing(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double beat = t % 1.15, ring = C(beat / 0.06) * C((0.72 - beat) / 0.12), big = s * 1.3 * Pop(t), y = w.Y - s * 0.44;
            Glow(dc, cx, y, s * 1.35, s * 1.05, on * (0.2 + 0.2 * ring));
            for (int i = 0; i < 2; i++)
            {
                double p = C((beat - i * 0.16) / 0.62), a = on * C(p / 0.12) * (1 - p) * 1.3;
                foreach (int side in new[] { -1, 1 })
                    Arc(dc, cx + side * s * 0.12, y - s * 0.04, s * (0.5 + 0.55 * Ease(p)), side, new Pen(Flat(Mix(Hue, 0xFFFFFF, 0.35), a), s * 0.055) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
            }
            At(dc, cx, y, big, Math.Sin(t * 58) * 6.5 * ring, 1, () => Handset(dc, t, ring, on));
        }
        static void Watch(DrawingContext dc, double t, double on)
        {
            Solid(dc, Ball(0, 0, 0.5, 0.5), 0xFFE8A8, 0x8A5C18, on);
            dc.DrawEllipse(Paint(0x7A5014, 0xF0D088, on), null, new Point(), 0.44, 0.44);
            dc.DrawEllipse(Paint(0xFFFFFF, 0xD8D4CC, on), null, new Point(), 0.41, 0.41);
            for (int i = 0; i < 60; i += i % 5 == 0 || i > 0 ? 5 : 1)
            {
                double a = i * Math.PI / 30, r = i % 15 == 0 ? 0.3 : 0.33;
                dc.DrawLine(Line(0x2A2420, on, i % 15 == 0 ? 0.03 : 0.015), new Point(Math.Sin(a) * r, Math.Cos(a) * r), new Point(Math.Sin(a) * 0.37, Math.Cos(a) * 0.37));
            }
            Hand(dc, 0.01, 0.015, 0.3, t * 5, Line(0x000000, on * 0.2, 0.035));
            Hand(dc, 0, 0, 0.21, t * 0.8 + 1, Line(0x1C1814, on, 0.045)); Hand(dc, 0, 0, 0.3, t * 5, Line(0x1C1814, on, 0.03)); Hand(dc, 0, 0, 0.34, t * 11, Line(0xD02030, on, 0.012));
            dc.DrawEllipse(Paint(0xFFE8A8, 0x8A5C18, on), null, new Point(), 0.035, 0.035);
            dc.DrawGeometry(Ink(0xFFFFFF, on * 0.4), null, Path(true, -0.36, -0.1, -0.3, -0.34, -0.06, -0.42, 0.14, -0.36, -0.06, -0.32, -0.26, -0.24, -0.36, -0.1)); // reflection on the glass
        }

        // A single eye that opens behind the word; its dark pupil falls right behind the text.
        // Looks left and right, blinks, then faces forward again.
        static void Iris(DrawingContext dc, double cx, double cy, double s, double t, double on, double open)
        {
            double blink = t < 0.72 ? 9 : (t - 0.72) % 2.3 / 0.26;
            if (blink < 1) open *= 1 - 0.97 * Math.Pow(Math.Sin(blink * Math.PI), 2);
            double wide = s * 2.75, up = s * 1.42 * open, low = s * 1.12 * open, r = s * 1.3;
            double look = -Soft((t - 0.3) / 0.16) + 2 * Soft((t - 0.62) / 0.22) - Soft((t - 1.15) / 0.2), gx = cx + (look * 0.34 + Math.Sin(t * 1.1) * 0.04) * s, gy = cy - s * 0.06;
            Geometry lids = Path(true, cx - wide, cy + s * 0.08, cx - wide * 0.5, cy - up * 1.25, cx + wide * 0.4, cy - up * 1.42, cx + wide, cy - s * 0.06, cx + wide * 0.5, cy + low * 1.22, cx - wide * 0.4, cy + low * 1.36, cx - wide, cy + s * 0.08);
            Glow(dc, cx, cy, wide * 1.2, s * 1.9, on * 0.24 * open);
            dc.PushClip(lids);
            dc.DrawRectangle(Flat(Mix(Hue, 0xFFFFFF, 0.8), on * 0.2), null, new Rect(cx - wide, cy - s * 2, wide * 2, s * 4)); // white of the eye: the wallpaper shows through slightly
            dc.DrawEllipse(Flat(Deep(0.74), on), null, new Point(gx, gy), r, r);
            dc.DrawEllipse(Flat(Deep(0.5), on), null, new Point(gx, gy), r * 0.92, r * 0.92);
            Pen fibre = Round(Deep(0.22), on * 0.75, s * 0.035), bright = Round(Mix(Hue, 0xFFFFFF, 0.2), on * 0.7, s * 0.03);
            for (int i = 0; i < 40; i++) // radial texture of the iris
            {
                double a = i * Math.PI / 20 + 0.05 * Rnd(5, i, 0), r0 = r * 0.6, r1 = r * (i % 2 == 0 ? 0.8 + 0.06 * Rnd(5, i, 1) : 0.68 + 0.05 * Rnd(5, i, 2));
                dc.DrawLine(i % 2 == 0 ? fibre : bright, new Point(gx + Math.Cos(a) * r0, gy + Math.Sin(a) * r0), new Point(gx + Math.Cos(a) * r1, gy + Math.Sin(a) * r1));
            }
            double pupil = r * (0.6 + 0.035 * Math.Sin(t * 2.6) - 0.05 * (1 - Soft(t / 0.5)));
            dc.DrawEllipse(Flat(Deep(0.88), on), null, new Point(gx, gy), pupil, pupil);
            dc.DrawEllipse(Ink(0xFFFFFF, on * 0.95), null, new Point(gx + r * 0.46, gy - r * 0.5), r * 0.15, r * 0.15);
            dc.DrawEllipse(Ink(0xFFFFFF, on * 0.55), null, new Point(gx - r * 0.52, gy + r * 0.5), r * 0.075, r * 0.075);
            dc.Pop();
            // The upper lid is thick in the middle and thin at the ends; the lower lid is a thin line.
            Point p0 = new Point(cx - wide, cy + s * 0.08), p1 = new Point(cx - wide * 0.5, cy - up * 1.25), p2 = new Point(cx + wide * 0.4, cy - up * 1.42), p3 = new Point(cx + wide, cy - s * 0.06);
            double fat = s * 0.17;
            dc.DrawGeometry(Flat(Hue, on), Round(Hue, on, s * 0.035), Path(true, p0.X, p0.Y, p1.X, p1.Y, p2.X, p2.Y, p3.X, p3.Y, p2.X, p2.Y - fat, p1.X, p1.Y - fat, p0.X, p0.Y));
            dc.DrawGeometry(null, Round(Hue, on * 0.7, s * 0.045), Path(false, p3.X, p3.Y, cx + wide * 0.5, cy + low * 1.22, cx - wide * 0.4, cy + low * 1.36, p0.X, p0.Y));
            for (int i = 0; i < 9; i++) // lashes thick at the root, thin at the tip, curling outward; they lower as the eye closes
            {
                double u = 0.12 + i * 0.095, v = 1 - u, b0 = v * v * v, b1 = 3 * v * v * u, b2 = 3 * v * u * u, b3 = u * u * u;
                double lx = b0 * p0.X + b1 * p1.X + b2 * p2.X + b3 * p3.X, ly = b0 * p0.Y + b1 * (p1.Y - fat * 0.6) + b2 * (p2.Y - fat * 0.6) + b3 * p3.Y;
                double lean = (u - 0.5) * 2.1, size = s * (0.44 + 0.12 * Math.Sin(u * Math.PI)), dy = -Math.Cos(lean) * (open * 1.7 - 0.7), dx = Math.Sin(lean), h = s * 0.045;
                Point tip = new Point(lx + (dx + lean * 0.35) * size, ly + dy * size), mid = new Point(lx + dx * size * 0.35, ly + dy * size * 0.62);
                dc.DrawGeometry(Flat(Hue, on), null, Path(true, lx - h, ly, mid.X - h * 0.8, mid.Y, mid.X - h * 0.3, mid.Y, tip.X, tip.Y, mid.X + h * 0.8, mid.Y, mid.X + h * 0.9, mid.Y, lx + h, ly));
            }
        }
        // Tears running down from the letters: a thin trail with a flat drop at its end.
        // Crying: tears gather below the letters, grow heavy, break off and make ripples where they land.
        static void Weep(DrawingContext dc, LiveEffect e, Rect w, double s, double t)
        {
            double end = Math.Max(e.Span, 0.7), a = C(t / 0.15) * (1 - C((t - end - 0.3) / 0.9)), from = w.Bottom - s * 0.2, floor = w.Bottom + s * 0.85;
            int n = Math.Max(2, (int)Math.Round(w.Width / (s * 0.75))), pale = Mix(Hue, 0xFFFFFF, 0.75);
            for (int i = 0; i < n; i++)
            {
                double x = w.X + w.Width * (i + 0.5 + 0.5 * (Rnd(e.Seed, i, 0) - 0.5)) / n, turn = 1.25 + 0.35 * Rnd(e.Seed, i, 2), at = t + 0.3 - 0.42 * ((i * 0.618) % 1) * turn;
                if (at < 0) continue;
                double p = at % turn / turn, size = s * (0.36 + 0.14 * Rnd(e.Seed, i, 1));
                if (p < 0.76)
                {
                    double full = Soft(p / 0.42), fall = C((p - 0.42) / 0.34), y = from + (floor - from) * fall * fall, big = size * full, thin = 1 - 0.22 * Math.Sin(fall * Math.PI); // stretches thinner while falling
                    dc.PushTransform(new MatrixTransform(big * thin, 0, 0, big / thin, x, y + big * 0.4));
                    dc.DrawGeometry(Flat(Hue, a), null, Tear);
                    dc.DrawEllipse(Flat(pale, a * 0.9), null, new Point(-0.12, 0.16), 0.06, 0.12);
                    dc.Pop();
                }
                else
                {
                    double q = (p - 0.76) / 0.24;
                    Ripple(dc, x, floor, s * (0.12 + 0.34 * Math.Sqrt(q)), Hue, a * (1 - q));
                    foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Flat(pale, a * (1 - q)), null, new Point(x + side * s * 0.26 * q, floor - s * 0.75 * q * (1 - q)), s * 0.032, s * 0.032);
                }
            }
        }

        // One beat of a heart monitor line: v 0-1, with sharp corners.
        static readonly double[] Beats = { 0, 0, 0.28, 0, 0.33, -0.18, 0.38, 0, 0.42, 0, 0.45, 0.22, 0.49, -1.15, 0.545, 0.5, 0.585, 0, 0.66, 0, 0.7, -0.17, 0.73, -0.24, 0.76, -0.17, 0.8, 0, 1, 0 };
        static double Trace(double v)
        {
            int i = 0;
            while (i + 3 < Beats.Length - 1 && Beats[i + 2] < v) i += 2;
            return Beats[i + 1] + (Beats[i + 3] - Beats[i + 1]) * C((v - Beats[i]) / (Beats[i + 2] - Beats[i]));
        }

        // A sun half risen above the word: a flat disc and short rays.
        static void Sunrise(DrawingContext dc, Rect w, double cx, double s, double t, double on)
        {
            double rise = 1 - Math.Pow(1 - C(t / 0.8), 3), r = s * 0.62, ground = w.Y + s * 0.12, y = ground + r * 1.1 * (1 - rise);
            int warm = Mix(Hue, 0xFF7A20, 0.45), pale = Mix(Hue, 0xFFFFFF, 0.5);
            Glow(dc, cx, ground, w.Width / 2 + s * 2.6, s * 1.9, warm, on * 0.32); // warmth spreading along the horizon
            Glow(dc, cx, y - s * 0.45, s * 2.2, s * 1.9, Hue, on * (0.56 + 0.05 * Math.Sin(t * 2.4)));
            Glow(dc, cx, ground, w.Width / 2 + s * 2.2, s * 0.12, pale, on * 0.8 * rise); // horizon line
            dc.PushClip(new RectangleGeometry(new Rect(cx - s * 3, ground - s * 4, s * 6, s * 4))); // nothing shows below the horizon
            Glow(dc, cx, y, r * 1.6, r * 1.6, pale, on * 0.75);
            dc.DrawEllipse(Flat(Mix(Lift(Hue), 0xFFFFFF, 0.3), on), null, new Point(cx, y), r, r);
            for (int i = 0; i < 9; i++)
            {
                double a = Math.PI * (i + 0.5) / 9 + Math.Sin(t * 0.8) * 0.06, r0 = r * 1.28, r1 = r * (i % 2 == 0 ? 1.7 : 1.52);
                dc.DrawLine(Line(Hue, on * rise, s * 0.06), new Point(cx + Math.Cos(a) * r0, y - Math.Sin(a) * r0), new Point(cx + Math.Cos(a) * r1, y - Math.Sin(a) * r1));
            }
            dc.Pop();
        }

        // A single wing: long feathers along the arm, short covert feathers at the base. x points outward.
        static void SpreadWing(DrawingContext dc, double s, double open, double beat, double on)
        {
            Pen edge = Line(Mix(Hue, 0x000000, 0.12), on, s * 0.022);
            for (int layer = 0; layer < 2; layer++)
            {
                int n = layer == 0 ? 6 : 4;
                for (int k = 0; k < n; k++)
                {
                    double u = k / (double)(n - 1), arm = (layer == 0 ? 0.42 : 0.3) * (1 - u) * s * open;
                    double angle = (72 - 78 * u) * open + beat * (9 - 5 * u), length = s * open * (layer == 0 ? 1.0 - 0.5 * u : 0.5 - 0.2 * u);
                    if (length < 1) continue;
                    dc.PushTransform(new TranslateTransform(arm * 0.55, -arm));
                    dc.PushTransform(new RotateTransform(-angle));
                    dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, layer == 0 ? 0.78 : 0.5), on), edge, WingFeather(length));
                    dc.Pop(); dc.Pop();
                }
            }
        }

        static void Camera(DrawingContext dc, double on, double flash)
        {
            Solid(dc, new RectangleGeometry(new Rect(-0.2, -0.38, 0.34, 0.16), 0.03, 0.03), 0xA8ACB8, 0x3A3E48, on);
            Solid(dc, new RectangleGeometry(new Rect(-0.52, -0.26, 1.04, 0.62), 0.08, 0.08), 0xD8DCE4, 0x50545E, on);
            dc.DrawRectangle(Paint(0x3A3430, 0x14100E, on), null, new Rect(-0.52, -0.1, 1.04, 0.32));
            Solid(dc, Ball(0, 0.06, 0.27, 0.27), 0xE8ECF4, 0x40444E, on);
            dc.DrawEllipse(Ink(0x08090E, on), null, new Point(0, 0.06), 0.21, 0.21);
            dc.DrawEllipse(Paint(0x5A7CE0, 0x2A0C48, on), null, new Point(0, 0.06), 0.15, 0.15);
            dc.DrawEllipse(Ink(0xFFFFFF, on * 0.75), null, new Point(-0.06, 0), 0.045, 0.032); dc.DrawEllipse(Ink(0xC8A0FF, on * 0.5), null, new Point(0.06, 0.12), 0.025, 0.025);
            dc.DrawRoundedRectangle(Paint(0xFFFFFF, 0xA8C0E0, on), null, new Rect(0.28, -0.22, 0.17, 0.09), 0.02, 0.02);
            for (int i = 0; i < 5; i++) { double a = 0.1 + i * 0.5; dc.DrawLine(Line(0xFFFFFF, flash, 0.04), new Point(0.4 + Math.Cos(a) * 0.2, -0.3 - Math.Sin(a) * 0.2), new Point(0.4 + Math.Cos(a) * 0.38, -0.3 - Math.Sin(a) * 0.38)); } // flash going off
        }

        // Simplified coastlines of the continents: longitude, latitude, longitude, latitude...
        static readonly double[][] Lands =
        {
            new double[] { -166, 66, -156, 71, -128, 70, -110, 68, -95, 72, -82, 69, -87, 64, -94, 59, -82, 55, -79, 52, -77, 60, -70, 61, -64, 58, -56, 52, -66, 49, -65, 45, -70, 43, -76, 36, -81, 31, -80, 25, -83, 29, -90, 29, -97, 27, -97, 21, -91, 18, -87, 21, -88, 16, -83, 14, -82, 9, -78, 8, -84, 10, -92, 14, -105, 20, -110, 27, -115, 30, -122, 37, -124, 47, -133, 56, -148, 60, -160, 57, -166, 62 },
            new double[] { -78, 8, -72, 12, -62, 10, -51, 4, -44, -2, -35, -6, -39, -15, -41, -22, -48, -26, -54, -34, -62, -39, -66, -46, -69, -53, -74, -50, -73, -38, -70, -20, -76, -14, -81, -5, -79, 2 },
            new double[] { -6, 36, 10, 37, 20, 32, 32, 31, 36, 23, 43, 12, 51, 12, 47, 4, 40, -4, 40, -15, 35, -24, 28, -33, 18, -34, 12, -18, 13, -6, 9, 1, 9, 5, -7, 5, -17, 14, -17, 21, -10, 30 },
            new double[] { -9, 43, -9, 37, 0, 38, 4, 43, 9, 44, 13, 41, 17, 39, 14, 45, 20, 40, 23, 37, 27, 41, 28, 37, 36, 36, 35, 31, 43, 14, 55, 17, 59, 23, 52, 25, 49, 30, 57, 26, 67, 25, 73, 18, 77, 8, 81, 16, 90, 22, 95, 16, 99, 8, 103, 1, 101, 13, 107, 10, 109, 18, 114, 22, 121, 29, 120, 36, 126, 39, 129, 36, 131, 43, 141, 51, 142, 59, 156, 59, 158, 52, 164, 60, 178, 64, 178, 69, 150, 72, 110, 76, 80, 72, 68, 69, 44, 67, 40, 64, 30, 70, 20, 70, 6, 62, 6, 58, 12, 56, 18, 60, 22, 65, 24, 60, 20, 55, 10, 55, 2, 50, -4, 48, 0, 44 },
            new double[] { 114, -22, 122, -18, 130, -12, 136, -12, 140, -17, 143, -11, 153, -26, 150, -37, 141, -38, 131, -32, 116, -34 },
            new double[] { -73, 78, -55, 70, -44, 60, -22, 70, -18, 81, -45, 83 }, new double[] { -5, 50, 1, 52, -3, 58, -6, 57 }, new double[] { 44, -16, 50, -15, 47, -25, 44, -24 },
            new double[] { 95, 5, 104, -3, 106, -6, 101, -2 }, new double[] { 109, 1, 117, 7, 118, 0, 114, -4, 110, -2 }, new double[] { 131, -1, 145, -5, 150, -10, 138, -8 }, new double[] { 131, 32, 141, 37, 145, 44, 140, 40, 135, 35 }, new double[] { 167, -45, 173, -41, 178, -38, 174, -41, 170, -46 },
        };

        // How a continent looks on the globe; points on the far side sit on the edge. null if it is not visible at all.
        static Geometry OnGlobe(double[] land, double x, double y, double r, double spin)
        {
            var pts = new List<Point>();
            bool seen = false;
            int n = land.Length / 2;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                for (int k = 0; k < 3; k++)
                {
                    double lon = (land[i * 2] + (land[j * 2] - land[i * 2]) * k / 3 + spin) * Math.PI / 180, lat = (land[i * 2 + 1] + (land[j * 2 + 1] - land[i * 2 + 1]) * k / 3) * Math.PI / 180;
                    double px = Math.Sin(lon) * Math.Cos(lat), py = Math.Sin(lat);
                    if (Math.Cos(lon) > 0) seen = true;
                    else { double l = Math.Max(0.001, Math.Sqrt(px * px + py * py)); px /= l; py /= l; }
                    pts.Add(new Point(x + px * r, y - py * r));
                }
            }
            if (!seen) return null;
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var c = g.Open()) { c.BeginFigure(pts[0], true, true); c.PolyLineTo(pts, true, true); }
            g.Freeze();
            return g;
        }
        // Spinning globe: dark sea, flat land, thin edge.
        // A tapering broken line with two side branches; grow 0-1 extends it downward.
        static void Lightning(DrawingContext dc, int seed, double x0, double y0, double x1, double y1, double s, double grow, double alpha)
        {
            const int n = 8;
            var at = new Point[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double u = i / (double)n, bend = i == 0 || i == n ? 0 : (i % 2 == 0 ? 1 : -1) * (0.1 + 0.16 * Rnd(seed, i, 1));
                at[i] = new Point(x0 + (x1 - x0) * u + bend * s, y0 + (y1 - y0) * (u + (i == 0 || i == n ? 0 : 0.05 * (Rnd(seed, i, 2) - 0.5))));
            }
            int seen = Math.Max(2, (int)Math.Round(n * grow));
            for (int k = 0; k < 2; k++) // branches
            {
                int from = 2 + k * 2 + (Rnd(seed, k, 3) > 0.5 ? 1 : 0);
                if (from >= seen) continue;
                double way = from % 2 == 0 ? 1 : -1;
                Point o = at[from], m = new Point(o.X + way * s * 0.26, o.Y + s * 0.2), z = new Point(o.X + way * s * (0.34 + 0.2 * Rnd(seed, k, 4)), o.Y + s * 0.52);
                dc.DrawGeometry(Flat(Hue, alpha), null, Taper(new[] { o, m, z }, 3, s * 0.05));
            }
            dc.DrawGeometry(Flat(Hue, alpha), null, Taper(at, seen + 1, s * 0.13));
            dc.DrawGeometry(Flat(Mix(Hue, 0xFFFFFF, 0.8), alpha), null, Taper(at, seen + 1, s * 0.055));
        }
        static Geometry Taper(Point[] at, int count, double width)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(at[0].X - width / 2, at[0].Y), true, true);
                for (int i = 1; i < count; i++) c.LineTo(new Point(at[i].X - width / 2 * (1 - i / (double)(count - 1)), at[i].Y), true, true);
                for (int i = count - 2; i >= 0; i--) c.LineTo(new Point(at[i].X + width / 2 * (1 - i / (double)(count - 1)), at[i].Y), true, true);
            }
            g.Freeze();
            return g;
        }

        static void Globe(DrawingContext dc, double x, double y, double r, double spin, double alpha)
        {
            Glow(dc, x, y, r * 1.35, r * 1.35, alpha * 0.55);
            var ball = Ball(x, y, r, r);
            bool light = Scene.On && Scene.Bright; // light globe behind dark text
            dc.DrawGeometry(Flat(light ? Mix(Lift(Hue), 0xFFFFFF, 0.72) : Deep(0.82), alpha), null, ball);
            dc.PushClip(ball);
            foreach (double[] land in Lands)
            {
                Geometry g = OnGlobe(land, x, y, r, spin);
                if (g != null) dc.DrawGeometry(Flat(light ? Mix(Lift(Hue), 0xFFFFFF, 0.4) : Deep(0.66), alpha), null, g); // dark, so that the text on it is readable
            }
            dc.Pop();
            dc.DrawEllipse(null, Line(Hue, alpha, r * 0.03), new Point(x, y), r, r);
        }
        static readonly Geometry Crescent = MakeCrescent();
        static Geometry MakeCrescent()
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0.13, -0.483), true, true);
                c.ArcTo(new Point(0.27, 0.421), new Size(0.5, 0.5), 0, true, SweepDirection.Counterclockwise, true, true);
                c.ArcTo(new Point(0.13, -0.483), new Size(0.47, 0.47), 0, false, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            return g;
        }
        static void Moon(DrawingContext dc, double x, double y, double s, double on)
        {
            Glow(dc, x, y, s * 1.6, s * 1.6, on * 0.45);
            At(dc, x, y, s * 0.95, 0, 1, () => dc.DrawGeometry(Flat(Mix(Lift(Hue), 0xFFFFFF, 0.25), on), null, Crescent));
        }
        static void Hand(DrawingContext dc, double x, double y, double l, double a, Pen pen) { dc.DrawLine(pen, new Point(x, y), new Point(x + Math.Sin(a) * l, y - Math.Cos(a) * l)); }

        internal static Geometry Poly(params double[] xy)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(xy[0], xy[1]), true, true);
                for (int i = 2; i < xy.Length; i += 2) c.LineTo(new Point(xy[i], xy[i + 1]), true, true);
            }
            g.Freeze();
            return g;
        }

        internal static Geometry Curve(double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3) { return Path(false, x0, y0, x1, y1, x2, y2, x3, y3); }

        // An arc facing outward, right or left of the center.
        static void Arc(DrawingContext dc, double x, double y, double r, int side, Pen pen)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double dx = Math.Cos(0.7) * r * side, dy = Math.Sin(0.7) * r;
                c.BeginFigure(new Point(x + dx, y - dy), false, false);
                c.ArcTo(new Point(x + dx, y + dy), new Size(r, r), 0, false, side > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
    }

    // The layer effects are drawn on; one behind the text and one in front.
    public class EffectLayer : FrameworkElement
    {
        readonly bool front;
        List<LiveEffect> live = new List<LiveEffect>();
        double size;

        public EffectLayer(bool inFront) { front = inFront; IsHitTestVisible = false; }

        public void Show(List<LiveEffect> effects, double textSize)
        {
            if (effects.Count == 0 && live.Count == 0) return;
            live = effects;
            size = textSize;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            foreach (LiveEffect e in live)
            {
                if (e.Seen < 1) dc.PushOpacity(Math.Max(0, e.Seen));
                Effects.Render(dc, e, size, front);
                if (e.Seen < 1) dc.Pop();
            }
        }
    }
}
