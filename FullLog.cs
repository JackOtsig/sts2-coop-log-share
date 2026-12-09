using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using Godot;
using Sts2Loc;

namespace Sts2LogShare;

/// <summary>
/// F8 (or the key chosen in SSMM): fetch every partner's complete log of the current lobby.
///
/// The partner sends their godot.log from the point where the lobby started (see Lobby), or a refusal
/// if they've turned this off. If they've chosen to share more than the lobby, it's the whole file plus
/// the newest older one: people often restart after something breaks, and then the log that saw it is
/// the older one. It's gzipped (about a tenth of the size) and sent in 48 KB pieces, at most one per
/// quarter second (about 190 KB/s, or slower if they've chosen that), so a 2-3 MB compressed log takes 10-20 seconds and doesn't crowd out
/// the game's own traffic. Received files are saved into the session folder.
/// </summary>
internal static class FullLog
{
    private const int ChunkSize = 48 * 1024;
    private const double GiveUpAfter = 60;

    private sealed class Outgoing
    {
        public ulong To;
        public uint Id;
        public string FileName = "";
        public List<byte[]> Chunks = new();
        public int Next;
        public double StalledSince = -1;
    }

    private sealed class Incoming
    {
        public string FileName = "";
        public byte[]?[] Parts = Array.Empty<byte[]?>();
        public int Got;
    }

    private static readonly ConcurrentQueue<Outgoing> _prepared = new();
    private static readonly List<Outgoing> _sending = new();
    private static readonly Dictionary<(ulong, uint), Incoming> _receiving = new();
    private static int _credit;             // bytes we may send now
    private static uint _nextId = (uint)Random.Shared.Next(1, 1 << 20);

    /// <summary>Returns what it told the player.</summary>
    internal static string Request()
    {
        string said;
        var peers = Share.LivePeers();
        if (peers.Count == 0)
        {
            Toast.Show(said = L.T("Co-op Log Share: no partner with this mod is connected right now."));
            return said;
        }
        foreach (var peer in peers)
            Share.Send(new Sts2LogShareFileRequestMessage { from = Share.Me, target = peer.NetId }, peer.NetId);
        string names = string.Join(" and ", peers.Select(p => p.Name));
        Toast.Show(said = L.F("Asking {0} for their full log...", string.Join(L.T(" and "), peers.Select(p => p.Name))));
        Main.Logger.Info($"Asked {names} for their full log of this lobby.");
        return said;
    }

    internal static void OnRequest(Sts2LogShareFileRequestMessage message)
    {
        string name = Share.NameOf(message.from);
        if (!ModMenuPage.ShareFullLog)
        {
            Main.Logger.Info($"{name} asked for our full log, which is turned off in the settings.");
            Share.Send(new Sts2LogShareFileRefusedMessage { from = Share.Me, target = message.from }, message.from);
            return;
        }
        Toast.Show(L.F("Sending your game log to {0}...", name));
        Main.Logger.Info($"{name} asked for our full log; sending.");

        ulong to = message.from;
        string folder = ProjectSettings.GlobalizePath("user://logs");
        string? marker = ModMenuPage.OnlyThisLobby ? Lobby.Current!.Marker : null;
        _ = Task.Run(() =>
        {
            try
            {
                _prepared.Enqueue(Prepare(to, Path.Combine(folder, "godot.log"), marker));
                if (marker is null && Previous(folder) is { } previous) _prepared.Enqueue(Prepare(to, previous, null));
            }
            catch (Exception ex) { Main.Logger.Warn($"Could not prepare the log file: {ex.Message}"); }
        });
    }

    private static string? Previous(string folder) => Directory.EnumerateFiles(folder, "godot*.log")
        .Where(f => !string.Equals(Path.GetFileName(f), "godot.log", StringComparison.OrdinalIgnoreCase))
        .MaxBy(File.GetLastWriteTimeUtc);

