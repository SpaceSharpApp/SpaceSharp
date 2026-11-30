<p align="center"><img src="images/settings-accessibility.png" width="900" alt="Settings, Accessibility"></p>

SpaceSharp has a page of settings for people who need larger text, a clearer font, more contrast, less motion, or colors they can tell apart. It is under **Settings** (Ctrl+,) › **Accessibility**. Everything on it takes effect at once in every open window and is remembered. This page says what each setting does, what else in the app helps, and what does not work yet.

## The settings

| Setting | What it does | Default |
|---|---|---|
| Text size | Draws the whole interface at 100%, 110%, 125% or 150%, text, icons and controls together. | 100% |
| Reading font | Sets the interface and the map's labels in Atkinson Hyperlegible. | Default (Inter) |
| Reduce motion | Leaves out the zoom between folders and the flash that marks an item on the map. | Off |
| Stronger contrast | Brightens the dim text and the lines between rows. | Off |
| Color vision | Adjusts every palette for red-weak, green-weak or blue-weak vision. | Off |
| Outlined labels | A thin contrasting outline around every label on the map. | Off |

## Larger text

SpaceSharp already follows the display scaling you have set in Windows. **Text size** multiplies that. At 150% everything in a window is half again as large, the map and its labels included, so nothing ends up small beside something large.

Dialogs such as Settings, Inspect and About grow with their content, up to the size of your screen, and scroll past that. The main window keeps the size you gave it. Its content has less room at a larger text size, so the toolbar hides its button names sooner; make the window wider to get them back.

If only the map's labels are too small, leave Text size alone and use Settings › Treemap › Text and title bars › **Label size**, which has five steps from Smallest to Larger.

## A font made to be read

**Reading font** swaps the app's font for Atkinson Hyperlegible, a typeface the Braille Institute made for people with low vision. Its letters are drawn to be hard to mistake for each other: a capital I, a lowercase l and the number 1 all look different, and so do O and 0.

It applies to every window, to menus and tooltips, and to the labels on the map. While it is chosen it takes the place of the map's own Font setting. The font ships inside the app, so there is nothing to install.

## More contrast

The dark and light looks already keep a strong contrast between text and background. Two things are quiet on purpose: secondary text, such as the hint under a setting's name, and the thin lines between rows and around cards. **Stronger contrast** brings both closer to the full text color. It works on every look in Settings › Appearance.

On the map, **Outlined labels** puts a contrasting outline around each label, so a name stays readable on any box color. The label color itself is already picked per box, dark on light boxes and light on dark ones.

## Less motion

Two things move on the map: the zoom when you go into or out of a folder, and a short flash that marks an item when another view sends you to it. **Reduce motion** leaves both out. You still arrive in the same place, and the item is still selected and framed.

Nothing else in the app moves on its own, apart from the progress sweep while a scan runs.

## Colors you can tell apart

<p align="center"><img src="images/color-vision.png" width="900" alt="The map with the Color vision adjustment on"></p>

**Color vision** has three choices beside Off, one for each common kind of color vision deficiency:

| Choice | For |
|---|---|
| Red-weak | Protanopia and protanomaly |
| Green-weak | Deuteranopia and deuteranomaly, the most common kind |
| Blue-weak | Tritanopia and tritanomaly |

It adjusts whichever palette you use, the 24 built-in ones and any you made yourself. Each palette is treated as a whole: the colors that your kind of vision runs together are moved apart, mostly by making one lighter and another darker. The closest pair in a palette never ends up closer than it was, and the palette keeps its character. A warm palette stays warm.

The adjustment reaches everywhere the palette is drawn: the map, the legend, Insights, Statistics, the bars in the Tree view and Inspect.

Earlier versions had two fixed Color-blind safe palettes. They are gone, since every palette can now be adjusted. If one of them was your palette, SpaceSharp went back to the theme's default palette and turned Color vision on for green-weak vision. Change it here if another choice suits you better.

Color is never the only way the app tells you something. Every box has its name and size written on it, the legend names each file type, and a change since the last scan is said in words as well as shown in color.

## Without the mouse, and without the map

Most of the app works from the keyboard; [Keyboard shortcuts](Keyboard-Shortcuts) has the full list. Tab moves through buttons and rows, and the one with focus has an accent outline.

The map itself is a picture, and a screen reader cannot read the boxes in it. Four other views show the same scan as ordinary text and tables:

- [Tree](Tree) is the scan as a table of folders. Up and Down move between rows, Right opens a folder, Left closes it, and Enter goes to the item.
- [Insights](Insights) lists what is on the drive and what is safe to clear.
- [Statistics](Statistics) is the scan as a report.
- [Changes](Changes) compares the scan with the one before it.

[Inspect](Inspect) (Ctrl+I) says everything known about the selected item in text.

## Languages and right to left

The interface comes in eighteen languages; see [Languages](Languages). In Arabic every window mirrors: panels swap sides and text aligns to the right. The map and the charts keep their shape.

## What does not work yet

- **The map is not readable by screen readers**, and the arrow keys do not move between its boxes. The views above carry the same information.
- **Some icon-only buttons have no spoken name.** A screen reader may say only "button" for them. Buttons with a text label are read normally.
- **Menus, dropdown lists and tooltips do not follow Text size.** They take the reading font but stay at their normal size.
- **The reading font covers Latin letters only.** In Arabic, Chinese, Japanese, Korean, Russian and Ukrainian the text stays in the system's font.
- **Numbers inside the donut charts and the minimap's labels** stay in the default font.
- **Windows' own settings are not read.** The app follows display scaling, but not the Windows high-contrast themes, the Windows text size slider or the "Show animations" switch. Use the settings on this page for those.
- **The palette creator shows your colors as you picked them**, not as adjusted, and its warning about colors that are too alike judges them with typical color vision.

If one of these stands in your way, say so through [Suggest a correction](Suggest-a-Correction) or the bug report in About. It helps decide what is done first.
