# Branding

Everything SpaceSharp shows of itself, in the app, the installer, the README and the sites, follows the rules on this page. The files are committed as they are; there is no script in the repository that regenerates them, and the Illustrator sources (`*.ai`, in Git LFS, see `.gitattributes`) predate the current identity and are kept for reference only.

## Files

| File | What it is |
|---|---|
| `SpaceSharp/Assets/SpaceSharp.svg` | The mark, the source of every other drawing of it |
| `SpaceSharp/Assets/SpaceSharp.ico` | The app icon: the mark on its rounded Graphite tile from 32 px up (32, 40, 48, 64, 96, 128, 256), and the simplified bare mark at 16, 20 and 24 px |
| `SpaceSharp/Assets/SpaceSharp-256.png`, `docs/icon.png`, `docs/icon-512.png` | The mark as a picture |
| `docs/app-icon-256.png`, `docs/app-icon-512.png` | The mark on its tile |
| `docs/mark-light.svg` | The mark for light backgrounds |
| `docs/mark-mono.svg` | The mark in one color: six faces separated by gaps, one path, `fill="currentColor"` |
| `docs/wordmark.svg`, `docs/wordmark-light.svg` | The mark beside the wordmark, 640 x 120 |
| `docs/button-download.svg`, `docs/button-website.svg`, `docs/button-docs.svg` | The README buttons, 236, 104 and 84 wide by 44 |
| `docs/header.png` | The README header, 2560 x 720 (shown 800 wide) |
| `docs/social-preview.png` | GitHub's social preview, 1280 x 640 |
| `installer/logo.bmp` | The MSI's side picture, 494 x 312: the brand in the left 164 px, the rest white |
| `installer/banner.bmp` | The MSI's top strip, 494 x 59: the mark on Graphite in the rightmost 82 px with the bar on the right, the rest white |
| `.github/branding/ScanFile.svg`, `ScanFile.ico` | The saved-scan document icon (16, 20, 24, 32, 40, 48, 64, 96, 128, 256 px), registered for `.sharpmap` files |
| `SpaceSharp/Assets/Fonts/BricolageGrotesque-ExtraBold.ttf` | The wordmark's typeface as the app bundles it |

The two installer files must be 24-bit BMP with no alpha and no compression; the MSI dialogs read nothing else. Every SVG holds outlines only: no `<text>`, no font names, so it draws the same wherever the typeface is missing.

## Colors

| Use | Color |
|---|---|
| Amber: the bar, "Sharp" | `#F5B82E` |
| Graphite, the page | `#0D1117` |
| Panel, control, stroke | `#161B22`, `#21262D`, `#30363D` |
| Text, quiet text | `#E6EDF3`, `#8B949E` |
| The wordmark on light: "Space", "Sharp" | `#0D1117`, `#8A5A00` |
| The box in a site logo: fill, stroke, text | `#21262D`, `#3D444D`, `#E6EDF3` (light: `#F6F8FA`, `#D1D9E0`, `#0D1117`) |

Amber is the only brand color. The site logos (the mark and wordmark followed by "Docs" or "Palette Editor" in a box) live with their sites, not in this repository; their box is never amber and never a pill, and its corners are 8 px at 120 px height.

## Type

The typeface is Bricolage Grotesque (SIL Open Font License). The wordmark is ExtraBold (800) at optical size 96 with tracking of -0.035 em, "Space" in `#E6EDF3` and "Sharp" in `#F5B82E`, set as one word. The word in a site logo's box is Bold. The two lines are SemiBold and Regular. In the app the typeface sets the name "SpaceSharp" in the About window and nothing else (`Brand.SetWordmarkFont`); the bundled file holds Basic Latin only, so it is never used for translated text.

## The two lines

> See where your disk space went.

> Open source. No telemetry. Nothing leaves your device.

These are the only lines a brand surface carries, in this order and with this wording. No line names an operating system.

## The surface

Every brand surface is drawn the same way: a flat Graphite page (`#0D1117`), one amber bar (`#F5B82E`) along the left edge, the mark, the wordmark, the two lines and the signature map. There are no cards, borders or faceted backgrounds, and the page itself is never a gradient; the only gradients on a surface are the ones inside the mark. The installer banner is the one mirrored surface: its brand block sits at the right edge with the bar on the right, and it carries the mark alone. The block is 82 px wide and no wider, because the dialogs write their heading and description over the strip as far as 82% of its width (412 px of 494); anything drawn left of that covers the text. `installer/brand-msi.ps1` refuses to build an MSI with a banner that is not white in its left 412 px.

## The signature map

