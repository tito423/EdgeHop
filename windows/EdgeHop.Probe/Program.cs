// EdgeHop.Probe — a scriptable fake device for testing EdgeHop peers without a second machine.
//
//   EdgeHop.Probe <host[:port]> <pairing code> [commands...]
//
// Commands (run in order):
//   enter <L|R|T|B|N> <pos 0..65535>   take control of the peer, cursor appears at that edge
//   move <dx> <dy> [times] [delayMs]   relative motion
//   click [button] | down [button] | up [button]
//   wheel <v> [h]
//   key <vk hex> | text <string>       key press (down+up) / text-only input
//   release                            give control back
//   clip <text>                        push clipboard text
//   wait <ms>                          sleep; incoming messages are printed meanwhile
//   bench <n>                          measure n PING round trips
using System.Diagnostics;
using System.Net.Sockets;
using EdgeHop.Core;

if (args.Length < 2)
{
    Console.WriteLine("usage: EdgeHop.Probe <host[:port]> <code> [commands...]");
    return 2;
}

if (!Node.TryParseEndpoint(args[0].Contains(':') ? args[0] : args[0] + ":" + Node.TcpPort, out var ep))
{
    Console.WriteLine("bad endpoint");
    return 2;
}

var sw = Stopwatch.StartNew();
var master = KeyDerivation.Master(args[1]);
Console.WriteLine($"fingerprint {KeyDerivation.Fingerprint(master)} (kdf {sw.ElapsedMilliseconds} ms)");

var sock = new Socket(ep.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
sock.Connect(ep);
var link = PeerLink.Handshake(sock, true, master, Msg.Hello("probe-" + Environment.ProcessId, "Probe", DeviceOs.Windows, 1920, 1080));
Console.WriteLine($"connected to '{link.Name}' os={link.Os} screen={link.ScreenW}x{link.ScreenH}");

var pongs = new System.Collections.Concurrent.BlockingCollection<Msg>();
link.Message += (_, m) => Console.WriteLine($"  <- {m}");
link.Closed += (_, r) => Console.WriteLine("  closed: " + r);
link.Start();

int i = 2;
string Next() => args[i++];
bool HasNumber() => i < args.Length && int.TryParse(args[i], out _);

while (i < args.Length)
{
    var cmd = Next();
    switch (cmd)
    {
        case "enter":
            var edge = Next() switch { "L" => Edge.Left, "R" => Edge.Right, "T" => Edge.Top, "B" => Edge.Bottom, _ => Edge.None };
            link.Send(Msg.Enter(edge, int.Parse(Next()), link.Id == "" ? "" : "probe-" + Environment.ProcessId));
            break;
        case "move":
            int dx = int.Parse(Next()), dy = int.Parse(Next());
            int times = HasNumber() ? int.Parse(Next()) : 1;
            int delay = HasNumber() ? int.Parse(Next()) : 8;
            for (int t = 0; t < times; t++) { link.Send(Msg.Move(dx, dy)); Thread.Sleep(delay); }
            break;
        case "click":
            int b = HasNumber() ? int.Parse(Next()) : 1;
            link.Send(Msg.Button(b, true)); Thread.Sleep(30); link.Send(Msg.Button(b, false));
            break;
        case "down": link.Send(Msg.Button(HasNumber() ? int.Parse(Next()) : 1, true)); break;
        case "up": link.Send(Msg.Button(HasNumber() ? int.Parse(Next()) : 1, false)); break;
        case "wheel":
            int v = int.Parse(Next());
            link.Send(Msg.Wheel(v, HasNumber() ? int.Parse(Next()) : 0));
            break;
        case "key":
            int vk = Convert.ToInt32(Next(), 16);
            link.Send(Msg.Key(vk, 0, false, false, KeyMods.None, ""));
            link.Send(Msg.Key(vk, 0, true, false, KeyMods.None, ""));
            break;
        case "text":
            link.Send(Msg.Key(0, 0, false, false, KeyMods.None, Next()));
            break;
        case "release": link.Send(Msg.Release()); break;
        case "clip": link.Send(Msg.Clipboard(Next())); break;
        case "wait": Thread.Sleep(int.Parse(Next())); break;
        case "bench":
            int n = int.Parse(Next());
            Thread.Sleep(1500);
            Console.WriteLine($"  rtt (from link pings) = {link.RttMs:0.00} ms");
            var samples = new List<double>();
            for (int k = 0; k < n; k++) { Thread.Sleep(1050); samples.Add(link.RttMs); }
            samples.Sort();
            Console.WriteLine($"  rtt median {samples[samples.Count / 2]:0.00} ms, max {samples[^1]:0.00} ms over {n} pings");
            break;
        default:
            Console.WriteLine("unknown command " + cmd);
            return 2;
    }
}
Thread.Sleep(300);
link.Close("done");
return 0;
