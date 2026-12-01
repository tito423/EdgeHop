using System.Buffers.Binary;
using System.Text;

namespace EdgeHop.Core;

public enum MsgType : byte
{
    Hello = 0x01,
    Ping = 0x02,
    Pong = 0x03,
    Move = 0x10,
    Button = 0x11,
    Wheel = 0x12,
    Key = 0x13,
    Enter = 0x20,
    Leave = 0x21,
    Release = 0x22,
    Clipboard = 0x30,
    LayoutHint = 0x31,
}

public enum Edge : byte { Left = 0, Right = 1, Top = 2, Bottom = 3, None = 255 }

public enum DeviceOs : byte { Unknown = 0, Windows = 1, Android = 2 }

public static class EdgeExt
{
    public static Edge Opposite(this Edge e) => e switch
    {
        Edge.Left => Edge.Right,
        Edge.Right => Edge.Left,
        Edge.Top => Edge.Bottom,
        Edge.Bottom => Edge.Top,
        _ => Edge.None,
    };

    public static readonly Edge[] All = [Edge.Left, Edge.Right, Edge.Top, Edge.Bottom];
}

[Flags]
public enum KeyMods : ushort { None = 0, Shift = 1, Ctrl = 2, Alt = 4, Win = 8, Caps = 16 }

/// <summary>One protocol message. A small mutable bag keeps the hot path allocation-light.</summary>
public sealed class Msg
{
    public MsgType Type;
    public int A, B, C, D, E;
    public long L;
    public string S = "";
    public string S2 = "";

    public Msg(MsgType t) { Type = t; }

    public Msg Clone() => (Msg)MemberwiseClone();

    // ---- factories -------------------------------------------------------
    public static Msg Hello(string id, string name, DeviceOs os, int w, int h) =>
        new(MsgType.Hello) { S = id, S2 = name, A = (int)os, B = w, C = h };
    public static Msg Ping(long t) => new(MsgType.Ping) { L = t };
    public static Msg Pong(long t) => new(MsgType.Pong) { L = t };
    public static Msg Move(int dx, int dy) => new(MsgType.Move) { A = dx, B = dy };
    public static Msg Button(int button, bool down) => new(MsgType.Button) { A = button, B = down ? 1 : 0 };
    public static Msg Wheel(int v, int h) => new(MsgType.Wheel) { A = v, B = h };
    public static Msg Key(int vk, int scan, bool up, bool extended, KeyMods mods, string text) =>
        new(MsgType.Key) { A = vk, B = scan, C = (up ? 1 : 0) | (extended ? 2 : 0), D = (int)mods, S = text ?? "" };
    public static Msg Enter(Edge edge, int pos, string neighborId) =>
        new(MsgType.Enter) { A = (int)edge, B = pos, S = neighborId ?? "" };
    public static Msg Leave(string targetId, Edge edge, int pos) =>
        new(MsgType.Leave) { S = targetId, A = (int)edge, B = pos };
    public static Msg Release() => new(MsgType.Release);
    public static Msg Clipboard(string text) => new(MsgType.Clipboard) { S = text };
    public static Msg LayoutHint(Edge edge, bool set) => new(MsgType.LayoutHint) { A = (int)edge, B = set ? 1 : 0 };

    // ---- accessors -------------------------------------------------------
    public Edge EdgeValue => (Edge)A;
    public bool KeyUp => (C & 1) != 0;
    public bool KeyExtended => (C & 2) != 0;
    public KeyMods Mods => (KeyMods)D;

    public override string ToString() => Type switch
    {
        MsgType.Move => $"MOVE {A},{B}",
        MsgType.Key => $"KEY vk={A:X2} {(KeyUp ? "up" : "down")} mods={Mods} '{S}'",
        MsgType.Enter => $"ENTER edge={(Edge)A} pos={B} from={S}",
        MsgType.Leave => $"LEAVE to={S} edge={(Edge)A} pos={B}",
        _ => $"{Type} {A} {B}",
    };
}

