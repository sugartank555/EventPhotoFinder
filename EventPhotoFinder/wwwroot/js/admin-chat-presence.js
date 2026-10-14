(() => {
    'use strict';
    const root = document.querySelector('[data-admin-chat-presence]');
    if (!root || !window.signalR) return;
    const connection = new signalR.HubConnectionBuilder().withUrl(root.dataset.hubUrl, {
        headers: { RequestVerificationToken: root.querySelector('[name="__RequestVerificationToken"]').value }
    }).withAutomaticReconnect([0, 2000, 5000, 10000, 30000]).build();
    let leaving = false;
    async function start() {
        if (leaving) return;
        try { await connection.start(); } catch { if (!leaving) setTimeout(start, 10000); }
    }
    connection.onclose(() => { if (!leaving) setTimeout(start, 5000); });
    window.addEventListener('pagehide', () => { leaving = true; connection.stop(); });
    window.addEventListener('pageshow', e => { if (e.persisted) { leaving = false; start(); } });
    start();
})();
