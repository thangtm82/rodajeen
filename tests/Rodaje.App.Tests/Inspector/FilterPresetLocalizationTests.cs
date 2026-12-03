using Rodaje.App.Localization;
using Rodaje.App.Services.Effects;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Packages;
using Rodaje.Packages.Content;

namespace Rodaje.App.Tests.Inspector;

public sealed class FilterPresetLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Fact]
    public void LocalizedSaveCopyDoesNotChangeDefaultFileNameOrPresetId()
    {
        Assert.Equal("Preset name", _english.Get("Inspector.Filters.Preset.Name"));
        Assert.Equal("Nombre del preset", _spanish.Get("Inspector.Filters.Preset.Name"));
        Assert.Equal("None", FilterPresetText.Summary(_english, 0));
        Assert.Equal("ninguno", FilterPresetText.Summary(_spanish, 0));
        Assert.Equal("3 presets", FilterPresetText.Summary(_english, 3));
        Assert.Equal("Sắc ấm", FilterPresetText.Source(_english, false, "Sắc ấm"));

        using var untouched = new TempDirectory();
        using var cleared = new TempDirectory();
        using var custom = new TempDirectory();
        var blur = new EffectInstance { Id = "blur", Type = BuiltInEffects.Blur };
        blur.Options[BuiltInEffects.BlurOptions.Kind] = "radial";

        string first = FilterPresetFile.Save(untouched.Path, FilterPresetText.SavedName(FilterPresetText.DefaultName), [blur], Time.Zero);
        string second = FilterPresetFile.Save(cleared.Path, FilterPresetText.SavedName("   "), [blur], Time.Zero);
        string named = FilterPresetFile.Save(custom.Path, FilterPresetText.SavedName(" Sắc ấm "), [blur], Time.Zero);
        Assert.Equal("mi-preset.json", Path.GetFileName(first));
        Assert.Equal(Path.GetFileName(first), Path.GetFileName(second));
        Assert.Equal(File.ReadAllText(first), File.ReadAllText(second));
        using FileStream defaults = File.OpenRead(first);
        FilterPreset preset = ContentReaders.ReadFilter(defaults);
        Assert.Equal("propios.mi-preset", preset.Id);
        Assert.Equal("Mi preset", preset.Name);
        Assert.Equal("radial", Assert.Single(preset.Effects).Options[BuiltInEffects.BlurOptions.Kind]);
        using FileStream namedStream = File.OpenRead(named);
        Assert.Equal("Sắc ấm", ContentReaders.ReadFilter(namedStream).Name);
    }

    [Fact]
    public void LutLabelsChangeWithoutChangingFilePackageOrPickerValues()
    {
        const string canonical = "looks@1.0.0/cine";
        const string legacy = "looks@1.0.0/cine-legacy";
        const string missing = "missing@1.0.0/lut";
        var pkg = new InstalledPackage(new PackageManifest
        {
            FormatVersion = 1,
            Id = "looks",
            Version = PackageVersion.Parse("1.0.0"),
            Kind = PackageKind.Content,
            Name = "Gói màu",
            Author = "Author",
            License = "CC0-1.0",
            Apps = ["rodaje"],
            Items = [new PackageItem("cine", ItemKind.Lut, "Sắc ấm", "cine.cube") { LegacyId = "cine-legacy" }],
        }, Path.GetTempPath(), PackageOrigin.Installed);
        var installed = new PackageScan([pkg], []);
        string file = LutReference.FilePrefix + "LUTs/Đà Nẵng.cube";
        foreach (string current in new[] { "", legacy, file, missing })
        {
            (ChoiceList<string?> en, int englishIndex) = LutChoices.Build(_english, installed, current);
            (ChoiceList<string?> es, int spanishIndex) = LutChoices.Build(_spanish, installed, current);
            Assert.Equal(englishIndex, spanishIndex);
            Assert.Equal<string?>(en.Values, es.Values);
            Assert.Equal(current == legacy ? canonical : current, en.Values[englishIndex]);
            Assert.Equal("No LUT", en.Labels[0]);
            Assert.Equal("Sin LUT", es.Labels[0]);
            Assert.Equal("Sắc ấm · Gói màu", en.Labels[1]);
            Assert.Equal(en.Labels[1], es.Labels[1]);
            Assert.Equal("Load .cube…", en.Labels[^1]);
            Assert.Equal("Cargar .cube…", es.Labels[^1]);
            Assert.Null(en.Values[^1]);
            if (current == file)
            {
                Assert.Equal("Đà Nẵng (file)", en.Labels[englishIndex]);
                Assert.Equal("Đà Nẵng (archivo)", es.Labels[spanishIndex]);
            }
            else if (current == missing)
            {
                Assert.Equal(missing + " (package missing)", en.Labels[englishIndex]);
                Assert.Equal(missing + " (falta el paquete)", es.Labels[spanishIndex]);
            }
        }
    }
}
