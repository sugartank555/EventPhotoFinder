const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const events = {}, timers = new Map(), requests = []; let timerId = 0;
const feedback = { hidden: true, textContent: 'initial' };
const gallery = { dataset: { pending: 'true', total: '0', completed: '0', sharedProgressUrl: '/progress' }, querySelector: () => feedback };
vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../EventPhotoFinder/wwwroot/js/album-chia-se.js'), 'utf8'), {
    document: { hidden: false, querySelector: () => gallery },
    window: { addEventListener(type, fn) { events[type] = fn; } }, AbortController,
    setTimeout(fn, ms) { timers.set(++timerId, { fn, ms }); return timerId; }, clearTimeout(id) { timers.delete(id); },
    fetch(url, options) { return new Promise((resolve, reject) => requests.push({ options, resolve, reject })); }
});
function startPoll() {
    const [id, task] = [...timers].find(([, t]) => t.ms === 1500);
    timers.delete(id); return task.fn();
}
function response(state) { return { ok: true, headers: { get: () => 'application/json' }, json: async () => state }; }
(async () => {
    const oldPoll = startPoll();
    events.pagehide();
    assert.equal(requests[0].options.signal.aborted, true, 'reload aborts the in-flight progress request');
    assert.equal([...timers.values()].filter(t => t.ms === 1500 || t.ms === 2500).length, 0);
    events.pageshow({ persisted: true });
    const freshPoll = startPoll();
    requests[0].resolve(response({ total: 999, completed: 999, pending: true })); await oldPoll;
    assert.equal(feedback.textContent, 'initial', 'late response from the old page lifecycle cannot overwrite the restored page');
    assert.equal(requests[1].options.signal.aborted, false, 'old cleanup cannot abort the new request');
    requests[1].resolve(response({ total: 0, completed: 0, pending: false })); await freshPoll;
    assert.equal(gallery.dataset.pending, 'false');
    assert.equal(timers.size, 0, 'completion leaves no retries or timeouts behind');
    events.pagehide(); events.pageshow({ persisted: true });
    assert.equal(timers.size, 0, 'a completed album does not resume polling on back navigation');
    console.log('PASS: reload aborts progress, late responses are ignored and back/forward cannot duplicate polling');
})().catch(error => { console.error(error); process.exitCode = 1; });
