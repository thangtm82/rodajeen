using Rodaje.App.Localization;
using Rodaje.Core.Serialization;

namespace Rodaje.App.Views.Subtitles;

internal sealed class SubtitleFileText(UiText text)
{
    private const string Prefix = "Subtitles.File.";

    internal string Get(string key) => text.Get(Prefix + key);
    private string Format(string key, params object[] args) => text.Format(Prefix + key, args);

    internal (string Name, string Spec) Both => (Get("Filter"), "*.srt;*.vtt");
    internal string TooLarge(string path) =>
        Format("TooLarge", Path.GetFileName(path), SubtitleFiles.MaxFileBytes >> 20);

    internal string NoReadableCues(string path, int skipped) =>
        WithSkipped(Format("Unreadable", Path.GetFileName(path)), skipped);

    internal string Imported(int count, int skipped) =>
        WithSkipped(Format(count == 1 ? "ImportedOne" : "ImportedMany", count), skipped);

    internal string Exported(int count, string trackName, string path) =>
        Format(count == 1 ? "ExportedOne" : "ExportedMany", count, trackName, Path.GetFileName(path))
        + " " + Get("SequenceClock");

    internal string Failure(bool importing, Exception error) =>
        Format(importing ? "ImportFailed" : "ExportFailed", error.Message);

    private string WithSkipped(string message, int count) =>
        count <= 0 ? message : message + " " + Format(count == 1 ? "SkippedOne" : "SkippedMany", count);
}
