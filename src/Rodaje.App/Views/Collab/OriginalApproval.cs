using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services.Collab;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;

namespace Rodaje.App.Views.Collab;

/// <summary>
/// La pregunta que ve quien hospeda cuando un invitado pide el original de un medio («Ana pide el original de
/// clip-a (1,2 GB)»): Enviar o No enviar, con la casilla «Enviar todos los que pida en esta sala» (vale solo para esa
/// persona hasta que termina la sala). Si hay otro diálogo abierto espera su turno; si nadie contesta, el que llama
/// (OriginalShareHost, diez minutos) lo resuelve como silencio y el invitado oye que no hubo respuesta.
/// </summary>
internal static class OriginalApproval
{
    public static async Task<OriginalDecision> AskAsync(XamlRoot? root, OriginalAsk ask, CancellationToken cancellationToken)
    {
        if (root is null)
        {
            return OriginalDecision.Refuse;
        }

        while (DialogGate.IsOpen)
        {
            await Task.Delay(400, cancellationToken);
        }

        CollabMediaText ui = CollabMediaText.Current;
        var sendAll = new CheckBox
        {
            Content = new TextBlock { Text = ui.Format("Approval.SendAll", ask.Alias), TextWrapping = TextWrapping.Wrap },
            IsEnabled = true,
        };
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = ui.Get("Approval.Title"),
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = ui.OriginalRequest(ask), TextWrapping = TextWrapping.Wrap },
                    InviteDialog.Hint(ui.Get("Approval.Explanation")),
                    sendAll,
                },
            },
            PrimaryButtonText = ui.Get("Approval.Send"),
            CloseButtonText = ui.Get("Approval.Refuse"),
            DefaultButton = ContentDialogButton.Close,
        };
        // Si se agota el plazo o se cierra la sala, el diálogo se retira solo.
        DispatcherQueue dispatcher = DispatcherQueue.GetForCurrentThread();
        using CancellationTokenRegistration hide = cancellationToken.Register(() => dispatcher.RunLater(dialog.Hide));
        ContentDialogResult? result = await DialogGate.ShowAsync(dialog);
        cancellationToken.ThrowIfCancellationRequested();
        return result == ContentDialogResult.Primary
            ? sendAll.IsChecked == true ? OriginalDecision.SendAll : OriginalDecision.Send
            : OriginalDecision.Refuse;
    }
}
