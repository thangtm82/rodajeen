# Real app/installer coexistence on a fresh disposable Windows runner; never run on a workstation.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT -or
    $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {
    throw 'The real installer smoke requires a disposable GitHub-hosted Windows runner.'
}
if ($env:RODAJE_CERTIFICADO -or $env:RODAJE_CERTIFICADO_CLAVE) { throw 'Code signing is not permitted in this test.' }

$repo = Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $PSScriptRoot 'autoprueba.psm1') -DisableNameChecking -Force
$local = [Environment]::GetFolderPath('LocalApplicationData')
$menu = [Environment]::GetFolderPath('Programs')
$oldApp = Join-Path $local 'Programs\Rodaje'
$newApp = Join-Path $local 'Programs\RodajeEN'
$oldData = Join-Path $local 'Rodaje'
$newData = Join-Path $local 'RodajeEN'
$oldLink = Join-Path $menu 'Rodaje.lnk'
$newLink = Join-Path $menu 'RodajeEN.lnk'
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$oldKey = Join-Path $uninstall '{6C0B2F4E-5D1A-4C7B-9E3F-52A8D9104A11}_is1'
$newKey = Join-Path $uninstall '{C297E9DB-E366-4533-82D2-9C75DD62ED97}_is1'
$classes = 'HKCU:\Software\Classes'
$extension = Join-Path $classes '.rodaje'
$choices = Join-Path $extension 'OpenWithProgids'
$mediaChoices = Join-Path $classes '.mp4\OpenWithProgids'
$oldOpen = Join-Path $classes 'Rodaje.Proyecto\shell\open\command'
$newOpen = Join-Path $classes 'RodajeEN.Proyecto\shell\open\command'
$userChoice = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.rodaje\UserChoice'
foreach ($path in @($oldApp, $newApp, $oldData, $newData, $oldLink, $newLink, $oldKey, $newKey, $extension, $userChoice) +
    @('Rodaje.Proyecto', 'Rodaje.Medio', 'RodajeEN.Proyecto', 'RodajeEN.Medio' | ForEach-Object { Join-Path $classes $_ })) {
    if (Test-Path -LiteralPath $path) { throw "Refusing to touch a non-fresh installation or association: $path" }
}

