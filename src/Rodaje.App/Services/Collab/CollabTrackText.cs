using Rodaje.App.Localization;

namespace Rodaje.App.Services.Collab;

internal sealed class CollabTrackText(UiText text)
{
    private readonly CollabText _room = new(text);

    internal static CollabTrackText Current => new(UiText.Current);

    internal string Get(string key) => _room.Get("Track." + key);

    internal string Format(string key, params object[] args) => _room.Format("Track." + key, args);

    internal string Error(CollabException error) => _room.Error(error);

    internal string Alias(string? name) => name ?? Get("Someone");

    internal string TrackName(string name) => name.Length > 0 ? name : Get("Unnamed");

    internal string Request(TrackRequest request) => Format("Incoming", request.FromAlias, request.TrackName);

    internal string Lock(TrackLock track) => track.Mine ? Get("ReservedForYou")
        : Format("PeerEditing", Alias(track.OwnerKnown ? track.OwnerAlias : null));

    internal string Reverted(ReservationBlock block, string? dependentEdits)
    {
        string reason = Format(block.TrackId.Length > 0 ? "TrackReserved" : "ProjectReserved",
            Alias(block.OwnerKnown ? block.OwnerAlias : null));
        return dependentEdits is null ? Format("Reverted", reason) : Format("RevertedWithEdits", reason, dependentEdits);
    }
}
