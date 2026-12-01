[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string]$Exe,
    [Parameter(Mandatory = $true)] [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path -LiteralPath $Exe).Path
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$previousData = $env:RODAJE_DATOS
$env:RODAJE_DATOS = Join-Path $OutputDirectory ('i18n-data-' + [guid]::NewGuid().ToString('N'))

function Invoke-LocaleProbe {
    param(
        [string]$Locale,
        [string]$Label,
        [string]$Message,
        [string]$AccessibleName,
        [string]$Number,
        [string]$FileMenu,
        [string]$NewProject,
        [string]$Save
    )
    $report = Join-Path $OutputDirectory "i18n-$Locale.txt"
    Remove-Item -LiteralPath $report -ErrorAction SilentlyContinue
    $cli = @('--i18n-probe', '--sin-audio', '--registro', ('"' + $report + '"'))
    if ($Save) { $cli += @('--i18n-probe-save', $Save) }
    $process = Start-Process -FilePath $Exe -ArgumentList $cli -PassThru
    try {
        $null = $process.Handle
        if (-not $process.WaitForExit(45000)) {
            $process.Kill()
            throw "AOT localization probe timed out ($Locale)."
        }
        $process.Refresh()
        if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $report)) {
            if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 | Write-Host }
            throw "AOT localization probe failed ($Locale, exit $($process.ExitCode))."
        }
        $lines = Get-Content -LiteralPath $report -Encoding UTF8
        foreach ($expected in @(
            "nota: i18n-probe: locale=$Locale",
            "nota: i18n-probe: label=$Label",
            "nota: i18n-probe: message=$Message",
            "nota: i18n-probe: accessibility=$AccessibleName",
            "nota: i18n-probe: number=$Number",
            'nota: i18n-probe: fallback=English fallback',
            "nota: i18n-shell: file=$FileMenu",
            "nota: i18n-shell: new=$NewProject"
        )) {
            if ($lines -cnotcontains $expected) {
                Get-Content -LiteralPath $report -Encoding UTF8 | Write-Host
                throw "Missing localization result: $expected"
            }
        }
        Write-Host "AOT localization probe passed: $Locale"
    } finally {
        $process.Dispose()
    }
}

try {
    # First run starts without settings; subsequent runs read the previous process's actual SettingsStore save.
    Invoke-LocaleProbe -Locale en -Label 'Localization check' -Message 'Checked 3 clips.' -AccessibleName 'Clip speed' -Number '1.5' -FileMenu 'File' -NewProject 'New project' -Save es
    Invoke-LocaleProbe -Locale es -Label 'Prueba de idioma' -Message 'Se revisaron 3 clips.' -AccessibleName 'Velocidad del clip' -Number '1,5' -FileMenu 'Archivo' -NewProject 'Proyecto nuevo' -Save vi
    Invoke-LocaleProbe -Locale vi -Label 'Kiểm tra ngôn ngữ' -Message 'Đã kiểm tra 3 clip.' -AccessibleName 'Tốc độ clip' -Number '1,5' -FileMenu 'File' -NewProject 'New project'
} finally {
    $env:RODAJE_DATOS = $previousData
}
