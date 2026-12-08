# Smoke-test the complete, already built Windows preview from an isolated copy.
# No installer, signing, publishing, user data, or binary upload.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [Parameter(Mandatory = $true)][string]$ReportDirectory
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw 'This preview smoke requires Windows.' }
$null = New-Item -ItemType Directory -Path $ReportDirectory -Force
$reports = (Resolve-Path -LiteralPath $ReportDirectory).Path
$source = (Resolve-Path -LiteralPath $BuildDirectory).Path
Import-Module (Join-Path $PSScriptRoot 'autoprueba.psm1') -DisableNameChecking -Force
Import-Module (Join-Path $PSScriptRoot 'preview-export.psm1') -DisableNameChecking -Force
$root = Join-Path ([IO.Path]::GetTempPath()) ("RodajeEN preview Ñ " + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $root
$portable = Join-Path $root 'Portable'
$launcher = Join-Path $portable 'Rodaje.exe'
$editor = Join-Path $portable 'app\Rodaje.exe'
$profile = Join-Path $root 'datos'
$crash = Join-Path $portable 'app\rodaje-error.txt'
$failures = Join-Path $profile 'fallos'
$overrides = @{
    RODAJE_DATOS = $profile
    RODAJE_PROXIES = (Join-Path $root 'proxies')
    RODAJE_RENDER = (Join-Path $root 'render')
    RODAJE_REPO = $null
    DOTNET_ROOT = $null
    RODAJE_PREVIEW_EXPORT_SMOKE = $null
}
$previous = @{}
foreach ($name in $overrides.Keys) { $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }

function Get-PreviewEditor {
    Get-Process -Name 'Rodaje' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $editor }
}

function Invoke-Preview([string]$Name, [string[]]$Arguments, [string[]]$ExpectedFields, [switch]$Media) {
    # The launcher's successful exit is not proof that its child initialized.
    $log = Join-Path $root "$Name.txt"
    $p = Start-Process -FilePath $launcher -WorkingDirectory $root -ArgumentList ($Arguments + @('--sin-audio', '--registro', ('"' + $log + '"'))) -PassThru
    try {
        $null = $p.Handle
        if (-not $p.WaitForExit(15000)) { $p.Kill(); throw "Launcher took too long ($Name)." }
        if ($p.ExitCode -ne 0) { throw "Launcher failed ($Name): $($p.ExitCode)." }
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        while ((-not (Test-Path -LiteralPath $log -PathType Leaf) -or (Get-PreviewEditor)) -and $deadline.Elapsed.TotalSeconds -lt 50) {
            if (Test-Path -LiteralPath $crash -PathType Leaf) { throw (Get-Content -LiteralPath $crash -Raw -Encoding UTF8) }
            Start-Sleep -Milliseconds 100
        }
        if (Get-PreviewEditor) { throw "The isolated editor did not close ($Name)." }
        if (-not (Test-Path -LiteralPath $log -PathType Leaf)) { throw "Launcher did not produce a child startup report ($Name)." }
        Copy-Item -LiteralPath $log -Destination (Join-Path $reports "$Name.txt") -Force
        # The launcher's exit code only covers CreateProcess. Require all readiness marks from the editor itself.
        Confirmar-RegistroArranque -Registro $log
        if ((Test-Path -LiteralPath $crash -PathType Leaf) -or
            ((Test-Path -LiteralPath $failures) -and @(Get-ChildItem -LiteralPath $failures -Recurse -File -Force).Count -gt 0)) {
            throw "The editor left a crash report ($Name)."
        }
        $lines = Get-Content -LiteralPath $log -Encoding UTF8
        foreach ($field in $ExpectedFields) {
            if ($lines -cnotcontains $field) { throw "Missing report line ($Name): $field" }
        }
        if ($Media -and -not ($lines -cmatch '^arranque\.primer_cuadro_ms: [0-9]+$')) {
            throw 'The editor opened without presenting a decoded frame from the test clip.'
        }
        Write-Host "PASS: $Name"
    } finally {
        $p.Dispose()
    }
}

