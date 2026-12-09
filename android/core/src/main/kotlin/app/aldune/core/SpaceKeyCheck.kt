package app.aldune.core

import java.security.MessageDigest
import java.util.Base64
import javax.crypto.Mac
import javax.crypto.spec.SecretKeySpec

/**
 * A short check of a shared space's key that can travel in the invitation link, where the key itself must not: whoever joins verifies,
 * BEFORE redeeming the one-use invitation, that the key code they were given belongs to that space. It is
 * `base64url(HMAC-SHA256(key, "aldune-space-check-v1|" + tag in lower case)[0..8])`. Twin of `SpaceKeyCheck` in `Aldune.Core`; the contract
 * is `tests/vectors/join-link.json` (section «check»), checked on both sides.
 */
object SpaceKeyCheck {
    const val LENGTH = 11
    private const val CONTEXT = "aldune-space-check-v1|"
    private val WELL_FORMED = Regex("^[A-Za-z0-9_-]{11}$")

    fun compute(key: ByteArray, tag: String): String {
        val mac = Mac.getInstance("HmacSHA256")
        mac.init(SecretKeySpec(key, "HmacSHA256"))
        val digest = mac.doFinal((CONTEXT + tag.lowercase()).toByteArray(Charsets.UTF_8))
        return Base64.getUrlEncoder().withoutPadding().encodeToString(digest.copyOfRange(0, 8))
    }

    fun isWellFormed(check: String?): Boolean = check != null && WELL_FORMED.matches(check)

    /** True when [check] is the check of this key for this space tag (compared in constant time). */
    fun matches(key: ByteArray, tag: String?, check: String?): Boolean {
        if (tag.isNullOrEmpty() || !isWellFormed(check)) return false
        return MessageDigest.isEqual(compute(key, tag).toByteArray(Charsets.US_ASCII), check!!.toByteArray(Charsets.US_ASCII))
    }
}
