# Changelog

What changed in each SpaceSharp release from 2.9 on, newest first. Releases 2.0.0 through 2.8.0 are in [CHANGELOG-ARCHIVE.md](CHANGELOG-ARCHIVE.md); the 1.x releases are on the [releases page](https://github.com/SpaceSharpApp/SpaceSharp/releases). A section marked unreleased is what the next version will say; the marker comes off when it ships, since the release script and the in-app What's new read the `## version` heading.

## 3.0.0

### Basket

There is a basket in the toolbar now, for collecting what you mean to delete before anything is deleted. Select files or folders on the map and drag them onto the basket: a small card follows the pointer with the count and the size, the basket lights up as the place to drop, and the card says "Release to add" once you are over it. Right-click has **Add to basket** too. The number beside the basket icon is how many items are in it. On the map, what is in the basket is grayed out and carries a small basket mark, so you can see at a glance what you have already picked.

Click the basket and a popup opens under it. The items are listed on the left with their folders and sizes, and a button on each row takes it out again. Click a row and the right side shows that item: the full path, its size, its share of the scan, and the same facts the map's hover card gives (what a folder holds, a file's type, when it last changed, how it changed since the last scan), with **Show on map** and **Inspect** underneath. The header keeps the total that would be freed.

Nothing happens to the files until you press one of the two buttons at the bottom. **Move to Recycle Bin** is the main one; **Delete permanently** is beside it in red. Both go through the same question, progress and Stop as the map's own deletes, including the warning for items in program folders, and what could not be deleted stays in the basket. **Empty the basket** only clears the list. A folder in the basket stands for everything in it, so adding a folder replaces any of its contents already there, and the basket empties when the scan is closed or replaced.

On a zoomed-in map a drag used to pan and still does, with one exception: a drag that starts on an item that is already selected carries the selection. Dragging from anywhere else, or with the middle button, pans as before.

The basket's popup is narrow while the basket is empty, where it used to open at the full width of a list and its details for one sentence, and its top corners are rounded like the rest of it. On the map, an item in the basket no longer has a white basket drawn over its icon and name. Its box is grayed and finely hatched, and an amber tag with the basket sits in its top corner, clear of the label.

### System files

SpaceSharp now refuses to delete what the operating system needs, everywhere: the basket, the right-click deletes, the duplicates window, the empty folder list and Insights. On Windows that is the Windows folder, the page, hibernation and boot files in a drive's root, System Volume Information, the Recycle Bin's own folder, Recovery and the boot folders, the Store apps' program folder, and the registry files in each user profile. The folders that hold everything else are protected as folders but not their contents: Program Files, ProgramData, Users, each profile, AppData, and Desktop, Documents, Downloads, Pictures, Music and Videos themselves. A folder that contains something protected is protected too. What Insights offers to clear on purpose, such as the temporary files and the update downloads inside the Windows folder, still clears.

A protected item cannot go in the basket: the card that follows the pointer says the system needs it, and anything left out of a mixed selection is named in the status bar and in the basket. If a protected path reaches a delete some other way, it is skipped and reported, and the rest goes ahead. The rules for Linux and macOS are in place for those versions.

### Map

The card that follows the pointer over the map is redesigned. The name and the size used to share a line with whatever gap the name left, above two rows of facts strung together with dots. Now the size is pinned to the right edge, a long name wraps to a second line instead of being cut, and the share is a bar you can read at a glance with "21% of C:\" beside it. Each fact has its own line and icon: how many files a folder holds and which type takes the most room, a file's type next to that type's color on the map and a note when it is the largest file in its folder, when it last changed, and how it changed since the last scan. That last line now says "Grew 1.2 GB since the last scan" in words, and says "Unchanged" too, so a missing line no longer has to be guessed at. The foot of the card says what a double-click does here, and offers Ctrl+I for Inspect when the item is selected or the right-click menu when it is not. Lines wrap inside the card, so nothing in it is shortened with an ellipsis except a name longer than two lines.

Labels in the map's boxes are no longer cut off. A file name too wide for its box used to end in three dots, and so did the size and the date under it, which left narrow boxes full of fragments like "10.86 …". Now a name goes over up to three lines, breaking where a word, an extension or a capital starts, and the size and the date are each shown whole or left out. Only a name too long even for its lines is shortened, from the middle so the extension stays, and a box too narrow to say anything of the name shows none; the hover card has it.

