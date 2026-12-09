package app.aldune.syncclient

import app.aldune.core.JoinLink
import app.aldune.core.ProfileCodes
import app.aldune.core.SpaceKeyCheck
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

    /** The invitation link of a space arrived (it carries a check of the key, never the key): the key code is still missing. */
    data class NeedsKeyCode(val invitation: Invitation, val check: String?) : JoinPlan

    /** The key code of a space arrived: the invitation link is still missing. */
    data class NeedsLink(val profile: SyncShareCodeData) : JoinPlan

    /** The key code is not the one of the space the link opens. Decided BEFORE redeeming the one-use invitation. */
    data object KeyMismatch : JoinPlan
}

/**
 * Both pieces of a space invitation, in whatever order they arrived (the link and the key code travel by different channels). Strings, not
 * parsed values, so that nothing sensitive outlives the screen; [plan] reads them.
 */
data class JoinPieces(val link: String? = null, val keyCode: String? = null) {
    /**
     * Takes [text] as the link or as the key code of a space, replacing the piece of the same kind. Null when [text] is neither (a plain
     * profile code, an invitation or anything else): the caller treats it as before.
     */
    fun accept(text: String): JoinPieces? {
        JoinLink.find(text)?.let { return copy(link = JoinLink.build(it.profileCode, it.invitation, check = it.check)) }
        ProfileCodes.findShareCode(text)?.takeIf { spaceKeyProfile(it) != null }?.let { return copy(keyCode = it) }
        return null
    }

    val isEmpty: Boolean get() = link == null && keyCode == null

    fun plan(): JoinPlan? = planJoin(link, keyCode)
}

/** The profile of a key code that opens a space: scope TAG, a managed `space-u-xxxxxxxx` tag, on a Aldune server. Null for anything else. */
private fun spaceKeyProfile(code: String): SyncShareCodeData? {
    val parsed = parseProfileInput(code) as? ProfileParse.Server ?: return null
    val profile = parsed.profile
    if (profile.scope != ProfileCodes.SCOPE_TAG || !Invitations.isManagedSpaceTag(profile.tag)) return null
    return profile
}

/** Both pieces at hand: the invitation and the key must agree on the server, the tag and the check of the key. */
private fun joinPlan(profile: SyncShareCodeData, invitation: Invitation, check: String?): JoinPlan {
    val tag = profile.tag?.takeIf(Invitations::isManagedSpaceTag) ?: return JoinPlan.Broken
    val server = Invitations.spaceOrigin(invitation.serverUrl) ?: return JoinPlan.Broken
    if (profile.serverUrl?.let(Invitations::spaceOrigin) != server) return JoinPlan.Broken
    // Before redeeming: a one-use invitation spent with a wrong key cannot be given back. A link without the check is refused too: an empty
    // space cannot prove the key later, so the check is the only defence a forged link would have to skip.
    if (check == null || !SpaceKeyCheck.matches(profile.key, tag, check)) return JoinPlan.KeyMismatch
    return JoinPlan.Connect(profile, invitation.copy(serverUrl = "$server/"), tag)
}

/**
 * Null when [text] holds no join link (it is a code, an invitation or something else: the caller treats it as before). A link with the
 * invitation and a check of the key but no key asks for the key code ([JoinPlan.NeedsKeyCode]).
 */
fun planJoin(text: String): JoinPlan? {
    val link = JoinLink.find(text) ?: return null
    val profileText = link.profileCode
    val invitationText = link.invitation
    if (profileText != null && invitationText != null) {
        val invitation = Invitations.parse(invitationText) ?: return JoinPlan.Broken
        val parsed = parseProfileInput(profileText) as? ProfileParse.Parsed ?: return JoinPlan.Broken
        if (parsed.profile.scope != ProfileCodes.SCOPE_TAG || parsed !is ProfileParse.Server) return JoinPlan.Broken
        return joinPlan(parsed.profile, invitation, link.check)
    }
    if (profileText == null && invitationText != null && link.check != null) {
        val invitation = Invitations.parse(invitationText) ?: return JoinPlan.Broken
        val server = Invitations.spaceOrigin(invitation.serverUrl) ?: return JoinPlan.Broken
        return JoinPlan.NeedsKeyCode(invitation.copy(serverUrl = "$server/"), link.check)
    }
    return JoinPlan.Single(profileText ?: invitationText ?: return JoinPlan.Broken)
}

