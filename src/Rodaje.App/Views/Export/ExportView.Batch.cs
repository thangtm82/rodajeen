using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Shell;
using Rodaje.Core.Serialization;
using Rodaje.Export;

namespace Rodaje.App.Views.Export;

/// <summary>«Otros proyectos…»: varios archivos .rodaje entran a la cola con los ajustes de ahora, cada uno junto a su archivo.</summary>
internal sealed partial class ExportView
{
    private void OnProjectsClick(object sender, RoutedEventArgs e) => UiTask.Run(OnProjectsClickAsync());

    private async Task OnProjectsClickAsync()
    {
        if (_model is not { } model || XamlRoot is null)
        {
            return;
        }

        model.SetOutputPath(PathBox.Text);
        if (!model.CanExport)
        {
            return;
        }

        EditorSession session = _services.Session;
        string? projectFolder = session.FilePath is { } file ? Path.GetDirectoryName(file) : null;
        IReadOnlyList<string> picked = FileDialogs.Open(_hwnd, BatchText("Title"), multiple: true, projectFolder, FileDialogs.ProjectFilter);
        if (picked.Count == 0)
        {
            return;
        }

        ProjectBatchPlan plan;
        try
        {
            plan = await Task.Run(() => ProjectBatch.Plan(picked, model.ResolvedSettings(), ProjectSerializer.Load,
                [.. _jobs.Entries.Where(entry => !entry.IsFinished).Select(entry => entry.OutputPath)], session.FilePath));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            session.Notify(NotificationSeverity.Warning, BatchText("CannotPrepare"), ex.Message);
            return;
        }

        string skipped = string.Join("\n", plan.Skipped.Select(s => ProjectBatchText.SkipLine(_text, s)));
        if (plan.Requests.Count == 0)
        {
            session.Notify(NotificationSeverity.Warning, BatchText("NoProjects"), skipped);
            return;
        }

        string presetName = ProjectBatchText.Preset(_text, model.Presets.FirstOrDefault(p => p.Id == model.PresetId));
        var text = new StackPanel { Spacing = 8 };
        text.Children.Add(new TextBlock
        {
            Text = ProjectBatchText.Summary(_text, plan.Requests.Count, presetName),
            TextWrapping = TextWrapping.Wrap,
        });
        text.Children.Add(new TextBlock { Text = string.Join("\n", plan.OutputNames.Select(n => "• " + n)), TextWrapping = TextWrapping.Wrap });
        if (plan.Skipped.Count > 0)
        {
            text.Children.Add(new TextBlock { Text = BatchText("SkippedList") + "\n" + skipped, TextWrapping = TextWrapping.Wrap, Opacity = 0.7 });
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = BatchText("Title"),
            Content = new ScrollViewer { Content = text, MaxHeight = 420 },
            PrimaryButtonText = ExportDialogText.Get(_text, "ExportButton"),
            CloseButtonText = ExportDialogText.Get(_text, "CancelAction"), DefaultButton = ContentDialogButton.Primary,
        };
        if (await DialogGate.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        IReadOnlyList<ExportEntry> entries = _jobs.EnqueueRange(plan.Requests);
        Started?.Invoke(this, entries[0]);
        session.Notify(NotificationSeverity.Informational, BatchText("QueuedTitle"),
            ProjectBatchText.Queued(_text, entries.Count, plan.Skipped.Count));
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private string BatchText(string key) => ProjectBatchText.Format(_text, key);
}
