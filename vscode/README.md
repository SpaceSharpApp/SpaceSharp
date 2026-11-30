# SpaceSharp for Visual Studio Code

Reads [SpaceSharp](https://spacesharp.app) saved scans inside the editor, and hands a folder to SpaceSharp to scan.

- **Saved scans open in the editor.** Click a `.sharpmap` file (or `.sscan` from before 3.0) and it opens as a table: the scanned drive or folder with its size, file count and scan time, and under it the folders and files, largest first, each with its share of the folder it is in, its size, its file count and when it last changed. Click a folder to open it. **Open in SpaceSharp** at the top shows the same scan as a map.
- **Scan in SpaceSharp** on a folder's menu in the Explorer scans that folder.
- **SpaceSharp: Scan the Workspace Folder** in the Command Palette scans the folder you have open.

The extension sends nothing anywhere. It reads the scan file you open, and it starts the SpaceSharp program with the path you picked.

## Requirements

Reading saved scans needs nothing else. Scanning and **Open in SpaceSharp** need SpaceSharp 3.0 or later on the same computer. The extension comes with the app: install it from **Settings › General › Visual Studio Code** in SpaceSharp, which also tells the extension where the program is.

If the program is not found, set its full path in the setting `spacesharp.executablePath`.

Folders in a remote or virtual workspace cannot be scanned: SpaceSharp reads folders on this computer only.

## Building the package

`tools/vsix.py` writes `vscode/spacesharp.vsix` from the files in this folder; it needs Python 3 and nothing else. The app embeds that file, so run it after any change here and commit the result.

`scanfile.js` reads the scan format that `SpaceSharp.Core/Services/ScanFile.cs` writes. When the format gets a new version, the reader here must learn it too.

## License

MIT, like SpaceSharp.
