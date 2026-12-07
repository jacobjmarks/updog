using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class EmojiShortcodesTests
{
    [Theory]
    [InlineData(":ice_cube:", "\U0001F9CA")]
    [InlineData(":shopping_trolley:", "\U0001F6D2")]
    [InlineData("rotating_light", "\U0001F6A8")]
    [InlineData(":Money_Mouth_Face:", "\U0001F911")]
    public void Resolve_KnownShortName_ReturnsEmoji(string code, string expected) =>
        Assert.Equal(expected, EmojiShortcodes.Resolve(code));

    [Fact]
    public void Resolve_KeepsVariationSelectorOfTextPresentationEmoji() =>
        Assert.Equal("\u2600\uFE0F", EmojiShortcodes.Resolve(":sunny:"));

    [Theory]
    [InlineData(":maybuy:")]
    [InlineData("::")]
    [InlineData("")]
    [InlineData(null)]
    public void Resolve_UnknownOrBlank_ReturnsNull(string? code) => Assert.Null(EmojiShortcodes.Resolve(code));
}
