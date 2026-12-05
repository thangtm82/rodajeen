using Dathinel.Sala;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.App.Views.Inspector;
using Windows.UI.Text;

namespace Rodaje.App.Views.Collab;

/// <summary>
/// El panel de la sala (el contenido del menú que cuelga del botón «Sala»): las solicitudes de entrada con su tarjeta de
/// aprobación, quién está y qué puede hacer, los últimos avisos y salir. Se vuelve a pintar entero cada vez que cambia el
/// estado; son pocas filas.
/// </summary>
internal sealed class RoomPanel
{
    private const int MaxNotices = 6;

    private readonly CollabText _ui = CollabText.Current;
    private readonly EditorServices _services;
    private readonly CollabHost _collab;
    private readonly Func<Task> _invite;
    private readonly List<RoomNotice> _notices = [];
    private readonly StackPanel _root = new() { Spacing = 12, MinWidth = 380, MaxWidth = 460 };
    private string _diagnosis = "";
    private TextBlock? _diagnosisText;
    private Button? _copyDiagnosis;
    private DispatcherQueueTimer? _timer;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private CollabEngine? _recoveryEngine;
    private bool _showUnsettled;
    private string _recoveryProblem = "";

    public bool HasUnsettled => _recoveryEngine?.Unsettled.Items.Count > 0;
    public event Action? RecoveryChanged;

    public RoomPanel(EditorServices services, CollabHost collab, Func<Task> invite)
    {
        _services = services;
        _collab = collab;
        _invite = invite;
        collab.Room.Noticed += n => AddNotice(n);
        collab.EditingChanged += AttachRecovery;
        AttachRecovery();
        Render(collab.Room.State);
    }

    public FrameworkElement Content => _root;

    /// <summary>Mientras el panel está abierto, el diagnóstico se pone al día cada segundo (es barato).</summary>
    public void StartDiagnostics()
    {
        if (_timer is not null)
        {
            return;
        }

        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => UiTask.Run(RefreshDiagnosticsAsync());
        _timer.Start();
        UiTask.Run(RefreshDiagnosticsAsync());
    }

    public void StopDiagnostics()
    {
        _timer?.Stop();
        _timer = null;
    }

    private async Task RefreshDiagnosticsAsync()
    {
        Dathinel.Sala.Diagnostico? d = await Room.DiagnosticAsync();
        string text = d?.ParaTelefono() ?? "";
        if (text == _diagnosis)
        {
            return;
        }

        _diagnosis = text;
        // Cambia cada segundo («Actividad: hace N s»): rehacer el panel entero cerraba el menú «…» de una persona
        // a medio elegir (y su «Pasar anfitrión a…» no llegaba). Solo se cambia el texto.
        if (_diagnosisText?.Parent is not null && _copyDiagnosis is not null)
        {
            _diagnosisText.Text = text.Length > 0 ? text : _ui.Get("Room.Measuring");
            _copyDiagnosis.IsEnabled = text.Length > 0;
        }
        else
        {
            Render(Room.State);
        }
    }

    private RoomService Room => _collab.Room;

    private void AttachRecovery()
    {
        // El motor se dispone al terminar la sala, pero su lista y su registro siguen disponibles para consultar y descartar.
        if (_collab.Engine is { } engine && !ReferenceEquals(engine, _recoveryEngine))
        {
            if (_recoveryEngine is { } previous) previous.UnsettledChanged -= OnUnsettledChanged;
            _recoveryEngine = engine;
            engine.UnsettledChanged += OnUnsettledChanged;
            _recoveryProblem = "";
        }

        OnUnsettledChanged();
    }

    private void OnUnsettledChanged() => _ = _dispatcher.RunLater(() =>
    {
        Render(Room.State);
        RecoveryChanged?.Invoke();
    });

    private void AddNotice(RoomNotice notice)
    {
        _notices.Insert(0, notice);
        if (_notices.Count > MaxNotices)
        {
            _notices.RemoveAt(_notices.Count - 1);
        }

        Render(Room.State);
    }

