using Rodaje.App.Localization;
using Rodaje.App.Views.Subtitles;
using Rodaje.Core.Model;

namespace Rodaje.App.Services.Inspector;

internal static class SubtitleWordText
{
    private const string Prefix = "Inspector.Text.Words.";

    internal static string Summary(UiText text, int count) =>
        text.Format(Prefix + (count == 1 ? "CountOne" : "CountMany"), count);

    internal static string TimeLabel(UiText text, Clip clip, GeneratorWord word) =>
        AutoSubtitles.Clock(TitleEditor.WordTime(clip, word), text.NumberFormat);

    internal static string SeekName(UiText text, string timeLabel) => text.Format(Prefix + "SeekName", timeLabel);

    internal static string WordName(UiText text, int index) => text.Format(Prefix + "WordName", index + 1);

    internal static string SplitName(UiText text, string word) => text.Format(Prefix + "SplitName", word);
}
