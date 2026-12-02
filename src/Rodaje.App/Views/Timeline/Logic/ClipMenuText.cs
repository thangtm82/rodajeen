using Rodaje.App.Localization;
using Rodaje.App.Services.Titles;
using Rodaje.Core.Editing;
using Rodaje.Core.Effects;

namespace Rodaje.App.Views.Timeline.Logic;

internal static class ClipMenuText
{
    internal static IReadOnlyList<(ClipAttributeKinds Kind, string Key)> AttributeChoices { get; } =
    [
        (ClipAttributeKinds.All, "Timeline.ClipMenu.Attribute.All"),
        (ClipAttributeKinds.Effects, "Timeline.ClipMenu.Attribute.Effects"),
        (ClipAttributeKinds.Transform, "Timeline.ClipMenu.Attribute.Transform"),
        (ClipAttributeKinds.Speed, "Timeline.ClipMenu.Attribute.Speed"),
        (ClipAttributeKinds.Volume, "Timeline.ClipMenu.Attribute.Volume"),
        (ClipAttributeKinds.Text, "Timeline.ClipMenu.Attribute.Text"),
        (ClipAttributeKinds.Shadow, "Timeline.ClipMenu.Attribute.Shadow"),
    ];

    internal static IReadOnlyList<(string Id, string Key)> MotionChoices { get; } =
    [
        (MotionPresets.KenBurnsZoomIn, "Timeline.ClipMenu.KenBurns.ZoomIn"),
        (MotionPresets.KenBurnsZoomOut, "Timeline.ClipMenu.KenBurns.ZoomOut"),
        (MotionPresets.KenBurnsPanLeft, "Timeline.ClipMenu.KenBurns.PanLeft"),
        (MotionPresets.KenBurnsPanRight, "Timeline.ClipMenu.KenBurns.PanRight"),
    ];

    // The swatch value is saved in the project. Only the visible color name is translated.
    internal static string Color(string? hex, string fallback, UiText text) => hex switch
    {
        null => text.Get("Timeline.ClipMenu.Color.Default"),
        "#E5484D" => text.Get("Timeline.ClipMenu.Color.Red"),
        "#F76B15" => text.Get("Timeline.ClipMenu.Color.Orange"),
        "#FFC53D" => text.Get("Timeline.ClipMenu.Color.Yellow"),
        "#46A758" => text.Get("Timeline.ClipMenu.Color.Green"),
        "#12A594" => text.Get("Timeline.ClipMenu.Color.Teal"),
        "#3E63DD" => text.Get("Timeline.ClipMenu.Color.Blue"),
        "#8E4EC6" => text.Get("Timeline.ClipMenu.Color.Violet"),
        "#D6409F" => text.Get("Timeline.ClipMenu.Color.Pink"),
        _ => fallback,
    };

    internal static string Resync(double frames, UiText text)
    {
        string count = ClipLabels.SyncFrames(frames, text.NumberFormat);
        string key = Math.Round(Math.Abs(frames)) == 1 && Math.Abs(frames) >= 1
            ? "Timeline.ClipMenu.ResyncOne"
            : "Timeline.ClipMenu.ResyncMany";
        return text.Format(key, count);
    }
}
