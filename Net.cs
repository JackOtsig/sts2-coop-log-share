using System.Buffers.Binary;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;

namespace Sts2LogShare;

// These are deliberately NOT INetMessage types, so only the players who want this mod need it.
//
// The game numbers every INetMessage type it finds, and each player's numbers have to match. Types
// from mods that don't affect gameplay are numbered last, which protects the game's own messages,
// but two players with different optional mods would still disagree about the numbers at the end.
// So our packets stay out of that list: they go straight to the transport with their own header,
// and PacketPatches picks them up before the game looks at them. Players without the mod are never
// sent one (see Share).
//
// Every message starts with from and target, because the host reads those to pass it on.

/// <summary>Packs our messages: header, kind, then the message itself.</summary>
internal static class Wire
{
    /// <summary>Raise this when a message changes shape. Players on different numbers don't share.</summary>
    private const byte Protocol = 1;

    // The first byte is where the game puts its message number; it has nowhere near 255 of them.
    private static readonly byte[] Magic = { 0xFF, (byte)'S', (byte)'L', (byte)'S' };

    private static readonly Type[] Kinds =
    {
        typeof(Sts2LogShareHelloMessage), typeof(Sts2LogShareLinesMessage),
        typeof(Sts2LogShareFileRequestMessage), typeof(Sts2LogShareFileChunkMessage),
        typeof(Sts2LogShareFileRefusedMessage),      // from 0.4.0; older versions skip it
    };

    internal static bool IsOurs(byte[] packet) => packet.AsSpan().StartsWith(Magic);

    internal static byte[] Pack<T>(T message) where T : struct, IPacketSerializable
    {
        var writer = new PacketWriter { WarnOnGrow = false };
        writer.WriteBytes(Magic, Magic.Length);
        writer.WriteByte(Protocol);
        writer.WriteByte((byte)Array.IndexOf(Kinds, typeof(T)));
        message.Serialize(writer);
        return writer.Buffer.AsSpan(0, writer.BytePosition).ToArray();
    }

    /// <summary>Null if it comes from a version of this mod that packs messages differently.</summary>
    internal static IPacketSerializable? Unpack(byte[] packet, out ulong from, out ulong target)
    {
        from = target = 0;
        int head = Magic.Length;
        if (packet.Length < head + 18 || packet[head] != Protocol || packet[head + 1] >= Kinds.Length) return null;
        from = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(head + 2));
        target = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(head + 10));

        var reader = new PacketReader();
        reader.Reset(packet);
        for (int i = 0; i < head + 2; i++) reader.ReadByte();
        var message = (IPacketSerializable)Activator.CreateInstance(Kinds[packet[head + 1]])!;
        message.Deserialize(reader);
        return message;
    }
}

/// <summary>Takes our packets out before the game tries to read them as its own.</summary>
[HarmonyPatch]
internal static class PacketPatches
{
    private static IEnumerable<MethodBase> TargetMethods() => new[]
    {
        AccessTools.Method(typeof(NetHostGameService), nameof(NetHostGameService.OnPacketReceived)),
        AccessTools.Method(typeof(NetClientGameService), nameof(NetClientGameService.OnPacketReceived)),
    };

    [HarmonyPrefix]
    private static bool TakeOurs(INetGameService __instance, ulong senderId, byte[] packetBytes)
    {
        if (!Wire.IsOurs(packetBytes)) return true;
        Share.OnPacket(__instance, senderId, packetBytes);
        return false;
    }
}

/// <summary>
/// "Here's who I am and how much of your log I have." Sent on connecting (resync: start sending me
/// from here), after a gap (resync), and every 5 seconds as a heartbeat (no resync).
/// </summary>
public struct Sts2LogShareHelloMessage : IPacketSerializable
{
    public ulong from;
    public ulong target;             // 0 = everyone
    public uint session;
    public bool wantReply;
    public bool resync;
    public List<(ulong netId, uint session, int seq)> known;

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
}

/// <summary>A batch of numbered log lines, deflate-compressed.</summary>
public struct Sts2LogShareLinesMessage : IPacketSerializable
{
    public ulong from;
    public ulong target;
    public uint session;
    public int firstSeq;
    public int count;
    public bool afterResync;         // the first batch after a resync may legitimately skip lines
    public byte[] packed;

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
}

/// <summary>"Send me your full log files." (F8, unless they chose another key)</summary>
public struct Sts2LogShareFileRequestMessage : IPacketSerializable
{
    public ulong from;
    public ulong target;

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
}

/// <summary>"I've turned that off." The answer to a file request.</summary>
public struct Sts2LogShareFileRefusedMessage : IPacketSerializable
{
    public ulong from;
    public ulong target;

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
}

/// <summary>One piece of a gzip-compressed log file.</summary>
public struct Sts2LogShareFileChunkMessage : IPacketSerializable
{
    public ulong from;
    public ulong target;
    public uint transfer;
    public string fileName;
    public int index;
    public int total;
    public byte[] data;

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
