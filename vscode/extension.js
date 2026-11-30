// SpaceSharp for Visual Studio Code: shows a saved scan inside the editor, and hands a folder to the SpaceSharp app to scan.
// The extension measures nothing itself and sends nothing anywhere; it reads the scan file you open and starts the program with a path.

const vscode = require('vscode');
const childProcess = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');
const scanFile = require('./scanfile');

/** The folder SpaceSharp keeps its settings in, which is where it notes its own path for this extension. */
function settingsFolder() {
    if (process.platform === 'win32') {
        return path.join(process.env.APPDATA || path.join(os.homedir(), 'AppData', 'Roaming'), 'SpaceSharp');
    }
    if (process.platform === 'darwin') {
        return path.join(os.homedir(), 'Library', 'Application Support', 'SpaceSharp');
    }
    return path.join(process.env.XDG_CONFIG_HOME || path.join(os.homedir(), '.config'), 'SpaceSharp');
}

/** The path SpaceSharp wrote down when the extension was installed from its Settings, or null. */
function notedPath() {
    try {
        const noted = fs.readFileSync(path.join(settingsFolder(), 'exe-path.txt'), 'utf8').trim();
        return noted.length > 0 ? noted : null;
    } catch {
        return null;
    }
}

/** On Windows, the program registered to open saved scans, which SpaceSharp renews on every start; null elsewhere or when absent. */
function registeredPath() {
    if (process.platform !== 'win32') {
        return null;
    }
    try {
        const output = childProcess.execFileSync(
            'reg', ['query', 'HKCU\\Software\\Classes\\SpaceSharp.ScanFile\\shell\\open\\command', '/ve'],
            { encoding: 'utf8', windowsHide: true, timeout: 5000 });
        const match = /"([^"]+\.exe)"/i.exec(output);
        return match ? match[1] : null;
    } catch {
        return null;
    }
}

/** Where the SpaceSharp program is: the setting, then what the app noted, then the Windows registration. */
function findProgram() {
    const configured = (vscode.workspace.getConfiguration('spacesharp').get('executablePath') || '').trim();
    for (const candidate of [configured, notedPath(), registeredPath()]) {
        if (candidate && fs.existsSync(candidate)) {
            return candidate;
        }
    }
    return null;
}

/** Starts SpaceSharp with a folder to scan or a saved scan to open, and lets it run on its own. */
async function start(target) {
    const program = findProgram();
    if (!program) {
        const openSettings = 'Open Settings';
        const picked = await vscode.window.showErrorMessage(
            'SpaceSharp was not found. Start SpaceSharp once, or set its path in the settings.', openSettings);
        if (picked === openSettings) {
            await vscode.commands.executeCommand('workbench.action.openSettings', 'spacesharp.executablePath');
        }
        return;
    }
    const child = childProcess.spawn(program, [target], { detached: true, stdio: 'ignore' });
    child.on('error', error => vscode.window.showErrorMessage(`SpaceSharp could not be started: ${error.message}`));
    child.unref();
}

/** The path of a file on this computer, or null with a message when the item lives somewhere else (a remote or virtual workspace). */
function localPath(uri) {
    if (uri && uri.scheme === 'file') {
        return uri.fsPath;
    }
    vscode.window.showWarningMessage('SpaceSharp reads folders on this computer only.');
    return null;
}

async function scanFolder(uri) {
    const target = localPath(uri);
    if (target) {
        await start(target);
    }
}

async function scanWorkspace() {
    const folders = vscode.workspace.workspaceFolders || [];
    if (folders.length === 0) {
        vscode.window.showInformationMessage('Open a folder first.');
        return;
    }
    const folder = folders.length === 1 ? folders[0] : await vscode.window.showWorkspaceFolderPick();
    if (folder) {
        await scanFolder(folder.uri);
    }
}

async function openScan(uri) {
    const target = localPath(uri);
    if (target) {
        await start(target);
    }
}

/** How many rows of a folder the page gets at a time; the rest waits behind "Show more". */
const ROWS_AT_A_TIME = 200;

