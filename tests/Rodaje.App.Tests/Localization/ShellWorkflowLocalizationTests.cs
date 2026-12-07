using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Media;
using Rodaje.App.Services.Templates;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.Localization;

public class ShellWorkflowLocalizationTests
{
    [Theory]
    [InlineData("en", "Vertical 9:16 (short videos)", "1080×1920 · 30 fps · Video: 2, audio: 2", "New project: ")]
    [InlineData("es", "Vertical 9:16 (videos cortos)", "1080×1920 · 30 fps · 2 de video, 2 de audio", "Proyecto nuevo: ")]
    public void FactoryTemplateLocalizesMenuAndHistoryWithoutChangingCanonicalData(string locale, string name, string summary, string history) =>
        UiThread.Run(async () =>
        {
            var text = new UiText(locale);
            ProjectTemplate template = BuiltInTemplates.Find(BuiltInTemplates.Vertical1080Id)!;
            string id = template.Id;
            var app = new EditorSession(new FakePlayback(), new FakeProber(), new FakeDialogs(), new SequentialIdGenerator());

            Assert.Equal(name, ProjectTemplateText.Name(text, template));
            Assert.Equal(summary, ProjectTemplateText.Summary(text, template));
            Assert.True(await app.NewProjectFromTemplateAsync(template));
            var origin = Assert.Single(app.HistoryEntries);
            Assert.Equal(history + name, origin.Display(text));
            Assert.Equal("Proyecto nuevo: Vertical 9:16 (videos cortos)", origin.Description);
            Assert.Equal(id, template.Id);
            Assert.Equal("Vertical 9:16 (videos cortos)", template.Name);
            Assert.Equal(1080, app.Sequence.Width);
            Assert.Equal(1920, app.Sequence.Height);
        });

    [Theory]
    [InlineData("en", "Delete the template?", "Delete")]
    [InlineData("es", "¿Borrar la plantilla?", "Borrar")]
    public void TemplateDeleteKeepsUserNameAndDoesNotWriteWhenDeclined(string locale, string expectedTitle, string expectedButton) =>
        UiThread.Run(async () =>
        {
            var text = new UiText(locale);
            var dialogs = new FakeDialogs { ConfirmAnswer = false };
            var app = new EditorSession(new FakePlayback(), new FakeProber(), dialogs, new SequentialIdGenerator());
            using var dir = new TempDirectory();
            var store = new ProjectTemplateStore(dir.File(ProjectTemplateStore.FileName));
            const string name = "Mẫu Tấm bia {0}";
            ProjectTemplate saved = store.Save(app.CreateTemplateFromSequence(name), text);
            byte[] bytes = File.ReadAllBytes(store.Path);

            Assert.Equal(name, ProjectTemplateText.Name(text, saved));
            Assert.False(await app.DeleteUserTemplateAsync(store, saved.Id, text));
            var confirmation = Assert.Single(dialogs.Confirmations);
            Assert.Equal(expectedTitle, confirmation.Title);
            Assert.Equal(expectedButton, confirmation.ConfirmText);
            Assert.Contains(name, confirmation.Message, StringComparison.Ordinal);
            Assert.Equal(saved.Id, Assert.Single(store.UserTemplates).Id);
            Assert.Equal(bytes, File.ReadAllBytes(store.Path));
        });

    [Theory]
    [InlineData("en", "“Tấm bia {x}.mp4” is new in “Máy quay”", "2 new media files in 2 watched folders")]
    [InlineData("es", "«Tấm bia {x}.mp4» es nuevo en «Máy quay»", "2 medios nuevos en 2 carpetas vigiladas")]
    public void WatchedMediaLabelsKeepUserFilenamesAndFolders(string locale, string expectedOne, string expectedMany)
    {
        var text = new UiText(locale);
        var first = new WatchedFile(Path.Combine("Máy quay", "Tấm bia {x}.mp4"), "Máy quay", 100);
        var second = new WatchedFile(Path.Combine("Điện thoại", "clip.mp4"), "Điện thoại", 20);
        Assert.Equal(expectedOne, WatchedFolderInbox.Describe(text, [first]));
        Assert.Equal(expectedMany, WatchedFolderInbox.Describe(text, [first, second]));
        Assert.Equal("Máy quay", first.FolderName);
        Assert.EndsWith("Tấm bia {x}.mp4", first.Path, StringComparison.Ordinal);
    }
}
