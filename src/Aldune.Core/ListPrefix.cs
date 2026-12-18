namespace Aldune.Core;

/// <summary>
/// Lo común a los dos prefijos de lista (<see cref="TaskLines"/> y <see cref="BulletLines"/>): ambos son
/// un glifo y un espacio detrás de la sangría.
/// </summary>
public static class ListPrefix
{
    /// <summary>
    /// Retroceso con el cursor justo detrás del prefijo (o entre el glifo y su espacio): quita el
    /// prefijo entero de una vez y deja la línea como texto normal, con su sangría. El retroceso
    /// nativo borraba solo el espacio y dejaba el glifo pegado al texto, que ya no cuenta como lista
    /// y había que borrar con una segunda pulsación. Devuelve <c>null</c> en cualquier otro sitio,
    /// para que el retroceso haga lo de siempre.
    /// </summary>
    public static (string Text, int Caret)? RemoveOnBackspace(string text, int caret)
    {
        if (caret <= 0 || caret > text.Length) return null;

        int start = LineText.Start(text, caret);
        var line = text[start..LineText.End(text, caret)];

        int caretInLine = caret - start;

        // Con "→ ☐ x" el retroceso quita lo que tiene justo delante: la casilla si el cursor está tras ella, la
        // flecha si está entre la flecha y la casilla.
        int glyph = TaskLines.GlyphIndex(line);
        if (glyph >= 0 && (caretInLine == glyph + 1 || caretInLine == glyph + 2))
            return (text.Remove(start + glyph, 2), start + glyph);

        glyph = BulletLines.GlyphIndex(line);
        if (glyph >= 0 && (caretInLine == glyph + 1 || caretInLine == glyph + 2))
            return (text.Remove(start + glyph, 2), start + glyph);

        return null;
    }

    /// <summary>
    /// Pasting a copied task («☐ milk») into a line that already has its box («☐ |») used to leave «☐ ☐ milk». When the caret
    /// is past the line's own box (or arrow) and the pasted text's first line starts with one, that first line loses its prefix
    /// (indent and list marker included): the target line's prefix, ticked or not, is the one that stays. Later lines are kept
    /// as they are, so pasting several tasks into an empty task still gives several tasks.
    /// </summary>
    public static string AdaptPaste(string text, int caret, string pasted)
    {
        if (caret < 0 || caret > text.Length || pasted.Length == 0) return pasted;

        int start = LineText.Start(text, caret);
        var line = text[start..LineText.End(text, caret)];
        int caretInLine = caret - start;

        int firstEnd = pasted.IndexOfAny(['\r', '\n']);
        var first = firstEnd < 0 ? pasted : pasted[..firstEnd];

        int glyph = TaskLines.GlyphIndex(line);
        if (glyph >= 0)
        {
            if (caretInLine < glyph + TaskLines.PrefixLength(line, glyph)) return pasted;
            int copied = TaskLines.GlyphIndex(first);
            return copied < 0 ? pasted : pasted[(copied + TaskLines.PrefixLength(first, copied))..];
        }

        glyph = BulletLines.GlyphIndex(line);
        if (glyph >= 0 && caretInLine >= glyph + BulletLines.PrefixLength(line, glyph))
        {
            int copied = BulletLines.GlyphIndex(first);
            if (copied >= 0) return pasted[(copied + BulletLines.PrefixLength(first, copied))..];
        }

        return pasted;
    }

    /// <summary>Cuántos espacios o tabuladores hay al principio de <paramref name="line"/>.</summary>
    internal static int IndentLength(string line)
    {
        int i = 0;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
        return i;
    }

    /// <summary>Mete un espacio detrás del glifo que está en <paramref name="glyphAt"/> (posición en el
    /// texto completo), moviendo el cursor con el texto si estaba detrás.</summary>
    internal static (string Text, int Caret) InsertSpaceAfterGlyph(string text, int caret, int glyphAt) =>
        (text.Insert(glyphAt + 1, " "), caret > glyphAt ? caret + 1 : caret);
}
