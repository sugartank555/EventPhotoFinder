(() => {
    'use strict';
    const root = document.querySelector('[data-chat]');
    if (!root) return;
    function initialize() {
    const admin = root.dataset.admin === 'true';
    const userId = Number(root.dataset.userId);
    const messages = document.getElementById('chat-messages');
    const contacts = document.getElementById('chat-conversations');
    const search = document.getElementById('chat-search');
    const title = document.getElementById('chat-title');
    const status = document.getElementById('chat-status');
    const error = document.getElementById('chat-error');
    const content = document.getElementById('chat-content');
    const send = document.getElementById('chat-send');
    const older = document.getElementById('chat-older');
    const requestedPhotographer = Number(root.dataset.photographerId);
    let selected = admin ? (Number.isSafeInteger(requestedPhotographer) && requestedPhotographer > 0 ? requestedPhotographer : null) : userId;
    if (admin && selected) title.textContent = 'Trao đổi về yêu cầu đăng ký';
    let ready = false, loading = false, sending = false, generation = 0, listVersion = 0;
    let history = new Map(), pending = null;
    const unseen = new Set();
    let lifecycle;
    const fail = (ex) => { if (lifecycle && !lifecycle.isActive()) return; error.textContent = ex?.message || 'Không thể tải tin nhắn. Vui lòng thử lại.'; error.hidden = false; };
    const controls = () => {
        content.disabled = !ready || !selected || loading || sending;
        send.disabled = content.disabled || !content.value.trim();
    };
    if (!window.signalR) { fail(new Error('Không thể tải thư viện chat. Vui lòng tải lại trang.')); return; }
    const connection = new signalR.HubConnectionBuilder()
        .withUrl(root.dataset.hubUrl, { headers: { RequestVerificationToken: root.querySelector('[name="__RequestVerificationToken"]').value } })
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000]).build();
    if (admin) window.CDAdminChatConnection = connection;
    const acknowledged = new Map(), acknowledging = new Set();
    async function acknowledgeRead() {
        if (!admin || !ready || loading || !selected || !history.size || document.visibilityState === 'hidden' ||
            root.closest('[hidden]') || (lifecycle && !lifecycle.isActive()) || messages.scrollHeight - messages.scrollTop - messages.clientHeight > 100) return;
        const bounds = messages.getBoundingClientRect();
        if (bounds.bottom <= 0 || bounds.top >= window.innerHeight || bounds.right <= 0 || bounds.left >= window.innerWidth) return;
        const photographerId = selected, lastId = Math.max(...history.keys());
        if ((acknowledged.get(photographerId) || 0) >= lastId || acknowledging.has(photographerId)) return;
        acknowledging.add(photographerId);
        try {
            await connection.invoke('ReadConversation', photographerId, lastId);
            acknowledged.set(photographerId, Math.max(acknowledged.get(photographerId) || 0, lastId));
        } catch (_) { /* Keep unread until a visible retry succeeds. */ }
        finally { acknowledging.delete(photographerId); }
        // A later message may have arrived while the acknowledgement was in flight.
        if (selected === photographerId && (acknowledged.get(photographerId) || 0) >= lastId &&
            history.size && Math.max(...history.keys()) > lastId) acknowledgeRead();
    }
    messages.addEventListener('scroll', acknowledgeRead, { passive: true });
    window.addEventListener('scroll', acknowledgeRead, { passive: true });
    window.addEventListener('resize', acknowledgeRead, { passive: true });
    document.addEventListener('visibilitychange', () => { if (document.visibilityState !== 'hidden') acknowledgeRead(); });

    function render(scroll = true, prepend = false) {
        const oldHeight = messages.scrollHeight;
        const oldTop = messages.scrollTop;
        messages.replaceChildren();
        if (!history.size) {
            const empty = document.createElement('p'); empty.className = 'chat-empty';
            empty.textContent = 'Chưa có tin nhắn. Hãy bắt đầu cuộc trò chuyện.'; messages.append(empty);
        }
        [...history.values()].sort((a, b) => a.id - b.id).forEach(m => {
            const item = document.createElement('article');
            item.className = 'chat-message' + (m.nguoiGuiId === userId ? ' mine' : '');
            const body = document.createElement('div'); body.className = 'chat-message-body'; body.textContent = m.noiDung;
            const meta = document.createElement('small'); meta.className = 'chat-message-meta';
            const date = new Date(m.ngayGui.endsWith('Z') ? m.ngayGui : m.ngayGui + 'Z');
            meta.textContent = `${m.tenNguoiGui}${m.tuQuanTriVien ? ' · Quản trị viên' : ''} · ${date.toLocaleString('vi-VN')}`;
            item.append(body, meta); messages.append(item);
        });
        messages.scrollTop = scroll ? messages.scrollHeight : oldTop + (prepend ? messages.scrollHeight - oldHeight : 0);
    }

    async function list() {
        if (!admin || !ready) return;
        const version = ++listVersion;
        const rows = await connection.invoke('Conversations', search.value);
        if (version !== listVersion) return;
        contacts.replaceChildren();
        if (!rows.length) { const p = document.createElement('p'); p.textContent = 'Không tìm thấy thợ ảnh.'; contacts.append(p); }
        rows.forEach(row => {
            const button = document.createElement('button'); button.type = 'button';
            button.className = 'chat-contact' + (row.thoAnhId === selected ? ' active' : '') + (unseen.has(row.thoAnhId) ? ' has-new' : '');
            button.setAttribute('aria-pressed', String(row.thoAnhId === selected));
            const name = document.createElement('strong'); name.textContent = row.hoTen;
            const email = document.createElement('small'); email.textContent = row.email;
            const preview = document.createElement('span'); preview.textContent = row.tinCuoi || 'Bắt đầu trao đổi';
            button.append(name, email, preview);
            button.addEventListener('click', async () => {
                if (sending) return;
                selected = row.thoAnhId; title.textContent = row.hoTen; unseen.delete(selected);
                content.value = ''; pending = null;
                try { await Promise.all([load(), list()]); } catch (ex) { fail(ex); }
            });
            contacts.append(button);
        });
    }

    async function load(before = null) {
        if (!selected || !ready) return;
        const version = ++generation, photographerId = selected;
        loading = true; controls(); older.disabled = true;
        if (!before) { history = new Map(); older.hidden = true; render(); }
        try {
            const rows = await connection.invoke('History', photographerId, before);
            if (generation !== version || selected !== photographerId) return;
            rows.forEach(m => history.set(m.id, m));
            older.hidden = rows.length < 50; render(!before, Boolean(before));
            error.hidden = true;
        } catch (ex) { if (generation === version) fail(ex); }
        finally { if (generation === version) { loading = false; older.disabled = false; controls(); if (!before) acknowledgeRead(); } }
    }

    connection.on('MessageReceived', m => {
        if (lifecycle && !lifecycle.isActive()) return;
        if (m.thoAnhId === selected) {
            const nearBottom = messages.scrollHeight - messages.scrollTop - messages.clientHeight < 100;
            history.set(m.id, m); render(nearBottom);
            if (nearBottom) acknowledgeRead();
        } else { unseen.add(m.thoAnhId); }
        if (admin) list().catch(fail);
    });
    async function connected() {
        ready = true; status.textContent = 'Đã kết nối'; controls();
        if (admin) document.dispatchEvent(new CustomEvent('admin-chat-ready', { detail: connection }));
        await Promise.all([list(), load()]);
    }
    content.addEventListener('input', controls);
    content.addEventListener('keydown', e => {
        if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); if (!send.disabled) document.getElementById('chat-form').requestSubmit(); }
    });
    document.getElementById('chat-form').addEventListener('submit', async e => {
        e.preventDefault(); if (send.disabled) return;
        const body = content.value.trim(), photographerId = selected, version = generation;
        // Retrying after a lost acknowledgement uses the same ID to avoid duplicates.
        if (!pending || pending.body !== body || pending.photographerId !== photographerId)
            pending = { body, photographerId, id: crypto.randomUUID() };
        sending = true; controls(); error.hidden = true;
        try {
            const message = await connection.invoke('Send', photographerId, body, pending.id);
            if (version === generation && selected === photographerId) { history.set(message.id, message); render(); content.value = ''; pending = null; }
        } catch (ex) { if (version === generation) fail(ex); }
        finally { if (version === generation) { sending = false; controls(); if (!content.disabled) content.focus(); } }
    });
    older.addEventListener('click', () => { if (history.size) load(Math.min(...history.keys())); });
    let searchTimer;
    search?.addEventListener('input', () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => list().catch(fail), 300); });
    lifecycle = window.ChatConnectionLifecycle.attach(connection, {
        connected,
        offline() { ready = false; status.textContent = 'Đang kết nối lại…'; controls(); },
        error(ex) { if (connection.state !== 'Connected') ready = false; controls(); fail(ex); },
        suspended() { ready = false; generation++; listVersion++; loading = false; sending = false; clearTimeout(searchTimer); controls(); }
    });
    }
    if (root.closest('[data-inline-chat-panel]')) document.addEventListener('public-chat-open', initialize, { once: true });
    else initialize();
})();
