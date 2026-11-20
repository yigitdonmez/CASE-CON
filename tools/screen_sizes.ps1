# Screen-size check: runs the Windows build of the app at several phone/tablet window sizes and captures
# the home page (cover + form) and every demo scene. Review the PNGs (or contact sheets) afterwards.
#
#   powershell -File tools/screen_sizes.ps1 [-Exe path\to\CaseCon.exe] [-Out folder] [-Sizes "360x640","393x852"]
#
# Needs the demo build (Debug with -p:Demo=true). Without -Exe the script builds it itself into its own folder
# (%TEMP%\casecon_demo), so the normal bin never contains the demo. Window sizes are in device-independent pixels.
param(
    [string]$Exe = "",
    [string]$Out = "$env:TEMP\trust_screen_sizes",
    # The UI is scaled to a ~400-wide logical sheet (ScaleLayout), so a smaller window with the same aspect ratio
    # gives exactly the phone's layout. That keeps every window inside a 1080p laptop screen:
    #   320x568  small/old phone (16:9)         360x640  budget Android (16:9)
    #   412x732  short wide phone                360x780  modern 19.5:9 phone (393x852, 430x932…)
    #   340x780  extra tall 20:9+ phone          1000x780 tablet / desktop window (centered sheet)
    #   360x780@1.3  modern phone with large system text
    [string[]]$Sizes = @("320x568", "360x640", "412x732", "360x780", "340x780", "1000x780", "360x780@1.3"),
    [int]$SceneMs = 3500,
    [int]$Scenes = 33
)

if (-not $Exe) {
    $demoOut = "$env:TEMP\casecon_demo"
    dotnet build "$PSScriptRoot\..\src\ProjectTrust.App" -f net10.0-windows10.0.19041.0 -p:Demo=true --artifacts-path $demoOut |
        Select-String " error |Hata" | ForEach-Object { Write-Host $_ }
    $Exe = (Get-ChildItem "$demoOut\bin" -Recurse -Filter CaseCon.exe |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
}
Write-Host "exe: $Exe"

function Run-App([hashtable]$envs, [int]$seconds) {
    foreach ($k in $envs.Keys) { Set-Item "Env:$k" $envs[$k] }
    $p = Start-Process $Exe -PassThru
    Start-Sleep -Seconds $seconds
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
    foreach ($k in $envs.Keys) { Remove-Item "Env:$k" -ErrorAction SilentlyContinue }
}

# Accept both -Sizes a,b and -Sizes "a,b" (powershell -File passes the latter as one string).
$Sizes = $Sizes | ForEach-Object { $_.Split(",") } | Where-Object { $_ }
foreach ($spec in $Sizes) {
    $parts = $spec.Split("@")
    $size = $parts[0]
    $font = if ($parts.Length -gt 1) { $parts[1] } else { "1" }
    $dir = Join-Path $Out ($spec.Replace("@", "_f"))
    New-Item -ItemType Directory -Force $dir | Out-Null
    Write-Host "== $spec -> $dir"

    $base = @{ TRUST_WIN_SIZE = $size; TRUST_FONT_SCALE = $font; TRUST_SHOT_DIR = $dir }
    Run-App ($base + @{ TRUST_SHOT_HOME = "1" }) 6
    Rename-Item (Join-Path $dir "home.png") "home_title.png" -Force -ErrorAction SilentlyContinue
    Run-App ($base + @{ TRUST_SHOT_HOME = "1"; TRUST_HOME_FORM = "1" }) 6
    Rename-Item (Join-Path $dir "home.png") "home_form.png" -Force -ErrorAction SilentlyContinue
    Run-App ($base + @{ TRUST_DEMO = "auto" }) ([int](($Scenes * $SceneMs) / 1000) + 6)
}
Write-Host "done"
