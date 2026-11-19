namespace ProjectTrust.Server.Games.Data;

public sealed record AuctionItem(string Emoji, string Name, int Value);

public sealed record EmojiPair(string Common, string Odd);

/// <summary>Static content pools used by the games.</summary>
public static class GamePools
{
    public static readonly IReadOnlyList<string> Nicknames =
    [
        "Kartal", "Tilki", "Baykuş", "Kaplan", "Yunus", "Karga", "Ceylan", "Panter", "Şahin", "Vaşak",
        "Kunduz", "Atmaca", "Aslan", "Kurt", "Ayı", "Sincap", "Kirpi", "Leylek", "Martı", "Geyik",
        "Bukalemun", "Penguen", "Ahtapot", "Flamingo", "Akrep", "Çakal", "Doğan", "Engerek", "Kobra", "Puma",
        "Sırtlan", "Turna", "Yarasa", "Karakulak", "Samur", "Gelincik", "Kumru", "Serçe", "Kertenkele", "Kuzgun",
    ];

    /// <summary>Hidden values are multiples of 10.</summary>
    public static readonly IReadOnlyList<AuctionItem> AuctionItems =
    [
        new("🎻", "Antika Keman", 1200), new("⌚", "Kol Saati", 450), new("🖼️", "Yağlı Boya Tablo", 900),
        new("📻", "Eski Radyo", 180), new("🎸", "Elektro Gitar", 650), new("🧸", "Koleksiyon Ayıcık", 90),
        new("💍", "Gümüş Yüzük", 320), new("📷", "Film Makinesi", 270), new("🏺", "Seramik Vazo", 140),
        new("🎮", "Retro Oyun Konsolu", 230), new("🪑", "Ahşap Sandalye", 70), new("🛵", "Eski Motorlu Bisiklet", 1450),
        new("🕰️", "Duvar Saati", 210), new("👟", "Koleksiyon Spor Ayakkabı", 380), new("📚", "İlk Baskı Kitap", 560),
        new("🧳", "Deri Bavul", 160), new("🎨", "Boya Seti", 60), new("🔭", "Teleskop", 520),
        new("🎧", "Kablosuz Kulaklık", 250), new("🪕", "Bağlama", 300), new("🏆", "Gümüş Kupa", 780),
        new("💎", "Küçük Pırlanta", 1350), new("🪆", "Matruşka Seti", 80), new("🗿", "Taş Heykel", 990),
        new("🧥", "Deri Ceket", 420), new("🎹", "Dijital Piyano", 1050), new("🕶️", "Marka Güneş Gözlüğü", 190),
        new("⚱️", "Bakır Güğüm", 110), new("🛹", "Kaykay", 130), new("🎲", "Fildişi Tavla", 870),
        new("🪔", "Antika Lamba", 340), new("🧭", "Pirinç Pusula", 150),
    ];

    public static readonly IReadOnlyList<EmojiPair> EmojiPairs =
    [
        new("🐶", "🐺"), new("🍕", "🍔"), new("☕", "🍵"), new("🚗", "🚕"), new("🐱", "🐯"),
        new("🍎", "🍐"), new("⚽", "🏀"), new("🌙", "⭐"), new("🐴", "🦓"), new("🍋", "🍊"),
        new("🐭", "🐹"), new("🚲", "🛵"), new("🍩", "🍪"), new("🐸", "🐢"), new("🌹", "🌷"),
        new("🍦", "🍧"), new("🦁", "🐻"), new("✈️", "🚁"), new("🍇", "🫐"), new("🐧", "🦆"),
        new("🎸", "🎻"), new("🍺", "🍷"), new("🌲", "🌴"), new("🐮", "🐷"), new("🏠", "🏰"),
        new("☀️", "🌤️"), new("🍌", "🌽"), new("🦋", "🐝"), new("🎂", "🧁"), new("🐬", "🐳"),
    ];
}
