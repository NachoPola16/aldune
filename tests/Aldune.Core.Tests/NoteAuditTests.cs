using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

public class NoteAuditTests
{
    [Theory]
    [InlineData("- milk", "\u2192 milk\r\n\u2192 ")]
    [InlineData("  - milk", "  \u2192 milk\r\n  \u2192 ")]
    public void Enter_after_a_dash_item_makes_it_an_arrow_list(string typed, string expected)
    {
        var result = BulletLines.EnterContinuation(typed, typed.Length);

        Assert.Equal(expected, result?.Text);
        Assert.Equal(expected.Length, result?.Caret);
    }

    [Theory]
    [InlineData("- ", 2)]          // nothing written yet
    [InlineData("-5 degrees", 10)] // not a list
    [InlineData("- milk", 3)]      // Enter in the middle of the line just splits it
    [InlineData("- [ ] milk", 10)] // Markdown checkbox
    [InlineData("- - -", 5)]       // rule
    [InlineData("```\n- key: 1", 12)] // code block
    public void Other_dashes_are_left_alone(string text, int caret)
    {
        Assert.Null(BulletLines.EnterContinuation(text, caret));
    }


    [Fact]
    public void A_linked_file_keeps_its_dashes() =>
        Assert.Null(BulletLines.EnterContinuation("- milk", 6, convertDash: false));

    [Fact]
    public void Enter_after_a_dash_item_in_the_middle_of_a_note_only_changes_that_line()
    {
        var result = BulletLines.EnterContinuation("a\r\n- milk\r\nb", 9);

        Assert.Equal(("a\r\n\u2192 milk\r\n\u2192 \r\nb", 13), result);
    }
}
