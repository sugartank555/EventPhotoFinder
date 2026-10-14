const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
function boot() {
    const events = {}, timers = new Map(), callbacks = {}; let id = 0, starts = 0, connected = 0, errors = 0, finishStop;
    const connection = { state:'Disconnected',
        async start() { starts++; this.state = 'Connected'; },
        stop() { this.state = 'Disconnecting'; return new Promise(resolve => finishStop = () => { this.state = 'Disconnected'; callbacks.close(); resolve(); }); },
        onreconnecting(fn) { callbacks.reconnecting = fn; }, onreconnected(fn) { callbacks.reconnected = fn; }, onclose(fn) { callbacks.close = fn; } };
    const window = { addEventListener(type, fn) { events[type] = fn; } };
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/chat-connection-lifecycle.js'), 'utf8'), {
        window, setTimeout(fn) { timers.set(++id, fn); return id; }, clearTimeout(key) { timers.delete(key); }
    });
    const lifecycle = window.ChatConnectionLifecycle.attach(connection, { connected(){ connected++; }, error(){ errors++; } });
    return { connection, events, timers, callbacks, lifecycle, get starts(){return starts;}, get connected(){return connected;}, get errors(){return errors;},
        finishStop: () => finishStop(), tick() { for (const [key, fn] of [...timers]) { timers.delete(key); fn(); } } };
}
const settle = async () => { for (let i=0;i<10;i++) await Promise.resolve(); };
(async () => {
    const app = boot(); await settle(); assert.equal(app.starts,1); assert.equal(app.connected,1);
    app.events.pagehide(); assert.equal(app.lifecycle.isActive(),false);
    app.callbacks.close(); app.callbacks.reconnected(); assert.equal(app.timers.size,0); assert.equal(app.connected,1);
    app.events.pageshow({persisted:true}); app.events.pageshow({persisted:true});
    assert.equal(app.timers.size,1,'restore creates one retry timer'); app.tick(); await settle();
    assert.equal(app.starts,1,'restore waits until old socket is closed');
    app.finishStop(); await settle(); app.tick(); await settle(); assert.equal(app.starts,2);
    assert.equal(app.connected,2); app.events.online(); app.tick(); await settle(); assert.equal(app.starts,2,'online event cannot open a second connected socket');
    app.connection.state='Disconnected'; app.callbacks.close(); app.callbacks.close(); assert.equal(app.timers.size,1);
    app.events.pagehide(); assert.equal(app.timers.size,0,'reload cancels retry timers'); app.finishStop(); await settle();
    const rapid = boot(); rapid.events.pagehide(); rapid.finishStop(); await settle();
    assert.equal(rapid.starts,0,'navigation before initial start prevents a background connection');
    console.log('PASS: socket shutdown, rapid reload, pending-stop race, late callbacks, retry deduplication and Back restore');
})().catch(error => {console.error(error);process.exitCode=1;});