/** A random token that marks the page's own script as the only one allowed to run. */
function nonce() {
    return require('crypto').randomBytes(16).toString('base64');
}

/** The rows of one folder for the page: its largest items from an offset on, and what is left after them. */
function rowsOf(scan, steps, offset) {
    const folder = scanFile.folderAt(scan.root, steps);
    if (!folder) {
        return null;
    }
    const children = scanFile.sorted(folder);
    const shown = children.slice(offset, offset + ROWS_AT_A_TIME);
    const rest = children.slice(offset + ROWS_AT_A_TIME);
    return {
        type: 'children',
        path: steps,
        offset,
        parentSize: folder.size,
        rows: shown.map(item => ({
            name: item.name, folder: item.folder, size: item.size, files: item.files || 0,
            changed: item.changed, denied: item.denied === true, linkedSize: item.linkedSize || 0
        })),
        left: { count: rest.length, size: rest.reduce((sum, item) => sum + item.size, 0) }
    };
}

/**
 * Shows a saved scan inside Visual Studio Code: its facts, and its folders and files as a table, largest first.
 * The file is read and unpacked here; the page asks for one folder's rows at a time, so a scan of a whole drive stays quick.
 */
class ScanEditor {
    constructor(context) {
        this.context = context;
    }

    async openCustomDocument(uri) {
        const document = { uri, scan: null, problem: null, dispose() { this.scan = null; } };
        try {
            document.scan = scanFile.read(await vscode.workspace.fs.readFile(uri));
        } catch (error) {
            document.problem = error.message;
        }
        return document;
    }

    resolveCustomEditor(document, panel) {
        const webview = panel.webview;
        webview.options = { enableScripts: true, localResourceRoots: [this.context.extensionUri] };
        const script = webview.asWebviewUri(vscode.Uri.joinPath(this.context.extensionUri, 'viewer.js'));
        const style = webview.asWebviewUri(vscode.Uri.joinPath(this.context.extensionUri, 'viewer.css'));
        const token = nonce();
        const escaped = text => text.replace(/[&<>"]/g, sign => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[sign]));
        const content = document.problem
            ? `<p id="problem">${escaped(document.problem)}</p>`
            : `<table>
<thead><tr><th scope="col">Name</th><th scope="col">Share</th><th scope="col">Of folder</th><th scope="col">Size</th><th scope="col">Files</th><th scope="col">Changed</th></tr></thead>
<tbody id="rows"></tbody>
</table>`;
        webview.html = `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src ${webview.cspSource}; script-src 'nonce-${token}'">
<link rel="stylesheet" href="${style}">
</head>
<body>
<header>
<div><h1 id="title">${escaped(path.basename(document.uri.fsPath))}</h1><p id="facts"></p></div>
<button id="open" type="button">Open in SpaceSharp</button>
</header>
${content}
<script nonce="${token}" src="${script}"></script>
</body>
</html>`;

        webview.onDidReceiveMessage(message => {
            if (message.type === 'open') {
                openScan(document.uri);
            } else if (message.type === 'ready' && document.scan) {
                const { info, root } = document.scan;
                webview.postMessage({ type: 'scan', info, size: root.size, files: root.files });
            } else if (message.type === 'children' && document.scan && Array.isArray(message.path)) {
                const rows = rowsOf(document.scan, message.path.map(Number), Number(message.offset) || 0);
                if (rows) {
                    webview.postMessage(rows);
                }
            }
        });
    }
}

function activate(context) {
    context.subscriptions.push(
        vscode.commands.registerCommand('spacesharp.scanFolder', scanFolder),
        vscode.commands.registerCommand('spacesharp.scanWorkspace', scanWorkspace),
        vscode.commands.registerCommand('spacesharp.openScan', openScan),
        vscode.window.registerCustomEditorProvider('spacesharp.scan', new ScanEditor(context), { supportsMultipleEditorsPerDocument: false }));
}

function deactivate() { }

module.exports = { activate, deactivate };
