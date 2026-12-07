using System.Text;
using Godot;

namespace Sts2LogShare;

/// <summary>
/// The session folder: logs/coop/&lt;when this game started&gt;/, one file per player, yours marked
/// "(me)". Created the first time you're in a co-op game, so solo play leaves nothing behind.
/// </summary>
internal static class Files
{
    private static string? _folder;
    private static readonly Dictionary<string, StreamWriter> _writers = new();
    private static int _ownWritten;

    internal static string Folder =>
        _folder ??= Path.Combine(ProjectSettings.GlobalizePath("user://logs/coop"),
                                 Capture.SessionStart.ToString("yyyy-MM-dd HH.mm.ss"));

    /// <summary>Shown to players: the folder relative to the game's data folder.</summary>
    internal static string ShortFolder => $"logs/coop/{Capture.SessionStart:yyyy-MM-dd HH.mm.ss}";

    internal static bool Started { get; private set; }

    internal static void Start() => Started = true;

    /// <summary>Copies any new lines of your own into your file.</summary>
    internal static void WriteOwn(string myName)
    {
        if (!Started) return;
        var writer = Writer($"{myName} (me)", () =>
            $"# Co-op Log Share {Main.Version}: {myName} (this computer). Times are UTC.");
        int from = Math.Max(_ownWritten + 1, Capture.FirstSeq);
        for (int seq = from; seq <= Capture.LastSeq; seq++) writer.WriteLine(Capture.Get(seq));
        _ownWritten = Capture.LastSeq;
    }

    internal static void WritePartner(string name, IEnumerable<string> lines)
    {
        var writer = Writer(name, () => $"# Co-op Log Share {Main.Version}: {name}'s game, as received. Times are UTC.");
        foreach (var line in lines) writer.WriteLine(line);
    }

    internal static void NotePartner(string name, string note) =>
        WritePartner(name, new[] { $"# ---- {note} ----" });

    internal static string SaveWhole(string name, string fileName, byte[] content)
    {
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, Safe($"{name} full log - {fileName}"));
        File.WriteAllBytes(path, content);
        return path;
    }

    internal static void Flush()
    {
        foreach (var w in _writers.Values)
        {
            try { w.Flush(); } catch { /* disk hiccup: try again next tick */ }
        }
    }

    private static StreamWriter Writer(string name, Func<string> header)
    {
        string file = Safe(name) + ".log";
        if (_writers.TryGetValue(file, out var w)) return w;

        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, file);
        bool fresh = !File.Exists(path);
        w = new StreamWriter(new FileStream(path, FileMode.Append, System.IO.FileAccess.Write, FileShare.ReadWrite),
                             new UTF8Encoding(false));
        if (fresh) w.WriteLine(header());
        _writers[file] = w;
        return w;
    }

    private static string Safe(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim();
        return cleaned.Length == 0 ? "player" : cleaned;
    }
}
