# Exercises the real Inno installer with an inert payload in a disposable Windows runner.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'This fixture requires a disposable GitHub-hosted Windows runner.'
}
$local = [Environment]::GetFolderPath('LocalApplicationData')
$programs = Join-Path $local 'Programs'
$oldApp = Join-Path $programs 'Rodaje'
$newApp = Join-Path $programs 'RodajeEN'
$oldData = Join-Path $local 'Rodaje'
$newData = Join-Path $local 'RodajeEN'
$oldLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'Rodaje.lnk'
$newLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'RodajeEN.lnk'
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$oldKey = Join-Path $uninstall '{6C0B2F4E-5D1A-4C7B-9E3F-52A8D9104A11}_is1'
$newKey = Join-Path $uninstall '{C297E9DB-E366-4533-82D2-9C75DD62ED97}_is1'
$classes = 'HKCU:\Software\Classes'
$extension = Join-Path $classes '.rodaje'
$projectList = Join-Path $extension 'OpenWithProgids'
$mediaList = Join-Path $classes '.mp4\OpenWithProgids'
$oldIds = @('Rodaje.Proyecto', 'Rodaje.Medio')
$newIds = @('RodajeEN.Proyecto', 'RodajeEN.Medio')
foreach ($path in @($oldApp, $newApp, $oldData, $newData, $oldLink, $newLink, $oldKey, $newKey, $extension) + (($oldIds + $newIds) | ForEach-Object { Join-Path $classes $_ })) {
    if (Test-Path -LiteralPath $path) { throw "Refusing to overwrite an existing fixture entry: $path" }
}
$root = Join-Path $env:RUNNER_TEMP ('installer-fixture-' + [guid]::NewGuid().ToString('N'))
$origin = Join-Path $root 'payload'
$portable = Join-Path $root 'Dữ liệu tùy chỉnh'
$detached = Join-Path $root 'Tấm bia bạc.rodaje'
$logs = Join-Path (Split-Path -Parent $PSScriptRoot) 'TestResults\installer-coexistence'
foreach ($path in @((Join-Path $origin 'app'), $oldApp, $oldData, $portable, $logs, (Split-Path -Parent $oldLink))) {
    New-Item -ItemType Directory -Force -Path $path | Out-Null
}
foreach ($name in 'Rodaje.exe', 'app\Rodaje.exe') {
    Set-Content -LiteralPath (Join-Path $origin $name) -Value 'Inert installer fixture.' -Encoding UTF8
}
function Require([bool]$ok, [string]$message) {
    if (-not $ok) { throw $message }
}
function Write-Reg([string]$path, [string]$name, [string]$value) {
    if (-not $path.StartsWith('HKCU:\', [StringComparison]::OrdinalIgnoreCase)) { throw "Not a per-user fixture path: $path" }
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($path.Substring(6))
    try { $key.SetValue($name, $value, [Microsoft.Win32.RegistryValueKind]::String) } finally { $key.Close() }
}
function Read-Reg([string]$path, [string]$name) {
    $key = Get-Item -LiteralPath $path -ErrorAction SilentlyContinue
    if ($key) {
        try { $key.GetValue($name, $null) } finally { $key.Close() }
    }
}
$oldExe = Join-Path $oldApp 'Rodaje.exe'
$oldMarker = Join-Path $oldData 'ajustes.json'
$portableMarker = Join-Path $portable 'keep.txt'
Set-Content -LiteralPath $oldExe -Value 'Upstream executable sentinel.' -Encoding UTF8
Set-Content -LiteralPath $oldMarker -Value '{"source":"upstream"}' -Encoding UTF8
Set-Content -LiteralPath $portableMarker -Value 'Explicit override sentinel.' -Encoding UTF8
Set-Content -LiteralPath $detached -Value 'Detached project sentinel.' -Encoding UTF8
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($oldLink)
$link.TargetPath = $oldExe
$link.Save()
$oldCommand = '"{0}" "%1"' -f $oldExe
$checks = @(
    @($oldKey, 'InstallLocation', $oldApp),
    @($extension, '', 'Rodaje.Proyecto'),
    @($projectList, 'Rodaje.Proyecto', ''),
    @($mediaList, 'Rodaje.Medio', ''),
    @((Join-Path $classes 'Rodaje.Proyecto\shell\open\command'), '', $oldCommand),
    @((Join-Path $classes 'Rodaje.Medio\shell\open\command'), '', $oldCommand)
)
foreach ($entry in $checks) { Write-Reg $entry[0] $entry[1] $entry[2] }
$hashes = @{}
foreach ($file in @($oldExe, $oldMarker, $oldLink, $portableMarker, $detached)) {
    $hashes[$file] = (Get-FileHash -LiteralPath $file).Hash
}
function Assert-Upstream {
    foreach ($entry in $checks) {
        Require ((Read-Reg $entry[0] $entry[1]) -ceq $entry[2]) "Changed upstream registration: $($entry[0]) ($($entry[1]))"
    }
    foreach ($file in $hashes.Keys) {
        Require ((Test-Path -LiteralPath $file -PathType Leaf) -and (Get-FileHash -LiteralPath $file).Hash -ceq $hashes[$file]) "Changed or missing file: $file"
    }
}
function Invoke-Setup([string]$exe, [string[]]$options, [string]$log) {
    $common = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS', ('/LOG="{0}"' -f (Join-Path $logs $log)))
    (Start-Process -FilePath $exe -ArgumentList ($common + $options) -Wait -PassThru).ExitCode
}

$env:RODAJE_DATOS = $portable
$builder = Join-Path $PSScriptRoot 'instalador.ps1'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $builder -Version '0.0.1' -Origen $origin -Salida $root -PruebaContrato
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed: $LASTEXITCODE" }
$installer = Join-Path $root 'RodajeEN-0.0.1-instalador.exe'
Require ((Invoke-Setup $installer @('/LANG=en', ('/DIR="{0}"' -f $oldApp)) 'reject-upstream.log') -ne 0) 'Accepted nonempty upstream install directory.'
Assert-Upstream

foreach ($case in 'keep', 'lookalike', 'redirected', 'delete') {
    New-Item -ItemType Directory -Force -Path $newData | Out-Null
    $newMarker = Join-Path $newData 'ajustes.json'
    Set-Content -LiteralPath $newMarker -Value '{"source":"fork"}' -Encoding UTF8
    $newHash = (Get-FileHash -LiteralPath $newMarker).Hash
    $junction = Join-Path $newData 'redirected'
    if ($case -eq 'redirected') { New-Item -Path $junction -ItemType Junction -Target $oldData | Out-Null }
    $lang = if ($case -eq 'delete') { '/LANG=es' } else { '/LANG=en' }
    Require ((Invoke-Setup $installer @($lang) "install-$case.log") -eq 0) "Install failed ($case)."
    Require (((Read-Reg $newKey 'InstallLocation').TrimEnd('\')) -eq $newApp) 'Incorrect fork installation directory.'
    Require (Test-Path -LiteralPath $newLink -PathType Leaf) 'Missing fork shortcut.'
    Assert-Upstream
    Require ((Read-Reg $projectList 'RodajeEN.Proyecto') -ceq '') 'Missing fork project Open with entry.'
    Require ((Read-Reg $mediaList 'RodajeEN.Medio') -ceq '') 'Missing fork media Open with entry.'
    $newExe = Join-Path $newApp 'Rodaje.exe'
    foreach ($progId in $newIds) {
        Require ((Read-Reg (Join-Path $classes "$progId\shell\open\command") '') -ceq ('"{0}" "%1"' -f $newExe)) "Incorrect command for $progId."
    }
    $untracked = Join-Path $newApp 'app\Không xóa.rodaje'
    if ($case -eq 'keep') { Copy-Item -LiteralPath $detached -Destination $untracked }
    $options = @($lang)
    if ($case -in 'delete', 'redirected') { $options += '/BORRARDATOS' }
    if ($case -eq 'lookalike') { $options += '/BORRARDATOS_EXTRA' }
    $uninstaller = Join-Path $newApp 'unins000.exe'
    Require ((Invoke-Setup $uninstaller $options "uninstall-$case.log") -eq 0) "Uninstall failed ($case)."
    for ($i = 0; $i -lt 60 -and ((Test-Path -LiteralPath $uninstaller) -or (Test-Path -LiteralPath $newExe)); $i++) {
        Start-Sleep -Milliseconds 500
    }
    Assert-Upstream
    foreach ($path in @($newKey, $newLink, $newExe, $uninstaller, (Join-Path $newApp 'app\Rodaje.exe')) + ($newIds | ForEach-Object { Join-Path $classes $_ })) {
        Require (-not (Test-Path -LiteralPath $path)) "Unexpected fork residue: $path"
    }
    Require ($null -eq (Read-Reg $projectList 'RodajeEN.Proyecto')) 'Fork project candidate was not removed.'
    Require ($null -eq (Read-Reg $mediaList 'RodajeEN.Medio')) 'Fork media candidate was not removed.'
    if ($case -eq 'delete') {
        Require (-not (Test-Path -LiteralPath $newData)) 'Explicit cleanup did not remove the fork default data directory.'
    } else {
        Require ((Test-Path -LiteralPath $newMarker -PathType Leaf) -and (Get-FileHash -LiteralPath $newMarker).Hash -ceq $newHash) "Fork data should survive case $case."
    }
    if ($case -eq 'redirected') {
        Require (Test-Path -LiteralPath $junction) 'The redirected tree was not preserved.'
        & cmd.exe /d /c ('rmdir "{0}"' -f $junction)
        if ($LASTEXITCODE -ne 0) { throw "Could not unlink the test junction: $LASTEXITCODE" }
        Assert-Upstream
    }
    if ($case -eq 'keep') {
        Require ((Test-Path -LiteralPath $untracked -PathType Leaf) -and (Get-FileHash -LiteralPath $untracked).Hash -ceq $hashes[$detached]) 'An untracked project inside app was changed or removed.'
        Remove-Item -LiteralPath $untracked
        foreach ($dir in @((Split-Path -Parent $untracked), $newApp)) {
            if (Test-Path -LiteralPath $dir) { [IO.Directory]::Delete($dir, $false) }
        }
    }
    Write-Host "Coexistence contract passed: $case"
}