    /// <param name="marker">Leave out everything before this text. Null for the whole file.</param>
    private static Outgoing Prepare(ulong to, string path, string? marker)
    {
        string text;
        using (var stream = new FileStream(path, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            text = reader.ReadToEnd();
        int start = marker is null ? 0 : text.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) throw new InvalidDataException("can't tell where this lobby starts in godot.log, so nothing was sent");
        text = Redact.Text(text[start..]);

        var raw = Encoding.UTF8.GetBytes(text);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(raw, 0, raw.Length);
        var all = output.ToArray();

        var item = new Outgoing { To = to, Id = Interlocked.Increment(ref _nextId), FileName = Path.GetFileName(path) };
        for (int at = 0; at < all.Length; at += ChunkSize)
            item.Chunks.Add(all.AsSpan(at, Math.Min(ChunkSize, all.Length - at)).ToArray());
        if (item.Chunks.Count == 0) item.Chunks.Add(Array.Empty<byte>());
        return item;
    }

    internal static void OnRefused(Sts2LogShareFileRefusedMessage message) =>
        Toast.Show(L.F("{0} has turned off sharing their full log.", Share.NameOf(message.from)));

    /// <summary>Sends at most one piece per tick, from the first file in line.</summary>
    internal static void Pump()
    {
        while (_prepared.TryDequeue(out var ready)) _sending.Add(ready);
        if (_sending.Count == 0) return;

        var item = _sending[0];
        double now = Time.GetTicksMsec() / 1000.0;
        if (!Share.IsLive(item.To))
        {
            if (item.StalledSince < 0) item.StalledSince = now;
            else if (now - item.StalledSince > GiveUpAfter) _sending.RemoveAt(0);
            return;
        }
        item.StalledSince = -1;

        // Called four times a second. At 200 KB/s that's a piece every time.
        _credit = Math.Min(_credit + ModMenuPage.FullLogSpeed * 1024 / 4, ChunkSize);
        if (_credit < ChunkSize) return;
        _credit = 0;

        Share.Send(new Sts2LogShareFileChunkMessage
        {
            from = Share.Me,
            target = item.To,
            transfer = item.Id,
            fileName = item.FileName,
            index = item.Next,
            total = item.Chunks.Count,
            data = item.Chunks[item.Next],
        }, item.To);

        if (++item.Next >= item.Chunks.Count)
        {
            _sending.RemoveAt(0);
            if (!_sending.Any(o => o.To == item.To))
                Toast.Show(L.F("Finished sending your game log to {0}.", Share.NameOf(item.To)));
        }
    }

    internal static void OnChunk(Sts2LogShareFileChunkMessage message)
    {
        try
        {
            if (message.total <= 0 || message.total > 2000 || message.index < 0 || message.index >= message.total) return;

            var key = (message.from, message.transfer);
            if (!_receiving.TryGetValue(key, out var item))
            {
                item = new Incoming { FileName = message.fileName, Parts = new byte[]?[message.total] };
                _receiving[key] = item;
            }
            if (item.Parts.Length != message.total || item.Parts[message.index] is not null) return;
            item.Parts[message.index] = message.data;
            if (++item.Got < item.Parts.Length) return;

            _receiving.Remove(key);
            using var joined = new MemoryStream();
            foreach (var part in item.Parts) joined.Write(part!, 0, part!.Length);
            joined.Position = 0;
            using var gzip = new GZipStream(joined, CompressionMode.Decompress);
            using var content = new MemoryStream();
            gzip.CopyTo(content);

            string name = Share.NameOf(message.from);
            string path = Files.SaveWhole(name, item.FileName, content.ToArray());
            Toast.Show(L.F("Saved {0}'s {1} to {2}", name, item.FileName, Files.ShortFolder));
            Main.Logger.Info($"Saved {name}'s full log {item.FileName} ({content.Length / 1024} KB) to {Redact.Text(path)}.");
        }
        catch (Exception ex) { Main.Logger.Warn($"Could not save a partner's log file: {ex.Message}"); }
    }
}
