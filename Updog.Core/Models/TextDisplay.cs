using System.Text;

namespace Updog.Core.Models;

/// <summary>Pure helpers for presenting text.</summary>
public static class TextDisplay
{
    private const int ZeroWidthJoiner = 0x200D;

    /// <summary>"1 transaction", "3 transactions": the noun in the plural unless the count is exactly one.</summary>
    public static string Count(int count, string singular) => count == 1 ? $"1 {singular}" : $"{count} {singular}s";

    /// <summary>Splits a leading emoji (including ZWJ sequences, skin tones, variation selectors, tags and flags) from
    /// the text, e.g. "💵 Bills" → ("💵", "Bills"). Returns a null emoji when the text does not start with one, or when
    /// it is only an emoji.</summary>
    public static (string? Emoji, string Text) SplitLeadingEmoji(string? text)
    {
        var value = (text ?? "").Trim();
        var runes = new List<(Rune Rune, int Offset)>();
        var offset = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            runes.Add((rune, offset));
            offset += rune.Utf16SequenceLength;
        }

        var end = 0;
        var index = 0;
        while (index < runes.Count && IsPictographic(runes[index].Rune))
        {
            var isFlagHalf = IsRegionalIndicator(runes[index].Rune);
            index++;
            if (isFlagHalf && index < runes.Count && IsRegionalIndicator(runes[index].Rune))
                index++;
            while (index < runes.Count && IsEmojiModifier(runes[index].Rune))
                index++;

            end = index < runes.Count ? runes[index].Offset : value.Length;

            // A zero-width joiner continues the sequence only when another emoji follows it.
            if (index + 1 < runes.Count && runes[index].Rune.Value == ZeroWidthJoiner && IsPictographic(runes[index + 1].Rune))
                index++;
            else
                break;
        }

        if (end == 0 || end == value.Length)
            return (null, value);

        return (value[..end], value[end..].Trim());
    }

    private static bool IsPictographic(Rune rune) => rune.Value switch
    {
        >= 0x1F000 and <= 0x1FAFF => true,
        >= 0x2300 and <= 0x23FF => true,
        >= 0x2600 and <= 0x27BF => true,
        0x2B05 or 0x2B06 or 0x2B07 or 0x2B1B or 0x2B1C or 0x2B50 or 0x2B55 => true,
        0x25AA or 0x25AB or 0x25B6 or 0x25C0 or >= 0x25FB and <= 0x25FE => true,
        0x3030 or 0x303D or 0x3297 or 0x3299 => true,
        _ => false,
    };

    private static bool IsRegionalIndicator(Rune rune) => rune.Value is >= 0x1F1E6 and <= 0x1F1FF;

    /// <summary>Variation selectors, keycap, skin-tone modifiers and tag characters that extend an emoji.</summary>
    private static bool IsEmojiModifier(Rune rune) => rune.Value switch
    {
        0xFE0E or 0xFE0F or 0x20E3 => true,
        >= 0x1F3FB and <= 0x1F3FF => true,
        >= 0xE0020 and <= 0xE007F => true,
        _ => false,
    };
}
