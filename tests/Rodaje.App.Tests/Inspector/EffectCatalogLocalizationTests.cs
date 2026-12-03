using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.Packages;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;

namespace Rodaje.App.Tests.Inspector;

public sealed class EffectCatalogLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Theory]
    [InlineData("en", "Blur", "Crossfade", "Color and LUT")]
    [InlineData("es", "Desenfoque", "Fundido cruzado", "Color y LUT")]
    public void Registry_and_picker_have_locale_labels_without_changing_effect_keys(
        string language, string blur, string crossfade, string color)
    {
        UiText localized = language == "en" ? _english : _spanish;
        foreach (EffectDefinition effect in EffectRegistry.All)
        {
            // Raw checks each locale rather than accepting a fallback from English.
            Assert.Equal(localized.Raw("Inspector.Effect." + effect.Type + ".Name"), EffectUi.Name(localized, effect.Type));
            Assert.Equal(localized.Raw("Inspector.Effect." + effect.Type + ".Description"), EffectUi.Description(localized, effect.Type));
            Assert.False(string.IsNullOrWhiteSpace(EffectUi.Description(localized, effect.Type)));
        }

        Assert.Equal(blur, Assert.Single(EffectCatalog.For(localized, TrackKind.Video), e => e.Type == BuiltInEffects.Blur).Name);
        Assert.Equal(crossfade, Assert.Single(LibraryElements.BuiltIn(localized, LibraryCategory.Transitions),
            e => e.Reference == BuiltInTransitions.Crossfade).Name);
        Assert.Equal(color, Assert.Single(LibraryElements.BuiltIn(localized, LibraryCategory.Filters),
            e => e.Reference == BuiltInEffects.Color).Name);
        Assert.Equal("missing-package/Hiệu ứng", EffectUi.Name(localized, "missing-package/Hiệu ứng"));
        Assert.Equal("", EffectUi.Description(localized, "missing-package/Hiệu ứng"));
    }

    [Fact]
    public void Picker_and_library_keep_identical_membership_and_order_across_locales()
    {
        foreach (TrackKind track in new[] { TrackKind.Video, TrackKind.Audio })
        {
            Assert.Equal(EffectCatalog.For(_english, track).Select(e => (e.Type, e.Kind, e.IsRendered)),
                EffectCatalog.For(_spanish, track).Select(e => (e.Type, e.Kind, e.IsRendered)));
        }

        foreach (LibraryCategory category in new[] { LibraryCategory.Effects, LibraryCategory.Filters, LibraryCategory.Transitions })
        {
            Assert.Equal(LibraryElements.BuiltIn(_english, category).Select(e => (e.Reference, e.Kind, e.Source)),
                LibraryElements.BuiltIn(_spanish, category).Select(e => (e.Reference, e.Kind, e.Source)));
        }
    }
}
