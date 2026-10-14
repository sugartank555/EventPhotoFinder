(() => {
    'use strict';
    const pending = new Map();
    const ownsSubmission = form => form.matches('[data-login-form], #chat-form, #download-selected, [data-repeatable-submit]') ||
        /\/(tai-anh|TaiNhieu)(?:[/?]|$)/i.test(form.action || '');
    function restore(form, buttons) {
        form.removeAttribute('aria-busy');
        for (const [button, old] of buttons) {
            if (old === null) button.removeAttribute('aria-disabled'); else button.setAttribute('aria-disabled', old);
        }
    }
    document.addEventListener('submit', event => {
        if (pending.has(event.target)) { event.preventDefault(); event.stopImmediatePropagation(); }
    }, true);
    document.addEventListener('submit', event => {
        const form = event.target;
        if (event.defaultPrevented || form.method.toLowerCase() !== 'post' || ownsSubmission(form) || !form.checkValidity()) return;
        const buttons = [...form.querySelectorAll('button:not([type]), button[type="submit"], input[type="submit"]')]
            .map(button => [button, button.getAttribute('aria-disabled')]);
        pending.set(form, buttons); form.setAttribute('aria-busy', 'true');
        // Do not disable named buttons/inputs: their values are part of the POST.
        for (const [button] of buttons) button.setAttribute('aria-disabled', 'true');
    });
    window.addEventListener('pageshow', () => {
        for (const [form, buttons] of pending) restore(form, buttons);
        pending.clear();
    });
})();
