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
    let rootBranch, nodeNumber = 0;
    const selectedPaths = new Map((picker ? JSON.parse(picker.dataset.selectedPaths || '[]') : []).map(path => [path.split('/').at(-1), path]));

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
            if (selectedPaths.has(id)) {
                const path = document.createElement('input'); path.type = 'hidden';
                path.name = 'SelectedDriveFolderPaths'; path.value = selectedPaths.get(id); postedSelection.append(path);
            }
        });
        picker.querySelector('[data-drive-selection-count]').textContent = `${rootChoice.checked ? 'Có lấy ảnh trong thư mục mẹ · ' : ''}Đã chọn ${selected.size}/50 thư mục con`;
        submit.disabled = ['checking', 'invalid', 'inaccessible'].includes(state) || (!rootChoice.checked && !selected.size);
    }

    function folderLink(folder) {
        return 'https://drive.google.com/drive/folders/' + encodeURIComponent(folder.id)
            + (folder.resourceKey ? '?resourcekey=' + encodeURIComponent(folder.resourceKey) : '');
    }

    function branch(link, path, list, text, button) {
        return { link, path, list, text, button, nextPage: null, loaded: false, loading: false, seen: new Set(), pages: new Set() };
    }

    function enqueueBranch(request, target) {
        if (target.loading) return;
        target.loading = true; target.button.disabled = true;
        target.text.textContent = 'Đang kiểm tra các thư mục bên trong…';
        queue = queue.catch(() => {}).then(() => browse(request, target));
    }

    function addFolder(request, target, folder) {
        if (target.seen.has(folder.id) || target.path.includes(folder.id)) return;
        target.seen.add(folder.id);
        const path = [...target.path, folder.id];
        const node = document.createElement('div'); node.className = 'drive-folder-node';
        const row = document.createElement('div'); row.className = 'drive-folder-row';
        const box = document.createElement('input'); box.type = 'checkbox'; box.value = folder.id;
        box.checked = selected.has(folder.id); box.setAttribute('aria-label', 'Lấy ảnh trong thư mục ' + folder.name);
        if (box.checked) selectedPaths.set(folder.id, path.join('/'));
        const open = document.createElement('button'); open.type = 'button'; open.className = 'drive-folder-open';
        const arrow = document.createElement('span'); arrow.textContent = '▸'; arrow.setAttribute('aria-hidden', 'true');
        const name = document.createElement('span'); name.textContent = folder.name;
        open.append(arrow, name); open.setAttribute('aria-expanded', 'false');
        const children = document.createElement('div'); children.className = 'drive-folder-children'; children.hidden = true;
        children.id = 'drive-folder-children-' + (++nodeNumber); open.setAttribute('aria-controls', children.id);
        const text = document.createElement('p'); text.className = 'small muted'; text.setAttribute('role', 'status');
        const list = document.createElement('div');
        const loadMore = document.createElement('button'); loadMore.type = 'button';
        loadMore.className = 'btn btn-sm btn-outline-secondary'; loadMore.textContent = 'Xem thêm thư mục'; loadMore.hidden = true;
        children.append(text, list, loadMore);
        const nested = branch(folderLink(folder), path, list, text, loadMore);
        function expand(force = false) {
            const showChildren = force || children.hidden;
            children.hidden = !showChildren;
            open.setAttribute('aria-expanded', String(showChildren)); arrow.textContent = showChildren ? '▾' : '▸';
            if (showChildren && !nested.loaded && !nested.loading) {
                if (path.length >= 128) { text.textContent = 'Nhánh thư mục quá sâu. Hãy dán link thư mục này làm thư mục mẹ.'; return; }
                enqueueBranch(request, nested);
            }
        }
        open.addEventListener('click', () => expand());
        box.addEventListener('change', () => {
            if (box.checked && selected.size >= 50 && !selected.has(folder.id)) {
                box.checked = false; folderMessage.textContent = 'Chọn tối đa 50 thư mục cho một album.'; return;
            }
            if (box.checked) { selected.add(folder.id); selectedPaths.set(folder.id, path.join('/')); expand(true); }
            else { selected.delete(folder.id); selectedPaths.delete(folder.id); }
            selectionChanged();
        });
        loadMore.addEventListener('click', () => { if (!nested.loaded || nested.nextPage) enqueueBranch(request, nested); });
        row.append(box, open); node.append(row, children); target.list.append(node);
    }

    async function browse(request, target) {
        if (!picker || !active || request !== version) { target.loading = false; return; }
        target.loading = true; target.button.disabled = true;
        target.text.textContent = 'Đang kiểm tra các thư mục bên trong…';
        try {
            const result = await connection.invoke('BrowseFolders', target.link, target.nextPage);
            if (!active || request !== version) return;
            for (const folder of result.folders) addFolder(request, target, folder);
            target.nextPage = result.nextPageToken || null;
            if (target.nextPage && target.pages.has(target.nextPage)) throw new Error('Repeated page');
            if (target.nextPage) target.pages.add(target.nextPage);
            target.loaded = true; target.button.hidden = !target.nextPage; target.button.textContent = 'Xem thêm thư mục';
            target.text.textContent = target.seen.size ? `Có ${target.seen.size} thư mục con${target.nextPage ? ' · bấm Xem thêm để tải tiếp' : ''}. Bấm tên thư mục để mở tiếp.`
                : 'Đã đến thư mục cuối: không có thư mục con có thể truy cập. Tích chọn thư mục này để lấy ảnh trong đó.';
            selectionChanged();
        } catch {
            if (active && request === version) {
                target.text.textContent = 'Chưa kiểm tra được thư mục bên trong. Kiểm tra quyền chia sẻ hoặc bấm Thử lại.';
                target.button.hidden = false; target.button.textContent = 'Thử lại';
            }
        } finally { target.loading = false; target.button.disabled = false; }
    }
    function schedule() {
        const request = ++version;
        clearTimeout(timer);
        const link = input.value.trim();
        if (picker) {
            rootBranch = branch(link, [link.match(/\/folders\/([A-Za-z0-9_-]+)/)?.[1] || ''], folderList, folderMessage, more);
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
                    if (result.status === 'public' && picker) await browse(request, rootBranch);
                    else if (folderMessage) folderMessage.textContent = 'Cần truy cập được thư mục mẹ trước khi chọn thư mục con.';
                } catch {
                    if (active && request === version)
                        show('error', 'Chưa kiểm tra được kết nối. Bấm Kiểm tra lại; khi lưu, hệ thống sẽ kiểm tra quyền truy cập một lần nữa.');
                }
            });
        }, 650);
    }

    input.addEventListener('input', () => { selected.clear(); selectedPaths.clear(); if (rootChoice) rootChoice.checked = true; schedule(); });
    rootChoice?.addEventListener('change', selectionChanged);
    more?.addEventListener('click', () => { if (rootBranch) enqueueBranch(version, rootBranch); });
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