The **Everything (no grouping)** density is gone. On a folder with tens of thousands of children it drew a field of dots that told nothing and slowed the map down. **Maximum** is the densest setting now, and a saved setting of Everything goes back to the density used before it, or to Maximum.

### Saved scans

Saved scans are now `.sharpmap` files; the old `.sscan` name is retired. Nothing inside the file changed, so every scan you have still opens: the automatic saves in the scans folder are renamed the first time this version starts, and a `.sscan` you saved somewhere yourself opens from the dialog, by double-click and on the command line as before. New files are written as `.sharpmap` only. One thing to know if you go back to 2.11: it looks for `.sscan`, so it will not list the renamed automatic saves until they are renamed back.

### Identity

SpaceSharp looks like one thing everywhere now. The README header, the social preview and the two pictures in the installer are drawn the same way: a flat Graphite page, one amber bar along the edge, the mark, the wordmark, two lines and one map. The two lines are "See where your disk space went." and "Open source. No telemetry. Nothing leaves your device.", and no line names an operating system any more. The map is the same sixteen boxes wherever it appears, stretched to fit and never rearranged, in the colors of Canyon, the new default palette, with the amber box kept. The cards, borders and faceted backgrounds of the earlier pictures are gone.

The wordmark is set in Bricolage Grotesque ExtraBold and every SVG now holds outlines instead of text, so the name and the README buttons look right on GitHub, where the font was never installed and the text fell back to whatever the browser had. There are new files for places the old ones did not fit: the mark and the wordmark for light backgrounds, and the mark in a single color.

In the app, the name in the About window is set in the same typeface, bundled as one small font file. It follows the reading font when one is chosen under Settings › Accessibility. The app icon's three smallest sizes, the ones a title bar and the small taskbar use, are redrawn: the well is one dark shape and the cube is a little larger, so it still reads as a cube at 16 pixels. The larger sizes are untouched.

Saved scans have an icon of their own, the mark on a dark page with a folded corner. On Windows SpaceSharp registers it for `.sharpmap` files (and for `.sscan` from earlier versions) when it starts, for the current user only, so the files are recognizable in Explorer and open in SpaceSharp on a double-click.

### Switching between scans

You can now go from one scanned drive to another without scanning again and without a detour over the start screen. While a scan is open, the side panel lists your scans where it used to list the drives: the one on screen first, marked with the accent and a check, then the others with their usage bar, free space and when they were scanned, folders included. A click on one opens it at once from its saved file. Drives that have never been scanned sit under their own heading and say "Scan now", so opening a saved scan and starting a new one can no longer be mixed up, and a small button on each row scans that place again and shows what changed. On the start screen the panel is the drive list it always was. While a scan is running the panel steps aside, since nothing in it can be used until the scan is done, and comes back with the map.

### Tabs

Several scans can now be open at once, like pages in a browser. With a scan on screen, a click on another saved scan in the side panel opens it in a new tab, and the scan you were looking at stays open; scanning another drive from the panel gets a tab of its own too. A strip of tabs sits under the toolbar from the first scan on, so the plus for a new tab is there even with one scan open; only the start screen with nothing open is without it. The tabs share their row with what used to be a row of its own under them: the size and file count of the folder on screen, Snapshot and Filter are at the end of the tab row, and the path has moved to the start of the status bar, where each step is still a button. A path more than four steps deep shows its first step and its last three. While a scan runs in a new tab, that tab carries the name of the drive or folder being scanned from the first moment, where it said "New tab" until the scan was done, and it stays lit while the other tabs wait. A drive that is already open in a tab says "Open in a tab" in the Drives list of a new tab, and a click on it goes to that tab instead of scanning the drive a second time. The tabs are buttons like the toolbar's own, each with the drive's cube, its name and a close button, and the tab on screen is yellow like the picked view. Ctrl+Tab and Ctrl+Shift+Tab move between them, Ctrl+W closes the one on screen, and the plus at the end of the strip opens a new tab on the start screen.

