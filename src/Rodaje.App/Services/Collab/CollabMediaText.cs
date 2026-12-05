using Rodaje.App.Localization;

namespace Rodaje.App.Services.Collab;

internal sealed class CollabMediaText(UiText text)
{
    private readonly CollabText _room = new(text);

    internal static CollabMediaText Current => new(UiText.Current);

    internal string Get(string key) => _room.Get("Media." + key);

    internal string Format(string key, params object[] args) => _room.Format("Media." + key, args);

    internal string Error(Exception error) => error is CollabException collab ? _room.Error(collab) : Format("Details", error.Message);

    internal string Size(long bytes) => bytes >= 1L << 30
        ? (bytes / (double)(1L << 30)).ToString("0.0", text.NumberFormat) + " GB"
        : Math.Max(1, (long)Math.Round(bytes / (double)(1L << 20))).ToString(text.NumberFormat) + " MB";

    internal string OriginalRequest(OriginalAsk request) => Format("Approval.Request", request.Alias, request.MediaName, Size(request.Size));

    internal string OriginalAction(long bytes, bool mentionHost) => Format(mentionHost ? "Original.AskHost" : "Original.Ask", Size(bytes));

    internal string AllOriginalsAction(int count, long bytes)
    {
        string items = Format(count == 1 ? "FileOne" : "FileMany", count);
        return bytes > 0 ? Format("Original.AllSize", items, Size(bytes)) : Format("Original.All", items);
    }

    internal string Availability(int total, int originals, int proxies)
    {
        if (total == 0) return Get("Empty");

        int missing = total - originals - proxies;
        string result = Format("Original.Count", originals, total);
        if (proxies > 0)
        {
            result += " " + Format(proxies == 1 ? "Proxy.CountOne" : "Proxy.CountMany", proxies);
        }

        if (missing > 0)
        {
            result += " " + Format(missing == 1 ? "OfflineOne" : "OfflineMany", missing);
        }

        return result;
    }
}
