package app.aldune.domain

/**
 * El plazo de «ocultar» y de «borrar tareas hechas»: un número y una unidad (minutos, horas, días o semanas), como en Windows. Se guarda
 * siempre en minutos; aquí está la conversión en los dos sentidos y los límites, para que el campo de Ajustes enseñe lo que se escribió y
 * nunca guarde un disparate.
 */
object DoneTaskDelay {
    enum class Unit(val minutes: Int) { MINUTES(1), HOURS(60), DAYS(1_440), WEEKS(10_080) }

    /** Un año: el tope de siempre de estos ajustes (antes 24 × 365 horas). */
    const val MAX_MINUTES = 365 * 24 * 60

    fun clamp(minutes: Int): Int = minutes.coerceIn(1, MAX_MINUTES)

    /** [value] de [unit] en minutos, dentro de los límites; un número enorme escrito en el campo no desborda. */
    fun toMinutes(value: Int, unit: Unit): Int = clamp((value.coerceAtLeast(1).toLong() * unit.minutes).coerceAtMost(MAX_MINUTES.toLong()).toInt())

    /** Cómo enseñar [minutes]: en la unidad más grande que los divide exactamente (1440 → 1 día, 90 → 90 minutos). */
    fun split(minutes: Int): Pair<Int, Unit> {
        val m = clamp(minutes)
        val unit = Unit.entries.reversed().first { m % it.minutes == 0 }
        return m / unit.minutes to unit
    }

    /** Las versiones anteriores guardaban horas: se leen como minutos. */
    fun fromLegacyHours(hours: Int): Int = clamp((hours.coerceAtLeast(1).toLong() * 60).coerceAtMost(MAX_MINUTES.toLong()).toInt())
}