Each tab keeps its own place: the folder you had zoomed to, the filter, a comparison with an earlier scan, the view, and its basket. A scan that is already open in another tab says so in the side panel, and a click takes you there. Since every open scan holds its whole tree in memory, eight tabs is the most at a time.

### Scanning

A scan that reads the file table has no map to draw until the whole table is in, which used to leave the window empty for those seconds. The map's place now shows the outline of a map that is not there yet: plain gray boxes that fade in, slide, grow and shrink against each other, split in two, and now and then fade out, until the real map arrives. They move in calm beats, sideways in one and up or down in the next, never both at once. They are silhouettes on purpose, without the palette's colors, so they are never taken for a picture of your drive. They stand still when Reduce motion is on, and "Moving boxes during a file-table scan" in Settings turns them off for a still background of faint dots.

The scanning card can be dropped in the middle of the map as well as in a corner. While you drag it, a quiet outline of the card, named Center, marks the middle of the map; bring the card into the middle third of the map and the outline lights up, and letting go there puts the card dead center, as the Center choice in Settings always did.

### Visual Studio Code

SpaceSharp now comes with an extension for Visual Studio Code. Install it with one click from Settings › General; nothing is downloaded, since the extension is inside the app. A saved scan clicked in VS Code opens right there as a table: the folders and files of the scan, largest first, with sizes, shares and dates, and folders that open on a click. It also adds "Scan in SpaceSharp" to a folder's menu in VS Code's Explorer and a command that scans the folder you have open. The extension sends nothing anywhere: it reads the scan file you open, and it starts SpaceSharp with the path you picked.

### Filter

The filter drawer is tighter. The file-type tiles are one line each and all the same height, with small, even gaps; before, one type name that wrapped onto two lines made every row as tall as it and left wide gaps between the others. The drawer is a little wider so every English name fits beside its size; in a language where a name still does not fit half the width, the tiles go one to a row, all the same size, so nothing wraps and nothing is cut. The spacing around the scales, the Show tiles and the quick filters is evened out to match.

### Drives

The small partitions the system keeps for itself, such as System Reserved, EFI and Recovery, are no longer offered for scanning when they happen to have a drive letter. They hold boot and recovery files that are not yours to clean up, and a 50 MB entry between the real drives was only in the way. A drive counts as one of these when it is an internal disk under 1 GB, or under 4 GB with one of the labels Windows and PC makers use for them; removable and network drives are always listed.

### Palettes

Palettes are listed alphabetically everywhere: in the picker's Dark, Light and Custom tabs, in Settings, and in the editor's Start from menu. Settings and Start from still put the palettes made for the current theme first, then the others, each group by name.

The Monochrome palette is replaced by **Canyon**: red rock and clay against sage, turquoise and sky. A map in twelve grays could not tell folders apart, which is the one thing a palette is for.

The default palettes are new: **Canyon** on the dark theme and **Earth** on the light one, in place of Graphite and Pastel, which are still in the picker. If you never picked a palette, the map changes color with this update; a palette you chose yourself stays. A settings file that had Monochrome chosen gets the new default.

### Settings

The sliders where one percent more or less cannot be seen now move in steps of 5: Dim behind windows on the Appearance page, and every shading slider on the Treemap page (Strength, Depth, Softness, Spread, Fade inside folders and Tone). They land on 45 or 50 where they used to stop at 47 or 54, and the arrow keys move them by the same step. A value you set before stays as it is until you move its slider. The first-run shading follows the steps: Sheen is now strength 45 and spread 80, with Fade inside folders at 70 and Tone at 50, a point or two from where they were. Your own settings are not touched.

### Achievements

A click on the toast that announces an achievement now opens the Achievements window, where the new one is at the top of the journal. Before, a click only made the toast go away.

The Still out there panel in that window is no longer a plain grid of names. The locked achievements are drawn as a small map, like a drive: a frame for each kind of achievement and a box for each one, larger the more it asks for, with the map's sheen on it. A box brightens under the pointer, and a click turns it amber and shows its hint and its kind under the map. The window is a little wider to give the map room.

### Toolbar

