using Rodaje.App.Localization;
using Rodaje.App.Services.Settings;
using Rodaje.App.Views.Player;
using Rodaje.Core.Timing;
using Rodaje.Engine.Presentation;

namespace Rodaje.App.Tests.Localization;

public sealed class ViewerLocalizationTests
{
    [Theory]
    [InlineData("en", "Half", "50%", "1:23.5", "Cảnh {0} · In {1} · Out —")]
    [InlineData("es", "Mitad", "50 %", "1:23,5", "Cảnh {0} · E {1} · S —")]
    public void ViewerShowsLocaleTextWithoutChangingTimeSyntax(string language, string half, string zoom, string example, string marks)
    {
        var text = new UiText(language);
        Time position = Time.FromSeconds(1.5);
        Assert.Equal(half, ViewerText.Quality(PreviewQuality.Half, 4, text));
        Assert.Equal("Auto · ¼", ViewerText.Quality(PreviewQuality.Auto, 4, text));
        Assert.Equal(zoom, text.Get("Viewer.Zoom.Half"));
        Assert.Equal(marks.Replace("{1}", Timecode.Format(position), StringComparison.Ordinal),
            ViewerText.Marks("Cảnh {0}", position, null, text));

        string[] examples = ViewerText.TimeExamples(text).Split("; ", StringSplitOptions.None);
        Assert.Equal(example, examples[1]);
        foreach (string input in examples)
        {
            Assert.True(TimeInput.TryParse(input, Rational.Fps30, Time.FromSeconds(60), out _), input);
        }

        Assert.True(TimeInput.TryParse(example, Rational.Fps30, Time.Zero, out Time absolute));
        Assert.Equal(Time.FromFrames(2505, Rational.Fps30), absolute);
        Assert.True(TimeInput.TryParse("+120f", Rational.Fps30, Time.FromSeconds(2), out Time relative));
        Assert.Equal(Time.FromSeconds(6), relative);
        Assert.False(TimeInput.TryParse("1:23.5,1", Rational.Fps30, Time.Zero, out _));
    }
}
