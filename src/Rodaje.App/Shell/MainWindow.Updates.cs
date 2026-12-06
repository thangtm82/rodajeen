using Rodaje.App.Services;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Updates;

namespace Rodaje.App.Shell;

#pragma warning disable CA1001 // Lo descartable se libera en OnClosed (MainWindow.xaml.cs).
internal sealed partial class MainWindow
#pragma warning restore CA1001
{
    // Keep the existing action ID for custom shortcuts. The fork only shows local information:
    // it has no application release source, startup check, or release link.
    private void AttachUpdates() =>
        _bindings.Add(_router.Bind(ShellShortcuts.CheckUpdates, () =>
        {
            var text = UpdateDisplayText.Current;
            Session.Notify(NotificationSeverity.Informational, text.Title, text.Help);
        }));
}
