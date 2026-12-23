package app.aldune.domain.importing

import app.aldune.domain.NoteState
import app.aldune.domain.NotesExport
import app.aldune.text.MarkdownImport
import app.aldune.text.TextDecoding
import java.io.IOException
import java.time.Instant
import java.util.zip.ZipException
import java.util.zip.ZipInputStream

/**
 * Markdown / text files picked one by one: each file is a note. Windows reads a folder and filters by extension; here the user picked every file
 * on purpose (the system picker cannot offer a folder with the same guarantees), so the extension is not required and what decides is the content:
 * the same strict decoding as linked files refuses a binary or an ANSI file instead of importing garbage. A file without a "# heading" is titled
 * with its name.
 *
 * A .zip is read too, so the file of «Export all notes» comes back (also any zip of Markdown files). Nothing is extracted to disk: entry names
 * are only labels and every entry is read with a size cap.
 */
object TextFilesSource : ImportSource {
    // Every accepted note stays in memory until the import ends, so a phone needs a far lower ceiling than the shared one:
    // a small, very compressible .zip would otherwise run it out of memory.
    private const val MAX_TEXT_BYTES = 48L * 1024 * 1024

    private val extensions = listOf(".md", ".markdown", ".txt")

    private class State {
        val builder = ImportPreviewBuilder()
        var total = 0L
        var entries = 0
    }

    override fun read(inputs: List<ImportInput>): ImportPreview {
        if (inputs.isEmpty()) return ImportPreview.failed(ImportFailure.NOT_FOUND)
        val s = State()
        // The picker returns the files in no particular order.
        for (input in inputs.sortedBy { it.name.lowercase() }) {
            if (s.builder.exhausted) break
            val name = input.name
            if (name.endsWith(".zip", ignoreCase = true)) {
                try {
                    readZip(input, s)
                } catch (_: IOException) {
                    s.builder.lastFailure = ImportFailure.UNREADABLE
                }
                continue
            }
            if (input.size > TextDecoding.MAX_BYTES) { s.builder.skip(name, ImportSkipReason.TOO_LARGE); continue }
            s.total += maxOf(input.size, 0)
            if (s.total > MAX_TEXT_BYTES) { s.builder.skip(name, ImportSkipReason.LIMIT_REACHED); break }

            val bytes = try {
                input.open().use { it.readBounded(TextDecoding.MAX_BYTES) }
            } catch (_: IOException) {
                s.builder.skip(name, ImportSkipReason.UNREADABLE); continue
            }
            // The picker only knows the modification time, so it is also the creation date (Windows uses the older of the two).
            val modified = input.lastModified?.takeIf { it > 0 }?.let { Instant.ofEpochMilli(it) }
            add(name, name, bytes, modified, NoteState.ACTIVE, s.builder)
        }
        return s.builder.build()
    }

    private fun readZip(input: ImportInput, s: State) {
        if (input.size > ImportLimits.MAX_ZIP_BYTES) { s.builder.lastFailure = ImportFailure.TOO_LARGE; return }
        var seen = 0
        try {
            ZipInputStream(input.open().buffered()).use { zip ->
                while (!s.builder.exhausted) {
                    val entry = zip.nextEntry ?: break
                    if (++seen > ImportLimits.MAX_FILES * 5) break
                    val path = entry.name
                    if (entry.isDirectory || path == NotesExport.OMITTED_FILE || extensions.none { path.endsWith(it, ignoreCase = true) }) continue
                    if (++s.entries > ImportLimits.MAX_FILES) { s.builder.skip(path, ImportSkipReason.LIMIT_REACHED); break }
                    // The declared size can lie, so the real read is bounded.
                    val bytes = zip.readBounded(TextDecoding.MAX_BYTES)
                    s.total += bytes?.size ?: TextDecoding.MAX_BYTES
                    if (s.total > MAX_TEXT_BYTES) { s.builder.skip(path, ImportSkipReason.LIMIT_REACHED); break }
                    val state = if (path.startsWith(NotesExport.ARCHIVED_DIR)) NoteState.ARCHIVED else NoteState.ACTIVE
                    // No date: the time of an entry says when the zip was written, and without one a note already here is recognised by its text.
                    add(path, path.substringAfterLast('/'), bytes, null, state, s.builder, fromZip = true)
                }
            }
        } catch (e: ZipException) {
            throw IOException(e)
        }
        // A file that is not a zip has no entries at all: ZipInputStream does not complain, it just finds nothing.
        if (seen == 0) s.builder.lastFailure = ImportFailure.UNREADABLE
    }

    private fun add(
        label: String, fileName: String, bytes: ByteArray?, date: Instant?, state: NoteState, builder: ImportPreviewBuilder, fromZip: Boolean = false,
    ) {
        if (bytes == null) { builder.skip(label, ImportSkipReason.TOO_LARGE); return }
        val decoded = TextDecoding.decode(bytes)
        if (decoded == null) { builder.skip(label, ImportSkipReason.NOT_TEXT); return }
        if (decoded.text.isBlank()) { builder.skip(label, ImportSkipReason.EMPTY); return }

        val markdown = decoded.text.trimStart()
        var text = MarkdownImport.toNoteText(markdown).trimEnd()
        if (!markdown.startsWith("# ")) text = fileName.substringBeforeLast('.') + "\n" + text
        // The export writes a blank line under the heading; it was not in the note.
        else if (fromZip) text = text.replaceFirst("\n\n", "\n")
        if (text.length > ImportLimits.MAX_NOTE_CHARS) { builder.skip(label, ImportSkipReason.TOO_LARGE); return }

        builder.add(ImportedNote(text, null, emptyList(), state, false, date, date))
    }
}
