const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const source = fs.readFileSync(path.resolve(__dirname, '../../EventPhotoFinder/wwwroot/js/home-motion.js'), 'utf8');

function boot({ desktop = true, reduced = false, gsap = true, lenis = true, home = true } = {}) {
    const instances = [], observers = [], listeners = {};
    const media = value => ({ matches: value, callbacks: [], addEventListener(_type, callback) { this.callbacks.push(callback); },
        change(value) { this.matches = value; this.callbacks.forEach(callback => callback({ matches: value })); } });
    const desktopMedia = media(desktop), reducedMedia = media(reduced);
    const page = { dataset: {}, classList: { contains: () => false, add() {}, remove() {} },
        querySelectorAll: () => [], addEventListener(type, callback) { listeners['page:' + type] = callback; } };
    class TestLenis {
        constructor(options) { this.options = options; this.destroyed = false; instances.push(this); }
        on() {} destroy() { this.destroyed = true; } stop() { this.stopped = true; } start() { this.stopped = false; }
        scrollTo(target, options) { this.target = target; this.scrollOptions = options; }
    }
    class Observer {
        constructor() { observers.push(this); } disconnect() {} observe() {} unobserve() {}
    }
    const window = { matchMedia: query => query.includes('reduced') ? reducedMedia : desktopMedia,
        addEventListener(type, callback) { listeners[type] = callback; }, innerHeight: 900, scrollY: 250 };
    if (lenis) window.Lenis = TestLenis;
    if (gsap) window.gsap = { set() {}, to() { throw new Error('No targets should animate in this lifecycle fixture.'); }, killTweensOf() {} };
    window.IntersectionObserver = Observer;
    vm.runInNewContext(source, { window, document: { querySelector: () => home ? page : null }, IntersectionObserver: Observer,
        requestAnimationFrame: () => { throw new Error('Offscreen photos should not create a RAF.'); }, cancelAnimationFrame() {}, URL });
    return { window, page, instances, observers, listeners, desktopMedia, reducedMedia };
}

const desktop = boot();
assert.equal(desktop.page.dataset.homeScroll, 'inertia');
const target = { scrollIntoView() { throw new Error('A Lenis anchor must not jump natively first.'); } };
desktop.window.CDShotHomeMotion.scrollTo(target);
assert.equal(desktop.instances[0].target, target);
desktop.window.CDShotHomeMotion.pause();
assert.equal(desktop.instances[0].stopped, true);
desktop.window.CDShotHomeMotion.resume();
assert.equal(desktop.instances[0].stopped, false);
assert.equal(desktop.instances[0].options.prevent({ closest: () => ({}) }), true);
assert.equal(desktop.instances[0].options.prevent({ closest: () => null }), false);
desktop.reducedMedia.change(true);
assert.equal(desktop.instances[0].destroyed, true);
assert.equal(desktop.page.dataset.homeScroll, 'native');
const originalCount = desktop.instances.length;
desktop.desktopMedia.change(false); desktop.desktopMedia.change(true);
assert.equal(desktop.instances.length, originalCount, 'Reduced motion must keep native scrolling even after resizing.');
desktop.reducedMedia.change(false);
assert.equal(desktop.page.dataset.homeScroll, 'inertia');
desktop.listeners.pagehide();
assert.equal(desktop.instances.at(-1).destroyed, true);
desktop.listeners.pageshow({ persisted: true });
assert.equal(desktop.instances.at(-1).destroyed, false);

for (const settings of [{ desktop: false }, { reduced: true }, { lenis: false }]) {
    const app = boot(settings);
    assert.equal(app.instances.length, 0);
    assert.equal(app.page.dataset.homeScroll, 'native');
    let scrolled = false, focused = false;
    app.window.CDShotHomeMotion.scrollTo({ scrollIntoView() { scrolled = true; } }, { focus() { focused = true; } });
    assert.equal(scrolled, true); assert.equal(focused, true);
}
assert.equal(boot({ reduced: true }).observers.length, 0, 'Reduced motion must not hide content for later reveals.');
assert.equal(boot({ gsap: false }).window.CDShotHomeMotion.animationsEnabled, false);
assert.equal(boot({ home: false }).instances.length, 0, 'Other pages must not initialize Lenis.');
console.log('Motion checks passed: desktop/native selection, reduced-motion changes, menu pause, modal exclusion, anchor fallback and BFCache lifecycle.');
