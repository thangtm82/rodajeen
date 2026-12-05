using Rodaje.App.Localization;
using Rodaje.App.Views.Analysis;
using Rodaje.Core.Editing;

namespace Rodaje.App.Views.Transcript;

internal sealed class TranscriptPanelText(UiText text)
{
    private const string Prefix = "Transcript.Panel.";

    internal string Get(string key) => text.Get(Prefix + key);
    internal string Format(string key, params object[] args) => text.Format(Prefix + key, args);
    internal string Title => text.Get("Library.Category.Transcript");
    internal string FillersAction => text.Get("Shell.Menu.Action." + QuickTools.RemoveFillers);
    internal string Empty => Format("Empty", text.Get("Subtitles.Auto.Title"));

    internal string Summary(TranscriptPanelModel model) =>
        Format("Summary", model.Document.Words.Count, model.SelectionCount, model.Matches.Count);

    internal string Filler(TranscriptDocument document, FillerChoice choice)
    {
        DocWord word = document.Words[choice.Word];
        return Format(choice.Safe ? "Filler" : "FillerReview", word.Text, Seconds(word.SeqStart.ToSeconds()));
    }

    internal string Pause(PauseChoice choice) =>
        Format("Pause", Seconds(choice.Start.ToSeconds()), Seconds((choice.End - choice.Start).ToSeconds()));

    internal string SpeakerName(int number) => Format("NewSpeakerName", number);

    internal string? QuickReason(QuickToolState state) => state.ReasonKey switch
    {
        "TranscriptVoiceClip" => Get("ChooseVoiceClip"),
        "TranscriptRequired" => Empty,
        "TranscriptTrackLocked" when state.ReasonDetail is { } track => Format("LockedTrack", track),
        _ => state.Reason,
    };

    private string Seconds(double value) => value.ToString("0.0", text.NumberFormat);
}
