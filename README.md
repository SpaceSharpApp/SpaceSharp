<p align="center">
  <img src="docs/header.png" width="800" alt="SpaceSharp: see where your disk space went">
</p>

<p align="center">
  A fast, zoomable treemap of your drives, in the spirit of <a href="https://www.stardock.com/products/spacemonger/">SpaceMonger</a>.
</p>

<p align="center">
  <a href="https://github.com/SpaceSharpApp/SpaceSharp/releases/latest"><img src="docs/button-download.svg" height="44" alt="Download for Windows"></a>
  <a href="https://spacesharp.app/"><img src="docs/button-website.svg" height="44" alt="Website"></a>
  <a href="https://docs.spacesharp.app/"><img src="docs/button-docs.svg" height="44" alt="Docs"></a>
</p>

<p align="center">
  <sub><a href="CHANGELOG.md">Version 3.1.0</a> · MIT license · Windows 10 and 11 · 18 languages · No telemetry</sub>
</p>

<p align="center">
  <img src="docs/screenshot.png" alt="SpaceSharp showing a drive as a treemap, with sample data">
  <br>
  <sub>Every file and folder is a box sized by the space it uses. Sample data.</sub>
</p>

Your drive is full and you do not know why. SpaceSharp reads it in seconds and draws it as one picture: folders are frames, files are boxes inside them, and the biggest boxes are where the space went. Zoom in, filter in plain words, see what changed since last time, collect what you do not need in a basket, and send it to the Recycle Bin without leaving the map.

One portable `.exe` or a self-updating installer. Free, open source, code-signed, and it sends nothing anywhere.

## What it does

- **Scans a terabyte in seconds.** The NTFS file table is read directly; a parallel folder walk covers everything else, drawing the map while it runs.
- **One map, two ways to draw it.** Classic (square boxes and a grid) or Modern (rounded cards with file icons and names that wrap to fit their box); Physical sizing by bytes or Uniform, where every file in a folder is drawn the same. Twenty-four palettes, five shading looks, and an editor for your own colors.
- **Filters in plain words.** `videos over 1GB older than a year` dims everything else and keeps the layout. A drawer writes the same filter from tiles and scales.
- **Keeps several scans open.** Each scan gets a tab with its own zoom, filter, comparison and view. While a scan is open, the side panel lists your saved scans, and a click opens another drive in a new tab without scanning it again.
- **Collects before it deletes.** Drag files and folders from the map into the basket, look them over with each item's details, then move them to the Recycle Bin or delete them for good. Nothing happens until you say so.
- **Will not delete what the system needs.** The Windows folder, the page and boot files, the registry and the folders that hold your programs and profile are refused everywhere something can be deleted. Anything in a program folder always asks first.
- **Tells you what is safe to clear.** Insights lists the usual suspects with the space they hold, finds empty folders and duplicate files, and every row is a click back to the map.
- **Lists the scan as a tree.** The Tree view is a table of folders that open in place, each line with its share of the folder it is in, its size, its file and folder counts and when it last changed; any column sorts, resizes and moves, a right-click has the same menu as the map, and a double-click goes back to the map.
- **Shows the scan as a report.** Statistics lays out the files by size class, kind and age, the biggest extensions and the largest files and folders, SpaceMonger style; every figure opens the map filtered to it, and with a compared scan every figure carries its change.
- **Remembers every scan.** Each scan is saved as a `.sharpmap` file, yesterday's map is one click away, and Changes says in one sentence how much fuller the drive got, names the folders responsible, and draws every scan on a timeline.
- **Exports a table.** Any folder, the largest files, the filter's matches or the changes, as CSV or TSV with the columns you pick, or straight to the clipboard.
- **Opens in Visual Studio Code.** A bundled extension, installed from Settings, shows a saved scan as a table inside VS Code and adds "Scan in SpaceSharp" to a folder's menu.
- **Adjusts to how you see.** Text size, a reading font, reduced motion, and a Color vision setting that adapts every palette for red-weak, green-weak or blue-weak vision.

## A tour

