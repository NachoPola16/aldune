package app.aldune.syncclient

import app.aldune.core.JoinLink
import app.aldune.core.ProfileCodes
import app.aldune.sync.Invitation
import app.aldune.sync.Invitations
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertIs
import kotlin.test.assertNull
import kotlin.test.assertTrue

class JoinPlanTest {
    private val key = ByteArray(32) { it.toByte() }
    private val profile = ProfileCodes.encode(key, scope = 2, noteIds = emptyList(), profileName = "Familia", tag = "Familia")
    private val invitation = Invitations.format("https://sync.example.com/", "one-use")

    @Test fun `un enlace con perfil e invitacion se canjea y conecta con la clave del perfil`() {
        val plan = planJoin(JoinLink.build(profile, invitation))
        assertIs<JoinPlan.Connect>(plan)
        assertEquals("Familia", plan.profile.profileName)
        assertEquals("Familia", plan.profile.tag)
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
