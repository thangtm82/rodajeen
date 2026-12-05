using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Modules;
using Rodaje.App.Services.Settings;
using Rodaje.App.Shell;
using Rodaje.App.Views.Analysis;
using Rodaje.App.Views.Shared;
using Rodaje.Core.Model;
using Rodaje.Media.Gpu;
using Rodaje.Media.Proxies;
using Rodaje.Modules.Protocol;
using Rodaje.Render;

namespace Rodaje.App.Views.Raw;

/// <summary>
/// «Importar CinemaDNG…» (Archivo): se elige un cuadro de la carpeta, el balance, la exposición, la calidad y el intermedio, y la
/// carpeta entra a la biblioteca como un video (revelado por modulo-raw en Trabajos, con avance y cancelar).
/// </summary>
internal static class CinemaDngDialog
{
    public static string Title => CinemaDngText.Current.Get("Title");

    public static async Task ShowAsync(EditorServices services, LongActionScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        CinemaDngText text = CinemaDngText.Current;
        string title = text.Get("Title");
        EditorSession session = services.Session;
        Project project = session.Project;
        if (services.Modules?.FindByFunction(CinemaDngImport.Function) is not { } module)
        {
            session.Notify(NotificationSeverity.Informational, title, text.Get("NeedsModule"));
            return;
        }

        if (services.Shell.XamlRoot is not { } root)
        {
            return;
        }

        nint owner = root.ContentIslandEnvironment is { } environment ? Win32Interop.GetWindowFromWindowId(environment.AppWindowId) : 0;
        IReadOnlyList<string> picked = FileDialogs.Open(owner, text.Get("ChooseFrame"), multiple: false,
            FileDialogFolderPolicy.OpenFolder(services.Settings.Current), ("CinemaDNG", "*.dng"), FileDialogs.AllFilter);
        FileDialogFolderPolicy.RememberOpen(services.Settings.Current, picked.Count > 0 ? picked[0] : null);
        if (picked.Count == 0)
        {
            return;
        }

        CinemaDngFolder? sequence = await Task.Run(() => CinemaDngImport.Scan(picked[0]));
        if (sequence is null)
        {
            session.Notify(NotificationSeverity.Informational, title, text.Get("NoFrames"));
            return;
        }

        (FfmpegExecutable? ffmpeg, string? reason) = await Task.Run(() => (FfmpegExecutable.TryLocate(out string? why), why));
        if (ffmpeg is null)
        {
            session.Notify(NotificationSeverity.Error, title, text.Get("NoFfmpeg")
                + (reason is null ? "" : " " + text.Format("NoFfmpegDetails", reason)));
            return;
        }

        // Antes de leer «info», el cuadro todavía puede exigir LibRaw: se conserva la elección de calidad para ese caso.
        using GpuDevice? gpu = await Task.Run(CinemaDngImport.HardwareDevice);
        CinemaDngDevelopChoice develop = CinemaDngDevelopChoice.Decide(gpu is not null, module.Offers(CinemaDngImport.MosaicFunction), isBayer: null);
        var panel = new StackPanel { Spacing = 8, Width = AnalysisUi.PreviewWidth };
        panel.Children.Add(new TextBlock
        {
            Text = text.Source(sequence),
            TextWrapping = TextWrapping.Wrap,
        });
        var balance = new ComboBox { Header = text.Get("WhiteBalance"), Width = AnalysisUi.PreviewWidth, SelectedIndex = 0 };
        balance.Items.Add(text.Get("BalanceCamera"));
        balance.Items.Add(text.Get("BalanceDaylight"));
        panel.Children.Add(balance);
        double exposure = 0;
        Slider? slider = null;
        slider = AnalysisUi.Slider(panel, text.Get("Exposure"), -3, 3, 0, 0.1, text.Exposure, () => exposure = slider!.Value);
        AutomationProperties.SetName(slider, text.Get("Exposure"));
        ComboBox? quality = null;
        if (develop.OfferQuality)
        {
            quality = new ComboBox { Header = text.Get("Quality"), Width = AnalysisUi.PreviewWidth, SelectedIndex = 0 };
            quality.Items.Add(text.Get("QualityHigh"));
            quality.Items.Add(text.Get("QualityFast"));
            panel.Children.Add(quality);
        }

        var intermediate = new ComboBox { Header = text.Get("Intermediate"), Width = AnalysisUi.PreviewWidth };
        intermediate.Items.Add(text.Get("IntermediateSdr"));
        intermediate.Items.Add(text.Get("IntermediateHdr"));
        intermediate.SelectedIndex = CinemaDngImport.DefaultIntermediate(session.Sequence.ColorSpace) == CinemaDngIntermediate.HdrPq ? 1 : 0;
        panel.Children.Add(intermediate);

        panel.Children.Add(new TextBlock
        {
            Text = text.DevelopPath(develop.Path) + " " + text.Get("KeepsOriginals"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
        });
        var saveIn = new GeneratedFolderRow(services);
        panel.Children.Add(saveIn.Element);

        ContentDialog dialog = AnalysisUi.Dialog(root, title, text.Get("Import"), panel);
        dialog.CloseButtonText = text.Cancel;
        dialog.IsPrimaryButtonEnabled = true;
        if (await DialogGate.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        services.Settings.Current.LastMediaFolder = sequence.Folder;
        CinemaDngOptions options = CinemaDngOptions.FromSelections(balance.SelectedIndex, exposure,
            quality is null || quality.SelectedIndex == 0, intermediate.SelectedIndex);
        scope.Report(null, text.Format("Developing", sequence.Name));
        CinemaDngResult result;
        try
        {
            Task<CinemaDngResult> run;
            // La barra de avisos dibuja el avance del trabajo de módulo (revelado por lotes, tiempo restante, último avance).
            using (ModuleJobList.CaptureNext(job => scope.Follow(job.Operation)))
            {
                run = CinemaDngImport.RunAsync(services.Modules, module, ffmpeg, sequence, options,
                    saveIn.Folder, text.Format("JobTitle", sequence.Name), () => gpu, scope.Token);
            }

            result = await run;
        }
        catch (OperationCanceledException)
        {
            session.Notify(NotificationSeverity.Informational, title, text.Get("Cancelled"));
            return;
        }
        catch (ModuleException)
        {
            // El ModuleManager ya lo avisó con un texto para la persona.
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or RenderException)
        {
            session.Notify(NotificationSeverity.Error, title, text.Format("Failed", ex.Message));
            return;
        }

        // Un gesto en curso (arrastre) haría que ImportMediaAsync descartara el video en silencio: se espera a que acabe.
        while (session.IsInGesture && ReferenceEquals(session.Project, project))
        {
            await Task.Delay(100, scope.Token);
        }

        if (!ReferenceEquals(session.Project, project))
        {
            session.Notify(NotificationSeverity.Informational, title, text.Format("ProjectChanged", result.Path));
            return;
        }

        ImportResult imported = await session.ImportMediaAsync([result.Path], scope.Token);
        if (imported.MediaIds.Count > 0)
        {
            session.Notify(NotificationSeverity.Success, title, text.Result(sequence.Name, result));
        }
    }
}
