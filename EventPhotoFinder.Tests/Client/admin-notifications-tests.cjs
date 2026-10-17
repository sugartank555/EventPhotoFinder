const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const script = fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/admin-notifications.js'), 'utf8');
const settle = async () => { for (let i = 0; i < 30; i++) await Promise.resolve(); };
function deferred() { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b; }); return { promise, resolve, reject }; }
function boot(requestId = '') {
    const events = {}, windowEvents = {}, hooks = {}, timers = new Map(), calls = [];
    let counts = { unreadMessages: 0, newRegistrations: 0 }, next, nextRead, timerId = 0;
    const badges = ['messages', 'registrations'].map(kind => ({ dataset: { sidebarCount: kind }, hidden: true, textContent: '', setAttribute(key, value) { this[key] = value; } }));
    const connection = {
        state: 'Connected',
        on(name, fn) { hooks[name] = fn; }, onreconnecting(fn) { hooks.reconnecting = fn; }, onclose(fn) { hooks.close = fn; },
        invoke(name, ...args) {
            calls.push({ name, args });
            if (name === 'ReadRegistration') { if (nextRead) { const p = nextRead; nextRead = null; return p; } return Promise.resolve(); }
            if (next) { const p = next; next = null; return p; }
            return Promise.resolve({ ...counts });
        }
    };
    const document = { visibilityState: 'visible', querySelector() { return { dataset: { registrationId: requestId } }; }, querySelectorAll() { return badges; }, addEventListener(name, fn) { events[name] = fn; } };
    const window = { CDAdminChatConnection: connection, addEventListener(name, fn) { windowEvents[name] = fn; } };
    const app = { document, window, events, windowEvents, hooks, calls, badges, connection, timers,
        counts(value) { counts = value; }, defer(value) { next = value.promise; }, deferRead(value) { nextRead = value.promise; },
        start() { vm.runInNewContext(script, { document, window, queueMicrotask, setTimeout(fn) { timers.set(++timerId, fn); return timerId; }, clearTimeout(id) { timers.delete(id); } }); } };
    return app;
}
(async () => {
    const app = boot(); app.counts({ unreadMessages: 103, newRegistrations: 2 }); app.start(); await settle();
    assert.equal(app.badges[0].textContent, '99+'); assert.equal(app.badges[0].hidden, false);
    assert.match(app.badges[0]['aria-label'], /103 tin nhắn/);
    assert.equal(app.badges[1].textContent, '2');
    app.counts({ unreadMessages: 0, newRegistrations: 0 }); app.hooks.AdminNotificationsChanged(); await settle();
    assert.ok(app.badges.every(b => b.hidden), 'reading in another tab hides zero counters');
    const wait = deferred(); app.defer(wait); app.hooks.MessageReceived(); app.hooks.MessageReceived();
    app.counts({ unreadMessages: 3, newRegistrations: 1 });
    wait.resolve({ unreadMessages: 1, newRegistrations: 0 }); await settle();
    assert.equal(app.badges[0].textContent, '3', 'events during a request trigger a fresh absolute snapshot');
    app.hooks.MessageReceived(); await settle(); assert.equal(app.badges[0].textContent, '3', 'repeated delivery never increments counts locally');

    const stale = deferred(); app.defer(stale); app.hooks.MessageReceived();
    app.windowEvents.pagehide(); app.counts({ unreadMessages: 6, newRegistrations: 2 }); app.windowEvents.pageshow({ persisted: true });
    stale.resolve({ unreadMessages: 90, newRegistrations: 90 }); await settle();
    assert.equal(app.badges[0].textContent, '6', 'a pending pre-navigation response cannot overwrite restored state');
    app.document.visibilityState = 'hidden'; app.events.visibilitychange();
    const previous = app.calls.length; app.hooks.MessageReceived(); await settle();
    assert.equal(app.calls.length, previous, 'hidden pages do not fetch');
    app.document.visibilityState = 'visible'; app.events.visibilitychange(); await settle(); assert.ok(app.calls.length > previous);

    const failed = deferred(); app.defer(failed); app.hooks.MessageReceived(); failed.reject(new Error('offline')); await settle();
    assert.equal(app.timers.size, 1, 'a failed refresh schedules bounded retry');
    app.windowEvents.pagehide(); assert.equal(app.timers.size, 0, 'navigation cancels retries');
    app.connection.state = 'Disconnected'; app.hooks.close(); app.windowEvents.pageshow();
    const beforeReconnect = app.calls.length;
    app.connection.state = 'Connected'; app.events['admin-chat-ready']({ detail: app.connection }); await settle();
    assert.ok(app.calls.length > beforeReconnect, 'reconnection restores counts');

    const detail = boot('42'); const read = deferred(); detail.deferRead(read); detail.start();
    detail.events['admin-chat-ready']({ detail: detail.connection }); await settle();
    assert.equal(detail.calls.filter(c => c.name === 'ReadRegistration').length, 1, 'duplicate ready events share the pending read');
    read.resolve(); await settle(); detail.events.visibilitychange(); await settle();
    assert.equal(detail.calls.filter(c => c.name === 'ReadRegistration').length, 1, 'an already-read detail is not repeatedly acknowledged');
    const background = boot('43'); background.document.visibilityState = 'hidden'; background.start(); await settle();
    assert.equal(background.calls.length, 0, 'background details do not mark orders read');
    background.document.visibilityState = 'visible'; background.events.visibilitychange(); await settle();
    assert.equal(background.calls.filter(c => c.name === 'ReadRegistration').length, 1);

    let built = 0;
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/admin-chat-presence.js'), 'utf8'), {
        document: { querySelector() { return {}; } }, window: { signalR: {} }, signalR: { HubConnectionBuilder() { built++; } }
    });
    assert.equal(built, 0, 'an embedded chat prevents a second presence connection');
    console.log('PASS: live counters, duplicate events, pending snapshots, visibility, reconnect, per-order reads and socket reuse');
})().catch(error => { console.error(error); process.exitCode = 1; });
