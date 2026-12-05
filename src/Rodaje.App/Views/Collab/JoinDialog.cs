using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Operations;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.App.Views.Relink;

namespace Rodaje.App.Views.Collab;

/// <summary>
/// «Unirse a una sala»: pega la invitación, pone su nombre y elige dónde guardar su copia. Después espera, en el mismo
/// diálogo, a que quien hospeda la sala lo deje entrar; cualquier fallo sale con qué pasó y qué hacer, sin cerrarlo.
/// </summary>
internal static class JoinDialog
{
    public static async Task ShowAsync(EditorServices services, nint hwnd, string? pastedInvite = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Collab is not { } collab || services.Shell.XamlRoot is not { } root || DialogGate.IsOpen)
        {
            return;
        }

        CollabText ui = CollabText.Current;
        RoomService room = collab.Room;
        if (room.State.InRoom)
        {
            services.Session.Notify(NotificationSeverity.Informational, ui.Get("Join.AlreadyTitle"), ui.Get("Join.AlreadyHelp"));
            return;
        }

        var invite = new TextBox
        {
            Header = ui.Get("Join.Invite"),
            PlaceholderText = ui.Get("Join.Placeholder"),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 72,
            MaxHeight = 120,
            Text = pastedInvite ?? "",
        };
        var paste = new Button { Content = ui.Get("Join.Paste") };
        async Task PasteAsync()
        {
            if (await CollabClipboard.TryGetTextAsync() is { Length: > 0 } text)
            {
                invite.Text = text.Trim();
            }
        }

