package app.edgehop

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Handler
import android.os.Looper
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

    private var udp: DatagramSocket? = null
    private var server: ServerSocket? = null
    private var wifiLock: WifiManager.WifiLock? = null
    private var multicastLock: WifiManager.MulticastLock? = null
    @Volatile private var lastClipboard = ""

    private val prefs get() = app.getSharedPreferences("edgehop", Context.MODE_PRIVATE)

    // ------------------------------------------------------------------ settings

    var code: String
        get() = prefs.getString("code", null) ?: Crypto.newCode().also { prefs.edit().putString("code", it).apply() }
        set(v) { prefs.edit().putString("code", v).apply() }

    var cursorSpeed: Float
        get() = prefs.getFloat("speed", 2.0f)
        set(v) { prefs.edit().putFloat("speed", v).apply() }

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
    }

    fun setName(n: String) {
        name = n.ifBlank { Build.MODEL }
        prefs.edit().putString("name", name).apply()
    }

    @Synchronized
    fun start() {
        if (started) return
        started = true
        io.execute {
            master = Crypto.master(code)
            fingerprint = Crypto.fingerprint(master)
            notifyChanged()
            try {
                server = ServerSocket().apply { reuseAddress = true; bind(InetSocketAddress(TCP_PORT)) }
                io.execute(::acceptLoop)
            } catch (e: Exception) { lastError = "TCP $TCP_PORT: ${e.message}" }
            try {
                udp = DatagramSocket(null).apply { reuseAddress = true; broadcast = true; bind(InetSocketAddress(DISCOVERY_PORT)) }
                io.execute(::discoveryLoop)
            } catch (e: Exception) { lastError = "UDP $DISCOVERY_PORT: ${e.message}" }
            io.execute(::tickLoop)
        }
    }

    fun changeCode(newCode: String) {
        code = newCode
        io.execute {
            master = Crypto.master(newCode)
            fingerprint = Crypto.fingerprint(master)
            peers.values.forEach { it.close("pairing code changed") }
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
                seen.values.removeAll { now - it.lastSeen > 10_000 }
                // Hold the multicast lock only while we may still need to hear new devices.
                if (peers.isEmpty() || seen.values.any { it.fingerprint == fingerprint && get(it.id) == null }) multicastLock?.acquire()
                else multicastLock?.release()
                if (peers.isEmpty()) wifiLock?.release() else wifiLock?.acquire()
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

    private fun sendBeacon() {
        val u = udp ?: return
        val json = JSONObject().put("p", "edgehop").put("v", 1).put("id", id).put("n", name)
            .put("os", Os.ANDROID).put("port", TCP_PORT).put("fp", fingerprint).toString().toByteArray()
        for (addr in broadcastAddresses()) {
            try { u.send(DatagramPacket(json, json.size, addr, DISCOVERY_PORT)) } catch (_: Exception) {}
        }
    }

    private fun broadcastAddresses(): List<InetAddress> {
        val list = mutableListOf<InetAddress>(InetAddress.getByName("255.255.255.255"))
        try {
            for (ni in NetworkInterface.getNetworkInterfaces()) {
                if (!ni.isUp || ni.isLoopback) continue
                for (ia in ni.interfaceAddresses) if (ia.address is Inet4Address) ia.broadcast?.let { list += it }
            }
        } catch (_: Exception) {}
        return list.distinct()
    }

    private fun discoveryLoop() {
        val buf = ByteArray(2048)
        val u = udp ?: return
        while (true) {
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
                val myTurn = id < did || SystemClock.elapsedRealtime() - dev.firstSeen > 5000
                if (myTurn) connect(dev.address.hostAddress!!, dev.port)
            } catch (e: Exception) {
                if (u.isClosed) return
            }
        }
    }

    // ------------------------------------------------------------------ links

    fun connect(host: String, port: Int = TCP_PORT) {
        val key = "$host:$port"
        if (!connecting.add(key)) return
        io.execute {
            try {
                val s = Socket()
                s.connect(InetSocketAddress(host, port), 3000)
                adopt(s, initiator = true)
            } catch (e: Exception) {
                lastError = "$key: ${e.message}"
            } finally {
                connecting.remove(key)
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

    private fun adopt(s: Socket, initiator: Boolean) {
        val (w, h) = screenSize()
        val link = try {
            PeerLink.handshake(s, initiator, master, Msg.hello(id, name, Os.ANDROID, w, h))
        } catch (e: Exception) {
            lastError = "${s.inetAddress?.hostAddress}: ${e.message}"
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
            Log.i(TAG, "${l.name} disconnected: $reason")
            if (controllerId == l.id) { controllerId = null; sink?.onRelease() }
            if (remoteId == l.id) remoteId = null
            notifyChanged()
        }
        link.start()
        lastError = ""
        Log.i(TAG, "${link.name} connected ${link.remote}")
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
            T.CLIPBOARD -> setClipboard(m.s)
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
    fun shareClipboard(text: String) {
        if (text.isEmpty() || text == lastClipboard) return
        lastClipboard = text
        io.execute { broadcast(Msg.clipboard(text)) }
    }
}
