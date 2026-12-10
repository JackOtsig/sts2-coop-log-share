using System.Reflection;
using HarmonyLib;
using StsLogger = MegaCrit.Sts2.Core.Logging.Logger;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace Sts2LogShare;

/// <summary>
/// Co-op Log Share: each player's game log is copied to the other players while you play.
///
/// WHY. Co-op bugs happen between two games, and so far they've been debugged from one side only,
/// because getting the other player's log file afterwards rarely happens. With this mod, everyone
/// ends up with a folder per session (logs/coop/&lt;start time&gt;/) holding a timestamped file for
/// each player, and F8 fetches a partner's complete log files on demand.
///
/// HOW, in short: Capture collects lines from the game's own global log event; Share streams them
/// to each partner in numbered, compressed batches and catches up after a drop; FullLog sends whole
/// files when asked. Nothing here touches game state, so it can't cause a desync, and it keeps its
/// packets apart from the game's own, so players with and without it can play together (see Net.cs).
/// </summary>
[ModInitializer(nameof(Initialize))]
public static class Main
{
    public const string ModId = "Sts2LogShare";
    public const string Version = "0.4.1";
    public const string VerifiedAgainstGameVersion = "0.111.1";

    public static StsLogger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        try
        {
            new Harmony(ModId).PatchAll(Assembly.GetExecutingAssembly());
            Capture.Start();
            Share.Start();
            Logger.Info($"{ModId} {Version} initialised. In co-op, logs are shared into logs/coop; " +
                        "F8 (or the key chosen in SSMM) fetches your partner's full log.");
        }
        catch (Exception ex)
        {
            Logger.Error($"{ModId} failed to initialise: {ex}");
        }
    }
}