    public void Render(RoomState state)
    {
        _root.Children.Clear();
        _diagnosisText = null;
        _copyDiagnosis = null;
        RenderUnsettled();
        if (state.Phase == RoomPhase.Closed)
        {
            _root.Children.Add(Text(_ui.Get("Room.NoRoom"), FontWeights.SemiBold));
            _root.Children.Add(InviteDialog.Hint(_ui.Get("Room.NoRoomHelp")));
            return;
        }

        string host = state.Members.FirstOrDefault(m => m.IsHost)?.Alias ?? "";
        _root.Children.Add(Text(state.IsHost ? _ui.Get("Room.YourRoom") : host.Length > 0 ? _ui.Format("Room.HostRoom", host) : _ui.Get("Room.Name"), FontWeights.SemiBold, ThemeResources.Size("TitleFontSize")));
        _root.Children.Add(InviteDialog.Hint(_ui.Status(state)));

        if (_ui.HostNotice(state) is { } hostNotice)
        {
            _root.Children.Add(InviteDialog.Hint(hostNotice));
            if (RoomRecoveryView.CanTakeHost(state, state.StandbyKey))
            {
                var takeHost = new Button { Content = _ui.Get("Room.TakeHost") };
                takeHost.Click += (_, _) => UiTask.Run(() => RunAsync(Room.TakeHostAsync()));
                _root.Children.Add(takeHost);
            }
        }

        foreach (RoomRequest request in state.Requests)
        {
            _root.Children.Add(RequestCard(request, state.Requests.Count));
        }

        if (state.Members.Count > 0)
        {
            _root.Children.Add(Text(_ui.Format(state.OnlineCount == 1 ? "Room.MemberOne" : "Room.MemberMany", state.OnlineCount), FontWeights.SemiBold));
            foreach (RoomMember member in state.Members)
            {
                _root.Children.Add(MemberRow(member, state));
            }
        }

        if (_notices.Count > 0)
        {
            _root.Children.Add(Text(_ui.Get("Room.Notices"), FontWeights.SemiBold));
            foreach (RoomNotice n in _notices)
            {
                var line = InviteDialog.Hint($"{n.At.ToLocalTime():HH:mm}  {n.Caption.Display(_ui, n.Text)}");
                if (n.IsProblem)
                {
                    line.Foreground = ThemeResources.Brush("TextBrush");
                }

                _root.Children.Add(line);
            }
        }

        if (state.InRoom)
        {
            _root.Children.Add(Text(_ui.Get("Room.Connection"), FontWeights.SemiBold));
            _diagnosisText = InviteDialog.Hint(_diagnosis.Length > 0 ? _diagnosis : _ui.Get("Room.Measuring"));
            _root.Children.Add(_diagnosisText);
            var copyDiagnosis = new Button { Content = _ui.Get("Room.CopyDiagnostics"), IsEnabled = _diagnosis.Length > 0 };
            _copyDiagnosis = copyDiagnosis;
            copyDiagnosis.Click += (_, _) =>
            {
                if (CollabClipboard.TrySetText(_diagnosis))
                {
                    _services.Session.Notify(NotificationSeverity.Success, _ui.Get("Room.CopiedDiagnostics"), _ui.Get("Room.CopiedDiagnosticsHelp"));
                }
            };
            _root.Children.Add(copyDiagnosis);
            _root.Children.Add(InviteDialog.Hint(_ui.Get("Room.DiagnosticsHelp")));
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (state.IsHost && state.Phase == RoomPhase.Hosting)
        {
            var invite = new Button { Content = _ui.Get("Room.InviteMenu") };
            invite.Click += (_, _) => UiTask.Run(_invite());
            actions.Children.Add(invite);
        }

        if (state.Phase != RoomPhase.Ended)
        {
            var leave = new Button { Content = state.IsHost ? _ui.Get("Room.CloseEveryone") : _ui.Get("Room.Leave") };
            leave.Click += (_, _) => UiTask.Run(LeaveAsync(state.IsHost));
            actions.Children.Add(leave);
        }
        else
        {
            var done = new Button { Content = _ui.Get("Room.Done") };
            done.Click += (_, _) => UiTask.Run(Room.LeaveAsync());
            actions.Children.Add(done);
        }

        _root.Children.Add(actions);
    }

    private Border RequestCard(RoomRequest request, int pending)
    {
        var card = new StackPanel { Spacing = 8 };
        card.Children.Add(Text(_ui.Format("Room.WantsIn", request.Alias), FontWeights.SemiBold, ThemeResources.Size("TitleFontSize")));
        card.Children.Add(Text(_ui.Format("Room.Phrase", request.Phrase), FontWeights.SemiBold));
        card.Children.Add(InviteDialog.Hint(_ui.Get("Room.CheckPhrase")));
        if (pending > 1)
        {
            card.Children.Add(InviteDialog.Hint(_ui.Format("Room.RequestCount", pending)));
        }

        var edit = new Button { Content = _ui.Get("Room.AdmitEdit") };
        var view = new Button { Content = _ui.Get("Room.AdmitView") };
        var reject = new Button { Content = _ui.Get("Room.Reject") };
        (_collab.DefaultRole == Rol.Editar ? edit : view).Style = ThemeResources.Style("AccentButtonStyle");
        edit.Click += (_, _) => Act(Room.ApproveAsync(request.Key, Rol.Editar));
        view.Click += (_, _) => Act(Room.ApproveAsync(request.Key, Rol.Mirar));
        reject.Click += (_, _) => Act(Room.RejectAsync(request.Key));
        var buttons = new StackPanel { Spacing = 8 };
        buttons.Children.Add(edit);
        buttons.Children.Add(view);
        buttons.Children.Add(reject);
        card.Children.Add(buttons);
        return new Border
        {
            Child = card,
            Padding = new Thickness(12),
            CornerRadius = ThemeResources.Corner("RodajeCornerRadius"),
            Background = ThemeResources.Brush("AccentSubtleBrush"),
            BorderBrush = ThemeResources.Brush("AccentBrush"),
            BorderThickness = new Thickness(1),
        };
    }

    private Grid MemberRow(RoomMember member, RoomState state)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var dot = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 12, Height = 12, Fill = CollabPalette.BrushOf(member.ColorIndex), Opacity = member.Online ? 1 : 0.35, VerticalAlignment = VerticalAlignment.Center };
        string shownName = member.IsMe ? _ui.Format("Room.You", member.Alias) : member.Alias;
        string status = member.Online ? _ui.MemberRole(member.Role) : _ui.Get("Room.MemberOffline");
        if (member.Online && member.IsHost) status = _ui.Format("Room.MemberHost", status);
        if (RoomRecoveryView.IsStandby(member, state.StandbyKey)) status = _ui.Format("Room.MemberStandby", status);
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = shownName, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(InviteDialog.Hint(status));
        grid.Children.Add(dot);
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        if (state.IsHost && !member.IsMe && state.Phase == RoomPhase.Hosting)
        {
            var more = new Button { Content = "…", Padding = new Thickness(8, 2, 8, 2) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(more, _ui.Format("Room.MemberMenu", member.Alias));
            var menu = new MenuFlyout();
            var role = new MenuFlyoutItem { Text = member.Role == Rol.Editar ? _ui.Get("Room.ToView") : _ui.Get("Room.ToEdit") };
            role.Click += (_, _) => Act(Room.SetRoleAsync(member.Key, member.Role == Rol.Editar ? Rol.Mirar : Rol.Editar));
            var kick = new MenuFlyoutItem { Text = _ui.Get("Room.Kick") };
            kick.Click += (_, _) => UiTask.Run(KickAsync(member));
            menu.Items.Add(role);
            if (RoomRecoveryView.CanHandOver(state, member))
            {
                var handOver = new MenuFlyoutItem { Text = _ui.Get("Room.HandOver") };
                handOver.Click += (_, _) => UiTask.Run(() => HandOverAsync(member));
                menu.Items.Add(handOver);
            }
            menu.Items.Add(kick);
            more.Flyout = menu;
            Grid.SetColumn(more, 2);
            grid.Children.Add(more);
        }

        return grid;
    }

