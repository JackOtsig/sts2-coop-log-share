using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace Sts2LogShare;

// Mod-defined network messages. The game finds them by reflection
// (MessageTypes.Initialize: INetMessageSubtypes.All + ReflectionHelper.GetSubtypesInMods<INetMessage>()),
// and wire ids come from sorting ALL message types by short name. Adding types renumbers the
// game's own ids, so every player must load the same mods: the manifest is affects_gameplay: true
// so the join check enforces that. Every name starts with Sts2LogShare so it can't collide.
//
// All of them: Reliable, ShouldBroadcast (a client can only reach the host; the host passes it on,
// and each receiver ignores messages addressed to someone else), and VeryDebug so the message bus
// doesn't log our own traffic into the lines we're sharing.

/// <summary>
/// "Here's who I am and how much of your log I have." Sent on connecting (resync: start sending me
/// from here), after a gap (resync), and every 5 seconds as a heartbeat (no resync).
/// </summary>
public struct Sts2LogShareHelloMessage : INetMessage, IPacketSerializable
{
    public ulong from;
    public ulong target;             // 0 = everyone
    public uint session;
    public bool wantReply;
    public bool resync;
    public List<(ulong netId, uint session, int seq)> known;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(from);
        writer.WriteULong(target);
        writer.WriteULong(session);
        writer.WriteBool(wantReply);
        writer.WriteBool(resync);
        var list = known ?? new();
        writer.WriteInt(list.Count);
        foreach (var (netId, s, seq) in list)
        {
            writer.WriteULong(netId);
            writer.WriteULong(s);
            writer.WriteInt(seq);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        from = reader.ReadULong();
        target = reader.ReadULong();
        session = (uint)reader.ReadULong();
        wantReply = reader.ReadBool();
        resync = reader.ReadBool();
        int n = reader.ReadInt();
        known = new List<(ulong, uint, int)>(Math.Max(0, Math.Min(n, 64)));
        for (int i = 0; i < n; i++)
            known.Add((reader.ReadULong(), (uint)reader.ReadULong(), reader.ReadInt()));
    }

    public override string ToString() => $"Sts2LogShareHello {from}->{target}";
}

/// <summary>A batch of numbered log lines, deflate-compressed.</summary>
public struct Sts2LogShareLinesMessage : INetMessage, IPacketSerializable
{
    public ulong from;
    public ulong target;
    public uint session;
    public int firstSeq;
    public int count;
    public bool afterResync;         // the first batch after a resync may legitimately skip lines
    public byte[] packed;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(from);
        writer.WriteULong(target);
        writer.WriteULong(session);
        writer.WriteInt(firstSeq);
        writer.WriteInt(count);
        writer.WriteBool(afterResync);
        Bytes.Write(writer, packed);
    }

    public void Deserialize(PacketReader reader)
    {
        from = reader.ReadULong();
        target = reader.ReadULong();
        session = (uint)reader.ReadULong();
        firstSeq = reader.ReadInt();
        count = reader.ReadInt();
        afterResync = reader.ReadBool();
        packed = Bytes.Read(reader);
    }

    public override string ToString() => $"Sts2LogShareLines {from}->{target} #{firstSeq}+{count}";
}

/// <summary>"Send me your full log files." (F8)</summary>
public struct Sts2LogShareFileRequestMessage : INetMessage, IPacketSerializable
{
    public ulong from;
    public ulong target;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(from);
        writer.WriteULong(target);
    }

    public void Deserialize(PacketReader reader)
    {
        from = reader.ReadULong();
        target = reader.ReadULong();
    }

    public override string ToString() => $"Sts2LogShareFileRequest {from}->{target}";
}

/// <summary>One piece of a gzip-compressed log file.</summary>
public struct Sts2LogShareFileChunkMessage : INetMessage, IPacketSerializable
{
    public ulong from;
    public ulong target;
    public uint transfer;
    public string fileName;
    public int index;
    public int total;
    public byte[] data;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => false;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(from);
        writer.WriteULong(target);
        writer.WriteULong(transfer);
        writer.WriteString(fileName ?? "");
        writer.WriteInt(index);
        writer.WriteInt(total);
        Bytes.Write(writer, data);
    }

    public void Deserialize(PacketReader reader)
    {
        from = reader.ReadULong();
        target = reader.ReadULong();
        transfer = (uint)reader.ReadULong();
        fileName = reader.ReadString();
        index = reader.ReadInt();
        total = reader.ReadInt();
        data = Bytes.Read(reader);
    }

    public override string ToString() => $"Sts2LogShareFileChunk {from}->{target} {index + 1}/{total}";
}

internal static class Bytes
{
    internal static void Write(PacketWriter writer, byte[]? bytes)
    {
        bytes ??= Array.Empty<byte>();
        writer.WriteInt(bytes.Length);
        if (bytes.Length > 0) writer.WriteBytes(bytes, bytes.Length);
    }

    internal static byte[] Read(PacketReader reader)
    {
        int n = reader.ReadInt();
        if (n <= 0) return Array.Empty<byte>();
        if (n > 1 << 20) throw new InvalidDataException($"Log share packet too large ({n} bytes)");
        var bytes = new byte[n];
        reader.ReadBytes(bytes, n);
        return bytes;
    }
}
