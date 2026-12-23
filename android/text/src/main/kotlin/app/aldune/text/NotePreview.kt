package app.aldune.text

/**
 * How a note is shown in the list and the widget: without Markdown marks and, when it has no title, with the first line of its body in
 * its place. Display only: nothing here is stored or synced, and [NoteTitleHelper] (the contract shared with Core) is not changed.
 */
object NotePreview {
    /** Only this much of a note is read: a row shows one line, and the list computes this for every note on every change. */
    const val READ_LIMIT = 1000

    class Display(val title: String, val preview: String)

    private val rule = Regex("""^\s*(?:-{3,}|\*{3,}|_{3,})\s*$""")
    private val tableSeparator = Regex("""^\s*\|?(?:\s*:?-{2,}:?\s*\|)+(?:\s*:?-{2,}:?\s*)?$""")
    private val quote = Regex("""^\s*(?:>[ \t]?)+(?=\S|$)""")
    private val bullet = Regex("""^\s*[-*+][ \t]+""")
    private val image = Regex("""!(?=\[[^\]]*]\()""")

    /** [text] without Markdown marks, with the same number of lines. Code inside a fence is left as it is. */
    fun plain(text: String): String {
        var fenced = false
        val lines = text.split('\n').map { raw ->
            var line = raw.removeSuffix("\r")
            if (line.startsWith("```")) {
                fenced = !fenced
                return@map line
            }
            if (fenced) return@map line
            if (rule.matches(line) || tableSeparator.matches(line)) return@map ""
            line = bullet.replaceFirst(quote.replaceFirst(line, ""), "")
            if (line.length > 1 && line.startsWith("|") && line.endsWith("|")) {
                line = line.trim('|').split('|').joinToString(" ") { it.trim() }.trim()
            }
            image.replace(line, "")
        }
        // The same scanner that styles the editor says which characters are marks, so list and editor always agree.
        val joined = lines.joinToString("\n")
        return buildString {
            for (span in MarkdownLive.parse(joined)) {
                if (span.style and MarkdownStyle.MARKER == 0) append(joined, span.start, span.end)
                // A fence line is all mark, but its line break has to stay.
            }
        }
    }

    fun display(text: String, placeholder: String, markdown: Boolean = true): Display {
        val head = if (text.length > READ_LIMIT) text.substring(0, READ_LIMIT) else text
        val shown = if (markdown) plain(head) else head
        val first = NoteTitleHelper.getTitle(shown, "")
        if (first.isNotEmpty()) return Display(first, NoteTitleHelper.getPreview(shown))

        val lines = shown.split('\n')
        for (index in 1 until lines.size) {
            // getPreview of a single following line: spaces collapsed and no checkbox.
            val line = NoteTitleHelper.getPreview("\n" + lines[index])
            if (line.isNotEmpty()) return Display(line, NoteTitleHelper.getPreview(lines.subList(index, lines.size).joinToString("\n")))
        }
        return Display(placeholder, "")
    }
}
