using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace EdgeHop.Core;

public sealed class SeenDevice
{
    public required string Id { get; init; }
    public string Name { get; set; } = "";
    public DeviceOs Os { get; set; }
    public IPEndPoint Endpoint { get; set; } = new(IPAddress.Any, 0);
    public string Fingerprint { get; set; } = "";
    public long FirstSeen { get; set; } = Environment.TickCount64;
    public long LastSeen { get; set; } = Environment.TickCount64;
}

/// <summary>
/// The device itself on the network: beacons, discovery, the TCP listener and the set of live
/// links (a full mesh, one link per device pair).
/// </summary>
public sealed class Node : IDisposable
{
    public const int DiscoveryPort = 47800;
    public const int TcpPort = 47801;

    private readonly ConcurrentDictionary<string, PeerLink> _peers = new();
    private readonly ConcurrentDictionary<string, SeenDevice> _seen = new();
    private readonly ConcurrentDictionary<string, byte> _connecting = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<(int w, int h)> _screen;
    private Socket? _listener;
    private UdpClient? _udp;
    private Timer? _beaconTimer;
    private byte[] _master = [];

    public string Id { get; }
    public string Name { get; set; }
    public DeviceOs Os { get; }
    public string Fingerprint { get; private set; } = "";
    public string LastError { get; private set; } = "";

    /// <summary>Endpoints typed in by the user; re-dialled every few seconds while not linked.</summary>
    public ConcurrentDictionary<string, byte> ManualEndpoints { get; } = new();

    public event Action<PeerLink>? PeerConnected;
    public event Action<PeerLink, string>? PeerDisconnected;
    public event Action<PeerLink, Msg>? MessageReceived;
    public event Action? Changed;
    public event Action<string>? Log;

    public Node(string id, string name, DeviceOs os, string code, Func<(int w, int h)> screen)
    {
        Id = id;
        Name = name;
        Os = os;
        _screen = screen;
        SetCode(code);
    }

    public IReadOnlyCollection<PeerLink> Peers => _peers.Values.ToList();
    public IReadOnlyCollection<SeenDevice> Seen => _seen.Values.ToList();
    public PeerLink? Get(string? id) => id != null && _peers.TryGetValue(id, out var l) && !l.IsClosed ? l : null;

    public void SetCode(string code)
    {
        _master = KeyDerivation.Master(code);
        Fingerprint = KeyDerivation.Fingerprint(_master);
        foreach (var p in _peers.Values) p.Close("pairing code changed");
        Changed?.Invoke();
    }

    public void Start()
    {
        _listener = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp) { DualMode = true };
        _listener.Bind(new IPEndPoint(IPAddress.IPv6Any, TcpPort));
        _listener.Listen(16);
        new Thread(AcceptLoop) { IsBackground = true, Name = "EdgeHop accept" }.Start();

        _udp = new UdpClient(AddressFamily.InterNetwork);
        _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
        _udp.EnableBroadcast = true;
        new Thread(DiscoveryLoop) { IsBackground = true, Name = "EdgeHop discovery" }.Start();

