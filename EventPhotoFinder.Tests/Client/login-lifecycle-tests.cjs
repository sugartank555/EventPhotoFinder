const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/tai-khoan.js'), 'utf8');
function boot() {
    const events = {}, timers = new Map(), requests = [], destinations = []; let id = 0;
    const label = { textContent: 'Đăng nhập' }, feedback = { hidden: true }, password = { value: 'test-password' };
    const button = { disabled: false, querySelector: () => label };
    const form = { action: 'https://photos.test/TaiKhoan/DangNhap', valid: true, attrs: {},
        querySelector(selector) { return selector === '[type="submit"]' ? button : selector === '[data-login-feedback]' ? feedback : selector === '[name="MatKhau"]' ? password : null; },
        addEventListener(type, fn) { events[type] = fn; }, checkValidity() { return this.valid; },
        setAttribute(k, v) { this.attrs[k] = v; }, removeAttribute(k) { delete this.attrs[k]; } };
    const window = { addEventListener(type, fn) { events[type] = fn; } };
    vm.runInNewContext(source, { document: { querySelectorAll: () => [], querySelector: () => form }, window, AbortController,
        FormData: class {}, URL, TypeError, location: { href: form.action, origin: 'https://photos.test', replace(url) { destinations.push(url); } },
        setTimeout(fn) { timers.set(++id, fn); return id; }, clearTimeout(key) { timers.delete(key); },
        fetch(url, options) { return new Promise((resolve, reject) => { requests.push({ options, resolve, reject });
            options.signal.addEventListener('abort', () => reject(Object.assign(new Error('aborted'), { name: 'AbortError' }))); }); } });
    return { events, timers, requests, destinations, form, button, label, feedback, password,
        submit: () => events.submit({ preventDefault() {} }) };
}
const response = (result, ok = true) => ({ ok, status: ok ? 200 : 400, headers: { get: () => 'application/json' }, json: async () => result });
(async () => {
    const success = boot(); const first = success.submit(); await success.submit();
    assert.equal(success.requests.length, 1, 'double click creates one request');
    assert.equal(success.button.disabled, true); assert.equal(success.requests[0].options.headers.Accept, 'application/json');
    success.requests[0].resolve(response({ redirectUrl: '/Photographer' })); await first;
    assert.deepEqual(success.destinations, ['https://photos.test/Photographer']);
    assert.equal(success.password.value, '');
    assert.equal(success.timers.size, 0, 'success cannot later time out during navigation');

    const invalid = boot(); invalid.form.valid = false; await invalid.submit(); assert.equal(invalid.requests.length, 0);
    invalid.form.valid = true; const wrong = invalid.submit(); invalid.requests[0].resolve(response({ errors: ['Thông tin không đúng'] }, false)); await wrong;
    assert.equal(invalid.feedback.textContent, 'Thông tin không đúng'); assert.equal(invalid.button.disabled, false);

    const reload = boot(); const abandoned = reload.submit(); reload.events.pagehide();
    assert.equal(reload.requests[0].options.signal.aborted, true); await abandoned;
    assert.equal(reload.destinations.length, 0); assert.equal(reload.timers.size, 0);
    reload.events.pageshow({ persisted: true }); const restored = reload.submit();
    assert.equal(reload.requests.length, 2, 'back/forward restore allows exactly one fresh submission');
    reload.requests[1].resolve(response({ redirectUrl: '/Admin' })); await restored;
    assert.deepEqual(reload.destinations, ['https://photos.test/Admin']);

    const stalled = boot(); const slow = stalled.submit(); [...stalled.timers.values()][0](); await slow;
    assert.equal(stalled.button.disabled, false); assert.match(stalled.feedback.textContent, /Kết nối quá lâu/);
    const retry = stalled.submit(); assert.equal(stalled.requests.length, 2);
    stalled.requests[1].reject(new TypeError('network error')); await retry;
    assert.match(stalled.feedback.textContent, /Kết nối bị gián đoạn/);
    assert.equal(stalled.button.disabled, false);

    const external = boot(); const unsafe = external.submit(); external.requests[0].resolve(response({ redirectUrl: 'https://outside.test/' })); await unsafe;
    assert.equal(external.destinations.length, 0); assert.equal(external.button.disabled, false);
    console.log('PASS: login double-submit, validation, cookie redirect, reload abort, back restore, timeout, network retry and local destinations');
})().catch(error => { console.error(error); process.exitCode = 1; });