Color by and Palette in the toolbar no longer look like two more buttons. At rest they show only the current choice and a chevron; a soft fill, with no outline, shows under the pointer and while the list is open. In the palette picker a long description is no longer cut off with dots: it wraps to a second line and the row grows to hold it.

### Languages

Settings › General › Language listed languages SpaceSharp has no translation for. On a PC set to a regional variety, Norwegian bokmål (Norway) or German (Austria) for instance, that variety showed up as a second entry beside the real translation, and on a PC set to a language there is no file for, Finnish for one, that language was offered and gave English. Looking a string up under such a culture was enough to add it to the list. The list now holds only the languages that have a translation of their own.

### Tests

Every test was read through against the code it is meant to hold. Those that could not fail, checked less than their name said or checked several rules at once were rewritten: one rule per test, exact expected values worked out by hand, and both sides of every limit. The check that every string the code asks for exists now reads the Core project as well as the app, and covers the keys that are put together at run time from a table that fails when a new prefix appears. TESTS.md at the top of the repository says in a sentence what each test holds, and a test fails when a test has no line there or a line names a test that is gone.

The pretend PC behind `--mock`, which the screenshots are made on, has a map of its own for each of its five drives and for one scanned folder, so tabs and the scan switcher can be shown with different drives side by side. There are new screenshot scenes for tabs, the basket and the hover card.

## 2.11.1

2.11.0 was out for a few hours before a layout bug turned up in the new Inspect window, where the labels in its cards were cut short on a window of ordinary width. It was withdrawn, and 2.11.1 takes its place with everything below and that fix. If you installed 2.11.0, the app offers this update on its own.

### Supporter edition

New in this release: the Supporter edition. SpaceSharp is free and complete, and stays that way. If you want to say thanks, a supporter key is a one-time contribution of your choosing: it puts "Supporter edition" under the version in About, switches on the supporter card in its own window, and, if you ask for it, adds your name to the Credits window. It unlocks no feature, because there is none held back.

About › Supporter edition is where a key is pasted. The window opens on a supporter card that is a dashed outline until a key fills it in; the card shows the month the key dates from and never your name, so it is safe on a shared screen. The key is a short signed note with the name you chose, the order and the date, and it is checked on your PC against a public key built into the app, so entering it sends nothing anywhere and it works offline and forever. Line breaks an email put into the key do not matter. Remove the key from this PC takes it out of the settings again; Reset to defaults leaves it alone.

### Tree view

There is a new view beside Map: Tree. It lists the scan as a table of folders that open in place, the way TreeSize and Explorer's folder pane do, for when you want to walk down a drive folder by folder and read exact figures next to each other. Each line has the name, a bar and a percentage for its share of the folder it is in, the size, how many files and folders are inside, and when it last changed. This was the first feature request on GitHub (#11).

Click a folder's arrow to open it. Open first level opens the folders directly under the scan, and Close all folds it back. Files and folders or Folders only chooses whether files are listed, any column header sorts, and a double-click or Show on map takes a line to the map. For a file, here and everywhere else a file is shown on the map (Changes, Insights, Statistics), the map now zooms in on the file itself and flashes it, where it used to stop at the file's folder. B now cycles Map, Tree, Insights, Statistics and Changes, and the tree is remembered as your view the way Insights is.

The other way works too: the map's right-click menu has Show in Tree view, which switches to the tree with the folders above the item opened and its line selected.

### Inspect

The Inspect window is rebuilt. The card of sentences is gone: its numbers are now a row of tiles (files, the share of the parent folder with its rank, the share of the scan, and when it last changed), each with a small bar, and the one remark worth a sentence, that a single item holds most of the folder, is a highlighted line with Inspect it beside it. Where the space is opens on one bar divided among the largest items, and its table sorts by a click on a column heading. By type, By age and Largest files sit side by side under it, so the window is about a third shorter than it was.

The window no longer has to close to look further. A click on a row, on one of the largest files, on a crumb in the path or on Inspect it fills the window again for that item, and the crumbs lead back up. The footer has Show on map and Show in Tree view next to Show in Explorer and Copy details, and the name has a button that copies the path.

One file gets a layout of its own, in two panes like About: the icon, the size and the kind at the left, and at the right the path and name over a row each for its share of its folder, its share of the scan and when it was modified.

