using System.Text.Json;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Translate;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Media.Ai;
using Rodaje.Modules.Protocol;

namespace Rodaje.App.Tests.Subtitles;

public sealed class TranslateLocalizationTests
{
    private static Time S(double seconds) => Time.FromSeconds(seconds);

    [Theory]
    [InlineData("en", "Spanish", "Detect automatically", "Translate subtitles", "untranslated text")]
    [InlineData("es", "Español", "Detectar automáticamente", "Traducir subtítulos", "texto sin traducir")]
    public void FakeTranslationPreservesClipIntervalsSourceTrackProtocolAndUndo(
        string locale, string spanish, string auto, string history, string untranslated)
    {
        var text = new UiText(locale);
        var ui = new TranslateText(text);
        var target = SubtitleTrackTranslation.Languages.Single(l => l.Code == "es");
        Assert.Equal(spanish, ui.Language(target));
        Assert.Equal(auto, ui.Language(new TranslationLanguage("auto", "Detectar")));
        Assert.DoesNotContain(SubtitleTrackTranslation.Languages, l => l.Code == "vi");
        foreach (TranslationLanguage language in SubtitleTrackTranslation.Languages)
        {
            Assert.Equal(text.Raw("Translate.Language." + language.Code), ui.Language(language));
        }

        Project project = Sample();
        Sequence sequence = project.GetSequence("s");
        Track source = sequence.GetTrack("src");
        Clip cue = source.Clips[0];
        GeneratorWord[] originalWords = [.. cue.Generator!.Words!.Select(w => w.Clone())];
        string before = ProjectSerializer.Serialize(project);

        IReadOnlyList<SubtitleText> items = SubtitleTrackTranslation.Collect(source);
        Assert.Contains(source.Name, ui.TrackLabel(source, items.Count), StringComparison.Ordinal);
        Assert.Contains(spanish, ui.Translating(items.Count, target), StringComparison.Ordinal);
        JsonElement request = Assert.Single(SubtitleTrackTranslation.Requests(items, source: null, target.Code));
        JsonElement response = FakeProvider(request);
        Dictionary<string, string> cues = SubtitleTrackTranslation.ParseResult(response, [.. items.Select(t => t.ClipId)], out IReadOnlyList<string> missing);
        Assert.Equal("next", Assert.Single(missing));
        Assert.Contains(untranslated, ui.Untranslated(missing.Count), StringComparison.Ordinal);

        string name = SubtitleTrackTranslation.TrackName(sequence, source, target);
        Assert.Equal("Phụ đề {1} (Español)", name);
        var stack = new UndoStack(project);
        SequenceEditCommand command = SubtitleTrackTranslation.Command("s", "src", cues, name);
        Assert.Equal("Traducir subtítulos", command.Description);
        Assert.Equal(history, HistoryText.CommandCaption(command).Display(text, command.Description));
        stack.Execute(command);

        Assert.Equal(2, sequence.VideoTracks.Count);
        Track translated = sequence.VideoTracks[1];
        Assert.Equal(name, translated.Name);
        Assert.Equal(TrackRoles.Subtitles, translated.Role);
        Assert.Equal("Made of silver", source.Clips[0].Generator!.Text);
        Assert.Equal("Estaba hecho de plata.", translated.Clips[0].Generator!.Text);
        Assert.Equal("Đoạn sau {0}", translated.Clips[1].Generator!.Text);
        Assert.Equal((S(8.2), S(9.4)), (translated.Clips[0].Start, translated.Clips[0].End));
        Assert.Equal((cue.SourceIn, cue.SourceOut), (translated.Clips[0].SourceIn, translated.Clips[0].SourceOut));
        Assert.Equal("#FFD400", translated.Clips[0].Generator!.Style!.Highlight!.Color);

        // Current behavior carries source word data on a clone. It is not target-language word alignment.
        List<GeneratorWord> carried = translated.Clips[0].Generator!.Words!;
        Assert.NotSame(source.Clips[0].Generator!.Words, carried);
        Assert.Equal(new[] { "Made", "of", "silver" }, carried.Select(w => w.Text));
        Assert.Equal(originalWords.Select(w => (w.Text, w.Start, w.End)), carried.Select(w => (w.Text, w.Start, w.End)));
        Assert.Equal(originalWords.Select(w => (w.Text, w.Start, w.End)), source.Clips[0].Generator!.Words!.Select(w => (w.Text, w.Start, w.End)));
        Assert.All(SubtitleEdits.WordRanges(translated.Clips[0].Generator!.Text, carried), range => Assert.False(range.Found));
        Assert.True(stack.Undo());
        Assert.Equal(before, ProjectSerializer.Serialize(project));
    }

