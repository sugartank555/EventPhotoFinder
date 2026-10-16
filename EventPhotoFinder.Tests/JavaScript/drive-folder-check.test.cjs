const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

function setup(invoke) {
    function element() {
        return { value: '', dataset: {}, listeners: {}, attributes: {}, hidden: false,
            addEventListener(name, fn) { this.listeners[name] = fn; },
            setAttribute(name, value) { this.attributes[name] = value; }, focus() {} };
    }
    const panel = element(), form = element(), input = element(), submit = element();
    const status = element(), icon = element(), message = element(), retry = element();
    panel.dataset.hubUrl = '/hubs/drive-folder';
    panel.closest = () => form;
    form.querySelector = selector => selector.includes('LinkThuMucDrive') ? input : submit;
    panel.querySelector = selector => ({ '[data-drive-status]': status, '[data-drive-icon]': icon,
        '[data-drive-message]': message, '[data-drive-retry]': retry })[selector];
    const timers = new Map(); let nextTimer = 0;
    const connection = { state: 'Disconnected',
        async start() { this.state = 'Connected'; }, invoke,
        async stop() { this.state = 'Disconnected'; }, onreconnecting() {}, onreconnected() {} };
    class Builder { withUrl() { return this; } withAutomaticReconnect() { return this; } build() { return connection; } }
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/drive-folder-check.js'), 'utf8'), {
        document: { querySelector: () => panel }, window: { addEventListener() {} },
        signalR: { HubConnectionBuilder: Builder, HubConnectionState: { Disconnected: 'Disconnected', Connected: 'Connected' } },
        setTimeout(fn) { timers.set(++nextTimer, fn); return nextTimer; }, clearTimeout(id) { timers.delete(id); }
    });
    return { panel, input, submit, icon, message, retry, form,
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
