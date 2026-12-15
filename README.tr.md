<div align="center">

# CASE:CON

**Aynı masada oturan 4–8 arkadaş için blöf ve sorgu oyunu.**

Telefonun yalnızca sırlarını ve butonlarını taşır. Yalan, pazarlık ve sorgu yüz yüze, masada yapılır.

![Platformlar](https://img.shields.io/badge/platformlar-Android%20%7C%20Windows-1f1f1f)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
![Lisans](https://img.shields.io/badge/lisans-t%C3%BCm%20haklar%C4%B1%20sakl%C4%B1d%C4%B1r-b3261e)

[English](README.md) · Türkçe

<img src="docs/screenshots/home.png" width="230" alt="Giriş ekranı" />&nbsp;
<img src="docs/screenshots/lobby.png" width="230" alt="Lobi" />&nbsp;
<img src="docs/screenshots/auction.png" width="230" alt="Açık Artırma" />

</div>

## Nasıl oynanır?

Bir oyuncu oda açar, diğerleri QR kodu okutarak ya da oda kodunu yazarak katılır. Hesap açmak, üye olmak
gerekmez.

Bir **seri**, bir sorgu dosyası gibi ilerler:

1. Her zaman **Takma Ad** ile açılır: herkes gizlice bir takma ad yazar, masa kimin kim olduğunu çözmeye çalışır.
2. Ardından rastgele **ara sorgular** gelir. Kaç tane olacağını oda sahibi seçer, grubun sevmediği oyunları
   havuzdan çıkarabilir.
3. Her zaman üç **final** oyunundan biriyle biter. Finallerde geride kalanlar yetişmek için risk almak zorundadır.

Bütün hesaplar puanla yapılır. Telefon yalnızca sana ait olanı gösterir (ipucun, bomban, rolün); asıl oyun,
masanın karşısındakileri okumaktır.

## Oyunlar

| Oyun | Ne oluyor? |
|---|---|
| **Takma Ad** | Herkes gizli bir takma ad yazar. Konuşun, sonra her takma adı sahibiyle eşleştirin. |
| **Açık Artırma** | Emanetten çıkan bir eşya için teklif verin. Bir oyuncu gerçek değerin aralığını gizlice bilir; paylaşabilir, saklayabilir ya da blöf yapabilir. |
| **Farklı Emoji** | Herkes aynı emojiyi görür, biri hariç; o da bunu bilmez. Sorular sorun, farklı olanı oylayın. |
| **Sıcak Paket** | Üç paketin içinde +2, −1 ve −2 var. İçine yalnızca ilk sahibi bakar. Süre bitene kadar gönder, tut ya da çal. |
| **Ortaklık** | Üç tur boyunca ikili eşleşirsiniz: konuşun, sonra gizlice *Paylaş* ya da *Çal* seçin. |
| **El Bombası** | Bombanın kimde olduğunu yalnızca tutan bilir. Patlamadan önce elinden çıkar. |
| **Kaptan** | Puan havuzunu dağıtacak kaptanı seçin. Vaat edin, rüşvet verin, dağılımı kabul edin ya da reddedin. |
| **Sahte Dedektör** | Anlatıcıya ya gerçek bir anısını anlatması ya da bir anı uydurması söylenir. Masa oylar: *İnandım* mı, *Saçmalıyor* mu? |
| **Azınlık** | Gizlice A, B ya da C seç. En az seçilen seçenek kazanır. |
| **Soygun** | Soyguna katıl ya da sabote et. Tek sabotajcı hepsini alır; iki ya da daha fazlası her şeyi batırır. |
| **Parmak İzi** | Lamba rastgele bir anda yanar. En hızlı basan kazanır; erken basan parmak izi bırakır. |
| **Lider Avı** · final | Lider bir anı anlatır. Diğerleri doğru olup olmadığına puan koyar. |
| **Son Kasa** · final | Ortak kasaya puan koyun, sonra *Paylaş* ya da *Kaç*. Tek kaçan kasanın hepsini alır. |
| **Son Tetik** · final | On hazneli bir revolver. Devam ettikçe puan biriktir ya da patlamadan önce durup puanını güvenceye al. |

Kuralların tamamı: [`game_ideas.txt`](game_ideas.txt).

## Ekran görüntüleri

<div align="center">

<img src="docs/screenshots/rules.png" width="200" alt="Brifing" />&nbsp;
<img src="docs/screenshots/alias.png" width="200" alt="Takma Ad" />&nbsp;
<img src="docs/screenshots/hot-package.png" width="200" alt="Sıcak Paket" />&nbsp;
<img src="docs/screenshots/partnership.png" width="200" alt="Ortaklık sonucu" />

<img src="docs/screenshots/grenade.png" width="200" alt="El Bombası" />&nbsp;
<img src="docs/screenshots/captain.png" width="200" alt="Kaptan" />&nbsp;
<img src="docs/screenshots/fake-detector.png" width="200" alt="Sahte Dedektör sonucu" />&nbsp;
<img src="docs/screenshots/fingerprint.png" width="200" alt="Parmak İzi sonucu" />

<img src="docs/screenshots/last-vault.png" width="200" alt="Son Kasa sonucu" />&nbsp;
<img src="docs/screenshots/last-trigger.png" width="200" alt="Son Tetik" />&nbsp;
<img src="docs/screenshots/scoreboard.png" width="200" alt="Puan tablosu" />&nbsp;
<img src="docs/screenshots/series-end.png" width="200" alt="Seri sonu" />

</div>

## Özellikler

- **QR ile katılma:** Lobide bir QR kod görünür; diğer telefonlar okutunca doğrudan odaya girer.
- **Oda ayarları:** Oyun sayısı, oyun havuzu, tempo (hızlı / normal / rahat) ve başlamış seriye geç katılım.
- **İstenince kurallar:** Her oyun bir brifingle açılır; kurallar oyunun ortasında da yeniden açılabilir.
- **Yeniden bağlanma:** Telefonun bağlantısı koparsa ya da uygulama kapanırsa aynı koltuğa geri döner.
- **Botlar:** Oda sahibi bot ekleyebilir; tek kişi bütün bir seriyi deneyebilir.
- **Hileye kapalı:** Bütün kurallar, süreler ve puanlar sunucuda hesaplanır; telefonlara yalnızca kendi sırları gelir.

## İndirme

Android (APK) ve Windows (zip) sürümleri [Releases](https://github.com/yigitdonmez/CASE-CON/releases)
sayfasında.

- **Android:** APK'yı indir, sorulduğunda tarayıcına ya da dosya yöneticine kurulum izni ver.
- **Windows:** Zip'i aç, `CaseCon.exe`'yi çalıştır. Kurulum gerekmez.

Uygulama varsayılan olarak genel sunucuya bağlanır. Giriş ekranından kendi sunucunun adresini de girebilirsin.

## Kaynaktan derleme

[.NET 10 SDK](https://dotnet.microsoft.com/download) ve MAUI iş yükü gerekir
(`dotnet workload install maui`).

```powershell
dotnet run --project src/ProjectTrust.Server                       # oyun sunucusu, http://0.0.0.0:5000
dotnet build src/ProjectTrust.App -f net10.0-windows10.0.19041.0  # Windows uygulaması
dotnet build src/ProjectTrust.App -f net10.0-android               # Android uygulaması
dotnet test tests/ProjectTrust.Server.Tests                        # sunucu testleri
```

Yerel ağda oynamak için sunucuyu bir bilgisayarda çalıştırın ve uygulamada sunucu adresi olarak
`http://<bilgisayarın-ip'si>:5000` girin. Ayrıntılar: [`src/ProjectTrust.Server/README.md`](src/ProjectTrust.Server/README.md).

### Demo derlemesi (yalnızca geliştirme)

Demo, sunucu olmadan bütün ekranları sırayla gösterir. Normal derlemelere (Debug dahil) girmez, ayrıca derlenir:

```powershell
dotnet build src/ProjectTrust.App -f net10.0-windows10.0.19041.0 -p:Demo=true --artifacts-path $env:TEMP\casecon_demo
powershell -File tools/screen_sizes.ps1   # demo derlemesini kendisi yapar, her ekranı birkaç boyutta kaydeder
```

### Sunucuyu yayına alma

Sunucu, [Render](https://render.com) için bir `Dockerfile` ve `render.yaml` ile gelir
(**New → Blueprint** → bu depo). `PORT` ortam değişkenini okur; QR kodlar genel adres olarak
`Trust:PublicUrl` ayarını ya da Render'ın verdiği `RENDER_EXTERNAL_URL` değerini kullanır. Ücretsiz planda
sunucu 15 dakika trafik olmazsa uyur ve yaklaşık bir dakikada uyanır; uygulama bunu bekler.

## Proje yapısı

| Klasör | İçerik |
|---|---|
| `src/ProjectTrust.App` | .NET MAUI uygulaması (Android + Windows) |
| `src/ProjectTrust.Server` | ASP.NET Core + SignalR oyun sunucusu: bütün kurallar, süreler ve puanlar |
| `src/ProjectTrust.Shared` | Sunucu ile uygulamanın ortak sözleşmeleri |
| `tests/ProjectTrust.Server.Tests` | Sunucu testleri (oyun kuralları, odalar, hub) |
| `tools/` | Sesleri, lekeleri ve kâğıt dokusunu üreten betikler, ekran görüntüsü alma betiği |

Görsel kurallar [`DESIGN.md`](DESIGN.md) içinde. Projenin kod adı *ProjectTrust*.

## Telif hakkı

Telif hakkı © 2026 yigitdonmez. Tüm hakları saklıdır.

CASE:CON'un kaynak kodu, metinleri, görselleri ve tasarımı burada yalnızca incelenmek için yayımlanmıştır ve
herhangi bir lisans verilmez: yazılı izin olmadan kopyalanamaz, değiştirilemez, dağıtılamaz ve ticari amaçla
kullanılamaz. Oyunu [Releases](https://github.com/yigitdonmez/CASE-CON/releases) sayfasından indirip
oynayabilirsin.

Pakete dahil üçüncü taraf varlıklar kendi lisanslarını korur: yazı tipleri SIL Open Font License 1.1 ve Apache 2.0
([`licenses/fonts`](licenses/fonts)), ses efektleri CC0
([`CREDITS.txt`](src/ProjectTrust.App/Resources/Raw/sfx/CREDITS.txt)).
