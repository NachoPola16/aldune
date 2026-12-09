package app.aldune.domain

import java.time.ZoneId
import java.time.temporal.ChronoUnit

/** Cómo se rotulan las versiones del historial: la fecha va al minuto salvo cuando dos versiones caerían en el mismo y se verían iguales. */
object VersionLabels {
    /** Ids de las versiones cuyo minuto (en [zone]) comparte otra versión de [versions]: esas se muestran con segundos. */
    fun idsNeedingSeconds(versions: List<NoteVersion>, zone: ZoneId): Set<Long> =
        versions.groupBy { it.savedAt.atZone(zone).truncatedTo(ChronoUnit.MINUTES) }
            .values.filter { it.size > 1 }.flatten().map { it.id }.toSet()
}
