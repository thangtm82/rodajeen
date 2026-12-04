using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Shell;
using Rodaje.Export;

namespace Rodaje.App.Views.Export;

/// <summary>«Varias versiones…»: se marcan varios preajustes y entran todos a la cola con los mismos rango y carpeta.</summary>
internal sealed partial class ExportView
{
    private void OnVersionsClick(object sender, RoutedEventArgs e) => UiTask.Run(OnVersionsClickAsync(sender, e));

    private async Task OnVersionsClickAsync(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model || XamlRoot is null)
        {
            return;
        }

        model.SetOutputPath(PathBox.Text);
        IReadOnlyList<(ExportPreset Preset, string? Origin)> choices = ExportPresetLibrary.DistinctByName(model.Presets);
        var boxes = new List<CheckBox>();
        var list = new StackPanel { Spacing = 2 };
        list.Children.Add(new TextBlock
        {
            Text = ExportVersionsText.Format(_text, "Instructions", model.VersionFolder)
                + (model.VersionsNote(choices.Select(c => c.Preset.Id)) is { } note ? $"\n{note}" : ""),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
        });
        foreach ((ExportPreset preset, string? origin) in choices)
        {
            (string name, string description, string? source, string accessibleName) = ExportVersionsText.Preset(_text, preset, origin is not null);
            var label = new TextBlock { Text = name };
            if (source is not null)
            {
                label.Inlines.Add(new Run { Text = $" · {source}", Foreground = (Brush)Application.Current.Resources["TextMutedBrush"] });
            }

            var box = new CheckBox { Content = label, Tag = preset.Id, IsChecked = preset.Id == model.PresetId };
            AutomationProperties.SetName(box, accessibleName);
            ToolTipService.SetToolTip(box, description);
            boxes.Add(box);
            list.Children.Add(box);
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = ExportVersionsText.Format(_text, "Title"),
            Content = new ScrollViewer { Content = list, MaxHeight = 420 },
            PrimaryButtonText = ExportDialogText.Get(_text, "ExportButton"),
            CloseButtonText = ExportDialogText.Get(_text, "CancelAction"), DefaultButton = ContentDialogButton.Primary,
        };
        if (await DialogGate.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        string[] ids = [.. boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Tag)];
        if (ids.Length == 0)
        {
            return;
        }

        EditorSession session = _services.Session;
        string? projectFolder = session.FilePath is { } file ? Path.GetDirectoryName(file) : null;
        IReadOnlyList<ExportRequest> requests;
        try
        {
            requests = model.CreateVersionRequests(ids, session.Project.Clone(), session.SequenceId, projectFolder);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            session.Notify(NotificationSeverity.Warning, ExportVersionsText.Format(_text, "CannotPrepare"), ex.Message);
            return;
        }

        IReadOnlyList<ExportEntry> entries = _jobs.EnqueueRange(requests);
        Started?.Invoke(this, entries[0]);
        session.Notify(NotificationSeverity.Informational, ExportVersionsText.Format(_text, "QueuedTitle"),
            ExportVersionsText.Queued(_text, entries.Count));
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
