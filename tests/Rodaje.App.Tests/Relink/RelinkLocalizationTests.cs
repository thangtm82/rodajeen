using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Relink;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Relink;

public sealed class RelinkLocalizationTests
{
    [Theory]
    [InlineData("en", "not verified against the original", "6.25 s", "Original path", "Replacement path")]
    [InlineData("es", "no se verificó el contenido contra el original", "6,25 s", "Ruta original", "Ruta de reemplazo")]
    public void SameNameDifferentContentKeepsBothPathsAndWaitsForExplicitApply(
        string language, string warning, string durationText, string originalLabel, string replacementLabel) => UiThread.Run(async () =>
    {
        using var dir = new TempDirectory();
        const string name = "Tấm bia bạc {1}.mp4";
        string oldPath = Path.Combine(dir.Path, "Nguồn đã chuyển", name);
        string archived = Path.Combine(Directory.CreateDirectory(dir.File("Lưu bản A")).FullName, name);
        string replacementFolder = Directory.CreateDirectory(dir.File("Bản B")).FullName;
        string replacement = Path.Combine(replacementFolder, name);
        File.WriteAllText(archived, "fixture: made of stone");
        File.WriteAllText(replacement, "fixture: made of silver");
        Assert.NotEqual(File.ReadAllText(archived), File.ReadAllText(replacement));
        Assert.False(File.Exists(oldPath));

        var prober = new FakeProber().Video(oldPath, 8).Video(archived, 8).Video(replacement, 8);
        var session = new EditorSession(new FakePlayback(), prober, new FakeDialogs(), new SequentialIdGenerator());
        ImportResult imported = await session.ImportMediaAsync([oldPath]);
        string mediaId = Assert.Single(imported.MediaIds);
        Assert.True(session.AppendToTimeline(mediaId));
        string before = ProjectSerializer.Serialize(session.Project);
        var service = new MediaRelinkService(prober);
        var text = new RelinkText(new UiText(language));
        IReadOnlyList<MediaRef> missing = await service.FindMissingAsync(session.Project);
        MediaRef media = Assert.Single(missing);
        RelinkSearchResult result = await service.SearchAsync(session.Project, missing, replacementFolder);
        RelinkMatch match = Assert.Single(result.Found);
        Assert.False(match.NeedsConfirmation);
        Assert.Null(match.Probe);
        (string status, string candidatePath) = text.Candidate(match);
        Assert.Contains(warning, status, StringComparison.Ordinal);
        Assert.Equal(originalLabel, text.Get("OriginalPath"));
        Assert.Equal(replacementLabel, text.Get("ProposedPath"));
        Assert.Equal(oldPath, MediaRelinkService.DisplayPath(media));
        Assert.Equal(replacement, candidatePath);
        Assert.Equal(Path.GetFileNameWithoutExtension(name), text.Name(media));
        Assert.Equal(before, ProjectSerializer.Serialize(session.Project));

        string shortPath = dir.File("Đoạn ngắn.mov");
        prober.Video(shortPath, 6.25);
        (MediaRelinkTarget? invalid, RelinkProblem? problem) = await service.CheckFileDetailsAsync(session.Project, media, shortPath);
        Assert.Null(invalid);
        Assert.Equal(RelinkProblemCode.TooShort, problem?.Code);
        Assert.Contains(durationText, text.Problem(problem), StringComparison.Ordinal);
        Assert.Contains(media.Name, text.Problem(problem), StringComparison.Ordinal);
        (_, string? raw) = await service.CheckFileAsync(session.Project, media, shortPath);
        Assert.Equal(raw, problem?.Raw);

        Assert.True(MediaRelinkService.Apply(session, [match.Target]));
        Assert.Equal(replacement, session.Project.GetMedia(mediaId).Path);
        Assert.Equal(mediaId, Assert.Single(session.Sequence.VideoTracks[0].Clips).MediaId);
        Assert.Equal(Time.FromSeconds(8), session.Project.GetMedia(mediaId).Duration);
        Assert.True(session.Undo());
        Assert.Equal(oldPath, session.Project.GetMedia(mediaId).Path);
        Assert.Equal(before, ProjectSerializer.Serialize(session.Project));
    });

    [Theory]
    [InlineData("en", "a different name", "1 to confirm.", "Unnamed media")]
    [InlineData("es", "otro nombre", "1 por confirmar.", "Medio sin nombre")]
    public void RenamedCandidateStillRequiresConfirmationAndKeepsItsLiteralPath(
        string language, string warning, string confirmation, string unnamed)
    {
        var text = new RelinkText(new UiText(language));
        const string path = @"C:\Tệp khác\Tấm{1}.mp4";
        var match = new RelinkMatch("media", path, RelinkMatchKind.Renamed);
        (string status, string replacement) = text.Candidate(match);
        Assert.True(match.NeedsConfirmation);
        Assert.Contains(warning, status, StringComparison.Ordinal);
        Assert.Equal(path, replacement);
        Assert.Equal(confirmation, text.Ready(0, 1, 1));
        Assert.Equal(unnamed, text.Name(new MediaRef()));
        Assert.Equal("Medio sin nombre", MediaRelinkService.DisplayName(new MediaRef()));
        Assert.Null(MediaRelinkService.DisplayPath(new MediaRef()));
    }
}
