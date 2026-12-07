package app.edgehop

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.net.ConnectivityManager
import android.net.LinkProperties
import android.net.Network
import android.net.NetworkCapabilities
import android.net.NetworkRequest
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.PowerManager
import android.os.SystemClock
import android.util.Log
import org.json.JSONObject
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.Inet4Address
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.ServerSocket
import java.net.Socket
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicInteger

/** What the phone does with input that arrives from a controller (implemented by the accessibility service). */
interface InputSink {
    fun onEnter(edge: Int, pos: Int)
    fun onMove(dx: Int, dy: Int)
    fun onButton(button: Int, down: Boolean)
    fun onWheel(v: Int, h: Int)
    fun onKey(vk: Int, up: Boolean, mods: Int, text: String)
    fun onRelease()
}

data class SeenDevice(
    val id: String, var name: String, var os: Int, var address: InetAddress, var port: Int,
    var fingerprint: String, val firstSeen: Long = SystemClock.elapsedRealtime(), var lastSeen: Long = firstSeen,
)

/**
 * The phone on the network: discovery, links, and who-controls-whom. Lives as long as the
 * process (kept alive by the accessibility service).
 */
object Engine {
    const val DISCOVERY_PORT = 47800
    const val TCP_PORT = 47801
    private const val TAG = "EdgeHop"

    private lateinit var app: Context
    private val main = Handler(Looper.getMainLooper())
    private val io = Executors.newCachedThreadPool()
    private val peers = ConcurrentHashMap<String, PeerLink>()
    private val seen = ConcurrentHashMap<String, SeenDevice>()
    private val connecting = ConcurrentHashMap.newKeySet<String>()
    private val listeners = mutableSetOf<() -> Unit>()

    @Volatile private var master = ByteArray(0)
    @Volatile var fingerprint = ""; private set
    @Volatile var lastError = ""; private set
    @Volatile var started = false; private set
    @Volatile var sink: InputSink? = null

    lateinit var id: String; private set
    var name: String = Build.MODEL; private set

    // target state: who is driving this phone
    @Volatile var controllerId: String? = null; private set
    @Volatile private var entryEdge = Edge.NONE
    @Volatile private var entryNeighbor = ""

    // controller state: which device the phone's touchpad drives
    @Volatile var remoteId: String? = null; private set

    @Volatile private var udp: DatagramSocket? = null
    @Volatile private var lanNetwork: Network? = null
    /** This phone's address on the Wi-Fi / Ethernet LAN ("" when not connected). */
    @Volatile var lanIp: String = ""; private set
    @Volatile private var lanPrefix = 24
    @Volatile var scanning = false; private set
    @Volatile var scanFound = ""; private set
    @Volatile private var lastScan = 0L
    @Volatile private var noPeersSince = SystemClock.elapsedRealtime()
    /** Set by the UI while it is visible: allows periodic automatic subnet scans. */
    @Volatile var uiVisible = false
    private val replied = ConcurrentHashMap<String, Long>()
    private val logLines = ArrayDeque<String>()
    private var server: ServerSocket? = null
    private var wifiLock: WifiManager.WifiLock? = null
    private var multicastLock: WifiManager.MulticastLock? = null
    private var wakeLock: PowerManager.WakeLock? = null
    @Volatile private var lastClipboard = ""

    private val prefs get() = app.getSharedPreferences("edgehop", Context.MODE_PRIVATE)

    // ------------------------------------------------------------------ settings

    var code: String
        get() = prefs.getString("code", null) ?: Crypto.newCode().also { prefs.edit().putString("code", it).apply() }
        set(v) { prefs.edit().putString("code", v).apply() }

    var cursorSpeed: Float
        get() = prefs.getFloat("speed", 2.0f)
        set(v) { prefs.edit().putFloat("speed", v).apply() }

    /** Pointer scale, 0.7 .. 2.0. */
    var cursorSize: Float
        get() = prefs.getFloat("cursorSize", 1.0f)
        set(v) { prefs.edit().putFloat("cursorSize", v).apply() }

