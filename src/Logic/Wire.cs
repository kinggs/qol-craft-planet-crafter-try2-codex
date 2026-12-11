using System;
using System.IO;
using System.Text;

namespace QolCraft;

internal enum Kind : byte { Hello = 1, Ack, Deposit, SetLock, Locks, Result }
internal sealed class Packet
{
    public Kind Kind;
    public int Serial, Item;
    public bool Locked;
    public byte Reach = 20, Water, Food, Oxygen, Purify;
    public bool Restock = true, Producers = true, Sight;
    public string Text = "";
    public int[] Ids = Array.Empty<int>();
}
internal static class Wire
{
    public const int Limit = 8192;
    public static byte[] Encode(Packet p)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write((byte)1);
        w.Write((byte)p.Kind);
        w.Write(p.Serial);
        switch (p.Kind)
        {
            case Kind.Hello:
            case Kind.Ack:
            case Kind.Result:
                byte[] text = Encoding.UTF8.GetBytes(p.Text);
                w.Write((ushort)text.Length);
                w.Write(text);
                break;
            case Kind.Deposit:
                w.Write(p.Reach);
                w.Write((byte)((p.Restock ? 1 : 0) | (p.Producers ? 2 : 0) | (p.Sight ? 4 : 0)));
                w.Write(p.Water);
                w.Write(p.Food);
                w.Write(p.Oxygen);
                w.Write(p.Purify);
                break;
            case Kind.SetLock:
                w.Write(p.Item);
                w.Write(p.Locked);
                break;
            case Kind.Locks:
                w.Write((ushort)p.Ids.Length);
                foreach (int id in p.Ids) w.Write(id);
                break;
        }
        if (stream.Length > Limit) throw new ArgumentOutOfRangeException(nameof(p));
        return stream.ToArray();
    }
    public static Packet Decode(byte[] bytes)
    {
        if (bytes.Length < 6 || bytes.Length > Limit || bytes[0] != 1) return null;
        using var stream = new MemoryStream(bytes);
        using var r = new BinaryReader(stream);
        r.ReadByte();
        var p = new Packet { Kind = (Kind)r.ReadByte(), Serial = r.ReadInt32() };
        try
        {
            switch (p.Kind)
            {
                case Kind.Hello:
                case Kind.Ack:
                case Kind.Result:
                    var len = r.ReadUInt16();
                    if (len != stream.Length - stream.Position) return null;
                    p.Text = Encoding.UTF8.GetString(r.ReadBytes(len));
                    break;
                case Kind.SetLock:
                    p.Item = r.ReadInt32();
                    byte flag = r.ReadByte();
                    if (flag > 1) return null;
                    p.Locked = flag == 1;
                    break;
                case Kind.Locks:
                    var count = r.ReadUInt16();
                    if (count * 4 != stream.Length - stream.Position) return null;
                    p.Ids = new int[count];
                    for (int i = 0; i < count; i++) p.Ids[i] = r.ReadInt32();
                    break;
                case Kind.Deposit:
                    p.Reach = r.ReadByte();
                    int flags = r.ReadByte();
                    p.Restock = (flags & 1) != 0;
                    p.Producers = (flags & 2) != 0;
                    p.Sight = (flags & 4) != 0;
                    p.Water = r.ReadByte();
                    p.Food = r.ReadByte();
                    p.Oxygen = r.ReadByte();
                    p.Purify = r.ReadByte();
                    if (flags > 7 || p.Reach < 1 || p.Reach > 100 || p.Water > 20 || p.Food > 20 || p.Oxygen > 20 || p.Purify > 20) return null;
                    break;
                default: return null;
            }
            return stream.Position == stream.Length ? p : null;
        }
        catch (EndOfStreamException) { return null; }
    }
}
