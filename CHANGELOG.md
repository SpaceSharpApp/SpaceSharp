# Changelog

What changed in each SpaceSharp release from 2.9 on, newest first. Releases 2.0.0 through 2.8.0 are in [CHANGELOG-ARCHIVE.md](CHANGELOG-ARCHIVE.md); the 1.x releases are on the [releases page](https://github.com/SpaceSharpApp/SpaceSharp/releases). A section marked unreleased is what the next version will say; the marker comes off when it ships, since the release script and the in-app What's new read the `## version` heading.

## 3.2.0

### Drive report

A scan can now be saved as a report: a PDF about the drive that reads well on paper and can be passed on to someone who was not at the PC. Right-click › More › **Drive report (PDF)…** asks what to include and writes the file. Its window shows the report as a strip of small pages, the cover first, each a sketch of what that page holds with a check box on its corner; a page that is left out fades, and the line at the bottom counts how many are chosen. The report opens with one sentence, how full the drive is, and a few more on where most of it sits and what could be cleared, over the drive's fill as a bar and four figures. Under that is the map, with the large folders opened one level, and the largest items as a table. The pages after it are the sections you ticked: file types and extensions, the files by age, the largest files with their folders, what is usually safe to clear with the drive before and after, what changed since the compared scan, and your notes. A dark cover page in the brand's look can go first; it is on by default and one tick away from off, since it takes ink. The paper is A4 or Letter, and the choices are remembered. Ctrl+P opens the window from anywhere, and the finished report opens in the PC's PDF viewer unless that is unticked.

The report is white with near-black text whatever theme the app is in, the map is drawn in Earth, the light theme's default palette, and amber is a fill and never text, so it prints as it looks. It is always written in English, so a report sent to someone else reads the same on their PC. A folder scan gets a folder report: the same pages without the drive's fill. The file is small and sharp at any zoom, since the pages are vectors with the fonts embedded, and its text can be selected and searched. A name in a script the report's fonts lack, Japanese or Cyrillic for instance, is set in a system font that has it.

### Look and feel

The window suits smaller screens better. On a screen with no room for the default 1920 x 1080 window, a 1080p screen or most laptops, it used to open shrunk to a 16:9 rectangle that nearly filled the screen and left a strip of desktop on each side; it now opens maximized, and restoring it gives a window over most of the screen. The toolbar gives way in two more steps before anything is cut off: a narrow window first loses the zoom buttons, which the mouse wheel and the plus and minus keys stand in for, and then the words on Scan folder. Color by and Palette in the toolbar are drawn as a pair, with the same chevron and their text on one line; the first had the theme's larger chevron and sat a pixel high. On the start screen the heading and the totals line up with the edges of the panel under them, the last scan's line of facts no longer breaks in the middle of "59.56 GB free", and its buttons move under the text when the window is too narrow to hold them beside it.

The title bar is redesigned. The main window's is in the toolbar's color, so the two read as the window's head: the logo and the SpaceSharp wordmark, the folder the map shows, the version at the far end, and Minimize, Maximize and Close as small rounded squares. Every other window has a quieter bar in its own color: the logo and the title centered on the window, fainter while the window is behind another.

The main window remembers where it stood: its size, its position and whether it was maximized are kept when the app closes and put back when it opens. A position on a screen that has since been unplugged is not used, so the window is never out of sight.

The toast that announces an achievement is redrawn as an entry from the Achievements window's journal: the amber marker on its line, "Just now" with how many are unlocked so far, the name, what earned it, and a link to open the journal. When several unlock at once, the count goes up with each toast.

### Its own icons

SpaceSharp has its own icon set now, 66 icons drawn for the app in three flat tones: the text color for the main lines, a quieter version of it for the supporting parts, and one amber detail. A folder has an amber back behind a white front, a document an amber folded corner, a drive an amber light. The amber is left out in two places only: on a disabled control, and on an amber surface such as the active toolbar button, where it would not show. The set is on from the start; Settings › Appearance › Icons switches back to the Lucide icons the app used before, and the change shows at once without a restart. Scan folder is a folder with a lens now instead of an open folder. There is a new achievement for going back to the old icons, Old Flame. Mirror, Mirror is gone: it was earned by comparing a scan with its own save, which hardly anyone reaches now that scans open from the Scans panel. Picking a scan's own save to compare with still gets a plain note that there is nothing to compare.

### Under the hood

The drive report is gathered and laid out in Core (`DriveReportBuilder`, `DriveReportLayout`) as a list of rectangles and lines of text, which the tests check without a drawing surface. The app only replays that list into a PDF with Skia, which Avalonia already brings, so the report added no package.

### Fixed

The Hue slider in the palette editor shows the whole color wheel along its track. The part before the thumb was painted amber, and the wheel was squeezed into the part after it, so the colors under the thumb were not the hue it stood on.

In the Achievements window, a long name such as "Encyclopedia" is no longer broken in the middle of the word when its box is narrow; a box is always at least as wide as its name's longest word. With nothing unlocked yet, the window is a single column, the count over the map, where it used to be mostly an empty left half.

On the map, a note on a folder that shares its title bar with its only subfolder ("Game One › content") no longer has its mark drawn over the first letter of the name; the name moves over for the mark as it does on any other folder.

## 3.1.0

### Runs as administrator

SpaceSharp now starts as administrator on Windows. Windows asks for permission once, as the app starts, and not again for each drive you scan. With that the app reads a drive's file table itself, so the second copy of the app that used to be started for every fast scan is gone, and so are the Restart as administrator button on the start screen and the bar that offered it after a scan that could not read some folders: with administrator rights those folders are read. Say no to the prompt and the app still starts, as you, and reads drives folder by folder. `--no-elevate` on the command line starts it that way without asking.

The fast scan can be switched off. **Settings › Scanning › Fast NTFS scan** is on by default; off, a drive is walked folder by folder like any folder, which is slower and is there for a drive whose file table gives trouble.

Because the app holds administrator rights, so does what it does for you: a delete reaches files that Windows would otherwise have refused, and a file opened from the map opens with those rights too. The list of system files SpaceSharp refuses to delete is unchanged.

### Notes

The side panel's Largest items list is gone, and **Notes** takes its place. The list was the oldest thing in the window, and Insights and Statistics have long shown the same files, folders and types in more detail. A note is something a scan cannot know: you select a folder or file, tag it **Keep**, **Can go** or **Ask first**, and write a line about why. The note is tied to the path, so it is there again after every scan. The item gets a small note icon in the tag's color on the map, before the name on a folder and in the corner of a file, and the hover card shows the tag and your words. Deleting something marked Keep, anything inside it, or a folder that holds it, shows the note and asks once more before the usual question. Right-click › **Note…** writes one from the map or the tree. The notes are kept as plain text in `%AppData%\SpaceSharp\notes.txt`, and deleting saved scans does not touch them. The note is written in its own window: the item's name, size and full path on top, the three tags as large choices that each say what they do, the box for the words, and Remove note beside Cancel and Save. A scan with no notes has no notes section at all: the drives keep the whole panel, and the first note is written from the right-click menu.

The Visual Studio Code extension shows your notes and lets you write them. A saved scan opened in the editor now carries each note beside its row: the tag, Keep, Can go or Ask first, and the words you wrote. A folder says how many notes are inside it, so you can open your way down to them, and the line of facts at the top counts the notes in the scan. Every row has a Note button that asks for the tag and the words with the editor's own pickers, and changes or removes a note that is there; Note at the top is for the scanned drive or folder itself. These are the same notes the app shows. SpaceSharp now reads the notes file again when something else has written it, so a note from the editor is on the side panel and the map as soon as the window is back in front, and neither side overwrites the other's notes. Settings › General now looks at what Visual Studio Code really has, where it used to go by a note of its own that a new app version made out of date: it says Installed when the extension is this version, names the version and offers Update when an older one is in, and offers Install only when there is none.

### Changes and saved scans

The Changes view opens with an answer instead of a table. One sentence says how much fuller or emptier the drive is than at the compared scan, and two short lists say why: **Where it went** and **What left**. Each list names the few folders or files that are responsible, followed down the tree to the one that explains the change, where the table stopped at "Users grew". Every item says what happened in it (how many files are new, grew, are gone or shrank) and has **Show on map**. What grew and what left are followed apart, so a deleted file no longer hides the growth next to it. The table is still there under **Every change**, and the map's Show changes command opens it as before.

Above the lists is a timeline of the drive: how full it was at every scan you have made of it, with the two compared scans marked. Each scan now leaves one line (time, used and free space, file count) in a small `.history` file next to its saved scan, so the timeline goes back further than the two scans that are kept whole. With a day or more of history the view also says how long the free space lasts at that pace. The history is deleted together with the saved scans it belongs to. A clicked dot is marked at once, a ring keeps leaving it and a line names the scan being read, since reading a large scan takes a few seconds. The summary uses the whole width of the window, and a long name or path in a card runs onto a second line instead of being cut.

More than two scans of a drive are kept, so the timeline in Changes can compare today with last week. Until now only the last scan and the one before it were saved. Each new scan now moves the one before the previous into an `older` folder beside the saves, and that folder is thinned as it fills: the last two scans of each day for a week, then one scan a week for eight weeks, so a drive never keeps more than 22 older scans. A dot on the timeline whose scan is still kept is filled, and a click on it compares with that scan; the picker in the header lists them too. Only the scan you pick is read. The timeline itself never opens a scan file. **Keep saved scans for** and **Delete all saved scans** cover the older scans as well.

Opening a saved scan shows how far along it is. The card used to have a bar that slid back and forth for as long as it took. It now names the drive with its cube, shows a percentage, the files read of the files the scan holds, and about how long is left, and it has a **Cancel** button that leaves the screen as it was.

### Insights and the filter

Insights shows one topic at a time. It used to be four tiles over a stack of rows that opened in place, with everything on screen at the same weight. Now the topics are listed down the left, each with its one number, and the right side shows only the topic you pick, in full: its number, a small bar, its facts on as many lines as they need, and what it found. The tiles are gone, since the list carries their numbers; what the Untouched tile said is now a topic of its own, with the largest files left alone for a year and a button that shows them on the map. In a narrow window the list sits above the open topic.

The filter drawer is redesigned around the shape of your data. Where it had three scales with ticks, it now has two small charts: how the scan's bytes spread over file sizes, and over how long ago files were changed. You see where the data sits before you filter, and two handles under each chart keep a range of it, so "between 100 MB and 10 GB" or "changed one to five years ago" is one drag where it used to take two scales or was not possible at all. The file types are a list, largest first, each with a bar and its size, in place of fourteen tiles in a fixed order and a stacked bar above them; the list shows the largest eight until you open it. The quick filters moved behind one button, and the name box no longer has a heading of its own.

The filter has one face now, the drawer. The rail under the row of tabs, which Settings › Map › Filter layout offered as the other choice, is gone, and so is the setting; a PC that had the rail picked gets the drawer.

### Tree view

The Tree view's columns can be resized and moved. A thin line between two headers marks each edge, and it lights up under the pointer. Drag an edge to make its column wider or narrower, and drag a header sideways to put the column somewhere else; a line shows where it will land. The table follows while you drag, the widths and the order are remembered, and a right-click on the header row has **Reset columns** to put everything back. A click on a header still sorts.

The share bar in the Tree view is easier to read. It is more than twice as tall, and its column now takes all the width the other columns leave, so the bar runs right beside the name and grows with the window. It used to be a thin line in a narrow column, a long way from the name it belonged to.

Right-clicking a line in the Tree view opens the same menu as the map: Inspect, Open, Show in Explorer, Copy path, Properties, Add to basket, Move to Recycle Bin and the rest, with **Show on map** in place of the zoom. It used to do nothing. Deletes from the tree go through the same checks as deletes from the map. The keys work on the selected line too: **Delete** moves it to the Recycle Bin, **Ctrl+C** copies its path, **Ctrl+I** inspects it and **Alt+Enter** shows its properties.

### Map

The map no longer squeezes a folder's leftovers into a thin strip. Where one large folder left its small neighbors a narrow column down the edge, each of them was drawn as a sliver with a frame of its own and a name that did not fit. Those leftovers are now one box that says how many there are and how much they hold, with the text turned upright when the box is tall and narrow. Zoom in until the box is wide enough to read and it opens into its folders and files as before. Sizes are unchanged: the box is exactly as large as what it holds.

The boxes drawn behind the scan card while a file-table scan is read now look like a map that is loading. They no longer come and go: a box that has appeared stays, so the picture only ever gains boxes, and it stops adding them at thirty-six. They no longer arrive or move in step either. Each box splits off in its own moment, mostly after a pause and now and then right after the one before, takes its own time to slide into place, and gathers speed and slows to a stop where it used to glide at one speed. Every box with room for them carries two gray bars where a map has a name and a size, and the bars dim and come back slowly while the scan runs. They are never text, and the boxes stay gray, so the picture is not mistaken for the drive. Each box also carries a faint wash of one of the chosen palette's folder colors, and keeps it while it moves and splits, so the loading picture already looks like your map will.

### Look and feel

Every window has SpaceSharp's own title bar. The bar Windows draws is replaced by one in the app's colors: the logo, the window's title, and Minimize, Maximize and Close drawn in the same line style as the app's other icons. Close turns red under the pointer, the bar fades when another window is in front, and a dialog shows Close alone. Dragging the bar moves the window and a double click maximizes it, as before, and the window keeps the Windows border, so resizing and snapping to a screen edge work as they did. On other systems a window keeps the title bar of its system.

The update prompt is simpler. It shows the icon, the name, the version that is ready and one sentence on what installing does, with one button: Install and restart. Remind me later and What's new are plain words under it. The name is written as the wordmark, "Space" in the text color and "Sharp" in amber, here and in About. The line that listed three headings from the release notes is gone, since What's new shows them in full.

The Credits window is laid out again. What the app is built with is now a list with one row per project: its name, the version in use for .NET and Avalonia, what it does in SpaceSharp, who made it and its license, and a click on the row opens its home page. The typefaces have a group of their own, which now names Atkinson Hyperlegible and Bricolage Grotesque beside Inter, and where the idea comes from is a list in the same form. Languages and supporters sit in a second column, so the window shows everything without scrolling.

The icon has more depth. It is the same hexagon and cube as before, but each face now runs from a lighter tone to a deeper one, as if lit from the upper left, where it used to be one flat color. The change is in the app icon, the saved-scan file icon, the installer and the pictures in the README.

### Under the hood

SpaceSharp is now built on .NET 11 and Avalonia 12.2.1. The installers and the portable exe carry the runtime, as before, so there is nothing to install; building from source needs the .NET 11 SDK.

The sample PC that `--mock` starts on now changes by a believable amount since yesterday. Its system drive used to have grown by 35 GB and shrunk by 21 GB in a day, with two files in three changed; now most files are untouched, a few small ones are new, some grew or shrank by a few percent, and what was deleted is the size of a cleanup, not of a library. The screenshots are taken from it, so the Changes view in them will look like an ordinary day.

### Fixed

In the MSI installer, the picture across the top of each page reached so far to the left that it covered the end of the text under the heading, such as "Please read the following license agreement carefully." The picture now keeps to the right edge and shows the mark alone, so the text is read in full.

## 3.0.0

SpaceSharp 3.0 is about cleaning up with more care and working with more than one drive at a time. There is a basket for collecting what you mean to delete, the app now refuses to delete what the system needs, and several scans can be open side by side in tabs.

### Basket

The toolbar has a basket for collecting what you mean to delete before anything is deleted. Select files or folders on the map and drag them onto it, or right-click and choose **Add to basket**. A small card follows the pointer with the count and the size, the basket lights up as the place to drop, and the number beside its icon is how many items it holds. On the map, what is in the basket is grayed and finely hatched, with an amber basket tag in its corner, so you can see at a glance what you have already picked.

Click the basket to open it. The items are listed on the left with their folders and sizes, and a button on each row takes it out again. Click a row and the right side shows that item in full: its path, its size and its share of the scan, what a folder holds or what type a file is, when it last changed and how it changed since the last scan, with **Show on map** and **Inspect** underneath. The header keeps the total that would be freed.

Nothing happens to the files until you press one of the two buttons at the bottom: **Move to Recycle Bin**, or **Delete permanently** beside it in red. Both ask first, show their progress with a Stop button and warn about items in program folders, just as the map's own deletes do, and anything that could not be deleted stays in the basket. **Empty the basket** only clears the list. A folder in the basket stands for everything in it, so adding a folder replaces any of its contents that were already there.

On a zoomed-in map a drag still pans, with one exception: a drag that starts on an item that is already selected carries the selection. Dragging from anywhere else, or with the middle button, pans as before.

### System files are protected

SpaceSharp now refuses to delete what the operating system needs, everywhere something can be deleted: the basket, the right-click deletes, the duplicates window, the empty folder list and Insights. On Windows that is the Windows folder, the page, hibernation and boot files in a drive's root, System Volume Information, the Recycle Bin's own folder, Recovery and the boot folders, the Store apps' program folder, and the registry files in each user profile.

The folders that hold everything else are protected as folders, but their contents are not: Program Files, ProgramData, Users, each profile, AppData, and Desktop, Documents, Downloads, Pictures, Music and Videos themselves. A folder that contains something protected is protected too. What Insights offers to clear on purpose, such as the temporary files and the update downloads inside the Windows folder, still clears.

A protected item cannot go in the basket. The card that follows the pointer says the system needs it, and anything left out of a mixed selection is named in the status bar and in the basket. If a protected path reaches a delete some other way, it is skipped and reported, and the rest goes ahead.

### Tabs, and switching between scans

Several scans can now be open at once, like pages in a browser. Each tab shows the drive's cube, its name and a close button, and the tab on screen is yellow like the picked view. Every tab keeps its own place: the folder you had zoomed to, the filter, a comparison with an earlier scan, the view, and its own basket. Ctrl+Tab and Ctrl+Shift+Tab move between tabs, Ctrl+W closes the one on screen, and the plus at the end opens a new tab on the start screen. Since every open scan holds its whole tree in memory, eight tabs is the most at a time.

While a scan is open, the side panel lists your saved scans where it used to list the drives: the one on screen first, then the others with their usage bar, free space and when they were scanned, folders included. A click opens one in a new tab straight from its saved file, with nothing scanned again. Drives that have never been scanned sit under their own heading and say "Scan now", and a small button on each row scans that place again and shows what changed. A drive that is already open in a tab says so, and a click takes you to that tab instead of scanning it a second time.

The row under the toolbar is now one row, not two. The tabs are on the left, and the size and file count of the folder on screen, Snapshot and Filter are on the right. The path has moved to the start of the status bar, where each step is still a button; a path more than four steps deep shows its first step and its last three. A scan started in a new tab carries the name of what is being scanned from the first moment, and stays lit while the other tabs wait.

### Map

The card that follows the pointer over the map is redesigned. The size is pinned to the right edge, a long name wraps to a second line instead of being cut, and the share is a bar you can read at a glance with "21% of C:\" beside it. Each fact has its own line and icon: how many files a folder holds and which type takes the most room, a file's type, a note when it is the largest file in its folder, when it last changed, and how it changed since the last scan, now in words ("Grew 1.2 GB since the last scan", or "Unchanged"). The foot of the card says what a double-click does here.

Labels in the map's boxes are no longer cut off. A name too wide for its box used to end in three dots, and so did the size and the date under it, which left narrow boxes full of fragments like "10.86 …". Now a name runs over up to three lines, breaking where a word, an extension or a capital starts, and the size and the date are each shown whole or left out.

The **Everything (no grouping)** density is gone. On a folder with tens of thousands of children it drew a field of dots that told nothing and slowed the map down. **Maximum** is the densest setting now, and a saved setting of Everything goes back to the density used before it.

### Scanning

A scan that reads the file table has no map to draw until the whole table is in, which used to leave the window empty for those seconds. The map's place now shows the outline of a map that is not there yet: plain gray boxes that fade in, slide, grow and shrink against each other and split in two until the real map arrives. They are silhouettes on purpose, without the palette's colors, so they are never taken for a picture of your drive. They stand still when Reduce motion is on, and "Moving boxes during a file-table scan" in Settings swaps them for a still background of faint dots.

The scanning card can be dropped in the middle of the map as well as in a corner. While you drag it, a quiet outline named Center marks the middle; bring the card there and the outline lights up.

The small partitions the system keeps for itself, such as System Reserved, EFI and Recovery, are no longer offered for scanning when they happen to have a drive letter. Removable and network drives are always listed.

### Saved scans are now .sharpmap files

The old `.sscan` name is retired. Nothing inside the file changed, so every scan you have still opens: the automatic saves are renamed the first time this version starts, and a `.sscan` you saved somewhere yourself opens from the dialog, by double-click and on the command line as before. New files are written as `.sharpmap` only. If you go back to 2.11, it will not list the renamed automatic saves until they are renamed back.

Saved scans also have an icon of their own. On Windows, SpaceSharp registers it for the current user when it starts, so the files are recognizable in Explorer and open in SpaceSharp on a double-click.

### Visual Studio Code

SpaceSharp now comes with an extension for Visual Studio Code. Install it with one click from Settings › General; nothing is downloaded, since the extension is inside the app. A saved scan clicked in VS Code opens right there as a table: the folders and files of the scan, largest first, with sizes, shares and dates, and folders that open on a click. It also adds "Scan in SpaceSharp" to a folder's menu in VS Code's Explorer. The extension sends nothing anywhere.

### Look and feel

The default palettes are new: **Canyon** on the dark theme and **Earth** on the light one, in place of Graphite and Pastel, which are still in the picker. If you never picked a palette, the map changes color with this update; a palette you chose yourself stays. Canyon also replaces Monochrome, since a map in twelve grays could not tell folders apart. Palettes are listed alphabetically everywhere, and a long description in the picker wraps instead of being cut off.

Color by and Palette in the toolbar no longer look like two more buttons: at rest they show only the current choice and a chevron. The filter drawer is tighter, with file-type tiles that are one line each and all the same height. The shading sliders and Dim behind windows move in steps of 5; a value you set before stays as it is until you move its slider.

In the Achievements window, the locked achievements are drawn as a small map, with a frame for each kind and a box for each one, larger the more it asks for. A click on a box shows its hint. A click on the toast that announces an achievement now opens that window.

SpaceSharp also looks like one thing everywhere now. The README header, the social preview and the installer's pictures are drawn the same way, the wordmark is set in Bricolage Grotesque, and the app icon's three smallest sizes are redrawn so the cube still reads at 16 pixels.

### Fixed

Settings › General › Language listed languages SpaceSharp has no translation for. On a PC set to a regional variety, Norwegian bokmål (Norway) or German (Austria) for instance, that variety showed up as a second entry beside the real translation, and on a PC set to a language there is no file for, that language was offered and gave English. The list now holds only the languages that have a translation of their own.

### For contributors

Every test was read through against the code it is meant to hold, and those that could not fail or checked less than their name said were rewritten. TESTS.md at the top of the repository says in a sentence what each test holds, and a test fails when one is missing from it. The pretend PC behind `--mock`, which the screenshots are made on, has a map of its own for each of its five drives, and there are new screenshot scenes for tabs, the basket and the hover card. The rules that protect system files are in place for Linux and macOS, for those versions.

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
