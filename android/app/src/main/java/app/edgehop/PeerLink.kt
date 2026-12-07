package app.edgehop

import android.os.SystemClock
import android.util.Log
import java.io.DataInputStream
import java.io.IOException
import java.io.OutputStream
import java.net.InetSocketAddress
import java.net.Socket
import java.nio.ByteBuffer

class HandshakeException(msg: String) : Exception(msg)

/**
 * One encrypted TCP link (see docs/PROTOCOL.md). A reader thread delivers messages, a writer
 * thread sends whatever is queued in a single write and merges consecutive MOVE messages.
 */
class PeerLink private constructor(
    private val socket: Socket,
    val initiator: Boolean,
    private val tx: FrameCipher,
    private val rx: FrameCipher,
) {
    var id = ""; private set
    var name = ""; private set
    var os = 0; private set
    var screenW = 0; private set
    var screenH = 0; private set
    val remote: InetSocketAddress = socket.remoteSocketAddress as InetSocketAddress
    @Volatile var rttMs = -1.0; private set
    @Volatile var closed = false; private set

    var onMessage: ((PeerLink, Msg) -> Unit)? = null
    var onClosed: ((PeerLink, String) -> Unit)? = null

    private val input = DataInputStream(socket.getInputStream().buffered(64 * 1024))
    private val output: OutputStream = socket.getOutputStream()
    private val queue = ArrayList<Msg>()
    private val lock = Object()
    @Volatile private var lastRx = SystemClock.elapsedRealtime()

    companion object {
        private val MAGIC = "EHOP".toByteArray(Charsets.US_ASCII)
        private const val MAX_FRAME = 8 * 1024 * 1024

        fun handshake(s: Socket, initiator: Boolean, master: ByteArray, myHello: Msg): PeerLink {
            s.tcpNoDelay = true
            s.keepAlive = true
            s.soTimeout = 5000
            val myNonce = Crypto.random(16)
            val head = ByteArray(24)
            MAGIC.copyInto(head)
            head[4] = 1
            myNonce.copyInto(head, 8)
            s.getOutputStream().write(head)
            s.getOutputStream().flush()

            val theirs = ByteArray(24)
            DataInputStream(s.getInputStream()).readFully(theirs)
            if (!theirs.copyOf(4).contentEquals(MAGIC)) throw HandshakeException("not an EdgeHop device")
            if (theirs[4].toInt() != 1) throw HandshakeException("protocol version ${theirs[4]} not supported")
            val theirNonce = theirs.copyOfRange(8, 24)

            val nI = if (initiator) myNonce else theirNonce
            val nR = if (initiator) theirNonce else myNonce
            val kI2R = Crypto.sessionKey(master, "EdgeHop/i2r", nI, nR)
            val kR2I = Crypto.sessionKey(master, "EdgeHop/r2i", nI, nR)
            val link = PeerLink(s, initiator, FrameCipher(if (initiator) kI2R else kR2I), FrameCipher(if (initiator) kR2I else kI2R))
            link.writeFrames(listOf(myHello))
            val hello = link.readMessage() ?: throw HandshakeException("pairing code mismatch")
            if (hello.type != T.HELLO) throw HandshakeException("expected HELLO")
            link.id = hello.s; link.name = hello.s2; link.os = hello.a; link.screenW = hello.b; link.screenH = hello.c
            return link
        }
    }

    fun start() {
        socket.soTimeout = 0
        Thread(::readLoop, "edgehop-rx").apply { isDaemon = true; priority = Thread.MAX_PRIORITY }.start()
        Thread(::writeLoop, "edgehop-tx").apply { isDaemon = true; priority = Thread.MAX_PRIORITY }.start()
        Thread({
            while (!closed) {
                try { Thread.sleep(2000) } catch (_: InterruptedException) { break }
                if (SystemClock.elapsedRealtime() - lastRx > 20_000) { close("timeout"); break }
                send(Msg.ping(System.nanoTime()))
            }
        }, "edgehop-ping").apply { isDaemon = true }.start()
    }

    fun send(m: Msg) {
        if (closed) return
        synchronized(lock) {
            if (m.type == T.MOVE && queue.isNotEmpty()) {
                val last = queue[queue.size - 1]
                if (last.type == T.MOVE && kotlin.math.abs(last.a + m.a) < 30000 && kotlin.math.abs(last.b + m.b) < 30000) {
                    queue[queue.size - 1] = Msg.move(last.a + m.a, last.b + m.b)
                    return
                }
            }
            queue.add(m)
            if (queue.size == 1) lock.notify()
        }
    }

    private fun writeLoop() {
        val batch = ArrayList<Msg>()
        try {
            while (!closed) {
                synchronized(lock) {
                    while (queue.isEmpty() && !closed) lock.wait(1000)
                    batch.addAll(queue); queue.clear()
                }
                if (batch.isNotEmpty()) writeFrames(batch)
                batch.clear()
            }
        } catch (e: Exception) {
            close("send failed: ${e.message}")
        }
    }

    private fun writeFrames(msgs: List<Msg>) {
        val frames = msgs.map { tx.seal(Codec.encode(it)) }
        val buf = ByteBuffer.allocate(frames.sumOf { it.size + 4 })
        for (f in frames) { buf.putInt(f.size); buf.put(f) }
        output.write(buf.array())
        output.flush()
    }

    private fun readMessage(): Msg? {
        val len = input.readInt()
        if (len < 16 || len > MAX_FRAME) throw IOException("bad frame length")
        val data = ByteArray(len)
        input.readFully(data)
        val plain = rx.open(data) ?: return null
        return Codec.decode(plain)
    }

    private fun readLoop() {
        try {
            while (!closed) {
                val len = input.readInt()
                if (len < 16 || len > MAX_FRAME) throw IOException("bad frame length")
                val data = ByteArray(len)
                input.readFully(data)
                val plain = rx.open(data) ?: throw IOException("authentication failed")
                lastRx = SystemClock.elapsedRealtime()
                val m = Codec.decode(plain) ?: continue
                when (m.type) {
                    T.PING -> send(Msg.pong(m.l))
                    T.PONG -> rttMs = (System.nanoTime() - m.l) / 1e6
                    else -> try { onMessage?.invoke(this, m) } catch (e: Exception) { Log.e("EdgeHop", "handler", e) }
                }
            }
        } catch (e: Exception) {
            close(if (closed) "closed" else (e.message ?: e.javaClass.simpleName))
        }
    }

    fun close(reason: String) {
        if (closed) return
        closed = true
        synchronized(lock) { lock.notifyAll() }
        try { socket.close() } catch (_: Exception) {}
        onClosed?.invoke(this, reason)
    }
}
