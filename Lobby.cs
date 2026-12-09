using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2LogShare;

/// <summary>
/// Where the current lobby starts in this game's log. Nothing from before that point is shared, so
/// solo play and earlier lobbies stay private, unless this player has chosen otherwise in SSMM.
///
/// The starting point is noted when the game creates the connection (hosting or joining). Dropping
/// out and coming back creates a new connection, but it's still the same lobby if it's the same run
/// with the same players and nothing else was played in between. Then the starting point stays, so
/// the lines from while someone was away still reach the others.
/// </summary>
[HarmonyPatch]
internal static class Lobby
{
    internal sealed record Start(int Seq, string Marker);

    private static readonly ConditionalWeakTable<INetGameService, Start> _starts = new();
    private static readonly MethodInfo? _state = AccessTools.PropertyGetter(typeof(RunManager), "State");
    private static string? _run;
    private static int _count;

    internal static Start? Current { get; private set; }

    /// <summary>The first line the others may have.</summary>
    internal static int FirstShared => Math.Max(Capture.FirstSeq, ModMenuPage.OnlyThisLobby ? Current!.Seq : 1);

    private static IEnumerable<MethodBase> TargetMethods() =>
        new[] { typeof(NetHostGameService), typeof(NetClientGameService) }.Select(t => t.GetConstructors().Single());

    [HarmonyPostfix]
    private static void Created(INetGameService __instance) => StartFor(__instance);

    private static Start StartFor(INetGameService service)
    {
        if (_starts.TryGetValue(service, out var start)) return start;
        Capture.Drain();
        // The marker line is how FullLog finds this point in godot.log.
        start = new Start(Capture.LastSeq + 1, $"Lobby starts here ({Capture.SessionId}-{++_count})");
        _starts.Add(service, start);
        Main.Logger.Info(start.Marker);
        return start;
    }

    /// <summary>A co-op run started or resumed on this connection. True if that makes it a new lobby.</summary>
    internal static bool Enter(INetGameService service)
    {
        string? run = _state?.Invoke(RunManager.Instance, null) is RunState state
            ? $"{state.Rng.StringSeed} {string.Join(",", state.Players.Select(p => p.NetId).Order())}"
            : null;
        if (Current is not null && run is not null && run == _run) return false;
        _run = run;
        Current = StartFor(service);
        return true;
    }

    /// <summary>A solo run started, so whatever comes next is a new lobby.</summary>
    internal static void Leave() => _run = null;
}
