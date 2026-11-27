using System.Text;

namespace ResxCheck.Formats;

internal sealed record FormatInspection(bool IsValid, IReadOnlyList<int> Indices, string? ParserMessage);

internal static class FormatInspector
{
    /// <summary>Largest argument index accepted. Anything above it is treated as a typo.</summary>
    public const int MaxIndex = 999_999;

    /// <summary>
    /// Validates <paramref name="text"/> with the runtime's own composite-format parser and,
    /// only when it is valid, collects the argument indices it references.
    /// </summary>
    public static FormatInspection Inspect(string text)
    {
        try
        {
            CompositeFormat.Parse(text);
        }
        catch (FormatException ex)
        {
            return new FormatInspection(false, [], ex.Message);
        }

        var indices = PlaceholderScanner.Scan(text);
        if (indices.Count > 0 && indices[^1] > MaxIndex)
        {
            // CompositeFormat.Parse accepts any run of digits (and wraps past int.MaxValue),
            // but no caller passes a million arguments.
            return new FormatInspection(false, [], $"Argument index {indices[^1]} is above {MaxIndex}; resx-check treats it as a typo.");
        }

        return new FormatInspection(true, indices, null);
    }
}

/// <summary>
/// Collects the distinct argument indices of a composite format string that
/// <see cref="CompositeFormat.Parse"/> has already accepted. It follows the runtime's grammar:
/// <c>{{</c> and <c>}}</c> are literal braces, a format item is
/// <c>{index[ ][,alignment][:format]}</c>, and the format component cannot contain braces,
/// so the first <c>}</c> after the index closes the item.
/// </summary>
internal static class PlaceholderScanner
{
    public static IReadOnlyList<int> Scan(string format)
    {
        var indices = new SortedSet<int>();
        var i = 0;
        while (i < format.Length)
        {
            var c = format[i];
            if (c == '{')
            {
                if (i + 1 < format.Length && format[i + 1] == '{')
                {
                    i += 2;
                    continue;
                }

                var start = i + 1;
                var end = start;
                long index = 0;
                while (end < format.Length && char.IsAsciiDigit(format[end]))
                {
                    index = Math.Min(int.MaxValue, (index * 10) + (format[end] - '0'));
                    end++;
                }

                var close = format.IndexOf('}', end);
                if (end == start || close < 0)
                {
                    throw new ArgumentException("Scan only strings that CompositeFormat.Parse accepted.", nameof(format));
                }

                indices.Add((int)index);
                i = close + 1;
                continue;
            }

            // Outside a format item, a '}' in a valid string is always the first half of "}}".
            i += c == '}' ? 2 : 1;
        }

        return [.. indices];
    }
}
