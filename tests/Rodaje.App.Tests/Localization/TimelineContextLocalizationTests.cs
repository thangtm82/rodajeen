using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.MotionTemplates;
using Rodaje.App.Services.Titles;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Timeline.Logic;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Packages.Content;

namespace Rodaje.App.Tests.Localization;

public sealed class TimelineContextLocalizationTests
{
    [Theory]
    [InlineData("en", "Sequence 1")]
    [InlineData("es", "Secuencia 1")]
    public void CompoundNavigationPreservesNamesProjectAndUndo(string locale, string fallback) => UiThread.Run(async () =>
    {
        var text = new UiText(locale);
        var playback = new FakePlayback();
        var prober = new FakeProber().Video("a.mp4", 10).Video("b.mp4", 10);
        var session = new EditorSession(playback, prober, new FakeDialogs(), new SequentialIdGenerator());
        await session.OpenFilesAsync([Path.GetFullPath("a.mp4"), Path.GetFullPath("b.mp4")]);
        const string rootName = "Mở đầu {0}";
        session.Sequence.Name = rootName;
        string root = session.SequenceId;
        session.SelectAll();
        Assert.True(session.CreateCompoundFromSelection());
        Clip compound = Assert.Single(session.MainTrack!.Clips);
        int historyCount = session.History.Count;
        string saved = ProjectSerializer.Serialize(session.Project);

        Assert.Equal(fallback, TimelineContextText.Breadcrumb(text, "", 0));
        Assert.True(session.EnterCompound(compound.Id));
        Assert.Equal(compound.SequenceId, session.SequenceId);
        Assert.Equal([rootName, "Compuesto 1"], session.SequencePath.Select((s, depth) => TimelineContextText.Breadcrumb(text, s.Name, depth)));
        Assert.True(session.LeaveCompound(0));
        Assert.Equal(root, session.SequenceId);
        Assert.Equal(root, playback.Loads[^1].SequenceId);
        Assert.Equal(historyCount, session.History.Count);
        Assert.Equal(saved, ProjectSerializer.Serialize(session.Project));
    });

    [Theory]
    [InlineData("en", "Angle 1: Tấm bia {bạc}; active", "2 Camera 2", "Angle 2: Camera 2; inactive", "Angle 2: Camera 2; active")]
    [InlineData("es", "Ángulo 1: Tấm bia {bạc}; activo", "2 Cámara 2", "Ángulo 2: Cámara 2; inactivo", "Ángulo 2: Cámara 2; activo")]
    public void MulticamUsesSameNameAndFallbackForSightAndSpeech(string locale, string named, string visible, string inactive, string active)
    {
        var text = new UiText(locale);
        Assert.Equal(("1 Tấm bia {bạc}", named), TimelineContextText.Angle(text, "Tấm bia {bạc}", 0, active: true));
        Assert.Equal((visible, inactive), TimelineContextText.Angle(text, null, 1, active: false));
        Assert.Equal((visible, active), TimelineContextText.Angle(text, "", 1, active: true));
    }

    [Theory]
    [InlineData("en", "Text", "Layer 1: “Tấm bia bạc sáng lên”", "Each exposed field needs a name.")]
    [InlineData("es", "Texto", "Capa 1: «Tấm bia bạc sáng lên»", "Cada campo expuesto necesita un nombre.")]
    public void TemplateDialogProjectsLabelsWithoutRenamingTheTemplateOrItsFields(string locale, string textLabel, string layerLabel, string validation)
    {
        var ui = new UiText(locale);
        var style = TitleStyles.Default();
        var clip = new Clip
        {
            Id = "clip", Start = Time.FromSeconds(1), SourceOut = Time.FromSeconds(2),
            Generator = new ClipGenerator { Text = "Tấm bia bạc\nsáng lên", Style = style },
        };
        var seq = new Sequence { Id = "s", Width = 1080, Height = 1920, FrameRate = Rational.Fps30 };
        IReadOnlyList<TemplateFieldChoice> fields = TemplateAuthoring.Fields([clip]);
        string name = TemplateAuthoring.DefaultName(1);
        Assert.Equal("Mi título", name);
        Assert.Equal("Mi rótulo", TemplateAuthoring.DefaultName(2));
        Assert.Equal(textLabel, TemplateAuthoringText.Field(ui, TemplateField.Text));
        Assert.Equal(layerLabel, TemplateAuthoringText.Layer(ui, 0, clip.Generator.Text));
        string clippedLabel = TemplateAuthoringText.Layer(ui, 0, new string('x', 39) + "🙂 at the cutoff");
        Assert.DoesNotContain(clippedLabel, char.IsSurrogate);
        Assert.Contains(new string('x', 39) + "…", clippedLabel, StringComparison.Ordinal);

        string json = TemplateAuthoring.Build(name, seq, [clip], fields, ui);
        Assert.Equal(TemplateAuthoring.Build(name, seq, [clip], fields, new UiText("en")), json);
        using var dir = new TempDirectory();
        var (file, reference) = TemplateAuthoring.Save(dir.Path, name, json);
        Assert.Equal("mi-titulo.json", Path.GetFileName(file));
        Assert.Equal("propios@0.0.0/mi-titulo", reference);
        var document = ContentReaders.ReadTemplate(json);
        Assert.Equal("Mi título", document.Name);
        var exposed = Assert.Single(document.Parameters);
        Assert.Equal("capa-1-texto", exposed.Id);
        Assert.Equal("Texto", exposed.Label);
        Assert.Equal("Tấm bia bạc\nsáng lên", clip.Generator.Text);

        var invalid = Assert.Throws<ArgumentException>(() => TemplateAuthoring.Build(name, seq, [clip], [fields[0] with { Label = "" }], ui));
        Assert.StartsWith(validation, invalid.Message, StringComparison.Ordinal);
    }
}
