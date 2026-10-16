(() => {
    const root = document.querySelector('[data-processing-live]');
    if (!root || typeof signalR === 'undefined') return;
    const status = document.querySelector('[data-processing-status]');
    const connection = new signalR.HubConnectionBuilder().withUrl(root.dataset.hubUrl)
        .withAutomaticReconnect([0, 2000, 5000, 10000]).build();
    const counts = document.createElement('p');
    counts.className = 'small muted';
    counts.setAttribute('role', 'status');
    if (root.hasAttribute('data-processing-table')) root.before(counts);
    let subscription, active = true, timer, version = 0, fetching = false, dirty = false, request;
    function online(value) {
        root.dataset.socketOnline = String(value);
        document.dispatchEvent(new CustomEvent('processing-connection', { detail: { online: value, paused: !active } }));
        if (status) status.textContent = value ? '● Đang cập nhật trực tiếp' : 'Đang kết nối lại tiến trình…';
    }
    async function refreshTable() {
        dirty = true;
        if (fetching || !active) return;
        fetching = true;
        try {
            while (dirty && active) {
                dirty = false;
                const generation = version;
                request = new AbortController();
                const timeout = setTimeout(() => request?.abort(), 15000);
                try {
                    const response = await fetch(location.href, { credentials: 'same-origin', cache: 'no-store',
                        headers: { 'X-Processing-Partial': '1' }, signal: request.signal });
                    if (!response.ok || response.redirected) throw new Error('Unavailable');
                    const parsed = new DOMParser().parseFromString(await response.text(), 'text/html');
                    const panel = parsed.querySelector('.panel');
                    if (!panel) throw new Error('Invalid response');
                    if (active && generation === version) root.replaceChildren(panel);
                } finally { clearTimeout(timeout); }
            }
        } catch {
            if (active) {
                if (status) status.textContent = 'Chưa cập nhật được bảng. Đang thử lại…';
                clearTimeout(timer); timer = setTimeout(refreshTable, 5000);
            }
        } finally { fetching = false; }
    }
    function subscribe() {
        subscription?.dispose();
        const ids = [...document.querySelectorAll('[data-processing-job]')].slice(0, 20).map(row => Number(row.dataset.processingJob));
        subscription = connection.stream('Watch', root.dataset.albumId ? Number(root.dataset.albumId) : null, ids).subscribe({
            next(snapshot) {
                if (!active) return;
                online(true);
                {
                    const c = snapshot.counts || { waiting: 0, running: 0, completed: 0, failed: 0 };
                    counts.textContent = `${c.waiting} đang chờ · ${c.running} đang chạy · ${c.completed} hoàn thành · ${c.failed} lỗi`;
                }
                document.dispatchEvent(new CustomEvent('processing-update', { detail: snapshot }));
                if (root.hasAttribute('data-processing-table')) refreshTable();
            },
            error() {
                online(false);
                if (status) status.textContent = 'Kết nối tiến trình bị gián đoạn hoặc phiên đăng nhập đã hết hạn. Đang thử lại…';
                clearTimeout(timer); if (active) timer = setTimeout(start, 5000);
            },
            complete() { online(false); if (active) timer = setTimeout(start, 5000); }
        });
    }
    async function start() {
        if (!active || document.hidden) return;
        clearTimeout(timer);
        try {
            if (connection.state === signalR.HubConnectionState.Disconnected) await connection.start();
            if (active && connection.state === signalR.HubConnectionState.Connected) subscribe();
        } catch { online(false); if (active) timer = setTimeout(start, 5000); }
    }
    function stop() {
        active = false; ++version; clearTimeout(timer); subscription?.dispose(); subscription = null;
        request?.abort(); connection.stop(); online(false);
    }
    connection.onreconnecting(() => online(false));
    connection.onreconnected(() => { if (active) subscribe(); });
    connection.onclose(() => { online(false); if (active) timer = setTimeout(start, 5000); });
    window.addEventListener('pagehide', stop);
    window.addEventListener('pageshow', event => { if (event.persisted) { active = true; start(); } });
    document.addEventListener('visibilitychange', () => {
        if (document.hidden) stop(); else { active = true; start(); }
    });
    start();
})();
