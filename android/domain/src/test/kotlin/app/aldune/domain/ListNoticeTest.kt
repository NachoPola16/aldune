package app.aldune.domain

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class ListNoticeTest {
    private fun pick(conflict: Boolean = false, update: Boolean = false, backupLost: Boolean = false, backup: Boolean = false) =
        ListNotice.pick(conflict, update, backupLost, backup)

    @Test
    fun `sin avisos no hay franja`() = assertNull(pick())

    @Test
    fun `un conflicto gana a todo`() =
        assertEquals(ListNotice.Kind.CONFLICT, pick(conflict = true, update = true, backupLost = true, backup = true))

    @Test
    fun `la actualizacion gana a las copias`() =
        assertEquals(ListNotice.Kind.UPDATE, pick(update = true, backupLost = true, backup = true))

    @Test
    fun `la copia automatica perdida gana al aviso de sin copia`() =
        assertEquals(ListNotice.Kind.BACKUP_LOST, pick(backupLost = true, backup = true))

    @Test
    fun `solo el aviso de sin copia`() = assertEquals(ListNotice.Kind.BACKUP, pick(backup = true))
}
