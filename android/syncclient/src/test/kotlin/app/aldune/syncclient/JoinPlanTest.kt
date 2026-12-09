package app.aldune.syncclient

import app.aldune.core.JoinLink
import app.aldune.core.NoteState
import app.aldune.core.ProfileCodes
import app.aldune.core.SpaceKeyCheck
import app.aldune.core.SyncEnvelopeCodec
import app.aldune.core.SyncNote
import app.aldune.sync.Invitation
import app.aldune.sync.Invitations
import java.time.OffsetDateTime
import java.util.UUID
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertIs
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

class JoinPlanTest {
    private val key = ByteArray(32) { it.toByte() }
    private val profile = ProfileCodes.encode(key, scope = ProfileCodes.SCOPE_TAG, noteIds = emptyList(),
        profileName = "Familia", tag = "space-u-abcd1234", transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
    private val invitation = Invitations.format("https://sync.example.com/", "one-use")

    @Test fun `un enlace con perfil e invitacion se canjea y conecta con la clave del perfil`() {
        val plan = planJoin(JoinLink.build(profile, invitation, check = check))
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
        val plan = planJoin("Entra con esto: ${JoinLink.build(profile, invitation, check = check)}. Gracias")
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

        assertIs<JoinPlan.Connect>(planJoin(JoinLink.build(forServer("https://sync.example.com:443"), invitation, check = check)))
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

    // ---- Two pieces: the link (invitation + check, no key) and the key code, in either order ----

    private val check = SpaceKeyCheck.compute(key, "space-u-abcd1234")
    private val checkedLink = JoinLink.build(null, invitation, check = check)

    @Test fun `a link with a check and no key asks for the key code`() {
        val plan = planJoin(checkedLink)
        assertIs<JoinPlan.NeedsKeyCode>(plan)
        assertEquals(Invitation("https://sync.example.com/", "one-use"), plan.invitation)
        assertEquals(check, plan.check)
    }

    @Test fun `a key code alone asks for the link`() {
        val plan = planJoin(null, profile)
        assertIs<JoinPlan.NeedsLink>(plan)
        assertEquals("space-u-abcd1234", plan.profile.tag)
    }

    @Test fun `a link and a key code connect whatever the order they arrived in`() {
        val plan = planJoin(checkedLink, profile)
        assertIs<JoinPlan.Connect>(plan)
        assertEquals("space-u-abcd1234", plan.tag)
        assertEquals(Invitation("https://sync.example.com/", "one-use"), plan.invitation)
        assertTrue(key.contentEquals(plan.profile.key))

        assertEquals(plan, JoinPieces().accept(profile)!!.accept(checkedLink)!!.plan())
        assertEquals(plan, JoinPieces().accept(checkedLink)!!.accept(profile)!!.plan())
        assertIs<JoinPlan.NeedsKeyCode>(JoinPieces().accept(checkedLink)!!.plan())
        assertIs<JoinPlan.NeedsLink>(JoinPieces().accept(profile)!!.plan())
    }

    @Test fun `a key code that does not match the check is refused before anything is redeemed`() {
        val other = ProfileCodes.encode(ByteArray(32) { 7 }, ProfileCodes.SCOPE_TAG, emptyList(), tag = "space-u-abcd1234",
            transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
        assertEquals(JoinPlan.KeyMismatch, planJoin(checkedLink, other))
        // The same key for another space is another check.
        val otherTag = ProfileCodes.encode(key, ProfileCodes.SCOPE_TAG, emptyList(), tag = "space-u-11112222",
            transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
        assertEquals(JoinPlan.KeyMismatch, planJoin(checkedLink, otherTag))
    }

    @Test fun `the old combined link still works but always needs a matching check`() {
        assertEquals(JoinPlan.KeyMismatch, planJoin(JoinLink.build(profile, invitation)))
        assertIs<JoinPlan.Connect>(planJoin(JoinLink.build(profile, invitation, check = check)))
        assertEquals(JoinPlan.KeyMismatch, planJoin(JoinLink.build(profile, invitation, check = SpaceKeyCheck.compute(ByteArray(32), "space-u-abcd1234"))))
    }

    @Test fun `a link and a key code for different servers are broken`() {
        val elsewhere = ProfileCodes.encode(key, ProfileCodes.SCOPE_TAG, emptyList(), tag = "space-u-abcd1234",
            transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://other.example.com/")
        assertEquals(JoinPlan.Broken, planJoin(checkedLink, elsewhere))
        val webdav = ProfileCodes.encode(key, ProfileCodes.SCOPE_TAG, emptyList(), tag = "space-u-abcd1234",
            transport = ProfileCodes.TRANSPORT_WEBDAV, serverUrl = "https://sync.example.com/")
        assertEquals(JoinPlan.Broken, planJoin(checkedLink, webdav))
        val notSpace = ProfileCodes.encode(key, ProfileCodes.SCOPE_ALL, emptyList(),
            transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
        assertEquals(JoinPlan.Broken, planJoin(checkedLink, notSpace))
        assertEquals(JoinPlan.Broken, planJoin(checkedLink, "aldune-profile-v2:e30"))
    }

    @Test fun `a link without a check never connects with a key code`() {
        assertEquals(JoinPlan.KeyMismatch, planJoin(JoinLink.build(null, invitation), profile))
    }

    @Test fun `a plain invitation and a plain profile code keep the old road`() {
        val plain = ProfileCodes.encode(key, ProfileCodes.SCOPE_ALL, emptyList(), transport = ProfileCodes.TRANSPORT_SERVER, serverUrl = "https://sync.example.com/")
        assertNull(planJoin(null, plain))
        assertNull(planJoin(null, null))
        assertNull(JoinPieces().accept(plain))
        assertNull(JoinPieces().accept(invitation))
        assertNull(JoinPieces().accept("comprar leche"))
        assertEquals(JoinPlan.Single(invitation), JoinPieces().accept(JoinLink.build(null, invitation))!!.plan())
    }

    @Test fun `pieces are taken out of a message and a newer piece replaces an older one of the same kind`() {
        val first = JoinPieces().accept("Aqui tienes: $checkedLink gracias")
        assertNotNull(first)
        val other = Invitations.format("https://sync.example.com/", "second")
        val replaced = first.accept(JoinLink.build(null, other, check = check))!!
        assertEquals(Invitation("https://sync.example.com/", "second"), (replaced.accept(profile)!!.plan() as JoinPlan.Connect).invitation)
    }
}

class SpaceOnAnotherServerTest {
    private val existing = listOf("space-u-abcd1234" to "https://sync.example.com/")

    @Test fun `the same space on the same server is not another server`() {
        assertEquals(false, isSpaceOnAnotherServer("space-u-abcd1234", "https://sync.example.com:443", existing))
    }

    @Test fun `the same space on a different origin is refused, whatever the case of the tag`() {
        assertEquals(true, isSpaceOnAnotherServer("space-u-abcd1234", "https://evil.example.org/", existing))
        assertEquals(true, isSpaceOnAnotherServer("SPACE-U-ABCD1234", "https://evil.example.org/", existing))
    }

    @Test fun `another space or no profile never conflicts`() {
        assertEquals(false, isSpaceOnAnotherServer("space-u-11112222", "https://evil.example.org/", existing))
        assertEquals(false, isSpaceOnAnotherServer("space-u-abcd1234", "https://evil.example.org/", emptyList()))
    }

    @Test fun `a space already held on the same server is spotted, whatever the case of the tag or the port form`() {
        assertEquals(true, isSpaceHeldHere("space-u-abcd1234", "https://sync.example.com:443", existing))
        assertEquals(true, isSpaceHeldHere("SPACE-U-ABCD1234", "https://sync.example.com/", existing))
    }

    @Test fun `another server, another space or no profile is not held here`() {
        assertEquals(false, isSpaceHeldHere("space-u-abcd1234", "https://evil.example.org/", existing))
        assertEquals(false, isSpaceHeldHere("space-u-11112222", "https://sync.example.com/", existing))
        assertEquals(false, isSpaceHeldHere("space-u-abcd1234", "https://sync.example.com/", emptyList()))
    }
}

class RejoinPlanTest {
    private val key = ByteArray(32) { it.toByte() }
    private val invitation = Invitations.format("https://sync.example.com/", "one-use")

    private val rejoinTag = "space-u-abcd1234"
    private val rejoinCheck = SpaceKeyCheck.compute(key, rejoinTag)

    @Test fun `a fresh link of the same space is accepted to join again`() {
        val plan = planRejoin(JoinLink.build(null, invitation, check = rejoinCheck), key, rejoinTag, "https://sync.example.com")
        assertEquals(RejoinPlan.Redeem(Invitation("https://sync.example.com/", "one-use")), plan)
    }

    @Test fun `joining again refuses a link of another space before redeeming`() {
        val other = SpaceKeyCheck.compute(ByteArray(32) { 9 }, rejoinTag)
        assertEquals(RejoinPlan.WrongSpace, planRejoin(JoinLink.build(null, invitation, check = other), key, rejoinTag, "https://sync.example.com"))
    }

    @Test fun `joining again refuses a link without the check, or for another server`() {
        assertEquals(RejoinPlan.WrongSpace, planRejoin(JoinLink.build(null, invitation), key, rejoinTag, "https://sync.example.com"))
        assertEquals(RejoinPlan.WrongSpace, planRejoin(JoinLink.build(null, invitation, check = rejoinCheck), key, rejoinTag, "https://evil.example.org"))
    }

    @Test fun `joining again with text that is no link does nothing`() {
        assertEquals(RejoinPlan.Broken, planRejoin("hola", key, rejoinTag, "https://sync.example.com"))
        assertEquals(RejoinPlan.Broken, planRejoin("", key, rejoinTag, "https://sync.example.com"))
    }
}
