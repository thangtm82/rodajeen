using Rodaje.App.Localization;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Raw;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.Raw;

public sealed class CinemaDngLocalizationTests
{
    [Theory]
    [InlineData("en", "“Tấm bia {0}”: 2 frames.", "Audio: “Giọng {1}.wav”.", "+0.5 EV", "23.976 fps", "2.5 MB per frame")]
    [InlineData("es", "«Tấm bia {0}»: 2 fotogramas.", "Audio: «Giọng {1}.wav».", "+0,5 EV", "23,976 cuadros/s", "2,5 MB por fotograma")]
    public void UnicodeSourceAndOutputMetadataRemainUnchanged(
        string locale, string source, string audio, string exposure, string fps, string disk)
    {
        using var temp = new TempDirectory();
        string folder = Path.Combine(temp.Path, "Tấm bia {0}");
        Directory.CreateDirectory(folder);
        string later = Path.Combine(folder, "A_10.dng"), earlier = Path.Combine(folder, "A_2.dng");
        string wav = Path.Combine(folder, "Giọng {1}.wav");
        File.WriteAllBytes(later, [10]);
        File.WriteAllBytes(earlier, [2]);
        File.WriteAllBytes(wav, [1]);
        var text = new CinemaDngText(new UiText(locale));
        var sequence = Assert.IsType<CinemaDngFolder>(CinemaDngImport.Scan(later));
        Assert.Equal([earlier, later], sequence.Frames);
        Assert.Equal(wav, sequence.Audio);
        Assert.Equal(source + " " + audio, text.Source(sequence));
        Assert.Equal(source, text.Source(sequence with { Audio = null }));
        Assert.Equal(exposure, text.Exposure(.5));

        const string camera = "Máy quay {2}", developer = "GPU (Radeon {3})";
        string output = Path.Combine(temp.Path, "Tấm bia {0}.mkv");
        var result = new CinemaDngResult(output, 1080, 1920, 2, 24_000, 1_001, camera, developer, 21, 2.5);
        string summary = text.Result(sequence.Name, result);
        Assert.Contains("1080×1920", summary);
        Assert.Contains(fps, summary);
        Assert.Contains(disk, summary);
        Assert.Contains(camera, summary);
        Assert.Contains(developer, summary);
        Assert.Contains(output, text.Format("ProjectChanged", output));
        Assert.EndsWith("Tệp {0}: raw", text.Format("Failed", "Tệp {0}: raw"), StringComparison.Ordinal);
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(earlier));
        Assert.Equal(new byte[] { 10 }, File.ReadAllBytes(later));
    }

    [Theory]
    [InlineData("en", "Daylight", "Cancel", "CPU")]
    [InlineData("es", "Luz de día", "Cancelar", "CPU")]
    public void DisplayChoicesDoNotAlterRawParametersFfmpegOrDefaults(string locale, string whiteBalance, string cancel, string cpu)
    {
        var text = new CinemaDngText(new UiText(locale));
        Assert.Equal(whiteBalance, text.Get("BalanceDaylight"));
        Assert.Equal(cancel, text.Cancel);
        Assert.Contains(cpu, text.DevelopPath(CinemaDngDevelopPath.Cpu));
        Assert.Contains("GPU", text.DevelopPath(CinemaDngDevelopPath.PendingFrame));
        Assert.Contains(locale == "es" ? "RAW de cine" : "Cinema RAW", text.Get("NeedsModule"));
        Assert.Contains("ProRes 422 HQ", text.Get("IntermediateSdr"));
        Assert.Contains("FFV1", text.Get("IntermediateHdr"));

        var selected = CinemaDngOptions.FromSelections(1, .5, highQuality: false, intermediate: 1);
        using var raw = CinemaDngImport.Parameters(selected);
        using var mosaic = CinemaDngImport.MosaicParameters(selected, 1080, 1920);
        Assert.Equal("""{"balance":"luz-dia","exposicion":0.5,"espacio":"rec2020","curva":"lineal","calidad":"rapida"}""", raw.RootElement.GetRawText());
        Assert.Equal("""{"balance":"luz-dia","espacio":"rec709","ancho":1080,"alto":1920}""", mosaic.RootElement.GetRawText());
        string audio = Path.Combine("Tấm bia", "Giọng.wav"), output = Path.Combine("Tấm bia", "Kết quả.mkv");
        var args = CinemaDngImport.EncoderArguments(1080, 1920, 24_000, 1_001, audio, output, selected.Intermediate);
        Assert.Contains("24000/1001", args);
        Assert.Contains("ffv1", args);
        Assert.Contains(audio, args);
        Assert.Equal(output, args[^1]);
        Assert.Equal(new CinemaDngOptions(), CinemaDngOptions.FromSelections(0, 0, highQuality: true, intermediate: 0));
        Assert.Equal(CinemaDngIntermediate.Sdr709, CinemaDngImport.DefaultIntermediate(SequenceColorSpace.Sdr709));
        Assert.Equal(CinemaDngIntermediate.HdrPq, CinemaDngImport.DefaultIntermediate(SequenceColorSpace.HdrPq));
    }
}
