using System.Text.Json;
using Rodaje.App.Services;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Tests.Support;
using Rodaje.Core.Commands;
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
    [InlineData("""{"scale":120,"delete":1}""")]
    [InlineData("""{"rotation":361}""")]
    [InlineData("""{"scale":0}""")]
    [InlineData("""{"scale":1e999}""")]
    [InlineData("""{"opacity":101}""")]
    [InlineData("""{"opacity":"80"}""")]
    [InlineData("""{"scale":120,"scale":150}""")]
    public void Rejects_the_whole_invalid_proposal(string json) =>
        Assert.Throws<JsonException>(() => AiEditor.Plan.Parse(json));

    [Fact]
    public void Applies_only_the_approved_values_in_one_undo_step() => UiThread.Run(async () =>
    {
        var session = new EditorSession(new FakePlayback(), new FakeProber().Video("a.mp4", 10),
            new FakeDialogs(), new SequentialIdGenerator());
        await session.OpenFilesAsync([Path.GetFullPath("a.mp4")]);
        string id = session.MainTrack!.Clips[0].Id;
        int before = session.History.Count;
        var plan = AiEditor.Plan.Parse("""{"scale":125,"rotation":-15,"opacity":60}""");
        Assert.Equal(before, session.History.Count);
        Assert.True(session.Execute(plan.Command(session.SequenceId, id, Time.FromSeconds(2))));
        Assert.Equal(before + 1, session.History.Count);
        var transform = ClipPropertyEditor.FindEffect(session.Sequence.GetClip(id).Clip, BuiltInEffects.Transform)!;
        Assert.Equal(1.25, transform.Parameters[T.Scale].Value);
        Assert.Equal(-15, transform.Parameters[T.Rotation].Value);
        Assert.Equal(0.6, transform.Parameters[T.Opacity].Value);
        session.Undo();
        Assert.Null(ClipPropertyEditor.FindEffect(session.Sequence.GetClip(id).Clip, BuiltInEffects.Transform));
    });
}
