using Rodaje.App.Localization;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Titles;
using Rodaje.App.Views.Timeline.Logic;
using Rodaje.Core.Editing;

namespace Rodaje.App.Tests.TimelineLogic;

public sealed class ClipMenuLocalizationTests
{
    [Theory]
    [InlineData("en", "All|Effects|Transform|Speed|Volume|Text style|Shadows", "Zoom in|Zoom out|Pan left|Pan right",
        "Not available for still images.", "Copy clips", "Fade in to playhead", "Create compound clip")]
    [InlineData("es", "Todo|Efectos|Transformación|Velocidad|Volumen|Estilo del texto|Sombras", "Acercar|Alejar|Desplazar a la izquierda|Desplazar a la derecha",
        "No aplica a imágenes fijas.", "Copiar clips", "Fundido de entrada hasta el cursor", "Crear clip compuesto")]
    public void SubmenuLabelsAndActionsKeepOriginalIdentities(
        string locale, string attributes, string motions, string stillHelp, string copy, string fade, string compound)
    {
        var text = new UiText(locale);
        Assert.Equal(
            new[] { ClipAttributeKinds.All, ClipAttributeKinds.Effects, ClipAttributeKinds.Transform, ClipAttributeKinds.Speed,
                ClipAttributeKinds.Volume, ClipAttributeKinds.Text, ClipAttributeKinds.Shadow },
            ClipMenuText.AttributeChoices.Select(choice => choice.Kind));
        Assert.Equal(attributes.Split('|'), ClipMenuText.AttributeChoices.Select(choice => text.Raw(choice.Key)));
        Assert.Equal(new[] { "kenBurnsZoomIn", "kenBurnsZoomOut", "kenBurnsPanLeft", "kenBurnsPanRight" },
            ClipMenuText.MotionChoices.Select(choice => choice.Id));
        Assert.Equal(motions.Split('|'), ClipMenuText.MotionChoices.Select(choice => text.Raw(choice.Key)));
        Assert.Equal(stillHelp, text.Raw("Timeline.ClipMenu.StillSpeedUnavailable"));
        Assert.Equal(copy, ShortcutDisplay.Label(ActionIds.CopyClips, "", text));
        Assert.Equal(fade, ShortcutDisplay.Label(TimelineShortcuts.FadeInToCursor, "", text));
        Assert.Equal(compound, ShortcutDisplay.Label(TimelineShortcuts.CreateCompound, "", text));
    }

    [Theory]
    [InlineData("en", "Default", "Red", "Resync (+0.5 frames)", "Resync (−1 frame)")]
    [InlineData("es", "Por defecto", "Rojo", "Volver a sincronizar (+0,5 fotogramas)", "Volver a sincronizar (−1 fotograma)")]
    public void SwatchesAndSyncOffsetsLocalizeOnlyTheirPresentation(
        string locale, string defaultColor, string red, string fractional, string oneFrame)
    {
        var text = new UiText(locale);
        Assert.Equal(defaultColor, ClipMenuText.Color(null, "", text));
        Assert.Equal(red, ClipMenuText.Color("#E5484D", "", text));
        Assert.Equal("Unknown swatch", ClipMenuText.Color("#012345", "Unknown swatch", text));
        Assert.Equal(fractional, ClipMenuText.Resync(0.5, text));
        Assert.Equal(oneFrame, ClipMenuText.Resync(-1, text));
        Assert.Equal("+0,5", ClipLabels.SyncFrames(0.5));
    }
}