<table align="center">
  <tr>
    <td align="center" width="50%"><a href="docs/shot-start.png"><img src="docs/shot-start.png" alt="The start screen"></a><br><sub><b>Start.</b> Your last scan ready to open, the earlier ones under it, how full every drive is.</sub></td>
    <td align="center" width="50%"><a href="docs/shot-insights.png"><img src="docs/shot-insights.png" alt="The Insights view"></a><br><sub><b>Insights.</b> The map swapped for the numbers, every row a click back to it.</sub></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/shot-filter.png"><img src="docs/shot-filter.png" alt="The filter drawer"></a><br><sub><b>Filter.</b> Pick types, set size and age, and the map dims to the matches.</sub></td>
    <td align="center"><a href="docs/shot-changes.png"><img src="docs/shot-changes.png" alt="The Changes view"></a><br><sub><b>Changes.</b> How much fuller, where it went and what left.</sub></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/shot-inspect.png"><img src="docs/shot-inspect.png" alt="The Inspect window"></a><br><sub><b>Inspect.</b> Where the space is, by type and by age.</sub></td>
    <td align="center"><a href="docs/shot-menu.png"><img src="docs/shot-menu.png" alt="The right-click menu"></a><br><sub><b>Right-click.</b> The item's facts and share, then only the rows that apply.</sub></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/shot-duplicates.png"><img src="docs/shot-duplicates.png" alt="The duplicate finder"></a><br><sub><b>Duplicates.</b> Files kept twice, in sets; keep the first or the newest with one click.</sub></td>
    <td align="center"><a href="docs/shot-settings.png"><img src="docs/shot-settings.png" alt="Settings, Treemap page"></a><br><sub><b>Settings.</b> Every change shows in the preview as you make it.</sub></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/shot-light.png"><img src="docs/shot-light.png" alt="The light theme, colored by file type"></a><br><sub><b>Light theme.</b> Colored by file type, with the Earth palette.</sub></td>
    <td align="center"><a href="docs/shot-about.png"><img src="docs/shot-about.png" alt="The About window"></a><br><sub><b>About.</b> Version, update, credits, the keyboard map and the achievements.</sub></td>
  </tr>
</table>

## Download

