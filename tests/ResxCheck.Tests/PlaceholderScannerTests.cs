using System.Text;
using ResxCheck.Formats;

namespace ResxCheck.Tests;

public class PlaceholderScannerTests
{
    public static TheoryData<string, int[]> ValidFormats => new()
    {
        { "Paid {0:C2} to {1}.", [0, 1] },
        { "Получатель {1}: оплачено {0:C2}.", [0, 1] },
        { "No placeholders here.", [] },
        { "", [] },
        { "{0}{0}{0}", [0] },
        { "{1}, {1} and {1}", [1] },
        { "{{0}}", [] },
        { "{{{0}}}", [0] },
        { "}}{0}{{", [0] },
        { "{{literal}} and {2}", [2] },
        { "{0,8:N2}", [0] },
        { "{0,-8}|{1,10}", [0, 1] },
        { "{0 , -8 :N2}", [0] },
        { "{0 }", [0] },
        { "{0:}", [0] },
        { "{2:yyyy-MM-dd HH:mm}", [2] },
        { "{0:#,##0.00;(#,##0.00);zero}", [0] },
        { "{10} of {2}", [2, 10] },
        { "{999999}", [999999] },
    };

    [Theory]
    [MemberData(nameof(ValidFormats))]
    public void Collects_the_indices_the_runtime_parser_accepts(string format, int[] expected)
    {
        var inspection = FormatInspector.Inspect(format);

        Assert.True(inspection.IsValid, inspection.ParserMessage);
        Assert.Equal(expected, inspection.Indices);
    }

    [Theory]
    [MemberData(nameof(ValidFormats))]
    public void Agrees_with_CompositeFormat_on_the_argument_count(string format, int[] expected)
    {
        var parsed = CompositeFormat.Parse(format);

        Assert.Equal(expected.Length == 0 ? 0 : expected.Max() + 1, parsed.MinimumArgumentCount);
        Assert.Equal(expected, PlaceholderScanner.Scan(format));
    }

    [Theory]
    [MemberData(nameof(ValidFormats))]
    public void Agrees_with_string_Format_on_which_arguments_are_shown(string format, int[] expected)
    {
        if (expected.Contains(999999))
        {
            return; // a million marker arguments would only slow the test down
        }

        Assert.Equal(expected, ShownByStringFormat(format));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("}")]
    [InlineData("{0")]
    [InlineData("Paid {0:C2 to {1}.")]
    [InlineData("{a}")]
    [InlineData("{ 0}")]
    [InlineData("{-1}")]
    [InlineData("{0,}")]
    [InlineData("{0:{x}}")]
    [InlineData("Type {name} here.")]
    public void Rejects_what_the_runtime_parser_rejects(string format)
    {
        var inspection = FormatInspector.Inspect(format);

        Assert.False(inspection.IsValid);
        Assert.Empty(inspection.Indices);
        Assert.False(string.IsNullOrWhiteSpace(inspection.ParserMessage));
        Assert.Throws<FormatException>(() => string.Format(format, new object[20]));
    }

    [Theory]
    [InlineData("{1000000}")]
    [InlineData("{2147483647}")]
    [InlineData("{9999999999}")]
    public void Treats_indices_above_the_limit_as_typos(string format)
    {
        CompositeFormat.Parse(format); // the runtime parser accepts these

        var inspection = FormatInspector.Inspect(format);

        Assert.False(inspection.IsValid);
        Assert.Contains("999999", inspection.ParserMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_to_scan_a_string_the_parser_did_not_accept()
    {
        Assert.Throws<ArgumentException>(() => PlaceholderScanner.Scan("{name}"));
    }

    /// <summary>
    /// 2,000 generated format strings (fixed seed) mixing text, escaped braces, repeated and reordered
    /// items, alignments and format components. For each one the scanner must agree with the runtime
    /// parser's argument count and with which arguments string.Format actually prints.
    /// </summary>
    [Fact]
    public void Agrees_with_the_runtime_on_generated_format_strings()
    {
        var random = new Random(20261127);
        for (var n = 0; n < 2000; n++)
        {
            var (format, expected) = Generate(random);

            var inspection = FormatInspector.Inspect(format);

            Assert.True(inspection.IsValid, $"{format}: {inspection.ParserMessage}");
            Assert.Equal(expected, inspection.Indices);
            Assert.Equal(expected.Count == 0 ? 0 : expected.Max + 1, CompositeFormat.Parse(format).MinimumArgumentCount);
            Assert.Equal(expected, ShownByStringFormat(format));
        }
    }

    // Formats with one distinct marker per argument and reports which markers appear in the output.
    private static int[] ShownByStringFormat(string format)
    {
        var count = CompositeFormat.Parse(format).MinimumArgumentCount;
        var args = Enumerable.Range(0, count).Select(i => (object)$"\u0001{i}\u0002").ToArray();
        var output = string.Format(format, args);
        return [.. Enumerable.Range(0, count).Where(i => output.Contains($"\u0001{i}\u0002", StringComparison.Ordinal))];
    }

    private static (string Format, SortedSet<int> Indices) Generate(Random random)
    {
        const string text = "abc xyz,:;-#.0 ăîșțâ жюя";
        var builder = new StringBuilder();
        var indices = new SortedSet<int>();
        var parts = random.Next(0, 8);
        for (var p = 0; p < parts; p++)
        {
            switch (random.Next(5))
            {
                case 0:
                    builder.Append(text, random.Next(text.Length), 1);
                    break;
                case 1:
                    builder.Append(random.Next(2) == 0 ? "{{" : "}}");
                    break;
                default:
                    var index = random.Next(0, 6);
                    indices.Add(index);
                    builder.Append('{').Append(index);
                    if (random.Next(3) == 0)
                    {
                        builder.Append(' ', random.Next(0, 2));
                    }

                    if (random.Next(3) == 0)
                    {
                        builder.Append(',').Append(' ', random.Next(0, 2)).Append(random.Next(-12, 13)).Append(' ', random.Next(0, 2));
                    }

                    if (random.Next(3) == 0)
                    {
                        string[] formats = ["", "N2", "C2", "D4", "yyyy-MM-dd", "#,##0.00;(#,##0.00)", "x", "  P1 "];
                        builder.Append(':').Append(formats[random.Next(formats.Length)]);
                    }

                    builder.Append('}');
                    break;
            }
        }

        return (builder.ToString(), indices);
    }
}