The three cards are the same height and their labels read in full: the number columns are as wide as their widest figure and no wider, and the file counts step aside when a card is too narrow to show them beside every name. A long file name under Largest files is shortened in the middle, so its start and its extension both stay readable. In the bar over Where the space is, a part too narrow for its whole name and share shows none; the table under it and the tooltip still say what it is.

By type now lists the kinds strictly by size. Other used to be kept last whatever its size, which in a folder of files the app has no kind for put the largest slice behind "n more".

### Accessibility

Settings has a new Accessibility page. Text size draws the whole interface at 110%, 125% or 150%, text and controls together; dialogs grow with their content and the main window keeps the size you gave it. Reading font sets the interface and the map's labels in Atkinson Hyperlegible, which is made for low vision. Reduce motion leaves out the zoom between folders and the flash on a selected item. Stronger contrast brightens the dim text and the lines between rows on every look. Outlined labels, from the Treemap page, is here as well.

Color vision adjusts every palette for red-weak, green-weak or blue-weak vision, your own palettes included. Each palette is taken as a whole: the colors that kind of vision runs together are moved apart, mostly by making one lighter and another darker, and the closest pair is never left closer than it was, so a palette keeps its character. The palette creator still shows and saves the colors as you picked them.

With every palette adjustable, the two Color-blind safe palettes are no longer needed and are gone. Marina (sea blues, rust and rope) takes the place on the dark side and Orchard (blossom, leaf and ripe fruit) on the light. If one of the old two was your palette, the theme goes back to its default palette and Color vision is turned on for green-weak vision, the most common kind; change it under Settings › Accessibility.

What it does not reach yet: menus, dropdown lists and tooltips stay at their normal size, and the reading font covers Latin letters only, so other scripts fall back to the system's font. ACCESSIBILITY.md says this too.

### Dragging the scanning card

The four dashed boxes that showed where the scanning card could be dropped are gone. While you drag the card, the map now divides into four quarters, and the whole quarter is the target: the one the pointer is in is tinted, and an outline in its corner, with the corner's name, shows where the card will sit. There is no small box to aim at any more, and letting go anywhere over the map places the card.

### Toolbar

Color by and Palette color the map, so the toolbar now shows them on the Map view only. On Tree, Insights, Statistics and Changes they step aside, which also leaves the view buttons room to keep their names on a narrow window.

### Under the hood

The app is on Avalonia 12.2.0. The screenshot tools pose every scene with the Accessibility settings at their defaults and without a supporter key, so the pictures do not depend on whose PC rendered them; they have four new scenes (Inspect for one file, the Accessibility page, the map with Color vision on, the Supporter window) and the README tool renders the Tree view. The views' code is easier to find: each view has a folder under `SpaceSharp/Views`, and the five large files are split into smaller ones by what they do. Nothing in them changed.

### Fixes

A condition typed into the filter's name box goes away again when you delete it from the text. Typing `videos over 1GB` and then changing it to `over 500mb` kept Video picked, so only videos over 500 MB showed. Now the text takes back what its earlier wording set (a type, a size, an age, files or folders only), and leaves alone what you set on the tiles and scales yourself.

## 2.10.0

### Scanning

The scanning card can be dragged. Take it by any part that is not the Stop button and a dashed outline on a near-solid plate appears in each corner of the map, so it reads over any map colors; the one the card is over lights up in the accent color. Let go there and the card stays in that corner, for this scan and the next ones, the same as choosing it under Settings › Behavior › While scanning. Let go anywhere else and it returns to where it was. A card still held when the scan finishes goes away with the scan and keeps its old corner.

The "No live drawing for this scan" note moved from a banner across the top of the map into the scanning card, under the figures. It no longer covers the map or sits under the marks that show while the card is dragged.

The "Opening the scan…" card looks the part. The screen behind it dims and cannot be clicked while the scan is read, where the card used to float over the list with rows showing through around it, and the card says which scan it is opening: the drive or folder, its size and when it was scanned. On the start screen, the line under the last scan wraps where it was cut short with dots.

### Saved scans and the start screen

