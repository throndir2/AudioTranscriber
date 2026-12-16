using SceneQuill.App.Templates;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace SceneQuill.App.Tests;

public class ReferenceLibraryTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory();

    [Fact]
    public async Task PdfMarkdownUsesOriginalPageNumbersAndSearchOffsets()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(400, 400).AddText("Start", 12, new PdfPoint(20, 360), font);
        builder.AddPage(400, 400);
        builder.AddPage(400, 400).AddText("Orchard", 12, new PdfPoint(20, 360), font);
        var path = Path.Combine(folder.FullName, "map.PDF");
        File.WriteAllBytes(path, builder.Build());
        var library = new ReferenceLibrary(folder.FullName, [path]);
        var markdown = ReferenceLibrary.Extract(path);
        Assert.Equal("#### Page 1\n\nStart\n\n#### Page 3\n\nOrchard\n\n", markdown);
        Assert.Contains(markdown.Trim(), library.PinnedText(60000));
        var offset = markdown.IndexOf("Orchard", StringComparison.Ordinal);
        var match = await library.InvokeAsync("search_files", """{"query":"orchard"}""", default);
        Assert.Contains($"map.PDF p.3 @{offset}: Orchard", match);
        var read = await library.InvokeAsync("read_file", $$"""{"path":"map.PDF","offset":{{offset}}}""", default);
        Assert.EndsWith("\nOrchard\n\n", read);
    }

    [Fact]
    public void EmptyPdfReportsMissingTextAndKeepsOtherReferences()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(400, 400);
        var pdf = Path.Combine(folder.FullName, "empty.pdf");
        File.WriteAllBytes(pdf, builder.Build());
        var notes = Path.Combine(folder.FullName, "notes.md");
        File.WriteAllText(notes, "# Notes");
        var result = new ReferenceLibrary(null, [pdf, notes]).PinnedText(60000);
        Assert.Contains("No readable PDF text", result);
        Assert.Contains("# Notes", result);
    }

    public void Dispose() => folder.Delete(true);
}
