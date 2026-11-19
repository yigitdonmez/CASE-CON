using ProjectTrust.Server.Games.Core;
using ProjectTrust.Server.Games.Finals;
using ProjectTrust.Server.Games.Middle;
using ProjectTrust.Shared;

namespace ProjectTrust.Server.Games;

public static class GameFactory
{
    public static IMiniGame Create(GameKind kind) => kind switch
    {
        GameKind.TakmaAd => new TakmaAdGame(),
        GameKind.AcikArtirma => new AcikArtirmaGame(),
        GameKind.FarkliEmoji => new FarkliEmojiGame(),
        GameKind.SicakPaket => new SicakPaketGame(),
        GameKind.Ortaklik => new OrtaklikGame(),
        GameKind.ElBombasi => new ElBombasiGame(),
        GameKind.Kaptan => new KaptanGame(),
        GameKind.SahteDedektor => new SahteDedektorGame(),
        GameKind.Azinlik => new AzinlikGame(),
        GameKind.Soygun => new SoygunGame(),
        GameKind.ParmakIzi => new ParmakIziGame(),
        GameKind.LiderAvi => new LiderAviGame(),
        GameKind.SonKasa => new SonKasaGame(),
        GameKind.SonTetik => new SonTetikGame(),
    };
}
