package app.edgehop

import java.security.SecureRandom
import javax.crypto.AEADBadTagException
import javax.crypto.Cipher
import javax.crypto.Mac
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

object Crypto {
    private const val ITERATIONS = 100_000
    private const val ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
    private val rng = SecureRandom()

    /** Upper-case and keep only A-Z / 0-9, so "k7q4-m2xp" == "K7Q4M2XP". */
    fun normalize(code: String) = buildString {
        for (c in code) when (c) {
            in 'a'..'z' -> append(c - 32)
            in 'A'..'Z', in '0'..'9' -> append(c)
        }
    }

    fun hmac(key: ByteArray, vararg parts: ByteArray): ByteArray {
        val mac = Mac.getInstance("HmacSHA256")
        mac.init(SecretKeySpec(key, "HmacSHA256"))
        for (p in parts) mac.update(p)
        return mac.doFinal()
    }

    /** PBKDF2-HMAC-SHA256, one 32-byte block (works on every API level, unlike the JCA name). */
    fun master(code: String): ByteArray {
        val pw = normalize(code).toByteArray(Charsets.UTF_8).let { if (it.isEmpty()) byteArrayOf(0) else it }
        val mac = Mac.getInstance("HmacSHA256")
        mac.init(SecretKeySpec(pw, "HmacSHA256"))
        mac.update("EdgeHop.v1".toByteArray(Charsets.US_ASCII))
        mac.update(byteArrayOf(0, 0, 0, 1))
        var u = mac.doFinal()
        val out = u.copyOf()
        repeat(ITERATIONS - 1) {
            u = mac.doFinal(u)
            for (i in out.indices) out[i] = (out[i].toInt() xor u[i].toInt()).toByte()
        }
        return out
    }

    fun fingerprint(master: ByteArray) =
        hmac(master, "EdgeHop/fp".toByteArray(Charsets.US_ASCII)).copyOf(4).joinToString("") { "%02X".format(it) }

    fun sessionKey(master: ByteArray, label: String, nI: ByteArray, nR: ByteArray) =
        hmac(master, label.toByteArray(Charsets.US_ASCII), nI, nR)

    fun random(n: Int) = ByteArray(n).also { rng.nextBytes(it) }

    fun newCode() = buildString {
        for (i in 0 until 14) append(if (i == 4 || i == 9) '-' else ALPHABET[rng.nextInt(ALPHABET.length)])
    }
}

/** AES-256-GCM with an implicit counter nonce; one instance per direction. Not thread-safe. */
class FrameCipher(key: ByteArray) {
    private val cipher = Cipher.getInstance("AES/GCM/NoPadding")
    private val key = SecretKeySpec(key, "AES")
    private val nonce = ByteArray(12)
    private var counter = 0L

    private fun next(): GCMParameterSpec {
        var c = counter++
        for (i in 11 downTo 4) { nonce[i] = (c and 0xFF).toByte(); c = c ushr 8 }
        return GCMParameterSpec(128, nonce)
    }

    /** Returns ciphertext || 16-byte tag. */
    fun seal(plain: ByteArray): ByteArray {
        cipher.init(Cipher.ENCRYPT_MODE, key, next())
        return cipher.doFinal(plain)
    }

    fun open(data: ByteArray): ByteArray? {
        if (data.size < 16) return null
        return try {
            cipher.init(Cipher.DECRYPT_MODE, key, next())
            cipher.doFinal(data)
        } catch (_: AEADBadTagException) {
            null
        }
    }
}
