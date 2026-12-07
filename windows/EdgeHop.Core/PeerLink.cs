using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace EdgeHop.Core;

public sealed class HandshakeException(string message) : Exception(message);

/// <summary>
/// One encrypted TCP link to another device. A dedicated reader thread delivers messages with
/// minimal latency, a writer thread batches whatever is queued into a single send and merges
/// consecutive MOVE messages so a slow Wi-Fi moment never builds up a backlog.
/// </summary>
public sealed class PeerLink : IDisposable
{
    private static readonly byte[] Magic = "EHOP"u8.ToArray();
    private const byte Version = 1;
    private const int MaxFrame = 8 * 1024 * 1024;

    private readonly Socket _socket;
    private readonly FrameCipher _tx;
    private readonly FrameCipher _rx;
    private readonly object _qLock = new();
    private readonly List<Msg> _queue = new();
    private volatile bool _closed;
    private Timer? _pingTimer;
    private long _lastRx = Environment.TickCount64;

    public string Id { get; private set; } = "";
    public string Name { get; private set; } = "";
    public DeviceOs Os { get; private set; }
    public int ScreenW { get; private set; }
    public int ScreenH { get; private set; }
    public IPEndPoint Remote { get; }
    public bool Initiator { get; }
    public double RttMs { get; private set; } = -1;
    public bool IsClosed => _closed;

    public event Action<PeerLink, Msg>? Message;
    public event Action<PeerLink, string>? Closed;

    private PeerLink(Socket s, bool initiator, FrameCipher tx, FrameCipher rx)
    {
        _socket = s;
        Initiator = initiator;
        _tx = tx;
        _rx = rx;
        Remote = (IPEndPoint)s.RemoteEndPoint!;
    }

    /// <summary>Runs the handshake on a connected socket. Throws <see cref="HandshakeException"/>.</summary>
    public static PeerLink Handshake(Socket s, bool initiator, byte[] master, Msg myHello)
    {
        s.NoDelay = true;
        s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        s.ReceiveTimeout = 5000;
        s.SendTimeout = 5000;

        var myNonce = RandomNumberGenerator.GetBytes(16);
        var head = new byte[24];
        Magic.CopyTo(head, 0);
        head[4] = Version;
        myNonce.CopyTo(head, 8);
        s.Send(head);

        var theirs = new byte[24];
        ReadExactly(s, theirs);
        if (!theirs.AsSpan(0, 4).SequenceEqual(Magic)) throw new HandshakeException("not an EdgeHop device");
        if (theirs[4] != Version) throw new HandshakeException($"protocol version {theirs[4]} not supported");
        var theirNonce = theirs.AsSpan(8, 16).ToArray();

        var nI = initiator ? myNonce : theirNonce;
        var nR = initiator ? theirNonce : myNonce;
        var kI2R = KeyDerivation.SessionKey(master, "EdgeHop/i2r", nI, nR);
        var kR2I = KeyDerivation.SessionKey(master, "EdgeHop/r2i", nI, nR);
        var link = new PeerLink(s, initiator,
            new FrameCipher(initiator ? kI2R : kR2I),
            new FrameCipher(initiator ? kR2I : kI2R));

        link.WriteFrames([myHello]);
        var hello = link.ReadMessage() ?? throw new HandshakeException("pairing code mismatch");
        if (hello.Type != MsgType.Hello) throw new HandshakeException("expected HELLO");
        link.Id = hello.S;
        link.Name = hello.S2;
        link.Os = (DeviceOs)hello.A;
        link.ScreenW = hello.B;
        link.ScreenH = hello.C;
        return link;
    }

