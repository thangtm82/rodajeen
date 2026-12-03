using Rodaje.App.Localization;
using Rodaje.App.Views.Library;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Library;

public sealed class LibraryLocalDialogLocalizationTests
{
    [Theory]
    [InlineData("en", "Tags", "New subclip", "Create", "Reject", "Clear rejection")]
    [InlineData("es", "Etiquetas", "Subclip nuevo", "Crear", "Rechazar", "Quitar el rechazo")]
    public void DialogAndMenuCopyDoNotAlterSavedTagsOrSubclipRange(
        string locale, string tagsTitle, string subclipTitle, string create, string reject, string clearRejection)
    {
        var text = new UiText(locale);
        Assert.Equal(tagsTitle, text.Raw("Library.Dialog.Tags.Title"));
        Assert.Equal(subclipTitle, text.Raw("Library.Dialog.Subclip.Title"));
        Assert.Equal(create, text.Raw("Library.Dialog.Subclip.Create"));
        Assert.Equal(reject, text.Raw("Library.Media.Menu.Reject"));
        Assert.Equal(clearRejection, text.Raw("Library.Media.Menu.ClearRejection"));

        const string media = "clip-a";
        const string name = "Cảnh {A} – Đà Nẵng";
        var org = new LibraryOrganization();
        org.SetTags(media, LibraryOrganization.ParseTags(" Hà Nội, ngoại cảnh; {Phần A} ; HÀ NỘI "));
        org.SetMark(media, MediaMark.Rejected);

        Time start = Time.FromSeconds(2.5);
        Time end = Time.FromSeconds(5.875);
        string suggestion = MediaDetails.SuggestedSubclipName(name, start);
        Assert.Equal("Cảnh {A} – Đà Nẵng (0:02.500)", suggestion);
        Subclip original = org.AddSubclip(media, suggestion, start, end);
        string path = Path.Combine(Path.GetTempPath(), "rodaje-library-dialog-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new LibraryOrganizationStore(path);
            store.Save("fixture", org);
            LibraryOrganization reopened = store.Load("fixture");
            Assert.Equal<string>(new[] { "Hà Nội", "ngoại cảnh", "{Phần A}" }, reopened.TagsOf(media));
            Assert.True(reopened.IsRejected(media));
            Assert.Equal(original, Assert.Single(reopened.Subclips));
        }
        finally
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
    }
}
