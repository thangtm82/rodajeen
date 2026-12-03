using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.Inspector;

public sealed class TitleInspectorLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void LocalizedAnimationSummaryDoesNotChangeTheCurvesOrDuration()
    {
        var animation = new StyleAnimation
        {
            DurationSeconds = 0.45,
            Curves = new() { ["x"] = [], ["y"] = [], ["opacity"] = [], ["customCurve"] = [] },
            Unit = TextUnit.Word,
            Stagger = 0.3,
        };
        StyleAnimation before = animation.Clone();

        Assert.Equal("Entry: 0.45 s · position, opacity, customCurve", TitleInspectorText.Animation(_english, animation, entry: true));
        Assert.Equal("Salida de 0,45 s · posición, opacidad, customCurve", TitleInspectorText.Animation(_spanish, animation, entry: false));
        Assert.Equal("This style has no exit animation.", TitleInspectorText.Animation(_english, null, entry: false));
        Assert.True(animation.ContentEquals(before));
    }

    [Fact]
    public void StyleAndFontNamesRemainLiteralInLocalizedMessages()
    {
        const string style = "Chữ đẹp {đỏ}";
        Assert.Equal("Chữ đẹp {đỏ} (edited)", TitleInspectorText.StyleName(_english, style));
        Assert.Equal("Chữ đẹp {đỏ} (cambiado)", TitleInspectorText.StyleName(_spanish, style));
        Assert.Equal("Custom", TitleInspectorText.StyleName(_english, null));
        Assert.Equal("Font “Nét Việt” comes from package “my.fonts”, which is not installed. This clip uses “Noto Sans”.",
            TitleInspectorText.FontFallback(_english, "Nét Việt", "my.fonts", "Noto Sans"));
        Assert.Equal("La fuente «Nét Việt» viene del paquete «my.fonts», que no está instalado: se verá con «la fuente del sistema».",
            TitleInspectorText.FontFallback(_spanish, "Nét Việt", "my.fonts", null));
    }
}
