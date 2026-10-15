(() => {
    const disclosures = [...document.querySelectorAll('[data-contact-disclosure]')];
    document.addEventListener('click', event => {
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
