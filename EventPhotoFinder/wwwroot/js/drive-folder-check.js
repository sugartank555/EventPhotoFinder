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
    const picker = form.querySelector('[data-drive-folders]');
    const rootChoice = picker?.querySelector('[data-drive-root]');
    const folderList = picker?.querySelector('[data-drive-folder-list]');
    const folderMessage = picker?.querySelector('[data-drive-folders-message]');
    const more = picker?.querySelector('[data-drive-folders-more]');
    const selected = new Set(picker ? JSON.parse(picker.dataset.selectedFolders || '[]') : []);
    const postedSelection = picker ? document.createElement('div') : null;
    if (picker) picker.append(postedSelection);
    let nextPage = null, folderVersion = 0;
    const seenFolders = new Set(), seenPages = new Set();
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
        submit.disabled = ['checking', 'invalid', 'inaccessible'].includes(next) || Boolean(picker && !rootChoice.checked && !selected.size);
    }

    function selectionChanged() {
        if (!picker) return;
        postedSelection.replaceChildren();
        selected.forEach(id => {
            const hidden = document.createElement('input'); hidden.type = 'hidden';
            hidden.name = 'SelectedDriveFolderIds'; hidden.value = id; postedSelection.append(hidden);
        });
        picker.querySelector('[data-drive-selection-count]').textContent = `${rootChoice.checked ? 'Có lấy ảnh trong thư mục mẹ · ' : ''}Đã chọn ${selected.size}/50 thư mục con`;
        submit.disabled = ['checking', 'invalid', 'inaccessible'].includes(state) || (!rootChoice.checked && !selected.size);
    }

    async function browse(request, link, token = null) {
        if (!picker || !active || request !== version) return;
        const browseVersion = ++folderVersion;
        more.disabled = true;
        folderMessage.textContent = 'Đang đọc danh sách thư mục con…';
        try {
            const result = await connection.invoke('BrowseFolders', link, token);
            if (!active || request !== version || browseVersion !== folderVersion) return;
            for (const folder of result.folders) {
                if (seenFolders.has(folder.id)) continue;
                seenFolders.add(folder.id);
                const label = document.createElement('label'); label.className = 'drive-folder-choice';
                const box = document.createElement('input'); box.type = 'checkbox'; box.value = folder.id;
                box.checked = selected.has(folder.id);
                const name = document.createElement('span'); name.textContent = folder.name;
                box.addEventListener('change', () => {
                    if (box.checked && selected.size >= 50) {
                        box.checked = false; folderMessage.textContent = 'Chọn tối đa 50 thư mục con cho một album.'; return;
                    }
                    if (box.checked) selected.add(folder.id); else selected.delete(folder.id);
                    selectionChanged();
                });
                label.append(box, name); folderList.append(label);
            }
            nextPage = result.nextPageToken || null;
            if (nextPage && seenPages.has(nextPage)) throw new Error('Repeated page');
            if (nextPage) seenPages.add(nextPage);
            more.hidden = !nextPage;
            folderMessage.textContent = seenFolders.size ? `Đã tìm thấy ${seenFolders.size} thư mục con${nextPage ? ' · bấm Xem thêm để tải tiếp' : ''}. Chọn các thư mục cần lấy ảnh.`
                : 'Không có thư mục con có thể truy cập. Bạn vẫn có thể lấy ảnh trực tiếp trong thư mục mẹ.';
        } catch {
            if (active && request === version) folderMessage.textContent = 'Chưa tải được danh sách thư mục con. Kiểm tra quyền chia sẻ và bấm Kiểm tra lại.';
        } finally { if (request === version) more.disabled = false; }
    }

    function schedule() {
        const request = ++version;
        clearTimeout(timer);
        const link = input.value.trim();
        if (picker) {
            ++folderVersion; nextPage = null; seenFolders.clear(); seenPages.clear();
            folderList.replaceChildren(); more.hidden = true;
            folderMessage.textContent = link ? 'Đang chờ kiểm tra link thư mục mẹ…' : 'Dán link để xem các thư mục con có thể truy cập.';
            selectionChanged();
        }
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
                    if (result.status === 'public') await browse(request, link);
                    else if (folderMessage) folderMessage.textContent = 'Cần truy cập được thư mục mẹ trước khi chọn thư mục con.';
                } catch {
                    if (active && request === version)
                        show('error', 'Chưa kiểm tra được kết nối. Bấm Kiểm tra lại; khi lưu, hệ thống sẽ kiểm tra quyền truy cập một lần nữa.');
                }
            });
        }, 650);
    }

    input.addEventListener('input', () => { selected.clear(); if (rootChoice) rootChoice.checked = true; schedule(); });
    rootChoice?.addEventListener('change', selectionChanged);
    more?.addEventListener('click', () => {
        if (!nextPage) return;
        const request = version, link = input.value.trim(), token = nextPage;
        queue = queue.catch(() => {}).then(() => browse(request, link, token));
    });
    retry.addEventListener('click', schedule);
    connection.onreconnecting(() => {
        if (active && input.value.trim()) {
            ++version;
            show('error', 'Đang kết nối lại. Bạn có thể kiểm tra lại hoặc lưu để máy chủ kiểm tra quyền truy cập.');
        }
    });
    connection.onreconnected(schedule);
    form.addEventListener('submit', event => {
        if (['checking', 'invalid', 'inaccessible'].includes(state) || (picker && !rootChoice.checked && !selected.size)) { event.preventDefault(); input.focus(); }
    });
    window.addEventListener('pagehide', () => { active = false; ++version; clearTimeout(timer); connection.stop(); });
    window.addEventListener('pageshow', event => { if (event.persisted) { active = true; schedule(); } });
    selectionChanged();
    if (input.value.trim()) schedule();
})();