$root = Join-Path $env:RUNNER_TEMP ('rodaje-real-' + [guid]::NewGuid().ToString('N'))
$logs = Join-Path $repo 'TestResults\installer-real'
$null = New-Item -ItemType Directory -Path $root, $logs
function Require([bool]$Condition, [string]$Message) { if (-not $Condition) { throw $Message } }
function Read-Reg([string]$Path, [string]$Name) {
    $key = Get-Item -LiteralPath $Path -ErrorAction SilentlyContinue
    if ($key) {
        try { $key.GetValue($Name, $null) } finally { $key.Close() }
    }
}
function Invoke-Setup([string]$Exe, [string]$Name, [string[]]$Options = @()) {
    $cli = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS', ('/LOG="{0}"' -f (Join-Path $logs "$Name.log"))) + $Options
    $p = Start-Process -FilePath $Exe -ArgumentList $cli -PassThru
    try {
        $null = $p.Handle
        if (-not $p.WaitForExit(180000)) { $p.Kill(); throw "Timed out: $Name" }
        Require ($p.ExitCode -eq 0) "$Name exited with $($p.ExitCode)."
    } finally { $p.Dispose() }
}
function Assert-Installed([string]$Directory, [string]$Key, [string]$Shortcut, [string]$Id, [string]$Command) {
    Require (((Read-Reg $Key 'InstallLocation').TrimEnd('\')) -ceq $Directory) "Wrong install location: $Id"
    Require ((Read-Reg $Command '') -ceq ('"{0}" "%1"' -f (Join-Path $Directory 'Rodaje.exe'))) "Wrong Open with command: $Id"
    Require ((Read-Reg $choices "$Id.Proyecto") -ceq '' -and (Read-Reg $mediaChoices "$Id.Medio") -ceq '') "Missing Open with registration: $Id"
    Require (Test-Path -LiteralPath $Shortcut -PathType Leaf) "Missing Start menu shortcut: $Id"
    Require ((Test-Path -LiteralPath (Join-Path $Directory 'Rodaje.exe') -PathType Leaf) -and
        (Test-Path -LiteralPath (Join-Path $Directory 'app\Rodaje.exe') -PathType Leaf)) "Missing installed executables: $Id"
}
function Invoke-Editor([string]$Directory, [string]$DataDirectory, [string]$Name) {
    $editor = Join-Path $Directory 'app\Rodaje.exe'
    $log = Join-Path $logs "$Name.txt"
    $env:RODAJE_DATOS = $DataDirectory
    $p = Start-Process -FilePath $editor -WorkingDirectory $Directory -ArgumentList @('--arranque', '--sin-audio', '--registro', ('"{0}"' -f $log)) -PassThru
    try {
        $null = $p.Handle
        if (-not $p.WaitForExit(50000)) { $p.Kill(); throw "Installed editor did not exit: $Name" }
        Confirmar-Autoprueba -Codigo $p.ExitCode -Registro $log -ErrorTxt (Join-Path $Directory 'app\rodaje-error.txt') -Fallos (Join-Path $DataDirectory 'fallos')
        Write-Host "PASS: $Name"
    } finally { $p.Dispose() }
}
function Wait-ForRemoval([string]$Path) {
    # Inno can exit before its temporary copy removes the original uninstaller.
    # Windows may deny metadata reads while deletion is pending; that is not proof of absence.
    $lastState = 'still present'
    for ($i = 0; $i -le 90; $i++) {
        try {
            $null = [IO.File]::GetAttributes($Path)
            $lastState = 'still present'
        } catch {
            $cause = $_.Exception.GetBaseException()
            if ($cause -is [IO.FileNotFoundException] -or $cause -is [IO.DirectoryNotFoundException]) { return }
            if ($cause -isnot [UnauthorizedAccessException]) { throw }
            $lastState = $cause.Message
        }
        if ($i -lt 90) { Start-Sleep -Milliseconds 250 }
    }
    throw "Uninstaller did not remove ${Path}: $lastState"
}

# Byte pin from the official GitHub release asset metadata, not a floating “latest”.
$upstream = Join-Path $root 'Rodaje-1.0.5-instalador.exe'
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/Dathinel/rodaje/releases/download/v1.0.5/Rodaje-1.0.5-instalador.exe' -OutFile $upstream
$sha = (Get-FileHash -LiteralPath $upstream -Algorithm SHA256).Hash
Require ($sha -eq 'c50615fe019c183482b48b6b81ff0bf3671bbb712644316cc478e1ebb42a0bb0') 'The upstream installer did not match the pinned SHA-256.'

# Build two installer metadata versions of the same verified checkout payload.
# This tests an Inno version transition without implying a prior published fork binary.
$builder = Join-Path $PSScriptRoot 'instalador.ps1'
$dist = Join-Path $repo 'dist\Rodaje'
foreach ($version in '1.0.4', '1.0.5') {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $builder -Version $version -Origen $dist -Salida $root
    Require ($LASTEXITCODE -eq 0) "Could not build unsigned test installer: $version"
}
$fork1 = Join-Path $root 'RodajeEN-1.0.4-instalador.exe'
$fork2 = Join-Path $root 'RodajeEN-1.0.5-instalador.exe'
Invoke-Setup $upstream 'upstream-install' @('/LANG=es', '/TASKS=proyectos,videos')
Assert-Installed $oldApp $oldKey $oldLink 'Rodaje' $oldOpen
$null = New-Item -ItemType Directory -Path $oldData, $newData
$oldKeep = Join-Path $oldData 'keep.txt'
$newKeep = Join-Path $newData 'keep.txt'
$project = Join-Path $root 'Tấm bia bạc.rodaje'
Set-Content -LiteralPath $oldKeep -Value 'Upstream user-data sentinel.'
Set-Content -LiteralPath $newKeep -Value 'Fork user-data sentinel.'
Set-Content -LiteralPath $project -Value 'Detached project sentinel.'
$stable = @{}
foreach ($file in @($oldKeep, $oldLink, $project, (Join-Path $oldApp 'Rodaje.exe'), (Join-Path $oldApp 'app\Rodaje.exe'))) {
    $stable[$file] = (Get-FileHash -LiteralPath $file).Hash
}
$newHash = (Get-FileHash -LiteralPath $newKeep).Hash

function Assert-UpstreamPreserved {
    Assert-Installed $oldApp $oldKey $oldLink 'Rodaje' $oldOpen
    Require ((Read-Reg $extension '') -ceq 'Rodaje.Proyecto') 'The default .rodaje association changed.'
    Require (-not (Test-Path -LiteralPath $userChoice)) 'The fork wrote Explorer UserChoice.'
    foreach ($file in $stable.Keys) {
        Require ((Test-Path -LiteralPath $file -PathType Leaf) -and (Get-FileHash -LiteralPath $file).Hash -ceq $stable[$file]) "The fork changed an upstream file or the detached project: $file"
    }
}

Invoke-Setup $fork1 'fork-install-en' @('/LANG=en', '/TASKS=proyectos,videos')
Assert-Installed $newApp $newKey $newLink 'RodajeEN' $newOpen
Assert-UpstreamPreserved
Require ((Read-Reg $newKey 'DisplayVersion') -ceq '1.0.4') 'Missing first test installer version.'
$env:RODAJE_FORZAR_WARP = '1'
Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue
Invoke-Editor $oldApp $oldData 'upstream-window-ready'
Invoke-Editor $newApp $newData 'fork-window-ready'
Invoke-Setup $fork2 'fork-upgrade-es' @('/LANG=es', '/TASKS=proyectos,videos')
Assert-Installed $newApp $newKey $newLink 'RodajeEN' $newOpen
Require ((Read-Reg $newKey 'DisplayVersion') -ceq '1.0.5') 'In-place upgrade did not advance the installer metadata.'
Require ((Get-FileHash -LiteralPath $newKeep).Hash -ceq $newHash) 'The upgrade changed fork user data.'
Assert-UpstreamPreserved
Invoke-Editor $newApp $newData 'fork-upgraded-window-ready'
Write-Host 'PASS: side-by-side install and in-place upgrade'

$uninstaller = Join-Path $newApp 'unins000.exe'
Invoke-Setup $uninstaller 'fork-uninstall-keep'
Wait-ForRemoval $uninstaller
Assert-UpstreamPreserved
Require ((Get-FileHash -LiteralPath $newKeep).Hash -ceq $newHash) 'Ordinary uninstall discarded fork user data.'
Require (($null -eq (Read-Reg $choices 'RodajeEN.Proyecto')) -and ($null -eq (Read-Reg $mediaChoices 'RodajeEN.Medio'))) 'Fork Open with registrations remained.'
Require (-not (Test-Path -LiteralPath $newKey) -and -not (Test-Path -LiteralPath $newLink)) 'Fork installation entries remained.'
Write-Host 'PASS: ordinary uninstall preserves both data directories'

Invoke-Setup $fork2 'fork-reinstall' @('/LANG=es', '/TASKS=proyectos,videos')
Invoke-Setup $uninstaller 'fork-uninstall-delete' @('/BORRARDATOS')
Wait-ForRemoval $uninstaller
Assert-UpstreamPreserved
Require (-not (Test-Path -LiteralPath $newData)) 'Explicit cleanup did not remove fork data.'
Invoke-Editor $oldApp $oldData 'upstream-window-ready-after-fork-uninstall'
Write-Host 'PASS: explicit data removal is fork-only'
