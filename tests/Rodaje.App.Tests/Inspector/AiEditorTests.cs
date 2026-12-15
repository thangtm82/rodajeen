using System.Text.Json;
using Rodaje.App.Services;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using T = Rodaje.Core.Model.BuiltInEffects.TransformParameters;

namespace Rodaje.App.Tests.Inspector;

public sealed class AiEditorTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("""{"tool_calls":[]}""")]
    [InlineData("""{"tool_calls":[{"name":"delete_project","arguments":{}}]}""")]
    [InlineData("""{"tool_calls":[{"name":"set_video_effect_parameter","arguments":{"effect":"unknown","parameter":"x","value":1}}]}""")]
    [InlineData("""{"tool_calls":[{"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"unknown","value":1}}]}""")]
    [InlineData("""{"tool_calls":[{"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"scale","value":101}}]}""")]
    [InlineData("""{"tool_calls":[{"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"shutterAngle","value":90}}]}""")]
    [InlineData("""{"tool_calls":[{"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"scale","value":"1.25"}}]}""")]
    [InlineData("""{"tool_calls":[{"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"scale","value":1.25}},{"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"scale","value":1.5}}]}""")]
    public void Rejects_invalid_or_unsupported_tool_calls(string json) =>
        Assert.ThrowsAny<JsonException>(() => AiEditor.Plan.Parse(json));

    [Fact]
    public void Registry_exposes_only_registered_animatable_video_parameters()
    {
        string instructions = AiToolRegistry.ModelInstructions();
        Assert.Contains("set_video_effect_parameter", instructions, StringComparison.Ordinal);
        Assert.Contains(BuiltInEffects.Transform, instructions, StringComparison.Ordinal);
        Assert.Contains(BuiltInEffects.Color, instructions, StringComparison.Ordinal);
        Assert.DoesNotContain("shutterAngle", instructions, StringComparison.Ordinal);
    }

    [Fact]
    public void Parses_multiple_distinct_registered_tools()
    {
        var plan = AiEditor.Plan.Parse("""
            {"tool_calls":[
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"scale","value":1.25}},
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"rotation","value":-15}},
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.color","parameter":"exposure","value":1.0}}
            ]}
            """);
        Assert.Contains("scale", plan.Describe(false), StringComparison.Ordinal);
        Assert.Contains("rotation", plan.Describe(false), StringComparison.Ordinal);
        Assert.Contains("exposure", plan.Describe(false), StringComparison.Ordinal);
    }

    [Fact]
    public void Applies_approved_tool_calls_in_one_undo_step() => UiThread.Run(async () =>
    {
        var session = new EditorSession(new FakePlayback(), new FakeProber().Video("a.mp4", 10),
            new FakeDialogs(), new SequentialIdGenerator());
        await session.OpenFilesAsync([Path.GetFullPath("a.mp4")]);
        string id = session.MainTrack!.Clips[0].Id;
        int before = session.History.Count;
        var plan = AiEditor.Plan.Parse("""
            {"tool_calls":[
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"scale","value":1.25}},
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"rotation","value":-15}},
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.transform","parameter":"opacity","value":0.6}},
              {"name":"set_video_effect_parameter","arguments":{"effect":"rodaje.color","parameter":"exposure","value":1.0}}
            ]}
            """);
        Assert.Equal(before, session.History.Count);
        Assert.True(session.Execute(plan.Command(session.SequenceId, id, Time.FromSeconds(2))));
        Assert.Equal(before + 1, session.History.Count);
        var transform = ClipPropertyEditor.FindEffect(session.Sequence.GetClip(id).Clip, BuiltInEffects.Transform)!;
        Assert.Equal(1.25, transform.Parameters[T.Scale].Value);
        Assert.Equal(-15, transform.Parameters[T.Rotation].Value);
        Assert.Equal(0.6, transform.Parameters[T.Opacity].Value);
        var color = ClipPropertyEditor.FindEffect(session.Sequence.GetClip(id).Clip, BuiltInEffects.Color)!;
        Assert.Equal(1.0, color.Parameters[BuiltInEffects.ColorParameters.Exposure].Value);
        session.Undo();
        Assert.Null(ClipPropertyEditor.FindEffect(session.Sequence.GetClip(id).Clip, BuiltInEffects.Transform));
        Assert.Null(ClipPropertyEditor.FindEffect(session.Sequence.GetClip(id).Clip, BuiltInEffects.Color));
    });
}
