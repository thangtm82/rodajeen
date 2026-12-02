using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;
using Rodaje.App.Views.Player;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Engine.Presentation;
using PlacementMode = Rodaje.Core.Editing.PlacementMode;

namespace Rodaje.App.Views.Timeline;

/// <summary>
/// Edición de tres y cuatro puntos desde la línea de tiempo: marcas I/O del visor activo (origen o programa), insertar
/// (,) y sobrescribir (.), los selectores de pista de origen V/A con su pista destino, y la pregunta de cuatro puntos.
/// </summary>
internal sealed partial class TimelineView
{
    private const string MarkInId = TimelineShortcuts.MarkIn;
    private const string MarkOutId = TimelineShortcuts.MarkOut;
    private const string ClearMarksId = TimelineShortcuts.ClearMarks;
    private const string InsertId = TimelineShortcuts.InsertSource;
    private const string OverwriteId = TimelineShortcuts.OverwriteSource;
    private const string ToggleSourceId = TimelineShortcuts.ToggleSource;

    private bool _fillingSourcePanel;

    private void RegisterThreePointActions(EditorServices services)
    {
        ShortcutRouter router = services.Shortcuts;
        router.Bind(MarkInId, () => Session!.MarkIn());
        router.Bind(MarkOutId, () => Session!.MarkOut());
        router.Bind(ClearMarksId, () => Session!.ClearMarks());
        // Con un borde elegido, «,» y «.» lo recortan un cuadro; si no, insertan y sobrescriben desde el origen.
        router.Bind(InsertId, () => { if (!Session!.TrimSelectedEdge(-1)) { UiTask.Run(ThreePointAsync(PlacementMode.Insert)); } }, () => Session?.SourceMediaId is not null || Session?.SelectedEdge is not null);
        router.Bind(OverwriteId, () => { if (!Session!.TrimSelectedEdge(1)) { UiTask.Run(ThreePointAsync(PlacementMode.Overwrite)); } }, () => Session?.SourceMediaId is not null || Session?.SelectedEdge is not null);
        router.Bind(ToggleSourceId, () => Session!.ToggleSourceProgram(), () => Session?.SourceMediaId is not null);
        Session!.SourceChanged += (_, _) =>
        {
            RefreshContextBar();
            Invalidate();
        };
    }

    /// <summary>Mover el cursor desde la línea de tiempo vuelve al programa.</summary>
    private void SeekProgram(Time position)
    {
        Session!.ShowProgram();
        Session.Seek(position);
    }

    private async Task ThreePointAsync(PlacementMode mode)
    {
        EditorSession session = Session!;
        if (session.ThreePointEdit(mode) != ThreePointOutcome.NeedsDecision)
        {
            return;
        }

        FourPointFit? fit = await AskFourPointAsync(session);
        if (fit is { } chosen)
        {
            session.ThreePointEdit(mode, chosen);
        }
    }

