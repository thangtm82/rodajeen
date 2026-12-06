using Rodaje.App.Localization;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.App.Views.Preferences;

namespace Rodaje.App.Tests.Collab;

[Collection("StillImageDefaults")]
public sealed class CollabPreferencesLocalizationTests
{
    [Theory]
    [InlineData("en", "1.5", "The relay responded in 1.5 s.", "The relay address cannot contain a user name or password.")]
    [InlineData("es", "1,5", "El relé responde (en 1,5 s).", "La dirección del relé no puede llevar usuario ni contraseña.")]
    public void LocalizedDisplayDoesNotChangeRelayRulesOrSettings(
        string language, string capText, string response, string credentials)
    {
        var locale = new UiText(language);
        var text = new CollabPreferencesText(locale);
        Assert.Equal(response, text.Probe(new RelayProbeOutcome(RelayProbeKind.Responded, Seconds: 1.5)));
        Assert.Contains("HTTP 404", text.Probe(new RelayProbeOutcome(RelayProbeKind.UnexpectedStatus, Status: 404)), StringComparison.Ordinal);
        Assert.Contains("8", text.Probe(new RelayProbeOutcome(RelayProbeKind.Timeout, Seconds: 8)), StringComparison.Ordinal);
        const string detail = "Diagnostics {0}: Không thể kết nối";
        Assert.Contains(detail, text.Probe(new RelayProbeOutcome(RelayProbeKind.ConnectionFailed, Detail: detail)), StringComparison.Ordinal);

        Assert.False(CollabNetwork.TryNormalizeRelayAddress("https://username:password@relay.example/", out string? invalid, out var problem));
        Assert.Equal(RelayAddressIssue.Credentials, problem);
        Assert.Null(invalid);
        Assert.Equal(credentials, text.AddressProblem(problem));
        Assert.Equal("", text.AddressProblem(null));
        foreach (RelayAddressIssue issue in Enum.GetValues<RelayAddressIssue>())
        {
            Assert.False(string.IsNullOrWhiteSpace(text.AddressProblem(issue)));
        }

        const string address = "https://relay.example:3340";
        using var temp = new TempDirectory();
        string path = temp.File(SettingsStore.FileName);
        string folder = temp.File("Bản sao");
        Directory.CreateDirectory(folder);
        const string alias = "Đêm ấm";
        var store = new SettingsStore(path);
        store.Current.UiLanguage = language;
        var model = new PreferencesViewModel(store.Current)
        {
            CollabRelayUrl = address,
            CollabRelayOnly = true,
            CollabOriginalCapGb = TypedNumber.Parse(capText)!.Value,
            CollabAlias = alias,
            CollabRoomsFolder = folder,
        };
        Assert.Equal(capText, TypedNumber.Format(model.CollabOriginalCapGb, 1, locale.NumberFormat));
        Assert.True(store.SaveIfChanged());
        var reopened = new SettingsStore(path);
        Assert.Null(reopened.LoadIssue());
        Assert.Equal(address, reopened.Current.CollabRelayUrl);
        Assert.Equal(address + "/", CollabNetwork.ForSettings(reopened.Current).Rele);
        Assert.True(CollabNetwork.ForSettings(reopened.Current).SoloRele);
        Assert.Equal(1.5, reopened.Current.CollabOriginalCapGb);
        Assert.Equal(1610612736L, reopened.Current.CollabOriginalCapBytes);
        Assert.Equal(alias, reopened.Current.CollabAlias);
        Assert.Equal(folder, CollabNetwork.DefaultRoomsFolder(reopened.Current));
    }
}
