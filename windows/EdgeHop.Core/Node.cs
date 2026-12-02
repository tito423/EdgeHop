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

/// <summary>An IPv4 address of this machine on a real (not virtual / VPN) LAN adapter.</summary>
public sealed record LanAddress(IPAddress Address, int Prefix, string Adapter, bool HasGateway);

/// <summary>
/// The device itself on the network: beacons, discovery, the TCP listener and the set of live
/// links (a full mesh, one link per device pair).
/// </summary>
/// <remarks>
/// Discovery is deliberately redundant, because home networks break it in many ways:
/// <list type="bullet">
/// <item>UDP broadcast beacons (limited and subnet-directed) every 2 s;</item>
/// <item>a unicast beacon back to every device we hear, so one-way broadcast filtering
/// (2.4/5 GHz band bridging, phone power saving) still lets both sides find each other;</item>
/// <item>direct re-dialling of the last address of every device we were paired with, and of
/// addresses typed in by the user;</item>
/// <item>an active subnet scan (outgoing TCP to every LAN address). Outgoing connections pass
/// third-party firewalls (Avast, McAfee …) that silently drop incoming traffic.</item>
/// </list>
/// </remarks>
public sealed class Node : IDisposable
{
    public const int DiscoveryPort = 47800;
    public const int TcpPort = 47801;

    private readonly ConcurrentDictionary<string, PeerLink> _peers = new();
    private readonly ConcurrentDictionary<string, SeenDevice> _seen = new();
    private readonly ConcurrentDictionary<string, byte> _connecting = new();
    private readonly ConcurrentDictionary<string, long> _replied = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<(int w, int h)> _screen;
    private readonly LinkedList<string> _log = new();
    private Socket? _listener;
    private UdpClient? _udp;
    private Timer? _beaconTimer;
    private byte[] _master = [];
    private int _scanning;
    private long _lastScan;
    private long _noPeersSince = Environment.TickCount64;
    private long _ticks;

    public string Id { get; }
    public string Name { get; set; }
    public DeviceOs Os { get; }
    public string Fingerprint { get; private set; } = "";
    public string LastError { get; private set; } = "";

    /// <summary>Endpoints typed in by the user; re-dialled every few seconds while not linked.</summary>
    public ConcurrentDictionary<string, byte> ManualEndpoints { get; } = new();

    /// <summary>Last address (IPv4 text) of every device we were linked to, keyed by device id.</summary>
    public ConcurrentDictionary<string, string> KnownAddresses { get; } = new();

    /// <summary>Scan the LAN automatically while nothing is connected.</summary>
    public bool AutoScan { get; set; } = true;

    public bool Scanning => Volatile.Read(ref _scanning) == 1;
    public string LastScanResult { get; private set; } = "";
    public bool ListenerOk { get; private set; }
    public bool DiscoveryOk { get; private set; }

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

    /// <summary>Diagnostics log, oldest first.</summary>
    public IReadOnlyList<string> LogLines { get { lock (_log) return _log.ToList(); } }

    private void Write(string line)
    {
        lock (_log)
        {
            _log.AddLast($"{DateTime.Now:HH:mm:ss}  {line}");
            while (_log.Count > 300) _log.RemoveFirst();
        }
        Diag.Log(line);
        Log?.Invoke(line);
    }

    public void SetCode(string code)
    {
        _master = KeyDerivation.Master(code);
        Fingerprint = KeyDerivation.Fingerprint(_master);
        foreach (var p in _peers.Values) p.Close("pairing code changed");
        if (_udp != null) Write($"كود الاقتران اتغيّر (بصمة {Fingerprint})");
        Changed?.Invoke();
    }

    public void Start()
    {
        try
        {
            _listener = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp) { DualMode = true };
            _listener.Bind(new IPEndPoint(IPAddress.IPv6Any, TcpPort));
        }
        catch (Exception e) when (e is SocketException or NotSupportedException)
        {
            // IPv6 disabled on this machine: fall back to IPv4 only.
            _listener?.Dispose();
            _listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            _listener.Bind(new IPEndPoint(IPAddress.Any, TcpPort));
        }
        _listener.Listen(16);
        ListenerOk = true;
        new Thread(AcceptLoop) { IsBackground = true, Name = "EdgeHop accept" }.Start();

