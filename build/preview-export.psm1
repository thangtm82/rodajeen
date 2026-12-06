# Validate independently of the editor's progress report.
function Confirmar-PreviewExport {
    param(
        [Parameter(Mandatory = $true)][string]$Video,
        [Parameter(Mandatory = $true)][string]$Probe,
        [Parameter(Mandatory = $true)][string]$Ffmpeg,
        [Parameter(Mandatory = $true)][string]$Extracted
    )
    $json = & $Probe -v error -show_streams -of json $Video
    if ($LASTEXITCODE -ne 0) { throw 'FFprobe could not read the preview MP4.' }
    $streams = (($json -join [Environment]::NewLine) | ConvertFrom-Json).streams
    $v = @($streams | Where-Object codec_type -eq 'video')
    $a = @($streams | Where-Object codec_type -eq 'audio')
    $s = @($streams | Where-Object codec_type -eq 'subtitle')
    if ($v.Count -ne 1 -or $a.Count -ne 1 -or $s.Count -ne 1) {
        throw 'Expected exactly one video, one audio and one selectable subtitle stream.'
    }
    $duration = [double]::Parse($v[0].duration, [Globalization.CultureInfo]::InvariantCulture)
    if ($v[0].width -ne 1080 -or $v[0].height -ne 1920 -or $v[0].avg_frame_rate -ne '30/1' -or
        [math]::Abs($duration - 1.0) -gt 0.04 -or $a[0].codec_name -ne 'aac' -or $s[0].codec_name -ne 'mov_text') {
        throw "Unexpected MP4 streams or duration: $($json -join ' ')"
    }
    & $Ffmpeg -hide_banner -loglevel error -i $Video -map '0:s:0' -f srt $Extracted
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract selectable captions for independent verification.' }
    $actual = @((Get-Content -LiteralPath $Extracted -Encoding UTF8) | Where-Object { $_ -ne '' })
    $expected = @(
        '1', '00:00:00,000 --> 00:00:00,500', 'Tấm bia bạc',
        '2', '00:00:00,500 --> 00:00:01,000', 'Un regalo extraño'
    )
    if (($actual -join "`n") -cne ($expected -join "`n")) {
        throw "Unexpected caption text or retiming: $($actual -join ' | ')"
    }
    "1080x1920 at 30 fps; video=$($v[0].codec_name); AAC; mov_text; 1 s; captions match the output clock"
}
Export-ModuleMember -Function Confirmar-PreviewExport
