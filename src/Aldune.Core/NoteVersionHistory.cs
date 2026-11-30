namespace Aldune.Core;

/// <summary>Una copia anterior del texto de una nota, tal como estaba en <see cref="SavedAt"/>.</summary>
public sealed record NoteVersion(long Id, Guid NoteId, DateTimeOffset SavedAt, string Text);

/// <summary>
/// Each device keeps its own history. A version uses the note's encryption key and captures the text before an edit,
/// so the original can be restored even after the first edit.
/// </summary>
public static class NoteVersionRules
{
    /// <summary>Versiones por nota; al pasar de ahí se borran las más antiguas.</summary>
    public const int MaxVersions = 20;

    /// <summary>Mínimo entre dos copias automáticas durante la edición; la copia al cerrar la nota se salta este plazo.</summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(5);
}
