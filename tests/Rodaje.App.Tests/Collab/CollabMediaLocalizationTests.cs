using Rodaje.App.Localization;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Operations;

namespace Rodaje.App.Tests.Collab;

public sealed class CollabMediaLocalizationTests
{
    [Theory]
    [InlineData("en", "1.5 GB", "until this room closes", "aren’t sent automatically", "private relay", "Originals available: 1 of 3", "only a proxy", "is offline")]
    [InlineData("es", "1,5 GB", "hasta que se cierre esta sala", "no se envían solos", "relé propio", "Originales disponibles: 1 de 3", "solo tiene proxy", "está sin conexión")]
    public void ConsentAndReadinessTextLeavePeerIdentityAndMediaNamesIntact(
        string locale, string size, string lifetime, string auto, string route, string status, string proxy, string offline)
    {
        var ui = new CollabMediaText(new UiText(locale));
        const string peer = "peer-key-not-for-display";
        const string alias = "Khách {1}";
        const string filename = "Tấm bia bạc {0}.mp4";
        var request = new OriginalAsk(peer, alias, filename, 3L << 29);
        string oldText = request.Text;

        Assert.Contains(size, ui.OriginalRequest(request), StringComparison.Ordinal);
        Assert.Contains(alias, ui.OriginalRequest(request), StringComparison.Ordinal);
        Assert.Contains(filename, ui.OriginalRequest(request), StringComparison.Ordinal);
        Assert.DoesNotContain(peer, ui.OriginalRequest(request), StringComparison.Ordinal);
        Assert.Contains(size, ui.OriginalAction(request.Size, mentionHost: false), StringComparison.Ordinal);
        string sendAll = ui.Format("Approval.SendAll", request.Alias);
        Assert.Contains(alias, sendAll, StringComparison.Ordinal);
        Assert.Contains(lifetime, sendAll, StringComparison.Ordinal);
        Assert.Equal(oldText, request.Text);
        Assert.Equal(peer, request.MemberKey);
        Assert.Contains(auto, ui.Get("Intro"), StringComparison.Ordinal);
        Assert.Contains(route, ui.Get("Intro"), StringComparison.Ordinal);

        string root = Path.Combine(Path.GetTempPath(), "Dự án thử");
        var paths = new RoomProxies(null, root, [new("p", filename, request.Size, new string('a', 64))]);
        string proxyFile = paths.AbsolutePathFor("p")!;
        string originalFile = Path.Combine(root, RoomOriginals.FolderName, filename);
        string[] found = [proxyFile, originalFile];
        Assert.True(RoomProxies.IsRoomProxyPath(proxyFile));
        Assert.False(RoomProxies.IsRoomProxyPath(originalFile));

        int proxyCount = found.Count(RoomProxies.IsRoomProxyPath);
        string summary = ui.Availability(3, found.Length - proxyCount, proxyCount);
        Assert.Contains(status, summary, StringComparison.Ordinal);
        Assert.Contains(proxy, summary, StringComparison.Ordinal);
        Assert.Contains(offline, summary, StringComparison.Ordinal);
        Assert.DoesNotContain(proxy, ui.Availability(3, 3, 0), StringComparison.Ordinal);
        Assert.DoesNotContain(offline, ui.Availability(3, 3, 0), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en", "The host is preparing your files (1 of 2)…", "Details:")]
    [InlineData("es", "Quien hospeda la sala está preparando tus archivos (1 de 2)…", "Detalles:")]
    public void LocalizedProjectReceiptKeepsProgressFractionAndRawHostDetails(string locale, string phase, string details)
    {
        var text = new UiText(locale);
        var ui = new CollabMediaText(text);
        var operation = new OperationProgress();
        const string original = "mensaje canónico";
        var update = new ShareProgress(2, ProjectShareGuest.Steps, original, 0.5) { Caption = new("Media.Receive.Preparing", 1, 2) };
        JoinFlowProgress.Receive(operation, new CollabText(text)).Report(update);
        OperationSnapshot shown = operation.Snapshot();
        Assert.Equal(3, shown.Phase);
        Assert.Equal(JoinFlowProgress.Steps, shown.PhaseCount);
        Assert.Equal(phase, shown.PhaseText);
        Assert.Equal(OperationProgress.PhaseFraction(3, JoinFlowProgress.Steps, 0.5), shown.Fraction);
        Assert.Equal(original, update.Text);
        var raw = new CollabException("peer message {0} – Tấm bia bạc");
        Assert.Equal(details + " " + raw.Message, ui.Error(raw));
    }
}
