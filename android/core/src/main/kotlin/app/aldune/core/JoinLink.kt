package app.aldune.core

/**
 * The link that joins a shared space (and is drawn as a QR): `aldune://join#v=1&i=…&c=…`, or the same fragment behind
 * `https://host/join` so it also works pasted into a chat. `i` is the payload of an invitation, `c` the check of the space key
 * ([SpaceKeyCheck]). The key itself is NOT in the link: it goes apart, in a profile code sent by another channel. A link may still carry
 * `p`, the payload of a profile code (and so the key), and is read, but one is no longer written for sharing. At least one of `p` and `i`.
 * All of it is in the fragment, which a browser never sends to a server. Twin of `JoinLink` in `Aldune.Core`; the contract is
 * `tests/vectors/join-link.json`, checked on both sides.
 */
data class JoinLink(val profileCode: String?, val invitation: String?, val check: String? = null) {
    companion object {
        const val PROFILE_PREFIX = "aldune-profile-v2:"
        const val INVITE_PREFIX = "aldune-invite:"
        private const val MAX_LENGTH = 8_192
        private const val TRAILING_PUNCTUATION = ".,;:!?)\"'»”"

        // The link is everything up to the next white space; trailing punctuation of the sentence around it is cut afterwards, and a
        // character that cannot be in a payload is caught by the strict reading instead of silently ending the match early.
        private val IN_TEXT = Regex("""(?:aldune://join|https?://[^\s/#]+/join)#\S*""", RegexOption.IGNORE_CASE)
        private val PAYLOAD = Regex("^[A-Za-z0-9_-]+$")

        /** Reads the first join link inside [text] (a pasted message, a scanned QR), or null. */
        fun find(text: String?): JoinLink? {
            if (text.isNullOrBlank()) return null
            val link = (IN_TEXT.find(text) ?: return null).value.trimEnd { it in TRAILING_PUNCTUATION }
            if (link.length > MAX_LENGTH) return null
            val fragment = link.substring(link.indexOf('#') + 1)

            var profile: String? = null
            var invitation: String? = null
            var check: String? = null
            var version = false
            for (part in fragment.split('&')) {
                val split = part.indexOf('=')
                if (split < 0) return null
                val key = part.substring(0, split)
                val value = part.substring(split + 1)
                when (key) {
                    "v" -> { if (value != "1") return null; version = true }
                    "p" -> { if (!PAYLOAD.matches(value)) return null; if (profile == null) profile = PROFILE_PREFIX + value }
                    "i" -> { if (!PAYLOAD.matches(value)) return null; if (invitation == null) invitation = INVITE_PREFIX + value }
                    "c" -> { if (!SpaceKeyCheck.isWellFormed(value)) return null; if (check == null) check = value }
                }
            }
            return if (version && (profile != null || invitation != null)) JoinLink(profile, invitation, check) else null
        }

        /** Writes the link as `aldune://join#…`, or behind [webBase] (the server address) when it has to be clickable in a chat. */
        fun build(profileCode: String?, invitation: String?, webBase: String? = null, check: String? = null): String {
            require(profileCode != null || invitation != null) { "A join link needs a profile code or an invitation." }
            var fragment = "v=1"
            if (profileCode != null) fragment += "&p=" + strip(profileCode, PROFILE_PREFIX)
            if (invitation != null) fragment += "&i=" + strip(invitation, INVITE_PREFIX)
            if (check != null) {
                require(SpaceKeyCheck.isWellFormed(check)) { "The check of a space key is 11 characters of base64url." }
                fragment += "&c=$check"
            }
            val origin = if (webBase.isNullOrBlank()) "aldune://join" else webBase.trimEnd('/') + "/join"
            return "$origin#$fragment"
        }

        private fun strip(value: String, prefix: String): String {
            val clean = value.filterNot { it.isWhitespace() }
            if (!clean.startsWith(prefix, ignoreCase = true)) throw IllegalArgumentException("Expected a text starting with $prefix")
            val payload = clean.substring(prefix.length)
            if (!PAYLOAD.matches(payload)) throw IllegalArgumentException("The payload is not base64url.")
            return payload
        }
    }
}
