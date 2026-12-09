package app.aldune.syncclient

import app.aldune.core.JoinLink
import app.aldune.core.ProfileCodes
import app.aldune.core.SyncEnvelope
import app.aldune.core.SyncEnvelopeCodec
import app.aldune.core.SyncFormatException
import app.aldune.core.SyncShareCodeData
import app.aldune.sync.Invitation
import app.aldune.sync.Invitations
import java.security.GeneralSecurityException

/** What a pasted or scanned join link asks the screen to do. */
sealed interface JoinPlan {
    /**
     * Both parts: redeem [invitation] (it gives this person a token of their own for the space) and connect with the key and scope of
     * [profile]. One tap, nothing typed.
     */
    data class Connect(val profile: SyncShareCodeData, val invitation: Invitation, val tag: String) : JoinPlan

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
        val profile = parsed.profile
        val tag = profile.tag?.takeIf(Invitations::isManagedSpaceTag) ?: return JoinPlan.Broken
        if (profile.scope != ProfileCodes.SCOPE_TAG || parsed !is ProfileParse.Server) return JoinPlan.Broken
        val server = Invitations.spaceOrigin(invitation.serverUrl) ?: return JoinPlan.Broken
        if (profile.serverUrl?.let(Invitations::spaceOrigin) != server) return JoinPlan.Broken
        return JoinPlan.Connect(profile, invitation.copy(serverUrl = "$server/"), tag)
    }
    return JoinPlan.Single(profileText ?: invitationText ?: return JoinPlan.Broken)
}

enum class JoinRemote { EMPTY, VERIFIED, MISMATCH }

/** A space with no remote notes cannot prove that the profile and redeemed invitation belong together. */
fun checkJoinRemote(remote: List<SyncEnvelope>, key: ByteArray, tag: String): JoinRemote {
    val notes = remote.filterNot { it.tombstone }
    if (notes.isEmpty()) return JoinRemote.EMPTY
    try {
        if (notes.any { envelope -> SyncEnvelopeCodec.decryptNote(envelope, key).tags.none { it.equals(tag, ignoreCase = true) } })
            return JoinRemote.MISMATCH
    } catch (e: GeneralSecurityException) {
        return JoinRemote.MISMATCH
    } catch (e: SyncFormatException) {
        return JoinRemote.MISMATCH
    } catch (e: IllegalArgumentException) {
        return JoinRemote.MISMATCH
    }
    return JoinRemote.VERIFIED
}
