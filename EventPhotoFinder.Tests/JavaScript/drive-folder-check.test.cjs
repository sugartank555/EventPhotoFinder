const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

function setup(invoke, withPicker = false) {
    function element() {
        return { value: '', dataset: {}, listeners: {}, attributes: {}, hidden: false, children: [],
            addEventListener(name, fn) { this.listeners[name] = fn; },
            append(...children) { this.children.push(...children); },
            replaceChildren(...children) { this.children = children; },
            setAttribute(name, value) { this.attributes[name] = value; }, focus() {} };
    }
    const panel = element(), form = element(), input = element(), submit = element();
    const status = element(), icon = element(), message = element(), retry = element();
    const picker = withPicker ? element() : null, rootChoice = element(), folderList = element(), folderMessage = element(), more = element(), count = element();
    rootChoice.checked = true;
    if (picker) picker.querySelector = selector => ({ '[data-drive-root]': rootChoice, '[data-drive-folder-list]': folderList,
        '[data-drive-folders-message]': folderMessage, '[data-drive-folders-more]': more, '[data-drive-selection-count]': count })[selector];
    panel.dataset.hubUrl = '/hubs/drive-folder';
    panel.closest = () => form;
    form.querySelector = selector => selector.includes('LinkThuMucDrive') ? input : selector === '[type="submit"]' ? submit : selector === '[data-drive-folders]' ? picker : null;
    panel.querySelector = selector => ({ '[data-drive-status]': status, '[data-drive-icon]': icon,
        '[data-drive-message]': message, '[data-drive-retry]': retry })[selector];
    const timers = new Map(); let nextTimer = 0;
    const connection = { state: 'Disconnected',
        async start() { this.state = 'Connected'; }, invoke,
        async stop() { this.state = 'Disconnected'; }, onreconnecting() {}, onreconnected() {} };
    class Builder { withUrl() { return this; } withAutomaticReconnect() { return this; } build() { return connection; } }
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/drive-folder-check.js'), 'utf8'), {
        document: { querySelector: () => panel, createElement: element }, window: { addEventListener() {} },
        signalR: { HubConnectionBuilder: Builder, HubConnectionState: { Disconnected: 'Disconnected', Connected: 'Connected' } },
        setTimeout(fn) { timers.set(++nextTimer, fn); return nextTimer; }, clearTimeout(id) { timers.delete(id); }
    });
    return { panel, input, submit, icon, message, retry, form, picker, rootChoice, folderList, folderMessage, more,
        change(link) { input.value = link; input.listeners.input(); },
        async flush() { for (const [id, fn] of timers) { timers.delete(id); fn(); } await new Promise(setImmediate); } };
}

test('rapid edits check only the final link and show a successful tick', async () => {
    const calls = [];
    const ui = setup(async (_, link) => { calls.push(link); return { status: 'public', message: 'Accessible' }; });
    ui.change('old'); ui.change('latest');
    assert.equal(ui.submit.disabled, true);
    await ui.flush();
    assert.deepEqual(calls, ['latest']);
    assert.equal(ui.panel.dataset.state, 'public');
    assert.equal(ui.icon.textContent, '✓');
    assert.equal(ui.submit.disabled, false);
});

test('child folders paginate, preserve choices and clear them when parent link changes', async () => {
    const ui = setup(async (method, link, token) => method === 'CheckFolder' ? { status: 'public', message: 'Public' }
        : { folders: [{ id: token ? 'b' : 'a', name: token ? 'Máy B' : '<img src=x>' }], nextPageToken: token ? null : 'next' }, true);
    ui.change('parent'); await ui.flush();
    assert.equal(ui.folderList.children[0].children[0].children[1].children[1].textContent, '<img src=x>');
    const box = ui.folderList.children[0].children[0].children[0]; box.checked = true; box.listeners.change();
    ui.rootChoice.checked = false; ui.rootChoice.listeners.change();
    assert.equal(ui.submit.disabled, false);
    assert.equal(ui.picker.children[0].children[0].value, 'a');
    ui.more.listeners.click(); await ui.flush();
    assert.equal(ui.folderList.children.length, 2);
    assert.equal(ui.more.hidden, true);
    box.checked = false; box.listeners.change();
    assert.equal(ui.submit.disabled, true);
    ui.change('different-parent');
    assert.equal(ui.picker.children[0].children.length, 0);
    assert.equal(ui.rootChoice.checked, true);
});

test('opening folders reads successive levels until a leaf and posts its verified ancestry', async () => {
    const calls = [];
    const ui = setup(async (method, link) => {
        if (method === 'CheckFolder') return { status: 'public', message: 'Public' };
        calls.push(link);
        const id = link.match(/\/folders\/([^?]+)/)?.[1];
        return { folders: id === 'parent' ? [{ id: 'child', name: 'SOCIAL', resourceKey: 'child-key' }]
            : id === 'child' ? [{ id: 'leaf', name: 'Ảnh cuối' }] : [], nextPageToken: null };
    }, true);
    ui.change('https://drive.google.com/drive/folders/parent'); await ui.flush();
    const child = ui.folderList.children[0];
    child.children[0].children[1].listeners.click(); await ui.flush();
    assert.equal(calls[1], 'https://drive.google.com/drive/folders/child?resourcekey=child-key');
    const leaf = child.children[1].children[1].children[0];
    const leafBox = leaf.children[0].children[0]; leafBox.checked = true; leafBox.listeners.change(); await ui.flush();
    assert.match(leaf.children[1].children[0].textContent, /Đã đến thư mục cuối/);
    const fields = ui.picker.children[0].children;
    assert.equal(fields.find(x => x.name === 'SelectedDriveFolderIds').value, 'leaf');
    assert.equal(fields.find(x => x.name === 'SelectedDriveFolderPaths').value, 'parent/child/leaf');
    const previous = calls.length;
    child.children[0].children[1].listeners.click();
    child.children[0].children[1].listeners.click(); await ui.flush();
    assert.equal(calls.length, previous, 'reopening an already loaded folder does not request it again');
});

test('a stale success cannot approve a new private link', async () => {
    let complete;
    const ui = setup((_, link) => link === 'old' ? new Promise(resolve => { complete = resolve; })
        : Promise.resolve({ status: 'inaccessible', message: 'Please enable sharing' }));
    ui.change('old'); await ui.flush();
    ui.change('new');
    complete({ status: 'public', message: 'Old link success' });
    await new Promise(setImmediate);
    assert.equal(ui.panel.dataset.state, 'checking');
    assert.equal(ui.submit.disabled, true);
    await ui.flush();
    assert.equal(ui.panel.dataset.state, 'inaccessible');
    assert.equal(ui.submit.disabled, true);
    let blocked = false;
    ui.form.listeners.submit({ preventDefault() { blocked = true; } });
    assert.equal(blocked, true);
});

test('socket failures allow server verification and an explicit retry', async () => {
    const ui = setup(async () => { throw new Error('offline'); });
    ui.change('link'); await ui.flush();
    assert.equal(ui.panel.dataset.state, 'error');
    assert.equal(ui.submit.disabled, false);
    assert.equal(ui.retry.hidden, false);
    ui.change('');
    assert.equal(ui.panel.dataset.state, 'idle');
    assert.equal(ui.icon.textContent, '○');
});
