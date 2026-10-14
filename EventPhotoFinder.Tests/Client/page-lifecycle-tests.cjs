const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const listeners = {}, events = {};
vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/page-lifecycle.js'), 'utf8'), {
    document: { addEventListener(type, fn, capture) { listeners[capture ? 'capture' : 'bubble'] = fn; } },
    window: { addEventListener(type, fn) { events[type] = fn; } }
});
function element(attrs = {}) { return { attrs, disabled: false, name: 'operation', value: 'save',
    getAttribute(k) { return this.attrs[k] ?? null; }, setAttribute(k,v) { this.attrs[k] = v; }, removeAttribute(k) { delete this.attrs[k]; } }; }
function form({ method = 'post', owned = false, valid = true, action = '/save' } = {}) {
    const f = element(); f.method = method; f.action = action; f.button = element();
    f.matches = () => owned; f.checkValidity = () => valid; f.querySelectorAll = () => [f.button]; return f;
}
function submit(f, cancelled = false) {
    const e = { target: f, defaultPrevented: cancelled, preventDefault() { this.defaultPrevented = true; }, stopImmediatePropagation() { this.stopped = true; } };
    listeners.capture(e); if (!e.stopped) listeners.bubble(e); return e;
}
const f = form(); assert.equal(submit(f).defaultPrevented, false);
assert.equal(f.attrs['aria-busy'], 'true'); assert.equal(f.button.attrs['aria-disabled'], 'true');
assert.equal(f.button.disabled, false, 'named submit button remains a successful form control');
assert.equal(f.button.value, 'save'); assert.equal(submit(f).defaultPrevented, true, 'rapid second POST is blocked');
events.pageshow({ persisted: true }); assert.equal(f.attrs['aria-busy'], undefined);
assert.equal(f.button.attrs['aria-disabled'], undefined); assert.equal(submit(f).defaultPrevented, false);
const cancelled = form(); submit(cancelled, true); assert.equal(cancelled.attrs['aria-busy'], undefined);
for (const options of [{ valid:false }, { method:'get' }, { owned:true }, { action:'/Photographer/HinhAnh/TaiNhieu' }, { action:'/a/sample/tai-anh' }]) {
    const excluded = form(options); submit(excluded); submit(excluded);
    assert.equal(excluded.attrs['aria-busy'], undefined, 'validation/GET/managed/download forms retain their original behavior');
}
console.log('PASS: shared POST guard, preserved action values, validation cancellation, download exemptions and Back restore');
