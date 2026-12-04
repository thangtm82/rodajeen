using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Export;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Media.Export;

namespace Rodaje.App.Tests.Export;

public class ExportDialogLocalizationTests
{
    [Theory]
    [InlineData("en", "Square 1:1", "Highest quality", "Custom preset · ")]
    [InlineData("es", "Cuadrado 1:1", "Máxima calidad", "Propio · ")]
    public void PresetCardTextUsesFactoryIdsAndKeepsAuthoredText(string language, string square, string highest, string userPrefix)
    {
        var ui = new UiText(language);
        Assert.Equal(square, ExportDialogText.Preset(ui, ExportPresets.Square).Name);
        Assert.Equal(highest, ExportDialogText.Preset(ui, ExportPresets.BestQuality).Name);
        foreach (ExportPreset factory in ExportPresets.All)
        {
            string prefix = "Export.Dialog.Preset." + factory.Id;
            Assert.Equal(ui.Raw(prefix + ".Name"), ExportDialogText.Preset(ui, factory).Name);
            Assert.Equal(ui.Raw(prefix + ".Description"), ExportDialogText.Preset(ui, factory).Description);
        }

        const string name = "Tấm bia bạc {0}";
        const string description = "Cài đặt riêng {1}";
        var user = ExportPresets.Square with { Name = name, Description = description, Origin = ExportPresetOrigin.User };
        var package = user with { Origin = ExportPresetOrigin.Package };
        Assert.Equal((name, userPrefix + description), ExportDialogText.Preset(ui, user));
        Assert.Equal((name, description), ExportDialogText.Preset(ui, package));
        Assert.Equal("Cuadrado 1:1", ExportPresets.Square.Name);
    }

    [Theory]
    [InlineData("en", "Choose where to save the file.", "1.5 MB")]
    [InlineData("es", "Elige dónde guardar el archivo.", "1,5 MB")]
    public void OutputNotesAndEstimatesUseTheAppLocale(string language, string missing, string estimate)
    {
        var ui = new UiText(language);
        Assert.Equal(missing, ExportDialogText.OutputNote(ui, OutputCheck.Missing));
        Assert.Null(ExportDialogText.OutputNote(ui, OutputCheck.Ok));
        Assert.Equal(estimate, ExportDialogText.Bytes(ui, 1_500_000));
    }

    [Theory]
    [InlineData("en", "In to Out (0:08 – end)", "Region “Tấm bia bạc {0}” (0:02 – 0:04)", "29.97")]
    [InlineData("es", "Entre la entrada y la salida (0:08 – final)", "Región «Tấm bia bạc {0}» (0:02 – 0:04)", "29,97")]
    public void RangesAndVerticalPresetChangeOnlyDisplay(string language, string markLabel, string regionLabel, string fps)
    {
        using var folder = new TempDirectory();
        var ui = new UiText(language);
        Project project = ExportTestData.Project();
        Sequence sequence = project.Sequences[0];
        sequence.FrameRate = new Rational(30000, 1001);
        sequence.Regions[0].Name = "Tấm bia bạc {0}";
        var marks = new SequenceMarks(Time.FromSeconds(8), null);
        var model = new ExportDialogModel(new ExportPreferences { Folder = folder.Path }, sequence, ["b"],
            SimulatedEncoders.All, "Tấm bia bạc", null, marks, null, ui);
        Assert.Equal(1, model.RangeIndex);
        Assert.Equal(markLabel, model.Ranges[1].Label);
        Assert.Equal(regionLabel, model.Ranges[3].Label);
        Assert.Equal(ExportRanges.Choices(sequence, ["b"], marks).Select(choice => choice.Range),
            model.Ranges.Select(choice => choice.Range));

        model.SelectPreset(ExportPresets.Vertical.Id);
        Assert.Equal(ExportPresets.Vertical.Id, model.PresetId);
        Assert.Equal((1920, 1080), model.OutputSize);
        Assert.Equal(Rational.Fps30, model.FrameRate);
        string note = Assert.IsType<string>(model.GetPresetShapeNote(ui));
        Assert.Contains("9:16", note, StringComparison.Ordinal);
        Assert.Contains("16:9", note, StringComparison.Ordinal);
        Assert.Contains("30 fps", note, StringComparison.Ordinal);
        Assert.Contains(fps, note, StringComparison.Ordinal);
        Assert.Contains(language == "en" ? "project’s aspect ratio" : "forma del proyecto", note, StringComparison.Ordinal);

        ExportRequest request = model.CreatePreviewRequest(project, sequence.Id, folder.Path);
        Assert.Equal(model.Ranges[1].Range, request.Range);
        Assert.Equal(folder.File("Tấm bia bạc.mp4"), request.OutputPath);

        ExportRequest version = Assert.Single(model.CreateVersionRequests([ExportPresets.Vertical.Id], project, sequence.Id, folder.Path));
        Assert.Equal((1080, 1920, ExportFit.Crop), (version.Settings.Video?.Width, version.Settings.Video?.Height, version.Settings.Video?.Fit));
        Assert.Equal(request.Range, version.Range);
        string versionName = OperatingSystem.IsWindows() ? "Tấm bia bạc - Vertical 9_16.mp4" : "Tấm bia bạc - Vertical 9:16.mp4";
        Assert.Equal(folder.File(versionName), version.OutputPath);
    }
}
