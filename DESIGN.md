# CASE:CON — Tasarım İncili: "Sorgu Odası"

> Her ekran, bir sorgu dosyasından bir sayfadır.

## 1. Hikâye

Büyük bir vurgun ters gitti. Masadaki herkes **şüpheli**; kimin kimi sattığını kimse bilmiyor.
Hepsi aynı **sorgu odasına** alındı. Odayı yöneten **Müfettiş**, bir dizi **sorgu** (mini oyun) yapıyor.
Her sorgu bir **dosya** açar, sonunda **delil panosuna** puanlar asılır. Serinin sonunda **hüküm** okunur.

| Oyundaki şey | Hikâyedeki karşılığı |
|---|---|
| Oda / lobi | Sorgu odası. Oda kodu = **DOSYA NO** |
| Oyuncular | **Şüpheliler** (sabıka fotoğrafı/polaroid) |
| Oda kurucusu | Kurucu (davayı açan) |
| Seri | **Dava** (`CaseNo.Case`, ör. "DAVA 1987/KRAL") |
| Her mini oyun | **Sorgu N/M**, kendi dosya numarasıyla (`CaseNo.Of(n)`) |
| Kural ekranı | **Brifing**: Müfettiş'in daktiloyla yazılmış notu + kurallar "madde madde" |
| Puan tablosu | **Delil panosu**: polaroidler + puan |
| Seri sonu | **Hüküm**: damgalar ("SERBEST", "ŞÜPHELİ", …) |
| Gizli bilgi | **Manila klasör**, "GİZLİ" sekmesi |

Mini oyunların kendi "nesnesi" (prop) var — iskelet aynı, nesne değişir:

| Oyun | Nesne / sahne |
|---|---|
| Takma Ad | Manila klasörde seçilecek kimlik kartları, takma ad kartı, masadaki takma adlar panosu |
| Açık Artırma | El konulan eşya — **lot etiketi** / delil poşeti |
| Farklı Emoji | **Teşhis sırası** (lineup) |
| Sıcak Paket | **Şüpheli paket** — koli bandı, kargo etiketi |
| Ortaklık | İki ayrı hücre, **ifade formu** (mahkûm ikilemi) |
| El Bombası | Delil masasındaki **bomba**, kırmızı tel |
| Kaptan | **Elebaşı** rozeti |
| Sahte Dedektör | **Poligraf** — dot-matrix (Doto) ekran + iğne çizgisi |
| Azınlık | **Jüri** oy pulları |
| Soygun | **Kat planı / plan** (mavi kopya) |
| Parmak İzi | Karanlık odada **sorgu lambası**; erken basan kırmızı "ERKEN" + parmak izi kaydı |
| Lider Avı (final) | Baş şüpheli dosyası |
| Son Kasa (final) | **Delil kasası** kadranı (Doto ekran) |
| Son Tetik (final) | Masadaki **revolver**, 10 hazne |

### Ton
- Müfettiş kuru, kısa, hafif alaycı. Bir cümle. Asla uzun paragraf yok.
- Örnek: "Herkes bir takma adla konuşacak. Gerçek isimler bende kalsın." / "Bu eşya emanetten çıktı. Değerini bilen var mı, yoksa hepiniz mi rol yapıyorsunuz?"
- Kurallar **değişmez**; hikâye yalnızca çerçeve ve tondur. Puan her zaman **"puan"**dır, asla para değildir.
- Kural metinleri sunucudan gelir (GameCatalog) — onlara dokunma. Hikâye satırları istemcide.

## 2. Renk (her rengin tek görevi var)

| Token | Hex | Görev |
|---|---|---|
| `Theme.Bg` | #F2EDE4 | Sayfa (altında `paper_bg.jpg` dokusu) |
| `Theme.Paper` | #FBF8F2 | Kâğıt sayfa / kart |
| `Theme.Manila` | #E8D9B5 | **Sadece** gizli bilgi klasörü |
| `Theme.Ink` | #1C1B19 | Metin, ana butonlar (mürekkep) |
| `Theme.Redact` | #0D0D0D | Karartma çubukları |
| `Theme.Signal` | #E1251B | **Sadece** tehlike / ihanet / suçlama / patlama / süre bitiyor |
| `Theme.Seal` | #7E1A16 | Koyu kırmızı mürekkep: kâğıt kenarındaki lekeler (`Ui.Stain`, `Ui.Stained`, `stain_a…e.png`) ve giriş ekranındaki "Açık dosya" kartı. Çizgi, yazı, mühür bu renge boyanmaz |
| `Theme.Blue` | #2F4A6D | Sakin bilgi, "sen", onay |
| `Theme.Success` | #2E6B4A | Artı puan |
| Oyuncu renkleri | `Theme.PlayerColor(i)` | Mürekkep tonları; polaroid fotoğrafı ve nokta |

