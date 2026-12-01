using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;

namespace Rodaje.App.Shell;

/// <summary>
/// Ayuda › Hoja de atajos (imprimible)…: todos los atajos del estilo actual en un HTML, donde diga el diálogo de guardar
/// (Documentos la primera vez; después, la última carpeta elegida para las hojas y los mapas de atajos).
/// </summary>
#pragma warning disable CA1001 // Lo descartable se libera en OnClosed (MainWindow.xaml.cs).
internal sealed partial class MainWindow
#pragma warning restore CA1001
{
    private async Task SaveShortcutSheetAsync()
    {
        UiText text = UiText.Current;
        string? path;
        try
        {
            path = FileDialogs.Save(_hwnd, text.Get("Shortcuts.Sheet.SaveFullTitle"), SheetFiles.FullSheetName, "html",
                FileDialogFolderPolicy.SaveFolder(_settings.Current, SaveDialogKind.Shortcuts), (text.Get("Shortcuts.Sheet.FilterHtml"), SheetFiles.HtmlFilter.Spec));
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            Session.Notify(NotificationSeverity.Warning, text.Get("Shortcuts.Sheet.Title"), text.Format("Shortcuts.Sheet.DialogError", ex.Message));
            return;
        }

        if (path is null)
        {
            return;
        }

        FileDialogFolderPolicy.RememberSave(_settings.Current, SaveDialogKind.Shortcuts, path);
        ShortcutRegistry registry = _router.Registry;
        string preset = ShortcutDisplay.Preset(registry.Preset, text);
        string html = ShortcutGuide.ToHtml(registry, text.Format("Shortcuts.Sheet.FullSubtitle", preset, DateTime.Now), text);
        try
        {
            await File.WriteAllTextAsync(path, html, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Session.Notify(NotificationSeverity.Error, text.Get("Shortcuts.Sheet.SaveFailed"), ex.Message);
            return;
        }

        var open = new NotificationAction(text.Get("Shortcuts.Sheet.Open"), () =>
        {
            try
            {
                using Process? _ = Rodaje.App.Shell.SystemAccess.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                Session.Notify(NotificationSeverity.Warning, text.Get("Shortcuts.Sheet.Title"), text.Format("Shortcuts.Sheet.OpenError", path, ex.Message));
            }
        });
        string name = Path.GetFileName(path);
        string folder = Path.GetDirectoryName(path) ?? path;
        Session.Notify(NotificationSeverity.Success, text.Get("Shortcuts.Sheet.FullSaved"), text.Format("Shortcuts.Sheet.FullSavedBody", name, folder), open);
    }
}
