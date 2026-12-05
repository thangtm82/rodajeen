using Dathinel.Sala;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Shell;
using Rodaje.App.Theme;

namespace Rodaje.App.Views.Collab;

/// <summary>
/// «Invitar a otras personas»: pide el nombre, el permiso por defecto y cuánto dura la invitación; abre la sala del proyecto
/// y enseña la invitación para copiarla. Todo en un solo diálogo, sin cerrarlo entre un paso y otro.
/// </summary>
internal static class InviteDialog
{
    public static async Task ShowAsync(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Collab is not { } collab || services.Shell.XamlRoot is not { } root || DialogGate.IsOpen)
        {
            return;
        }

        CollabText ui = CollabText.Current;
        RoomService room = collab.Room;
        EditorSession session = services.Session;
        if (room.State.InRoom && !room.State.IsHost)
        {
            session.Notify(NotificationSeverity.Informational, ui.Get("Invite.GuestTitle"), ui.Get("Invite.GuestHelp"));
            return;
        }

        if (!room.State.InRoom && !await EnsureSavedAsync(services, root))
        {
            return;
        }

        var name = new TextBox { Header = ui.Get("Invite.Alias"), PlaceholderText = ui.Get("Invite.AliasPlaceholder"), MaxLength = CollabNames.MaxAlias, Text = StartingName(collab, room, services.Settings.Current) };
        var role = new RadioButtons { Header = ui.Get("Invite.Role"), SelectedIndex = collab.DefaultRole == Rol.Editar ? 0 : 1 };
        role.Items.Add(ui.MemberRole(Rol.Editar));
        role.Items.Add(ui.MemberRole(Rol.Mirar));
        var validity = new RadioButtons { Header = ui.Get("Invite.Validity"), SelectedIndex = 1 };
        validity.Items.Add(ui.Get("Invite.OneHour"));
        validity.Items.Add(ui.Get("Invite.TwentyFourHours"));
        var oneUse = new CheckBox { Content = ui.Get("Invite.OneUse"), IsChecked = true };
        var roleHint = Hint(ui.Get("Invite.PermissionHint"));
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = ThemeResources.Brush("AccentBrush"), Visibility = Visibility.Collapsed };
        var progress = new ProgressBar { IsIndeterminate = true, Visibility = Visibility.Collapsed };
        var progressText = InviteDialog.Hint(ui.Get("Invite.Opening"));
        progressText.Visibility = Visibility.Collapsed;
        var nameHint = Hint(ui.Get("Invite.EnterName"));

        var form = new StackPanel { Spacing = 12, MinWidth = 440 };
        form.Children.Add(Hint(ui.Get("Invite.Intro")));
        form.Children.Add(name);
        form.Children.Add(nameHint);
        form.Children.Add(role);
        form.Children.Add(roleHint);
        form.Children.Add(validity);
        form.Children.Add(oneUse);
        form.Children.Add(problem);
        form.Children.Add(progressText);
        form.Children.Add(progress);

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = ui.Get("Invite.Title"),
            Content = form,
            PrimaryButtonText = ui.Get("Invite.Create"),
            CloseButtonText = ui.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = CollabNames.NormalizeAlias(name.Text) is not null,
        };
        void RefreshName()
        {
            bool ok = CollabNames.NormalizeAlias(name.Text) is not null;
            nameHint.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
            dialog.IsPrimaryButtonEnabled = ok;
        }

        name.TextChanged += (_, _) => RefreshName();
        RefreshName();
        if (room.State.InRoom)
        {
            dialog.Title = ui.Get("Invite.Another");
            form.Children.Insert(0, Hint(ui.Get("Invite.OldStillValid")));
        }

        bool created = false;
        bool busy = false;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (created)
            {
                return;
            }

            args.Cancel = true;
            if (busy)
            {
                return;
            }

            busy = true;
            dialog.IsPrimaryButtonEnabled = false;
            progress.Visibility = progressText.Visibility = Visibility.Visible;
            problem.Visibility = Visibility.Collapsed;
            UiTask.Run(async () =>
            {
                try
                {
                    CollabInvitation invitation = await CreateAsync(services, collab, name.Text, role.SelectedIndex == 0 ? Rol.Editar : Rol.Mirar,
                        validity.SelectedIndex == 0 ? TimeSpan.FromHours(1) : TimeSpan.FromHours(24), oneUse.IsChecked == true);
                    created = true;
                    dialog.Title = ui.Get("Invite.Ready");
                    dialog.Content = ResultView(invitation, session);
                    dialog.PrimaryButtonText = ui.Get("Invite.Done");
                    dialog.CloseButtonText = "";
                    dialog.IsPrimaryButtonEnabled = true;
                }
                catch (CollabException ex)
                {
                    problem.Text = ui.Error(ex);
                    problem.Visibility = Visibility.Visible;
                    dialog.IsPrimaryButtonEnabled = CollabNames.NormalizeAlias(name.Text) is not null;
                }
                finally
                {
                    busy = false;
                    progress.Visibility = progressText.Visibility = Visibility.Collapsed;
                }
            });
        };

        await DialogGate.ShowAsync(dialog);
    }

    private static async Task<CollabInvitation> CreateAsync(EditorServices services, CollabHost collab, string alias, Rol defaultRole, TimeSpan validity, bool oneUse)
    {
        RoomService room = collab.Room;
        collab.DefaultRole = defaultRole;
        if (!room.State.InRoom)
        {
            string? path = services.Session.FilePath;
            if (path is null)
            {
                throw new CollabException("Guarda el proyecto antes de invitar.") { Caption = new("Invite.SaveTitle") };
            }

            await room.HostAsync(alias, CollabHost.RoomFolderFor(path));
            collab.Alias = alias;
            if (!collab.StartEditing(null))
            {
                // Prácticamente imposible en el anfitrión (nadie entró todavía), pero se trata igual que en el invitado.
                await room.LeaveAsync();
                throw new CollabException("Se perdieron cambios de la sala al empezar la edición. Vuelve a intentarlo.") { Caption = new("Invite.EditStartFailed") };
            }
        }

        return await room.CreateInviteAsync(validity, oneUse);
    }

    private static StackPanel ResultView(CollabInvitation invitation, EditorSession session)
    {
        CollabText ui = CollabText.Current;
        var link = new TextBox
        {
            Header = ui.Get("Invite.Text"),
            Text = invitation.Link,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            MinHeight = 96,
            MaxHeight = 140,
        };
        var copy = new Button { Content = ui.Get("Invite.Copy"), Style = ThemeResources.Style("AccentButtonStyle") };
        var copied = new TextBlock { Text = ui.Get("Invite.Copied"), Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
        copy.Click += (_, _) =>
        {
            copied.Visibility = CollabClipboard.TrySetText(invitation.Link) ? Visibility.Visible : Visibility.Collapsed;
            if (copied.Visibility == Visibility.Collapsed)
            {
                session.Notify(NotificationSeverity.Warning, ui.Get("Invite.CopyFailed"), ui.Get("Invite.ManualCopy"));
            }
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        row.Children.Add(copy);
        row.Children.Add(copied);

        var view = new StackPanel { Spacing = 12, MinWidth = 440 };
        view.Children.Add(link);
        view.Children.Add(row);
        view.Children.Add(Hint(ui.Format("Invite.ShareHint", CollabHost.CurrentVersion())));
        view.Children.Add(Hint(ui.Format(invitation.OneUse ? "Invite.ExpiresSingle" : "Invite.Expires", ui.Remaining(invitation.ExpiresAt - DateTimeOffset.UtcNow))));
        return view;
    }

    private static async Task<bool> EnsureSavedAsync(EditorServices services, XamlRoot root)
    {
        CollabText ui = CollabText.Current;
        EditorSession session = services.Session;
        if (session.FilePath is not null && !session.IsDirty)
        {
            return true;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = ui.Get("Invite.SaveTitle"),
            Content = new TextBlock
            {
                Text = ui.Get("Invite.SaveHelp"),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = ui.Get("Invite.SaveNext"),
            CloseButtonText = ui.Get("Invite.Back"),
            DefaultButton = ContentDialogButton.Primary,
        };
        return await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary && await session.SaveAsync() && session.FilePath is not null;
    }

    private static string StartingName(CollabHost collab, RoomService room, Services.Settings.AppSettings settings) =>
        room.State.MyAlias.Length > 0 ? room.State.MyAlias : collab.Alias.Length > 0 ? collab.Alias : CollabHost.SuggestedAlias(settings);

    internal static TextBlock Hint(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = ThemeResources.Size("BodyFontSize"),
        Foreground = ThemeResources.Brush("TextMutedBrush"),
        FontWeight = FontWeights.Normal,
    };
}
