using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.Core.Effects;
using Rodaje.Core.Model;
using Rodaje.Packages;

namespace Rodaje.App.Tests.Inspector;

public class TransitionLocalizationTests
{
    private readonly UiText _english = new("en");
    private readonly UiText _spanish = new("es");

    [Theory]
    [InlineData("en", "Linear", "Blinds", "Right", "1.25", "Color border")]
    [InlineData("es", "Lineal", "Persianas", "derecha", "1,25", "Borde de color")]
    public void EditorDisplaysLocaleWithoutChangingRegistry(string locale, string linear, string blinds, string right, string seconds, string border)
    {
        UiText text = locale == "es" ? _spanish : _english;
        Assert.Equal(linear, TransitionText.Curve(text, null));
        Assert.Equal(blinds, TransitionText.Get(text, "Gradient." + EffectRegistry.LumaGradients[^1]));
        Assert.Contains(right, TransitionText.Get(text, "Direction." + EffectRegistry.PushDirections[1]),
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(seconds, TransitionText.DefaultMessage(text, BuiltInTransitions.Crossfade, 1.25), StringComparison.Ordinal);
        Assert.Contains(seconds, TransitionText.Format(text, "Curve.BezierCoordinates", 1.25, 0.25, 0.75, 0.9), StringComparison.Ordinal);

        ParameterSpec spec = ParameterSpec.For(BuiltInTransitions.Wipe, BuiltInTransitions.CommonParameters.BorderWidth, default);
        Assert.Equal(border, InspectorParameterText.Label(text, spec));
        Assert.Equal("borderWidth", spec.Name);
        Assert.Equal(100, spec.DisplayFactor);

        foreach (EffectDefinition effect in EffectRegistry.Transitions)
        {
            foreach (ParameterSpec parameter in ParameterSpec.ForEffect(effect.Type, default))
            {
                Assert.Equal(text.Raw("Inspector.Parameter." + effect.Type + "." + parameter.Name),
                    InspectorParameterText.Label(text, parameter));
            }
        }

        string cut = TransitionText.Format(text, "Cut", "Cảnh 1 {A}", "Thăng Long");
        Assert.Contains("Cảnh 1 {A}", cut, StringComparison.Ordinal);
        Assert.Contains("Thăng Long", cut, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TrackKind.Audio)]
    [InlineData(TrackKind.Video)]
    public void TypeListKeepsIdentityOrderAndSelection(TrackKind kind)
    {
        string type = TransitionEditor.TypesFor(kind)[^1].Type;
        PackageScan scan = new([], []);
        var en = TransitionChoices.Types(kind, scan, type, "", _english);
        var es = TransitionChoices.Types(kind, scan, type, "", _spanish);

        Assert.Equal<(string Type, string Preset)>(en.List.Values, es.List.Values);
        Assert.Equal(en.Selected, es.Selected);
        Assert.Equal((type, ""), en.List.Values[en.Selected]);
        Assert.Equal(TransitionEditor.TypesFor(kind).Count, en.List.Count);
        Assert.NotEqual(en.List.Labels[en.Selected], es.List.Labels[es.Selected]);
    }

    [Fact]
    public void PresetNameAndReferenceStayUntouched()
    {
        var package = new InstalledPackage(new PackageManifest
        {
            FormatVersion = 1,
            Id = PackageLibrary.OwnPackageId,
            Version = PackageVersion.Parse("1.0.0"),
            Kind = PackageKind.Content,
            Name = "Propios",
            Author = "Test",
            License = "CC0-1.0",
            Apps = ["rodaje"],
            Items = [new PackageItem("thang-long", ItemKind.Transition, "Thăng Long")],
        }, Path.GetTempPath(), PackageOrigin.Own);
        var scan = new PackageScan([package], []);
        string reference = scan.Items(ItemKind.Transition).Single().Reference.ToString();

        var en = TransitionChoices.Types(TrackKind.Video, scan, BuiltInTransitions.Preset, reference, _english);
        var es = TransitionChoices.Types(TrackKind.Video, scan, BuiltInTransitions.Preset, reference, _spanish);
        Assert.Equal(en.Selected, es.Selected);
        Assert.Equal((BuiltInTransitions.Preset, reference), en.List.Values[en.Selected]);
        Assert.Equal(en.List.Values[en.Selected], es.List.Values[es.Selected]);
        Assert.Equal("Thăng Long · Mine", en.List.Labels[en.Selected]);
        Assert.Equal("Thăng Long · Mía", es.List.Labels[es.Selected]);

        var missing = TransitionChoices.Types(TrackKind.Video, new PackageScan([], []), BuiltInTransitions.Preset, reference, _english);
        Assert.Equal(en.List.Values[en.Selected], missing.List.Values[missing.Selected]);
        Assert.Equal(reference + " (missing package)", missing.List.Labels[missing.Selected]);
    }
}
