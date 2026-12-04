using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Media.Export;

namespace Rodaje.App.Tests.Export;

public class ExportPreflightLocalizationTests
{
    [Theory]
    [InlineData("en", "29.97", "Choose a smaller size", "Enter a valid bitrate")]
    [InlineData("es", "29,97", "elige un tamaño menor", "La tasa de bits falta")]
    public void DistinctReasonsShareTheLegacyCodeWithoutUsingMessageParsing(string language, string decimalRate, string sideAdvice, string bitrateAdvice)
    {
        var ui = new UiText(language);
        EncoderSpec encoder = SimulatedEncoders.H264Nvenc with { MaxSide = 1920, MaxFrameRate = 24 };
        IReadOnlyList<ExportProblem> sizeAndRate = ExportSettingsValidator.CheckOutput(encoder, 3840, 2160, Rational.Ntsc30);
        Assert.All(sizeAndRate, p => Assert.Equal(ExportProblemCode.InvalidValue, p.Code));
        Assert.Equal(new ExportProblemReason?[] { ExportProblemReason.MaxSide, ExportProblemReason.MaxFrameRate },
            sizeAndRate.Select(p => p.Display?.Reason));
        Assert.Contains("3840×2160", ExportPreflightText.Problem(ui, sizeAndRate[0]), StringComparison.Ordinal);
        Assert.Contains(sideAdvice, ExportPreflightText.Problem(ui, sizeAndRate[0]), StringComparison.Ordinal);
        Assert.Contains(decimalRate, ExportPreflightText.Problem(ui, sizeAndRate[1]), StringComparison.Ordinal);
        Assert.Contains("29.97", sizeAndRate[1].Message, StringComparison.Ordinal);

        ExportSettings settings = ExportPresets.YouTube1080p.Settings;
        IReadOnlyList<ExportProblem> bitrate = ExportSettingsValidator.Validate(
            settings with { Video = settings.Video! with { RateControl = RateControl.Vbr(20_000, 10_000) } }, encoder, SimulatedEncoders.AacMf);
        ExportProblem issue = Assert.Single(bitrate, p => p.Display?.Reason == ExportProblemReason.Bitrate);
        Assert.Equal(ExportProblemCode.InvalidValue, issue.Code);
        Assert.Contains(bitrateAdvice, ExportPreflightText.Problem(ui, issue), StringComparison.Ordinal);
        Assert.Equal(issue.Message, ExportPreflightText.Problem(null, issue));

        const string raw = "ffmpeg: Tấm bia bạc {0}";
        Assert.Equal(raw, ExportPreflightText.Problem(ui, new ExportProblem(ExportProblemCode.InvalidValue, raw)));
        Assert.Equal(raw, ExportPreflightText.Problem(ui, new ExportProblem(ExportProblemCode.InvalidValue, raw, (ExportProblemReason)int.MaxValue)));
        Assert.All(Enum.GetValues<ExportProblemReason>(), r => Assert.False(string.IsNullOrWhiteSpace(ui.Raw("Export.Preflight." + r))));
    }

    [Theory]
    [InlineData("en", "does not support H.264", "The folder does not exist.", "Use Export on host")]
    [InlineData("es", "no admite H.264", "La carpeta no existe.", "Exporta en el anfitrión")]
    public void LocalizedCoercionAndDestinationFeedbackDoNotChangeSettingsOrHostGate(string language, string coerceNotice, string folderNotice, string hostAdvice)
    {
        var ui = new UiText(language);
        ExportSettings webm = ExportPresets.YouTube1080p.Settings with { Container = ExportContainer.WebM };
        CoercedSettings legacy = ExportSettingsEditor.Coerce(webm, SimulatedEncoders.All);
        CoercedSettings shown = ExportSettingsEditor.CoerceForDisplay(webm, SimulatedEncoders.All, ui);
        Assert.Equal(legacy.Settings, shown.Settings);
        Assert.Equal(legacy.Changes.Count, shown.Changes.Count);
        Assert.Contains(shown.Changes, change => change.Contains(coerceNotice, StringComparison.Ordinal));

        using var folder = new TempDirectory();
        var model = new ExportDialogModel(new ExportPreferences { Folder = folder.Path }, ExportTestData.Project().Sequences[0], [],
            SimulatedEncoders.All, "Tấm bia bạc", folder.Path, default, ["Tấm bia bạc {0}.mp4"], ui)
        {
            RoomGuest = true,
            CanAskHostExport = true,
        };
        model.SetOutputPath(Path.Combine(folder.Path, "No destination", "Tấm bia bạc.mp4"));
        Assert.False(model.CanExport);
        Assert.True(model.CanExportOnHost);
        Assert.Empty(model.HostProblems);
        IReadOnlyList<string> problems = model.GetProblems(ui);
        Assert.Equal(model.Problems.Count, problems.Count);
        Assert.Contains(folderNotice, problems);
        Assert.Contains(problems, p => p.Contains("Tấm bia bạc {0}.mp4", StringComparison.Ordinal)
            && p.Contains(hostAdvice, StringComparison.Ordinal));
    }
}
