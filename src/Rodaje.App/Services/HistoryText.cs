using Rodaje.App.Localization;
using Rodaje.Core.Commands;

namespace Rodaje.App.Services;

// A caption is presentation metadata; Description remains the canonical text for journal and room traffic.
internal readonly record struct HistoryCaption(string? Key, object? Argument = null, bool IsAction = false, string? ArgumentCatalogKey = null)
{
    internal string Display(UiText text, string fallback)
    {
        if (Key is not { } key)
        {
            return fallback;
        }

        string catalogKey = IsAction ? "Inspector.History.Action." + key : key;
        object? displayArgument = ArgumentCatalogKey is { } argumentKey && Argument is string canonical
            ? text.GetOr(argumentKey, canonical) : Argument;
        return displayArgument is { } argument ? text.Format(catalogKey, argument) : text.GetOr(catalogKey, fallback);
    }
}

internal static class HistoryText
{
    internal static HistoryCaption CommandCaption(ICommand command) => command switch
    {
        SequenceEditCommand { HistoryLabelId: { } action } => Action(action),
        CompositeCommand { HistoryLabelId: { } action } => Action(action),
        EditTranscriptCommand { HistoryLabelId: { } action } => Action(action),
        AddMediaCommand => Action("ImportMedia"),
        RemoveMediaCommand => Action("RemoveMedia"),
        AddSequenceCommand => Action("AddSequence"),
        RemoveSequenceCommand => Action("RemoveSequence"),
        RenameProjectCommand => Action("RenameProject"),
        RelinkMediaCommand { MediaCount: 1 } => Action("RelinkOne"),
        RelinkMediaCommand relink => new("Inspector.History.Action.RelinkMany", relink.MediaCount),
        _ => default,
    };

    internal static string Summary(UiText text, int applied) =>
        text.Format(applied == 1 ? "Inspector.History.Summary.One" : "Inspector.History.Summary.Many", applied);

    internal static string RowName(UiText text, int position, string description, bool applied, bool current, bool saved)
    {
        string name = text.Format("Inspector.History.Row.Name", position, description);
        if (current)
        {
            name = text.Format("Inspector.History.Row.State", name, text.Get("Inspector.History.Row.Current"));
        }
        else if (!applied)
        {
            name = text.Format("Inspector.History.Row.State", name, text.Get("Inspector.History.Row.Undone"));
        }

        return saved ? text.Format("Inspector.History.Row.State", name, text.Get("Inspector.History.Row.Saved")) : name;
    }

    private static HistoryCaption Action(string id) => new(id, IsAction: true);
}
