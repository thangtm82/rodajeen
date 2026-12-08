using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;

namespace Rodaje.App.Shell;

internal sealed partial class TitleBar
{
    private void ApplyShellText()
    {
        UiText text = UiText.Current;
        foreach (MenuBarItem top in Menu.Items)
        {
            const string suffix = "MenuRoot";
            if (top.Name.EndsWith(suffix, StringComparison.Ordinal))
            {
                top.Title = text.GetOr("Shell.Menu.Top." + top.Name[..^suffix.Length], top.Title);
            }

            LocalizeMenuItems(top.Items, text);
        }

        ExportButton.Content = text.Get("Shell.ExportButton");
    }

    private static void LocalizeMenuItems(IEnumerable<MenuFlyoutItemBase> items, UiText text)
    {
        foreach (MenuFlyoutItemBase item in items)
        {
            string key = string.IsNullOrEmpty(item.Name) && item.Tag is string command
                ? "Shell.Menu.Action." + command
                : "Shell.Menu.Node." + item.Name;
            switch (item)
            {
                case MenuFlyoutSubItem submenu:
                    submenu.Text = text.GetOr(key, submenu.Text);
                    LocalizeMenuItems(submenu.Items, text);
                    break;
                case RadioMenuFlyoutItem radio:
                    radio.Text = text.GetOr(key, radio.Text);
                    break;
                case MenuFlyoutItem entry:
                    entry.Text = text.GetOr(key, entry.Text);
                    break;
            }

            if (ToolTipService.GetToolTip(item) is string tip)
            {
                ToolTipService.SetToolTip(item, text.GetOr(key + ".Tip", tip));
            }
        }
    }

    internal string FileMenuTitle => FileMenuRoot.Title;

    internal string ProjectNameText => ProjectNameLabel.Text;

    internal string NewProjectMenuText => FileMenuRoot.Items.OfType<MenuFlyoutItem>()
        .First(item => item.Tag as string == "file.new").Text;
}
