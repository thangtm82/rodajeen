using System.Globalization;
using Rodaje.App.Localization;
using Rodaje.Audio.Capture;
using Rodaje.Core.Timing;

namespace Rodaje.App.Services.Voice;

internal sealed class VoiceOverText(UiText text)
{
    internal string Get(string key) => text.Get("VoiceOver." + key);

    internal string Format(string key, params object[] args) => text.Format("VoiceOver." + key, args);

    internal string Device(AudioCaptureDevice device) => device.IsDefault ? Format("DefaultDevice", device.Name) : device.Name;

    internal string Clock(Time time)
    {
        double seconds = Math.Max(0, time.ToSeconds());
        return ((int)(seconds / 60)).ToString("00", CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00.0", text.NumberFormat);
    }

    internal string CloseLabel(bool recording) => Get(recording ? "Stop" : "Cancel");

    internal string Setup(Time start, int seconds) => Format("Setup", Clock(start), seconds);
}
