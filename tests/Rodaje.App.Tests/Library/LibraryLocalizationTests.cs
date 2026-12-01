using Rodaje.App.Localization;
using Rodaje.App.Views.Library;

namespace Rodaje.App.Tests.Library;

public class LibraryLocalizationTests
{
    [Theory]
    [InlineData("en", "Nothing matches “Cảnh {A}”.", "1 media item · 2 folders", "29.97 fps", "Type: Video")]
    [InlineData("es", "Nada coincide con «Cảnh {A}».", "1 medio · 2 carpetas", "29,97 fps", "Tipo: Videos")]
    public void LabelsFollowLocaleWithoutChangingSearchOrRules(
        string language, string empty, string summary, string frameRate, string kind)
    {
        var text = new UiText(language);
        var query = new LibraryQuery(Text: " Cảnh {A} ", Kind: LibraryKind.Video);
        Assert.Equal(empty, LibraryFilter.EmptyMessage(query, folderHasContent: true, text));
        Assert.Equal(summary, LibraryFilter.FolderSummary(1, 2, text));

        var numericRule = new SmartRule(SmartField.FrameRate, "29.97");
        var kindRule = new SmartRule(SmartField.Kind, "Video");
        Assert.Equal(frameRate, numericRule.Describe(text));
        Assert.Equal(kind, kindRule.Describe(text));
        Assert.Equal("29.97", numericRule.Value);
        Assert.Equal("Video", kindRule.Value);
        Assert.Equal(" Cảnh {A} ", query.Text);
    }

    [Fact]
    public void FolderValidationPreservesExistingNamesAndSiblingRules()
    {
        var en = new UiText("en");
        var organization = new LibraryOrganization();
        var legacyFolder = organization.CreateFolder(null);
        var newFolder = organization.CreateFolder(null, en.Get("Library.Folder.DefaultName"));
        Assert.Equal("A folder named “CARPETA NUEVA” already exists here.",
            organization.NameProblem(newFolder.Id, " CARPETA NUEVA ", en));
        Assert.False(organization.Rename(newFolder.Id, legacyFolder.Name));
        Assert.Equal("Carpeta nueva", legacyFolder.Name);
        Assert.Equal("New folder", newFolder.Name);
    }
}
