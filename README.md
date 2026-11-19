# CASE:CON

Aynı masada oturan 4–8 arkadaş için blöf ve sorgu temalı parti oyunu. Telefonlar yalnızca gizli bilgileri ve
butonları gösterir; yalan, pazarlık ve sorgu masada yapılır. Her seri Takma Ad ile başlar, rastgele ara
sorgularla sürer ve bir finalle biter.

## Yapı

| Klasör | İçerik |
|---|---|
| `src/ProjectTrust.App` | .NET MAUI uygulaması (Android + Windows) |
| `src/ProjectTrust.Server` | ASP.NET Core + SignalR oyun sunucusu (bütün kurallar ve puanlar burada) |
| `src/ProjectTrust.Shared` | Sunucu ile uygulamanın ortak sözleşmeleri |
| `tests/ProjectTrust.Server.Tests` | Sunucu testleri |
| `tools/` | Ses, leke ve kâğıt dokusu üreten yardımcı betikler |

Oyun kuralları `game_ideas.txt`, görsel kurallar `DESIGN.md` içinde.

## Çalıştırma

```powershell
dotnet run --project src/ProjectTrust.Server        # sunucu, http://0.0.0.0:5000
dotnet build src/ProjectTrust.App -f net10.0-windows10.0.19041.0
dotnet test tests/ProjectTrust.Server.Tests
```

Ayrıntılar: `src/ProjectTrust.Server/README.md`.
