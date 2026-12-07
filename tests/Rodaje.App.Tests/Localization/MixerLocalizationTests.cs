using Rodaje.App.Localization;
using Rodaje.App.Services.Audio;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Localization;

public sealed class MixerLocalizationTests
{
    [Theory]
    [InlineData("en", "Voices", "Music", "Effects", "Mix")]
    [InlineData("es", "Voces", "Música", "Efectos", "Mezcla")]
    public void StandardBusMenuDoesNotDuplicateStoredBusesOrRewriteRouting(string locale, string voice, string music, string effects, string mix)
    {
        var text = new UiText(locale);
        var ids = new SequentialIdGenerator();
        Project project = ProjectFactory.CreateDefault("Mixer preview", ids, Rational.Fps30);
        Sequence seq = project.Sequences[0];
        string[] original = ["Voces", "Música", "Efectos", "Nhạc nền"];
        seq.AudioBuses = original.Select((name, index) => new AudioBus { Id = "existing-" + index, Name = name }).ToList();
        Track track = seq.AudioTracks[0];
        track.Name = "Giọng kể {0}";
        track.Output = seq.AudioBuses[0].Id;
        track.Sends = [new AudioSend { BusId = seq.AudioBuses[3].Id, GainDb = -12.5, PreFader = true }];
        var history = new UndoStack(project);
        string before = ProjectSerializer.Serialize(project);

        Assert.Equal([voice, music, effects], MixerModel.StandardBuses.Select(name => MixerText.StandardBusCaption(text, name)));
        var (choices, selected) = StripOutputChoices.Build(seq.AudioBuses, track.Output, text);
        Assert.Equal(new[] { mix }.Concat(original), choices.Labels);
        Assert.True(choices.TryGet(selected, out string? destination));
        Assert.Equal(track.Output, destination);
        var strips = MixerModel.Strips(seq, Time.Zero);
        Assert.Equal(mix, MixerText.StripCaption(text, strips[^1]));
        Assert.Equal(track.Name, MixerText.StripCaption(text, strips[0]));
        Assert.Equal("Nhạc nền", MixerText.StripCaption(text, strips[^2]));

        void ChooseTrio()
        {
            IReadOnlyList<string> missing = MixerModel.MissingBuses(seq.AudioBuses, MixerModel.StandardBuses);
            if (missing.Count > 0)
                history.Execute(Edits.AddBuses(seq.Id, missing, ids));
        }

        ChooseTrio();
        Assert.False(history.CanUndo);
        Assert.Equal(before, ProjectSerializer.Serialize(project));

        // The partial-trio case creates only the missing canonical name, never the translated caption.
        seq.AudioBuses.RemoveAt(2);
        Assert.Equal(["Efectos"], MixerModel.MissingBuses(seq.AudioBuses, MixerModel.StandardBuses));
        ChooseTrio();
        Sequence after = Assert.Single(project.Sequences);
        Assert.Equal(["Voces", "Música", "Nhạc nền", "Efectos"], after.AudioBuses.Select(bus => bus.Name));
        Assert.Equal("existing-0", after.AudioTracks[0].Output);
        AudioSend send = Assert.Single(after.AudioTracks[0].Sends);
        Assert.Equal("existing-3", send.BusId);
        Assert.Equal(-12.5, send.GainDb);
        Assert.True(send.PreFader);
        Assert.True(history.CanUndo);
    }

    [Theory]
    [InlineData("en", "−12.5 · I −16.1 LUFS", "Peak +6.0 dBTP", "Peak −∞ dBTP", "−3.5", "L 30")]
    [InlineData("es", "−12,5 · I −16,1 LUFS", "Pico +6,0 dBTP", "Pico −∞ dBTP", "−3,5", "I 30")]
    public void RawReadoutsKeepRangePrecisionAndSilence(string locale, string loudness, string peak, string reset, string fader, string pan)
    {
        var text = new UiText(locale);
        Assert.Equal(loudness, MixerText.Loudness(text, -12.5, -16.1));
        Assert.Equal("−∞ · I −∞ LUFS", MixerText.Loudness(text, -70, double.NaN));
        Assert.Equal(peak, MixerText.TruePeak(text, 6));
        Assert.Equal(reset, MixerText.TruePeak(text, double.NegativeInfinity));
        Assert.Equal(fader, MixerText.FaderDb(text, -3.5));
        Assert.Equal("−∞", MixerText.FaderDb(text, -60));
        Assert.Equal(pan, MixerText.Pan(text, -30));
        Assert.Equal("C", MixerText.Pan(text, 0.49));
    }

    [Theory]
    [InlineData("en", "Dotted eighth note", "Voice clarity", "Social media voice")]
    [InlineData("es", "Corchea con puntillo", "Voz: claridad", "Voz para redes")]
    public void NotesAndFactoryPresetsKeepOriginalOrderAndIds(string locale, string division, string equalizer, string compressor)
    {
        var text = new UiText(locale);
        Assert.Equal(10, MixerText.BeatLabels(text).Count());
        Assert.Equal(division, MixerText.BeatLabels(text).ElementAt(7));
        InsertPreset preset = InsertPresets.For(BuiltInEffects.Equalizer)[0];
        Assert.Equal("eq-claridad", preset.Id);
        Assert.Equal(equalizer, MixerText.Preset(text, preset));
        InsertPreset voice = Assert.Single(InsertPresets.For(BuiltInEffects.Compressor), p => p.Id == "voz-redes");
        Assert.Equal(compressor, MixerText.Preset(text, voice));

        foreach (InsertPreset factoryPreset in BuiltInEffects.AudioInserts.SelectMany(InsertPresets.For))
        {
            Assert.False(string.IsNullOrWhiteSpace(MixerText.Preset(text, factoryPreset)));
            Assert.False(string.IsNullOrWhiteSpace(MixerText.Preset(text, factoryPreset, help: true)));
            Assert.Contains("Mixer.Preset." + factoryPreset.Id + ".Name", text.Keys.Concat(
                text.Keys.Where(k => k.StartsWith("AudioPreset.", StringComparison.Ordinal)).Select(k => "Mixer.Preset." + k["AudioPreset.".Length..])));
        }
    }
}
