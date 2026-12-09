package app.aldune.syncclient

import java.net.URI

/**
 * What the user must be told before a profile code that arrived through another app's "Share" opens "Add profile": any app can craft
 * such a code, and continuing would sync the notes with the server it names. Only the host and the name are exposed; the key never is.
 */
data class SharedProfileCodePreview(val host: String, val profileName: String?) {
    companion object {
        /** `null` when the code is invalid or names no server: nothing to confirm, so the existing flow (which reports the error) applies. */
        fun of(code: String): SharedProfileCodePreview? {
            when (val plan = planJoin(code)) {
                // Both parts: the token goes to the server of the invitation, so that is the host to show (the profile code may name another).
                is JoinPlan.Connect -> {
                    val host = runCatching { URI(plan.invitation.serverUrl).host }.getOrNull()?.takeIf { it.isNotEmpty() } ?: return null
                    return SharedProfileCodePreview(host.lowercase(), plan.profile.profileName)
                }
                // The link of a space without its key: the token still goes to the server it names.
                is JoinPlan.NeedsKeyCode -> {
                    val host = runCatching { URI(plan.invitation.serverUrl).host }.getOrNull()?.takeIf { it.isNotEmpty() } ?: return null
                    return SharedProfileCodePreview(host.lowercase(), null)
                }
                is JoinPlan.Single -> return of(plan.text)
                is JoinPlan.NeedsLink, JoinPlan.Broken, JoinPlan.KeyMismatch -> return null
                null -> Unit
            }
            // A bare invitation also connects to a server named in it: the same confirmation.
            app.aldune.sync.Invitations.parse(code)?.let { invitation ->
                val host = runCatching { URI(invitation.serverUrl).host }.getOrNull()?.takeIf { it.isNotEmpty() } ?: return null
                return SharedProfileCodePreview(host.lowercase(), null)
            }
            val parsed = parseProfileInput(code) as? ProfileParse.Parsed ?: return null
            val url = (parsed as? ProfileParse.Server)?.url ?: (parsed as? ProfileParse.WebDav)?.url ?: return null
            val host = runCatching { URI(url).host }.getOrNull()?.takeIf { it.isNotEmpty() } ?: return null
            return SharedProfileCodePreview(host, parsed.profile.profileName)
        }
    }
}
