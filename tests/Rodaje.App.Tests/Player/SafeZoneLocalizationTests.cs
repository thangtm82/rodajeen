using Rodaje.App.Localization;
using Rodaje.App.Services.SafeZones;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Player;
using Rodaje.Packages;
using Rodaje.Packages.Content;

namespace Rodaje.App.Tests.Player;

public sealed class SafeZoneLocalizationTests
{
    [Theory]
    [InlineData("en", "Vertical short with buttons below (9:16)", "Search and menu", "Designed for 9:16; the project is 16:9.", "Phụ đề {0} (custom) · 9:16")]
    [InlineData("es", "Vertical corto con botones abajo (9:16)", "Búsqueda y menú", "Pensadas para 9:16; el proyecto es 16:9.", "Phụ đề {0} (propias) · 9:16")]
    public void FactoryTextDoesNotChangeGuideGeometryOrCustomPresetData(
        string locale, string factoryName, string factoryLabel, string warning, string ownMenu)
    {
        using var root = new TempDirectory();
        PackageLocations locations = PackageLocations.Under(root.Path);
        var ui = new UiText(locale);
        var text = new SafeZoneText(ui);
        SafeZoneChoice source = SafeZoneCatalog.Find(SafeZoneCatalog.BuiltIn, "fabrica/youtube-shorts");
        Assert.Equal(factoryName, text.MenuLabel(source));
        Assert.Equal(factoryLabel, text.ZoneLabel(source, 0));
        Assert.Equal("Búsqueda y menú", source.Preset.Zones[0].Label);
        Assert.Equal("youtube-shorts", source.Preset.Id);
        Assert.Null(text.AspectTip(source, 1080, 1920));
        Assert.Equal(warning, text.AspectTip(source, 1920, 1080));

        SafeZonePreset draft = SafeZoneEditing.CopyForEdit(null, source, 1080, 1920);
        Assert.True(draft.Fits(1080, 1920));
        Assert.Equal(source.Preset.Zones, draft.Zones);
        Assert.Equal(source.Preset.Center, draft.Center);
        SafeZonePreset horizontal = SafeZoneEditing.CopyForEdit(null, source, 1920, 1080);
        Assert.True(horizontal.Fits(1920, 1080)); // Uses the active sequence aspect, not the source preset aspect.
        Assert.Equal(source.Preset.Zones, horizontal.Zones);

        string suggestion = text.EditorName(null, source);
        Assert.StartsWith(factoryName, suggestion, StringComparison.Ordinal);
        Assert.Equal(source.Name + " (mías)", SafeZoneText.SavedName(suggestion, suggestion, draft.Name));
        Assert.Equal("Mis zonas", SafeZoneText.SavedName(text.EditorName(null, null), text.EditorName(null, null),
            SafeZoneEditing.CopyForEdit(null, null, 1080, 1920).Name));
        string authored = SafeZoneText.SavedName("Phụ đề {0}", suggestion, draft.Name);
        SafeZone customFirst = draft.Zones[0] with { Label = "Khung chữ Việt {1}" };
        string reference = SafeZoneCatalog.SaveOwn(locations.Own, draft with { Name = authored, Zones = [customFirst, .. draft.Zones.Skip(1)] });
        Assert.StartsWith("propios@0.0.0/", reference, StringComparison.Ordinal);
        SafeZoneChoice own = SafeZoneCatalog.Find(SafeZoneCatalog.All(PackageLibrary.Scan(locations, "rodaje")), reference);
        Assert.Equal(SafeZoneOrigin.Own, own.Origin);
        Assert.Equal("Phụ đề {0}", own.Name);
        Assert.Equal(ownMenu, text.MenuLabel(own));
        Assert.Equal(customFirst, own.Preset.Zones[0]);
        Assert.Equal("Khung chữ Việt {1}", text.ZoneLabel(own, 0));
        Assert.Equal("Phụ đề {0}", text.EditorName(own, own));
        Assert.Equal(warning, text.AspectTip(own, 1920, 1080));

        // Even when an installed package uses a factory-like ID, its supplied text remains data.
        var package = new SafeZoneChoice("external@1.0.0/short", source.Preset with { Name = "Gói {0}", Zones = [customFirst] }, SafeZoneOrigin.Package);
        Assert.Equal("Gói {0}", text.Name(package));
        Assert.Equal("Khung chữ Việt {1}", text.ZoneLabel(package, 0));
    }

    [Fact]
    public void EveryFactoryDisplayKeyExistsForTheEmbeddedPresetAndZoneOrder()
    {
        var en = new UiText("en");
        var es = new UiText("es");
        foreach (SafeZoneChoice choice in SafeZoneCatalog.BuiltIn)
        {
            string key = "Viewer.SafeZones.Factory." + choice.Preset.Id;
            Assert.Equal(choice.Name, es.Raw(key));
            Assert.False(string.IsNullOrWhiteSpace(en.Raw(key)));
            for (int i = 0; i < choice.Preset.Zones.Count; i++)
            {
                string zone = key + "." + i;
                Assert.Equal(choice.Preset.Zones[i].Label, es.Raw(zone));
                Assert.False(string.IsNullOrWhiteSpace(en.Raw(zone)));
            }
        }
    }
}
