using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;

namespace Rodaje.App.Views.Shortcuts;

internal sealed partial class ShortcutsView
{
    private void ApplyLocalizedControls(UiText text)
    {
        AutomationProperties.SetName(ModeTabs, text.Get("Shortcuts.Controls.Mode"));
        EssentialTab.Content = text.Get("Shortcuts.Controls.Essential");
        ToolTipService.SetToolTip(EssentialTab, text.Get("Shortcuts.Controls.EssentialTip"));
        AdvancedTab.Content = text.Get("Shortcuts.Controls.Advanced");
        ToolTipService.SetToolTip(AdvancedTab, text.Get("Shortcuts.Controls.AdvancedTip"));
        PresetCaption.Text = text.Get("Shortcuts.Controls.PresetCaption");
        AutomationProperties.SetName(PresetTabs, text.Get("Shortcuts.Controls.PresetName"));
        ToolTipService.SetToolTip(RodajeTab, text.Get("Shortcuts.Controls.RodajeTip"));
        AgileTab.Content = text.Get("Shortcuts.Controls.Agile");
        ToolTipService.SetToolTip(AgileTab, text.Get("Shortcuts.Controls.AgileTip"));
        ClassicTab.Content = text.Get("Shortcuts.Controls.Classic");
        ToolTipService.SetToolTip(ClassicTab, text.Get("Shortcuts.Controls.ClassicTip"));
        AutomationProperties.SetName(KeyboardToggle, text.Get("Shortcuts.Controls.DrawingsName"));
        ToolTipService.SetToolTip(KeyboardToggle, text.Get("Shortcuts.Controls.DrawingsTip"));
        DrawingsCaption.Text = text.Get("Shortcuts.Controls.Drawings");
        AutomationProperties.SetName(CheatSheetToggle, text.Get("Shortcuts.Controls.SheetName"));
        ToolTipService.SetToolTip(CheatSheetToggle, text.Get("Shortcuts.Controls.SheetTip"));
        SheetCaption.Text = text.Get("Shortcuts.Controls.Sheet");
        ExportBindingsButton.Content = text.Get("Shortcuts.Controls.Export");
        ToolTipService.SetToolTip(ExportBindingsButton, text.Get("Shortcuts.Controls.ExportTip"));
        ImportBindingsButton.Content = text.Get("Shortcuts.Controls.Import");
        ToolTipService.SetToolTip(ImportBindingsButton, text.Get("Shortcuts.Controls.ImportTip"));
        ResetBindingsButton.Content = text.Get("Shortcuts.Controls.Reset");
        ToolTipService.SetToolTip(ResetBindingsButton, text.Get("Shortcuts.Controls.ResetTip"));
        SearchBox.PlaceholderText = text.Get("Shortcuts.Controls.SearchHint");
        AutomationProperties.SetName(SearchBox, text.Get("Shortcuts.Controls.SearchName"));
        EssentialHelp.Text = text.Get("Shortcuts.Controls.EssentialHelp");
        AdvancedHelp.Text = text.Get("Shortcuts.Controls.AdvancedHelp");
    }
}
