package app.aldune.syncclient

import app.aldune.core.JoinLink
import app.aldune.core.SyncShareCodeData
import app.aldune.sync.Invitation
import app.aldune.sync.Invitations

/** What a pasted or scanned join link asks the screen to do. */
sealed interface JoinPlan {
    /**
     * Both parts: redeem [invitation] (it gives this person a token of their own for the space) and connect with the key and scope of
     * [profile]. One tap, nothing typed.
     */
    data class Connect(val profile: SyncShareCodeData, val invitation: Invitation) : JoinPlan

    /** Only one part: it goes to the field as if it had been pasted, and the usual steps follow (the profile code asks for the token). */
    data class Single(val text: String) : JoinPlan

    /** A link whose profile code or invitation does not read: nothing is done. */
    data object Broken : JoinPlan
}

/** Null when [text] holds no join link (it is a code, an invitation or something else: the caller treats it as before). */
fun planJoin(text: String): JoinPlan? {
    val link = JoinLink.find(text) ?: return null
    val profileText = link.profileCode
    val invitationText = link.invitation
    if (profileText != null && invitationText != null) {
        val invitation = Invitations.parse(invitationText) ?: return JoinPlan.Broken
        val parsed = parseProfileInput(profileText) as? ProfileParse.Parsed ?: return JoinPlan.Broken
        return JoinPlan.Connect(parsed.profile, invitation)
    }
    return JoinPlan.Single(profileText ?: invitationText ?: return JoinPlan.Broken)
}
