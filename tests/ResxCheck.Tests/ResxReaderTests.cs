using ResxCheck.Resx;
using ResxCheck.Tests.Support;

namespace ResxCheck.Tests;

public class ResxReaderTests
{
    [Fact]
    public void Reads_string_entries_with_the_position_of_data_and_value()
    {
        var path = Path.Combine(Repo.ReceiptApp, "Resources", "Strings.ro.resx");

        var result = ResxReader.Read(path);

        Assert.Null(result.Error);
        var receipt = Assert.Single(result.Document!.Entries, e => e.Name == "Receipt");
        Assert.Equal("Ați plătit către {1}.", receipt.Value);
        Assert.Equal(EntryKind.String, receipt.Kind);
        Assert.Equal((18, 3), (receipt.Line, receipt.Column));
        Assert.Equal((19, 5), (receipt.ValueLine, receipt.ValueColumn));
    }

    [Theory]
    [InlineData(null, null, "String")]
    [InlineData("System.String, mscorlib", null, "String")]
    [InlineData("System.String", null, "String")]
    [InlineData("System.Resources.ResXFileRef, System.Windows.Forms", null, "FileReference")]
    [InlineData("System.Drawing.Bitmap, System.Drawing", "application/x-microsoft.net.object.bytearray.base64", "Typed")]
    [InlineData("System.Int32, mscorlib", null, "Typed")]
    [InlineData(null, "application/x-microsoft.net.object.binary.base64", "Typed")]
    public void Classifies_entries_by_type_and_mimetype(string? type, string? mimeType, string expected)
    {
        Assert.Equal(expected, ResxReader.Classify(type, mimeType).ToString());
    }

    [Fact]
    public void Reports_the_parser_location_for_malformed_xml()
    {
        using var workspace = new Workspace();
        workspace.Raw("Strings.resx", "<?xml version=\"1.0\"?>\n<root>\n  <data name=\"A\">\n    <value>x</valu>\n  </data>\n</root>\n");

        var result = ResxReader.Read(Path.Combine(workspace.Resources, "Strings.resx"));

        Assert.Null(result.Document);
        Assert.Equal(Rules.MalformedXml, result.Error!.Rule);
        Assert.Equal(4, result.Error.Line);
        Assert.NotNull(result.Error.Column);
        Assert.Contains("valu", result.Error.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Refuses_a_document_type_definition()
    {
        using var workspace = new Workspace();
        workspace.Raw("Strings.resx", "<?xml version=\"1.0\"?>\n<!DOCTYPE root [<!ENTITY e \"x\">]>\n<root><data name=\"A\"><value>&e;</value></data></root>\n");

        var result = ResxReader.Read(Path.Combine(workspace.Resources, "Strings.resx"));

        Assert.Equal(Rules.MalformedXml, result.Error!.Rule);
        Assert.Contains("DTD is prohibited", result.Error.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_xml_that_is_not_a_resx_file()
    {
        using var workspace = new Workspace();
        workspace.Raw("Strings.resx", "<?xml version=\"1.0\"?>\n<resources>\n  <string name=\"A\">x</string>\n</resources>\n");

        var result = ResxReader.Read(Path.Combine(workspace.Resources, "Strings.resx"));

        Assert.Equal(Rules.NotResx, result.Error!.Rule);
        Assert.Equal((2, 1), (result.Error.Line, result.Error.Column));
    }
}
