namespace Rodaje.App.Views.Timeline.Logic;

internal static class TimelinePalette
{
    // The display key is shared; the hex value remains the saved color.
    internal static IReadOnlyList<(string Key, string? Hex)> Choices { get; } =
    [
        ("Timeline.Palette.Default", null),
        ("Timeline.Palette.Red", "#E5484D"),
        ("Timeline.Palette.Orange", "#F76B15"),
        ("Timeline.Palette.Yellow", "#FFC53D"),
        ("Timeline.Palette.Green", "#46A758"),
        ("Timeline.Palette.Teal", "#12A594"),
        ("Timeline.Palette.Blue", "#3E63DD"),
        ("Timeline.Palette.Violet", "#8E4EC6"),
        ("Timeline.Palette.Pink", "#D6409F"),
    ];
}
