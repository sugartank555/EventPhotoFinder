(() => {
    'use strict';
    const root = document.querySelector('[data-admin-chat-presence]');
    if (!root || !window.signalR) return;
    const connection = new signalR.HubConnectionBuilder().withUrl(root.dataset.hubUrl, {
        headers: { RequestVerificationToken: root.querySelector('[name="__RequestVerificationToken"]').value }
    }).withAutomaticReconnect([0, 2000, 5000, 10000, 30000]).build();
    window.ChatConnectionLifecycle.attach(connection);
})();