    private async Task<FourPointFit?> AskFourPointAsync(EditorSession session)
    {
        if (XamlRoot is null)
        {
            return null;
        }

        UiText text = UiText.Current;
        Time source = session.SourceOut!.Value - session.SourceIn!.Value;
        Time target = session.SequenceOut!.Value - session.SequenceIn!.Value;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = text.Get("Viewer.Source.FourPoint"),
            Content = new TextBlock
            {
                Text = text.Format("Viewer.Source.FourPointHint", Timecode.Format(source), Timecode.Format(target)),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = text.Get("Viewer.Source.FitSpeed"),
            SecondaryButtonText = text.Get("Viewer.Source.Trim"),
            CloseButtonText = text.Get("Viewer.Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        return await DialogGate.ShowAsync(dialog) switch
        {
            ContentDialogResult.Primary => FourPointFit.FitToFill,
            ContentDialogResult.Secondary => FourPointFit.Trim,
            _ => null,
        };
    }

    /// <summary>El origen (nombre, marcas, selectores V/A y destino) y las marcas de la secuencia.</summary>
    private void RefreshSourcePanel()
    {
        UiText text = UiText.Current;
        EditorSession session = Session!;
        bool marks = session.SequenceIn is not null || session.SequenceOut is not null;
        _overlay.TimeRange = session.SequenceIn is { } i && session.SequenceOut is { } o ? (i, o) : null;
        if (session.SourceMedia is null && !marks)
        {
            SourcePanel.Visibility = Visibility.Collapsed;
            return;
        }

        _fillingSourcePanel = true;
        SourcePanel.Children.Clear();
        SourcePanel.Visibility = Visibility.Visible;
        if (session.SourceMedia is { } source)
        {
            var toggle = new ToggleButton
            {
                Content = session.IsSourceActive ? text.Get("Viewer.Source.Active") : text.Get("Viewer.Source.Show"),
                IsChecked = session.IsSourceActive,
                Padding = new Thickness(8, 2, 8, 2),
                MinHeight = 0,
            };
            // Todo lo de esta barra la rehace entera (quita el control pulsado): después de su evento (tarea 91).
            toggle.Click += (_, _) => DispatcherQueue.RunAfterEvent(() => Session?.ToggleSourceProgram());
            SourcePanel.Children.Add(toggle);
            SourcePanel.Children.Add(Caption(ViewerText.Marks(source.Name, session.SourceIn, session.SourceOut, text)));
            AddTrackSelector("V", session.SourceVideoEnabled && source.HasVideo, source.HasVideo, session.Sequence.VideoTracks,
                session.TargetVideoTrackId ?? session.MainTrack?.Id, isVideo: true);
            AddTrackSelector("A", session.SourceAudioEnabled && source.HasAudio, source.HasAudio, session.Sequence.AudioTracks,
                session.TargetAudioTrackId ?? session.Sequence.AudioTracks.FirstOrDefault()?.Id, isVideo: false);
            SourcePanel.Children.Add(ActionButton(text.Get("Viewer.Source.Insert"), () => UiTask.Run(ThreePointAsync(PlacementMode.Insert))));
            SourcePanel.Children.Add(ActionButton(text.Get("Viewer.Source.Overwrite"), () => UiTask.Run(ThreePointAsync(PlacementMode.Overwrite))));
            SourcePanel.Children.Add(ActionButton(text.Get("Viewer.Source.Replace"), () => Session?.SourceAction(ThreePointAction.Replace)));
            SourcePanel.Children.Add(ActionButton(text.Get("Viewer.Source.Fit"), () => Session?.SourceAction(ThreePointAction.FitToFill)));
            SourcePanel.Children.Add(ActionButton(text.Get("Viewer.Source.Superimpose"), () => Session?.SourceAction(ThreePointAction.Superimpose)));
        }

        if (marks)
        {
            SourcePanel.Children.Add(Caption(ViewerText.Marks(text.Get("Viewer.Source.Sequence"), session.SequenceIn, session.SequenceOut, text)));
        }

        _fillingSourcePanel = false;
    }

    private void AddTrackSelector(string label, bool enabled, bool available, List<Track> tracks, string? target, bool isVideo)
    {
        var toggle = new ToggleButton { Content = label, IsChecked = enabled, IsEnabled = available, Padding = new Thickness(8, 2, 8, 2), MinHeight = 0 };
        UiText text = UiText.Current;
        string labelText = isVideo ? text.Get("Viewer.Source.PatchVideo") : text.Get("Viewer.Source.PatchAudio");
        ToolTipService.SetToolTip(toggle, labelText);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, labelText);
        var box = new ComboBox { MinWidth = 110, Height = 26, MinHeight = 0, Padding = new Thickness(6, 0, 0, 0), IsEnabled = available };
        foreach (Track track in tracks)
        {
            box.Items.Add(new ComboBoxItem { Content = track.Name, Tag = track.Id });
        }

        box.SelectedIndex = tracks.FindIndex(t => t.Id == target);
        toggle.Click += (_, _) =>
        {
            bool on = toggle.IsChecked == true;
            DispatcherQueue.RunAfterEvent(() => UpdateSourceTracks(isVideo, on, null));
        };
        box.SelectionChanged += (_, _) =>
        {
            if (!_fillingSourcePanel && box.SelectedItem is ComboBoxItem { Tag: string id })
            {
                bool on = toggle.IsChecked == true;
                DispatcherQueue.RunAfterEvent(() => UpdateSourceTracks(isVideo, on, id));
            }
        };
        SourcePanel.Children.Add(toggle);
        SourcePanel.Children.Add(box);
    }

    private void UpdateSourceTracks(bool isVideo, bool enabled, string? trackId)
    {
        EditorSession session = Session!;
        session.SetSourceTracks(
            isVideo ? enabled : session.SourceAudioEnabled,
            isVideo ? session.SourceVideoEnabled : enabled,
            isVideo ? trackId ?? session.TargetVideoTrackId : session.TargetVideoTrackId,
            isVideo ? session.TargetAudioTrackId : trackId ?? session.TargetAudioTrackId);
    }

    private static TextBlock Caption(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };

    private static Button ActionButton(string text, Action click)
    {
        var button = new Button { Content = text, Padding = new Thickness(8, 2, 8, 2), MinHeight = 0 };
        button.Click += (_, _) => button.DispatcherQueue.RunAfterEvent(click);
        return button;
    }
}
