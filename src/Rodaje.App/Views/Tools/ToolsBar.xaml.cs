using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.App.Views.Analysis;
using Rodaje.App.Views.Inspector;
using Rodaje.App.Views.Subtitles;
using Rodaje.App.Views.Transcript;

namespace Rodaje.App.Views.Tools;

/// <summary>
/// El botón «Herramientas ▾» de la línea de tiempo (<see cref="QuickTools"/>). Cada botón de su lista lanza la misma acción que los menús por el
/// router de atajos; se rehace el estado al cambiar la selección, el proyecto o los módulos instalados.
/// </summary>
internal sealed partial class ToolsBar : UserControl, IEditorView
{
    private readonly Dictionary<string, Button> _buttons = [];
    private readonly Dictionary<string, (FontIcon Icon, ProgressRing Ring, TextBlock Label)> _parts = [];
    private EditorServices? _services;
    private readonly AutoSubtitlesText _subtitlesText = new(UiText.Current);

    private readonly TranscriptPanelText _transcriptText = new(UiText.Current);

    public ToolsBar()
    {
        InitializeComponent();
        UiText text = UiText.Current;
        MenuLabel.Text = text.Get("Timeline.Toolbar.QuickTools");
        AutomationProperties.SetName(MenuButton, MenuLabel.Text);
        ToolTipService.SetToolTip(MenuButton, text.Get("Timeline.Toolbar.QuickTools.Help"));
    }

    public void Attach(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        string? group = null;
        foreach (QuickTool tool in QuickTools.All)
        {
            if (tool.Group != group)
            {
                group = tool.Group;
                Buttons.Children.Add(new TextBlock
                {
                    Text = QuickTools.GroupLabel(UiText.Current, group), Style = (Style)Application.Current.Resources["CaptionTextStyle"],
                    Margin = new Thickness(8, Buttons.Children.Count == 0 ? 0 : 8, 8, 2),
                });
            }

            var label = new TextBlock { Text = QuickLabel(tool), Style = (Style)Application.Current.Resources["BodyTextStyle"], VerticalAlignment = VerticalAlignment.Center };
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var icon = new FontIcon { Glyph = tool.Glyph, FontSize = ThemeResources.Size("IconFontSize") };
            // Mientras la acción corre, el ícono pasa a un giro (con el avance si se conoce) y el botón no se vuelve a pulsar.
            var ring = new ProgressRing { Width = 14, Height = 14, MinWidth = 0, MinHeight = 0, IsActive = false, Visibility = Visibility.Collapsed, Maximum = 1 };
            content.Children.Add(icon);
            content.Children.Add(ring);
            content.Children.Add(label);
            _parts[tool.ActionId] = (icon, ring, label);
            var button = new Button { Content = content, Tag = tool.ActionId, Style = (Style)Resources["QuickToolButtonStyle"] };
            AutomationProperties.SetName(button, QuickLabel(tool));
            button.Click += OnToolClick;
            Buttons.Children.Add(button);
            _buttons[tool.ActionId] = button;
        }

        EditorSession session = services.Session;
        session.SelectionChanged += (_, _) => Refresh();
        session.ProjectEdited += (_, _) => Refresh();
        session.ProjectOpened += (_, _) => Refresh();
        services.ShortcutRegistry.Changed += (_, _) => Refresh();
        if (services.Modules is { } modules)
        {
            modules.ModulesChanged += (_, _) => DispatcherQueue.RunLater(Refresh);
        }

        services.LongActions.Changed += (_, _) => DispatcherQueue.RunLater(UpdateBusy);
        Refresh();
    }

    /// <summary>Para la autoprueba: si el botón está ocupado y qué dice.</summary>
    internal (bool Busy, string Label) Busy(string actionId) =>
        _parts.TryGetValue(actionId, out var parts) ? (parts.Ring.Visibility == Visibility.Visible, parts.Label.Text) : (false, "");

    private void UpdateBusy()
    {
        if (_services is null)
        {
            return;
        }

        IReadOnlyList<LongActionStatus> running = _services.LongActions.Running;
        bool anyBusy = false;
        foreach (QuickTool tool in QuickTools.All)
        {
            (FontIcon icon, ProgressRing ring, TextBlock label) = _parts[tool.ActionId];
            LongActionStatus? status = running.FirstOrDefault(r => r.ActionId == tool.ActionId);
            bool busy = status is not null;
            anyBusy |= busy;
            icon.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            ring.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            ring.IsActive = busy;
            ring.IsIndeterminate = status?.LiveProgress is null;
            ring.Value = status?.LiveProgress ?? 0;
            string title = QuickLabel(tool);
            label.Text = status is { ProgressText.Length: > 0 } ? $"{title} · {status.ProgressText}" : title;
            _buttons[tool.ActionId].IsEnabled = !busy;
            AutomationProperties.SetItemStatus(_buttons[tool.ActionId], !busy ? "" : tool.ActionId switch
            {
                QuickTools.RemoveBackground or QuickTools.Reframe => UiText.Current.Format("Vision.QuickRunning", status!.ProgressText),
                QuickTools.AutoSubtitles => _subtitlesText.Format("QuickRunning", status!.ProgressText),
                QuickTools.TextToSpeech => UiText.Current.Format("Voice.QuickRunning", status!.ProgressText),
                _ => status!.ProgressText is { Length: > 0 } progress
                    ? UiText.Current.Format("Analysis.Quick.RunningProgress", progress) : UiText.Current.Get("Analysis.Quick.Running"),
            });
        }

        MenuIcon.Visibility = anyBusy ? Visibility.Collapsed : Visibility.Visible;
        MenuRing.Visibility = anyBusy ? Visibility.Visible : Visibility.Collapsed;
        MenuRing.IsActive = anyBusy;
    }

