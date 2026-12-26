using GeneralPack.Core.Backends.Nsis;
using Xunit;

namespace GeneralPack.Tests;

public class MakensisOutputParserTests
{
    [Fact]
    public void Parses_file_compressed_line()
    {
        var e = MakensisOutputParser.ParseLine("File: \"f00.dat\" [compress] 3145728 bytes");
        Assert.NotNull(e);
        Assert.Equal(MakensisEventKind.FileCompressed, e.Kind);
        Assert.Equal("f00.dat", e.File);
        Assert.Equal(3145728, e.Bytes);
    }

    [Fact]
    public void Parses_file_compressed_line_with_oname_and_ratio()
    {
        var e = MakensisOutputParser.ParseLine("File: \"/oname=Avalonia.Controls.dll\"->\"Avalonia.Controls.dll\" [compress] 401795/1406976 bytes");
        Assert.NotNull(e);
        Assert.Equal(MakensisEventKind.FileCompressed, e.Kind);
        Assert.Equal("Avalonia.Controls.dll", e.File);
        Assert.Equal(401795, e.Bytes);
    }

    [Fact]
    public void Parses_output_line()
    {
        var e = MakensisOutputParser.ParseLine("Output: \"D:\\x\\MyApp-Setup.exe\"");
        Assert.NotNull(e);
        Assert.Equal(MakensisEventKind.OutputWritten, e.Kind);
        Assert.Equal(@"D:\x\MyApp-Setup.exe", e.OutputPath);
    }

    [Fact]
    public void Parses_script_error_with_line()
    {
        var e = MakensisOutputParser.ParseLine("Error in script \"sample-fail.nsi\" on line 10 -- aborting creation process");
        Assert.NotNull(e);
        Assert.Equal(MakensisEventKind.Error, e.Kind);
        Assert.Equal(10, e.Line);
        Assert.Contains("aborting", e.Text);
    }

    [Fact]
    public void Parses_total_size_stats()
    {
        var e = MakensisOutputParser.ParseLine("Total size:                 85062938 / 83928946 bytes (101.3%)");
        Assert.NotNull(e);
        Assert.Equal(MakensisEventKind.Stats, e.Kind);
        Assert.Equal(85062938, e.TotalSize);
        Assert.Equal(83928946, e.UncompressedSize);
    }

    [Theory]
    [InlineData("Warning: something odd", MakensisEventKind.Warning, "something odd")]
    [InlineData("Error: no files found.", MakensisEventKind.Error, "no files found.")]
    [InlineData(" + AdvSplash::show", MakensisEventKind.Log, " + AdvSplash::show")]
    [InlineData("Using lzma (compress whole) compression.", MakensisEventKind.Log, "Using lzma (compress whole) compression.")]
    public void Parses_misc_lines(string line, MakensisEventKind kind, string text)
    {
        var e = MakensisOutputParser.ParseLine(line);
        Assert.NotNull(e);
        Assert.Equal(kind, e.Kind);
        Assert.Equal(text, e.Text);
    }

    [Fact]
    public void Blank_line_returns_null()
    {
        Assert.Null(MakensisOutputParser.ParseLine(""));
        Assert.Null(MakensisOutputParser.ParseLine("   "));
    }
}
