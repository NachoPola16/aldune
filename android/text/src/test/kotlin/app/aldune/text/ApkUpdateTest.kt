package app.aldune.text

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class ApkUpdateTest {
    private val sha = "d7c1c5619d2e976eb50f7aac7862a10de55d9d6656624e2be446ed74f2f0578e"

    private fun release(tag: String, assets: String) = """[{"tag_name":"$tag","draft":false,"prerelease":false,"assets":[$assets]}]"""
    private fun asset(name: String, digest: String?, size: Long = 5165066, url: String = "https://evil.example/x.apk") =
        """{"name":"$name","size":$size,${if (digest != null) "\"digest\":\"$digest\"," else ""}"browser_download_url":"$url"}"""

    @Test fun `lee el digest y el tamano del apk de esa version`() {
        val json = release("android-v1.1.0", asset("aldune-1.1.0.apk", "sha256:$sha"))
        val found = AndroidReleaseUpdate.latest(json, "1.0.0")!!
        assertEquals(sha, found.apkSha256)
        assertEquals(5165066L, found.apkSize)
    }

    @Test fun `sin digest o con un digest mal formado no hay datos para instalar`() {
        assertNull(AndroidReleaseUpdate.latest(release("android-v1.1.0", asset("aldune-1.1.0.apk", null)), "1.0.0")!!.apkSha256)
        assertNull(AndroidReleaseUpdate.latest(release("android-v1.1.0", asset("aldune-1.1.0.apk", "sha1:abcd")), "1.0.0")!!.apkSha256)
        assertNull(AndroidReleaseUpdate.latest(release("android-v1.1.0", asset("aldune-1.1.0.apk", "sha256:zz")), "1.0.0")!!.apkSha256)
    }

    @Test fun `un asset con otro nombre no vale`() {
        val json = release("android-v1.1.0", asset("other.apk", "sha256:$sha"))
        assertNull(AndroidReleaseUpdate.latest(json, "1.0.0")!!.apkSha256)
    }

    @Test fun `la url sale de la version y nunca del json`() {
        val update = AndroidReleaseUpdate.latest(release("android-v1.1.0", asset("aldune-1.1.0.apk", "sha256:$sha")), "1.0.0")!!
        assertEquals("https://github.com/NachoPola16/aldune/releases/download/android-v1.1.0/aldune-1.1.0.apk", AndroidReleaseUpdate.apkUrl(update))
    }

    @Test fun `el digest se compara sin distinguir mayusculas`() {
        val json = release("android-v1.1.0", asset("aldune-1.1.0.apk", "sha256:" + sha.uppercase()))
        assertEquals(sha, AndroidReleaseUpdate.latest(json, "1.0.0")!!.apkSha256)
    }

    private val pinned = "a10d33e76b3e3bc82333f44815824d54e6f99f6e7b2183cacae212c9dd348d37"

    private fun verdict(pkg: String = "app.x", code: Long = 32, certs: List<String> = listOf(pinned)) =
        ApkTrust.check(pkg, code, certs, expectedPackage = "app.x", currentVersionCode = 31, pinned = pinned)

    @Test fun `un apk del mismo paquete, mas nuevo y con nuestra huella es Ok`() {
        assertEquals(ApkTrust.Verdict.Ok, verdict())
    }

    @Test fun `otro paquete, una version no mas nueva o otra firma se rechazan`() {
        assertEquals(ApkTrust.Verdict.WrongPackage, verdict(pkg = "app.y"))
        assertEquals(ApkTrust.Verdict.NotNewer, verdict(code = 31))
        assertEquals(ApkTrust.Verdict.NotNewer, verdict(code = 30))
        assertEquals(ApkTrust.Verdict.WrongSigner, verdict(certs = listOf("00".repeat(32))))
        assertEquals(ApkTrust.Verdict.WrongSigner, verdict(certs = emptyList()))
    }

    @Test fun `la huella se acepta con mayusculas y con dos puntos`() {
        val colons = pinned.chunked(2).joinToString(":").uppercase()
        assertEquals(ApkTrust.Verdict.Ok, verdict(certs = listOf(colons)))
    }

    @Test fun `con varios firmantes todos tienen que ser el nuestro`() {
        assertEquals(ApkTrust.Verdict.WrongSigner, verdict(certs = listOf(pinned, "11".repeat(32))))
    }

    @Test fun `normalizar la huella`() {
        assertEquals(pinned, ApkTrust.normalize(pinned.chunked(2).joinToString(":").uppercase()))
        assertTrue(ApkTrust.isSha256Hex(pinned))
        assertFalse(ApkTrust.isSha256Hex("abc"))
    }
}