Kurallar:
- Parlak kırmızıyı (`Signal`) dekor için kullanma. Oyunda kırmızı gördüysen bir şey **kötü** gidiyor.
- Koyu kırmızı lekeler süstür, anlam taşımaz: kartın ya da ekranın kenarından taşar, kenar keser. Giriş ekranı lekenin asıl sahnesi: kapakta 5–6, formda 3 (beş çeşit: `stain_a` büyük leke, `b` sürtme, `c` küçük sıçrama, `d` ince püskürtme, `e` akmış damla; masa köşesindeki büyük sürtme sayfalar kayarken yerinde durur). Lobide en fazla 2, oyunlarda en fazla 1 (sakin kâğıtlarda: defter, kayıt, liste). Gizli klasöre, tehlike anlarına (bomba, tetik) ve metnin üstüne konmaz.
- Rol/takım bilgisini **asla** ekranın arka plan rengiyle verme (masadan görünür). Gizli klasör herkeste aynı görünür.
- Gradient, glassmorphism, mor, neon yok. Yuvarlak köşe yok (Radius 2–4).

## 3. Tipografi

| Font | Alias | Kullanım |
|---|---|---|
| Anton | `Theme.FontHead` / `Ui.Head()` | Başlıklar, büyük sayılar, hüküm, buton yazısı. **Her zaman BÜYÜK HARF** (`Ui.Upper`, tr-TR) |
| Darker Grotesque Medium / ExtraBold | `FontRegular` / `FontBold` / `Ui.Text()` | Gövde metni, oyuncu adları |
| Courier Prime | `FontType` / `Ui.Type()` / `Ui.CaseLabel()` | Daktilo: dosya etiketleri, Müfettiş satırları, deliller, küçük bilgiler |
| Special Elite | `FontStamp` / `Ui.StampMark()` | Lastik damga kelimeleri (GİZLİ, SUÇLU, ONAYLANDI) |
| Doto | `FontDot` / `Ui.Readout()` | **Sadece** hikâye içindeki makine ekranları: poligraf, kasa |

- Boyut farkı cesur olsun: başlık ≥ 3× gövde. Ağırlıklar uçlarda (Medium ↔ Anton).
- `Ui.Matrix()` artık Anton'a gider (eski çağrılar için); yeni kodda `Ui.Head()` kullan.
- `→` karakterini Courier/Special Elite'de kullanma (glif yok). `▸ · — “ ”` var.
- Emoji: sadece oyun içi nesne olarak (bomba, eşya). İkon/dekor olarak emoji kullanma.

## 4. Bileşenler (`Views/Common/Ui.cs`, `Dossier.cs`)

