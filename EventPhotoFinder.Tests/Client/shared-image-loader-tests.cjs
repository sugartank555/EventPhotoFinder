const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const code = fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/shared-image-loader.js'), 'utf8');
function boot(mobile = true) {
    const events = {}, timers = new Map(), requests = []; let timerId = 0, observer;
    class Img {
        constructor(id) { this.dataset = { photoSrc: '/photo/' + id }; this.listeners = {}; }
        addEventListener(type, fn) { (this.listeners[type] ||= new Set()).add(fn); }
        removeEventListener(type, fn) { this.listeners[type]?.delete(fn); }
        emit(type) { for (const fn of [...(this.listeners[type] || [])]) fn(); }
        dispatchEvent(event) { this.emit(event.type); }
        closest() { return { classList: { add() {} } }; }
        set src(url) { this.url = url; requests.push(url); }
        removeAttribute() { delete this.url; }
    }
    const images = Array.from({ length: 12 }, (_, i) => new Img(i));
    class Observer { constructor(fn) { this.fn = fn; observer = this; } observe() {} unobserve() {} }
    const window = { matchMedia: () => ({ matches: mobile }), addEventListener(type, fn) { events[type] = fn; } };
    vm.runInNewContext(code, { window, document: { querySelector: () => ({ querySelectorAll: () => images }) },
        IntersectionObserver: Observer, Event: class { constructor(type) { this.type = type; } },
        setTimeout(fn, ms) { timers.set(++timerId, { fn, ms }); return timerId; }, clearTimeout(id) { timers.delete(id); } });
    const visible = imgs => observer.fn(imgs.map(target => ({ target, isIntersecting: true })));
    const runDelay = ms => { for (const [id, task] of [...timers]) if (task.ms === ms) { timers.delete(id); task.fn(); } };
    return { images, window, events, timers, requests, visible, runDelay };
}
const app = boot();
app.visible(app.images);
assert.equal(app.requests.length, 0, 'rapid reload before the startup delay creates no image requests');
app.runDelay(250);
assert.equal(app.requests.length, 3, 'mobile only starts three image requests concurrently');
app.images[0].emit('load');
assert.equal(app.requests.length, 4, 'completion frees exactly one slot');
app.events.pagehide();
assert.equal(app.timers.size, 0, 'navigation clears all timers');
assert.equal(app.images.filter(i => i.url).length, 1, 'navigation cancels unfinished sources but preserves completed photos');
const count = app.requests.length;
app.images[1].emit('error'); app.visible(app.images);
assert.equal(app.requests.length, count, 'late callbacks cannot restart requests on an abandoned document');
app.events.pageshow({ persisted: true }); app.runDelay(250);
assert.equal(app.requests.length, count + 3, 'back/forward restores a bounded queue');
const fresh = boot();
fresh.visible([fresh.images[0], fresh.images[1]]); fresh.runDelay(250);
assert.equal(fresh.requests.length, 2, 'offscreen images create no requests');
fresh.runDelay(20000);
assert.equal(fresh.requests.length, 2, 'timeout does not cause automatic retry storms');
fresh.window.SharedImageLoader.schedule(fresh.images[0], '/photo/0?retry=1');
assert.equal(fresh.requests.length, 3, 'an explicit retry re-enters the bounded queue');
fresh.window.SharedImageLoader.schedule(fresh.images[0], '/photo/0?retry=1');
assert.equal(fresh.requests.length, 3, 'unchanged snapshots do not issue duplicate requests');
const desktop = boot(false); desktop.visible(desktop.images); desktop.runDelay(250);
assert.equal(desktop.requests.length, 6, 'desktop queue is bounded too');
const immediateReload = boot(); immediateReload.events.pagehide(); immediateReload.runDelay(250);
assert.equal(immediateReload.requests.length, 0);
console.log('PASS: image concurrency, rapid reload cancellation, late events, timeout, retry, visibility and back/forward restore');
