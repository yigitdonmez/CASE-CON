using ProjectTrust.Shared;

namespace ProjectTrust.Server.Series;

public sealed record GameInfo(GameKind Kind, string Title, string Tagline, IReadOnlyList<string> Rules, int ReadSeconds);

/// <summary>Turkish rules screens shown on the Intro stage.</summary>
public static class GameCatalog
{
    private const int Simple = 15, Medium = 25, Complex = 35;

    public static IReadOnlyList<GameKind> MiddleGames => GameLists.Middle;

    public static IReadOnlyList<GameKind> Finals => GameLists.Finals;

    public static bool IsFinal(GameKind kind) => Finals.Contains(kind);

    private static readonly Dictionary<GameKind, GameInfo> Infos = new GameInfo[]
    {
        new(GameKind.TakmaAd, "Takma Ad", "Herkes kendine bir takma ad yazar. Kim kim?", [
            "Gizlice kendine bir takma ad yaz, kimseye gösterme. Süre bitene kadar değiştirebilirsin.",
            "Bütün takma adlar ekrana gelir; kimin hangisi olduğu gizli kalır.",
            "60 saniye konuşun, birbirinizi sorgulayın. Kendi takma adını belli etme.",
            "Sonunda her takma adın kime ait olduğunu eşleştir.",
            "Hepsini doğru bilen +2 alır. Bunu tek başına başaran +3 alır.",
            "Takma adını kimse doğru eşleştiremediyse +1 alırsın.",
        ], Medium),
        new(GameKind.AcikArtirma, "Açık Artırma", "Eşyanın gerçek değerini kim biliyor?", [
            "Ekrana bir eşya ve tahmini değeri gelir. Gerçek değeri gizlidir ve tahminden sapabilir.",
            "Bir kişiye değerin hangi aralıkta olduğu gösterilir. Paylaşabilir ya da blöf yapabilir.",
            "\"+10\" ile teklifi artır. Son teklifi veren, başkası teklif verene kadar tekrar teklif veremez.",
            "15 saniye yeni teklif gelmezse artırma kapanır.",
            "Değerin altında aldıysan +3, üstünde aldıysan -3.",
            "Üstünde satılırsa, değeri aşmayan (altında ya da tam değerinde) en yüksek teklifi veren +1 alır. Tam eşitse kimse puan almaz.",
        ], Medium),
        new(GameKind.FarkliEmoji, "Farklı Emoji", "Birinin emojisi farklı ama kendisi bilmiyor.", [
            "Herkes aynı emojiyi görür, sadece bir kişi benzer ama farklı bir emoji görür.",
            "Farklı olan, farklı olduğunu bilmez. Emojinin adını söylemek yasak!",
            "2 dakika soru sorun, sonra farklı olduğunu düşündüğün kişiye oy ver.",
            "Farklı olan en çok oyu alırsa ona oy verenler +1 alır.",
            "Bulunamazsa (eşitlik dahil) farklı olan +2 alır.",
        ], Simple),
        new(GameKind.SicakPaket, "Sıcak Paket", "Paketlerde gizli puanlar var: +2, -1, -2.", [
            "3 paket (Mavi, Kırmızı, Sarı) rastgele kişilere dağıtılır.",
            "Paketi ilk alan içini görür ve 15 saniye içinde başkasına göndermek zorundadır.",
            "Sonraki kişiler içini göremez; ister gönderir, ister elinde tutar.",
            "Sana gelen paketi 5 saniye geçmeden gönderemezsin.",
            "30 saniyeden uzun tutulan paketi başkası çalabilir; ilk basan alır.",
            "2 dakika dolunca elinde paket kalan, içindeki puanı alır.",
        ], Complex),
        new(GameKind.Ortaklik, "Ortaklık", "Paylaş mı, Çal mı? Güven her şeydir.", [
            "3 tur boyunca ikili eşleşirsiniz, tek sayıdaysanız her tur biri bekler.",
            "Eşinle 15 saniye konuş, sonra gizlice Paylaş ya da Çal seç.",
            "İkiniz de Paylaş: ikinize +1.",
            "Biri Çal, öbürü Paylaş: çalan +2, paylaşan -1.",
            "İkiniz de Çal: ikinize -2. Seçmezsen Paylaş sayılır.",
        ], Medium),
        new(GameKind.ElBombasi, "El Bombası", "Bomba kimde? Sadece tutan bilir.", [
            "Rastgele birine el bombası düşer; bunu sadece o görür.",
            "Bomba 60-120 saniye arasında rastgele bir anda patlar.",
            "Bomba eline geçince 5 saniye sonra başkasına gönderebilirsin.",
            "Bombayı elinde patlayan -2 alır, bombayı ona son gönderen +1 alır.",
        ], Simple),
        new(GameKind.Kaptan, "Kaptan", "Kaptan puanları dağıtır, siz onaylarsınız.", [
            "Önce bir kaptan seçmek için oy verin; kendine oy veremezsin. Eşitlikte kura çekilir.",
            "Kaptan, oyuncu sayısı kadar puanı istediği gibi dağıtır (kendine de verebilir).",
            "Diğerleri dağılımı gizlice Kabul ya da Reddet ile oylar. Eşitlikte kabul edilir.",
            "Kabul edilirse herkes payını alır.",
            "Reddedilirse kimse puan almaz ve kaptan -2 alır.",
        ], Complex),
        new(GameKind.SahteDedektor, "Sahte Dedektör", "Gerçek anı mı, uydurma mı?", [
            "Her tur bir anlatıcı seçilir; ekranında gizli bir emir çıkar.",
            "Emir ya \"GERÇEK BİR ANINI ANLAT\" ya da \"İLGİNÇ BİR ANI UYDUR\".",
            "Anlatıcı 45 saniye anlatır, diğerleri sorularla sıkıştırır.",
            "Sonra İNANDIM ya da SAÇMALIYOR seç. Doğru bilen +1 alır.",
            "Anlatıcı kandırdığı her kişi için +1 alır.",
        ], Medium),
        new(GameKind.Azinlik, "Azınlık", "Az olan kazanır.", [
            "20 saniye konuşun; blöf serbest.",
            "Sonra gizlice A, B ya da C seç ve telefonunu ters çevir.",
            "En az kişinin seçtiği seçeneği seçenler +2 alır.",
            "Eşit derecede az seçilen seçeneklerin hepsi kazanır. Herkes aynıysa herkes +2.",
        ], Simple),
        new(GameKind.Soygun, "Soygun", "Birlikte mi soyalım, yoksa ihanet mi?", [
            "1 dakika konuşun, sonra gizlice Katıl ya da Sabote Et seç.",
            "Herkes katılırsa herkes +1.",
            "Tek kişi sabote ederse o +3 alır, diğerleri 0.",
            "İki veya daha fazla kişi sabote ederse sabote edenler -1, diğerleri 0. Seçmezsen Katıl sayılır.",
        ], Simple),
        new(GameKind.ParmakIzi, "Parmak İzi", "Lamba yanınca bas. Erken basan iz bırakır.", [
            "Sorgu lambası karanlıkta bekler ve rastgele bir anda yanar.",
            "Lamba yanınca ekrana bas. En hızlı basan +1 alır.",
            "Lamba yanmadan basan parmak izi bırakır: −1.",
            "3 tur oynanır, puanlar toplanır.",
        ], Simple),
        new(GameKind.LiderAvi, "Final: Lider Avı", "Lider anlatır, siz ona ne kadar güvendiğinizi puanla gösterirsiniz.", [
            "En yüksek puanlı oyuncu anlatıcıdır; eşitlik varsa liderler sırayla anlatır.",
            "Anlatımdan önce puanından istediğin kadarını gizlice ortaya koy (0 da olur).",
            "Lider ya gerçek bir anısını anlatır ya da uydurur; 60 saniye sorgulayın.",
            "Sonra İNANDIM ya da SAÇMALIYOR seç.",
            "Doğru bilirsen koyduğun kadar kazanırsın. Yanılırsan koyduğunu kaybedersin ve o puan lidere geçer.",
        ], Complex),
        new(GameKind.SonKasa, "Final: Son Kasa", "Ortak kasa: paylaş ya da kaç.", [
            "Puanından istediğin kadarını gizlice kasaya koy (0 da olur). Sadece toplam görünür.",
            "1 dakika konuşun, sonra gizlice Paylaş ya da Kaç seç.",
            "Herkes paylaşırsa herkes koyduğunun 2 katını geri alır.",
            "Tek kişi kaçarsa kasanın tamamı onun olur.",
            "İki veya daha fazla kişi kaçarsa kasa yanar, herkes koyduğunu kaybeder. Seçmezsen Paylaş sayılır.",
        ], Complex),
        new(GameKind.SonTetik, "Final: Son Tetik", "Bir tur daha mı, yoksa dur mu?", [
            "Her tur herkes gizlice Devam ya da Dur seçer. Seçmezsen Dur sayılır.",
            "Devam edenler için tetik çekilir; patlamazsa her biri +1 biriktirir.",
            "Duran, biriktirdiği puanı garantiler ve oyundan çıkar.",
            "10 hazneli silahta tek mermi var: patlama şansı her tur artar (1/10, 1/9 ... 1/1).",
            "Patladığında devam edenler biriktirdiği her şeyi kaybeder.",
        ], Medium),
    }.ToDictionary(i => i.Kind);

    public static GameInfo Get(GameKind kind) => Infos[kind];
}
