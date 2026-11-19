using ProjectTrust.Shared;

namespace ProjectTrust.App.Views.Common;

/// <summary>
/// Client-side display names for games and phases (Turkish).
/// The switches have no catch-all arm on purpose: a new GameKind that is missing here is a compile error (CS8509).
/// </summary>
public static class GameInfo
{
    public static string Title(GameKind? kind) => kind switch
    {
        GameKind.TakmaAd => "Takma Ad",
        GameKind.AcikArtirma => "Açık Artırma",
        GameKind.FarkliEmoji => "Farklı Emoji",
        GameKind.SicakPaket => "Sıcak Paket",
        GameKind.Ortaklik => "Ortaklık",
        GameKind.ElBombasi => "El Bombası",
        GameKind.Kaptan => "Kaptan",
        GameKind.SahteDedektor => "Sahte Dedektör",
        GameKind.Azinlik => "Azınlık",
        GameKind.Soygun => "Soygun",
        GameKind.ParmakIzi => "Parmak İzi",
        GameKind.LiderAvi => "Lider Avı",
        GameKind.SonKasa => "Son Kasa",
        GameKind.SonTetik => "Son Tetik",
        null => "Oyun",
    };

    /// <summary>The Müfettiş's one-line story framing for a game (tone only — never rules).</summary>
    public static string Story(GameKind? kind) => kind switch
    {
        GameKind.TakmaAd => "Herkes kendine bir takma ad yazacak. Gerçek isimler bende kalsın.",
        GameKind.AcikArtirma => "Bu eşya emanetten çıktı. Değerini bilen var mı, yoksa hepiniz mi rol yapıyorsunuz?",
        GameKind.FarkliEmoji => "Teşhis sırasına geçin. Biriniz yanlış fotoğrafa bakıyor ve haberi yok.",
        GameKind.SicakPaket => "Adresi belli olmayan paketler geldi. Kimse kucağında tutmak istemez, değil mi?",
        GameKind.Ortaklik => "Sizi ayrı hücrelere alıyorum. Ortağınız ne imzalayacak, hiç bilemeyeceksiniz.",
        GameKind.ElBombasi => "Delil masasında bir bomba var. Kırmızı teli kesmeyi kimse bilmiyor.",
        GameKind.Kaptan => "Her çetenin bir elebaşı vardır. Rozeti kime takacağınızı merak ediyorum.",
        GameKind.SahteDedektor => "Poligraf hazır. Makine yalanı bilmez; siz bilir misiniz, ona bakacağız.",
        GameKind.Azinlik => "Jüri toplandı. Bu odada kalabalığa uyan, genelde kaybeder.",
        GameKind.Soygun => "Kat planı masada. Planı herkes sever; sorun, plana sadık kalmak.",
        GameKind.ParmakIzi => "Lambayı söndürdüm. Yanınca en hızlı kim davranacak, erken kalkan parmak iz bırakır.",
        GameKind.LiderAvi => "Baş şüphelinin dosyası açıldı. Anlattığına inanmak sizin bileceğiniz iş.",
        GameKind.SonKasa => "Delil kasası mühürlenmek üzere. İçine ne koyduğunuzu yalnız kasa bilecek.",
        GameKind.SonTetik => "Masada on hazneli bir revolver var. Ne zaman kalkacağınızı siz seçin.",
        null => "Oturun. Sorgu başlıyor.",
    };

    public static GameKind? KindOf(GameViewDto? v) => v?.Kind;
}