    /** Index into [CURSOR_COLORS]. */
    var cursorColor: Int
        get() = prefs.getInt("cursorColor", 0)
        set(v) { prefs.edit().putInt("cursorColor", v).apply() }

    /** Mouse-wheel scroll distance multiplier, 0.5 .. 3.0. */
    var scrollSpeed: Float
        get() = prefs.getFloat("scrollSpeed", 1.0f)
        set(v) { prefs.edit().putFloat("scrollSpeed", v).apply() }

    /** Reverse the wheel direction ("natural" scrolling). */
    var naturalScroll: Boolean
        get() = prefs.getBoolean("naturalScroll", false)
        set(v) { prefs.edit().putBoolean("naturalScroll", v).apply() }

    var clipboardSync: Boolean
        get() = prefs.getBoolean("clipboardSync", true)
        set(v) { prefs.edit().putBoolean("clipboardSync", v).apply() }

    /** Scan the subnet automatically while the app is open and nothing is connected. */
    var autoScan: Boolean
        get() = prefs.getBoolean("autoScan", true)
        set(v) { prefs.edit().putBoolean("autoScan", v).apply() }

    /** Touchpad-mode pointer speed multiplier, 0.5 .. 3.0. */
    var touchpadSpeed: Float
        get() = prefs.getFloat("touchpadSpeed", 1.0f)
        set(v) { prefs.edit().putFloat("touchpadSpeed", v).apply() }

    /** Short vibration when the pointer arrives on the phone. */
    var vibrateOnEnter: Boolean
        get() = prefs.getBoolean("vibrate", true)
        set(v) { prefs.edit().putBoolean("vibrate", v).apply() }

    /** ARGB fill colours for the pointer (the pressed state always uses the accent). */
    val CURSOR_COLORS = intArrayOf(
        0xFFFFFFFF.toInt(), 0xFF111827.toInt(), 0xFF6366F1.toInt(), 0xFF10B981.toInt(), 0xFFF59E0B.toInt(), 0xFFEF4444.toInt(),
    )

    /** Last address of every device we were linked to, so we can dial it directly next time. */
    private var knownAddrs: Map<String, String>
        get() = prefs.getStringSet("knownAddrs", emptySet())!!
            .mapNotNull { e -> e.split('|').takeIf { it.size == 2 }?.let { it[0] to it[1] } }.toMap()
        set(v) { prefs.edit().putStringSet("knownAddrs", v.map { "${it.key}|${it.value}" }.toSet()).apply() }

    fun forgetManual(ep: String) { manualPeers = manualPeers - ep }

    var manualPeers: Set<String>
        get() = prefs.getStringSet("manual", emptySet())!!.toSet()
        set(v) { prefs.edit().putStringSet("manual", v).apply() }

