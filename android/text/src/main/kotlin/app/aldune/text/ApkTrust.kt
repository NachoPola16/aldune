package app.aldune.text

/**
 * What the app checks about a downloaded APK before handing it to the system installer. Android itself refuses an update signed with
 * another certificate; this fails earlier and says why. Pure (no Android classes), so it is tested here.
 */
object ApkTrust {
    /** SHA-256 of the release signing certificate (the keystore that only lives on the maintainer's PC). */
    const val PINNED_CERT_SHA256 = "a10d33e76b3e3bc82333f44815824d54e6f99f6e7b2183cacae212c9dd348d37"

    enum class Verdict { Ok, WrongPackage, NotNewer, WrongSigner }

    /** Lowercase hex without `:` or spaces. */
    fun normalize(hex: String): String = hex.filter { it != ':' && !it.isWhitespace() }.lowercase()

    fun isSha256Hex(hex: String): Boolean = hex.length == 64 && hex.all { it in '0'..'9' || it in 'a'..'f' }

    /** Every signer of the APK must be the pinned certificate; an empty list never passes. */
    fun check(
        packageName: String, versionCode: Long, certSha256s: List<String>,
        expectedPackage: String, currentVersionCode: Long, pinned: String = PINNED_CERT_SHA256,
    ): Verdict = when {
        packageName != expectedPackage -> Verdict.WrongPackage
        versionCode <= currentVersionCode -> Verdict.NotNewer
        certSha256s.isEmpty() || certSha256s.any { normalize(it) != normalize(pinned) } -> Verdict.WrongSigner
        else -> Verdict.Ok
    }
}
