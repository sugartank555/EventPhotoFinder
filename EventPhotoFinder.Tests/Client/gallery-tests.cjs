const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const repo = path.resolve(__dirname, '../..');
function element() {
    return { dataset: {}, attrs: {}, listeners: {}, children: [], hidden: false,
        addEventListener(name, fn) { this.listeners[name] = fn; },
        setAttribute(name, value) { this.attrs[name] = value; },
        getAttribute(name) { return this.attrs[name]; },
        append(item) { this.children.push(item); },
        replaceChildren(...items) { this.children = items; },
        querySelector(selector) { return selector === 'button' ? this.children[0] || null : null; },
        focus() {}, showModal() { this.open = true; }, close() { this.open = false; }
    };
}
(async () => {
    const feedback = element(), image = element(), gallery = element();
    gallery.dataset = { pending: 'true', total: '86', completed: '42', sharedProgressUrl: '/progress' };
    gallery.querySelector = () => feedback;
    gallery.children = [image];
    const timers = [];
    let reloads = 0, polls = 0;
    vm.runInNewContext(fs.readFileSync(path.join(repo, 'EventPhotoFinder/wwwroot/js/album-chia-se.js'), 'utf8'), {
        document: { hidden: false, querySelector: () => gallery, createElement: () => element() },
        location: { reload() { reloads++; } },
        setTimeout(fn) { timers.push(fn); },
        fetch: async () => ({ ok: true, headers: { get: () => 'application/json' },
            json: async () => ({ total: 87 + polls, completed: 43 + polls++, pending: polls < 12 }) })
    });
    while (timers.length) await timers.shift()();
    assert.equal(polls, 12);
    assert.equal(reloads, 0, 'polling must never automatically reload slow images');
    assert.equal(gallery.children[0], image, 'existing image node must survive updates');
    assert.equal(feedback.children.length, 1, 'refresh button must not be rebuilt on every poll');
    feedback.children[0].listeners.click();
    assert.equal(reloads, 1, 'explicit refresh must still work');
    console.log('PASS: shared polling preserves image nodes, stops on completion and only reloads on click');

    const ids = Object.fromEntries(['photo-viewer','viewer-download','viewer-stage','viewer-loading','viewer-counter','viewer-name','viewer-prev','viewer-next','viewer-close'].map(id => [id, element()]));
    ids['viewer-download'].dataset.downloadAllowed = 'false';
    const photo = Object.assign(element(), { href: 'https://photos.test/photo/1', dataset: { photoName: 'photo.jpg' } });
    const events = {};
    vm.runInNewContext(fs.readFileSync(path.join(repo, 'EventPhotoFinder/wwwroot/js/tho-anh.js'), 'utf8'), {
        document: { body: { classList: { add() {}, remove() {} } },
            getElementById: id => ids[id] || null, querySelector: () => null,
            querySelectorAll: selector => selector === '[data-lightbox]' ? [photo] : [],
            addEventListener(name, fn) { events[name] = fn; } },
        matchMedia: () => ({ matches: true, addEventListener() {} }),
        Image: class { addEventListener() {} }, URL, location: { href: 'https://photos.test/album' }
    });
    events.click({ target: { closest: () => photo }, preventDefault() {} });
    assert.equal(ids['viewer-stage'].children[0].src, photo.href);
    assert.equal(ids['viewer-download'].hidden, true, 'shared download permission must remain respected');
    console.log('PASS: public viewer opens without private studio controls and preserves download permission');
})().catch(error => { console.error(error); process.exitCode = 1; });
