using System.IO.Compression;
using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2LogShare;

/// <summary>
/// Streams your numbered log lines to every partner and writes theirs to disk.
///
/// WHO GETS ANYTHING. Only players who have this mod; nobody else is sent a single packet. The host
/// knows who they are, because the game's join handshake lists everyone's mods. A client isn't told
/// what the host has, so it stays quiet until the host has said hello. Clients can only reach each
/// other through the host, so if the host doesn't have the mod, nothing is shared. And they only get
/// lines from the current lobby (see Lobby).
///
/// THE PROTOCOL (all reliable, so lines arrive in order while connected):
///   * Hello, from the host first, then from each client to everyone: "I'm here, I have your lines
///     up to N (from your session S); send the rest, and say hello back." The reply carries the
///     same, so both directions catch up. This is what refills the lines lost while someone was
///     disconnected.
///   * Lines: up to 500 numbered lines per message, deflate-compressed, at most 64 KB of text per
///     partner every quarter second, so a big catch-up never floods the game's own traffic.
///   * Heartbeat (a Hello without resync) every 5 seconds to each partner that has said hello. A
///     partner not heard from for 15 seconds isn't sent anything until they are heard from again,
///     and then they're resynced.
///   * A batch that skips lines (something got lost) is dropped and a resync is asked for.
///
/// A partner restarting their game shows up as a new session id: their file gets a marker line
/// and numbering starts again.
/// </summary>
internal static class Share
{
    internal sealed class Peer
    {
        public ulong NetId;
        public string Name = "";
        public uint TheirSession;
        public int TheirLastSeq;
        public int NextToSend = 1;
        public bool AfterResync = true;
        public bool Ready;
        public double LastHeard;
        public double LastAsk;
    }

    private const double Tick = 0.25, Heartbeat = 5, StaleAfter = 15;
    private const int BudgetPerTick = 64 * 1024, BatchBytes = 48 * 1024, BatchLines = 500;
    private const char Separator = '\u001e';

    private static INetGameService? _service;
    private static readonly Dictionary<ulong, Peer> _peers = new();
    private static bool _helloPending;      // client: we haven't said hello on this connection yet
    private static bool _hostHasMod;        // client: the host has said hello on this connection
    private static bool _warnedProtocol;
    private static double _nextHeartbeat;
    private static double _now;

    internal static ulong Me => _service?.NetId ?? 0;

    internal static void Start() => _ = Loop();

