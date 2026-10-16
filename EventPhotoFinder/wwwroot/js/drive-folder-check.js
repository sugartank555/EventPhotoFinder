(() => {
    const panel = document.querySelector('[data-drive-check]');
    if (!panel || typeof signalR === 'undefined') return;
    const form = panel.closest('form');
    const input = form.querySelector('[name="LinkThuMucDrive"]');
    const submit = form.querySelector('[type="submit"]');
    const status = panel.querySelector('[data-drive-status]');
    const icon = panel.querySelector('[data-drive-icon]');
    const message = panel.querySelector('[data-drive-message]');
    const retry = panel.querySelector('[data-drive-retry]');
    const connection = new signalR.HubConnectionBuilder().withUrl(panel.dataset.hubUrl)
        .withAutomaticReconnect([0, 2000, 5000]).build();
    let version = 0, timer, active = true, queue = Promise.resolve(), state = 'idle';

    function show(next, text) {
        state = next;
        panel.dataset.state = next;
        message.textContent = text;
        icon.textContent = next === 'public' ? '✓' : next === 'checking' ? '◌' : next === 'idle' ? '○' : '!';
        status.setAttribute('aria-busy', String(next === 'checking'));
        input.setAttribute('aria-invalid', String(next === 'invalid' || next === 'inaccessible'));
        retry.hidden = next === 'idle' || next === 'checking';
        // On a connection error, saving still performs the mandatory server-side check.
        submit.disabled = ['checking', 'invalid', 'inaccessible'].includes(next);
    }

    function schedule() {
        const request = ++version;
        clearTimeout(timer);
        const link = input.value.trim();
        if (!link) { show('idle', 'Dán link để tự động kiểm tra quyền truy cập thư mục.'); return; }
        show('checking', 'Đang kiểm tra quyền truy cập Google Drive…');
        timer = setTimeout(() => {
            queue = queue.catch(() => {}).then(async () => {
                if (!active || request !== version) return;
                try {
                    if (connection.state === signalR.HubConnectionState.Disconnected) await connection.start();
                    if (connection.state !== signalR.HubConnectionState.Connected) throw new Error('Disconnected');
                    const result = await connection.invoke('CheckFolder', link);
                    if (!active || request !== version) return;
                    if (!['public', 'invalid', 'inaccessible', 'error'].includes(result.status)) throw new Error('Unknown status');
                    show(result.status, result.message);
                } catch {
                    if (active && request === version)
                        show('error', 'Chưa kiểm tra được kết nối. Bấm Kiểm tra lại; khi lưu, hệ thống sẽ kiểm tra quyền truy cập một lần nữa.');
                }
            });
        }, 650);
    }

    input.addEventListener('input', schedule);
    retry.addEventListener('click', schedule);
    connection.onreconnecting(() => {
        if (active && input.value.trim()) {
            ++version;
            show('error', 'Đang kết nối lại. Bạn có thể kiểm tra lại hoặc lưu để máy chủ kiểm tra quyền truy cập.');
        }
    });
    connection.onreconnected(schedule);
    form.addEventListener('submit', event => {
        if (['checking', 'invalid', 'inaccessible'].includes(state)) { event.preventDefault(); input.focus(); }
    });
    window.addEventListener('pagehide', () => { active = false; ++version; clearTimeout(timer); connection.stop(); });
    window.addEventListener('pageshow', event => { if (event.persisted) { active = true; schedule(); } });
    if (input.value.trim()) schedule();
})();
