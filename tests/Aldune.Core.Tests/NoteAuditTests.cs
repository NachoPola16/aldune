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
    public void Other_dashes_are_left_alone(string text, int caret)
    {
        Assert.Null(BulletLines.EnterContinuation(text, caret));
    }
}