    [Theory]
    [InlineData("en", "about 2 min", "CPU · 8 threads", "1.5 GB", "subtitle is missing", "Technical details:")]
    [InlineData("es", "unos 2 min", "CPU · 8 hilos", "1,5 GB", "Falta 1 subtítulo", "Detalles técnicos:")]
    public void AdviceAndTypedFailuresUseUiLanguageWithoutChangingDiagnostics(
        string locale, string time, string device, string ram, string missing, string details)
    {
        var ui = new TranslateText(new UiText(locale));
        AiPlan plan = AiHardwarePlan.For(AiMachine.CpuOnly(8192, 512, 8)) with
        {
            Translate = new TranslatePlan(AiDevice.Cpu, 0, 8, 0, 1536),
        };
        AiEstimate estimate = AiEstimator.ForTranslate(plan, 40) with { Seconds = 120 };
        var advice = ui.Advice(plan, estimate);
        Assert.Contains(time, advice.Summary, StringComparison.Ordinal);
        Assert.Contains(device, advice.Summary, StringComparison.Ordinal);
        Assert.Contains("Qwen3-4B", advice.Summary, StringComparison.Ordinal);
        Assert.Contains(ram, advice.Warning, StringComparison.Ordinal);

        using JsonDocument incomplete = JsonDocument.Parse("""{"segments":[{"id":"valid","text":"texto"}]}""");
        var failure = Assert.Throws<TranslationException>(() =>
            SubtitleTrackTranslation.ParseResult(incomplete.RootElement, ["valid", "absent"], out _));
        Assert.Equal(TranslationFailure.MissingSegments, failure.Failure);
        Assert.Equal("Faltan 1 subtítulos en la traducción.", failure.Message);
        Assert.Contains(missing, ui.Failure(failure), StringComparison.Ordinal);
        const string raw = "provider detail {0} - dữ liệu";
        Assert.Contains(details + " " + raw, ui.Failure(new ModuleException(raw)), StringComparison.Ordinal);
    }

    private static JsonElement FakeProvider(JsonElement request)
    {
        Assert.Equal("auto", request.GetProperty("source").GetString());
        Assert.Equal("es", request.GetProperty("target").GetString());
        var first = request.GetProperty("segments")[0];
        Assert.Equal("title", first.GetProperty("id").GetString());
        Assert.Equal("Made of silver", first.GetProperty("text").GetString());
        using JsonDocument result = JsonDocument.Parse("""
            {"segments":[{"id":"title","text":"Estaba hecho de plata."},{"id":"next","text":"Đoạn sau {0}"}],"untranslated":["next"]}
            """);
        return result.RootElement.Clone();
    }

    private static Project Sample() => new()
    {
        Id = "p", Name = "Tấm bia bạc",
        Sequences = [new Sequence
        {
            Id = "s", Name = "Đoạn mở đầu", FrameRate = Rational.Fps25,
            VideoTracks = [new Track
            {
                Id = "src", Name = "Phụ đề {1}", Kind = TrackKind.Video, Role = TrackRoles.Subtitles,
                Clips =
                [
                    new Clip
                    {
                        Id = "title", Start = S(8.2), SourceIn = S(1), SourceOut = S(2.2),
                        Generator = new ClipGenerator
                        {
                            Text = "Made of silver",
                            Style = new TextStyle { Highlight = new StyleHighlight { Color = "#FFD400" } },
                            Words =
                            [
                                new GeneratorWord { Start = S(1), End = S(1.4), Text = "Made" },
                                new GeneratorWord { Start = S(1.4), End = S(1.8), Text = "of" },
                                new GeneratorWord { Start = S(1.8), End = S(2.2), Text = "silver" },
                            ],
                        },
                    },
                    new Clip { Id = "next", Start = S(10), SourceOut = S(1), Generator = new ClipGenerator { Text = "Đoạn sau {0}", Style = new TextStyle() } },
                ],
            }],
        }],
    };
}