    public void Start()
    {
        _socket.ReceiveTimeout = 0; // liveness is checked by the ping timer
        _socket.SendTimeout = 0;    // do not drop on transient Wi-Fi power-save bursts
        try
        {
            _socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 5);
            _socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 2);
            _socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, 5);
        }
        catch { /* best-effort OS keepalive tuning */ }
        new Thread(ReadLoop) { IsBackground = true, Name = "EdgeHop rx " + Name, Priority = ThreadPriority.AboveNormal }.Start();
        new Thread(WriteLoop) { IsBackground = true, Name = "EdgeHop tx " + Name, Priority = ThreadPriority.AboveNormal }.Start();
        _pingTimer = new Timer(_ =>
        {
            if (Environment.TickCount64 - _lastRx > 20_000) { Close("timeout"); return; }
            Send(Msg.Ping(Stopwatch.GetTimestamp()));
        }, null, 2000, 2000);
    }

    public void Send(Msg m)
    {
        if (_closed) return;
        lock (_qLock)
        {
            if (m.Type == MsgType.Move && _queue.Count > 0)
            {
                var last = _queue[^1];
                if (last.Type == MsgType.Move && Math.Abs(last.A + m.A) < 30000 && Math.Abs(last.B + m.B) < 30000)
                {
                    _queue[^1] = Msg.Move(last.A + m.A, last.B + m.B);
                    return;
                }
            }
            _queue.Add(m);
            if (_queue.Count == 1) Monitor.Pulse(_qLock);
        }
    }

    private void WriteLoop()
    {
        var batch = new List<Msg>();
        try
        {
            while (!_closed)
            {
                lock (_qLock)
                {
                    while (_queue.Count == 0 && !_closed) Monitor.Wait(_qLock, 1000);
                    batch.AddRange(_queue);
                    _queue.Clear();
                }
                if (batch.Count > 0) WriteFrames(batch);
                batch.Clear();
            }
        }
        catch (Exception e) { Close("send failed: " + e.Message); }
    }

    private void WriteFrames(IReadOnlyList<Msg> msgs)
    {
        var plains = new byte[msgs.Count][];
        int total = 0;
        for (int i = 0; i < msgs.Count; i++)
        {
            plains[i] = Codec.Encode(msgs[i]);
            total += 4 + plains[i].Length + FrameCipher.TagSize;
        }
        var buf = new byte[total];
        int p = 0;
        foreach (var plain in plains)
        {
            int len = plain.Length + FrameCipher.TagSize;
            BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(p), (uint)len);
            _tx.Seal(plain, buf.AsSpan(p + 4, len));
            p += 4 + len;
        }
        int sent = 0;
        while (sent < buf.Length) sent += _socket.Send(buf, sent, buf.Length - sent, SocketFlags.None);
    }

    private Msg? ReadMessage()
    {
        var lenBuf = new byte[4];
        ReadExactly(_socket, lenBuf);
        int len = (int)BinaryPrimitives.ReadUInt32BigEndian(lenBuf);
        if (len < FrameCipher.TagSize || len > MaxFrame) throw new IOException("bad frame length");
        var data = new byte[len];
        ReadExactly(_socket, data);
        var plain = _rx.Open(data);
        return plain == null ? null : Codec.Decode(plain);
    }

    private void ReadLoop()
    {
        try
        {
            while (!_closed)
            {
                var lenBuf = new byte[4];
                ReadExactly(_socket, lenBuf);
                int len = (int)BinaryPrimitives.ReadUInt32BigEndian(lenBuf);
                if (len < FrameCipher.TagSize || len > MaxFrame) throw new IOException("bad frame length");
                var data = new byte[len];
                ReadExactly(_socket, data);
                var plain = _rx.Open(data) ?? throw new IOException("authentication failed");
                _lastRx = Environment.TickCount64;
                var m = Codec.Decode(plain);
                if (m == null) continue;
                switch (m.Type)
                {
                    case MsgType.Ping: Send(Msg.Pong(m.L)); break;
                    case MsgType.Pong:
                        // Our own timestamp comes back, only meaningful for links we pinged.
                        RttMs = (Stopwatch.GetTimestamp() - m.L) * 1000.0 / Stopwatch.Frequency;
                        break;
                    default:
                        try { Message?.Invoke(this, m); }
                        catch (Exception e) { Trace.WriteLine("EdgeHop handler error: " + e); }
                        break;
                }
            }
        }
        catch (Exception e) { Close(_closed ? "closed" : e.Message); }
    }

    private static void ReadExactly(Socket s, byte[] buf)
    {
        int got = 0;
        while (got < buf.Length)
        {
            int n = s.Receive(buf, got, buf.Length - got, SocketFlags.None);
            if (n <= 0) throw new IOException("connection closed");
            got += n;
        }
    }

    public void Close(string reason)
    {
        if (_closed) return;
        _closed = true;
        lock (_qLock) Monitor.PulseAll(_qLock);
        _pingTimer?.Dispose();
        try { _socket.Shutdown(SocketShutdown.Both); } catch { }
        try { _socket.Close(); } catch { }
        Closed?.Invoke(this, reason);
    }

    public void Dispose() => Close("disposed");
}
