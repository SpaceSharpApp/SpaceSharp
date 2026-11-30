# Basket

The basket collects what you mean to delete, so you can look it over before anything happens. It is the basket icon in the toolbar; the number beside it is how many items it holds.

## Putting things in

- **Drag from the map.** Select one or more files or folders ([Reading the Map](Reading-the-Map#hover-and-select)), then drag them onto the basket. A card follows the pointer with the count and the size, the basket lights up, and the card says **Release to add** when you are over it. Letting go anywhere else does nothing.
- **Right-click** an item or a selection and choose **Add to basket**.

On the map, items in the basket are grayed out and finely hatched, with an amber tag showing the basket in their top corner, until they are taken out or deleted.

A folder stands for everything in it: adding a folder replaces any of its contents already in the basket, and an item inside a folder that is in the basket is not added twice.

On a zoomed-in map a drag normally pans. A drag that starts on an item that is already selected carries the selection instead; drag from anywhere else, or with the middle button, to pan.

## Looking it over

Click the basket. The popup lists the items with their folders and sizes; the button at the end of a row takes that item out again. Click a row to see the item on the right: its full path, its size and share of the scan, what a folder holds or what type a file is, when it last changed and, when a scan is compared, how it changed since the last scan. **Show on map** and **Inspect** go to the item. The header shows the total that would be freed.

## Deleting

Nothing is deleted until you press one of the two buttons at the bottom of the popup.

- **Move to Recycle Bin** sends everything in the basket to the Recycle Bin, where it can be restored.
- **Delete permanently** removes it for good. Use it for what the Recycle Bin cannot take.

Both ask first, with the list of items and a warning when some of them sit in program or app folders, and both show progress with **Stop**. What is gone leaves the basket; what could not be deleted stays in it, with the reason shown. **Empty the basket** clears the list and touches no files. The basket also empties when the scan is closed or replaced by another.

## What cannot go in

SpaceSharp does not delete what the operating system needs, from the basket or anywhere else. On Windows that is the Windows folder, the page, hibernation and boot files in a drive's root, System Volume Information, the Recycle Bin's own folder, the recovery and boot folders, the Store apps' program folder and the registry files in each user profile. Program Files, ProgramData, Users, each profile, AppData and the Desktop, Documents, Downloads, Pictures, Music and Videos folders are protected as folders; what is inside them is yours to delete. A folder that contains something protected is protected too.

Drag a protected item and the card says the system needs it. In a mixed selection the rest is added and the ones left out are named in the status bar and in the basket.

The temporary files and update downloads that [Insights](Insights) offers to clear are not affected.