For 64-bit Windows 10 and 11, from the [latest release](https://github.com/SpaceSharpApp/SpaceSharp/releases/latest).

| File | Best for |
|---|---|
| **[SpaceSharp-win-x64.exe](https://github.com/SpaceSharpApp/SpaceSharp/releases/latest/download/SpaceSharp-win-x64.exe)** | One portable file. Nothing to install; you download new versions yourself. |
| **[SpaceSharp-win-x64-Setup.exe](https://github.com/SpaceSharpApp/SpaceSharp/releases/latest/download/SpaceSharp-win-x64-Setup.exe)** | One-click install to your profile, no admin rights, updates itself. |
| **[SpaceSharp-win-x64.msi](https://github.com/SpaceSharpApp/SpaceSharp/releases/latest/download/SpaceSharp-win-x64.msi)** | A regular installer: choose the folder, for you or for everyone. Updates itself. |

Or with Scoop:

```powershell
scoop bucket add spacesharp https://github.com/SpaceSharpApp/scoop-bucket
scoop install spacesharp/spacesharp
```

32-bit Windows gets the same three with **x86** in the name. SmartScreen may ask for **More info › Run anyway** while a new certificate earns its reputation.

**Requirements:** Windows 10 or 11, 64-bit or 32-bit (Windows on ARM runs the x64 build through emulation). Nothing else to install: the .NET runtime ships inside every download. SpaceSharp starts as administrator, so Windows asks for permission as it opens; that is what lets it read a drive's file table. Say no and it still starts, and reads drives folder by folder.

## Privacy and security

- **No telemetry, no account, no network use** while scanning, filtering or cleaning. The app reads names, sizes, dates and attributes; it never opens file contents except in the duplicate finder, which you start yourself.
- **Two requests, both optional:** the update check and What's new read the public release list on GitHub. The portable exe makes neither; the installed app's check can be switched off in Settings.
- **Signed and checksummed.** Every file in a release is code-signed, so Windows shows a verified publisher, and `SHA256SUMS.txt` lets you check a download.
- **Deleting is deliberate.** Everything goes to the Recycle Bin by default, what the operating system needs cannot be deleted at all, anything in a program or app folder always asks first, and Delete permanently warns that it cannot be undone.

Found a vulnerability? [SECURITY.md](.github/SECURITY.md) explains private reporting and what the app does with your disk, so you can judge the risk yourself.

## How it compares

| | SpaceSharp | WizTree | WinDirStat | SpaceMonger |
|---|---|---|---|---|
| Reads the NTFS file table for fast scans | Yes | Yes | Yes, since 2.5 | No |
| Zoomable map you fly into | Yes | No | No | Yes |
| Filter in plain words | Yes | Name search | No | No |
| Says what is safe to clear | Yes | No | No | No |
| Saves scans and shows what changed | Yes | Export only | No | No |
| Finds duplicate files by contents | Yes | No | Yes | No |
| Statistics page: files by size, kind and age | Yes, every figure opens the map | By extension | By extension | Yes |
| Open source | Yes, MIT | No | Yes, GPL | No, abandoned |
| Price | Free | Free for home use | Free | Was paid |

From each tool's own documentation; the fuller table is on [spacesharp.app](https://spacesharp.app/#compare). They are good tools, and SpaceSharp borrows ideas from all three.

## Languages

English, Norwegian Bokmål, Danish, Swedish, German, Dutch, French, Spanish, Italian, Portuguese, Polish, Russian, Ukrainian, Turkish, Japanese, Korean, Chinese (Simplified) and Arabic. English and Norwegian are written by hand; the other sixteen are machine translations marked as such in the app, and corrections from native speakers are welcome ([CONTRIBUTING.md](.github/CONTRIBUTING.md)).

## The first minute

1. **Click a drive.** An NTFS drive is read from its file table in seconds; anything else is walked folder by folder.
2. **Look at the big boxes.** Double-click to zoom in, Backspace to come back up, right-click for everything about an item.
3. **Type what you are looking for.** Ctrl+F, then `videos over 1GB older than a year`. Ctrl+A selects the matches, Del sends them to the Recycle Bin, or drag them to the basket to decide later.

Everything else is at [docs.spacesharp.app](https://docs.spacesharp.app/): [getting started](https://docs.spacesharp.app/getting-started), [reading the map](https://docs.spacesharp.app/reading-the-map), [the filter language](https://docs.spacesharp.app/the-filter), [Insights](https://docs.spacesharp.app/insights), [Changes](https://docs.spacesharp.app/changes), [the Tree view](https://docs.spacesharp.app/tree), [Statistics](https://docs.spacesharp.app/statistics), [cleaning up](https://docs.spacesharp.app/cleaning-up), [the basket](https://docs.spacesharp.app/basket), [exporting](https://docs.spacesharp.app/exporting), [every setting](https://docs.spacesharp.app/settings-reference), [keyboard shortcuts](https://docs.spacesharp.app/keyboard-shortcuts), [the command line](https://docs.spacesharp.app/command-line), [privacy](https://docs.spacesharp.app/privacy-and-security) and the [FAQ](https://docs.spacesharp.app/faq).

## Building

The [.NET 11 SDK](https://dotnet.microsoft.com/download) on Windows, macOS or Linux:

```powershell
dotnet run --project .\SpaceSharp\SpaceSharp.csproj
dotnet test
```

`SpaceSharp` is the app (Avalonia, drawn with Skia); `SpaceSharp.Core` is plain .NET (the tree, the layout, scanning, scan files, strings, settings). `SpaceSharp.Tests` covers what does not need a screen and runs on every push; [TESTS.md](TESTS.md) says what each test holds. How it all fits together, and where to add a palette, a file type or a translation, is in [DEVELOPING.md](DEVELOPING.md). The macOS and Linux packages are not published yet; the app builds and runs there from source.

## Known limitations

- Size on disk is an estimate for files stored inside the MFT and leaves out alternate data streams.
- Junctions and symbolic links are not followed; the target counts where it lives.
- Online-only cloud files show their full size in file-size mode; size on disk shows the local footprint.
- With "Count hard links once" off (on by default), a folder walk counts hard-linked data once per name, so `WinSxS` can look bigger than it is.

## Feedback, credits, license

[Report a bug](https://github.com/SpaceSharpApp/SpaceSharp/issues/new?template=bug_report.yml) (About › Report a bug fills in your version and system), [suggest a feature](https://github.com/SpaceSharpApp/SpaceSharp/issues/new?template=feature_request.yml), or read how to [contribute](.github/CONTRIBUTING.md) code, palettes and translations. Accessibility notes are in [ACCESSIBILITY.md](ACCESSIBILITY.md); release notes in [CHANGELOG.md](CHANGELOG.md).

Squarified treemaps by Bruls, Huizing and van Wijk (2000). Inspired by [SpaceMonger](https://www.stardock.com/products/spacemonger/). Built with [Avalonia UI](https://avaloniaui.net) and [SkiaSharp](https://github.com/mono/SkiaSharp) on .NET 11, in the [Inter](https://rsms.me/inter/) typeface, with [Atkinson Hyperlegible](https://github.com/googlefonts/atkinson-hyperlegible) as the optional reading font and [Bricolage Grotesque](https://github.com/ateliertriay/bricolage) for the name, and with [Velopack](https://velopack.io) for the installer and updates; icons are [Lucide](https://lucide.dev). Licenses for all of it are in [THIRD-PARTY.md](THIRD-PARTY.md).

SpaceSharp is free and complete, and stays that way. If you want to say thanks, the [Supporter edition](https://spacesharp.app/supporter/) is a one-time contribution of your choosing: you get a supporter key and, if you like, your name in the credits. It unlocks no feature.

[MIT License](LICENSE). Made by ClearanceClarence.