        _beaconTimer = new Timer(_ => Tick(), null, 200, 2000);
    }

    // ------------------------------------------------------------------ discovery

    private void Tick()
    {
        try { SendBeacon(); } catch (Exception e) { Log?.Invoke("beacon: " + e.Message); }
        foreach (var ep in ManualEndpoints.Keys)
        {
            if (_peers.Values.Any(p => p.Remote.Address.MapToIPv4().ToString() == ep.Split(':')[0])) continue;
            if (TryParseEndpoint(ep, out var iep)) _ = ConnectAsync(iep);
        }
        // forget devices not heard from in 10 s
        foreach (var s in _seen.Values)
            if (Environment.TickCount64 - s.LastSeen > 10_000) _seen.TryRemove(s.Id, out _);
        Changed?.Invoke();
    }

    private void SendBeacon()
    {
        var json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["p"] = "edgehop", ["v"] = 1, ["id"] = Id, ["n"] = Name, ["os"] = (int)Os,
            ["port"] = TcpPort, ["fp"] = Fingerprint,
        });
        var bytes = Encoding.UTF8.GetBytes(json);
        foreach (var target in BroadcastAddresses())
        {
            try { _udp!.Send(bytes, bytes.Length, new IPEndPoint(target, DiscoveryPort)); } catch { }
        }
    }

    private static IEnumerable<IPAddress> BroadcastAddresses()
    {
        yield return IPAddress.Broadcast;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                var ip = ua.Address.GetAddressBytes();
                var mask = ua.IPv4Mask.GetAddressBytes();
                var b = new byte[4];
                for (int i = 0; i < 4; i++) b[i] = (byte)(ip[i] | ~mask[i]);
                yield return new IPAddress(b);
            }
        }
    }

    private void DiscoveryLoop()
    {
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var data = _udp!.Receive(ref any);
                using var doc = JsonDocument.Parse(data);
                var r = doc.RootElement;
                if (r.GetProperty("p").GetString() != "edgehop") continue;
                var id = r.GetProperty("id").GetString()!;
                if (id == Id) continue;
                var dev = _seen.GetOrAdd(id, _ => new SeenDevice { Id = id });
                dev.Name = r.GetProperty("n").GetString() ?? "";
                dev.Os = (DeviceOs)r.GetProperty("os").GetInt32();
                dev.Endpoint = new IPEndPoint(any.Address, r.GetProperty("port").GetInt32());
                dev.Fingerprint = r.GetProperty("fp").GetString() ?? "";
                dev.LastSeen = Environment.TickCount64;

                if (dev.Fingerprint != Fingerprint || Get(id) != null) continue;
                bool myTurn = string.CompareOrdinal(Id, id) < 0 || Environment.TickCount64 - dev.FirstSeen > 5000;
                if (myTurn) _ = ConnectAsync(dev.Endpoint);
            }
            catch (Exception) when (!_cts.IsCancellationRequested) { /* malformed beacon, keep going */ }
            catch { return; }
        }
    }

    // ------------------------------------------------------------------ links

    public static bool TryParseEndpoint(string text, out IPEndPoint ep)
    {
        text = text.Trim();
        if (IPEndPoint.TryParse(text, out ep!))
        {
            if (ep.Port == 0) ep.Port = TcpPort;
            return true;
        }
        return false;
    }

    public async Task ConnectAsync(IPEndPoint ep)
    {
        var key = ep.ToString();
        if (!_connecting.TryAdd(key, 0)) return;
        try
        {
            var s = new Socket(ep.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            using var timeout = new CancellationTokenSource(3000);
            await s.ConnectAsync(ep, timeout.Token);
            await Task.Run(() => Adopt(s, initiator: true));
        }
        catch (Exception e)
        {
            LastError = $"{ep}: {e.Message}";
        }
        finally { _connecting.TryRemove(key, out _); }
    }

    private void AcceptLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var s = _listener!.Accept();
                Task.Run(() => { try { Adopt(s, initiator: false); } catch (Exception e) { LastError = e.Message; } });
            }
            catch when (!_cts.IsCancellationRequested) { Thread.Sleep(200); }
            catch { return; }
        }
    }

    private void Adopt(Socket s, bool initiator)
    {
        var (w, h) = _screen();
        PeerLink link;
        try
        {
            link = PeerLink.Handshake(s, initiator, _master, Msg.Hello(Id, Name, Os, w, h));
        }
        catch (Exception e)
        {
            LastError = $"{s.RemoteEndPoint}: {e.Message}";
            Log?.Invoke("handshake failed: " + LastError);
            s.Close();
            return;
        }
        if (link.Id == Id) { link.Close("self"); return; }
        if (Get(link.Id) is { } existing)
        {
            // Keep exactly one link per pair: the one opened by the smaller id wins.
            bool newIsCanonical = string.CompareOrdinal(initiator ? Id : link.Id, initiator ? link.Id : Id) < 0;
            bool oldIsCanonical = string.CompareOrdinal(existing.Initiator ? Id : existing.Id, existing.Initiator ? existing.Id : Id) < 0;
            if (oldIsCanonical || !newIsCanonical) { link.Close("duplicate"); return; }
            existing.Close("replaced");
        }
        _peers[link.Id] = link;
        link.Message += (l, m) => MessageReceived?.Invoke(l, m);
        link.Closed += (l, reason) =>
        {
            _peers.TryRemove(new KeyValuePair<string, PeerLink>(l.Id, l));
            Log?.Invoke($"{l.Name} disconnected: {reason}");
            PeerDisconnected?.Invoke(l, reason);
            Changed?.Invoke();
        };
        link.Start();
        LastError = "";
        Log?.Invoke($"{link.Name} connected ({link.Remote})");
        PeerConnected?.Invoke(link);
        Changed?.Invoke();
    }

    public void Broadcast(Msg m)
    {
        foreach (var p in _peers.Values) p.Send(m);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _beaconTimer?.Dispose();
        try { _listener?.Close(); } catch { }
        try { _udp?.Close(); } catch { }
        foreach (var p in _peers.Values) p.Close("shutdown");
    }
}
