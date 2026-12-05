using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Interchange;
using Rodaje.App.Shell;
using Rodaje.Core.Interchange;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Interchange;

/// <summary>
/// El informe de pérdidas del intercambio: el resumen agrupado antes de exportar («12 clips pierden el color») y la lista
/// completa con el TC de la secuencia después, con «Copiar» y «Guardar como .txt».
/// </summary>
internal static class InterchangeReportDialog
{
    /// <summary>Antes de exportar: lo que no llega igual a <paramref name="format"/>. Verdadero si se sigue.</summary>
    public static async Task<bool> ConfirmAsync(EditorServices services, UiText text, InterchangeFormat format, InterchangeReport preview)
    {
        if (services.Shell.XamlRoot is not { } root)
        {
            return true;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = InterchangeUiText.Format(text, "ConfirmTitle", Name(format)),
            Content = Scrolling(new TextBlock
            {
                Text = InterchangeUiText.Get(text, "ConfirmIntro") + "\n\n• " + string.Join("\n• ", InterchangeUiText.Summary(text, preview)),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
            }),
            PrimaryButtonText = InterchangeUiText.Get(text, "ConfirmExport"),
            CloseButtonText = InterchangeUiText.Get(text, "Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        return await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary;
    }

    /// <summary>La lista completa de un intercambio ya hecho.</summary>
    public static async Task ShowAsync(EditorServices services, UiText locale, string title, InterchangeReport report, Sequence sequence, InterchangeOptions options)
    {
        if (services.Shell.XamlRoot is not { } root)
        {
            return;
        }

        string text = InterchangeUiText.Report(locale, report, sequence, options);
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = InterchangeUiText.Format(locale, "ReportTitle", title),
            Content = Scrolling(new TextBlock
            {
                Text = text.Length == 0 ? InterchangeUiText.Get(locale, "ReportEmpty") : text,
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
            }),
            PrimaryButtonText = InterchangeUiText.Get(locale, "Copy"),
            SecondaryButtonText = InterchangeUiText.Get(locale, "SaveText"),
            CloseButtonText = InterchangeUiText.Get(locale, "Close"),
            DefaultButton = ContentDialogButton.Close,
        };
        ContentDialogResult? result = await DialogGate.ShowAsync(dialog);
        if (result == ContentDialogResult.Primary)
        {
            var package = new global::Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(text);
            Rodaje.App.Shell.SystemAccess.SetClipboard(package);
        }
        else if (result == ContentDialogResult.Secondary
            && FileDialogs.Save(InterchangeCommands.Owner(services), InterchangeUiText.Get(locale, "SaveTitle"), $"{sequence.Name} - informe", "txt",
                services.Settings.Current.LastProjectFolder, (InterchangeUiText.Get(locale, "TextFiles"), "*.txt")) is { } path)
        {
            await File.WriteAllTextAsync(path, text, new UTF8Encoding(true));
        }
    }

    private static ScrollViewer Scrolling(UIElement content) => new() { Content = content, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    private static string Name(InterchangeFormat format) => format switch
    {
        InterchangeFormat.Edl => "EDL CMX 3600",
        InterchangeFormat.Fcpxml => "FCPXML",
        _ => "OpenTimelineIO",
    };
}
