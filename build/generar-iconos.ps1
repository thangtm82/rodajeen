# Genera los iconos de RodajeEN desde sus SVG (no modifica assets/marca del proyecto original).
# Se necesita FFmpeg con librsvg; los ICO se versionan y no hay que regenerarlos para compilar.
[CmdletBinding()]
param([string]$Ffmpeg = '')

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$marca = Join-Path $raiz 'assets/rodajeen'
$entorno = if ($env:RODAJE_ENTORNO) { $env:RODAJE_ENTORNO } else { Join-Path $raiz '.entorno' }
if (-not $Ffmpeg) { $Ffmpeg = Join-Path $entorno 'ffmpeg/bin/ffmpeg.exe' }
if (-not (Test-Path -LiteralPath $Ffmpeg -PathType Leaf)) { throw "Falta $Ffmpeg (corre build\preparar-entorno.ps1)." }
$tamanos = 16, 20, 24, 32, 40, 48, 64, 128, 256
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('rodaje-iconos-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null

function Rasterizar([string]$svg, [int]$lado, [string]$png) {
    & $ffmpeg -hide_banner -v error -y -width $lado -height $lado -i $svg -frames:v 1 -pix_fmt rgba $png
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $png)) { throw "ffmpeg no pudo rasterizar $svg a $lado px." }
}

function Escribir-Ico([string]$destino, [string[]]$pngs, [int[]]$lados) {
    $datos = foreach ($p in $pngs) { , [IO.File]::ReadAllBytes($p) }
    $ms = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter($ms)
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count)
    $offset = 6 + 16 * $pngs.Count
    for ($i = 0; $i -lt $pngs.Count; $i++) {
        $l = if ($lados[$i] -ge 256) { 0 } else { $lados[$i] }
        $w.Write([byte]$l); $w.Write([byte]$l); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$datos[$i].Length); $w.Write([uint32]$offset)
        $offset += $datos[$i].Length
    }
    foreach ($d in $datos) { $w.Write($d) }
    $w.Flush()
    [IO.File]::WriteAllBytes($destino, $ms.ToArray())
}

try {
    foreach ($nombre in 'rodaje', 'rodaje-proyecto') {
        $svg = Join-Path $marca "$nombre.svg"
        $pngs = foreach ($t in $tamanos) {
            $png = Join-Path $tmp "$nombre-$t.png"
            Rasterizar $svg $t $png
            $png
        }
        Escribir-Ico (Join-Path $marca "$nombre.ico") $pngs $tamanos
        Write-Host "  $nombre.ico"
    }
}
finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