/// <summary>Binary encoding of <see cref="Msg"/>. Big-endian, see docs/PROTOCOL.md.</summary>
public static class Codec
{
    public static byte[] Encode(Msg m)
    {
        var w = new Writer(32 + m.S.Length * 3 + m.S2.Length * 3);
        w.U8((int)m.Type);
        switch (m.Type)
        {
            case MsgType.Hello: w.Str(m.S); w.Str(m.S2); w.U8(m.A); w.U16(m.B); w.U16(m.C); break;
            case MsgType.Ping:
            case MsgType.Pong: w.I64(m.L); break;
            case MsgType.Move:
            case MsgType.Wheel: w.I16(m.A); w.I16(m.B); break;
            case MsgType.Button: w.U8(m.A); w.U8(m.B); break;
            case MsgType.Key: w.U16(m.A); w.U16(m.B); w.U8(m.C); w.U16(m.D); w.Str(m.S); break;
            case MsgType.Enter: w.U8(m.A); w.U16(m.B); w.Str(m.S); break;
            case MsgType.Leave: w.Str(m.S); w.U8(m.A); w.U16(m.B); break;
            case MsgType.Release: break;
            case MsgType.Clipboard: w.Str(m.S); break;
            case MsgType.LayoutHint: w.U8(m.A); w.U8(m.B); break;
        }
        return w.ToArray();
    }

    /// <summary>Returns null for unknown message types (forward compatibility).</summary>
    public static Msg? Decode(ReadOnlySpan<byte> data)
    {
        var r = new Reader(data);
        var t = (MsgType)r.U8();
        var m = new Msg(t);
        switch (t)
        {
            case MsgType.Hello: m.S = r.Str(); m.S2 = r.Str(); m.A = r.U8(); m.B = r.U16(); m.C = r.U16(); break;
            case MsgType.Ping:
            case MsgType.Pong: m.L = r.I64(); break;
            case MsgType.Move:
            case MsgType.Wheel: m.A = r.I16(); m.B = r.I16(); break;
            case MsgType.Button: m.A = r.U8(); m.B = r.U8(); break;
            case MsgType.Key: m.A = r.U16(); m.B = r.U16(); m.C = r.U8(); m.D = r.U16(); m.S = r.Str(); break;
            case MsgType.Enter: m.A = r.U8(); m.B = r.U16(); m.S = r.Str(); break;
            case MsgType.Leave: m.S = r.Str(); m.A = r.U8(); m.B = r.U16(); break;
            case MsgType.Release: break;
            case MsgType.Clipboard: m.S = r.Str(); break;
            case MsgType.LayoutHint: m.A = r.U8(); m.B = r.U8(); break;
            default: return null;
        }
        return m;
    }

    private sealed class Writer(int capacity)
    {
        private byte[] _buf = new byte[Math.Max(16, capacity)];
        private int _pos;

        private Span<byte> Take(int n)
        {
            if (_pos + n > _buf.Length) Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _pos + n));
            var s = _buf.AsSpan(_pos, n);
            _pos += n;
            return s;
        }

        public void U8(int v) => Take(1)[0] = (byte)v;
        public void U16(int v) => BinaryPrimitives.WriteUInt16BigEndian(Take(2), (ushort)v);
        public void I16(int v) => BinaryPrimitives.WriteInt16BigEndian(Take(2), (short)Math.Clamp(v, short.MinValue, short.MaxValue));
        public void I64(long v) => BinaryPrimitives.WriteInt64BigEndian(Take(8), v);

        public void Str(string s)
        {
            var bytes = Encoding.UTF8.GetBytes(s ?? "");
            BinaryPrimitives.WriteUInt32BigEndian(Take(4), (uint)bytes.Length);
            bytes.CopyTo(Take(bytes.Length));
        }

        public byte[] ToArray() => _buf.AsSpan(0, _pos).ToArray();
    }

    private ref struct Reader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> _d = data;
        private int _p;

        private ReadOnlySpan<byte> Take(int n)
        {
            if (n < 0 || _p + n > _d.Length) throw new FormatException("truncated message");
            var s = _d.Slice(_p, n);
            _p += n;
            return s;
        }

        public int U8() => Take(1)[0];
        public int U16() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));
        public int I16() => BinaryPrimitives.ReadInt16BigEndian(Take(2));
        public long I64() => BinaryPrimitives.ReadInt64BigEndian(Take(8));
        public string Str() => Encoding.UTF8.GetString(Take((int)BinaryPrimitives.ReadUInt32BigEndian(Take(4))));
    }
}
