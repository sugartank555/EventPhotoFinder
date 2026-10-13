const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
let requests = 0;
class Element {
    constructor(tag = 'div') { this.tag = tag; this.dataset = {}; this.children = []; this.attrs = {}; this.listeners = {}; this.className = ''; this.complete = false; this.naturalWidth = 0; }
    get classList() { return { add: (...names) => { this.className += ' ' + names.join(' '); }, remove: (...names) => { this.className = this.className.split(' ').filter(n => !names.includes(n)).join(' '); } }; }
    get src() { return this.attrs.src; } set src(value) { this.attrs.src = value; requests++; }
    setAttribute(name, value) { this.attrs[name] = value; }
    getAttribute(name) { return this.attrs[name]; }
    addEventListener(name, listener) { (this.listeners[name] ||= []).push(listener); }
    emit(name) { for (const listener of this.listeners[name] || []) listener(); }
    append(child) { child.parent = this; this.children.push(child); }
    remove() { this.parent.children = this.parent.children.filter(c => c !== this); }
    matches(selector) { return selector[0] === '.' ? this.className.split(' ').includes(selector.slice(1)) : selector[0] === '[' ? selector === '[data-image-retry]' ? this.dataset.imageRetry !== undefined : this.dataset.matchSelect !== undefined : this.tag === selector; }
    closest(selector) { return this.matches(selector) ? this : this.parent?.closest(selector); }
    querySelector(selector) { return this.children.find(c => c.matches(selector)) || this.children.map(c => c.querySelector(selector)).find(Boolean) || null; }
}
const gallery = new Element(), grid = new Element(); grid.className = 'photo-grid'; gallery.append(grid);
const tile = new Element(); tile.dataset.photoId = '1'; tile.className = 'photo-tile'; grid.append(tile);
const original = new Element('img'); original.src = '/photo/1?v=a'; tile.append(original);
const window = {};
vm.runInNewContext(fs.readFileSync(path.resolve(__dirname, '../../EventPhotoFinder/wwwroot/js/photo-gallery.js'), 'utf8'), {
    window, document: { querySelectorAll: () => [original], createElement: tag => new Element(tag), getElementById: () => null }, URL, Date, location: { href: 'https://photos.test/album' }
});
const photos = Array.from({ length: 48 }, (_, i) => ({ id: i + 1, ten: `${i}.jpg`, url: `/photo/${i + 1}?v=a`, xemUrl: `/detail/${i + 1}`, gocUrl: `/original/${i + 1}`, gocSanSang: true, chonBia: true, trangThai: 'ready' }));
window.EventPhotoGallery.update(gallery, photos);
assert.equal(tile.querySelector('img'), original, 'first snapshot preserves the server-rendered image');
assert.equal(requests, 48, 'one request per thumbnail, including initial image');
assert.equal(grid.children[8].querySelector('img').loading, 'lazy');
window.EventPhotoGallery.update(gallery, photos);
assert.equal(requests, 48, 'unchanged progress never repeats image requests');
assert.equal(grid.children[0], tile, 'no reordering or scroll-anchor replacement');
original.emit('error');
assert.equal(requests, 48, 'failed image does not auto-retry on every poll');
window.EventPhotoGallery.update(gallery, photos);
assert.equal(requests, 48);
const retry = tile.querySelector('[data-image-retry]'); assert.ok(retry);
retry.emit('click'); assert.equal(requests, 49); assert.match(original.src, /retry=/);
original.emit('load'); assert.equal(tile.querySelector('[data-image-retry]'), null);
photos[1].url = '/photo/2?v=b'; window.EventPhotoGallery.update(gallery, photos);
assert.equal(requests, 50, 'a source revision refreshes only the changed photo');
assert.equal(grid.children.length, 48);
console.log('PASS: progressive gallery preserves nodes and scroll order, bounds DOM, lazy-loads, refreshes one revision and retries only on click');
