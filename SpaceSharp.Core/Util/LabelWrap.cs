namespace SpaceSharp.Util;

/// <summary>Breaks a name over a few lines so it can be shown whole in a narrow box.</summary>
public static class LabelWrap
{
    /// <summary>The fewest characters a line may hold; a name that would need shorter lines is not broken at all.</summary>
    public const int MinLineLength = 3;

    /// <summary>Breaks a text into lines that each fit.</summary>
    /// <param name="text">The text, such as a file name.</param>
    /// <param name="maxLines">The most lines there is room for.</param>
    /// <param name="fits">Says whether one line fits; a shorter line must fit whenever a longer one does.</param>
    /// <param name="guess">About how many characters fit on a line, to start the search near the answer; 0 when unknown.</param>
    /// <returns>The lines, the whole text and nothing but it; null when it does not fit in <paramref name="maxLines"/> lines of at least
    /// <see cref="MinLineLength"/> characters. A line ends at a space, a hyphen, an underscore, before a period or where a capital
    /// starts a word when one of those falls in its second half, and anywhere otherwise.</returns>
    public static string[]? Split(string text, int maxLines, Func<string, bool> fits, int guess = 0)
    {
        if (maxLines < 1 || text.Length == 0)
        {
            return null;
        }

        var lines = new List<string>(maxLines);
        int start = 0;
        while (start < text.Length)
        {
            string rest = text[start..];
            if (fits(rest))
            {
                lines.Add(rest);
                return lines.ToArray();
            }
            if (lines.Count == maxLines - 1)
            {
                return null;
            }

            int length = LongestFit(text, start, fits, guess);
            // Never leave a stub of one or two characters for the next line.
            int left = text.Length - start - length;
            if (left < MinLineLength)
            {
                length -= MinLineLength - left;
            }
            if (length < MinLineLength)
            {
                return null;
            }
            length = BreakNear(text, start, length);
            lines.Add(text.Substring(start, length).TrimEnd());
            start += length;
            while (start < text.Length && text[start] == ' ')
            {
                start++;
            }
        }
        return lines.Count > 0 ? lines.ToArray() : null;
    }

    /// <summary>The most characters from a position that fit on one line, fewer than all that are left.</summary>
    private static int LongestFit(string text, int start, Func<string, bool> fits, int guess)
    {
        int most = text.Length - start - 1;
        int length = Math.Clamp(guess > 0 ? guess : (most + 1) / 2, 1, most);
        if (fits(text.Substring(start, length)))
        {
            while (length < most && fits(text.Substring(start, length + 1)))
            {
                length++;
            }
            return length;
        }
        while (length > 0 && !fits(text.Substring(start, length)))
        {
            length--;
        }
        return length;
    }

    /// <summary>Moves a line's end back to the nearest natural break in its second half, if there is one.</summary>
    private static int BreakNear(string text, int start, int length)
    {
        int shortest = Math.Max(MinLineLength, (length + 1) / 2);
        for (int candidate = length; candidate >= shortest; candidate--)
        {
            char last = text[start + candidate - 1];
            char next = text[start + candidate];
            bool afterSeparator = last is ' ' or '-' or '_';
            bool beforeBreak = next is ' ' or '.';
            bool newWord = char.IsLower(last) && char.IsUpper(next);
            if (afterSeparator || beforeBreak || newWord)
            {
                return candidate;
            }
        }
        return length;
    }
}