    /// <summary>Estado de un botón, para la autoprueba: si aplica y la ayuda que muestra.</summary>
    internal (bool Available, string ToolTip) Describe(string actionId) =>
        _buttons.TryGetValue(actionId, out Button? b) ? (b.Opacity > 0.9, ToolTipService.GetToolTip(b) as string ?? "") : (false, "");

    private QuickToolState State(string actionId)
    {
        EditorSession session = _services!.Session;
        bool noiseModule = _services.Modules?.FindByFunction(NoiseReduction.Function) is not null;
        bool visionModule = _services.Modules?.FindByFunction(Vision.VisionTools.RemoveBackgroundFunction) is not null;
        bool subtitleModule = _services.Modules?.FindByFunction(Subtitles.AutoSubtitles.Function) is not null;
        return QuickTools.State(actionId, session.Project, session.Sequence, [.. session.SelectedClipIds], noiseModule, visionModule, subtitleModule, UiText.Current);
    }

    private void Refresh()
    {
        if (_services is null)
        {
            return;
        }

        foreach (QuickTool tool in QuickTools.All)
        {
            Button button = _buttons[tool.ActionId];
            QuickToolState state = State(tool.ActionId);
            // Atenuado pero pulsable: un botón desactivado no muestra su ayuda, y aquí la ayuda es el porqué.
            button.Opacity = state.Available ? 1 : 0.45;
            string keys = _services.ShortcutRegistry.GetKeyText(tool.ActionId, KeyNames.Display);
            string label = QuickLabel(tool);
            string help = tool.ActionId switch
            {
                QuickTools.RemoveBackground => UiText.Current.Get("Vision.RemoveHelp"),
                QuickTools.Reframe => UiText.Current.Get("Vision.ReframeQuickHelp"),
                QuickTools.RemoveFillers => _transcriptText.Get("FillersHelp"),
                QuickTools.TextToSpeech => UiText.Current.Get("Voice.QuickHelp"),
                QuickTools.VoiceOver => UiText.Current.Get("VoiceOver.QuickHelp"),
                QuickTools.AddText => UiText.Current.Get("Analysis.Quick.AddTextHelp"),
                _ when tool.ActionId.StartsWith("analysis.", StringComparison.Ordinal) =>
                    UiText.Current.Get("Analysis.Quick.Help." + tool.ActionId),
                _ => _subtitlesText.QuickHelp(tool),
            };
            string? reason = QuickReason(tool, state);
            string title = keys.Length == 0 ? label : $"{label} ({keys})";
            string tip = state.Available ? $"{title}: {help}" : $"{title}: {help}\n{reason}";
            ToolTipService.SetToolTip(button, tip);
            AutomationProperties.SetHelpText(button, reason ?? help);
        }
    }

    private string QuickLabel(QuickTool tool) =>
        tool.ActionId switch
        {
            QuickTools.RemoveBackground => UiText.Current.Get("Vision.RemoveTitle"),
            QuickTools.Reframe => UiText.Current.Get("Vision.ReframeTitle"),
            QuickTools.RemoveFillers => _transcriptText.FillersAction,
            QuickTools.TextToSpeech => UiText.Current.Get("Voice.Title"),
            QuickTools.VoiceOver => UiText.Current.Get("VoiceOver.Quick"),
            QuickTools.AddText => UiText.Current.Get("Shell.Menu.Action.clip.addText"),
            _ when tool.ActionId.StartsWith("analysis.", StringComparison.Ordinal) => QuickTools.AnalysisLabel(UiText.Current, tool.ActionId),
            _ => _subtitlesText.QuickLabel(tool),
        };

    private string? QuickReason(QuickTool tool, QuickToolState state) =>
        tool.ActionId == QuickTools.RemoveFillers ? _transcriptText.QuickReason(state) : _subtitlesText.QuickReason(state);

    private void OnToolClick(object sender, RoutedEventArgs e)
    {
        if (_services is null || sender is not Button { Tag: string id })
        {
            return;
        }

        ToolsFlyout.Hide();
        QuickTool tool = QuickTools.All.First(t => t.ActionId == id);
        QuickToolState state = State(id);
        if (!state.Available)
        {
            _services.Session.Notify(NotificationSeverity.Informational, QuickLabel(tool), QuickReason(tool, state) ?? "");
            return;
        }

        _services.Shortcuts.Invoke(id);
    }
}
