namespace Aldune.Core;

/// <summary>
/// Qué hace una nota con sus tareas hechas, decidido POR NOTA y no por dispositivo. Un ajuste local no sirve en una lista
/// compartida (la de la compra): si un PC borra lo hecho, el borrado se sincroniza a todos los demás. Viaja con la nota como
/// campo opcional del contenido cifrado (<c>completedTasks</c>, solo se escribe si no es <see cref="Default"/>), igual que
/// <c>pinnedToTop</c>; el formato de sync sigue siendo el 4. Los valores son números en el JSON y en la base: no reordenar.
/// </summary>
public enum CompletedTasksPolicy
{
    /// <summary>Cada dispositivo según sus ajustes (mover al final, borrar automáticamente).</summary>
    Default = 0,
    /// <summary>La tarea hecha se queda donde está y la nota nunca borra nada.</summary>
    KeepInPlace = 1,
    /// <summary>La tarea hecha baja al final de la lista y la nota nunca borra nada.</summary>
    MoveToEnd = 2,
    /// <summary>Las tareas hechas se borran pasado el plazo PROPIO de la nota (<see cref="Note.CompletedTasksDelayMinutes"/>), en todos los dispositivos que la tengan y
    /// aunque su interruptor de borrado esté apagado. Sin un plazo válido se lee como <see cref="Default"/>: nunca significa «borrar ya». Una versión anterior lo lee como Default.</summary>
    DeleteAfterDelay = 3
}

public static class CompletedTasksPolicyRules
{
    /// <summary>Siguiente valor al pulsar el elemento de menú que cicla: Default → mantener → al final → Default.</summary>
    public static CompletedTasksPolicy Next(CompletedTasksPolicy current) => current switch
    {
        CompletedTasksPolicy.Default => CompletedTasksPolicy.KeepInPlace,
        CompletedTasksPolicy.KeepInPlace => CompletedTasksPolicy.MoveToEnd,
        _ => CompletedTasksPolicy.Default
    };

    /// <summary>Plazo mínimo de una nota: una hora. Un plazo de segundos en una lista compartida sería una trampa para los demás (el ajuste del dispositivo sí admite minutos).</summary>
    public const int MinNoteDelayMinutes = 60;
    /// <summary>Plazo máximo de una nota: un año.</summary>
    public const int MaxNoteDelayMinutes = 365 * 24 * 60;

    public static bool IsValidNoteDelay(int minutes) => minutes is >= MinNoteDelayMinutes and <= MaxNoteDelayMinutes;

    /// <summary>
    /// Política y plazo tal como se leen: el plazo solo pertenece a <see cref="CompletedTasksPolicy.DeleteAfterDelay"/> y sin uno válido esa política se lee
    /// como <see cref="CompletedTasksPolicy.Default"/> (nunca «borrar ya»); un número desconocido de una versión futura también es Default.
    /// </summary>
    public static (CompletedTasksPolicy Policy, int Minutes) Resolve(CompletedTasksPolicy policy, int minutes)
    {
        policy = Normalize(policy);
        if (policy == CompletedTasksPolicy.DeleteAfterDelay)
            return IsValidNoteDelay(minutes) ? (policy, minutes) : (CompletedTasksPolicy.Default, 0);
        return (policy, 0);
    }

    /// <summary>
    /// Regla efectiva del borrado de una nota: el plazo tras el cual puede borrar sus tareas hechas, o null si no debe borrar. La política 3 con su plazo manda sobre el
    /// interruptor del dispositivo; 1 y 2 nunca borran; con Default (o con la 3 sin plazo válido) vale lo del dispositivo (<paramref name="deviceDelay"/>, null si lo tiene apagado).
    /// </summary>
    public static TimeSpan? DeleteDelay(CompletedTasksPolicy policy, int noteDelayMinutes, TimeSpan? deviceDelay)
    {
        var (resolved, minutes) = Resolve(policy, noteDelayMinutes);
        return resolved switch
        {
            CompletedTasksPolicy.DeleteAfterDelay => TimeSpan.FromMinutes(minutes),
            CompletedTasksPolicy.Default => deviceDelay,
            _ => null
        };
    }

    /// <summary>A note delay as number and unit for its editor: the largest of weeks, days or hours that divides it exactly; a value that is not a whole number of hours
    /// is rounded up to hours (a note delay is hours at least). Minutes are only for the device-wide setting.</summary>
    public static (int Value, TaskDelayUnit Unit) SplitNoteDelay(int minutes)
    {
        minutes = Math.Clamp(minutes, MinNoteDelayMinutes, MaxNoteDelayMinutes);
        if (minutes % (7 * 24 * 60) == 0) return (minutes / (7 * 24 * 60), TaskDelayUnit.Weeks);
        if (minutes % (24 * 60) == 0) return (minutes / (24 * 60), TaskDelayUnit.Days);
        return ((minutes + 59) / 60, TaskDelayUnit.Hours);
    }

    /// <summary>The minutes of a number and unit typed in the editor, kept inside the valid range of a note delay (one hour to one year).</summary>
    public static int NoteDelayMinutes(int value, TaskDelayUnit unit)
    {
        long perUnit = unit switch { TaskDelayUnit.Weeks => 7 * 24 * 60, TaskDelayUnit.Days => 24 * 60, TaskDelayUnit.Hours => 60, _ => 1 };
        return (int)Math.Clamp(Math.Max(value, 0) * perUnit, MinNoteDelayMinutes, MaxNoteDelayMinutes);
    }

    /// <summary>El plazo de borrado que ese dispositivo aplica a sus notas sin regla propia: el suyo si tiene el borrado automático activado, null si no.</summary>
    public static TimeSpan? DeviceDelay(AppSettings settings) => settings.AutoHideCompletedTasks ? settings.AutoHideCompletedTasksDelay : null;

    /// <summary>Un número desconocido (de una versión futura) se lee como Default: peor sería fallar al descifrar la nota.</summary>
    public static CompletedTasksPolicy Normalize(CompletedTasksPolicy value) =>
        Enum.IsDefined(value) ? value : CompletedTasksPolicy.Default;

    /// <summary>¿Puede el borrado automático tocar las tareas de esta nota? Solo con Default y si ese dispositivo lo tiene activado.</summary>
    public static bool MayDelete(CompletedTasksPolicy policy, AppSettings settings) =>
        policy == CompletedTasksPolicy.Default && settings.AutoHideCompletedTasks;

    /// <summary>¿Baja una tarea recién marcada al final? La política de la nota manda sobre el ajuste del dispositivo en los dos sentidos.</summary>
    public static bool ShouldMoveToEnd(CompletedTasksPolicy policy, AppSettings settings) => policy switch
    {
        CompletedTasksPolicy.KeepInPlace => false,
        CompletedTasksPolicy.MoveToEnd => true,
        _ => settings.MoveCompletedTasksToEnd
    };
}
