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
diagnostics, not the application binaries. Do not interpret this as a caption
export or two-app installer test.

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

Separate acceptance: import an accented filename, edit a vertical timeline,
add reviewed captions, select a short export range and export a vertical MP4.
Check the actual dimensions, stream codecs and time range with bundled
`app\ffmpeg\ffprobe.exe`. Explicitly distinguish selectable embedded captions
or captions burnt into the export from the full-timeline SRT sidecar. This
manual exercise, actual two-app install/upgrade/uninstall, and public release
review are separate from the portable startup check. Vietnamese UI remains TODO.
