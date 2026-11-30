package app.aldune.syncclient

import app.aldune.sync.SyncScope

/** What the spaces are made from: a sync profile's id, its name (may be absent) and what it syncs. */
data class SpaceSource(val profileId: String, val name: String?, val scope: SyncScope)

/** A shared space, as the person sees it: «Familia». Underneath it is a profile that syncs the notes carrying [tag]. */
data class SharedSpace(val profileId: String, val name: String, val tag: String)

/**
 * The view of the sync profiles that the screens use so nobody has to know about profiles, keys or tags: «My notes» (in no space) and the
 * shared spaces (a profile that syncs one tag). Sharing a note is putting the space's tag on it; nothing in the sync format changes, and an
 * older version still sees a plain tag. Pure logic, with tests; the screens only draw it.
 */
object SharedSpaces {
    /** The profiles that sync one tag are the spaces; «all notes» and «chosen notes» profiles are not (they have no tag to put on a note). */
    fun of(profiles: List<SpaceSource>): List<SharedSpace> = profiles.mapNotNull { source ->
        val tag = (source.scope as? SyncScope.Tag)?.tag?.trim()?.takeIf { it.isNotEmpty() } ?: return@mapNotNull null
        SharedSpace(source.profileId, source.name?.trim()?.takeIf { it.isNotEmpty() } ?: tag, tag)
    }

    /** The spaces a note with these [tags] is in (a tag matches without regard to case, as in the sync scope). */
    fun spacesOf(tags: List<String>, spaces: List<SharedSpace>): List<SharedSpace> =
        spaces.filter { space -> tags.any { it.equals(space.tag, ignoreCase = true) } }

    /** «My notes»: in no space. */
    fun isPrivate(tags: List<String>, spaces: List<SharedSpace>): Boolean = spacesOf(tags, spaces).isEmpty()

    /** The tags after sharing the note with [space] (adds its tag, once) or stopping (removes it in any case); the other tags stay as they are. */
    fun withSharing(tags: List<String>, space: SharedSpace, shared: Boolean): List<String> {
        val others = tags.filterNot { it.equals(space.tag, ignoreCase = true) }
        return when {
            !shared -> others
            tags.any { it.equals(space.tag, ignoreCase = true) } -> tags
            else -> others + space.tag
        }
    }

    /** The tags for the ordinary tag lists: a space's tag is shown as the space, not as a tag. */
    fun visibleTags(allTags: List<String>, spaces: List<SharedSpace>): List<String> =
        allTags.filterNot { tag -> spaces.any { it.tag.equals(tag, ignoreCase = true) } }

    /** The space whose tag is [tag] (the view being open), so a note typed there joins it. */
    fun forTag(tag: String?, spaces: List<SharedSpace>): SharedSpace? =
        tag?.let { wanted -> spaces.firstOrNull { it.tag.equals(wanted, ignoreCase = true) } }
}
