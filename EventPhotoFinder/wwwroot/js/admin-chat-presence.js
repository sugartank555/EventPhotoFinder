(() => {
    'use strict';
    const root = document.querySelector('[data-admin-chat-presence]');
    if (!root || !window.signalR || document.querySelector('[data-chat]')) return;
    const connection = new signalR.HubConnectionBuilder().withUrl(root.dataset.hubUrl, {
        headers: { RequestVerificationToken: root.closest('[data-admin-notifications]').querySelector('[name="__RequestVerificationToken"]').value }
    }).withAutomaticReconnect([0, 2000, 5000, 10000, 30000]).build();
    window.CDAdminChatConnection = connection;
    window.ChatConnectionLifecycle.attach(connection, {
        connected() { document.dispatchEvent(new CustomEvent('admin-chat-ready', { detail: connection })); }
    });
})();
