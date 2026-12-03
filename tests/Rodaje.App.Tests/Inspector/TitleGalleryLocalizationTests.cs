using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Model;
using Rodaje.Core.Text;

namespace Rodaje.App.Tests.Inspector;

public sealed class TitleGalleryLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void PresetCaptionsDoNotAffectMatchingOrAnimationData()
    {
        foreach (TextAnimationPreset preset in TextAnimationPresets.All)
        {
            StyleAnimation entry = preset.In(order: UnitOrder.Edges);
            StyleAnimation exit = preset.Out(order: UnitOrder.Backward);
            Assert.Equal(preset.Name, TitleGalleryText.Preset(_spanish, preset));
            Assert.Equal(preset.Description, TitleGalleryText.Preset(_spanish, preset, help: true));
            Assert.Equal(_english.Raw($"Inspector.Text.Pro.Preset.{preset.Id}.Name"), TitleGalleryText.Preset(_english, preset));
            Assert.Equal(_english.Raw($"Inspector.Text.Pro.Preset.{preset.Id}.Help"), TitleGalleryText.Preset(_english, preset, help: true));
            Assert.Equal(preset, TextAnimationPresets.Match(entry, entry: true));
            Assert.Equal(preset, TextAnimationPresets.Match(exit, entry: false));
        }

        StyleAnimation typewriter = TextAnimationPresets.Find("maquina")!.In();
        StyleAnimation snapshot = typewriter.Clone();
        Assert.Equal("In: Typewriter per letter", TitleGalleryText.Describe(_english, typewriter, entry: true));
        Assert.Equal("Entrada: Máquina de escribir por letra", TitleGalleryText.Describe(_spanish, typewriter, entry: true));
        Assert.True(snapshot.ContentEquals(typewriter));
        Assert.Equal("No exit animation", TitleGalleryText.Describe(_english, null, entry: false));
    }

    [Fact]
    public void GalleryOnlyTranslatesBuiltInReferences()
    {
        const string styleId = "rodaje.subtitle.words";
        Assert.Equal("Word by word", TitleGalleryText.Style(_english, true, styleId, "Palabra a palabra"));
        Assert.Equal("Palabra a palabra", TitleGalleryText.Style(_spanish, true, styleId, "Palabra a palabra"));
        Assert.Equal("Chữ Việt", TitleGalleryText.Style(_english, false, styleId, "Chữ Việt"));
        Assert.Equal("Nhà làm", TitleGalleryText.Style(_english, false, "vn.text@1.0/caption", "Nhà làm"));
        Assert.Equal("Style without translation", TitleGalleryText.Style(_english, true, "unknown", "Style without translation"));
    }
}