One map is used everywhere: 16 boxes on a grid 12 wide and 6 high, stretched to fit the space it is given and never rearranged, with a small gap between the boxes and slightly rounded corners. While Canyon is the app's default palette the hues are Canyon's; the amber box and the three grays stay as they are.

| Box | x | y | w | h | Color | With Canyon |
|---|---|---|---|---|---|---|
| 1 | 0 | 0 | 4.5 | 3.6 | `#F5B82E` | `#F5B82E` |
| 2 | 0 | 3.6 | 4.5 | 2.4 | `#4F7CAC` | `#5E86A8` |
| 3 | 4.5 | 0 | 3 | 2.2 | `#5E9E6E` | `#7A8F5A` |
| 4 | 7.5 | 0 | 2.5 | 2.2 | `#B85C5C` | `#B8553A` |
| 5 | 10 | 0 | 2 | 1.2 | `#8A6BB8` | `#8A5A7E` |
| 6 | 10 | 1.2 | 2 | 1 | `#6F5596` | `#6B6FA8` |
| 7 | 4.5 | 2.2 | 2.2 | 2 | `#3F9C9C` | `#3F8F8A` |
| 8 | 6.7 | 2.2 | 1.8 | 2 | `#327D7D` | `#4F7F6A` |
| 9 | 8.5 | 2.2 | 2.1 | 1.6 | `#C06A8C` | `#B56A7E` |
| 10 | 10.6 | 2.2 | 1.4 | 1.6 | `#3F6389` | `#9A5F45` |
| 11 | 4.5 | 4.2 | 2.5 | 1.8 | `#C77A45` | `#C97B4A` |
| 12 | 7 | 4.2 | 1.5 | 1.8 | `#8FA14A` | `#A8924F` |
| 13 | 8.5 | 3.8 | 1.9 | 2.2 | `#5F74C9` | `#D2A65A` |
| 14 | 10.4 | 3.8 | 1.6 | 1.1 | `#30363D` | `#30363D` |
| 15 | 10.4 | 4.9 | 0.8 | 1.1 | `#30363D` | `#30363D` |
| 16 | 11.2 | 4.9 | 0.8 | 1.1 | `#21262D` | `#21262D` |

## The mark

The mark is a hexagonal ring seen from above at an angle, with a cube standing on the floor of its well. It is nine polygons on a 100 x 100 canvas, in three groups (`Ring`, `Well`, `Cube`), and each polygon is filled with one linear gradient of two colors. The light comes from the upper left: a face starts in its lighter color on the side toward the light and ends in the deeper one.

| Face | From | To | On a light background |
|---|---|---|---|
| Ring, top | `#FFE08A` | `#FBC64C` | `#FBC64C` to `#F0B020` |
| Ring, left | `#FBC546` | `#E5A31C` | `#E9AC2A` to `#D09310` |
| Ring, right | `#D69C2B` | `#AC7614` | `#B7821C` to `#946608` |
| Well, left wall | `#252B32` | `#3A424B` | the same |
| Well, floor | `#2B323A` | `#1A1F25` | the same |
| Well, right wall | `#0F1319` | `#1E242C` | the same |
| Cube, top | `#FFE9A6` | `#FFCE5C` | `#FCCB58` to `#F2B426` |
| Cube, left | `#FCCB4E` | `#EAAA20` | `#EBAE2C` to `#D49712` |
| Cube, right | `#DBA02E` | `#B27C15` | `#BC861E` to `#996A0A` |

The gradients are plain `linearGradient` elements in user space, with no filters, masks or blends, so the file opens and edits in Illustrator as it is.

- Keep clear space of a quarter of the mark's width on every side.
- Use the full drawing down to 32 px. Below that, use the simplified one from the icon's 16, 20 and 24 px frames: the well as one fill (`#161B22`) and the cube 1.2 times larger, with the same gradients on the six amber faces.
- Do not recolor it, and do not flatten it: every face keeps its gradient. On light backgrounds use `mark-light.svg`; where only one color is possible use `mark-mono.svg`.
- Do not outline it, tilt it, or give it a shadow.
- Do not set the name in another typeface.

## The icon set

`icons/` holds the app's own interface icons, one SVG per icon, named as the app asks for it (`Folder.svg`, `ScanFolder.svg`). They are the source: `tools/make-facet-icons.py` writes them into the app.

- A 24 x 24 artboard, plain paths only: no groups, masks, gradients or effects.
- Three colors and nothing else: `#E6EDF3` for the main lines, `#8B949E` for supporting parts, `#F5B82E` for the one amber detail. The app swaps them for the theme's colors, and draws the amber in the main tone on a disabled control and on an amber surface.
- A path is filled, or stroked 2 units wide. Line ends and joins are read from the file as they are set.
- Draw order is back to front as the paths stand in the file.
