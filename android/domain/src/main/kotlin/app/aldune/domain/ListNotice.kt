package app.aldune.domain

/**
 * The list has one strip for notices, not a stack: with all of them up the first note was pushed off a phone screen. Only the most urgent
 * shows; the others come back when it is dismissed or resolved. A sync conflict can lose text, so it goes first.
 */
object ListNotice {
    enum class Kind { CONFLICT, UPDATE, BACKUP_LOST, BACKUP }

    fun pick(conflict: Boolean, update: Boolean, backupLost: Boolean, backup: Boolean): Kind? = when {
        conflict -> Kind.CONFLICT
        update -> Kind.UPDATE
        backupLost -> Kind.BACKUP_LOST
        backup -> Kind.BACKUP
        else -> null
    }
}
