(() => {
    const disclosures = [...document.querySelectorAll('[data-contact-disclosure]')];
    const launcher = document.querySelector('.cd-chat-launcher');
    const choices = launcher?.querySelector('[data-inline-chat-options]');
    const panel = launcher?.querySelector('[data-inline-chat-panel]');
    document.addEventListener('click', event => {
        if (launcher && event.target.closest('[data-inline-chat-open]')) {
            event.preventDefault();
            disclosures.forEach(item => { if (item !== launcher) item.open = false; });
            launcher.open = true; choices.hidden = true; panel.hidden = false;
            launcher.classList.add('is-chatting');
            document.dispatchEvent(new CustomEvent('public-chat-open'));
            const focus = panel.querySelector('#chat-content:not(:disabled), [data-inline-chat-back]');
            focus?.focus();
            return;
        }
        if (event.target.closest('[data-inline-chat-back]')) {
            choices.hidden = false; panel.hidden = true; launcher.classList.remove('is-chatting');
            choices.querySelector('[data-inline-chat-open]')?.focus();
            return;
        }
        if (event.target.closest('[data-inline-chat-close]')) {
            launcher.open = false; launcher.querySelector('summary').focus(); return;
        }
        disclosures.forEach(item => {
            if (!item.contains(event.target)) item.open = false;
        });
    });
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape') return;
        disclosures.forEach(item => {
            if (!item.open) return;
            if (item.contains(document.activeElement)) item.querySelector('summary').focus();
            item.open = false;
        });
    });
})();
