using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Operations;
using Rodaje.App.Shell;
using Rodaje.App.Views.Relink;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;

namespace Rodaje.App.Views.Collab;

/// <summary>
/// Lo que pasa justo después de entrar en una sala: recibir el proyecto del anfitrión, buscar sus medios en este equipo,
/// guardarlo en la carpeta de la copia y abrirlo. Si algo falla, el diálogo dice qué pasó y deja reintentar o salir.
/// </summary>
internal static class SharedProjectFlow
{
    public static async Task RunAsync(EditorServices services, nint hwnd, string roomFolder)
    {
        if (services.Collab is not { } collab)
        {
            return;
        }

        CollabMediaText ui = CollabMediaText.Current;
        RoomService room = collab.Room;
        string host = room.State.Members.FirstOrDefault(m => m.IsHost)?.Alias ?? "";
        for (int attempt = 1; ; attempt++)
        {
            ReceivedProject? received = null;
            while (received is null)
            {
                (received, bool retry) = await ReceiveWithDialogAsync(services, room, roomFolder);
                if (received is null && !retry)
                {
                    await room.LeaveAsync();
                    services.Session.Notify(NotificationSeverity.Informational, ui.Get("Receive.Left"), ui.Get("Receive.NoProject"));
                    return;
                }
            }

            // El medio se queda con el nombre que trae el manifiesto (el archivo del anfitrión): así lo enseña cualquier
            // aviso de «Faltan medios» en vez del id interno o de «Medio sin nombre».
            MediaPlaceholders.FillNames(received.Project, received.Media);

            var proxies = new RoomProxies(room, roomFolder, received.Media);
            var originals = new RoomOriginals(room, roomFolder, received.Media, () => collab.OriginalCap?.Invoke());
            IReadOnlyDictionary<string, string>? found = await MediaSearchDialog.ShowAsync(services, hwnd, received, host, proxies, originals);
            if (found is null)
            {
                // Cerrar «Busca tus archivos» o pulsar «Salir de la sala» es salir: no se abre un proyecto que la persona no quiso abrir.
                await room.LeaveAsync();
                services.Session.Notify(NotificationSeverity.Informational, ui.Get("Receive.Left"), ui.Get("Receive.NotOpened"));
                return;
            }

            foreach ((string id, string path) in found)
            {
                if (received.Project.FindMedia(id) is { } media)
                {
                    media.Path = path;
                }
            }

            string file = UniquePath(roomFolder, received.Name);
            try
            {
                Project copy = ProjectPaths.ForSaving(received.Project, roomFolder);
                await Task.Run(() => ProjectSerializer.Save(copy, file));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ProjectFormatException)
            {
                services.Session.Notify(NotificationSeverity.Error, ui.Get("Receive.SaveFailed"), ex.Message);
                await room.LeaveAsync();
                return;
            }

            // «Busca tus archivos» ya resolvió estos medios: abrir la copia no debe sacar otro «Faltan medios» con lo mismo.
            using (RelinkDialog.SkipCheckWhileOpening(file))
            {
                while (!await services.Session.OpenProjectAsync(file))
                {
                    if (!await AskOpenAgainAsync(services, file))
                    {
                        await room.LeaveAsync();
                        services.Session.Notify(NotificationSeverity.Informational, ui.Get("Receive.Left"), ui.Format("Receive.CopySaved", file));
                        return;
                    }
                }
            }

            if (collab.StartEditing(received))
            {
                int total = received.Project.Media.Count;
                int proxiesOnly = found.Values.Count(RoomProxies.IsRoomProxyPath);
                int originalsAvailable = found.Count - proxiesOnly;
                services.Session.Notify(
                    originalsAvailable < total ? NotificationSeverity.Warning : NotificationSeverity.Success,
                    ui.Get("Receive.InRoom"),
                    ui.Availability(total, originalsAvailable, proxiesOnly));
                return;
            }

            // Mientras llegaba la copia se perdieron cambios de la sala: la copia nueva que se pida ya los trae.
            if (attempt >= 3)
            {
                await room.LeaveAsync();
                services.Session.Notify(NotificationSeverity.Warning, ui.Get("Receive.Left"), ui.Get("Receive.TooMuchChange"));
                return;
            }
        }
    }

    private static async Task<(ReceivedProject? Received, bool Retry)> ReceiveWithDialogAsync(EditorServices services, RoomService room, string roomFolder)
    {
        if (services.Shell.XamlRoot is not { } root)
        {
            return (null, false);
        }

        // Los pasos del reparto llegan como fases 2 a 4 del camino («Paso 3 de 5: …»); el diálogo ya ofrece Cancelar abajo.
        CollabMediaText ui = CollabMediaText.Current;
        var operation = new OperationProgress();
        var view = new Views.Shared.OperationProgressView { Operation = operation, MinWidth = 440 };
        var dialog = new ContentDialog { XamlRoot = root, Title = ui.Get("Receive.Joining"), Content = view, CloseButtonText = ui.Get("Receive.CancelLeave") };

        using var cancel = new CancellationTokenSource();
        Task<ReceivedProject> work = ProjectShareGuest.ReceiveAsync(room, roomFolder, JoinFlowProgress.Receive(operation, CollabText.Current), cancel.Token);
        string? problem = null;
        _ = work.ContinueWith(
            t =>
            {
                problem = t.Exception?.GetBaseException() is CollabException c ? ui.Error(c) : t.IsFaulted ? ui.Get("Receive.FailedHelp") : null;
                dialog.Hide();
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.FromCurrentSynchronizationContext());

        dialog.Opened += (_, _) =>
        {
            if (work.IsCompleted)
            {
                dialog.Hide();
            }
        };
        await DialogGate.ShowAsync(dialog);
        if (!work.IsCompleted)
        {
            await cancel.CancelAsync();
            return (null, false);
        }

        if (work.IsCompletedSuccessfully)
        {
            operation.Complete();
            return (await work, false);
        }

        var retry = new ContentDialog
        {
            XamlRoot = root,
            Title = ui.Get("Receive.Failed"),
            Content = new TextBlock { Text = problem ?? ui.Get("Receive.FailedHelp"), TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = ui.Get("Receive.Retry"),
            CloseButtonText = CollabText.Current.Get("Room.Leave"),
            DefaultButton = ContentDialogButton.Primary,
        };
        return (null, await DialogGate.ShowAsync(retry) == ContentDialogResult.Primary);
    }

    private static async Task<bool> AskOpenAgainAsync(EditorServices services, string file)
    {
        CollabMediaText ui = CollabMediaText.Current;
        if (services.Shell.XamlRoot is not { } root)
        {
            return false;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = ui.Get("Receive.Reopen"),
            Content = new TextBlock
            {
                Text = ui.Format("Receive.ReopenHelp", file),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = ui.Get("Receive.OpenNow"),
            CloseButtonText = CollabText.Current.Get("Room.Leave"),
            DefaultButton = ContentDialogButton.Primary,
        };
        return await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary;
    }

    private static string UniquePath(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        string basePath = Path.Combine(folder, name);
        string path = basePath + ProjectSerializer.FileExtension;
        for (int i = 2; File.Exists(path) && i < 1000; i++)
        {
            path = $"{basePath} ({i}){ProjectSerializer.FileExtension}";
        }

        return path;
    }
}
