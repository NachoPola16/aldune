package app.aldune.syncclient

import app.aldune.core.JoinLink
import app.aldune.core.NoteState
import app.aldune.core.ProfileCodes
import app.aldune.core.SyncEnvelopeCodec
import app.aldune.core.SyncNote
import app.aldune.sync.Invitation
import app.aldune.sync.Invitations
import java.time.OffsetDateTime
import java.util.UUID
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertIs
import kotlin.test.assertNull
import kotlin.test.assertTrue

class JoinPlanTest {
    private val key = ByteArray(32) { it.toByte() }
    private val profile = ProfileCodes.encode(key, scope = ProfileCodes.SCOPE_TAG, noteIds = emptyList(),
        profileName = "Familia", tag = "space-u-abcd1234", transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
    private val invitation = Invitations.format("https://sync.example.com/", "one-use")

    @Test fun `un enlace con perfil e invitacion se canjea y conecta con la clave del perfil`() {
        val plan = planJoin(JoinLink.build(profile, invitation))
        assertIs<JoinPlan.Connect>(plan)
        assertEquals("Familia", plan.profile.profileName)
        assertEquals("space-u-abcd1234", plan.profile.tag)
        assertTrue(key.contentEquals(plan.profile.key))
        assertEquals(Invitation("https://sync.example.com/", "one-use"), plan.invitation)
    }

    @Test fun `un enlace solo con perfil sigue como un codigo de perfil pegado`() {
        assertEquals(JoinPlan.Single(profile), planJoin(JoinLink.build(profile, null)))
    }

    @Test fun `un enlace solo con invitacion sigue como una invitacion pegada`() {
        assertEquals(JoinPlan.Single(invitation), planJoin(JoinLink.build(null, invitation)))
    }

    @Test fun `un enlace dentro de un mensaje se lee igual`() {
        val plan = planJoin("Entra con esto: ${JoinLink.build(profile, invitation)}. Gracias")
        assertIs<JoinPlan.Connect>(plan)
    }

    @Test fun `a space link accepts only a dedicated space tag scope`() {
        for ((scope, tag) in listOf(
            ProfileCodes.SCOPE_ALL to "space-u-abcd1234",
            ProfileCodes.SCOPE_CHOSEN to "space-u-abcd1234",
            ProfileCodes.SCOPE_TAG to null,
            ProfileCodes.SCOPE_TAG to "   ",
            ProfileCodes.SCOPE_TAG to "Familia",
        )) {
            val code = ProfileCodes.encode(key, scope, emptyList(), tag = tag,
                transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
            assertEquals(JoinPlan.Broken, planJoin(JoinLink.build(code, invitation)))
        }
    }

    @Test fun `a space link uses one server origin`() {
        fun forServer(url: String, transport: Int = ProfileCodes.TRANSPORT_SERVER) =
            ProfileCodes.encode(key, ProfileCodes.SCOPE_TAG, emptyList(), transport = transport, serverUrl = url, tag = "space-u-abcd1234")

        assertIs<JoinPlan.Connect>(planJoin(JoinLink.build(forServer("https://sync.example.com:443"), invitation)))
        assertEquals(JoinPlan.Broken, planJoin(JoinLink.build(forServer("https://other.example.com/"), invitation)))
        assertEquals(JoinPlan.Broken, planJoin(JoinLink.build(forServer("https://sync.example.com/other/"), invitation)))
        assertEquals(JoinPlan.Broken, planJoin(JoinLink.build(forServer("https://sync.example.com/", ProfileCodes.TRANSPORT_WEBDAV), invitation)))
        val nested = Invitations.format("https://sync.example.com/base", "one-use")
        assertEquals(JoinPlan.Broken, planJoin(JoinLink.build(forServer("https://sync.example.com/base/"), nested)))
    }

    @Test fun `discard requires readable remote notes belonging to the intended space`() {
        val now = OffsetDateTime.parse("2026-11-30T12:00:00Z")
        fun remote(tag: String, remoteKey: ByteArray = key) = SyncEnvelopeCodec.createNote(
            SyncNote(UUID.randomUUID(), "test", "#FFDDD4", now, now, NoteState.ACTIVE, "", listOf(tag), false, null, null),
            remoteKey,
            "0123456789abcdef0123456789abcdef",
        )
        val readable = remote("familia")
        val wrongKey = remote("Familia", ByteArray(32))
        assertEquals(JoinRemote.EMPTY, checkJoinRemote(emptyList(), key, "Familia"))
        assertEquals(JoinRemote.VERIFIED, checkJoinRemote(listOf(readable), key, "Familia"))
        assertEquals(JoinRemote.MISMATCH, checkJoinRemote(listOf(wrongKey), key, "Familia"))
        assertEquals(JoinRemote.MISMATCH, checkJoinRemote(listOf(readable, wrongKey), key, "Familia"))
        assertEquals(JoinRemote.MISMATCH, checkJoinRemote(listOf(remote("Trabajo")), key, "Familia"))
    }

    @Test fun `lo que no es un enlace no es un plan`() {
        assertNull(planJoin(profile))
        assertNull(planJoin(invitation))
        assertNull(planJoin("comprar leche"))
        assertNull(planJoin(""))
    }

    @Test fun `un enlace con una invitacion o un perfil rotos se rechaza sin conectar`() {
        assertEquals(JoinPlan.Broken, planJoin("aldune://join#v=1&p=abc&i=def"))
        assertEquals(JoinPlan.Broken, planJoin(JoinLink.build(profile, "aldune-invite:e30")))
        assertEquals(JoinPlan.Broken, planJoin(JoinLink.build("aldune-profile-v2:e30", invitation)))
    }
}