    fun init(context: Context) {
        if (::app.isInitialized) return
        app = context.applicationContext
        id = prefs.getString("id", null) ?: UUID.randomUUID().toString().replace("-", "").take(16).also {
            prefs.edit().putString("id", it).apply()
        }
        name = prefs.getString("name", null) ?: (Build.MANUFACTURER.replaceFirstChar { it.uppercase() } + " " + Build.MODEL)
        val wm = app.getSystemService(Context.WIFI_SERVICE) as WifiManager
        multicastLock = wm.createMulticastLock("edgehop-discovery").apply { setReferenceCounted(false) }
        @Suppress("DEPRECATION")
        val mode = if (Build.VERSION.SDK_INT >= 29) WifiManager.WIFI_MODE_FULL_LOW_LATENCY else WifiManager.WIFI_MODE_FULL_HIGH_PERF
        wifiLock = wm.createWifiLock(mode, "edgehop-low-latency").apply { setReferenceCounted(false) }
        val pm = app.getSystemService(Context.POWER_SERVICE) as PowerManager
        wakeLock = pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "edgehop:link").apply { setReferenceCounted(false) }
        watchLan()
    }

    /**
     * Follow the Wi-Fi / Ethernet network and bind the process to it. When the Wi-Fi has no
     * internet, Android makes mobile data the default network and sockets that are not bound to
     * the Wi-Fi cannot reach the PC at all. EdgeHop only ever talks to the LAN.
     */
    private fun watchLan() {
        val cm = app.getSystemService(Context.CONNECTIVITY_SERVICE) as ConnectivityManager
        val cb = object : ConnectivityManager.NetworkCallback() {
            override fun onAvailable(network: Network) { onLan(cm, network, null) }
            override fun onLinkPropertiesChanged(network: Network, lp: LinkProperties) { onLan(cm, network, lp) }
            override fun onLost(network: Network) {
                if (lanNetwork != network) return
                lanNetwork = null; lanIp = ""
                try { cm.bindProcessToNetwork(null) } catch (_: Exception) {}
                log("الواي فاي اتقطع")
                notifyChanged()
            }
        }
        for (transport in intArrayOf(NetworkCapabilities.TRANSPORT_WIFI, NetworkCapabilities.TRANSPORT_ETHERNET)) {
            try {
                val req = NetworkRequest.Builder().addTransportType(transport)
                    .removeCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET).build()
                cm.registerNetworkCallback(req, if (transport == NetworkCapabilities.TRANSPORT_WIFI) cb else object : ConnectivityManager.NetworkCallback() {
                    override fun onAvailable(network: Network) { if (lanNetwork == null) onLan(cm, network, null) }
                })
            } catch (e: Exception) { log("network callback: ${e.message}") }
        }
    }

    private fun onLan(cm: ConnectivityManager, network: Network, props: LinkProperties?) {
        val lp = props ?: cm.getLinkProperties(network) ?: return
        val la = lp.linkAddresses.firstOrNull { it.address is Inet4Address } ?: return
        val ip = la.address.hostAddress ?: return
        val changed = network != lanNetwork || ip != lanIp
        lanNetwork = network; lanIp = ip; lanPrefix = la.prefixLength
        if (!changed) return
        try { cm.bindProcessToNetwork(network) } catch (_: Exception) {}
        log("الشبكة المحلية: $ip/${la.prefixLength}")
        if (started) io.execute { openUdp(); sendBeacon(); notifyChanged() }
        notifyChanged()
    }

    // ------------------------------------------------------------------ diagnostics log

    fun log(line: String) {
        val t = java.text.SimpleDateFormat("HH:mm:ss", java.util.Locale.US).format(java.util.Date())
        synchronized(logLines) {
            logLines.addLast("$t  $line")
            while (logLines.size > 200) logLines.removeFirst()
        }
        Log.i(TAG, line)
    }

    /** Newest last. */
    val logSnapshot: List<String> get() = synchronized(logLines) { logLines.toList() }

    fun setName(n: String) {
        name = n.ifBlank { Build.MODEL }
        prefs.edit().putString("name", name).apply()
    }

    @Synchronized
    fun start() {
        if (started) return
        started = true
        KeepAliveService.ensureRunning(app)
        io.execute {
            master = Crypto.master(code)
            fingerprint = Crypto.fingerprint(master)
            notifyChanged()
            try {
                server = ServerSocket().apply { reuseAddress = true; bind(InetSocketAddress(TCP_PORT)) }
                io.execute(::acceptLoop)
            } catch (e: Exception) { lastError = "TCP $TCP_PORT: ${e.message}"; log(lastError) }
            openUdp()
            log("EdgeHop شغال — بصمة الكود $fingerprint")
            for ((_, addr) in knownAddrs) connect(addr, TCP_PORT, quiet = true)
            io.execute(::tickLoop)
        }
    }

    /** (Re)opens the discovery socket; called at start and whenever the LAN changes. */
    @Synchronized
    private fun openUdp() {
        try { udp?.close() } catch (_: Exception) {}
        try {
            val u = DatagramSocket(null).apply { reuseAddress = true; broadcast = true; bind(InetSocketAddress(DISCOVERY_PORT)) }
            udp = u
            io.execute { discoveryLoop(u) }
        } catch (e: Exception) {
            lastError = "UDP $DISCOVERY_PORT: ${e.message}"
            log(lastError)
        }
    }

    fun changeCode(newCode: String) {
        code = newCode
        io.execute {
            master = Crypto.master(newCode)
            fingerprint = Crypto.fingerprint(master)
            peers.values.forEach { it.close("pairing code changed") }
            log("كود الاقتران اتغيّر (بصمة $fingerprint)")
            sendBeacon()
            notifyChanged()
        }
    }

    // ------------------------------------------------------------------ observers (UI)

    fun addListener(l: () -> Unit) = synchronized(listeners) { listeners += l }
    fun removeListener(l: () -> Unit) = synchronized(listeners) { listeners -= l }
    private fun notifyChanged() = main.post { synchronized(listeners) { listeners.toList() }.forEach { it() } }

    val peerList: List<PeerLink> get() = peers.values.filter { !it.closed }
    val seenList: List<SeenDevice> get() = seen.values.toList()
    fun get(id: String?): PeerLink? = id?.let { peers[it] }?.takeIf { !it.closed }

    // ------------------------------------------------------------------ discovery

    private fun tickLoop() {
        while (true) {
            try {
                sendBeacon()
                for (ep in manualPeers) {
                    val host = ep.substringBefore(':')
                    if (peers.values.none { it.remote.address.hostAddress == host }) connect(host, ep.substringAfter(':', "$TCP_PORT").toIntOrNull() ?: TCP_PORT)
                }
                val now = SystemClock.elapsedRealtime()
                if (peers.isNotEmpty()) noPeersSince = now
                // Re-dial devices we were paired with: unicast works where broadcasts are filtered.
                if (peers.isEmpty() && (now / 2000) % 2 == 0L) {
                    for ((did, addr) in knownAddrs) if (get(did) == null) connect(addr, TCP_PORT, quiet = true)
                }
                if (autoScan && uiVisible && peers.isEmpty() && now - noPeersSince > 6000 && now - lastScan > 30_000) scanSubnet()
                seen.values.removeAll { now - it.lastSeen > 10_000 }
                // Hold the multicast lock only while we may still need to hear new devices.
                if (peers.isEmpty() || seen.values.any { it.fingerprint == fingerprint && get(it.id) == null }) multicastLock?.acquire()
                else multicastLock?.release()
                if (peers.isEmpty()) {
                    wifiLock?.release()
                    if (wakeLock?.isHeld == true) wakeLock?.release()
                } else {
                    wifiLock?.acquire()
                    if (wakeLock?.isHeld != true) wakeLock?.acquire()
                }
                notifyChanged()
                Thread.sleep(2000)
            } catch (e: InterruptedException) {
                return
            } catch (e: Exception) {
                Log.w(TAG, "tick", e)
                Thread.sleep(2000)
            }
        }
    }

    private fun beaconBytes() = JSONObject().put("p", "edgehop").put("v", 1).put("id", id).put("n", name)
        .put("os", Os.ANDROID).put("port", TCP_PORT).put("fp", fingerprint).toString().toByteArray()

    private fun sendBeacon() {
        val u = udp ?: return
        val json = beaconBytes()
        val targets = broadcastAddresses().toMutableList()
        // Unicast too: many routers do not forward broadcasts between the 2.4 and 5 GHz bands.
        for (ep in manualPeers) try { targets += InetAddress.getByName(ep.substringBefore(':')) } catch (_: Exception) {}
        for (addr in knownAddrs.values) try { targets += InetAddress.getByName(addr) } catch (_: Exception) {}
        for (addr in targets.distinct()) {
            try { u.send(DatagramPacket(json, json.size, addr, DISCOVERY_PORT)) } catch (_: Exception) {}
        }
    }

    /** Answers a beacon with a unicast one, so a device whose broadcasts reach us also learns about us. */
    private fun replyBeacon(to: InetAddress) {
        val key = to.hostAddress ?: return
        val now = SystemClock.elapsedRealtime()
        if (now - (replied[key] ?: 0L) < 1500) return
        replied[key] = now
        val json = beaconBytes()
        try { udp?.send(DatagramPacket(json, json.size, to, DISCOVERY_PORT)) } catch (_: Exception) {}
    }

    private fun broadcastAddresses(): List<InetAddress> {
        val list = mutableListOf<InetAddress>(InetAddress.getByName("255.255.255.255"))
        try {
            for (ni in NetworkInterface.getNetworkInterfaces()) {
                if (!ni.isUp || ni.isLoopback) continue
                for (ia in ni.interfaceAddresses) if (ia.address is Inet4Address) ia.broadcast?.let { list += it }
            }
        } catch (_: Exception) {}
        lanBroadcast()?.let { list += it }
        return list.distinct()
    }

    private fun lanBroadcast(): InetAddress? {
        if (lanIp.isEmpty()) return null
        return try {
            val ip = InetAddress.getByName(lanIp).address
            val mask = if (lanPrefix <= 0) 0 else (-1 shl (32 - lanPrefix))
            val v = ((ip[0].toInt() and 0xFF) shl 24) or ((ip[1].toInt() and 0xFF) shl 16) or
                ((ip[2].toInt() and 0xFF) shl 8) or (ip[3].toInt() and 0xFF)
            val b = v or mask.inv()
            InetAddress.getByAddress(byteArrayOf((b ushr 24).toByte(), (b ushr 16).toByte(), (b ushr 8).toByte(), b.toByte()))
        } catch (_: Exception) { null }
    }

    private fun discoveryLoop(u: DatagramSocket) {
        val buf = ByteArray(2048)
        while (!u.isClosed) {
            try {
                val p = DatagramPacket(buf, buf.size)
                u.receive(p)
                val j = JSONObject(String(p.data, 0, p.length))
                if (j.optString("p") != "edgehop") continue
                val did = j.getString("id")
                if (did == id) continue
                val dev = seen.getOrPut(did) {
                    SeenDevice(did, "", 0, p.address, TCP_PORT, "")
                }
                dev.name = j.optString("n"); dev.os = j.optInt("os"); dev.address = p.address
                dev.port = j.optInt("port", TCP_PORT); dev.fingerprint = j.optString("fp")
                dev.lastSeen = SystemClock.elapsedRealtime()
                if (dev.fingerprint != fingerprint || get(did) != null) continue
                replyBeacon(p.address)
                val myTurn = id < did || SystemClock.elapsedRealtime() - dev.firstSeen > 5000
                if (myTurn) connect(dev.address.hostAddress!!, dev.port)
            } catch (e: Exception) {
                if (u.isClosed) return
            }
        }
    }

    // ------------------------------------------------------------------ links

    fun connect(host: String, port: Int = TCP_PORT, quiet: Boolean = false) {
        val key = "$host:$port"
        if (!connecting.add(key)) return
        io.execute {
            try {
                val s = Socket()
                s.connect(InetSocketAddress(host, port), 3000)
                adopt(s, initiator = true)
            } catch (e: Exception) {
                if (!quiet) {
                    lastError = "$key: ${e.message}"
                    log("فشل الاتصال بـ $key: ${e.message}")
                    notifyChanged()
                }
            } finally {
                connecting.remove(key)
            }
        }
    }

    /**
     * Dials every address of the local /24 on the EdgeHop port. This finds the PC even when
     * broadcasts are filtered (router band isolation, phone power saving).
     */
    fun scanSubnet() {
        if (scanning) return
        val ip = lanIp
        if (ip.isEmpty()) { log("مش متوصل بواي فاي — مفيش شبكة أدوّر فيها"); notifyChanged(); return }
        scanning = true
        scanFound = ""
        lastScan = SystemClock.elapsedRealtime()
        val base = ip.substringBeforeLast('.')
        log("بيدوّر في الشبكة $base.0/24 …")
        notifyChanged()
        val pool = Executors.newFixedThreadPool(48)
        val pending = AtomicInteger(254)
        val found = java.util.Collections.synchronizedList(mutableListOf<String>())
        val mine = try {
            NetworkInterface.getNetworkInterfaces().toList().flatMap { it.inetAddresses.toList() }.mapNotNull { it.hostAddress }.toSet()
        } catch (_: Exception) { setOf(ip) }
        for (i in 1..254) {
            val host = "$base.$i"
            pool.execute {
                try {
                    if (host != ip && host !in mine && peers.values.none { it.remote.address.hostAddress == host } && connecting.add("$host:$TCP_PORT")) {
                        val s = Socket()
                        try {
                            s.connect(InetSocketAddress(host, TCP_PORT), 400)
                            found += host
                            adopt(s, initiator = true, scan = true)
                        } catch (_: Exception) {
                            try { s.close() } catch (_: Exception) {}
                        } finally {
                            connecting.remove("$host:$TCP_PORT")
                        }
                    }
                } finally {
                    if (pending.decrementAndGet() == 0) {
                        pool.shutdown()
                        scanning = false
                        lastScan = SystemClock.elapsedRealtime()
                        scanFound = found.joinToString(", ")
                        log(if (found.isEmpty()) "البحث خلص: مفيش جهاز رد على المنفذ $TCP_PORT" else "البحث خلص: لقيت EdgeHop على $scanFound")
                        notifyChanged()
                    }
                }
            }
        }
    }

    private fun acceptLoop() {
        val srv = server ?: return
        while (!srv.isClosed) {
            try {
                val s = srv.accept()
                io.execute { adopt(s, initiator = false) }
            } catch (_: Exception) {
                if (srv.isClosed) return
            }
        }
    }

    private fun screenSize(): Pair<Int, Int> {
        val dm = app.resources.displayMetrics
        return dm.widthPixels to dm.heightPixels
    }

    private fun adopt(s: Socket, initiator: Boolean, scan: Boolean = false) {
        val (w, h) = screenSize()
        val link = try {
            PeerLink.handshake(s, initiator, master, Msg.hello(id, name, Os.ANDROID, w, h))
        } catch (e: Exception) {
            val who = s.inetAddress?.hostAddress
            val mismatch = e.message?.contains("pairing") == true
            if (!scan || mismatch) {
                lastError = if (mismatch) "$who: كود الاقتران مختلف" else "$who: ${e.message}"
                log("فشل الاقتران مع $who: ${if (mismatch) "كود الاقتران مختلف عن الجهاز ده" else e.message}")
            }
            try { s.close() } catch (_: Exception) {}
            notifyChanged()
            return
        }
        if (link.id == id) { link.close("self"); return }
        synchronized(peers) {
            val existing = get(link.id)
            if (existing != null) {
                fun canonical(l: PeerLink, init: Boolean) = (if (init) id else l.id) < (if (init) l.id else id)
                if (canonical(existing, existing.initiator) || !canonical(link, initiator)) { link.close("duplicate"); return }
                existing.close("replaced")
            }
            peers[link.id] = link
        }
        link.onMessage = ::onMessage
        link.onClosed = { l, reason ->
            peers.remove(l.id, l)
            log("${l.name} اتفصل: $reason")
            if (controllerId == l.id) { controllerId = null; sink?.onRelease() }
            if (remoteId == l.id) remoteId = null
            notifyChanged()
            val retryable = reason != "replaced" && reason != "duplicate" && reason != "pairing code changed" && reason != "self"
            val host = l.remote.address.hostAddress
            if (retryable && !host.isNullOrEmpty()) {
                main.postDelayed({ if (get(l.id) == null) connect(host, TCP_PORT, quiet = true) }, 1500)
            }
        }
        KeepAliveService.ensureRunning(app)
        link.start()
        lastError = ""
        link.remote.address.hostAddress?.let { addr -> knownAddrs = knownAddrs + (link.id to addr) }
        log("${link.name} اتصل (${link.remote.address.hostAddress})")
        notifyChanged()
    }

    fun broadcast(m: Msg) = peers.values.forEach { it.send(m) }

    // ------------------------------------------------------------------ routing

    private fun onMessage(link: PeerLink, m: Msg) {
        if (BuildConfig.DEBUG && m.type != T.MOVE) Log.d(TAG, "<- ${link.name}: $m")
        when (m.type) {
            T.ENTER -> {
                val s = sink
                if (s == null) {
                    // Accessibility is off: bounce the pointer straight back so it never gets lost.
                    val back = m.s.ifEmpty { link.id }
                    link.send(Msg.leave(back, Edge.opposite(m.a), m.b))
                    return
                }
                remoteId = null
                controllerId = link.id
                entryEdge = m.a
                entryNeighbor = m.s
                s.onEnter(m.a, m.b)
                notifyChanged()
            }
            T.RELEASE -> if (controllerId == link.id) { controllerId = null; sink?.onRelease(); notifyChanged() }
            T.MOVE -> if (controllerId == link.id) sink?.onMove(m.a, m.b)
            T.BUTTON -> if (controllerId == link.id) sink?.onButton(m.a, m.b == 1)
            T.WHEEL -> if (controllerId == link.id) sink?.onWheel(m.a, m.b)
            T.KEY -> if (controllerId == link.id) sink?.onKey(m.a, m.keyUp, m.d, m.s)
            T.LEAVE -> if (remoteId == link.id) {
                if (m.s == id) {
                    // The pointer came "home" to a phone driven from its own touchpad: bounce it back.
                    link.send(Msg.enter(Edge.opposite(m.a), m.b, ""))
                } else {
                    val next = get(m.s)
                    if (next != null) { remoteId = next.id; next.send(Msg.enter(m.a, m.b, link.id)); notifyChanged() }
                }
            }
            T.CLIPBOARD -> if (clipboardSync) setClipboard(m.s)
        }
    }

    /**
     * Called by the sink when the cursor is pushed past an edge of the phone screen.
     * Returns true if control was handed back.
     */
    fun tryLeave(exitEdge: Int, pos: Int): Boolean {
        val ctrl = get(controllerId) ?: return false
        if (BuildConfig.DEBUG) Log.d(TAG, "tryLeave exit=$exitEdge entry=$entryEdge neighbor=$entryNeighbor")
        if (exitEdge != entryEdge || entryNeighbor.isEmpty()) return false
        controllerId = null
        ctrl.send(Msg.leave(entryNeighbor, Edge.opposite(exitEdge), pos))
        notifyChanged()
        return true
    }

    // ---- touchpad mode: the phone drives another device
    fun startRemote(targetId: String): Boolean {
        val t = get(targetId) ?: return false
        remoteId = targetId
        t.send(Msg.enter(Edge.NONE, 0, ""))
        notifyChanged()
        return true
    }

    fun sendToRemote(m: Msg) { get(remoteId)?.send(m) }

    fun stopRemote() {
        get(remoteId)?.send(Msg.release())
        remoteId = null
        notifyChanged()
    }

    // ------------------------------------------------------------------ clipboard

    private fun setClipboard(text: String) = main.post {
        if (text == lastClipboard) return@post
        lastClipboard = text
        try {
            val cm = app.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
            cm.setPrimaryClip(ClipData.newPlainText("EdgeHop", text))
        } catch (e: Exception) { Log.w(TAG, "clipboard", e) }
    }

    /** Push text to every connected device's clipboard. */
    fun shareClipboard(text: String, force: Boolean = false) {
        if (!clipboardSync && !force) return
        if (text.isEmpty() || text == lastClipboard) return
        lastClipboard = text
        io.execute { broadcast(Msg.clipboard(text)) }
    }
}
