using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Views.Timeline.Logic;

namespace Rodaje.App.Tests.TimelineLogic;

public sealed class TimelineToolbarLocalizationTests
{
    [Theory]
    [InlineData("en", "Magnetic main track", "Tracks, markers & regions", "More editing actions and settings", "Split at playhead", "Undo", "Redo")]
    [InlineData("es", "Pista principal magnética", "Pistas, marcadores y regiones", "Más acciones y ajustes de edición", "Cortar en el cursor", "Deshacer", "Rehacer")]
    public void SelectedSettingsAndCoreActionsHaveLocalizedNames(
        string locale, string magnetic, string ripple, string more, string split, string undo, string redo)
    {
        var text = new UiText(locale);
        var state = new TimelineState { GapBehavior = TimelineGapBehavior.MagneticMainTrack, RippleMode = RippleMode.AllTracksAndMarkers };
        ToolbarLayoutState compact = TimelineToolbarOverflow.Calculate(1280);
        ToolbarLayoutState overflow = TimelineToolbarOverflow.Calculate(1099);

        Assert.True(compact.ShowDirectSettings);
        Assert.True(compact.ShowMoreButton);
        Assert.False(overflow.ShowDirectSettings);
        Assert.True(overflow.ShowMoreButton);
        Assert.Equal(magnetic, TimelineToolbarText.Gap(state.GapBehavior, text));
        Assert.Equal(ripple, TimelineToolbarText.Ripple(state.RippleMode, text));
        Assert.StartsWith(magnetic + ".", TimelineToolbarText.GapHelp(state.GapBehavior, text), StringComparison.Ordinal);
        Assert.StartsWith(ripple + ".", TimelineToolbarText.RippleHelp(state.RippleMode, text), StringComparison.Ordinal);
        Assert.Equal(more, text.Get("Timeline.Toolbar.More"));
        Assert.Equal(split, ShortcutDisplay.Label(ActionIds.Split, ActionIds.Split, text));
        Assert.Equal(undo, ShortcutDisplay.Label(ActionIds.Undo, ActionIds.Undo, text));
        Assert.Equal(redo, ShortcutDisplay.Label(ActionIds.Redo, ActionIds.Redo, text));
        Assert.Equal(1, (int)state.GapBehavior);
        Assert.Equal(2, (int)state.RippleMode);
    }
}
