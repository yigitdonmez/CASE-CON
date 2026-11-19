# CASE:CON Sunucusu

Oyunun yetkili sunucusu (ASP.NET Core + SignalR). Tüm kurallar, süreler ve puanlar sunucuda hesaplanır;
telefonlar yalnızca kendi gizli bilgilerini görür ve buton basışlarını gönderir.

## Çalıştırma

```powershell
cd C:\Users\origin\Desktop\ProjectTrust
dotnet run --project src/ProjectTrust.Server
```

Sunucu `http://0.0.0.0:5000` adresini dinler (tüm ağ arayüzleri).
Kontrol: tarayıcıda `http://localhost:5000/health` → `{"status":"ok",...}`

Testler:

```powershell
dotnet test tests/ProjectTrust.Server.Tests
```

## Telefonlar nasıl bağlanır?

1. Bilgisayar ve telefonlar **aynı Wi‑Fi** ağında olmalı.
2. Bilgisayarın yerel IP adresini bulun: `ipconfig` → "IPv4 Address" (örn. `192.168.1.34`).
3. Uygulamada sunucu adresi olarak `http://192.168.1.34:5000` girin (SignalR hub: `/hub`).
4. Telefonun tarayıcısından `http://192.168.1.34:5000/health` açılıyorsa bağlantı hazırdır.

### QR ile katılma (IP yazmadan)

Lobide oda kodunun yanında bir QR kod görünür (dokununca büyür). Diğer telefonlar kendi kamerasıyla okutur;
açılan sayfadaki **UYGULAMADA AÇ** uygulamayı açar, oda kodu ve sunucu adresi hazır gelir (ad kayıtlıysa
doğrudan katılır). QR'daki adres sunucudan gelir (`/join-base`): bilgisayardan `localhost` ile bağlanılsa bile
bilgisayarın yerel ağ IP'si kullanılır. Sayfa: `/j/{KOD}`; uygulama bağlantısı: `casecon://join?code=…&server=…`.

Sunucu internete taşındığında `appsettings.json` içine genel adresi yazın, QR'lar onu kullanır:

```json
"Trust": { "PublicUrl": "https://trust.ornek.com" }
```

### Windows Güvenlik Duvarı

İlk çalıştırmada Windows izin isteyebilir; **Özel ağlar** için izin verin. İstek çıkmazsa
yönetici PowerShell'de 5000 portunu açın:

```powershell
New-NetFirewallRule -DisplayName "CASE:CON Sunucusu 5000" -Direction Inbound -Protocol TCP -LocalPort 5000 -Action Allow -Profile Private
```

Wi‑Fi ağınız "Ortak (Public)" olarak işaretliyse ya ağı "Özel" yapın ya da kurala `-Profile Any` verin.

## Tek telefonla deneme

Oda sahibi lobide **Bot Ekle** ile 3–7 bot ekleyebilir. Botlar her oyunda rastgele ama mantıklı hamleler
yapar ve kural/sonuç ekranlarında otomatik "Hazırım" sayılır; böylece tek kişi tüm seriyi deneyebilir.

## Yapı

| Klasör | İçerik |
| --- | --- |
| `Hosting/` | `GameHub` (SignalR), `HubRoomSender`, 200 ms'de bir odaları ilerleten `RoomTicker` |
| `Rooms/` | `RoomManager` (odalar + bağlantılar), `Room` (oda başına tek kilit), kişiye özel durum (`RoomStateBuilder`, `RoomOutbox`) |
| `Series/` | `SeriesRunner` (Intro → Oyun → Sonuçlar → Seri sonu), `SeriesPlanner`, `GameCatalog` (Türkçe kurallar) |
| `Games/` | Her mini oyun ayrı sınıf (`IMiniGame`), ortak faz/zamanlayıcı mantığı `MiniGameBase` içinde |

## Yeni oyun ekleme

Derleyici ve testler eksik kalan yeri söyler: `GameKind` üzerinden yapılan her `switch` tam kapsamlı olmak
zorunda (CS8509 hata), `GameRegistrationTests` da sunucu tarafını kontrol eder. Sıra:

1. **`Shared/Contracts.cs`** — `GameKind`'e değer; `XPhases` sınıfı (faz adları); `XView : GameViewDto` kaydı
   (`[JsonIgnore] public override GameKind Kind => GameKind.X;` satırıyla); `GameViewDto` üstüne
   `[JsonDerivedType(typeof(XView), "X")]`.
2. **`Server/Games/Middle/XGame.cs`** (final ise `Finals/`) — `MiniGameBase`'den türet:
   `OnStart` (ilk faz: `EnterPhase(faz, saniye)`), `OnAction` (hamleleri doğrula), `OnPhaseEnd` (sonraki faz,
   puanlama `Deltas[...]`, `Summary`, en sonda `Finish()`), `OnBotAct`, `CreateView` (oyuncuya özel görünüm;
   `PhaseEndsAt`/`PhaseSeconds` otomatik eklenir, süreleri istemciye ayrıca yazma).
3. **`GameFactory.cs`** — `GameKind.X => new XGame()`.
4. **`Series/GameCatalog.cs`** — `MiddleGames` ya da `Finals` listesine ekle; kurallar (`GameInfo`).
5. **İstemci** — `Views/Games/XGame.cs` (`GameViewBase<XView>`, DESIGN.md'deki bileşenlerle);
   `GameViews.Create`, `GameInfo.Title` ve `GameInfo.Story` (Müfettiş cümlesi) — derleyici bunları ister.
6. İsteğe bağlı ama önerilir: `Demo/DemoData.cs`'e sahneler, `tests/.../Games/XTests.cs`, `game_ideas.txt`.
7. Kontrol: `dotnet test tests/ProjectTrust.Server.Tests` ve ekran boyutu turu
   (`powershell -File tools/screen_sizes.ps1`, bkz. DESIGN.md §7).
