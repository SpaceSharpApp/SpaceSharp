# Renders the pictures of docs.spacesharp.app with the app itself, the way tools/screenshots.ps1 renders the README's:
# every scene is the real window posed on the pretend PC (SpaceSharp.Core/Services/MockSystem.cs), captured off the
# screen. The scenes are the WikiScenes list in SpaceSharp/MainWindow.Showcase.cs; the README's own scenes are rendered
# too, since the docs show those pictures as well.
#
#   .\tools\screenshots_docs.ps1 -Out C:\path\to\docs-src\images                         everything
#   .\tools\screenshots_docs.ps1 wiki-palettes,changes -Out C:\path\to\docs-src\images   just those
#
# -Out is the images folder of the docs site's pages, which are kept outside this repository; it has to be given.
#
# Windows only (the capture is GDI). Run it on a monitor with room for a 1920 x 1080 window, and at least 1200 px tall for the Inspect scenes, where the window grows around the Inspect window; the screen's scaling decides
# the pixel size of the PNGs.
#
# Every scene is posed with the Accessibility settings at their defaults and without a supporter key, whatever this PC's
# own settings are, so the pictures come out the same for everyone.
param(
    [string[]] $Scenes = @(),
    [string] $Out = "",
    [string] $Size = "1920x1080",
    [string] $Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root "SpaceSharp\SpaceSharp.csproj"
if ($Out -eq "") { throw "Give the docs pages' images folder with -Out; they are kept outside this repository." }
if (-not (Test-Path $Out)) { New-Item -ItemType Directory -Path $Out | Out-Null }

# the file each scene becomes, as the docs pages reference them (README scenes keep the README's names)
$files = [ordered]@{
    none = "screenshot.png"; start = "shot-start.png"; drawer = "shot-filter.png"; insights = "shot-insights.png"; changes = "shot-changes.png"
    inspect = "shot-inspect.png"; menu = "shot-menu.png"; settings = "shot-settings.png"; about = "shot-about.png"; update = "shot-update.png"; light = "shot-light.png"
    duplicates = "shot-duplicates.png"; tabs = "shot-tabs.png"; basket = "shot-basket.png"
    "wiki-colorby-top" = "colorby-top.png"; "wiki-colorby-type" = "colorby-type.png"; "wiki-shading-sheen" = "shading-sheen.png"; "wiki-shading-edges" = "shading-edges.png"; "wiki-shading-pillow" = "shading-pillow.png"; "wiki-shading-layers" = "shading-layers.png"; "wiki-shading-sidelight" = "shading-sidelight.png"; "wiki-shading-off" = "shading-off.png"; "wiki-zoomed" = "zoomed.png"; "wiki-free-space" = "free-space.png"; "wiki-physical" = "physical.png"; "wiki-classic" = "classic.png"
    "wiki-rail" = "filter-rail.png"; "wiki-filtered" = "filtered.png"; "wiki-palette-picker" = "palette-picker.png"; "wiki-shortcuts" = "shortcuts.png"
    "wiki-changes-everything" = "changes-everything.png"; "wiki-inspect-selection" = "inspect-selection.png"
    "wiki-palettes" = "palettes.png"; "wiki-palette-editor" = "palette-editor.png"
    "wiki-settings-general" = "settings-general.png"; "wiki-settings-behavior" = "settings-behavior.png"; "wiki-settings-appearance" = "settings-appearance.png"
    "wiki-settings-text" = "settings-text.png"; "wiki-settings-map" = "settings-map.png"; "wiki-settings-scanning" = "settings-scanning.png"
    "wiki-rtl" = "rtl.png"
    "wiki-achievements" = "achievements.png"; "wiki-achievement-toast" = "achievement-toast.png"
    "wiki-empty-folders" = "empty-folders.png"; "wiki-duplicates" = "duplicates.png"; "wiki-export" = "export.png"; statistics = "shot-statistics.png"; tree = "shot-tree.png"
    "wiki-inspect-file" = "inspect-file.png"; "wiki-settings-accessibility" = "settings-accessibility.png"; "wiki-color-vision" = "color-vision.png"; "wiki-supporter" = "supporter.png"
    "wiki-hover" = "hover-card.png"; "wiki-tabs-folder" = "tabs-folder.png"
}
if ($Scenes.Count -eq 0) { $Scenes = @($files.Keys) }

Write-Host "Building $Configuration..."
dotnet build $project -c $Configuration --nologo -v quiet | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
$exe = Get-ChildItem (Join-Path $root "SpaceSharp\bin\$Configuration") -Recurse -Filter "SpaceSharp.exe" | Where-Object { $_.FullName -notmatch "\\publish\\" } | Select-Object -First 1
if (-not $exe) { throw "SpaceSharp.exe not found under SpaceSharp\bin\$Configuration." }

foreach ($scene in $Scenes) {
    if (-not $files.Contains($scene)) { Write-Warning "No such scene: $scene"; continue }
    $target = Join-Path $Out $files[$scene]
    Write-Host "  $scene -> $target"
    # a running SpaceSharp would take the arguments instead of letting a second window open, so the scene waits for it
    while (Get-Process SpaceSharp -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }
    # The mirrored window is shown in Arabic, the language that mirrors it, not as mirrored English.
    $lang = if ($scene -eq "wiki-rtl") { @("--lang", "ar") } else { @() }
    & $exe.FullName --scene $scene --shot $target --size $Size @lang | Out-Null
    $proc = Get-Process SpaceSharp -ErrorAction SilentlyContinue
    if ($proc) { $proc | Wait-Process -Timeout 60 }
    if (-not (Test-Path $target)) { Write-Warning "  nothing written for $scene" }
}
Write-Host "Done. The pictures are in $Out."
