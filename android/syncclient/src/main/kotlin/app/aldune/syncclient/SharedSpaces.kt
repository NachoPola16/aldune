package app.aldune.syncclient

import app.aldune.sync.SyncScope
import java.util.UUID

/** What the spaces are made from: a sync profile's id, its name (may be absent) and what it syncs. */
data class SpaceSource(val profileId: String, val name: String?, val scope: SyncScope)

/**
 * Where a note lives, as the person understands it: only on this phone, on their own devices, or in one or more shared spaces. It is read
 * from the sync profiles, so it says nothing about how many people are in a space (a client cannot know that).
 */
sealed interface NoteLocation {
    /** No profile covers the note, so it never leaves this phone (also the case of a note outside a one-tag or chosen-notes profile). */
    data object LocalOnly : NoteLocation

    /** Covered by an «all notes» or «chosen notes» profile: synced, but only with the person's own devices. */
    data object MyDevices : NoteLocation

    /** Carries the tag of these spaces (their names, in profile order). */
    data class InSpaces(val names: List<String>) : NoteLocation

    /** Whether some profile syncs the note: only then does its sync signal (synced / pending / conflict) mean anything. */
    val isSynced: Boolean get() = this !is LocalOnly
}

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

    /**
     * Where the note [noteId] with [tags] lives given the [profiles]. A space wins over «my devices» when both cover the note, because that is
     * the fact worth telling: other people may see it.
     */
    fun locationOf(noteId: UUID, tags: List<String>, profiles: List<SpaceSource>): NoteLocation {
        val inSpaces = spacesOf(tags, of(profiles))
        if (inSpaces.isNotEmpty()) return NoteLocation.InSpaces(inSpaces.map { it.name })
        val covered = profiles.any { source ->
            when (val scope = source.scope) {
                is SyncScope.All -> true
                is SyncScope.SelectedNotes -> noteId in scope.noteIds
                is SyncScope.Tag -> scope.tag.isNullOrBlank()   // a blank tag syncs everything, as in SyncScopeFilter
            }
        }
        return if (covered) NoteLocation.MyDevices else NoteLocation.LocalOnly
    }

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