try {
    Copy-Item -LiteralPath $source -Destination $portable -Recurse -Force
    foreach ($file in 'Rodaje.exe', 'app\Rodaje.exe', 'app\rodaje.ico', 'app\rodaje-proyecto.ico',
        'app\LICENSE.txt', 'app\THIRD-PARTY-NOTICES.txt', 'app\TRADEMARK.md',
        'app\ffmpeg\ffmpeg.exe', 'app\ffmpeg\ffprobe.exe') {
        if (-not (Test-Path -LiteralPath (Join-Path $portable $file) -PathType Leaf)) {
            throw "Incomplete Windows preview: $file is missing."
        }
    }
    foreach ($exe in $launcher, $editor) {
        if ((Get-Item -LiteralPath $exe).VersionInfo.ProductName -cne 'RodajeEN') { throw "Unexpected executable identity: $exe." }
    }
    foreach ($name in $overrides.Keys) { [Environment]::SetEnvironmentVariable($name, $overrides[$name], 'Process') }

    Invoke-Preview -Name 'portable-en' -Arguments @('--i18n-probe', '--i18n-probe-save', 'es') -ExpectedFields @(
        'nota: i18n-probe: locale=en', 'nota: i18n-probe: number=1.5', 'nota: i18n-shell: file=File', 'nota: i18n-shell: project=Untitled',
        'nota: i18n-modules: name=AI Audio',
        'nota: i18n-addons: title=Add-on Manager', 'nota: i18n-addons: install-file=Install from file…', 'nota: i18n-addons: package=Filters',
        'nota: i18n-modules: help=Each module is a separate program with its own models. Install it from Add-ons; it runs offline.')
    Invoke-Preview -Name 'portable-es' -Arguments @('--i18n-probe') -ExpectedFields @(
        'nota: i18n-probe: locale=es', 'nota: i18n-probe: number=1,5', 'nota: i18n-shell: file=Archivo', 'nota: i18n-shell: project=Sin título',
        'nota: i18n-modules: name=Audio con IA',
        'nota: i18n-addons: title=Gestor de complementos', 'nota: i18n-addons: install-file=Instalar desde archivo…', 'nota: i18n-addons: package=Filtros',
        'nota: i18n-modules: help=Cada módulo es un programa aparte con sus modelos: se instala desde Complementos y funciona sin internet.')

    $clip = Join-Path $root 'Tấm bia bạc 9x16.mp4'
    $ffmpeg = Join-Path $portable 'app\ffmpeg\ffmpeg.exe'
    & $ffmpeg -hide_banner -loglevel error -f lavfi -i 'testsrc2=size=360x640:rate=30' -f lavfi -i 'sine=frequency=440:sample_rate=48000' -t 3 -c:v libopenh264 -pix_fmt yuv420p -b:v 1M -c:a aac -movflags +faststart $clip
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $clip -PathType Leaf)) {
        throw 'Cannot generate the synthetic preview clip.'
    }
    Invoke-Preview -Name 'portable-unicode-media' -Arguments @('--arranque', ('"' + $clip + '"')) -Media

    # The actual editor process gives us its exit code in addition to its diagnostics.
    $env:RODAJE_PREVIEW_EXPORT_SMOKE = '1'
    $export = Start-Process -FilePath $editor -WorkingDirectory $root -ArgumentList @('--autoprueba', '--sin-audio', ('"' + $clip + '"')) -PassThru
    try {
        $null = $export.Handle
        if (-not $export.WaitForExit(190000)) { $export.Kill(); throw 'Captioned preview export timed out.' }
        Confirmar-Autoprueba -Codigo $export.ExitCode -ErrorTxt $crash -Fallos $failures
        $report = Join-Path $profile 'autoprueba.txt'
        if (-not (Test-Path -LiteralPath $report) -or
            (Get-Content -LiteralPath $report -Encoding UTF8) -cnotcontains 'nota: preview-export: real MP4 completed') {
            throw 'The editor did not report completing the real MP4 export.'
        }
        $verifyArgs = @{
            Video = (Join-Path $profile 'preview-captioned.mp4')
            Probe = (Join-Path $portable 'app/ffmpeg/ffprobe.exe')
            Ffmpeg = $ffmpeg
            Extracted = (Join-Path $root 'captions-on-output-clock.srt')
        }
        $verified = Confirmar-PreviewExport @verifyArgs
        Set-Content -LiteralPath (Join-Path $reports 'portable-caption-export.txt') -Value $verified -Encoding UTF8
        Write-Host "PASS: portable-caption-export ($verified)"
    } finally {
        $export.Dispose()
    }
} finally {
    foreach ($name in $overrides.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    if (Test-Path -LiteralPath $crash -PathType Leaf) {
        Copy-Item -LiteralPath $crash -Destination (Join-Path $reports 'portable-crash.txt') -Force
    }
    Get-PreviewEditor | Stop-Process -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
