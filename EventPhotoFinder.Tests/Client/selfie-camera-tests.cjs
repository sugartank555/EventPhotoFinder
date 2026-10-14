const { test } = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const source = fs.readFileSync('EventPhotoFinder/wwwroot/js/selfie-camera.js', 'utf8');
function setup(getUserMedia, secure = true) {
    class Element {
        constructor() { this.handlers = {}; this.hidden = false; }
        addEventListener(name, action) { (this.handlers[name] ||= []).push(action); }
        async emit(name) { for (const action of this.handlers[name] || []) await action(); }
        dispatchEvent(event) { this.emit(event.type); }
        removeAttribute(name) { delete this[name]; }
        showModal() { this.open = true; }
        close() { this.open = false; this.emit('close'); }
        play() { return Promise.resolve(); }
        click() { this.clicked = true; }
    }
    const elements = Object.fromEntries(['open','close','status','capture','retake','use','upload','selection','dialog','video','img','input'].map(key => [key, new Element()]));
    elements.video.videoWidth = 1920; elements.video.videoHeight = 1080;
    const form = { querySelector: () => elements.input };
    const control = { closest: () => form, querySelector: selector => elements[selector.match(/data-camera-(\w+)/)?.[1] || selector] };
    const document = new Element(); document.querySelectorAll = () => [control];
    let encoded, revoked = 0;
    document.createElement = () => ({ getContext: () => ({ drawImage() {} }), toBlob(callback, type, quality) { encoded = { type, quality }; callback({ type }); } });
    const window = new Element(); window.isSecureContext = secure;
    class Transfer { constructor() { this.files = []; this.items = { add: file => this.files.push(file) }; } }
    vm.runInNewContext(source, { document, window, navigator: { mediaDevices: { getUserMedia } }, URL: { createObjectURL: () => 'blob:selfie', revokeObjectURL: () => revoked++ }, DataTransfer: Transfer, File: class { constructor(parts, name, options) { this.name = name; this.type = options.type; } }, Event: class { constructor(type) { this.type = type; } } });
    return { ...elements, document, window, encoded: () => encoded, revoked: () => revoked };
}
const flush = () => new Promise(resolve => setImmediate(resolve));
test('camera only opens on click; captures JPEG, stops tracks, selects without submitting', async () => {
    let calls = 0, stopped = 0;
    const ui = setup(async constraints => { calls++; assert.equal(constraints.audio, false); assert.equal(constraints.video.facingMode.ideal, 'user'); return { getTracks: () => [{ stop: () => stopped++ }] }; });
    assert.equal(calls, 0);
    await ui.open.emit('click'); await flush();
    assert.equal(calls, 1); assert.equal(ui.capture.disabled, false);
    await ui.capture.emit('click');
    assert.equal(stopped, 1); assert.equal(ui.img.hidden, false); assert.equal(ui.use.hidden, false);
    assert.deepEqual(ui.encoded(), { type: 'image/jpeg', quality: 0.95 });
    await ui.use.emit('click');
    assert.equal(ui.input.files[0].name, 'selfie-camera.jpg'); assert.equal(ui.dialog.open, false); assert.equal(ui.revoked(), 1);
});
test('late permission response after close stops acquired stream', async () => {
    let resolve, stopped = 0;
    const ui = setup(() => new Promise(done => resolve = done));
    await ui.open.emit('click'); await ui.close.emit('click');
    resolve({ getTracks: () => [{ stop: () => stopped++ }] }); await flush();
    assert.equal(stopped, 1); assert.equal(ui.video.srcObject, null); assert.equal(ui.capture.disabled, true);
});
test('denied permission and insecure context preserve file fallback', async () => {
    const denied = setup(async () => { throw { name: 'NotAllowedError' }; });
    await denied.open.emit('click'); await flush();
    assert.match(denied.status.textContent, /chưa cấp quyền/);
    await denied.upload.emit('click'); assert.equal(denied.input.clicked, true);
    let calls = 0; const insecure = setup(() => calls++, false);
    await insecure.open.emit('click'); assert.equal(calls, 0); assert.match(insecure.status.textContent, /HTTPS/);
});
test('hiding page closes camera and releases stream', async () => {
    let stopped = 0; const ui = setup(async () => ({ getTracks: () => [{ stop: () => stopped++ }] }));
    await ui.open.emit('click'); await flush(); ui.document.hidden = true;
    await ui.document.emit('visibilitychange'); assert.equal(stopped, 1); assert.equal(ui.dialog.open, false);
});
