package app.aldune.domain

/**
 * Qué hace una nota con sus tareas hechas, por nota y no por dispositivo (equivalente de `CompletedTasksPolicy` de Core). Un ajuste local no
 * sirve en una lista compartida: lo que un dispositivo oculte o borre no debe vaciarla en los demás. Viaja como campo opcional `completedTasks`
 * del contenido cifrado (solo si no es 0), sin subir el formato 4. Los números son los del JSON y los de la base: no reordenar.
 * En Android «ocultar tareas hechas» solo oculta; «borrar tareas hechas» (opcional, apagado de fábrica) sí quita la línea del texto. Las
 * políticas 1 y 2 no ocultan ni borran nunca.
 */
object CompletedTasksPolicy {
    /** Cada dispositivo según sus ajustes. */
    const val DEFAULT = 0
    /** La tarea hecha se queda donde está y la nota no oculta nada. */
    const val KEEP_IN_PLACE = 1
    /** La tarea hecha baja al final y la nota no oculta nada. */
    const val MOVE_TO_END = 2
    /** Las tareas hechas se borran pasado el plazo PROPIO de la nota (`Note.completedTasksDelay`), en todos los dispositivos y aunque su interruptor esté apagado. Una versión anterior lo lee como 0. */
    const val DELETE_AFTER_DELAY = 3

    /** Plazo mínimo de una nota: una hora. Un plazo de segundos en una lista compartida sería una trampa (el ajuste del dispositivo sí admite minutos). */
    const val MIN_NOTE_DELAY_MINUTES = 60

    /** Plazo máximo de una nota: un año (el mismo tope que [DoneTaskDelay.MAX_MINUTES]). */
    const val MAX_NOTE_DELAY_MINUTES = DoneTaskDelay.MAX_MINUTES

    fun isValidNoteDelay(minutes: Int): Boolean = minutes in MIN_NOTE_DELAY_MINUTES..MAX_NOTE_DELAY_MINUTES

    /** Política y plazo tal como se leen: el plazo solo es de [DELETE_AFTER_DELAY] y sin uno válido esa política se lee como [DEFAULT] (nunca «borrar ya»). */
    fun resolve(policy: Int, minutes: Int): Pair<Int, Int> = when (val p = normalize(policy)) {
        DELETE_AFTER_DELAY -> if (isValidNoteDelay(minutes)) p to minutes else DEFAULT to 0
        else -> p to 0
    }

    /**
     * La regla efectiva del borrado de una nota: tras cuántos minutos puede borrar sus tareas hechas, o `null` si no debe borrar. La política 3 con su plazo manda sobre
     * el interruptor del dispositivo; 1 y 2 nunca borran; con [DEFAULT] (o la 3 sin plazo válido) vale lo del dispositivo ([deviceDeleteMinutes], `null` si lo tiene apagado).
     */
    fun deleteDelayMinutes(policy: Int, noteDelayMinutes: Int, deviceDeleteMinutes: Int?): Int? {
        val (resolved, minutes) = resolve(policy, noteDelayMinutes)
        return when (resolved) {
            DELETE_AFTER_DELAY -> minutes
            DEFAULT -> deviceDeleteMinutes
            else -> null
        }
    }

    /** Un número desconocido (de una versión futura) se lee como «por defecto»: peor sería fallar al leer la nota. */
    fun normalize(value: Int): Int = if (value == KEEP_IN_PLACE || value == MOVE_TO_END || value == DELETE_AFTER_DELAY) value else DEFAULT

    /** El elemento de menú que cicla: por defecto → mantener → al final → por defecto. */
    fun next(current: Int): Int = when (normalize(current)) {
        DEFAULT -> KEEP_IN_PLACE
        KEEP_IN_PLACE -> MOVE_TO_END
        else -> DEFAULT
    }

    /** La política de la nota manda sobre «reordenar al marcar» del dispositivo, en los dos sentidos. */
    fun shouldMoveToEnd(policy: Int, deviceSetting: Boolean): Boolean = when (normalize(policy)) {
        KEEP_IN_PLACE -> false
        MOVE_TO_END -> true
        else -> deviceSetting
    }

    /** ¿Puede «ocultar tareas hechas» actuar sobre esta nota? Solo con la política por defecto y si el dispositivo lo tiene activado. */
    fun mayHide(policy: Int, deviceSetting: Boolean): Boolean = normalize(policy) == DEFAULT && deviceSetting

    /** ¿Puede «borrar tareas hechas» (apagado de fábrica) actuar sobre esta nota? Las mismas reglas que [mayHide]: la política de la nota manda. */
    fun mayDelete(policy: Int, deviceSetting: Boolean): Boolean = normalize(policy) == DEFAULT && deviceSetting

    /** Lo que los ajustes del dispositivo hacen con las tareas hechas: los plazos solo cuentan con su interruptor encendido. */
    data class DeviceSummary(val moveToEnd: Boolean, val hideAfterMinutes: Int?, val deleteAfterMinutes: Int?)

    /** Para decirle a la nota qué significa «según mis ajustes» en vez de dejar que la persona lo adivine. */
    fun deviceSummary(reorderOnCheck: Boolean, hideDone: Boolean, hideAfterMinutes: Int, deleteDone: Boolean, deleteAfterMinutes: Int): DeviceSummary =
        DeviceSummary(reorderOnCheck, hideAfterMinutes.takeIf { hideDone }, deleteAfterMinutes.takeIf { deleteDone })
}