        paste.Click += (_, _) => UiTask.Run(PasteAsync());
        var name = new TextBox { Header = ui.Get("Invite.Alias"), PlaceholderText = ui.Get("Invite.AliasPlaceholder"), MaxLength = CollabNames.MaxAlias, Text = collab.Alias.Length > 0 ? collab.Alias : CollabHost.SuggestedAlias(services.Settings.Current) };
        string folder = CollabNetwork.DefaultRoomsFolder(services.Settings.Current);
        var folderText = new TextBlock { Text = folder, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var pick = new Button { Content = ui.Get("Join.PickFolder") };
        pick.Click += (_, _) =>
        {
            if (FolderDialog.Pick(hwnd, ui.Get("Join.Folder"), Directory.Exists(folder) ? folder : null) is { } picked)
            {
                folder = picked;
                folderText.Text = folder;
            }
        };
        var folderRow = new Grid { ColumnSpacing = 12 };
        folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        folderRow.Children.Add(folderText);
        Grid.SetColumn(pick, 1);
        folderRow.Children.Add(pick);

        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = ThemeResources.Brush("AccentBrush"), Visibility = Visibility.Collapsed };
        var progress = new Views.Shared.OperationProgressView();
        var inviteHint = InviteDialog.Hint(ui.Get("Join.MissingInvite"));
        var nameHint = InviteDialog.Hint(ui.Get("Invite.EnterName"));
        var words = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Visibility = Visibility.Collapsed };
        var wordsHint = InviteDialog.Hint(ui.Get("Join.TellPhrase"));
        wordsHint.Visibility = Visibility.Collapsed;
        OperationProgress? joining = null;
        CancellationTokenSource? attempt = null;
        void OnRoomState(RoomState st)
        {
            bool has = st.MyPhrase.Length > 0;
            words.Text = has ? ui.Format("Join.YourPhrase", st.MyPhrase) : "";
            words.Visibility = wordsHint.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            joining?.Pulse();
        }

        room.StateChanged += OnRoomState;
        progress.OnCancel = () =>
        {
            joining?.MarkCancelling(ui.Get("Join.Cancelling"));
            attempt?.Cancel();
        };

        var form = new StackPanel { Spacing = 12, MinWidth = 460 };
        form.Children.Add(invite);
        form.Children.Add(inviteHint);
        form.Children.Add(paste);
        form.Children.Add(name);
        form.Children.Add(nameHint);
        form.Children.Add(new TextBlock { Text = ui.Get("Join.Folder"), FontSize = ThemeResources.Size("BodyFontSize"), Foreground = ThemeResources.Brush("TextMutedBrush") });
        form.Children.Add(folderRow);
        form.Children.Add(InviteDialog.Hint(ui.Get("Join.CopyHint")));
        form.Children.Add(problem);
        form.Children.Add(progress);
        form.Children.Add(words);
        form.Children.Add(wordsHint);

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = ui.Get("Join.Title"),
            Content = form,
            PrimaryButtonText = ui.Get("Join.Join"),
            CloseButtonText = ui.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        var cancel = new CancellationTokenSource();
        bool busy = false;
        bool joined = false;
        string roomFolder = "";

        void Refresh()
        {
            bool hasInvite = !string.IsNullOrWhiteSpace(invite.Text);
            bool hasName = CollabNames.NormalizeAlias(name.Text) is not null;
            inviteHint.Visibility = hasInvite || busy ? Visibility.Collapsed : Visibility.Visible;
            nameHint.Visibility = hasName || busy ? Visibility.Collapsed : Visibility.Visible;
            dialog.IsPrimaryButtonEnabled = !busy && hasInvite && hasName;
        }

        invite.TextChanged += (_, _) => Refresh();
        name.TextChanged += (_, _) => Refresh();
        Refresh();

        dialog.PrimaryButtonClick += (sender, args) =>
        {
            if (joined)
            {
                return;
            }

            args.Cancel = true;
            if (busy)
            {
                return;
            }

            InviteProblem check = CollabInvite.TryParse(invite.Text, DateTimeOffset.UtcNow, out _);
            if (check != InviteProblem.None)
            {
                problem.Text = ui.InvitationError(check);
                problem.Visibility = Visibility.Visible;
                return;
            }

            busy = true;
            Refresh();
            invite.IsEnabled = name.IsEnabled = pick.IsEnabled = paste.IsEnabled = false;
            problem.Visibility = Visibility.Collapsed;
            OperationProgress op = joining = new OperationProgress();
            op.SetCancellable(true);
            JoinFlowProgress.Begin(op, ui.Get("Join.Connecting"));
            op.Report(null, ui.Get("Join.AwaitApproval"));
            CancellationTokenSource mine = attempt = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
            progress.Operation = op;
            UiTask.Run(async () =>
            {
                try
                {
                    string alias = CollabNames.NormalizeAlias(name.Text)!;
                    roomFolder = Path.Combine(folder, "Rodaje - sala " + DateTime.Now.ToString("yyyy-MM-dd HH.mm", System.Globalization.CultureInfo.InvariantCulture));
                    await room.JoinAsync(invite.Text, alias, roomFolder, mine.Token);
                    collab.Alias = alias;
                    op.Complete();
                    joined = true;
                    dialog.Hide();
                }
                catch (OperationCanceledException)
                {
                    // Se pulsó «Cancelar» o se cerró el diálogo: si sigue abierto, queda como estaba para reintentar.
                    busy = false;
                    invite.IsEnabled = name.IsEnabled = pick.IsEnabled = paste.IsEnabled = true;
                    progress.Operation = null;
                    Refresh();
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    problem.Text = ex is CollabException failure ? ui.Error(failure) : ui.Get("Room.Error.Unexpected");
                    problem.Visibility = Visibility.Visible;
                    busy = false;
                    invite.IsEnabled = name.IsEnabled = pick.IsEnabled = paste.IsEnabled = true;
                    progress.Operation = null;
                    Refresh();
                }
                finally
                {
                    attempt = null;
                    mine.Dispose();
                }
            });
        };
        dialog.CloseButtonClick += (_, _) => cancel.Cancel();
        dialog.Closed += (_, _) => cancel.Cancel();

        await DialogGate.ShowAsync(dialog);
        room.StateChanged -= OnRoomState;
        cancel.Dispose();
        if (joined)
        {
            await SharedProjectFlow.RunAsync(services, hwnd, roomFolder);
        }
    }
}
