using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

// The same cases as android/text NotePreviewTest.kt: the list of a phone and the one of a computer must read alike.
public class NotePreviewTests
{
    [Theory]
    [InlineData("# Heading", "Heading")]
    [InlineData("### Three", "Three")]
    [InlineData("**bold** and *italic*", "bold and italic")]
    [InlineData("__bold__ and _italic_", "bold and italic")]
    [InlineData("***both***", "both")]
    [InlineData("~~struck~~", "struck")]
    [InlineData("`code` here", "code here")]
    [InlineData("[link](https://example.com)", "link")]
    [InlineData("![picture](https://example.com/a.png)", "picture")]
    [InlineData("- one", "one")]
    [InlineData("* two", "two")]
    [InlineData("+ three", "three")]
    [InlineData("  - nested", "nested")]
    [InlineData("1. first", "1. first")]
    [InlineData("> quote", "quote")]
    [InlineData(">> deeper", "deeper")]
    [InlineData("> - quoted item", "quoted item")]
    [InlineData("| a | b |", "a b")]
    [InlineData("|---|:--:|", "")]
    [InlineData("---", "")]
    [InlineData("***", "")]
    [InlineData("```kotlin", "")]
    [InlineData(@"\*not italic\*", "*not italic*")]
    public void Plain_removes_the_marks_of_each_kind(string input, string expected) => Assert.Equal(expected, NotePreview.Plain(input));

    [Theory]
    [InlineData("#hashtag")]
    [InlineData("2 * 3 * 4")]
    [InlineData("snake_case_name")]
    [InlineData("a - b")]
    [InlineData("-5 degrees")]
    [InlineData("price > 10")]
    [InlineData("a | b")]
    [InlineData("[not a link]")]
    [InlineData("\u2610 task")]
    public void Plain_leaves_what_is_not_markdown(string text) => Assert.Equal(text, NotePreview.Plain(text));

    [Fact]
    public void Code_inside_a_fence_keeps_its_characters() => Assert.Equal("\n- x **y**\n", NotePreview.Plain("```\n- x **y**\n```"));

    [Fact]
    public void The_tab_preview_drops_the_marks_and_keeps_the_task_count()
    {
        Assert.Equal("0/1 \u00b7 milk bread", NotePreview.TabPreview("# Shopping\r\n\u2610 **milk**\r\n- bread", markdown: true));
    }

    [Fact]
    public void With_markdown_off_the_marks_stay_as_typed()
    {
        Assert.Equal("- **b**", NotePreview.TabPreview("a\n- **b**", markdown: false));
    }

    [Fact]
    public void A_huge_note_only_reads_its_start()
    {
        Assert.True(NotePreview.TabPreview("t\n" + string.Concat(Enumerable.Repeat("word ", 100_000)), markdown: true).Length <= NotePreview.ReadLimit);
    }


    [Theory]
    [InlineData("", "")]
    [InlineData("# Only a title", "")]
    [InlineData("\u2610 milk", "0/1")]     // a lone task line: the count with nothing after it
    [InlineData("t\r\n---\r\n", "")]    // a rule is not preview text
    public void The_tab_preview_of_a_note_with_nothing_to_show(string text, string expected) =>
        Assert.Equal(expected, NotePreview.TabPreview(text, markdown: true));
}
