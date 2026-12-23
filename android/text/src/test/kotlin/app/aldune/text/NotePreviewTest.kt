package app.aldune.text

import org.junit.jupiter.api.Test
import org.junit.jupiter.api.Assertions.assertEquals

class NotePreviewTest {
    private fun shown(text: String, markdown: Boolean = true) = NotePreview.display(text, "New note", markdown).let { it.title to it.preview }

    @Test fun `plain removes the marks of each kind`() {
        val cases = listOf(
            "# Heading" to "Heading",
            "### Three" to "Three",
            "**bold** and *italic*" to "bold and italic",
            "__bold__ and _italic_" to "bold and italic",
            "***both***" to "both",
            "~~struck~~" to "struck",
            "`code` here" to "code here",
            "[link](https://example.com)" to "link",
            "![picture](https://example.com/a.png)" to "picture",
            "- one" to "one",
            "* two" to "two",
            "+ three" to "three",
            "  - nested" to "nested",
            "1. first" to "1. first",
            "> quote" to "quote",
            ">> deeper" to "deeper",
            "> - quoted item" to "quoted item",
            "| a | b |" to "a b",
            "|---|:--:|" to "",
            "---" to "",
            "***" to "",
            "```kotlin" to "",
            "\\*not italic\\*" to "*not italic*",
        )
        for ((input, expected) in cases) assertEquals(expected, NotePreview.plain(input), input)
    }

    @Test fun `plain leaves what is not markdown`() {
        for (text in listOf("#hashtag", "2 * 3 * 4", "snake_case_name", "a - b", "-5 degrees", "price > 10", "a | b", "[not a link]", "☐ task")) {
            assertEquals(text, NotePreview.plain(text), text)
        }
    }

    @Test fun `code inside a fence keeps its characters`() {
        assertEquals("\n- x **y**\n", NotePreview.plain("```\n- x **y**\n```"))
    }

    @Test fun `a titled note shows its title and the rest as preview`() {
        assertEquals("Shopping" to "milk bread", shown("# Shopping\n- **milk**\n- bread"))
    }

    @Test fun `without a title the first line of the body takes its place`() {
        assertEquals("milk" to "bread eggs", shown("\n\n☐ milk\n☐ bread\neggs"))
        assertEquals("only line" to "", shown("\nonly line"))
    }

    @Test fun `an empty or blank note keeps the placeholder`() {
        assertEquals("New note" to "", shown(""))
        assertEquals("New note" to "", shown("\n   \n\t"))
        assertEquals("New note" to "", shown("\n---\n☐ "))
    }

    @Test fun `with markdown off the marks stay as typed`() {
        assertEquals("**a**" to "- b", shown("**a**\n- b", markdown = false))
        assertEquals("Heading" to "", shown("# Heading", markdown = false))
    }

    @Test fun `a huge note only reads its start`() {
        val (title, preview) = shown("t\n" + "word ".repeat(100_000))
        assertEquals("t", title)
        assertEquals(true, preview.length <= NotePreview.READ_LIMIT)
    }
}
