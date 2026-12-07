using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class TextDisplayTests
{
    [Theory]
    [InlineData("💵 Bills", "💵", "Bills")]
    [InlineData("💵Bills", "💵", "Bills")]
    [InlineData("  🏖️ Holiday  ", "🏖️", "Holiday")]
    [InlineData("❤️ Love", "❤️", "Love")]
    [InlineData("👍🏽 Thumbs", "👍🏽", "Thumbs")]
    [InlineData("👨‍👩‍👧 Family", "👨‍👩‍👧", "Family")]
    [InlineData("🇦🇺 Australia", "🇦🇺", "Australia")]
    public void SplitLeadingEmoji_SplitsOneEmojiClusterFromTheName(string text, string emoji, string name)
    {
        Assert.Equal((emoji, name), TextDisplay.SplitLeadingEmoji(text));
    }

    [Theory]
    [InlineData("Bills")]
    [InlineData("2Up Savings")]
    [InlineData("© Bank")]
    [InlineData("Bills 💵")]
    public void SplitLeadingEmoji_NoLeadingEmoji_KeepsTheWholeText(string text)
    {
        Assert.Equal((null, text), TextDisplay.SplitLeadingEmoji(text));
    }

    [Fact]
    public void SplitLeadingEmoji_OnlyAnEmoji_KeepsItAsTheName()
    {
        Assert.Equal((null, "🏖️"), TextDisplay.SplitLeadingEmoji("🏖️"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SplitLeadingEmoji_NullOrBlank_ReturnsEmptyName(string? text)
    {
        Assert.Equal((null, ""), TextDisplay.SplitLeadingEmoji(text));
    }
}
