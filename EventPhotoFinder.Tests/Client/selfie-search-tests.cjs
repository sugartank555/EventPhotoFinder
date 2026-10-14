const { test } = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const source = fs.readFileSync('EventPhotoFinder/wwwroot/js/selfie-search.js', 'utf8');
function boot() {
    const events = {}, listeners = {};
    const input = { files: [], validity: '', value: '', setCustomValidity(v) { this.validity = v; }, setAttribute() {}, removeAttribute() {}, addEventListener(t,fn) { listeners[t] = fn; } };
    const feedback = { textContent: '', classList: { toggle() {} } };
    const form = { dataset: { selfieMaxMb: '20' }, querySelector: s => s.includes('input') ? input : feedback,
        checkValidity: () => !input.validity, reportValidity() { this.reported = true; }, addEventListener(t,fn) { events[t] = fn; } };
    const windowEvents = {};
    vm.runInNewContext(source, { document: { querySelectorAll: () => [form] }, window: { addEventListener(t,fn) { windowEvents[t] = fn; } } });
    return { form, input, feedback, events, listeners, windowEvents };
}
test('oversized and HEIC uploads are rejected before submit; replacing file recovers', () => {
    const ui = boot();
    ui.input.files = [{ name: 'selfie.jpg', type: 'image/jpeg', size: 21 * 1024 * 1024 }]; ui.listeners.change();
    let prevented = false; ui.events.submit({ preventDefault() { prevented = true; } });
    assert.equal(prevented, true); assert.equal(ui.form.reported, true); assert.match(ui.feedback.textContent, /20 MB/);
    ui.input.files = [{ name: 'selfie.heic', type: 'image/heic', size: 100 }]; ui.listeners.change();
    assert.match(ui.feedback.textContent, /HEIC/);
    ui.input.files = [{ name: 'selfie.jpg', type: 'image/jpeg', size: 100 }]; ui.listeners.change();
    assert.equal(ui.input.validity, ''); ui.events.submit({ preventDefault() { assert.fail(); } });
    assert.match(ui.feedback.textContent, /Đang tìm ảnh/);
});
test('back navigation clears file selection and cancelled submissions do not show busy status', () => {
    const ui = boot(); ui.input.value = 'selected.jpg';
    ui.events.submit({ defaultPrevented: true }); assert.doesNotMatch(ui.feedback.textContent, /Đang tìm ảnh/);
    ui.windowEvents.pageshow({ persisted: true }); assert.equal(ui.input.value, '');
});
