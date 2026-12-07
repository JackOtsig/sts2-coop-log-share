using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using Godot;
using Sts2Loc;

namespace Sts2LogShare;

/// <summary>
/// F8: fetch every partner's complete log files.
///
/// The partner sends two files: the current godot.log and the newest older one. People often
/// restart the game after something breaks, and then the log that saw it is the older one. Each is
/// gzipped (about a tenth of the size) and sent in 48 KB pieces, one piece per quarter second
/// (about 190 KB/s), so a typical 2-3 MB compressed log takes 10-20 seconds and doesn't crowd out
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
    private static uint _nextId = (uint)Random.Shared.Next(1, 1 << 20);

    internal static void Request()
    {
        var peers = Share.LivePeers();
        if (peers.Count == 0)
        {
            Toast.Show(L.T("Co-op Log Share: no partner with this mod is connected right now."));
            return;
        }
        foreach (var peer in peers)
            Share.Send(new Sts2LogShareFileRequestMessage { from = Share.Me, target = peer.NetId }, peer.NetId);
        string names = string.Join(" and ", peers.Select(p => p.Name));
        Toast.Show(L.F("Asking {0} for their full log...", string.Join(L.T(" and "), peers.Select(p => p.Name))));
        Main.Logger.Info($"Asked {names} for their full log files.");
    }

    internal static void OnRequest(Sts2LogShareFileRequestMessage message, ulong senderId)
    {
        if (message.from == Share.Me || (message.target != 0 && message.target != Share.Me)) return;
        string name = Share.NameOf(message.from);
        Toast.Show(L.F("Sending your game log to {0}...", name));
        Main.Logger.Info($"{name} asked for our full log files; sending.");

        ulong to = message.from;
        string folder = ProjectSettings.GlobalizePath("user://logs");
        _ = Task.Run(() =>
        {
            try
            {
                foreach (var path in FilesToSend(folder))
                    _prepared.Enqueue(Prepare(to, path));
            }
            catch (Exception ex) { Main.Logger.Warn($"Could not prepare the log files: {ex.Message}"); }
        });
    }

    private static IEnumerable<string> FilesToSend(string folder)
    {
        string current = Path.Combine(folder, "godot.log");
        if (File.Exists(current)) yield return current;
        var previous = Directory.EnumerateFiles(folder, "godot*.log")
            .Where(f => !string.Equals(Path.GetFileName(f), "godot.log", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (previous is not null) yield return previous;
    }

    private static Outgoing Prepare(ulong to, string path)
    {
        string text;
        using (var stream = new FileStream(path, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            text = Redact.Text(reader.ReadToEnd());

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

    /// <summary>Sends one piece per tick, from the first file in line.</summary>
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

    internal static void OnChunk(Sts2LogShareFileChunkMessage message, ulong senderId)
    {
        try
        {
            if (message.from == Share.Me || (message.target != 0 && message.target != Share.Me)) return;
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
