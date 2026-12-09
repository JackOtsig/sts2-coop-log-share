using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Godot;
using ModMenu;
using Sts2Loc;

namespace Sts2LogShare;

/// <summary>
/// Co-op Log Share in SSMM. Every setting is this player's own: the first group decides what leaves
/// this computer, whatever the others have chosen, and nothing here touches the game itself.
/// SSMM (Slay the Spire Mod Menu) finds this class by its name, so nothing here needs it: public
/// properties are settings, and methods with a DisplayName are buttons in its Control Panel.
/// Without SSMM, the settings keep the values below.
/// </summary>
internal static class ModMenuPage
{
    internal enum Age
    {
        [Description("Never")] Never = 0,
        [Description("After a week")] Week = 7,
        [Description("After a month")] Month = 30,
        [Description("After 3 months")] ThreeMonths = 90,
    }

    // ------------------------------------------------------------------ what you share

    [Category("What you share")]
    [DisplayName("Share my log while playing")]
    [Description("When it's off, you still get the others' logs. Turning it back on also sends what they missed.")]
    public static bool ShareLive { get; set; } = true;

    [Category("What you share")]
    [DisplayName("Let others get my full log")]
    [Description("They can ask for it at any time during the lobby. You see a message when it's sent.")]
    public static bool ShareFullLog { get; set; } = true;

    [Category("What you share")]
    [DisplayName("Only share the current lobby")]
    [Description("When it's off, the others also get everything since you started the game, with solo play and earlier lobbies, and your full log comes with the one from before your last restart. Change it before you host or join.")]
    public static bool OnlyThisLobby { get; set; } = true;

    [Category("What you share")]
    [DisplayName("Include co-op details")]
    [Description("Actions, turn changes and connection events. Most desyncs can't be found without them. They're about four fifths of the shared log, and always in the full log.")]
    public static bool CoopDetails { get; set; } = true;

    // ------------------------------------------------------------------ getting full logs

    [Category("Full logs")]
    [DisplayName("Key to get everyone's full log")]
    public static Key FullLogKey { get; set; } = Key.F8;

    [Category("Full logs")]
    [DisplayName("Speed for sending mine (KB per second)")]
    [Description("Lower it if the game lags while your full log is being sent.")]
    [Range(50, 200), Setting(Step = 50)]
    public static int FullLogSpeed { get; set; } = 200;

    // ------------------------------------------------------------------ on this computer

    [Category("On this computer")]
    [DisplayName("Show messages on screen")]
    [Description("The lines at the top of the screen when a full log is asked for, sent or saved.")]
    public static bool ShowMessages { get; set; } = true;

    [Category("On this computer")]
    [DisplayName("Delete old shared logs")]
    [Description("Checked once each time you start the game, when you enter your first co-op run.")]
    public static Age DeleteAfter { get; set; } = Age.Never;

    // ------------------------------------------------------------------ buttons

    [DisplayName("Get everyone's full log")]
    [Description("Asks every player in your lobby who has this mod for their log of this lobby. The key in the settings does the same.")]
    [Action(BlockedBy = nameof(NobodyToAsk))]
    public static string GetFullLogs() => FullLog.Request();

    private static string? NobodyToAsk() =>
        Share.LivePeers().Count == 0 ? L.T("No partner with this mod is connected right now.") : null;

    [DisplayName("Open the shared logs folder")]
    [Action(BlockedBy = nameof(NothingShared))]
    public static string? OpenFolder()
    {
        if (NothingShared() is { } why) return why;
        OS.ShellOpen(Files.Root);
        return null;
    }

    private static string? NothingShared() => Directory.Exists(Files.Root) ? null : L.T("No logs have been shared yet.");

    [DisplayName("Delete earlier shared logs")]
    [Action(Confirm = "This deletes the shared logs of every earlier session, yours and the other players'. Logs from since you started the game are kept.",
            BlockedBy = nameof(NothingToDelete))]
    public static string DeleteEarlier()
    {
        // SSMM before 0.2 would run this without asking.
        if (MenuApi < 2) return L.T("Update SSMM to use this.");
        return L.F("Deleted the logs of {0} session(s).", Files.DeleteEarlier(DateTime.MaxValue));
    }

    private static string? NothingToDelete() => Files.Earlier().Any() ? null : L.T("There are no logs from earlier sessions.");

    /// <summary>Set by SSMM: what it can do. 0 without it.</summary>
    internal static int MenuApi { get; private set; }

    internal static string Translate(string english) => L.T(english);
}
