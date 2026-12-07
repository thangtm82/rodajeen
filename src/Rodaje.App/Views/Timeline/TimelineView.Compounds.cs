using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;
using Rodaje.App.Views.Timeline.Logic;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Timeline;

/// <summary>Clips compuestos en la línea de tiempo: atajos, menú, doble clic para entrar y migas de pan para volver.</summary>
internal sealed partial class TimelineView
{
    private const int DoubleClickMilliseconds = 500;

    private string? _lastPressedClip;
    private long _lastPressTicks;
    private readonly List<(string? Media, bool Active)?> _multicamCaptions = [];

    private void RegisterCompoundActions(EditorServices services)
    {
        ShortcutRouter router = services.Shortcuts;
        router.Bind(TimelineActionIds.CreateCompound, () => Session!.CreateCompoundFromSelection(), () => Session?.CanCreateCompound == true);
        router.Bind(TimelineActionIds.DecomposeCompound, () => Session!.DecomposeCompound(), () => Session?.SelectedCompoundId is not null);
        router.Bind(TimelineActionIds.LeaveCompound, () => Session!.LeaveCompound(), () => Session?.SequencePath.Count > 1);
    }

    private void AddCompoundItems(MenuFlyout menu, UiText text)
    {
        EditorSession session = Session!;
        menu.Items.Add(new MenuFlyoutSeparator());
        ShortcutRegistry registry = _services!.ShortcutRegistry;
        var create = new MenuFlyoutItem
        {
            Text = ShortcutDisplay.Label(TimelineActionIds.CreateCompound, "Crear clip compuesto", text),
            IsEnabled = session.CanCreateCompound,
            KeyboardAcceleratorTextOverride = registry.GetKeyText(TimelineActionIds.CreateCompound, KeyNames.Display),
        };
        create.Click += (_, _) => session.CreateCompoundFromSelection();
        menu.Items.Add(create);
        if (session.SelectedCompoundId is { } compound)
        {
            var open = new MenuFlyoutItem { Text = text.Get("Timeline.ClipMenu.OpenCompound") };
            open.Click += (_, _) => session.EnterCompound(compound);
            menu.Items.Add(open);
            var decompose = new MenuFlyoutItem { Text = ShortcutDisplay.Label(TimelineActionIds.DecomposeCompound, "Descomponer clip compuesto", text), KeyboardAcceleratorTextOverride = registry.GetKeyText(TimelineActionIds.DecomposeCompound, KeyNames.Display) };
            decompose.Click += (_, _) => session.DecomposeCompound(compound);
            menu.Items.Add(decompose);
        }
    }

    /// <summary>Segundo clic seguido sobre el mismo compuesto: entra a editarlo.</summary>
    private bool IsCompoundDoubleClick(Clip? clip)
    {
        long now = Environment.TickCount64;
        bool twice = clip is not null && clip.Id == _lastPressedClip && now - _lastPressTicks <= DoubleClickMilliseconds;
        _lastPressedClip = twice ? null : clip?.Id;
        _lastPressTicks = now;
        return twice && clip!.IsCompound;
    }

    /// <summary>Las migas de pan (solo dentro de un compuesto) y el estado del visor de origen.</summary>
    private void RefreshContextBar()
    {
        if (Session is not { } session)
        {
            return;
        }

        UiText text = UiText.Current;
        IReadOnlyList<Sequence> path = session.SequencePath;
        BreadcrumbPanel.Children.Clear();
        BreadcrumbPanel.Visibility = path.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; path.Count > 1 && i < path.Count; i++)
        {
            if (i > 0)
            {
                BreadcrumbPanel.Children.Add(new TextBlock { Text = "›", VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6 });
            }

            string name = TimelineContextText.Breadcrumb(text, path[i].Name, i);
            if (i == path.Count - 1)
            {
                BreadcrumbPanel.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                continue;
            }

            int depth = i;
            var link = new HyperlinkButton { Content = name, Padding = new Thickness(4, 0, 4, 0), MinHeight = 0 };
            // Salir rehace estas migas y quita el enlace pulsado: después del clic (tarea 91).
            link.Click += (_, _) => DispatcherQueue.RunAfterEvent(() => Session?.LeaveCompound(depth));
            BreadcrumbPanel.Children.Add(link);
        }

        RefreshSourcePanel();
        RefreshMulticamPanel();
        ContextBar.Visibility = BreadcrumbPanel.Visibility == Visibility.Visible || SourcePanel.Visibility == Visibility.Visible || MulticamPanel.Visibility == Visibility.Visible
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void RefreshMulticamPanel()
    {
        if (Session is not { } session || session.MainTrack?.ClipAt(session.EditPosition) is not { } clip
            || session.Multicams.FirstOrDefault(g => MulticamEdits.IndexOf(g, clip.MediaId) >= 0) is not { } group)
        {
            _multicamKey = null;
            _multicamButtons.Clear();
            _multicamCaptions.Clear();
            MulticamPanel.Children.Clear();
            MulticamPanel.Visibility = Visibility.Collapsed;
            return;
        }

        UiText text = UiText.Current;
        string key = string.Join("|", group.Select(a => a.MediaId));
        if (_multicamKey != key)
        {
            _multicamKey = key;
            _multicamButtons.Clear();
            _multicamCaptions.Clear();
            MulticamPanel.Children.Clear();
            MulticamPanel.Children.Add(new TextBlock { Text = text.Get("Timeline.Context.Multicam"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            for (int i = 0; i < group.Count; i++)
            {
                int angle = i;
                var button = new ToggleButton
                {
                    Style = (Style)Application.Current.Resources["ToolToggleButtonStyle"],
                    MinWidth = 0,
                    Padding = new Thickness(8, 0, 8, 0),
                    Tag = i,
                };
                button.Click += (_, _) => SwitchAngle(angle);
                _multicamButtons.Add(button);
                _multicamCaptions.Add(null);
                MulticamPanel.Children.Add(button);
            }
        }

        int active = MulticamEdits.IndexOf(group, clip.MediaId);
        for (int i = 0; i < _multicamButtons.Count; i++)
        {
            var current = (Media: session.Project.FindMedia(group[i].MediaId)?.Name, Active: i == active);
            ToggleButton button = _multicamButtons[i];
            button.IsChecked = current.Active;
            if (_multicamCaptions[i] is { } previous && previous == current)
            {
                continue;
            }

            var (visible, accessible) = TimelineContextText.Angle(text, current.Media, i, current.Active);
            if (!Equals(button.Content, visible))
            {
                button.Content = visible;
            }

            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_multicamButtons[i], accessible);
            _multicamCaptions[i] = current;
        }

        MulticamPanel.Visibility = Visibility.Visible;
    }
}
