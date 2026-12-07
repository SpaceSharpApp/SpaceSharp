// Reads and writes the notes SpaceSharp keeps about folders and files, so a saved scan opened in the editor shows them beside its
// rows and a note can be written there.
// The format is the one SpaceSharp.Core/Services/NoteBook.cs writes: one note per line, as time, tag, path and words with tabs between.
// SpaceSharp reads the file again when it has changed, so a note written here shows there. This file works on text only and uses
// nothing but the language, so it can be run and tested without Visual Studio Code; reading and writing the file is the extension's part.

// .NET counts time in 100 ns ticks from year 1; this is 1970-01-01 in those ticks.
const TICKS_AT_UNIX_EPOCH = 621355968000000000n;
/** The tags a note can carry, as the file spells them, with the words the page shows. */
const TAGS = { Keep: 'Keep', CanGo: 'Can go', AskFirst: 'Ask first' };

/** Turns the file's escapes back: \t is a tab, \n a line break, and a backslash before anything else is that character. */
function unescape(text) {
    let result = '';
    for (let i = 0; i < text.length; i++) {
        if (text[i] !== '\\' || i === text.length - 1) {
            result += text[i];
            continue;
        }
        i++;
        result += text[i] === 't' ? '\t' : text[i] === 'n' ? '\n' : text[i];
    }
    return result;
}

/** A path without the separators at its end, except on a root such as C:\ which keeps its own. */
function normalize(path) {
    let trimmed = path.trim();
    while (trimmed.length > 3 && (trimmed.endsWith('\\') || trimmed.endsWith('/'))) {
        trimmed = trimmed.slice(0, -1);
    }
    return trimmed;
}

/** What two paths are compared by: normalized, with one kind of separator, and without regard to case, as the app compares them. */
function key(path) {
    return normalize(path).replace(/\//g, '\\').toLowerCase();
}

/**
 * Reads the notes file's text. Lines that are not notes are skipped, and a later note on a path replaces an earlier one.
 * @param {string} text The file's content.
 * @returns {{ path: string, tag: string, text: string, noted: number, ticks: string }[]} The notes; noted is milliseconds since
 * 1970, and ticks is the time exactly as the file has it, so writing the notes back does not round it.
 */
function parse(text) {
    const byKey = new Map();
    for (const line of text.split(/\r?\n/)) {
        const parts = line.split('\t');
        if (parts.length < 3 || !/^\d{1,19}$/.test(parts[0]) || !Object.hasOwn(TAGS, parts[1])) {
            continue;
        }
        const path = normalize(unescape(parts[2]));
        if (path.length === 0) {
            continue;
        }
        const ticks = BigInt(parts[0]);
        byKey.set(key(path), {
            path,
            tag: parts[1],
            text: parts.length > 3 ? unescape(parts[3]).trim() : '',
            noted: ticks <= TICKS_AT_UNIX_EPOCH ? 0 : Number((ticks - TICKS_AT_UNIX_EPOCH) / 10000n),
            ticks: parts[0]
        });
    }
    return Array.from(byKey.values());
}

/** True when a path's key lies inside a folder's key: "c:\users2" is not inside "c:\users". */
function isInside(innerKey, folderKey) {
    return innerKey.length > folderKey.length && innerKey.startsWith(folderKey)
        && (folderKey.endsWith('\\') || innerKey[folderKey.length] === '\\');
}

/** The path of an item in a folder, with the separator the scan's own paths use. */
function join(folderPath, name) {
    if (folderPath.endsWith('\\') || folderPath.endsWith('/')) {
        return folderPath + name;
    }
    return folderPath + (folderPath.includes('/') && !folderPath.includes('\\') ? '/' : '\\') + name;
}

/**
 * The notes that belong to one scan, ready to be looked up row by row.
 * @param {{ path: string, tag: string, text: string, noted: number }[]} notes Every note.
 * @param {string} rootPath The scanned drive or folder.
 * @returns {{ count: number, at(path: string): object | null, inside(path: string): number }} count is how many notes are on
 * the scan's root or under it; at gives the note on a path; inside counts the notes on things under a folder.
 */
function forScan(notes, rootPath) {
    const rootKey = key(rootPath);
    const byKey = new Map();
    for (const note of notes) {
        const noteKey = key(note.path);
        if (noteKey === rootKey || isInside(noteKey, rootKey)) {
            byKey.set(noteKey, note);
        }
    }
    const keys = Array.from(byKey.keys());
    return {
        count: keys.length,
        at(path) {
            const note = byKey.get(key(path));
            return note ? { tag: note.tag, label: TAGS[note.tag], text: note.text } : null;
        },
        inside(path) {
            const folderKey = key(path);
            return keys.reduce((sum, noteKey) => sum + (isInside(noteKey, folderKey) ? 1 : 0), 0);
        }
    };
}

/** Writes a value for the file: a backslash, a tab and a line break each become two characters, so a note stays on one line. */
function escape(text) {
    return text.replace(/\\/g, '\\\\').replace(/\t/g, '\\t').replace(/\r\n|\n|\r/g, '\\n');
}

/** The notes as the file's text: one line per note, in the order given. */
function format(notes) {
    return notes.map(note => [note.ticks, note.tag, escape(note.path), escape(note.text)].join('\t') + '\r\n').join('');
}

/**
 * The notes with one written or rewritten. A note the path already has is replaced, whatever the case of its letters.
 * @param {object[]} notes The notes as parse gave them.
 * @param {string} path The item's full path.
 * @param {string} tag Keep, CanGo or AskFirst.
 * @param {string} text The words; may be empty.
 * @param {number} now The time of writing, in milliseconds since 1970.
 * @returns {object[]} A new list; the one passed in is left alone.
 */
function withNote(notes, path, tag, text, now) {
    if (!Object.hasOwn(TAGS, tag)) {
        throw new Error('Unknown tag: ' + tag);
    }
    const ticks = (BigInt(Math.floor(now)) * 10000n + TICKS_AT_UNIX_EPOCH).toString();
    return without(notes, path).concat({ path: normalize(path), tag, text: text.trim(), noted: Math.floor(now), ticks });
}

/** The notes without the one on a path. */
function without(notes, path) {
    const gone = key(path);
    return notes.filter(note => key(note.path) !== gone);
}

module.exports = { TAGS, parse, format, withNote, without, forScan, join, normalize };