A saved scan can be deleted from the start screen. Each one has a bin button, and a right-click menu with Open the map and Delete this saved scan. The question says which drive or folder, when the scan was made, what it takes on disk and whether the earlier scan kept for comparing goes with it. The files are deleted for good; nothing on the drive itself is touched. Settings › Behavior still has Delete all saved scans.

Settings › Behavior › While scanning is tidier. Keep saved scans for is a dropdown like the row above it instead of a slider with its value floating over it, and Delete all saved scans has its own row, Saved scans, which says how many scans are kept and what they take on disk. The button is off when there are none.

### The side panel

The drive tiles in the side panel are the SpaceSharp cube now, in the color of the drive's kind, and the small cube inside grows with how full the drive is, a hint beside the bar, which stays as the exact reading. From 85% used both turn orange and from 92% red, and the free figure turns with them. Optical drives are teal where they were orange, so orange and red only ever mean a drive is nearly full. The start screen draws the same tile beside the last scan and the earlier ones, where it had rings. The drive letter moved in front of the label.

In the side panel, the scroll bar of the drive list and of the largest items no longer covers the right end of the rows: the rows move in by the bar's width while there is something to scroll. The used and free figures under each drive are a size smaller so both fit, and the used figure wraps in a very narrow panel where it used to be cut short. The panel starts a little wider, 360 where it was 300, and can no longer be dragged narrower than 340, where the drive rows used to be squeezed until words broke in the middle. Before a scan the drive list takes the whole panel, as it was meant to; it was held to the height saved for it and scrolled although the space under it was empty.

### The minimap

The minimap can show more than the top folders. Settings › Behavior › Minimap levels picks 1, 2 or 3 levels: at 2 and 3 the folders inside each top folder are drawn inside it, as on the map. The setting says what it costs: more levels make the blocks smaller and the minimap harder to read. 1 level stays the default. Names in the minimap, under it, turns the folder names on the blocks off for a picture of blocks alone.

### Export, Duplicates and Empty folders

The Export window is laid out again. The format, the columns, the row limit and the row options are one strip across the top, where they used to fill a scrolling column on the left: the format is a three-part control, the columns sit behind a button that says how many are picked, and the switches are check boxes. Under the strip the preview is a real table, with a header that stays in place, numbers lined up on the right and sideways scrolling for wide tables, where it used to be the raw text of the file. The suggested file name no longer contains characters a file name cannot hold, so exporting from the top of a drive suggests "C 2026-11-16" and not "C: 2026-11-16". Picking "Everything under" a whole drive no longer freezes the window: the rows are collected and the file size is counted in the background, and the table shows the first 100 rows however many there are.

The Duplicates window is laid out again, in two sides. The sets are a list on the left, each with its name, its copies and what it would free; the picked set's copies are on the right, each with its folder written out in full where it used to be cut short, its age, an Open folder link and whether it stays or goes. Three figures beside the heading give the sets, the extra copies and what could go. "Filter the list" narrows the list to a file name or a folder, and "Hide program folders" leaves out the sets you can rarely act on. A copy in a program folder is named quietly now; the red is kept for the warning that appears once you tick one. Each set has its own "Keep the newest" and "Keep the oldest", and the two links for every set now act on the listed sets only.

The Empty folders window is laid out again. The folders are grouped under the folder they sit in, so the long path is written once, in full, and the names under it, where every row used to repeat a path cut in the middle. A group's tick ticks or clears the whole group. Figures beside the heading give the folders listed, the ones nested inside them and the ones left out in program folders, where one run-on line said all three. "Filter the list" narrows the list to part of a path, the note that the delete is direct sits above the buttons with a warning mark, and a right-click on a heading or a row opens the folder or shows it in Explorer. "Select all" now ticks only the folders that are listed.

Turning off Hide unsafe empty folders now asks first, twice. The first question says which folders will be listed and that deleting them has broken apps; the second says the delete skips the Recycle Bin and that Select all ticks every one of them. Answer no to either and the switch goes back on.

### Fixes

Colors that the app picks in code now follow the theme. Several places asked for a theme color in a way that never found it and drew a stand-in instead: grey for dim text and lines, a fixed orange or green for the accent, white for the labels on the filter's size and age scales. In the dark theme the stand-ins were close enough to pass. In the light theme the scale labels were white on a light background, and the accent in Insights, Statistics, Changes and the palette editor did not match the rest of the window. All of them now use the theme's own colors.

