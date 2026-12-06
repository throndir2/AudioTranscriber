using System.Xml.Linq;
using Xunit;

namespace AudioTranscriber.App.Tests;

public sealed class EditableComboBoxTests
{
    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AudioTranscriber.slnx"))) directory = directory.Parent;
        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void EveryEditableComboInTheMainWindowSyncsItsSelection()
    {
        var xaml = XDocument.Load(Path.Combine(RepoRoot(), "src", "AudioTranscriber.App", "MainWindow.axaml"));
        XNamespace av = "https://github.com/avaloniaui";
        XNamespace local = "using:AudioTranscriber.App";
        var editable = xaml.Descendants(av + "ComboBox").Where(combo => (string?)combo.Attribute("IsEditable") == "True").ToList();
        Assert.NotEmpty(editable);
        Assert.All(editable, combo => Assert.Equal("True", (string?)combo.Attribute(local + "EditableComboBox.SyncSelection")));
    }

    [Fact]
    public void ThemeDefinesOpaquePopupMenuAndFlyoutBrushes()
    {
        var xaml = XDocument.Load(Path.Combine(RepoRoot(), "src", "AudioTranscriber.App", "Theme.axaml"));
        XNamespace av = "https://github.com/avaloniaui";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var brushes = xaml.Descendants(av + "SolidColorBrush")
            .Where(b => b.Attribute(x + "Key") is not null)
            .ToDictionary(b => b.Attribute(x + "Key")!.Value, b => b.Attribute("Color")?.Value ?? "");

        string[] requiredOpaqueKeys =
        [
            "MenuFlyoutPresenterBackground", "MenuFlyoutPresenterBorderBrush",
            "FlyoutPresenterBackground", "FlyoutBorderThemeBrush",
            "SystemControlTransientBackgroundBrush", "SystemControlTransientBorderBrush",
            "ComboBoxDropDownBackground", "ComboBoxDropDownBorderBrush",
            "ComboBoxBackgroundBorderBrushFocused", "ComboBoxBackgroundBorderBrushUnfocused",
            "AutoCompleteBoxSuggestionsListBackground", "AutoCompleteBoxSuggestionsListBorderBrush",
            "ToolTipBackground", "ToolTipBorderBrush"
        ];

        foreach (var key in requiredOpaqueKeys)
        {
            Assert.True(brushes.TryGetValue(key, out var color), $"Missing theme brush {key}.");
            Assert.StartsWith("#", color);
            Assert.True(color.Length == 7 || (color.Length == 9 && color.StartsWith("#FF", StringComparison.OrdinalIgnoreCase)),
                $"Brush {key} should be opaque, found '{color}'.");
        }

        var selectors = xaml.Descendants(av + "Style").Select(s => (string?)s.Attribute("Selector") ?? "").ToArray();
        Assert.Contains(selectors, s => s.Contains("PART_EditableTextBox", StringComparison.Ordinal));
    }

    [Fact]
    public void DesktopDialogsResolvesThemeBrushesAcrossApplicationStyles()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "AudioTranscriber.App", "DesktopDialogs.cs"));
        Assert.Contains("TryFindResource(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Resources.TryGetResource(", source, StringComparison.Ordinal);
    }
}
