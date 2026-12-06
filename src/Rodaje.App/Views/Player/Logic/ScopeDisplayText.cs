using Rodaje.App.Localization;
using Rodaje.Render.Scopes;

namespace Rodaje.App.Views.Player.Logic;

/// <summary>Presentation only; the GPU, settings and toggle tags continue to use the original scope kind.</summary>
internal sealed class ScopeDisplayText(UiText locale)
{
    private const string Prefix = "Viewer.Scope.";

    internal string Close => locale.Get(Prefix + "Close");
    internal string Label(ScopeKind kind) => Read(kind, "Label");
    internal string Name(ScopeKind kind) => Read(kind, "Name");
    internal string Tip(ScopeKind kind) => Read(kind, "Tip");
    internal string Caption(ScopeKind kind) => Read(kind, "Caption");

    private string Read(ScopeKind kind, string part) =>
        locale.Get(Prefix + (Enum.IsDefined(kind) ? kind : ScopeKind.Waveform) + "." + part);
}
