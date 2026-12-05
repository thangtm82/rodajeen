using Dathinel.Sala;
using Rodaje.App.Localization;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Operations;

namespace Rodaje.App.Tests.Collab;

public sealed class CollabLocalizationTests
{
    [Theory]
    [InlineData("en", "Room · opening…", "Room · 1 waiting", "Room · 1 person", "Room · 2 people", "Room · disconnected", "Room ended", "Close the room for everyone", "Leave the room")]
    [InlineData("es", "Sala · abriendo…", "Sala · 1 en espera", "Sala · 1 persona", "Sala · 2 personas", "Sala · sin conexión", "Sala terminada", "Cerrar la sala para todos", "Salir de la sala")]
    public void RoomProjectionDoesNotChangeAuthorityOrPeerData(
        string locale, string opening, string waiting, string one, string many, string offline, string ended, string close, string leave)
    {
        var ui = new CollabText(new UiText(locale));
        var requester = new RoomRequest("peer", "Hà Nội {0}", "una llave azul nueva");
        var leader = new RoomMember("host", "Hà Nội {0}", Rol.Editar, IsHost: true, IsMe: true, "otra frase", 0);
        var guest = new RoomMember("guest", "Tấm bia bạc", Rol.Mirar, IsHost: false, IsMe: false, "verificar sin traducir", 1);
        RoomState joining = RoomState.Closed with { Phase = RoomPhase.Starting };
        RoomState hosting = joining with { Phase = RoomPhase.Hosting, IsHost = true, Members = [leader], Requests = [requester] };
        Assert.Equal(opening, ui.RoomButton(joining, false));
        Assert.Equal(waiting, ui.RoomButton(hosting, false));
        Assert.Equal(one, ui.RoomButton(hosting with { Requests = [] }, false));
        Assert.Equal(many, ui.RoomButton(hosting with { Requests = [], Members = [leader, guest] }, false));
        Assert.Equal(offline, ui.RoomButton(hosting with { Phase = RoomPhase.Reconnecting }, false));
        Assert.Equal(ended, ui.RoomButton(hosting with { Phase = RoomPhase.Ended }, false));
        Assert.Equal(close, ui.LeaveAction(hosting));
        RoomState connectedViewer = hosting with { Phase = RoomPhase.Connected, IsHost = false, MyRole = Rol.Mirar };
        Assert.Equal(leave, ui.LeaveAction(connectedViewer));
        Assert.False(connectedViewer.CanEdit);
        Assert.True(hosting.CanEdit);
        Assert.False(RoomRecoveryView.CanHandOver(hosting, guest));
        Assert.Contains(requester.Alias, ui.Format("Room.WantsIn", requester.Alias), StringComparison.Ordinal);
        Assert.Contains(requester.Phrase, ui.Format("Room.Phrase", requester.Phrase), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "expired", "in 1 minute", "in 1 day", "Connecting to the room", "Technical details:")]
    [InlineData("es", "caducó", "dentro de 1 minuto", "dentro de 1 día", "Conectando con la sala", "Detalles técnicos:")]
    public void InvitationValidationAndExpiryTranslateNotTheTicket(
        string locale, string expired, string minute, string hours, string connecting, string details)
    {
        var ui = new CollabText(new UiText(locale));
        DateTimeOffset now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        string token = CollabInviteTests.Ticket(expires: now.AddHours(24).ToUnixTimeSeconds());
        string link = CollabInvite.ToLink(token);
        Assert.Equal(InviteProblem.None, CollabInvite.TryParse("Mời bạn: " + link, now, out InviteInfo? info));
        Assert.Equal(token, info!.Ticket);
        Assert.Equal(now.AddHours(24), info.Expires);
        Assert.Equal(hours, ui.Remaining(TimeSpan.FromHours(24)));
        Assert.Equal(minute, ui.Remaining(TimeSpan.FromMinutes(1)));
        foreach (InviteProblem problem in Enum.GetValues<InviteProblem>())
        {
            Assert.Equal(problem == InviteProblem.None, ui.InvitationError(problem).Length == 0);
        }

        InviteProblem expiredResult = CollabInvite.TryParse(link, now.AddDays(2), out _);
        Assert.Equal(InviteProblem.Expired, expiredResult);
        Assert.Contains(expired, ui.InvitationError(expiredResult), StringComparison.Ordinal);
        var progress = new OperationProgress();
        JoinFlowProgress.Begin(progress, ui.Get("Join.Connecting"));
        Assert.Equal((1, JoinFlowProgress.Steps, connecting), (progress.Snapshot().Phase, progress.Snapshot().PhaseCount, progress.Snapshot().PhaseText));

        const string raw = "versions 1.0.5 <> 1.0.4 {0}";
        var cause = new SalaException("version", raw);
        var error = new CollabException(CollabMessages.For(cause), cause);
        Assert.Equal(raw, error.Message);
        Assert.Contains(details + " " + raw, ui.Error(error), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "closed the room", "joined the room", "removed", "permission")]
    [InlineData("es", "cerró la sala", "entró en la sala", "expulsado", "permiso")]
    public void DisplayReasonsPreserveTheOriginalAliasesPathsAndNotices(string locale, string closed, string joined, string kicked, string permission)
    {
        var ui = new CollabText(new UiText(locale));
        const string alias = "Đặng {1}";
        const string folder = "Dự án {0}/Tấm bia bạc";
        string canonical = CollabMessages.ForHostClosed(alias, folder);
        RoomState ended = RoomState.Closed with { Phase = RoomPhase.Ended, Problem = canonical, ProblemCaption = CollabText.HostClosedCaption(alias, folder) };
        Assert.Equal(canonical, ended.Problem);
        Assert.Contains(alias + " " + closed, ui.Status(ended), StringComparison.Ordinal);
        Assert.Contains(folder, ui.Status(ended), StringComparison.Ordinal);
        var notice = new RoomNotice(DateTimeOffset.UnixEpoch, CollabMessages.Joined(alias), false) { Caption = new("Room.Notice.Joined", alias) };
        Assert.Equal(CollabMessages.Joined(alias), notice.Text);
        Assert.Contains(joined, notice.Caption.Display(ui, notice.Text), StringComparison.Ordinal);
        Assert.Contains(kicked, CollabText.LeftCaption(null, "expulsado").Display(ui, ""), StringComparison.Ordinal);
        Assert.Contains(permission, CollabText.RejectedCaption("rol").Display(ui, ""), StringComparison.Ordinal);
        Assert.Equal("raw {0}", ui.Status(ended with { Problem = "raw {0}", ProblemCaption = default }));
    }
}
