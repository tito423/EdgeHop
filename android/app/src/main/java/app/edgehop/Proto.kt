package app.edgehop

import java.nio.ByteBuffer
import java.nio.ByteOrder

/** Wire protocol, identical to the Windows side (see docs/PROTOCOL.md). */
object T {
    const val HELLO = 0x01
    const val PING = 0x02
    const val PONG = 0x03
    const val MOVE = 0x10
    const val BUTTON = 0x11
    const val WHEEL = 0x12
    const val KEY = 0x13
    const val ENTER = 0x20
    const val LEAVE = 0x21
    const val RELEASE = 0x22
    const val CLIPBOARD = 0x30
    const val LAYOUT_HINT = 0x31
}

object Edge {
    const val LEFT = 0
    const val RIGHT = 1
    const val TOP = 2
    const val BOTTOM = 3
    const val NONE = 255
    fun opposite(e: Int) = when (e) { LEFT -> RIGHT; RIGHT -> LEFT; TOP -> BOTTOM; BOTTOM -> TOP; else -> NONE }
}

object Os { const val WINDOWS = 1; const val ANDROID = 2 }

object Mods { const val SHIFT = 1; const val CTRL = 2; const val ALT = 4; const val WIN = 8; const val CAPS = 16 }

class Msg(
    val type: Int,
    var a: Int = 0, var b: Int = 0, var c: Int = 0, var d: Int = 0,
    var l: Long = 0, var s: String = "", var s2: String = "",
) {
    val keyUp get() = (c and 1) != 0

    companion object {
        fun hello(id: String, name: String, os: Int, w: Int, h: Int) = Msg(T.HELLO, a = os, b = w, c = h, s = id, s2 = name)
        fun ping(t: Long) = Msg(T.PING, l = t)
        fun pong(t: Long) = Msg(T.PONG, l = t)
        fun move(dx: Int, dy: Int) = Msg(T.MOVE, dx, dy)
        fun button(btn: Int, down: Boolean) = Msg(T.BUTTON, btn, if (down) 1 else 0)
        fun wheel(v: Int, h: Int) = Msg(T.WHEEL, v, h)
        fun key(vk: Int, up: Boolean, mods: Int, text: String) =
            Msg(T.KEY, a = vk, b = 0, c = if (up) 1 else 0, d = mods, s = text)
        fun enter(edge: Int, pos: Int, neighbor: String) = Msg(T.ENTER, a = edge, b = pos, s = neighbor)
        fun leave(target: String, edge: Int, pos: Int) = Msg(T.LEAVE, a = edge, b = pos, s = target)
        fun release() = Msg(T.RELEASE)
        fun clipboard(text: String) = Msg(T.CLIPBOARD, s = text)
    }

    override fun toString() = "Msg(0x${type.toString(16)} a=$a b=$b c=$c s=$s)"
}

object Codec {
    fun encode(m: Msg): ByteArray {
        val s1 = m.s.toByteArray(Charsets.UTF_8)
        val s2 = m.s2.toByteArray(Charsets.UTF_8)
        val bb = ByteBuffer.allocate(32 + s1.size + s2.size).order(ByteOrder.BIG_ENDIAN)
        bb.put(m.type.toByte())
        fun str(b: ByteArray) { bb.putInt(b.size); bb.put(b) }
        fun i16(v: Int) = bb.putShort(v.coerceIn(Short.MIN_VALUE.toInt(), Short.MAX_VALUE.toInt()).toShort())
        when (m.type) {
            T.HELLO -> { str(s1); str(s2); bb.put(m.a.toByte()); bb.putShort(m.b.toShort()); bb.putShort(m.c.toShort()) }
            T.PING, T.PONG -> bb.putLong(m.l)
            T.MOVE, T.WHEEL -> { i16(m.a); i16(m.b) }
            T.BUTTON -> { bb.put(m.a.toByte()); bb.put(m.b.toByte()) }
            T.KEY -> { bb.putShort(m.a.toShort()); bb.putShort(m.b.toShort()); bb.put(m.c.toByte()); bb.putShort(m.d.toShort()); str(s1) }
            T.ENTER -> { bb.put(m.a.toByte()); bb.putShort(m.b.toShort()); str(s1) }
            T.LEAVE -> { str(s1); bb.put(m.a.toByte()); bb.putShort(m.b.toShort()) }
            T.CLIPBOARD -> str(s1)
            T.LAYOUT_HINT -> { bb.put(m.a.toByte()); bb.put(m.b.toByte()) }
        }
        return bb.array().copyOf(bb.position())
    }

    /** Null for unknown types (forward compatibility). */
    fun decode(data: ByteArray): Msg? {
        val bb = ByteBuffer.wrap(data).order(ByteOrder.BIG_ENDIAN)
        fun u8() = bb.get().toInt() and 0xFF
        fun u16() = bb.short.toInt() and 0xFFFF
        fun i16() = bb.short.toInt()
        fun str(): String {
            val n = bb.int
            require(n in 0..bb.remaining()) { "bad string" }
            val b = ByteArray(n); bb.get(b); return String(b, Charsets.UTF_8)
        }
        return when (val t = u8()) {
            T.HELLO -> Msg(t, s = str(), s2 = str()).also { it.a = u8(); it.b = u16(); it.c = u16() }
            T.PING, T.PONG -> Msg(t, l = bb.long)
            T.MOVE, T.WHEEL -> Msg(t, i16(), i16())
            T.BUTTON -> Msg(t, u8(), u8())
            T.KEY -> Msg(t).also { it.a = u16(); it.b = u16(); it.c = u8(); it.d = u16(); it.s = str() }
            T.ENTER -> Msg(t).also { it.a = u8(); it.b = u16(); it.s = str() }
            T.LEAVE -> Msg(t).also { it.s = str(); it.a = u8(); it.b = u16() }
            T.RELEASE -> Msg(t)
            T.CLIPBOARD -> Msg(t, s = str())
            T.LAYOUT_HINT -> Msg(t, u8(), u8())
            else -> null
        }
    }
}