| Bileşen | Ne zaman |
|---|---|
| `Ui.Card` | Kâğıt sayfa: kırık beyaz, ince kenar, keskin köşe, hafif gölge |
| `Ui.Folder(content, tab, caption)` / `Ui.SecretCard` | Kişiye özel bilgi |
| `Ui.HoldReveal(secret)` | Masadan bir bakışta sızabilecek kimlik/rol bilgisi: basılı tutunca açılır |
| `Ui.Button` | Ana eylem: mürekkep dolgulu blok, Anton yazı |
| `Ui.Secondary` / `Ui.Ghost` | İkincil eylemler |
| `Ui.StampButton(text, onTap, ink)` | Kesin, tek seferlik karar (oy ver, kilitle, suçla). Suçlama/ihanet ise `Theme.Signal` |
| `Ui.StampMark(text, ink)` + `Anim.StampIn` | Ekrana inen damga (sonuç, hüküm) |
| `Ui.Polaroid(player, width, tilt, caption)` | Şüpheli gösterimi (lobi, pano, hedef seçimi) |
| `Ui.Tilt(i)` | Elle yerleştirilmiş gibi küçük, sabit eğimler |
| `Ui.CaseLabel` | "DOSYA NO · 0427" türü küçük daktilo etiketleri |
| `Ui.Narrator(line)` | Müfettiş'in tek satırı (daktiloyla yazılır) |
| `Ui.Redaction(w)` | Karartılmış satır (gizli/açıklanmamış bilgi) |
| `Ui.Rule()` | İnce çizgi (form satırı) |
| `Ui.Pill` | Daktilo etiketi (keskin köşe) |
| `Ui.PaperBackground()` | Sayfa dokusu (RoomPage/HomePage'de var) |

Yerleşim: Sayfalar dosya sayfası gibi — üstte `CaseLabel`, büyük Anton başlık, ince çizgiler, solda hizalı form düzeni.
Tek tip kart yığınlarından kaçın: liste satırları kartsız, `Ui.Rule()` ile ayrılmış form satırları olabilir.

## 5. Hareket, ses, titreşim

- İmza anlar (efekt burada yoğun): **sırrın açılması**, **suçlama / patlama**, **puan sayımı**. Geri kalan her şey sade.
- `Anim.StampIn` — damga iner (ölçek 1.6 → 0.94 → 1, ~260 ms) + `SfxKind.Stamp` + tık.
- `Anim.SlideIn` — kâğıt aşağıdan kayar, eğimi oturur.
- `Anim.TypeOut` — daktilo yazımı (Müfettiş satırları, açıklanan bilgiler).
- Mevcut: `Pop`, `Pulse`, `ShakeOnce`, `Flash`, `CountTo`, `StartBombShake`, `FlipIn`, `Enter`.
- Çizgi film zıplaması yok; hareketler keskin ve kısa.
- Ses: `Sfx.Play(SfxKind.X)` — Tap, Stamp, Type, Bell, Paper, Tick, Alarm, Boom, Click, Bang, Count, Good, Bad, Gavel.
  Ses kapalıysa sessizce hiçbir şey yapmaz. Hiçbir bilgi **yalnızca** ses ya da titreşimle verilmez.

## 6. Yapma listesi
- Mor, gradient, cam efekti, neon, yuvarlak kartlar, her yerde aynı kart.
- Emoji'yi ikon olarak kullanmak.
- Parlak kırmızıyı (`Signal`) süs olarak kullanmak; koyu kırmızıyı (`Seal`) leke dışında oyun içinde kullanmak.
- Para ve kumar dili: "$", "₺", "bahis" yok. Açık Artırma'da eşya değerleri birimsiz sayıdır; finallerde "puanını ortaya koy" denir.
- Kural metnini değiştirmek.

## 7. Ekran boyutları (sadece dikey)

- Uygulama sadece **dikey** çalışır (Android aktivitesi kilitli).
- Her ekran ~**412 birim genişliğinde** mantıksal bir kâğıda tasarlanır. `ScaleLayout` (Views/Common) bu kâğıdı
  cihaza göre **bütün halinde** ölçekler: küçük telefonda 0.8'e kadar küçülür, büyük telefonda 1.12'ye kadar büyür;
  kısa ekranda da biraz küçülür. Tablet / geniş pencerede kâğıt ortada durur (en fazla 520 birim), kenarlarda doku görünür.
  Yani sabit sayılar (font, yükseklik) serbest — ama **mantıksal yükseklik 600–920 arası değişir**, buna göre:
  - Her ekran kaydırılabilir olmalı (bir `ScrollView` içinde); hiçbir şey ekran dışında kaybolmamalı.
  - Sabit **genişlik** yerine `Grid` yıldız sütunları; yan yana 3'ten fazla buton koyma.
  - 412 birimden geniş sabit bir şey koyma (kenar boşlukları dahil).
- Sistem çubukları: `ScaleLayout` `SafeAreaEdges.All` ile çentik / durum çubuğu / gezinme çubuğu / klavye dışında kalır.
- Telefonun "büyük yazı" ayarı gövde ve daktilo metnini büyütür; **Anton başlıklar, damgalar, Doto ekranlar ve butonlar
  büyümez** (`Ui.Head`, `Ui.Readout`, `Ui.StampMark`, `Ui.Button`, `Ui.StampButton` bunu kendisi yapar). Kendi `Label`'ını
  büyük afiş yazısıyla kuruyorsan `Ui.Fixed(label, size)` kullan.
- Kontrol turu: `powershell -File tools/screen_sizes.ps1` uygulamayı 7 boyutta açar (320×568 … tablet, büyük yazı)
  ve ana sayfa + bütün demo sahnelerinin görüntüsünü alır. Yeni ekran ya da oyun eklenince bu turu çalıştır.
