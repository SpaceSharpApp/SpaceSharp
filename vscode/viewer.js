// The page inside Visual Studio Code that shows a saved scan: its facts and its folders, largest first.
// A row that has a note shows its tag and words, and every row has a Note button that asks the extension to write one.
// It holds no data of its own. The extension keeps the tree and sends one folder's rows at a time, when the folder is opened.

(function () {
    const vscode = acquireVsCodeApi();
    const body = document.getElementById('rows');
    const facts = document.getElementById('facts');
    const title = document.getElementById('title');
    const units = ['bytes', 'KB', 'MB', 'GB', 'TB', 'PB'];
    /** The facts under the title without the note count, kept so the count can change. */
    let factParts = [];

    /** A size the way SpaceSharp writes it: 1,024 to a step, two decimals from KB up. */
    function size(bytes) {
        let value = bytes;
        let unit = 0;
        while (value >= 1024 && unit < units.length - 1) {
            value /= 1024;
            unit++;
        }
        return unit === 0 ? value.toLocaleString() + ' ' + units[0] : value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' ' + units[unit];
    }

    function day(milliseconds) {
        return milliseconds > 0 ? new Date(milliseconds).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' }) : '';
    }

    function cell(row, className, text) {
        const element = document.createElement('td');
        element.className = className;
        element.textContent = text;
        row.appendChild(element);
        return element;
    }

    /** A note's tag: a small square in the tag's color, then the word, which is never left to the color alone. */
    function makeTag(note) {
        const tag = document.createElement('span');
        tag.className = 'tag ' + (note.tag === 'Keep' ? 'keep' : note.tag === 'CanGo' ? 'can-go' : 'ask-first');
        tag.textContent = note.label;
        return tag;
    }

    /** One file or folder as a table row; a folder's row opens and closes it. */
    function makeRow(item, path, depth, parentSize) {
        const row = document.createElement('tr');
        row.dataset.path = JSON.stringify(path);
        row.dataset.depth = String(depth);

        const nameCell = document.createElement('td');
        nameCell.className = 'name';
        nameCell.style.paddingLeft = (8 + depth * 18) + 'px';
        const name = document.createElement('div');
        nameCell.appendChild(name);
        const twist = document.createElement('span');
        twist.className = 'twist';
        twist.textContent = item.folder ? '›' : '';
        name.appendChild(twist);
        const label = document.createElement('span');
        label.className = item.folder ? 'folder' : 'file';
        label.textContent = item.name;
        name.appendChild(label);
        if (item.denied) {
            const note = document.createElement('span');
            note.className = 'note';
            note.textContent = 'could not be read';
            name.appendChild(note);
        }
        if (item.linkedSize > 0) {
            const note = document.createElement('span');
            note.className = 'note';
            note.textContent = 'hard link, counted once elsewhere (' + size(item.linkedSize) + ')';
            name.appendChild(note);
        }
        const noter = document.createElement('button');
        noter.type = 'button';
        noter.className = 'noter quiet';
        noter.textContent = 'Note';
        noter.setAttribute('aria-label', 'Note on ' + item.name);
        // The row opens a folder on a click; the button must not.
        noter.addEventListener('click', event => {
            event.stopPropagation();
            vscode.postMessage({ type: 'note', path });
        });
        name.appendChild(noter);
        row.appendChild(nameCell);
        fillNotes(row, item);

        const share = parentSize > 0 ? item.size / parentSize : 0;
        const bar = document.createElement('td');
        bar.className = 'bar';
        const track = document.createElement('div');
        const fill = document.createElement('div');
        fill.style.width = Math.max(0, Math.min(100, share * 100)) + '%';
        track.appendChild(fill);
        bar.appendChild(track);
        row.appendChild(bar);

        cell(row, 'number', (share * 100).toFixed(1) + '%');
        cell(row, 'number strong', size(item.size));
        cell(row, 'number', item.folder ? item.files.toLocaleString() : '');
        cell(row, 'number dim', day(item.changed));

        if (item.folder) {
            row.classList.add('opens');
            row.tabIndex = 0;
            row.setAttribute('role', 'button');
            row.setAttribute('aria-expanded', 'false');
            const toggle = () => {
                if (row.classList.contains('open')) {
                    close(row);
                } else {
                    row.classList.add('open', 'waiting');
                    row.setAttribute('aria-expanded', 'true');
                    vscode.postMessage({ type: 'children', path, offset: 0 });
                }
            };
            row.addEventListener('click', toggle);
            row.addEventListener('keydown', event => {
                // Only the row's own keys: Enter on the Note button inside it belongs to the button.
                if (event.target === row && (event.key === 'Enter' || event.key === ' ')) {
                    event.preventDefault();
                    toggle();
                }
            });
        }
        return row;
    }

    /** Draws a row's note parts, replacing the ones it has: how many notes are inside a folder, the tag, and the words under the name. */
    function fillNotes(row, item) {
        const name = row.querySelector('td.name > div');
        if (!name) {
            return;
        }
        name.querySelectorAll('.inside, .tag, .words').forEach(part => part.remove());
        const noter = name.querySelector('.noter');
        if (item.notesInside > 0) {
            const inside = document.createElement('span');
            inside.className = 'note inside';
            inside.textContent = item.notesInside === 1 ? '1 note inside' : item.notesInside.toLocaleString() + ' notes inside';
            name.insertBefore(inside, noter);
        }
        if (item.note) {
            name.insertBefore(makeTag(item.note), noter);
            if (item.note.text) {
                const words = document.createElement('div');
                words.className = 'words';
                words.textContent = item.note.text;
                name.appendChild(words);
            }
        }
    }

    /** Writes the line of facts under the title, and the scan's own note under it when the scanned drive or folder has one. */
    function showFacts(count, own) {
        const parts = factParts.slice();
        if (count > 0) {
            parts.push(count === 1 ? '1 note' : count.toLocaleString() + ' notes');
        }
        facts.textContent = parts.join('  ·  ');
        document.getElementById('own-note')?.remove();
        if (own) {
            // A note on the scanned drive or folder itself has no row of its own, so it stands under the facts.
            const line = document.createElement('p');
            line.id = 'own-note';
            line.appendChild(makeTag(own));
            if (own.text) {
                const words = document.createElement('span');
                words.className = 'own-words';
                words.textContent = own.text;
                line.appendChild(words);
            }
            facts.after(line);
        }
    }

    /** Takes a closed folder's rows away, the rows of the folders inside it included. */
    function close(row) {
        const depth = Number(row.dataset.depth);
        while (row.nextElementSibling && Number(row.nextElementSibling.dataset.depth) > depth) {
            row.nextElementSibling.remove();
        }
        row.classList.remove('open', 'waiting');
        row.setAttribute('aria-expanded', 'false');
    }

    /** The row that stands for the items not listed yet; a click brings the next batch. */
    function makeMoreRow(path, depth, offset, left) {
        const row = document.createElement('tr');
        row.dataset.depth = String(depth);
        row.className = 'more opens';
        row.tabIndex = 0;
        const only = document.createElement('td');
        only.colSpan = 6;
        only.style.paddingLeft = (8 + depth * 18 + 16) + 'px';
        only.textContent = 'Show more (' + left.count.toLocaleString() + ' smaller items, ' + size(left.size) + ')';
        row.appendChild(only);
        const load = () => {
            row.classList.add('waiting');
            vscode.postMessage({ type: 'children', path, offset });
        };
        row.addEventListener('click', load);
        row.addEventListener('keydown', event => {
            if (event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                load();
            }
        });
        return row;
    }

    /** Puts a folder's rows under its own row, or after the "show more" row that asked for them. */
    function place(message) {
        const key = JSON.stringify(message.path);
        const depth = message.path.length;
        let after = null;
        if (message.offset > 0) {
            after = Array.from(body.querySelectorAll('tr.more.waiting')).find(row => Number(row.dataset.depth) === depth) || null;
        } else if (depth > 0) {
            after = body.querySelector('tr[data-path=\'' + key.replace(/'/g, '\\\'') + '\']');
            if (!after || !after.classList.contains('open')) {
                return;
            }
            after.classList.remove('waiting');
        }
        const rows = message.rows.map((item, index) => makeRow(item, message.path.concat(message.offset + index), depth, message.parentSize));
        if (message.left.count > 0) {
            rows.push(makeMoreRow(message.path, depth, message.offset + message.rows.length, message.left));
        }
        if (message.offset > 0 && after) {
            after.replaceWith(...rows);
        } else if (after) {
            after.after(...rows);
        } else {
            body.replaceChildren(...rows);
        }
    }

    window.addEventListener('message', event => {
        const message = event.data;
        if (message.type === 'scan') {
            title.textContent = message.info.rootPath;
            const parts = [size(message.size), message.files.toLocaleString() + ' files'];
            if (message.info.scanned > 0) {
                parts.push('scanned ' + new Date(message.info.scanned).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' }));
            }
            if (message.info.freeBytes > 0) {
                parts.push(size(message.info.freeBytes) + ' free on the drive then');
            }
            factParts = parts;
            showFacts(message.notes, message.note);
            vscode.postMessage({ type: 'children', path: [], offset: 0 });
        } else if (message.type === 'children') {
            place(message);
        } else if (message.type === 'notes') {
            // A note was written, changed or removed: the count, and the row with the folders above it, are drawn again.
            showFacts(message.count, message.own);
            for (const change of message.rows) {
                const row = body.querySelector('tr[data-path=\'' + JSON.stringify(change.path) + '\']');
                if (row) {
                    fillNotes(row, change);
                }
            }
        }
    });

    document.getElementById('open').addEventListener('click', () => vscode.postMessage({ type: 'open' }));
    // The Note button beside it is for the scanned drive or folder itself, which has no row.
    document.getElementById('note')?.addEventListener('click', () => vscode.postMessage({ type: 'note', path: [] }));
    vscode.postMessage({ type: 'ready' });
}());