The filter stays with the map. Its drawer or rail used to remain open over Insights, Statistics and Changes, where it covered part of the page. It now puts itself away when you leave the map and comes back when you return, with the filter still applied. Pressing Filter or Ctrl+F from another view takes you to the map and opens it.

Amber text is readable in the light theme. A picked tile in the filter, the active half of a segmented switch, a hovered text link and the scan percentage were amber on a pale background; they now use the darker amber that links already use there. "No filter: everything is shown" is a plain dim remark instead of bold accent text.

Before the first scan, Insights could be picked on the start screen although it had nothing to show. Until a map is loaded, the map is now the only view that can be picked, it is the one marked, and B and the view shortcuts stay on it.

A text box that has the focus keeps its fill and takes an amber edge. It used to turn black with a blue edge, in every window that has one.

On the start screen, an earlier scan of a drive that is not plugged in says "Not connected" beside its file count. It used to say "Folder", which it is not.

A picked end of a two- or three-part switch (Space and Count in Statistics, the format in Export, the palette editor's switch) no longer pokes its amber fill out past the rounded corner.

In the Achievements window, every name under "Still out there" is on one line. The panel is now as wide as its longest name needs, in any language, where a long name such as "The Long Way Round" used to break in two.

The icon in the title bar is the SpaceSharp mark again. At title bar size it was a simplified drawing that read as an amber square with a dark hexagon in it. The small sizes now show the real mark, the hexagon with the cube in its hollow, drawn to fill the space; the 32 px size gained the cube it was missing.

### Under the hood

A tidy-up of the code with no change in behavior beyond the one noted below.

The rule for which errors count as "the file system said no" was written out at some sixty catch sites in a dozen variations; it now has one name, `IsFileSystemFailure`, with `IsLaunchFailure` beside it for a program or link Windows could not open, and each catch says only what it adds. Theme brushes are read through one helper, `ThemeBrush`, so the lookup cannot be done the wrong way again. The repository address is defined once in `AppInfo` instead of in five files.

Text sizes in the windows built in code are named. The 277 hand-typed sizes are now twelve names in `FontSizes`, with the same values as before, so the scale can be seen and retuned in one place. The shadow under floating cards and the green of the Free tile are defined once in `Chrome`. The five Save dialogs go through one helper.

Settings save themselves. The app writes the settings file every few seconds when something changed and again at exit, so a change no longer depends on its call site remembering to save; 26 scattered save calls are gone, and the two restarts save explicitly because the new instance reads the file as it starts.

Tasks that nobody waits for report their failures at once. They used to keep an exception until the garbage collector found the task, which could be minutes later; they now go through `Detach`, which sends it to the crash report straight away. This is the one change you may notice: a background failure that was silent for a while now shows the crash dialog immediately.

Four of the longest methods are split by step. The keyboard handler is a table of shortcuts, one line each. The right-click menu is built by a method per part. A scan is started, shown and torn down by named steps. The statistics pass keeps its totals in a small class of its own instead of in a dozen local arrays.

The views have left the main window. Insights, Statistics and Changes are each a control of their own, and the filter's rail and drawer are a class of their own. Each knows the window only through a small interface naming what it needs: the scan, the comparison, and the few things only the window can do, such as showing something on the map or deleting. The main window went from about 11,500 lines to about 6,650, and what is left is the window itself: scanning, saved scans, the right-click menu, the drives panel and moving between views.

What the Statistics view decided on its own moved into Core with tests: the size class labels and units, the filter for each age band, signed sizes and counts, and the rows of the extension export. The small parts the views share, such as swatches, bars and clickable rows, are in one place.

The test workflow now builds with warnings as errors, so a style or analyzer warning cannot land on main. The coding standards name each of these rules under "Fix the class, not the case".

## 2.9.0

### Statistics and Insights

SpaceSharp has a new view, Statistics, that shows the scan as a report. It lays out the files by size class, kind and age, lists the largest files and folders, and ranks the biggest extensions, with an export of all of them. Every figure opens the map filtered to what it counts, and when you have compared two scans every figure carries its change. A picker at the top narrows the whole page to one folder.

Insights and Statistics no longer say the same things twice. Statistics is what is on the drive; Insights is what you can do about it. The Insights tiles now add up what could be freed, from what is safe to clear to duplicates and files that can be rebuilt, and its rows come in the order of how much they usually give back. The lists of largest files, types and ages moved to Statistics, where they belong.

### Finding your way

Zoom in and a minimap appears in a corner of the map. It shows the scan's biggest folders as labeled blocks with a box where you are; click to jump there, drag to move the view, right-click to hide it. If you would rather have nothing over the map, Settings › Behavior › Minimap swaps it for two thin markers along the edges, moves it to another corner, or turns it off.

The window title now names the folder on the map and follows you as you move. Saving the map as a picture has moved to the path row beside Filter, as a camera with the word Snapshot, next to the map it captures.

### Shading

Cushion shading is gone, and five looks take its place. Edges puts a lit rim on every box, Pillow makes files bright in the middle and darker toward the edges, Sheen lets light fall from the top of each file, Layers lifts files off their folder with a small shadow, and Side light lays one even slope across each file. You pick one in Settings › Treemap › Shading, and each look has two or three settings of its own that it keeps when you try another.

A fresh install starts with a light Sheen. If you are upgrading, the map keeps what it had: a flat map stays flat, and a map with cushion shading comes up in Side light, the look nearest to it.

### Scanning

The live map now starts out close to the finished one. It goes by the last scan of the same drive, so folders are drawn near their final size from the first moment and fill in as they are read, instead of trading places every time one outgrows another. It is redrawn in one step, with icons and labels as the finished map has them, and nothing shifts when the scan ends. Zooming and panning are lighter as well.

Scan again and compare now repeats the saved scan. On the start page it scans the drive the way that scan was made: by the file table or folder by folder, with hidden files, hard links and exclusions as they were then, whatever Settings say today. Two scans made differently cannot be compared, so this is what makes the comparison dependable. When the scan is done it opens Changes.

A few smaller things make scanning calmer. Opening a saved scan shows an "Opening the scan…" card where the window used to look frozen. The scanning card stays in the corner you choose under Settings › Behavior › While scanning, its clock counts in tenths of a second, and Stop takes you back to the start page. The notice about protected folders floats over the map with a close button, so the map no longer jumps when a scan finishes.

### Duplicates

The duplicate finder is easier to reach and much faster. Ctrl+D opens it from anywhere, a click on the Duplicates tile in Insights does the same, and Find duplicates in this folder on a folder's right-click menu searches that folder alone. The search itself reads far less: files of the same size are told apart by samples from their start, middle and end, and big files are compared side by side and dropped the moment they differ, so only true copies are read to the end.

### Palettes

The palette editor is rebuilt around decisions instead of hex fields. You set a hue, saturation and lightness for the whole palette, pick one of five schemes from sample cards, and a readability check tells you when a label is hard to read and fixes it on request. Random and From a picture give you a starting point, the preview is live and clickable, and single colors are still there under Advanced. The same generator also runs in a browser at [palette.spacesharp.app](https://palette.spacesharp.app/), with nothing to install.

### The map

Labels in the Modern style grow with their box. A file that fills the window is no longer named in small print. Title bars keep the folder name at the left and the size and file count at the right, which stops a long name from pushing the facts off the bar. Uniform is the default layout for a fresh install; if you chose Physical, it stays. Right-clicking free space gives a short menu with only what applies, and says how much is free.

### Windows

Achievements is a journal now. What you unlocked runs down a dated line, newest first, beside a panel of the ones still out there, and a click on a locked one shows its hint. What's new reads as a page instead of one block of text. About is tidier, with rows that light up, an arrow on the ones that open the browser and the number of crash logs at a glance. The Shortcuts list lines up, and F1 is listed as what it does: About SpaceSharp.

There are smaller touches too. The text on the amber buttons is centered, scrollbars are a bare thumb with no track, the theme button shows what a click gives you, and the Explorer entry "Scan with SpaceSharp" shows the app icon. This release is built on .NET 10.0.15; the installers and the portable exe carry the runtime, so there is nothing to install.