/**
 * The two pieces of a space invitation, either of which may be missing: [link] (`aldune://join#…`) and [keyCode] (the profile code that
 * holds the key). Null when neither is given, or when only a key code that does not open a space is (the caller treats it as before).
 */
fun planJoin(link: String?, keyCode: String?): JoinPlan? {
    if (link != null) {
        val parsed = JoinLink.find(link) ?: return JoinPlan.Broken
        // A link that carries its own key code (the old form) needs no other piece; one with a check (or even without) takes the key code apart.
        if (keyCode == null || parsed.profileCode != null || parsed.invitation == null) return planJoin(link) ?: JoinPlan.Broken
        val invitation = Invitations.parse(parsed.invitation!!) ?: return JoinPlan.Broken
        val profile = spaceKeyProfile(keyCode) ?: return JoinPlan.Broken
        return joinPlan(profile, invitation, parsed.check)
    }
    val profile = keyCode?.let(::spaceKeyProfile) ?: return null
    return JoinPlan.NeedsLink(profile)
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

/**
 * A server that has no notes yet cannot prove it is the right one, so a space this device already syncs with another server is refused
 * instead of silently copying it there: [existing] holds the (tag, server url) of the space profiles already connected.
 */
fun isSpaceOnAnotherServer(tag: String, serverUrl: String, existing: List<Pair<String, String>>): Boolean {
    val origin = Invitations.spaceOrigin(serverUrl)
    return existing.any { (otherTag, otherUrl) -> otherTag.equals(tag, ignoreCase = true) && Invitations.spaceOrigin(otherUrl) != origin }
}

/** True when this device already syncs the space [tag] with this same server: checked before an invitation is redeemed, so the one-use invitation is not burned for nothing. */
fun isSpaceHeldHere(tag: String, serverUrl: String, existing: List<Pair<String, String>>): Boolean {
    val origin = Invitations.spaceOrigin(serverUrl)
    return existing.any { (otherTag, otherUrl) -> otherTag.equals(tag, ignoreCase = true) && Invitations.spaceOrigin(otherUrl) == origin }
}

/** What a link pasted to join a space again (the old membership is gone, the key is still here) asks for. */
sealed interface RejoinPlan {
    /** Redeem [invitation]: its check of the key and its server agree with the profile. */
    data class Redeem(val invitation: Invitation) : RejoinPlan
    /** A link of another space or server, or one without the check of the key: decided BEFORE redeeming a one-use invitation. */
    data object WrongSpace : RejoinPlan
    /** The text holds no join link. */
    data object Broken : RejoinPlan
}

/** Joins a space this device already holds the key of: only a fresh link is needed, the key never travels again. */
fun planRejoin(text: String, key: ByteArray, tag: String, profileUrl: String): RejoinPlan {
    val link = JoinLink.find(text) ?: return RejoinPlan.Broken
    val invitation = link.invitation?.let(Invitations::parse) ?: return RejoinPlan.Broken
    val server = Invitations.spaceOrigin(invitation.serverUrl) ?: return RejoinPlan.Broken
    if (server != Invitations.spaceOrigin(profileUrl)) return RejoinPlan.WrongSpace
    if (link.check == null || !SpaceKeyCheck.matches(key, tag, link.check)) return RejoinPlan.WrongSpace
    return RejoinPlan.Redeem(invitation.copy(serverUrl = "$server/"))
}

