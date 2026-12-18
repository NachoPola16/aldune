package app.aldune.domain

import java.time.DayOfWeek
import java.time.LocalDate
import java.time.ZonedDateTime

/**
 * Los atajos del selector de recordatorio (port de `ReminderPresets` de Core). Reciben `now` con su zona y calculan **en esa zona**,
 * con la hora de pared: el cambio de hora de verano no desplaza las 9:00 ni las 20:00 (mañana a las 9:00 puede estar a 10 o a 12 horas).
 */
object ReminderPresets {
    private const val TONIGHT_HOUR = 20
    private const val TOMORROW_MORNING_HOUR = 9

    /** Una hora de reloj, no de pared: si se cruza un cambio de hora son igualmente 60 minutos. */
    fun inOneHour(now: ZonedDateTime): ZonedDateTime = now.plusHours(1)

    /** Hoy a las 20:00 si aún no han dado; si ya son las 20:00 en punto o más tarde, mañana a las 20:00 (nunca propone una hora que ya pasó). */
    fun tonight(now: ZonedDateTime): ZonedDateTime {
        val eightPm = now.toLocalDate().atTime(TONIGHT_HOUR, 0).atZone(now.zone)
        return if (now.isBefore(eightPm)) eightPm else now.toLocalDate().plusDays(1).atTime(TONIGHT_HOUR, 0).atZone(now.zone)
    }

    /** El día siguiente a las 9:00, sin importar la hora de [now]. */
    fun tomorrowMorning(now: ZonedDateTime): ZonedDateTime =
        now.toLocalDate().plusDays(1).atTime(TOMORROW_MORNING_HOUR, 0).atZone(now.zone)

    private const val WEEKEND_HOUR = 10

    /** Hours offered as one-tap chips next to the date, so a time needs no typing (same list as Windows). */
    val QUICK_HOURS: List<Int> = listOf(9, 13, 18, 21)

    fun inFifteenMinutes(now: ZonedDateTime): ZonedDateTime = now.plusMinutes(15)

    /**
     * Next weekend morning (10:00) still ahead: Saturday, Sunday once Saturday's has passed, next Saturday on a Sunday after ten.
     * Ported rule-for-rule from Core so both clients propose the same moment.
     */
    fun thisWeekend(now: ZonedDateTime): ZonedDateTime {
        val date = now.toLocalDate()
        val today = date.atTime(WEEKEND_HOUR, 0).atZone(now.zone)
        val toSaturday = (DayOfWeek.SATURDAY.value - now.dayOfWeek.value + 7) % 7
        var candidate = date.plusDays(toSaturday.toLong()).atTime(WEEKEND_HOUR, 0).atZone(now.zone)
        if (!candidate.isAfter(now)) {
            candidate = date.plusDays(toSaturday + if (now.dayOfWeek == DayOfWeek.SATURDAY) 1L else 7L).atTime(WEEKEND_HOUR, 0).atZone(now.zone)
        }
        if (now.dayOfWeek == DayOfWeek.SUNDAY && today.isAfter(now)) candidate = today
        return candidate
    }

    /**
     * [hour]:00 on [day]. Today with that hour already gone moves to tomorrow (the person meant the next one); a past day gives null.
     */
    fun atHour(day: LocalDate, hour: Int, now: ZonedDateTime): ZonedDateTime? {
        val today = now.toLocalDate()
        if (day.isBefore(today)) return null
        val at = day.atTime(hour, 0).atZone(now.zone)
        return when {
            at.isAfter(now) -> at
            day == today -> day.plusDays(1).atTime(hour, 0).atZone(now.zone)
            else -> null
        }
    }
}
