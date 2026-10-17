const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const settle = async () => { for (let i = 0; i < 30; i++) await Promise.resolve(); };
(async () => {
    const listeners = {}, documentEvents = {}, hooks = {}, reads = [];
    const node = () => ({ value: '', disabled: false, hidden: false, children: [], dataset: {}, scrollTop: 500, scrollHeight: 1000, clientHeight: 500,
        append(...items) { this.children.push(...items); }, replaceChildren() { this.children = []; }, setAttribute() {}, focus() {}, addEventListener(name, fn) { this.listeners ??= {}; this.listeners[name] = fn; } });
    const elements = Object.fromEntries(['chat-messages', 'chat-conversations', 'chat-search', 'chat-title', 'chat-status', 'chat-error', 'chat-content', 'chat-send', 'chat-older', 'chat-form'].map(id => [id, node()]));
    let hiddenPanel = false, panelTop = 100;
    elements['chat-messages'].getBoundingClientRect = () => ({ top: panelTop, bottom: panelTop + 500, left: 0, right: 800 });
    const root = { dataset: { admin: 'true', userId: '3', photographerId: '1', hubUrl: '/hubs/chat' }, querySelector() { return { value: 'token' }; }, closest(selector) { return selector === '[hidden]' && hiddenPanel ? {} : null; } };
    const message = id => ({ id, thoAnhId: 1, nguoiGuiId: 1, tenNguoiGui: 'A', noiDung: 'Tin', tuQuanTriVien: false, ngayGui: '2026-10-17T08:00:00Z' });
    const connection = { state: 'Connected', on(name, fn) { hooks[name] = fn; },
        async invoke(name, ...args) {
            if (name === 'Conversations') return [];
            if (name === 'History') return [message(1)];
            if (name === 'ReadConversation') { reads.push(args); return; }
            throw new Error(`Unexpected ${name}`);
        }
    };
    const document = { visibilityState: 'visible', querySelector() { return root; }, getElementById(id) { return elements[id]; }, createElement() { return node(); },
        addEventListener(name, fn) { documentEvents[name] = fn; }, dispatchEvent() {} };
    class Builder { withUrl() { return this; } withAutomaticReconnect() { return this; } build() { return connection; } }
    const window = { signalR: {}, innerHeight: 768, innerWidth: 1024, addEventListener(name, fn) { listeners[name] = fn; }, ChatConnectionLifecycle: { attach(c, callbacks) { listeners.connected = callbacks.connected; Promise.resolve().then(callbacks.connected); return { isActive() { return true; } }; } } };
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/chat.js'), 'utf8'), {
        window, document, signalR: { HubConnectionBuilder: Builder }, CustomEvent: class {}, setTimeout, clearTimeout
    });
    await settle(); assert.equal(reads.length, 1); assert.deepEqual([...reads[0]], [1, 1]);
    assert.equal(window.CDAdminChatConnection, connection, 'notifications share the existing connection');
    document.visibilityState = 'hidden'; hooks.MessageReceived(message(2)); await settle(); assert.equal(reads.length, 1);
    document.visibilityState = 'visible'; documentEvents.visibilitychange(); await settle(); assert.deepEqual([...reads.at(-1)], [1, 2]);
    elements['chat-messages'].scrollTop = 0; hooks.MessageReceived(message(3)); await settle(); assert.equal(reads.length, 2, 'reading older history does not clear new-message alerts');
    elements['chat-messages'].scrollTop = 500; elements['chat-messages'].listeners.scroll(); await settle(); assert.deepEqual([...reads.at(-1)], [1, 3]);
    elements['chat-messages'].listeners.scroll(); await settle(); assert.equal(reads.length, 3, 'repeated scrolling does not repeat read acknowledgements');
    hiddenPanel = true; hooks.MessageReceived(message(4)); await settle(); assert.equal(reads.length, 3, 'a closed inline chat cannot mark messages read');
    hiddenPanel = false; panelTop = 1000; hooks.MessageReceived(message(5)); await settle(); assert.equal(reads.length, 3, 'a chat below the visible part of a request detail does not mark messages read');
    panelTop = 100; listeners.scroll(); await settle(); assert.deepEqual([...reads.at(-1)], [1, 5]);
    console.log('PASS: chat acknowledges only visible latest messages, preserves scrolled-back unread state and reuses its socket');
})().catch(error => { console.error(error); process.exitCode = 1; });
