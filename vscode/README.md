# SpaceSharp for Visual Studio Code

Reads [SpaceSharp](https://spacesharp.app) saved scans inside the editor, and hands a folder to SpaceSharp to scan.

- **Saved scans open in the editor.** Click a `.sharpmap` file (or `.sscan` from before 3.0) and it opens as a table: the scanned drive or folder with its size, file count and scan time, and under it the folders and files, largest first, each with its share of the folder it is in, its size, its file count and when it last changed. Click a folder to open it. **Open in SpaceSharp** at the top shows the same scan as a map.
- **Notes show beside their rows, and can be written there.** A folder or file with a note carries its tag (Keep, Can go or Ask first) and your words, and a folder says how many notes are inside it, so you can open your way to them. Every row has a **Note** button, shown when you point at the row or reach it with Tab: pick the tag, type the words, and the note is saved. The same button changes or removes a note, and **Note** at the top is for the scanned drive or folder itself. The notes are the ones SpaceSharp shows: one written here is in the app's side panel and on its map the next time its window comes to the front.
- **Scan in SpaceSharp** on a folder's menu in the Explorer scans that folder.
- **SpaceSharp: Scan the Workspace Folder** in the Command Palette scans the folder you have open.

The extension sends nothing anywhere. It reads the scan file you open, reads and writes the notes file SpaceSharp keeps beside its settings, and starts the SpaceSharp program with the path you picked.

## Requirements

Reading saved scans needs nothing else. Scanning and **Open in SpaceSharp** need SpaceSharp 3.0 or later on the same computer. The extension comes with the app: install it from **Settings › General › Visual Studio Code** in SpaceSharp, which also tells the extension where the program is.

If the program is not found, set its full path in the setting `spacesharp.executablePath`.

Folders in a remote or virtual workspace cannot be scanned: SpaceSharp reads folders on this computer only.

## Building the package

`tools/vsix.py` writes `vscode/spacesharp.vsix` from the files in this folder; it needs Python 3 and nothing else. The app embeds that file, so run it after any change here and commit the result.

`scanfile.js` reads the scan format that `SpaceSharp.Core/Services/ScanFile.cs` writes. When the format gets a new version, the reader here must learn it too. `notes.js` reads and writes the notes file in the format of `SpaceSharp.Core/Services/NoteBook.cs`, and the same holds for it.

## License

MIT, like SpaceSharp.
