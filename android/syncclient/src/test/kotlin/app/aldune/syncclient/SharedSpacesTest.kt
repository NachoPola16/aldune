package app.aldune.syncclient

import app.aldune.sync.SyncScope
import java.util.UUID
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue

class SharedSpacesTest {
    private val personal = SpaceSource("p0", "Mis dispositivos", SyncScope.All)
    private val family = SpaceSource("p1", "Familia", SyncScope.Tag("familia"))
    private val trip = SpaceSource("p2", null, SyncScope.Tag("Viaje"))
    private val chosen = SpaceSource("p3", "Elegidas", SyncScope.SelectedNotes(setOf(UUID.randomUUID())))
    private val blank = SpaceSource("p4", "Sin etiqueta", SyncScope.Tag(" "))

    @Test fun `solo los perfiles de una etiqueta son espacios, con su nombre o la etiqueta si no tienen`() {
        val spaces = SharedSpaces.of(listOf(personal, family, trip, chosen, blank))
        assertEquals(listOf("Familia", "Viaje"), spaces.map { it.name })
        assertEquals(listOf("familia", "Viaje"), spaces.map { it.tag })
        assertEquals(listOf("p1", "p2"), spaces.map { it.profileId })
    }

    @Test fun `un nombre en blanco cae a la etiqueta`() {
        val spaces = SharedSpaces.of(listOf(SpaceSource("p9", "   ", SyncScope.Tag("Casa"))))
        assertEquals("Casa", spaces.single().name)
    }

    private val spaces = SharedSpaces.of(listOf(family, trip))

    @Test fun `una nota esta en un espacio si lleva su etiqueta, sin distinguir mayusculas`() {
        assertEquals(listOf("Familia"), SharedSpaces.spacesOf(listOf("FAMILIA", "otra"), spaces).map { it.name })
        assertEquals(listOf("Familia", "Viaje"), SharedSpaces.spacesOf(listOf("viaje", "Familia"), spaces).map { it.name })
        assertTrue(SharedSpaces.spacesOf(listOf("otra"), spaces).isEmpty())
    }

    @Test fun `una nota es privada si no esta en ningun espacio`() {
        assertTrue(SharedSpaces.isPrivate(emptyList(), spaces))
        assertTrue(SharedSpaces.isPrivate(listOf("otra"), spaces))
        assertFalse(SharedSpaces.isPrivate(listOf("familia"), spaces))
        // Sin espacios todo es privado.
        assertTrue(SharedSpaces.isPrivate(listOf("familia"), emptyList()))
    }

    @Test fun `compartir anade la etiqueta del espacio sin tocar las demas y no la repite`() {
        val family = spaces.first()
        assertEquals(listOf("otra", "familia"), SharedSpaces.withSharing(listOf("otra"), family, shared = true))
        assertEquals(listOf("FAMILIA"), SharedSpaces.withSharing(listOf("FAMILIA"), family, shared = true))
    }

    @Test fun `dejar de compartir quita la etiqueta del espacio, en cualquier caso, y conserva las demas`() {
        val family = spaces.first()
        assertEquals(listOf("otra"), SharedSpaces.withSharing(listOf("Familia", "otra", "FAMILIA"), family, shared = false))
        assertEquals(listOf("otra"), SharedSpaces.withSharing(listOf("otra"), family, shared = false))
    }

    @Test fun `las etiquetas de los espacios no salen entre las etiquetas normales`() {
        assertEquals(listOf("ideas", "trabajo"), SharedSpaces.visibleTags(listOf("Familia", "ideas", "viaje", "trabajo"), spaces))
        assertEquals(listOf("a"), SharedSpaces.visibleTags(listOf("a"), emptyList()))
    }

    @Test fun `el espacio de una etiqueta se reconoce para crear dentro de el`() {
        assertEquals("Familia", SharedSpaces.forTag("FAMILIA", spaces)?.name)
        assertNull(SharedSpaces.forTag("otra", spaces))
        assertNull(SharedSpaces.forTag(null, spaces))
    }
}
