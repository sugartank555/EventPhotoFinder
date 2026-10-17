(() => {
    'use strict';
    const root = document.querySelector('[data-admin-notifications]');
    if (!root) return;
    const badges = [...document.querySelectorAll('[data-sidebar-count]')];
    const requestId = Number(root.dataset.registrationId);
    let connection, revision = 0, suspended = false, running = false, dirty = false, retry;
    let readingRequest = false, requestRead = false;
    const visible = () => !suspended && document.visibilityState !== 'hidden';
    function render(counts) {
        badges.forEach(badge => {
            const messages = badge.dataset.sidebarCount === 'messages';
            const count = Number(messages ? counts.unreadMessages : counts.newRegistrations);
            if (!Number.isSafeInteger(count) || count < 0) return;
            badge.textContent = count > 99 ? '99+' : String(count);
            badge.hidden = count === 0;
            const label = `${count.toLocaleString('vi-VN')} ${messages ? 'tin nhắn chưa đọc' : 'yêu cầu đăng ký mới chưa xem'}`;
            badge.setAttribute('aria-label', label);
            badge.title = label;
        });
    }
    async function readRequest() {
        if (requestRead || readingRequest || !Number.isSafeInteger(requestId) || requestId <= 0 || !visible() || connection?.state !== 'Connected') return;
        readingRequest = true;
        try { await connection.invoke('ReadRegistration', requestId); requestRead = true; refresh(); }
        catch (_) { /* A transient failure must not erase an unread registration. */ }
        finally { readingRequest = false; }
    }
    async function refresh() {
        dirty = true;
        if (running || !visible() || connection?.state !== 'Connected') return;
        running = true;
        clearTimeout(retry);
        let failed = false;
        try {
            while (dirty && visible() && connection.state === 'Connected') {
                dirty = false;
                const current = connection, version = revision;
                const counts = await current.invoke('AdminNotifications');
                if (version !== revision || current !== connection || !visible()) { dirty = true; break; }
                render(counts);
            }
        } catch (_) {
            failed = true;
            dirty = true;
            if (visible()) retry = setTimeout(refresh, 10000);
        } finally {
            running = false;
            if (dirty && !failed && visible() && connection?.state === 'Connected') queueMicrotask(refresh);
        }
    }
    function bind(next) {
        if (!next) return;
        if (connection !== next) {
            connection = next; revision++;
            connection.on('MessageReceived', refresh);
            connection.on('AdminNotificationsChanged', refresh);
            connection.onreconnecting(() => { revision++; dirty = true; });
            connection.onclose(() => { revision++; dirty = true; });
        }
        readRequest(); refresh();
    }
    document.addEventListener('admin-chat-ready', event => bind(event.detail));
    document.addEventListener('visibilitychange', () => {
        if (visible()) { readRequest(); refresh(); }
        else { revision++; clearTimeout(retry); }
    });
    window.addEventListener('pagehide', () => { suspended = true; revision++; clearTimeout(retry); });
    window.addEventListener('pageshow', () => { suspended = false; readRequest(); refresh(); });
    bind(window.CDAdminChatConnection);
})();
