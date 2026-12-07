using Rodaje.App.Localization;

namespace Rodaje.App.Services.LongActions;

internal static class LongActionText
{
    internal static string Progress(UiText text, string message) =>
        message.Length == 0 ? text.Get("Operation.InProgress") : message;

    internal static string Started(UiText text, string title) => text.Format("Operation.Started", title);

    internal static string Success(UiText text, string? undoLabel) => string.IsNullOrWhiteSpace(undoLabel)
        ? text.Get("Operation.Done") : text.Format("Operation.DoneDetail", undoLabel);
}
