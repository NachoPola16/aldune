package app.aldune.domain

import kotlin.test.Test
import kotlin.test.assertEquals

class SaveIndicatorTest {
    @Test
    fun `guardar desde oculto lo muestra`() {
        assertEquals(SaveIndicator.State.SAVED, SaveIndicator.next(SaveIndicator.State.HIDDEN, SaveIndicator.Event.SAVED))
    }

    @Test
    fun `escribir oculta el guardado para no hacer ruido`() {
        assertEquals(SaveIndicator.State.HIDDEN, SaveIndicator.next(SaveIndicator.State.SAVED, SaveIndicator.Event.EDITED))
        assertEquals(SaveIndicator.State.HIDDEN, SaveIndicator.next(SaveIndicator.State.HIDDEN, SaveIndicator.Event.EDITED))
    }

    @Test
    fun `un error sigue visible aunque se siga escribiendo`() {
        val failed = SaveIndicator.next(SaveIndicator.State.HIDDEN, SaveIndicator.Event.FAILED)
        assertEquals(SaveIndicator.State.FAILED, failed)
        assertEquals(SaveIndicator.State.FAILED, SaveIndicator.next(failed, SaveIndicator.Event.EDITED))
        assertEquals(SaveIndicator.State.FAILED, SaveIndicator.next(failed, SaveIndicator.Event.FADED))
    }

    @Test
    fun `un guardado correcto limpia el error`() {
        assertEquals(SaveIndicator.State.SAVED, SaveIndicator.next(SaveIndicator.State.FAILED, SaveIndicator.Event.SAVED))
    }

    @Test
    fun `el aviso de guardado se desvanece solo`() {
        assertEquals(SaveIndicator.State.HIDDEN, SaveIndicator.next(SaveIndicator.State.SAVED, SaveIndicator.Event.FADED))
    }
}
