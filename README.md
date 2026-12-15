<div align="center">

# CASE:CON

**A bluff and interrogation party game for 4–8 friends sitting around the same table.**

Your phone holds your secrets and your buttons. The lying, the bargaining and the questioning happen face to face.

![Platforms](https://img.shields.io/badge/platforms-Android%20%7C%20Windows-1f1f1f)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
![License](https://img.shields.io/badge/license-all%20rights%20reserved-b3261e)

English · [Türkçe](README.tr.md)

<img src="docs/screenshots/home.png" width="230" alt="Home screen" />&nbsp;
<img src="docs/screenshots/lobby.png" width="230" alt="Lobby" />&nbsp;
<img src="docs/screenshots/auction.png" width="230" alt="Auction game" />

</div>

> The game's text is in Turkish for now.

## How it plays

One player opens a room; everyone else joins by scanning a QR code or typing the room code. No accounts,
no sign-up.

A **series** works like an interrogation file:

1. It always opens with **Takma Ad**: everyone writes a secret alias, then the table tries to work out who
   is who.
2. A random set of **interrogation games** follows. The host picks how many and can leave out the ones the
   group doesn't like.
3. It always ends with one of three **finals**, where players behind on points have to take risks to catch up.

All scoring is in points. The phone only shows what belongs to you (your hint, your bomb, your role), so
the real game is reading the people across the table.

## Games

| Game | What happens |
|---|---|
| **Takma Ad** (Alias) | Everyone writes a secret alias. Talk it out, then match every alias to its owner. |
| **Açık Artırma** (Auction) | Bid on a seized item. One player secretly knows its real value range and can share it, hide it or bluff. |
| **Farklı Emoji** (Odd Emoji) | Everyone sees the same emoji except one player, who doesn't know it. Ask questions and vote out the odd one. |
| **Sıcak Paket** (Hot Package) | Three packages hold +2, −1 and −2. Only the first holder peeks. Pass, hold or steal until time runs out. |
| **Ortaklık** (Partnership) | Paired up for three rounds: talk, then secretly choose *Share* or *Steal*. |
| **El Bombası** (Grenade) | Only the holder knows they have the bomb. Pass it before it goes off. |
| **Kaptan** (Captain) | Elect a captain who splits the point pool. Promise, bribe and vote the split through or down. |
| **Sahte Dedektör** (Fake Detector) | The storyteller is told to share a true memory or invent one. The table votes: *believe* or *nonsense*. |
| **Azınlık** (Minority) | Pick A, B or C in secret. The least picked option wins. |
| **Soygun** (Heist) | Join the heist or sabotage it. One saboteur takes it all; two or more ruin it. |
| **Parmak İzi** (Fingerprint) | The lamp lights at a random moment. Fastest tap wins; tapping early leaves a fingerprint. |
| **Lider Avı** (Leader Hunt) · final | The leader tells a story. Everyone else bets points on whether it's true. |
| **Son Kasa** (Last Vault) · final | Put points in a shared vault, then *Share* or *Run*. One runner takes it all. |
| **Son Tetik** (Last Trigger) · final | A ten-chamber revolver. Stay in to keep collecting points, or stop and bank them before it fires. |

Full rules (in Turkish): [`game_ideas.txt`](game_ideas.txt).

## Screenshots

<div align="center">

<img src="docs/screenshots/rules.png" width="200" alt="Rules briefing" />&nbsp;
<img src="docs/screenshots/alias.png" width="200" alt="Takma Ad" />&nbsp;
<img src="docs/screenshots/hot-package.png" width="200" alt="Sıcak Paket" />&nbsp;
<img src="docs/screenshots/partnership.png" width="200" alt="Ortaklık results" />

<img src="docs/screenshots/grenade.png" width="200" alt="El Bombası" />&nbsp;
<img src="docs/screenshots/captain.png" width="200" alt="Kaptan" />&nbsp;
<img src="docs/screenshots/fake-detector.png" width="200" alt="Sahte Dedektör results" />&nbsp;
<img src="docs/screenshots/fingerprint.png" width="200" alt="Parmak İzi results" />

<img src="docs/screenshots/last-vault.png" width="200" alt="Son Kasa results" />&nbsp;
<img src="docs/screenshots/last-trigger.png" width="200" alt="Son Tetik" />&nbsp;
<img src="docs/screenshots/scoreboard.png" width="200" alt="Scoreboard" />&nbsp;
<img src="docs/screenshots/series-end.png" width="200" alt="End of series" />

</div>

## Features

- **Join by QR:** the lobby shows a QR code; other phones scan it and land straight in the room.
- **Room settings:** number of games, game pool, tempo (fast / normal / relaxed), and whether late
  players can join a running series.
- **Rules on demand:** every game opens with a briefing, and the rules sheet can be reopened mid-game.
- **Reconnects:** if a phone drops or the app is closed, it returns to the same seat.
- **Bots:** the host can add bots, so one person can try a whole series alone.
- **Fair by design:** every rule, timer and score lives on the server; phones only receive their own secrets.

## Download

Android (APK) and Windows (zip) builds are published on the
[Releases](https://github.com/yigitdonmez/CASE-CON/releases) page.

- **Android:** download the APK and allow installs from your browser or file manager when asked.
- **Windows:** unzip and run `CaseCon.exe`. No installation needed.

The app connects to a public server by default. You can point it at your own server from the home screen.

## Building from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) and the MAUI workload
(`dotnet workload install maui`).

```powershell
dotnet run --project src/ProjectTrust.Server                       # game server on http://0.0.0.0:5000
dotnet build src/ProjectTrust.App -f net10.0-windows10.0.19041.0  # Windows app
dotnet build src/ProjectTrust.App -f net10.0-android               # Android app
dotnet test tests/ProjectTrust.Server.Tests                        # server tests
```

To play on a local network, run the server on a computer and enter `http://<computer-ip>:5000` as the server
address in the app. More in [`src/ProjectTrust.Server/README.md`](src/ProjectTrust.Server/README.md) (Turkish).

### Demo build (development only)

The demo cycles through every screen without a server. It is left out of normal builds, Debug included,
and has to be built on its own:

```powershell
dotnet build src/ProjectTrust.App -f net10.0-windows10.0.19041.0 -p:Demo=true --artifacts-path $env:TEMP\casecon_demo
powershell -File tools/screen_sizes.ps1   # builds the demo itself and captures every screen at several sizes
```

### Hosting the server

The server ships with a `Dockerfile` and a `render.yaml` for [Render](https://render.com)
(**New → Blueprint** → this repository). It reads the `PORT` environment variable, and QR codes use
`Trust:PublicUrl` or Render's `RENDER_EXTERNAL_URL` as the public address. On the free plan the server sleeps
after 15 minutes without traffic and takes about a minute to wake up; the app waits for it.

## Project layout

| Folder | Contents |
|---|---|
| `src/ProjectTrust.App` | .NET MAUI app (Android + Windows) |
| `src/ProjectTrust.Server` | ASP.NET Core + SignalR game server: all rules, timers and scores |
| `src/ProjectTrust.Shared` | Contracts shared by the server and the app |
| `tests/ProjectTrust.Server.Tests` | Server tests (game rules, rooms, hub) |
| `tools/` | Scripts that generate the sounds, stains and paper texture, plus the screenshot runner |

Visual rules live in [`DESIGN.md`](DESIGN.md) (Turkish). The code name of the project is *ProjectTrust*.

## Copyright

Copyright © 2026 yigitdonmez. All rights reserved.

The source code, text, artwork and design of CASE:CON are published here for viewing only. No license is granted:
they may not be copied, modified, redistributed or used commercially without written permission.
You are welcome to download the builds from the [Releases](https://github.com/yigitdonmez/CASE-CON/releases)
page and play the game.

Bundled third-party assets keep their own licenses: the fonts are under the SIL Open Font License 1.1 and Apache 2.0
([`licenses/fonts`](licenses/fonts)), and the sound effects are CC0
([`CREDITS.txt`](src/ProjectTrust.App/Resources/Raw/sfx/CREDITS.txt)).