    private static async Task Loop()
    {
        SceneTree? tree;
        while ((tree = Engine.GetMainLoop() as SceneTree) is null) await Task.Delay(500);
        double nextTick = 0, lastWarn = -60;
        bool wasDown = false;
        var lastKey = ModMenuPage.FullLogKey;
        while (true)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            _now = Time.GetTicksMsec() / 1000.0;
            try
            {
                var key = ModMenuPage.FullLogKey;
                bool down = key != Key.None && Input.IsKeyPressed(key);
                // A key that was only just chosen is still held down from choosing it.
                if (down && !wasDown && key == lastKey) FullLog.Request();
                (wasDown, lastKey) = (down, key);

                if (_now >= nextTick)
                {
                    nextTick = _now + Tick;
                    Step();
                }
                Toast.Tick(_now);
            }
            catch (Exception ex)
            {
                if (_now - lastWarn > 60) Main.Logger.Warn($"Log share step failed: {ex.Message}");
                lastWarn = _now;
            }
        }
    }

    private static void Step()
    {
        Capture.Drain();
        Attach();
        if (_service is null) return;

        Files.WriteOwn(NameOf(Me));

        if (_service.IsConnected)
        {
            if (_helloPending && _hostHasMod) { _helloPending = false; SendHello(0, wantReply: true, resync: true); }

            if (ModMenuPage.ShareLive)
                foreach (var peer in _peers.Values)
                    if (IsLive(peer)) SendLines(peer);

            if (_now >= _nextHeartbeat)
            {
                _nextHeartbeat = _now + Heartbeat;
                // The host greets everyone with the mod until they answer (they may still be loading).
                if (_service is NetHostGameService host)
                    foreach (var id in host.ConnectedPeers.Select(p => p.peerId).ToList())
                        if (!(_peers.TryGetValue(id, out var known) && known.Ready))
                            SendHello(id, wantReply: false, resync: true);
                // Quiet partners too, so a long hiccup without a reconnect still recovers.
                foreach (var peer in _peers.Values.Where(p => p.Ready).ToList())
                    SendHello(peer.NetId, wantReply: false, resync: false);
            }

            FullLog.Pump();
        }
        Files.Flush();
    }

    // ------------------------------------------------------------------ connection

    private static void Attach()
    {
        var service = RunManager.Instance?.NetService;
        bool coop = service is NetHostGameService or NetClientGameService;
        if (ReferenceEquals(service, _service)) return;
        if (!coop)
        {
            // Back to the menu or solo: keep the last co-op service until a new one appears,
            // so files and partner state carry over a rejoin.
            if (service is not null) Lobby.Leave();
            return;
        }

        _service = service;
        _helloPending = service is NetClientGameService;
        _hostHasMod = false;
        _nextHeartbeat = 0;
        bool newLobby = Lobby.Enter(service!);
        foreach (var peer in _peers.Values)
        {
            peer.Ready = false;
            if (newLobby) peer.LastHeard = double.NegativeInfinity;
        }
        Files.Start();
        Main.Logger.Info($"Co-op game: sharing logs with players who have this mod. Session folder: {Files.ShortFolder}");
    }

    /// <summary>To one partner, or to everyone with the mod (target 0, clients only).</summary>
    internal static void Send<T>(T message, ulong target) where T : struct, IPacketSerializable
    {
        if (_service is null || !_service.IsConnected) return;
        if (_service is NetHostGameService host)
        {
            if (HasMod(host, target)) SendTo(host, target, Wire.Pack(message));
        }
        else if (_service is NetClientGameService client && _hostHasMod)
        {
            var packet = Wire.Pack(message);
            client.NetClient!.SendMessageToHost(packet, packet.Length, NetTransferMode.Reliable, NetTransferMode.Reliable.ToChannelId());
        }
    }

    private static void SendTo(NetHostGameService host, ulong peerId, byte[] packet) =>
        host.NetHost!.SendMessageToClient(peerId, packet, packet.Length, NetTransferMode.Reliable, NetTransferMode.Reliable.ToChannelId());

    /// <summary>Host only: they're connected and have this mod, going by the game's join handshake.</summary>
    private static bool HasMod(NetHostGameService host, ulong peerId) =>
        host.GetVersionInfoForPeer(peerId)?.otherMods?.Any(m => m.StartsWith(Main.ModId + "-")) == true;

    /// <summary>
    /// One of our packets arrived. Dropped if we haven't attached to that connection yet: the host
    /// keeps saying hello until we answer.
    /// </summary>
    internal static void OnPacket(INetGameService service, ulong senderId, byte[] packet)
    {
        try
        {
            if (!ReferenceEquals(service, _service)) return;
            var message = Wire.Unpack(packet, out ulong from, out ulong target);
            if (message is null)
            {
                if (!_warnedProtocol) Main.Logger.Warn("A partner has a different version of this mod, so logs aren't shared with them.");
                _warnedProtocol = true;
                return;
            }

            if (service is NetHostGameService host)
            {
                if (from != senderId) return;
                foreach (var id in host.ConnectedPeers.Select(p => p.peerId).ToList())
                    if (id != from && (target == 0 || target == id) && HasMod(host, id)) SendTo(host, id, packet);
            }
            else _hostHasMod = true;

            if (from == Me || (target != 0 && target != Me)) return;
            switch (message)
            {
                case Sts2LogShareHelloMessage hello: OnHello(hello); break;
                case Sts2LogShareLinesMessage lines: OnLines(lines); break;
                case Sts2LogShareFileRequestMessage request: FullLog.OnRequest(request); break;
                case Sts2LogShareFileChunkMessage chunk: FullLog.OnChunk(chunk); break;
                case Sts2LogShareFileRefusedMessage refused: FullLog.OnRefused(refused); break;
            }
        }
        catch (Exception ex) { Main.Logger.Warn($"Bad log share packet: {ex.Message}"); }
    }

    // ------------------------------------------------------------------ peers

    internal static bool IsLive(Peer peer) => peer.Ready && _now - peer.LastHeard < StaleAfter;

    internal static List<Peer> LivePeers() => _peers.Values.Where(IsLive).ToList();

    internal static bool IsLive(ulong netId) => _peers.TryGetValue(netId, out var p) && IsLive(p);

    private static Peer PeerFor(ulong netId)
    {
        if (!_peers.TryGetValue(netId, out var peer))
        {
            peer = new Peer { NetId = netId, Name = NameOf(netId) };
            _peers[netId] = peer;
        }
        return peer;
    }

    internal static string NameOf(ulong netId)
    {
        if (_peers.TryGetValue(netId, out var known) && known.Name.Length > 0) return known.Name;
        try
        {
            if (_service is not null)
            {
                string name = PlatformUtil.GetPlayerNameRaw(_service.Platform, netId);
                if (!string.IsNullOrWhiteSpace(name)) return name;
            }
        }
        catch { /* fall through */ }
        return $"Player {netId}";
    }

    /// <summary>Their game restarted: new numbering, and a marker in their file.</summary>
    private static void CheckSession(Peer peer, uint session)
    {
        if (peer.TheirSession == session) return;
        if (peer.TheirSession != 0) Files.NotePartner(peer.Name, "their game restarted");
        peer.TheirSession = session;
        peer.TheirLastSeq = 0;
    }

    // ------------------------------------------------------------------ hello

    private static void SendHello(ulong target, bool wantReply, bool resync)
    {
        Send(new Sts2LogShareHelloMessage
        {
            from = Me,
            target = target,
            session = Capture.SessionId,
            wantReply = wantReply,
            resync = resync,
            // Only players heard from in this lobby: earlier partners' ids are nobody else's business.
            known = _peers.Values.Where(p => p.LastHeard >= 0).Select(p => (p.NetId, p.TheirSession, p.TheirLastSeq)).ToList(),
        }, target);
    }

    private static void OnHello(Sts2LogShareHelloMessage message)
    {
        try
        {
            var peer = PeerFor(message.from);
            bool wasQuiet = !IsLive(peer);
            peer.LastHeard = _now;
            CheckSession(peer, message.session);

            if (message.resync || wasQuiet)
            {
                var mine = (message.known ?? new()).FirstOrDefault(k => k.netId == Me);
                int have = mine.netId == Me && mine.session == Capture.SessionId ? mine.seq : 0;
                peer.NextToSend = Math.Max(have + 1, Lobby.FirstShared);
                peer.AfterResync = true;
            }
            if (!peer.Ready) Main.Logger.Info($"Sharing logs with {peer.Name}.");
            peer.Ready = true;

            if (message.wantReply) SendHello(message.from, wantReply: false, resync: true);
        }
        catch (Exception ex) { Main.Logger.Warn($"Bad log share hello: {ex.Message}"); }
    }

    // ------------------------------------------------------------------ lines

    private static void SendLines(Peer peer)
    {
        if (peer.NextToSend < Lobby.FirstShared) { peer.NextToSend = Lobby.FirstShared; peer.AfterResync = true; }
        int budget = BudgetPerTick;
        while (peer.NextToSend <= Capture.LastSeq && budget > 0)
        {
            var batch = new List<string>();
            int size = 0, seq = peer.NextToSend;
            while (seq <= Capture.LastSeq && batch.Count < BatchLines && size < BatchBytes)
            {
                var line = Capture.Get(seq++);
                batch.Add(line);
                size += line.Length + 1;
            }
            Send(new Sts2LogShareLinesMessage
            {
                from = Me,
                target = peer.NetId,
                session = Capture.SessionId,
                firstSeq = peer.NextToSend,
                count = batch.Count,
                afterResync = peer.AfterResync,
                packed = Pack(batch),
            }, peer.NetId);
            peer.AfterResync = false;
            peer.NextToSend = seq;
            budget -= size;
        }
    }

    private static void OnLines(Sts2LogShareLinesMessage message)
    {
        try
        {
            var peer = PeerFor(message.from);
            peer.LastHeard = _now;
            CheckSession(peer, message.session);

            int expected = peer.TheirLastSeq + 1;
            if (message.firstSeq > expected && !message.afterResync)
            {
                // Something went missing (a drop). Ask for the rest, at most every 3 seconds.
                if (_now - peer.LastAsk > 3)
                {
                    peer.LastAsk = _now;
                    SendHello(peer.NetId, wantReply: false, resync: true);
                }
                return;
            }

            var lines = Unpack(message.packed);
            if (message.firstSeq > expected)
                Files.NotePartner(peer.Name, $"{message.firstSeq - expected} line(s) not shared: from before this lobby, or no longer available");

            int skip = Math.Max(0, expected - message.firstSeq);
            if (skip >= lines.Count) return;            // all already written
            Files.WritePartner(peer.Name, lines.Skip(skip));
            peer.TheirLastSeq = message.firstSeq + lines.Count - 1;
        }
        catch (Exception ex) { Main.Logger.Warn($"Bad log share batch: {ex.Message}"); }
    }

    private static byte[] Pack(List<string> lines)
    {
        var raw = Encoding.UTF8.GetBytes(string.Join(Separator, lines));
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, leaveOpen: true))
            deflate.Write(raw, 0, raw.Length);
        return output.ToArray();
    }

    private static List<string> Unpack(byte[] packed)
    {
        using var input = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var text = new StreamReader(input, Encoding.UTF8);
        return text.ReadToEnd().Split(Separator).ToList();
    }
}