        _udp = new UdpClient(AddressFamily.InterNetwork);
        _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        if (OperatingSystem.IsWindows())
        {
            // An ICMP "port unreachable" for an earlier datagram must not abort Receive (WSAECONNRESET).
            const int SIO_UDP_CONNRESET = unchecked((int)0x9800000C);
            try { _udp.Client.IOControl(SIO_UDP_CONNRESET, new byte[4], null); } catch { }
        }
        _udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
        _udp.EnableBroadcast = true;
        DiscoveryOk = true;
        new Thread(DiscoveryLoop) { IsBackground = true, Name = "EdgeHop discovery" }.Start();

        var lan = LanAddresses();
        Write(lan.Count == 0
            ? "شغال — بس مفيش شبكة محلية (واي فاي/كابل) متوصلة"
            : $"شغال على {string.Join("، ", lan.Select(a => $"{a.Address} ({a.Adapter})"))} — بصمة الكود {Fingerprint}");
        foreach (var addr in KnownAddresses.Values.Distinct()) _ = ConnectAsync(new IPEndPoint(IPAddress.Parse(addr), TcpPort), quiet: true);

        _beaconTimer = new Timer(_ => Tick(), null, 200, 2000);
    }

    // ------------------------------------------------------------------ discovery

    private void Tick()
    {
        long now = Environment.TickCount64;
        _ticks++;
        try { SendBeacon(); } catch (Exception e) { Write("beacon: " + e.Message); }
        foreach (var ep in ManualEndpoints.Keys)
        {
            if (_peers.Values.Any(p => p.Remote.Address.MapToIPv4().ToString() == ep.Split(':')[0])) continue;
            if (TryParseEndpoint(ep, out var iep)) _ = ConnectAsync(iep);
        }
        // Re-dial paired devices directly every 10 s (unicast works where broadcasts are filtered).
        if (_ticks % 5 == 0)
            foreach (var (id, addr) in KnownAddresses)
                if (Get(id) == null && IPAddress.TryParse(addr, out var ip)) _ = ConnectAsync(new IPEndPoint(ip, TcpPort), quiet: true);

        if (!_peers.IsEmpty) _noPeersSince = now;
        else if (AutoScan && now - _noPeersSince > 8000 && now - _lastScan > 60_000) _ = ScanAsync();

        // forget devices not heard from in 10 s
        foreach (var s in _seen.Values)
            if (now - s.LastSeen > 10_000) _seen.TryRemove(s.Id, out _);
        Changed?.Invoke();
    }

    private byte[] BeaconBytes() => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["p"] = "edgehop", ["v"] = 1, ["id"] = Id, ["n"] = Name, ["os"] = (int)Os,
        ["port"] = TcpPort, ["fp"] = Fingerprint,
    }));

    private void SendBeacon()
    {
        var bytes = BeaconBytes();
        var targets = new HashSet<IPAddress>(BroadcastAddresses());
        foreach (var ep in ManualEndpoints.Keys)
            if (TryParseEndpoint(ep, out var iep)) targets.Add(iep.Address);
        foreach (var addr in KnownAddresses.Values)
            if (IPAddress.TryParse(addr, out var ip)) targets.Add(ip);
        foreach (var target in targets)
        {
            try { _udp!.Send(bytes, bytes.Length, new IPEndPoint(target, DiscoveryPort)); } catch { }
        }
    }

    private void ReplyBeacon(IPAddress to)
    {
        var key = to.ToString();
        long now = Environment.TickCount64;
        if (_replied.TryGetValue(key, out var last) && now - last < 1500) return;
        _replied[key] = now;
        var bytes = BeaconBytes();
        try { _udp!.Send(bytes, bytes.Length, new IPEndPoint(to, DiscoveryPort)); } catch { }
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

    private static readonly string[] VirtualHints =
    [
        "virtual", "vethernet", "hyper-v", "vmware", "virtualbox", "tap-", "tap ", "tailscale", "wireguard", "wintun",
        "vpn", "zerotier", "bluetooth", "loopback", "npcap", "docker", "wsl", "hamachi", "radmin",
    ];

    /// <summary>IPv4 addresses on real Wi-Fi / Ethernet adapters; ones with a default gateway first.</summary>
    public static List<LanAddress> LanAddresses()
    {
        var list = new List<LanAddress>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is not (NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet
                    or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx))
                    continue;
                var desc = (ni.Name + " " + ni.Description).ToLowerInvariant();
                if (VirtualHints.Any(desc.Contains)) continue;
                var props = ni.GetIPProperties();
                bool gw = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var b = ua.Address.GetAddressBytes();
                    if (b[0] == 169 && b[1] == 254) continue;
                    list.Add(new LanAddress(ua.Address, ua.PrefixLength, ni.Name, gw));
                }
            }
        }
        catch { }
        return list.OrderByDescending(a => a.HasGateway).ToList();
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
                bool isNew = !_seen.ContainsKey(id);
                var dev = _seen.GetOrAdd(id, _ => new SeenDevice { Id = id });
                dev.Name = r.GetProperty("n").GetString() ?? "";
                dev.Os = (DeviceOs)r.GetProperty("os").GetInt32();
                dev.Endpoint = new IPEndPoint(any.Address, r.GetProperty("port").GetInt32());
                dev.Fingerprint = r.GetProperty("fp").GetString() ?? "";
                dev.LastSeen = Environment.TickCount64;
                if (isNew)
                    Write(dev.Fingerprint == Fingerprint
                        ? $"لقيت {dev.Name} على {any.Address}"
                        : $"لقيت {dev.Name} على {any.Address} بس كود الاقتران مختلف");

                if (dev.Fingerprint != Fingerprint || Get(id) != null) continue;
                ReplyBeacon(any.Address);
                bool myTurn = string.CompareOrdinal(Id, id) < 0 || Environment.TickCount64 - dev.FirstSeen > 5000;
                if (myTurn) _ = ConnectAsync(dev.Endpoint);
            }
            catch (Exception) when (!_cts.IsCancellationRequested) { /* malformed beacon, keep going */ }
            catch { return; }
        }
    }

    // ------------------------------------------------------------------ active scan

    /// <summary>
    /// Dials the EdgeHop port on every address of each LAN subnet (at most a /24 per adapter).
    /// Finds devices whose broadcasts never arrive, and works even when this PC's own firewall
    /// blocks incoming connections, because the connections are outgoing.
    /// </summary>
    public Task ScanAsync()
    {
        if (Interlocked.Exchange(ref _scanning, 1) == 1) return Task.CompletedTask;
        _lastScan = Environment.TickCount64;
        Changed?.Invoke();
        return Task.Run(async () =>
        {
            try
            {
                var nets = LanAddresses();
                if (nets.Count == 0)
                {
                    LastScanResult = "مفيش شبكة محلية متوصلة";
                    Write("البحث: مفيش واي فاي أو كابل شبكة متوصل");
                    return;
                }
                var hosts = new List<IPAddress>();
                var mine = new HashSet<string>(nets.Select(n => n.Address.ToString()));
                foreach (var n in nets.Take(3))
                {
                    int prefix = Math.Clamp(n.Prefix, 24, 30);
                    uint ip = ToUInt(n.Address);
                    uint mask = prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);
                    uint net = ip & mask, bcast = net | ~mask;
                    for (uint h = net + 1; h < bcast; h++)
                    {
                        var a = FromUInt(h);
                        if (!mine.Contains(a.ToString())) hosts.Add(a);
                    }
                }
                var connected = new HashSet<string>(_peers.Values.Select(p => p.Remote.Address.MapToIPv4().ToString()));
                hosts.RemoveAll(h => connected.Contains(h.ToString()));
                Write($"بيدوّر في الشبكة ({string.Join("، ", nets.Take(3).Select(n => $"{n.Address}/{Math.Clamp(n.Prefix, 24, 30)}"))}) …");

                var found = new ConcurrentBag<string>();
                using var gate = new SemaphoreSlim(64);
                await Task.WhenAll(hosts.Select(async h =>
                {
                    await gate.WaitAsync();
                    try { if (await ProbeAsync(h)) found.Add(h.ToString()); }
                    finally { gate.Release(); }
                }));
                LastScanResult = found.IsEmpty ? "مفيش جهاز رد" : string.Join("، ", found.OrderBy(x => x));
                Write(found.IsEmpty
                    ? $"البحث خلص: مفيش جهاز رد على المنفذ {TcpPort}. اتأكد إن EdgeHop مفتوح على الموبايل وإنه على نفس الواي فاي"
                    : $"البحث خلص: لقيت EdgeHop على {LastScanResult}");
            }
            catch (Exception e) { Write("البحث فشل: " + e.Message); }
            finally
            {
                _lastScan = Environment.TickCount64;
                Volatile.Write(ref _scanning, 0);
                Changed?.Invoke();
            }
        });
    }

    private async Task<bool> ProbeAsync(IPAddress ip)
    {
        var ep = new IPEndPoint(ip, TcpPort);
        var key = ep.ToString();
        if (!_connecting.TryAdd(key, 0)) return false;
        var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            using (var timeout = new CancellationTokenSource(600))
                await s.ConnectAsync(ep, timeout.Token);
        }
        catch
        {
            s.Dispose();
            _connecting.TryRemove(key, out _);
            return false;
        }
        try { await Task.Run(() => Adopt(s, initiator: true, scan: true)); }
        finally { _connecting.TryRemove(key, out _); }
        return true;
    }

    private static uint ToUInt(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    private static IPAddress FromUInt(uint v) => new([(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);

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

    public async Task ConnectAsync(IPEndPoint ep, bool quiet = false)
    {
        var key = ep.ToString();
        if (!_connecting.TryAdd(key, 0)) return;
        var s = new Socket(ep.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            using var timeout = new CancellationTokenSource(3000);
            await s.ConnectAsync(ep, timeout.Token);
            await Task.Run(() => Adopt(s, initiator: true));
        }
        catch (Exception e)
        {
            s.Dispose();
            if (!quiet)
            {
                var why = e is OperationCanceledException ? "مفيش رد (الجهاز مقفول أو مش على نفس الشبكة أو جدار ناري)" : e.Message;
                LastError = $"{ep.Address}: {why}";
                Write($"فشل الاتصال بـ {ep.Address}: {why}");
            }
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

    private void Adopt(Socket s, bool initiator, bool scan = false)
    {
        var (w, h) = _screen();
        PeerLink link;
        var who = (s.RemoteEndPoint as IPEndPoint)?.Address.MapToIPv4().ToString() ?? "?";
        try
        {
            link = PeerLink.Handshake(s, initiator, _master, Msg.Hello(Id, Name, Os, w, h));
        }
        catch (Exception e)
        {
            bool mismatch = e.Message.Contains("pairing");
            if (!scan || mismatch)
            {
                LastError = mismatch ? $"{who}: كود الاقتران مختلف" : $"{who}: {e.Message}";
                Write(mismatch ? $"{who} فيه EdgeHop بس كود الاقتران مختلف — اكتب نفس الكود على الجهازين" : $"فشل الاقتران مع {who}: {e.Message}");
            }
            s.Close();
            Changed?.Invoke();
            return;
        }
        if (link.Id == Id) { link.Close("self"); return; }
        lock (_peers)
        {
            if (Get(link.Id) is { } existing)
            {
                // Keep exactly one link per pair: the one opened by the smaller id wins.
                bool newIsCanonical = string.CompareOrdinal(initiator ? Id : link.Id, initiator ? link.Id : Id) < 0;
                bool oldIsCanonical = string.CompareOrdinal(existing.Initiator ? Id : existing.Id, existing.Initiator ? existing.Id : Id) < 0;
                if (oldIsCanonical || !newIsCanonical) { link.Close("duplicate"); return; }
                existing.Close("replaced");
            }
            _peers[link.Id] = link;
        }
        link.Message += (l, m) => MessageReceived?.Invoke(l, m);
        link.Closed += (l, reason) =>
        {
            if (!_peers.TryRemove(new KeyValuePair<string, PeerLink>(l.Id, l))) return;
            if (reason is not ("duplicate" or "replaced" or "self")) Write($"{l.Name} اتفصل: {reason}");
            PeerDisconnected?.Invoke(l, reason);
            Changed?.Invoke();
        };
        link.Start();
        LastError = "";
        KnownAddresses[link.Id] = link.Remote.Address.MapToIPv4().ToString();
        Write($"{link.Name} اتصل ({link.Remote.Address.MapToIPv4()})");
        PeerConnected?.Invoke(link);
        Changed?.Invoke();
    }

    public void Broadcast(Msg m)
    {
        foreach (var p in _peers.Values) p.Send(m);
    }

    public void Disconnect(string id) => Get(id)?.Close("disconnected by user");

    public void Dispose()
    {
        _cts.Cancel();
        _beaconTimer?.Dispose();
        try { _listener?.Close(); } catch { }
        try { _udp?.Close(); } catch { }
        foreach (var p in _peers.Values) p.Close("shutdown");
    }
}
