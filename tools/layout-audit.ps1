# Runs the layout audit: the app poses every screen and dialog on the pretend PC, at the default and the minimum window size,
# and lists every label that is wider than the room it was given. One report per language.
#
#   .\tools\layout-audit.ps1                      every language the app ships (the Strings.*.resx files, plus English)
#   .\tools\layout-audit.ps1 -Languages de,pl     just those
#   .\tools\layout-audit.ps1 -Resume             skips languages whose report is already in the output folder
#   .\tools\layout-audit.ps1 -Parallel 2         how many languages run at once (default: half the processor's cores, at most 6)
#   .\tools\layout-audit.ps1 -Thorough           both reading directions for every language, with the waits a screenshot needs
#   .\tools\layout-audit.ps1 -Out C:\temp\audit   reports elsewhere (default: audit\ under the repository, ignored by git)
#
# A normal run poses each language in the direction it is read in (mirrored for Arabic, left to right for the others) and
# measures as soon as the layout is done. It takes minutes. -Thorough is the old, slow sweep, for when a result looks wrong.
#
# Exit code: the number of distinct clipped labels across all languages (0 is clean), so it can gate a script.
# Windows only, since the app has to open its windows; it does not need the screen captured, so it can run on a second monitor.
param(
    [string[]] $Languages = @(),
    [string] $Out = "",
    [switch] $Resume,
    [int] $Parallel = 0,
    [switch] $Thorough,
    [string] $Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root "SpaceSharp\SpaceSharp.csproj"
if ($Out -eq "") { $Out = Join-Path $root "audit" }
if ($Languages.Count -eq 0) {
    # English first, then every translation file: Strings.de.resx -> de, Strings.zh-Hans.resx -> zh-Hans
    $Languages = @("en") + (Get-ChildItem (Join-Path $root "SpaceSharp.Core\Resources") -Filter "Strings.*.resx" | ForEach-Object { $_.BaseName.Substring("Strings.".Length) } | Sort-Object)
}
if ($Parallel -le 0) { $Parallel = [Math]::Max(1, [Math]::Min(6, [int][Math]::Floor([Environment]::ProcessorCount / 2))) }
if (-not (Test-Path $Out)) { New-Item -ItemType Directory -Path $Out | Out-Null }
# A run that has not finished by then is stuck; the thorough sweep is allowed its old pace.
$patienceSeconds = if ($Thorough) { 900 } else { 300 }

Write-Host "Building $Configuration..."
dotnet build $project -c $Configuration --nologo -v quiet | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
$exe = Get-ChildItem (Join-Path $root "SpaceSharp\bin\$Configuration") -Recurse -Filter "SpaceSharp.exe" | Where-Object { $_.FullName -notmatch "\\publish\\" } | Select-Object -First 1
if (-not $exe) { throw "SpaceSharp.exe not found under SpaceSharp\bin\$Configuration." }

$script:total = 0

# Reads a finished report's first line, prints it, and adds its count to the total.
function Read-Report([string] $lang, [string] $report, [string] $note) {
    if (Test-Path $report) {
        $first = Get-Content $report -TotalCount 1
        Write-Host "  $lang$note $first"
        if ($first -match '(\d+) distinct') { $script:total += [int]$Matches[1] }
    } else {
        Write-Warning "  $lang no report written"
    }
}

$waiting = New-Object System.Collections.Queue
foreach ($lang in $Languages) {
    $report = Join-Path $Out "layout-audit-$lang.txt"
    if ($Resume -and (Test-Path $report)) {
        Read-Report $lang $report " skipped, report exists:"
        continue
    }
    # A report left from an earlier run must not pass for this one's.
    if (Test-Path $report) { Remove-Item $report }
    $waiting.Enqueue(@{ Lang = $lang; Report = $report })
}

$started = Get-Date
Write-Host "Auditing $($waiting.Count) language(s), $Parallel at a time$(if ($Thorough) { ', thorough' })..."
$running = @()
while ($waiting.Count -gt 0 -or $running.Count -gt 0) {
    while ($running.Count -lt $Parallel -and $waiting.Count -gt 0) {
        $next = $waiting.Dequeue()
        $arguments = @("--audit", "`"$($next.Report)`"", "--lang", $next.Lang)
        if ($Thorough) { $arguments += "--thorough" }
        # Each audit run is its own program, so several can be open side by side; none of them talks to the others.
        $next.Process = Start-Process -FilePath $exe.FullName -ArgumentList $arguments -PassThru
        $next.Since = Get-Date
        $running += $next
    }
    Start-Sleep -Milliseconds 200
    $still = @()
    foreach ($run in $running) {
        if ($run.Process.HasExited) {
            Read-Report $run.Lang $run.Report ":"
        } elseif (((Get-Date) - $run.Since).TotalSeconds -gt $patienceSeconds) {
            Write-Warning "  $($run.Lang) did not finish in $patienceSeconds s and was stopped"
            $run.Process | Stop-Process -Force
        } else {
            $still += $run
        }
    }
    $running = $still
}
$took = [int]((Get-Date) - $started).TotalSeconds
Write-Host "Done in $took s: $script:total distinct clipped label(s) across $($Languages.Count) language(s). Reports in $Out."
exit $script:total
