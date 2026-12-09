package app.aldune.syncclient

import app.aldune.core.ProfileCodes
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class SharedProfileCodePreviewTest {
    private val key = ByteArray(32) { it.toByte() }

    private fun code(transport: Int?, url: String?, name: String?) =
        ProfileCodes.encode(key, ProfileCodes.SCOPE_ALL, emptyList(), name, transport, url, null)

    @Test
    fun `a server code shows its host and profile name`() {
        val p = SharedProfileCodePreview.of(code(ProfileCodes.TRANSPORT_SERVER, "https://Notas.Example.com:8443/aldune/", "Casa"))
        assertEquals(SharedProfileCodePreview("notas.example.com", "Casa"), p)
    }

    @Test
    fun `a webdav code without a name has a null name`() {
        val p = SharedProfileCodePreview.of(code(ProfileCodes.TRANSPORT_WEBDAV, "https://dav.example.org/x/", null))
        assertEquals(SharedProfileCodePreview("dav.example.org", null), p)
    }

    @Test
    fun `an odd host is shown as it is, not trusted or rewritten`() {
        val p = SharedProfileCodePreview.of(code(ProfileCodes.TRANSPORT_SERVER, "http://192.168.1.5/", "x"))
        assertEquals("192.168.1.5", p?.host)
    }

    @Test
    fun `a join link shows the common host of its two parts and the name of the space`() {
        val profile = ProfileCodes.encode(key, ProfileCodes.SCOPE_TAG, emptyList(), "Familia", ProfileCodes.TRANSPORT_SERVER, "https://sync.example.com:8443/", "space-u-abcd1234")
        val invitation = app.aldune.sync.Invitations.format("https://Sync.Example.com:8443/", "one-use")
        val check = app.aldune.core.SpaceKeyCheck.compute(key, "space-u-abcd1234")
        val p = SharedProfileCodePreview.of(app.aldune.core.JoinLink.build(profile, invitation, check = check))
        assertEquals(SharedProfileCodePreview("sync.example.com", "Familia"), p)
    }

    @Test
    fun `a join link that names conflicting servers has no preview`() {
        val profile = ProfileCodes.encode(key, ProfileCodes.SCOPE_TAG, emptyList(), "Familia", ProfileCodes.TRANSPORT_SERVER, "https://elsewhere.example.net/", "space-u-abcd1234")
        val invitation = app.aldune.sync.Invitations.format("https://sync.example.com/", "one-use")
        assertNull(SharedProfileCodePreview.of(app.aldune.core.JoinLink.build(profile, invitation)))
    }

    @Test
    fun `a join link with only a profile code is previewed like the code`() {
        val profile = code(ProfileCodes.TRANSPORT_SERVER, "https://notas.example.com/", "Casa")
        assertEquals(SharedProfileCodePreview("notas.example.com", "Casa"), SharedProfileCodePreview.of(app.aldune.core.JoinLink.build(profile, null)))
    }

    @Test
    fun `an invitation alone, bare or in a link, is confirmed with the host it names`() {
        val invitation = app.aldune.sync.Invitations.format("https://Sync.Example.com/", "one-use")
        assertEquals(SharedProfileCodePreview("sync.example.com", null), SharedProfileCodePreview.of(invitation))
        assertEquals(SharedProfileCodePreview("sync.example.com", null), SharedProfileCodePreview.of(app.aldune.core.JoinLink.build(null, invitation)))
    }

    @Test
    fun `invalid or hostless codes give no preview so the current flow applies`() {
        assertNull(SharedProfileCodePreview.of("aldune-profile-v2:not-a-code"))
        assertNull(SharedProfileCodePreview.of("hello"))
        assertNull(SharedProfileCodePreview.of(code(null, null, "Old")))
    }
}
