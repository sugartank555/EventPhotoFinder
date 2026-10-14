const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const script = fs.readFileSync(path.resolve(__dirname, '../../EventPhotoFinder/wwwroot/js/gioi-thieu.js'), 'utf8');
function boot(hasAlbumForm = true) {
    const document = { activeElement: null };
    function element() {
        const classes = new Set();
        return {
            hidden: false, attrs: {}, listeners: {}, value: '', tabIndex: 0,
            classList: { add: v => classes.add(v), remove: v => classes.delete(v), contains: v => classes.has(v) },
            addEventListener(type, callback) { this.listeners[type] = callback; },
            setAttribute(name, value) { this.attrs[name] = value; },
            removeAttribute(name) { delete this.attrs[name]; },
            focus() { document.activeElement = this; },
            getClientRects() { return [{}]; },
            scrollIntoView() { this.scrolled = true; }
        };
    }
    const page = element(), header = element(), menu = element(), toggle = element(), backdrop = element();
    const main = element(), footer = element(), form = element(), input = element(), error = element(), submit = element();
    const cta = element(), entry = element(), navLink = element();
    const selectors = { '[data-home-header]': header, '#main-navigation': menu, '.cd-menu-toggle': toggle,
        '.cd-menu-backdrop': backdrop, main, footer, '[data-album-entry]': form, '#album-error': error, '#mo-album': entry };
    page.querySelector = selector => selector === '[data-album-entry]' && !hasAlbumForm ? null : selectors[selector];
    page.querySelectorAll = () => [cta];
    menu.querySelector = () => navLink;
    menu.contains = target => target === navLink;
    header.querySelectorAll = () => [navLink, toggle];
    form.querySelector = selector => selector === 'input' ? input : submit;
    document.querySelector = () => page;
    const navigations = [], hashes = [];
    const window = { matchMedia: () => ({ matches: false, addEventListener() {} }),
        location: { origin: 'https://photos.example.test', hash: '', assign: value => navigations.push(value) },
        history: { pushState: (_state, _title, hash) => hashes.push(hash) } };
    vm.runInNewContext(script, { document, window, URL });
    function open(value) { input.value = value; form.listeners.submit({ preventDefault() {} }); }
    return { open, navigations, error, input, submit, cta, entry, hashes, toggle, backdrop, main, footer, header, document };
}

assert.doesNotThrow(() => boot(false), 'privacy page shares the home layout without an album form');

for (const [input, expected] of [
    ['a'.repeat(64), '/a/' + 'a'.repeat(64)],
    ['AB'.repeat(32), '/a/' + 'AB'.repeat(32)],
    ['https://photos.example.test/a/' + 'AB'.repeat(32), '/a/' + 'AB'.repeat(32)],
    ['  My-Event-2026  ', '/a/my-event-2026'],
    ['/a/my-event', '/a/my-event'],
    ['https://photos.example.test/a/my-event/?filtered=true#selfie', '/a/my-event'],
    ['a'.repeat(80), '/a/' + 'a'.repeat(80)]
]) {
    const app = boot(); app.open(input); assert.deepEqual(app.navigations, [expected], input);
}
for (const input of ['', 'ab', '-event', 'event-', 'a'.repeat(81), 'https://other.test/a/event',
    '//other.test/a/event', 'javascript:alert(1)', 'data:text/html,hello', '/TaiKhoan/DangXuat',
    '/a/event/anh/1', 'https://photos.example.test:444/a/event', 'https://name:password@photos.example.test/a/event',
    '/a/%2e%2e/secret', '<script>alert(1)</script>']) {
    const app = boot(); app.open(input);
    assert.equal(app.navigations.length, 0, input);
    assert.equal(app.error.hidden, false, input);
    assert.equal(app.input.attrs['aria-invalid'], 'true', input);
    assert.equal(app.document.activeElement, app.input, input);
}
const app = boot();
assert.equal(app.submit.disabled, false);
app.cta.listeners.click({ preventDefault() {} });
assert.equal(app.entry.scrolled, true);
assert.equal(app.document.activeElement, app.input);
assert.deepEqual(app.hashes, ['#mo-album']);
app.toggle.listeners.click();
assert.equal(app.toggle.attrs['aria-expanded'], 'true');
assert.equal(app.main.inert, true);
assert.equal(app.footer.inert, true);
app.header.listeners.keydown({ key: 'Escape', preventDefault() {} });
assert.equal(app.toggle.attrs['aria-expanded'], 'false');
assert.equal(app.backdrop.hidden, true);
assert.equal(app.main.inert, false);
assert.equal(app.document.activeElement, app.toggle);
console.log('Homepage checks passed: valid album routes, unsafe URL rejection, CTA focus, mobile menu and Escape.');
