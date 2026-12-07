using System.Collections.Concurrent;
using MegaCrit.Sts2.Core.Logging;

namespace Sts2LogShare;

/// <summary>
/// Collects this game's log lines, numbered, for sharing.
///
/// The game already offers what's needed: every Logger forwards each line it prints to the static
/// event Log.LogCallback (Logger's constructor subscribes Log.InvokeGlobalLogCallback). So capture
/// is one event subscription, no patching. The event fires inside the logger's lock and maybe off
/// the main thread, so lines are only queued here and numbered later on the main thread.
///
/// WHAT IS KEPT. The full log runs to about 200,000 lines a session, mostly VeryDebug noise. Kept:
/// everything at Info and above, plus Debug lines from the co-op sync systems (action queue,
/// Steam connection, lobbies, the per-screen synchronizers). That came to about 50,000 lines and
/// 7 MB in a four-hour session, and it covers what every co-op bug so far was found from.
///
/// Times are UTC so two players in different time zones line up.
/// </summary>
internal static class Capture
{
    /// <summary>Identifies this launch of the game. Partners use it to spot a restart.</summary>
    internal static readonly uint SessionId = (uint)Random.Shared.Next(1, int.MaxValue);

    internal static readonly DateTime SessionStart = DateTime.Now;

    private const int MaxLines = 300_000;

    private static readonly string[] DebugContexts =
    {
        "[ActionQueueSynchronizer]", "[ActionExecutor] Executing", "[SteamClient]", "[SteamHost]",
        "[RunLobby]", "[StartRunLobby]", "[LoadRunLobby]", "[CombatStateSynchronizer]",
        "[PlayerChoiceSynchronizer]", "[RewardsSetSynchronizer]", "[EventSynchronizer]",
        "[MapSelectionSynchronizer]", "[RestSiteSynchronizer]", "[TreasureRoomRelicSynchronizer]",
        "[ActChangeSynchronizer]",
    };

    private static readonly ConcurrentQueue<string> _incoming = new();
    private static readonly List<string> _lines = new();
    private static int _trimmed;

    /// <summary>Number of the newest line. Lines are numbered from 1.</summary>
    internal static int LastSeq => _trimmed + _lines.Count;

    /// <summary>Number of the oldest line still held (older ones are dropped past 300,000).</summary>
    internal static int FirstSeq => _trimmed + 1;

    internal static void Start() => Log.LogCallback += OnLog;

    private static void OnLog(LogLevel level, string text, int skipFrames)
    {
        try
        {
            if (Wanted(level, text))
                _incoming.Enqueue($"{DateTime.UtcNow:HH:mm:ss.fff} [{Name(level)}] {Redact.Text(text)}");
        }
        catch { /* never let logging throw */ }
    }

    private static bool Wanted(LogLevel level, string text)
    {
        // The message bus describing our own traffic. Our own [Sts2LogShare] lines are kept.
        if (text.Contains("Sts2LogShare") && !text.StartsWith("[Sts2LogShare]")) return false;
        return level switch
        {
            LogLevel.Info or LogLevel.Warn or LogLevel.Error or LogLevel.Load => true,
            LogLevel.Debug => DebugContexts.Any(text.StartsWith),
            _ => false,
        };
    }

    private static string Name(LogLevel level) => level switch
    {
        LogLevel.VeryDebug => "VERYDEBUG",
        LogLevel.Debug => "DEBUG",
        LogLevel.Info => "INFO",
        LogLevel.Warn => "WARN",
        LogLevel.Error => "ERROR",
        LogLevel.Load => "LOAD",
        _ => level.ToString().ToUpperInvariant(),
    };

    /// <summary>Numbers the lines queued since the last call. Main thread only.</summary>
    internal static void Drain()
    {
        while (_incoming.TryDequeue(out var line)) _lines.Add(line);
        if (_lines.Count > MaxLines)
        {
            int drop = _lines.Count - MaxLines + 10_000;
            _lines.RemoveRange(0, drop);
            _trimmed += drop;
        }
    }

    /// <summary>Line number <paramref name="seq"/>. Main thread only.</summary>
    internal static string Get(int seq) => _lines[seq - 1 - _trimmed];
}

/// <summary>Takes the Windows/Mac user folder out of shared text, so file paths don't carry your account name.</summary>
internal static class Redact
{
    private static readonly string[] _home = Homes();

    private static string[] Homes()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home) || home.Length < 4) return Array.Empty<string>();
        return new[] { home, home.Replace('\\', '/') }.Distinct().ToArray();
    }

    internal static string Text(string text)
    {
        foreach (var h in _home)
            if (text.Contains(h, StringComparison.OrdinalIgnoreCase))
                text = text.Replace(h, "~", StringComparison.OrdinalIgnoreCase);
        return text;
    }
}