    private async Task HandOverAsync(RoomMember member)
    {
        if (_services.Shell.XamlRoot is not { } root || DialogGate.IsOpen) return;
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = _ui.Get("Room.HandOverTitle"),
            Content = InviteDialog.Hint(_ui.Format("Room.HandOverConfirm", member.Alias)),
            PrimaryButtonText = _ui.Get("Room.HandOverAction"),
            CloseButtonText = _ui.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await RunAsync(Room.HandOverAsync(member.Key));
        }
    }

    private void RenderUnsettled()
    {
        if (_recoveryEngine is not { } engine) return;
        IReadOnlyList<UnsettledChange> items = engine.Unsettled.Items;
        if (items.Count == 0)
        {
            _showUnsettled = false;
            return;
        }

        var show = new Button { Content = _ui.UnsettledCount(items.Count) };
        show.Click += (_, _) =>
        {
            _showUnsettled = !_showUnsettled;
            Render(Room.State);
        };
        _root.Children.Add(show);
        if (!_showUnsettled) return;
        _root.Children.Add(Text(_ui.Get("Room.Unsettled"), FontWeights.SemiBold));
        if (_recoveryProblem.Length > 0) _root.Children.Add(InviteDialog.Hint(_recoveryProblem));
        foreach (UnsettledChange item in items)
        {
            var card = new StackPanel { Spacing = 8 };
            card.Children.Add(Text(item.Description, FontWeights.SemiBold));
            card.Children.Add(InviteDialog.Hint(item.Reason));
            var keep = new Button { Content = _ui.Get("Room.Keep") };
            keep.Click += (_, _) => UiTask.Run(() =>
            {
                bool kept = ReferenceEquals(engine, _collab.Engine) && engine.KeepUnsettled(item.Id);
                _recoveryProblem = kept ? "" : _ui.Get("Room.KeepFailed");
                Render(Room.State);
                return Task.CompletedTask;
            });
            var discard = new Button { Content = _ui.Get("Room.Discard") };
            discard.Click += (_, _) => UiTask.Run(() => DiscardUnsettledAsync(engine, item));
            card.Children.Add(keep);
            card.Children.Add(discard);
            _root.Children.Add(card);
        }
    }

    private async Task DiscardUnsettledAsync(CollabEngine engine, UnsettledChange item)
    {
        if (_services.Shell.XamlRoot is not { } root || DialogGate.IsOpen) return;
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = _ui.Get("Room.DiscardTitle"),
            Content = InviteDialog.Hint(_ui.Get("Room.DiscardConfirm")),
            PrimaryButtonText = _ui.Get("Room.Discard"),
            CloseButtonText = _ui.Get("Room.KeepInList"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            if (!ReferenceEquals(engine, _recoveryEngine)) return;
            engine.DiscardUnsettled(item.Id);
            _recoveryProblem = engine.Unsettled.Items.Any(i => i.Id == item.Id) ? _ui.Get("Room.DiscardFailed") : "";
            Render(Room.State);
        }
    }

    private async Task KickAsync(RoomMember member)
    {
        if (_services.Shell.XamlRoot is not { } root || DialogGate.IsOpen)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = _ui.Format("Room.KickTitle", member.Alias),
            Content = new TextBlock
            {
                Text = _ui.Get("Room.KickConfirm"),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = _ui.Get("Room.KickAction"),
            CloseButtonText = _ui.Get("Room.KeepInRoom"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await RunAsync(Room.KickAsync(member.Key));
        }
    }

    public async Task LeaveAsync(bool host)
    {
        if (_services.Shell.XamlRoot is not { } root || DialogGate.IsOpen)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = host ? _ui.Get("Room.CloseTitle") : _ui.Get("Room.LeaveTitle"),
            Content = new TextBlock
            {
                Text = host
                    ? _ui.Get("Room.CloseConfirm")
                    : _ui.Get("Room.LeaveConfirm"),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = host ? _ui.Get("Room.CloseEveryone") : _ui.Get("Room.Leave"),
            CloseButtonText = host ? _ui.Get("Room.KeepOpen") : _ui.Get("Room.Stay"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await Room.LeaveAsync();
        }
    }

    private void Act(Task task) => UiTask.Run(RunAsync(task));

    private async Task RunAsync(Task task)
    {
        try
        {
            await task;
        }
        catch (CollabException ex)
        {
            _services.Session.Notify(NotificationSeverity.Warning, _ui.Get("Room.ActionFailed"), _ui.Error(ex));
        }
    }

    private static TextBlock Text(string text, FontWeight weight, double size = 0) => new()
    {
        Text = text,
        FontWeight = weight,
        FontSize = size > 0 ? size : ThemeResources.Size("BodyFontSize"),
        TextWrapping = TextWrapping.Wrap,
    };
}
