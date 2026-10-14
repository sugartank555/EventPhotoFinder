(() => {
    'use strict';
    const page = document.querySelector('.cd-home');
    if (!page) return;

    const header = page.querySelector('[data-home-header]');
    const menu = page.querySelector('#main-navigation');
    const toggle = page.querySelector('.cd-menu-toggle');
    const backdrop = page.querySelector('.cd-menu-backdrop');
    const main = page.querySelector('main');
    const footer = page.querySelector('footer');
    const mobile = window.matchMedia('(max-width: 1199px)');
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

    function closeMenu(restoreFocus = false) {
        window.CDShotHomeMotion?.resume();
        page.classList.remove('cd-menu-open');
        toggle.setAttribute('aria-expanded', 'false');
        toggle.setAttribute('aria-label', 'Mở menu điều hướng');
        backdrop.hidden = true;
        main.inert = false;
        footer.inert = false;
        if (restoreFocus) toggle.focus();
    }
    function openMenu() {
        window.CDShotHomeMotion?.pause();
        page.classList.add('cd-menu-open');
        toggle.setAttribute('aria-expanded', 'true');
        toggle.setAttribute('aria-label', 'Đóng menu điều hướng');
        backdrop.hidden = false;
        main.inert = true;
        footer.inert = true;
        menu.querySelector('a').focus();
    }
    toggle.addEventListener('click', () => page.classList.contains('cd-menu-open') ? closeMenu(true) : openMenu());
    backdrop.addEventListener('click', () => closeMenu(true));
    menu.addEventListener('click', event => {
        const link = event.target.closest('a');
        if (!link) return;
        closeMenu(false);
        const target = link.hash && document.getElementById(link.hash.slice(1));
        if (target && !link.hasAttribute('data-focus-album')) {
            target.setAttribute('tabindex', '-1');
            target.focus({ preventScroll: true });
        }
    });
    header.addEventListener('keydown', event => {
        if (!page.classList.contains('cd-menu-open')) return;
        if (event.key === 'Escape') { event.preventDefault(); closeMenu(true); }
        if (event.key !== 'Tab') return;
        const items = [...header.querySelectorAll('a, button:not([hidden])')].filter(item => item.tabIndex >= 0 && item.getClientRects().length);
        const first = items[0], last = items[items.length - 1];
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
    });
    mobile.addEventListener('change', () => closeMenu(mobile.matches && (document.activeElement === toggle || menu.contains(document.activeElement))));
    toggle.hidden = false;
    page.classList.add('cd-home--ready');

    const form = page.querySelector('[data-album-entry]');
    if (form) {
    const input = form.querySelector('input');
    const error = page.querySelector('#album-error');
    const submit = form.querySelector('button');
    // This only opens the existing album route. It never fetches photos or runs face recognition.
    function albumPath(value) {
        const raw = value.trim();
        if (!raw || raw.length > 2048) return null;
        const isToken = token => /^[a-f0-9]{64}$/i.test(token) || /^[a-z0-9][a-z0-9-]{1,78}[a-z0-9]$/i.test(token);
        // Generated tokens are hashed case-sensitively by ShareLinkService; only custom slugs are normalized.
        const toPath = token => '/a/' + (/^[a-f0-9]{64}$/i.test(token) ? token : token.toLowerCase());
        if (isToken(raw)) return toPath(raw);
        try {
            const url = new URL(raw, window.location.origin);
            if (!['http:', 'https:'].includes(url.protocol) || url.origin !== window.location.origin || url.username || url.password) return null;
            const match = /^\/a\/([^/]+)\/?$/.exec(url.pathname);
            return match && isToken(match[1]) ? toPath(match[1]) : null;
        } catch { return null; }
    }
    form.addEventListener('submit', event => {
        event.preventDefault();
        const path = albumPath(input.value);
        if (!path) {
            error.textContent = 'Nhập mã album hoặc liên kết /a/… trên website CDShot này. Hãy kiểm tra lại liên kết từ nhiếp ảnh gia.';
            error.hidden = false;
            input.setAttribute('aria-invalid', 'true');
            input.focus();
            return;
        }
        window.location.assign(path);
    });
    input.addEventListener('input', () => { error.hidden = true; input.removeAttribute('aria-invalid'); });
    submit.disabled = false;
    page.querySelectorAll('[data-focus-album]').forEach(link => link.addEventListener('click', event => {
        event.preventDefault();
        closeMenu(false);
        const entry = page.querySelector('#mo-album');
        entry.classList.remove('is-pending');
        if (window.CDShotHomeMotion) window.CDShotHomeMotion.scrollTo(entry, input);
        else entry.scrollIntoView({ block: 'start' });
        if (window.location.hash !== '#mo-album') window.history.pushState(null, '', '#mo-album');
        input.focus({ preventScroll: true });
    }));
    }

    if ('IntersectionObserver' in window) {
        const sentinel = page.querySelector('[data-header-sentinel]');
        const headerObserver = new IntersectionObserver(entries => header.classList.toggle('is-scrolled', !entries[0].isIntersecting));
        headerObserver.observe(sentinel);
        const revealElements = [...page.querySelectorAll('[data-reveal]')];
        if (!reducedMotion.matches && !window.CDShotHomeMotion?.animationsEnabled) {
            const observer = new IntersectionObserver(entries => entries.forEach(entry => {
                if (!entry.isIntersecting) return;
                entry.target.classList.remove('is-pending');
                observer.unobserve(entry.target);
            }), { threshold: .08 });
            revealElements.forEach(element => {
                if (element.getBoundingClientRect().top > window.innerHeight) element.classList.add('is-pending');
                observer.observe(element);
            });
            reducedMotion.addEventListener('change', event => {
                if (!event.matches) return;
                revealElements.forEach(element => element.classList.remove('is-pending'));
                observer.disconnect();
            });
            // Focusing an offscreen link must never leave a keyboard user in a hidden section.
            page.addEventListener('focusin', event => event.target.closest('[data-reveal]')?.classList.remove('is-pending'));
        }
    }
})();
