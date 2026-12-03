using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Rodaje.App.Views.Inspector;

/// <summary>Pestañas que esconde el espacio de trabajo, por su clave persistida; una pestaña que se pide se vuelve a mostrar.</summary>
internal sealed partial class InspectorView
{
    private bool _tabsHooked;
    private IReadOnlyCollection<string> _hiddenTabs = [];

    /// <summary>Clave persistida de la pestaña elegida («Propiedades», «Filtros»…).</summary>
    public string? CurrentTabName => TabButtons().FirstOrDefault(t => t.IsChecked == true) is { } tab ? WorkspaceName(tab) : null;

    /// <summary>Esconde las pestañas de <paramref name="hidden"/> (las demás se ven) y elige <paramref name="active"/> si está.</summary>
    public void ApplyTabs(IReadOnlyCollection<string> hidden, string? active)
    {
        ArgumentNullException.ThrowIfNull(hidden);
        _hiddenTabs = hidden;
        RadioButton[] tabs = TabButtons();
        if (!_tabsHooked)
        {
            _tabsHooked = true;
            foreach (RadioButton tab in tabs)
            {
                tab.Checked += (_, _) => tab.Visibility = Visibility.Visible;
            }
        }

        foreach (RadioButton tab in tabs)
        {
            tab.Visibility = hidden.Contains(WorkspaceName(tab)) && tab.IsChecked != true ? Visibility.Collapsed : Visibility.Visible;
        }

        RadioButton? wanted = active is null ? null : tabs.FirstOrDefault(t => WorkspaceName(t) == active);
        if (wanted is null && tabs.FirstOrDefault(t => t.IsChecked == true) is { } current && hidden.Contains(WorkspaceName(current)))
        {
            wanted = tabs.FirstOrDefault(t => !hidden.Contains(WorkspaceName(t)));
        }

        if (wanted is not null)
        {
            wanted.IsChecked = true;
        }

        foreach (RadioButton tab in tabs.Where(t => t.IsChecked != true && hidden.Contains(WorkspaceName(t))))
        {
            tab.Visibility = Visibility.Collapsed;
        }

        UpdateTabVisibility();
    }

    private static string WorkspaceName(RadioButton tab) => InspectorTabText.WorkspaceName(tab.Tag as string);

    private RadioButton[] TabButtons() => [.. TabStrip.Children.OfType<RadioButton>()];
}
