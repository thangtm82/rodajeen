# Internal RodajeEN Windows preview

This is a build-and-test procedure, not a public release. Use a fresh checkout
of a verified green commit and the Windows x64 build prerequisites documented
in [Start-up and distribution](arranque-y-distribucion.md). Clone with
submodules so the collaboration helper can be built:

```powershell
git clone --recurse-submodules https://github.com/thangtm82/rodajeen.git
Set-Location rodajeen
powershell -NoProfile -ExecutionPolicy Bypass -File build\preparar-entorno.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File build\app.ps1 -SoloPublicar
```

The runnable directory is **all of `dist\Rodaje`**, with the outer
`Rodaje.exe` beside `app\` (which may be hidden). The GitHub CI diagnostics
artifact is not a runnable build. Do not copy or run a lone executable.

To run the portable smoke used in Windows CI, from the source checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build\probar-preview-windows.ps1 -BuildDirectory dist\Rodaje -ReportDirectory TestResults\preview-win
```

This starts the actual child executable from a temporary copy via the launcher.
It checks EN by default, saves ES and checks it after a restart, and verifies
that the app renders a frame from a synthesized 9:16 clip with a Vietnamese
filename. The reports require the child window, first UI render and usable UI;
an outer launcher exit with code 0 is not enough. The CI publishes only text
diagnostics, not the application binaries. The editor also exports seconds
1–2 of the synthetic clip to a 1080×1920 MP4 with AAC and a selectable
subtitle track. FFprobe checks the delivered streams; FFmpeg extracts the
two surviving cues and verifies their exact text and output timestamps.
This smoke does not validate speech recognition, burned captions or
installation. See the separate [real installer coexistence checks](rodajeen-windows-installer.md#real-applications-on-a-disposable-windows-runner)
for two real app windows, both uninstall modes, and preservation of the
original project's default handler. These checks do not simulate clicking an
Explorer file or migration from an older fork binary.

For a manual editing preview, use process-level data overrides and work on
copies of media/projects. These variables scope the editor process and child
tools; use a new PowerShell window to avoid affecting other commands:

```powershell
$previewRoot = Join-Path $env:LOCALAPPDATA 'RodajeEN-Preview'
$env:RODAJE_DATOS = Join-Path $previewRoot 'data'
$env:RODAJE_PROXIES = Join-Path $previewRoot 'proxies'
$env:RODAJE_RENDER = Join-Path $previewRoot 'render'
& .\dist\Rodaje\Rodaje.exe
```

## Manual editing checks

1. Import a copy of a clip with a Vietnamese filename, create a 9:16 project,
   and add reviewed captions. If you opened a compound clip, return to the
   root sequence using the Timeline breadcrumb to export the whole edit.
2. Export a few seconds around a cue. For burned captions, view a frame before,
   during and after the cue: inspect legibility and placement inside the
   Shorts safe zone, and verify the caption disappears at its end.
3. Check the MP4 resolution, codecs and range with bundled
   `app\ffmpeg\ffprobe.exe`. An embedded selectable track uses the
   exported video's clock. A separately exported SRT uses the full timeline's
   clock; it may need to be trimmed and shifted to match a ranged MP4.

Windows CI exercises the real editor and launcher, and Linux CI checks the
Uno UI. The macOS job tests shared code, not a macOS editor. Vietnamese media
names, project text and captions remain supported as data; a Vietnamese
interface and installer are TODO. No public release or signing is performed
by these checks.
