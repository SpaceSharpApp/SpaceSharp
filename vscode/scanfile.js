// Reads a SpaceSharp saved scan (.sharpmap, or .sscan from before 3.0) into a plain tree.
// The format is the one SpaceSharp.Core/Services/ScanFile.cs writes: gzip around a header and one record per file or folder.
// This file uses Node only, so it can be run and tested without Visual Studio Code.

const zlib = require('zlib');

const MAGIC = 0x4E435353; // "SSCN"
const OLDEST_READABLE = 1;
const NEWEST_READABLE = 2;
const KIND_FILE = 0;
const KIND_FOLDER = 1;
const KIND_HARD_LINK = 2;
const END = 255;
// .NET counts time in 100 ns ticks from year 1; this is 1970-01-01 in those ticks.
const TICKS_AT_UNIX_EPOCH = 621355968000000000n;

/** Walks the unpacked bytes the way .NET's BinaryReader does. */
class Reader {
    constructor(buffer) {
        this.buffer = buffer;
        this.at = 0;
    }

    byte() {
        return this.buffer.readUInt8(this.at++);
    }

    bool() {
        return this.byte() !== 0;
    }

    uint32() {
        const value = this.buffer.readUInt32LE(this.at);
        this.at += 4;
        return value;
    }

    int32() {
        const value = this.buffer.readInt32LE(this.at);
        this.at += 4;
        return value;
    }

    /** A 64-bit number as a JavaScript number; sizes stay far below the 2^53 where that stops being exact. */
    int64() {
        const value = this.buffer.readBigInt64LE(this.at);
        this.at += 8;
        return Number(value);
    }

    /** A time stored as .NET ticks, as milliseconds since 1970; 0 for "no time". */
    time() {
        const ticks = this.buffer.readBigInt64LE(this.at);
        this.at += 8;
        return ticks <= 0n ? 0 : Number((ticks - TICKS_AT_UNIX_EPOCH) / 10000n);
    }

    /** A string with .NET's length prefix: the byte count in groups of seven bits, low group first. */
    string() {
        let length = 0;
        let shift = 0;
        for (;;) {
            const part = this.byte();
            length |= (part & 0x7F) << shift;
            if ((part & 0x80) === 0) {
                break;
            }
            shift += 7;
        }
        const text = this.buffer.toString('utf8', this.at, this.at + length);
        this.at += length;
        return text;
    }
}

/** Reads records into a folder until its end marker, and adds up the folder's size and file count. */
function readChildren(reader, folder) {
    for (;;) {
        const kind = reader.byte();
        if (kind === END) {
            return;
        }
        const name = reader.string();
        if (kind === KIND_FOLDER) {
            const child = { name, folder: true, size: 0, files: 0, changed: reader.time(), denied: reader.bool(), children: [] };
            readChildren(reader, child);
            folder.children.push(child);
            folder.size += child.size;
            folder.files += child.files;
        } else if (kind === KIND_FILE || kind === KIND_HARD_LINK) {
            const size = reader.int64();
            reader.int64(); // the size on disk, which the viewer does not show
            const changed = reader.time();
            // A second name for a file that is already counted takes no room of its own, as in the app.
            const linked = kind === KIND_HARD_LINK;
            folder.children.push({ name, folder: false, size: linked ? 0 : size, linkedSize: linked ? size : 0, changed });
            folder.size += linked ? 0 : size;
            folder.files += 1;
        } else {
            throw new Error('This saved scan is damaged.');
        }
    }
}

/**
 * Reads a saved scan.
 * @param {Uint8Array} bytes The file's content.
 * @returns {{ info: { rootPath: string, scanned: number, method: string, freeBytes: number, fileCount: number, bytes: number, version: number }, root: object }}
 */
function read(bytes) {
    let unpacked;
    try {
        unpacked = zlib.gunzipSync(Buffer.from(bytes), { maxOutputLength: 2 ** 31 - 1 });
    } catch {
        throw new Error('This is not a SpaceSharp saved scan.');
    }
    const reader = new Reader(unpacked);
    if (unpacked.length < 5 || reader.uint32() !== MAGIC) {
        throw new Error('This is not a SpaceSharp saved scan.');
    }
    const version = reader.byte();
    if (version < OLDEST_READABLE || version > NEWEST_READABLE) {
        throw new Error('This saved scan was made by a newer SpaceSharp than this extension knows. Update SpaceSharp and install the extension again.');
    }
    const info = {
        rootPath: reader.string(),
        scanned: reader.time(),
        method: reader.string(),
        freeBytes: reader.int64(),
        fileCount: reader.int32(),
        bytes: reader.int64(),
        version
    };
    if (version >= 2) {
        // The largest top-level items, kept for the app's start screen; the tree below has them too.
        const count = reader.byte();
        for (let i = 0; i < count; i++) {
            reader.string();
            reader.bool();
            reader.int64();
            reader.int64();
        }
    }
    const root = { name: info.rootPath, folder: true, size: 0, files: 0, changed: 0, denied: false, children: [] };
    try {
        readChildren(reader, root);
    } catch (error) {
        if (error instanceof RangeError) {
            throw new Error('This saved scan is cut short.');
        }
        throw error;
    }
    return { info, root };
}

/** The folder at a path of child positions, where each position is an index into the children sorted by size, largest first. */
function folderAt(root, steps) {
    let folder = root;
    for (const step of steps) {
        folder = sorted(folder)[step];
        if (!folder || !folder.folder) {
            return null;
        }
    }
    return folder;
}

/** A folder's children, largest first, then by name; sorted once and remembered. */
function sorted(folder) {
    if (!folder.isSorted) {
        folder.children.sort((first, second) => second.size - first.size || first.name.localeCompare(second.name));
        folder.isSorted = true;
    }
    return folder.children;
}

module.exports = { read, folderAt, sorted };
