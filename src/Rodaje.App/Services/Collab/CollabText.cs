using Dathinel.Sala;
using Rodaje.App.Localization;

namespace Rodaje.App.Services.Collab;

// Presentation data is not used for decisions, wire messages, invitations, or the recovery journal.
internal readonly record struct CollabCaption(string? Key, params object[] Arguments)
{
    internal string Display(CollabText text, string fallback) => Key is null ? fallback : text.Format(Key, Arguments);
}

internal sealed class CollabText(UiText text)
{
    internal static CollabText Current => new(UiText.Current);

    internal string Get(string key) => text.Get("Collab." + key);

    internal string Format(string key, params object[] args) => text.Format("Collab." + key, args);

    internal string RoomButton(RoomState state, bool hasUnsettled) => state.Phase switch
    {
        RoomPhase.Closed when hasUnsettled => Get("Room.UnsettledButton"),
        RoomPhase.Reconnecting => Get("Room.OfflineButton"),
        RoomPhase.Ended => Get("Room.EndedButton"),
        RoomPhase.Starting => Get("Room.OpeningButton"),
        _ when state.Requests.Count > 0 => Format("Room.WaitingCount", state.Requests.Count),
        _ => Format(state.OnlineCount <= 1 ? "Room.PeopleButtonOne" : "Room.PeopleButtonMany", Math.Max(state.OnlineCount, 1)),
    };

    internal string LeaveAction(RoomState state) => Get(state.Phase == RoomPhase.Ended ? "Room.Dismiss"
        : state.IsHost ? "Room.CloseEveryone" : "Room.Leave");

    internal string Status(RoomState state) => state.Phase switch
    {
        RoomPhase.Hosting => Get(state.Requests.Count > 0 ? "Room.HasRequests" : "Room.NoRequests"),
        RoomPhase.Connected => Get(state.CanEdit ? "Room.ConnectedEdit" : "Room.ConnectedView"),
        RoomPhase.Reconnecting => Get("Room.Reconnecting"),
        RoomPhase.Ended => state.ProblemCaption.Display(this, state.Problem ?? Get("Room.Ended")),
        _ => Get("Room.Opening"),
    };

    internal string? HostNotice(RoomState state)
    {
        if (state.Phase != RoomPhase.Reconnecting || state.IsHost) return null;
        if (RoomRecoveryView.CanTakeHost(state, state.StandbyKey)) return Get("Room.HostOffline");
        RoomMember? standby = state.Members.FirstOrDefault(m => RoomRecoveryView.IsStandby(m, state.StandbyKey));
        return standby is null ? Get("Room.AwaitReconnect") : Format("Room.AwaitStandby", standby.Alias);
    }

    internal string UnsettledCount(int count) => count <= 0 ? "" : Format(count == 1 ? "Room.UnsettledOne" : "Room.UnsettledMany", count);

    internal string MemberRole(Rol role) => Get(role == Rol.Editar ? "Room.CanEdit" : "Room.CanView");

    internal string InvitationError(InviteProblem problem) => InviteCaption(problem).Display(this, "");

    internal static CollabCaption InviteCaption(InviteProblem problem) => problem switch
    {
        InviteProblem.Empty => new("Invite.ErrorEmpty"),
        InviteProblem.NotAnInvite => new("Invite.ErrorNotAnInvite"),
        InviteProblem.Damaged => new("Invite.ErrorDamaged"),
        InviteProblem.OtherApp => new("Invite.ErrorOtherApp"),
        InviteProblem.Expired => new("Invite.ErrorExpired"),
        _ => default,
    };

    internal static CollabCaption LeftCaption(string? alias, string reason)
    {
        string kind = reason switch
        {
            "expulsado" => "Kicked",
            "red" => "Disconnected",
            _ => "Left",
        };
        return alias is null ? new("Room.Notice.Someone" + kind) : new("Room.Notice." + kind, alias);
    }

    internal static CollabCaption RejectedCaption(string reason) => new("Room.Reject." + (reason switch
    {
        "rol" => "Role",
        "reserva" => "Reservation",
        "ritmo" => "Rate",
        "tiempo" => "Timeout",
        "ocupado" => "Busy",
        "conflicto" => "Conflict",
        _ => "Invalid",
    }));

    internal static CollabCaption EndCaption(string reason) => new("Room.End." + (reason switch
    {
        "expulsado" => "Kicked",
        "revocado" => "Revoked",
        "anfitrion-cerro" => "Host",
        "red" => "Network",
        "desfasada" => "Behind",
        "traspaso" => "Handover",
        _ => "Default",
    }));

    internal static CollabCaption HostClosedCaption(string alias, string folder) => (alias.Length > 0, folder.Length > 0) switch
    {
        (true, true) => new("Room.End.HostNamedFolder", alias, folder),
        (true, false) => new("Room.End.HostNamed", alias),
        (false, true) => new("Room.End.HostFolder", folder),
        _ => new("Room.End.Host"),
    };

    internal string Error(CollabException error)
    {
        if (error.Caption.Key is not null)
        {
            return error.Caption.Display(this, error.Message);
        }

        if (error.InnerException is OperationCanceledException)
        {
            return Get("Room.Timeout");
        }

        if (error.InnerException is not SalaException sala)
        {
            return error.InnerException is null ? Format("Room.RawDetails", error.Message) : Get("Room.Error.Unexpected");
        }

        string? key = sala.Codigo switch
        {
            "rechazado" => "Rejected",
            "version" => "Version",
            "billete-invalido" => "InvalidTicket",
            "sin-conexion" => "NoConnection",
            "llena" => "Full",
            "ya-abierta" => "AlreadyOpen",
            "sin-red" => "NoNetwork",
            "ocupado" or "ocupado-red" => "Busy",
            "identidad" => "Identity",
            "superada" => "HostChanged",
            "cerrada" => "Closed",
            _ => null,
        };
        string caption = key is null ? Get("Room.ConnectFailed") : Get("Room.Error." + key);
        return key == "Version" && !string.IsNullOrWhiteSpace(sala.Message)
            ? Format("Room.WithDetails", caption, sala.Message)
            : caption;
    }

    internal string Remaining(TimeSpan time)
    {
        if (time <= TimeSpan.Zero) return Get("Invite.Now");
        if (time.TotalMinutes < 1) return Get("Invite.UnderMinute");
        if (time.TotalHours < 1) return Unit("Minute", (int)Math.Round(time.TotalMinutes));
        if (time.TotalDays < 1) return Unit("Hour", (int)Math.Round(time.TotalHours));
        return Unit("Day", (int)Math.Round(time.TotalDays));
    }

    private string Unit(string unit, int count) => Format("Invite." + unit + (count == 1 ? "One" : "Many"), count);
}
