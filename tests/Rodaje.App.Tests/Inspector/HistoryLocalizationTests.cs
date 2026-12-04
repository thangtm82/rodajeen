using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.Core.Commands;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;

namespace Rodaje.App.Tests.Inspector;

public sealed class HistoryLocalizationTests
{
    [Theory]
    [InlineData("en", "Split clip", "Rename project", "1 step", "0 steps", "500 steps",
        "Step 500: Split clip · current · saved", "Step 3: Split clip · undone")]
    [InlineData("es", "Cortar clip", "Renombrar proyecto", "1 paso", "0 pasos", "500 pasos",
        "Paso 500: Cortar clip · actual · guardado", "Paso 3: Cortar clip · deshecho")]
    public static void HistoryCaptionsAndCounts(
        string locale, string split, string rename, string one, string none, string many, string current, string undone)
    {
        var text = new UiText(locale);
        SequenceEditCommand command = Edits.Split("seq", "clip", Time.Zero);
        Assert.Equal("Cortar clip", command.Description);
        Assert.Equal("Split", command.HistoryLabelId);
        Assert.Equal(split, HistoryText.CommandCaption(command).Display(text, command.Description));
        var renameCommand = new RenameProjectCommand("Cảnh {lưu}");
        Assert.Equal(rename, HistoryText.CommandCaption(renameCommand).Display(text, renameCommand.Description));

        Assert.Equal(one, HistoryText.Summary(text, 1));
        Assert.Equal(none, HistoryText.Summary(text, 0));
        Assert.Equal(many, HistoryText.Summary(text, 500));
        Assert.Equal(current, HistoryText.RowName(text, 500, split, applied: true, current: true, saved: true));
        Assert.Equal(undone, HistoryText.RowName(text, 3, split, applied: false, current: false, saved: false));

        // Even a verbatim match with a built-in description is opaque if the caller didn't opt in.
        var custom = new SequenceEditCommand("Cortar clip", "seq", _ => { });
        Assert.Equal(custom.Description, HistoryText.CommandCaption(custom).Display(text, custom.Description));
        Assert.Equal("Tấm bia {0}", new HistoryCaption("Inspector.History.FutureAction").Display(text, "Tấm bia {0}"));
    }

    [Theory]
    [InlineData("en", "Relink media", "Relink 2 media items")]
    [InlineData("es", "Volver a enlazar medio", "Volver a enlazar 2 medios")]
    public static void RelinkCaptionsUseTheTypedTargetCount(string locale, string oneLabel, string manyLabel)
    {
        var text = new UiText(locale);
        var first = new MediaRelinkTarget("media-1", "Cảnh {1}.mp4");
        var one = new RelinkMediaCommand([first]);
        var two = new RelinkMediaCommand([first, new MediaRelinkTarget("media-2", "Cảnh {2}.mp4")]);
        Assert.Equal(oneLabel, HistoryText.CommandCaption(one).Display(text, one.Description));
        Assert.Equal(manyLabel, HistoryText.CommandCaption(two).Display(text, two.Description));
        Assert.Equal("Volver a enlazar 2 medios", two.Description);
    }

    [Fact]
    public static void OutermostGroupKeepsItsCaptionWithoutChangingSavedStateOrPayload()
    {
        var project = ProjectFactory.CreateDefault("Hà Nội", new SequentialIdGenerator());
        var history = new UndoStack(project);
        string before = ProjectSerializer.Serialize(project);

        history.BeginGroup("Cambiar velocidad", "Speed");
        history.BeginGroup("Cambiar curva de velocidad", "SpeedCurve");
        history.Execute(new RenameProjectCommand("Tấm bia {bạc}"));
        history.EndGroup();
        history.EndGroup();
        history.MarkClean();

        var outer = Assert.IsType<CompositeCommand>(Assert.Single(history.UndoCommands));
        Assert.Equal("Cambiar velocidad", history.UndoDescription);
        Assert.Equal("Speed", outer.HistoryLabelId);
        string after = ProjectSerializer.Serialize(project);

        Assert.Equal("Change speed", HistoryText.CommandCaption(outer).Display(new UiText("en"), outer.Description));
        Assert.Equal("Cambiar velocidad", HistoryText.CommandCaption(outer).Display(new UiText("es"), outer.Description));
        Assert.True(history.Undo());
        Assert.False(history.IsClean);
        Assert.Same(outer, Assert.Single(history.RedoCommands));
        Assert.Equal("Cambiar velocidad", history.RedoDescription);
        Assert.Equal(before, ProjectSerializer.Serialize(project));

        Assert.True(history.Redo());
        Assert.True(history.IsClean);
        Assert.Equal(after, ProjectSerializer.Serialize(project));
        history.BeginGroup("Sin guardar", "AddTrack");
        history.Execute(new RenameProjectCommand("No guardar"));
        history.CancelGroup();
        Assert.Same(outer, Assert.Single(history.UndoCommands));
        Assert.True(history.IsClean);
        Assert.Equal(after, ProjectSerializer.Serialize(project));

        history.BeginGroup("Tấm bia {bạc}");
        history.Execute(new RenameProjectCommand("Nuevo"));
        history.EndGroup();
        var untagged = Assert.IsType<CompositeCommand>(history.UndoCommands[^1]);
        Assert.Null(untagged.HistoryLabelId);
        Assert.Equal("Tấm bia {bạc}", HistoryText.CommandCaption(untagged).Display(new UiText("en"), untagged.Description));
    }
}
