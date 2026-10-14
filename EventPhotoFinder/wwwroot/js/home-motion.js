(() => {
    'use strict';
    const page = document.querySelector('.cd-home');
    if (!page) return;
    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
    const desktop = window.matchMedia('(min-width: 1024px) and (hover: hover) and (pointer: fine)');
    const gsap = window.gsap;
    const canAnimate = !!gsap && 'IntersectionObserver' in window;
    let lenis = null, revealObserver = null, parallaxObserver = null, frame = 0;
    const visiblePhotos = new Set();
    const seen = new WeakSet();
    const headings = [...page.querySelectorAll('[data-text-reveal]')];
    const blocks = [...page.querySelectorAll('[data-reveal]')].filter(el => !el.matches('.cd-photo') && !el.matches('[data-text-reveal]'));
    const photos = [...page.querySelectorAll('.cd-photo-window')];
    const parallaxPhotos = [...page.querySelectorAll('[data-parallax] .cd-photo-window')];
    const ease = 'power3.out';

    function scrollTo(target, focusTarget) {
        // Keep the real document scroll container: sticky elements and browser history stay native.
        const focus = () => focusTarget?.focus({ preventScroll: true });
        if (lenis) {
            // Lenis 1.3.26 reads the target's CSS scroll-margin-top; do not subtract the header twice.
            lenis.scrollTo(target, { offset: 0, lerp: .075, onComplete: focus });
        } else {
            target.scrollIntoView({ block: 'start', behavior: 'auto' });
            focus();
        }
    }
    window.CDShotHomeMotion = {
        animationsEnabled: canAnimate,
        scrollTo,
        pause: () => lenis?.stop(),
        resume: () => lenis?.start()
    };

    function updateParallax() {
        frame = 0;
        if (!lenis || reduced.matches || !gsap) return;
        const height = window.innerHeight;
        const offsets = [...visiblePhotos].map(photo => {
            const rect = photo.getBoundingClientRect();
            const progress = (height / 2 - rect.top - rect.height / 2) / (height + rect.height);
            return [photo, Math.max(-22, Math.min(22, progress * 65))];
        });
        offsets.forEach(([photo, y]) => gsap.set(photo.querySelector('img'), { y, force3D: true }));
    }
    function scheduleParallax() { if (!frame && visiblePhotos.size) frame = requestAnimationFrame(updateParallax); }

    function configureScroll() {
        if (lenis) { lenis.destroy(); lenis = null; }
        if (frame) { cancelAnimationFrame(frame); frame = 0; }
        if (desktop.matches && !reduced.matches && typeof window.Lenis === 'function') {
            lenis = new window.Lenis({
                lerp: .07,
                wheelMultiplier: .8,
                smoothWheel: true,
                syncTouch: false,
                autoRaf: true,
                anchors: false,
                stopInertiaOnNavigate: true,
                prevent: node => !!node.closest('dialog, [role="dialog"], [data-lenis-prevent]')
            });
            lenis.on('scroll', scheduleParallax);
            if (page.classList.contains('cd-menu-open')) lenis.stop();
        }
        page.dataset.homeScroll = lenis ? 'inertia' : 'native';
        page.dataset.scrollLerp = lenis ? '0.07' : '';
        if (gsap) parallaxPhotos.forEach(photo => gsap.set(photo.querySelector('img'), { y: 0 }));
        scheduleParallax();
    }

    function reveal(element) {
        if (seen.has(element)) return;
        seen.add(element);
        element.classList.remove('is-pending');
        if (element.matches('[data-text-reveal]')) {
            gsap.to(element.querySelectorAll('.cd-line-content'), { y: 0, opacity: 1, duration: 1.15, stagger: .16, ease, overwrite: 'auto' });
        } else if (element.matches('.cd-photo-window')) {
            gsap.to(element, { clipPath: 'inset(0% 0% 0% 0%)', opacity: 1, duration: 1.2, ease, overwrite: 'auto' });
            gsap.to(element.querySelector('img'), { scale: 1, duration: 1.3, ease, overwrite: 'auto' });
        } else {
            gsap.to(element, { y: 0, opacity: 1, duration: 1.05, ease, overwrite: 'auto' });
        }
        revealObserver?.unobserve(element);
    }

    function configureReveals() {
        revealObserver?.disconnect();
        parallaxObserver?.disconnect();
        visiblePhotos.clear();
        if (!canAnimate) return;
        const lines = headings.flatMap(heading => [...heading.querySelectorAll('.cd-line-content')]);
        const allTargets = [...lines, ...blocks, ...photos, ...photos.map(photo => photo.querySelector('img'))];
        gsap.killTweensOf(allTargets);
        page.classList.remove('cd-motion-ready');
        gsap.set(allTargets, { clearProps: 'transform,opacity,clipPath' });
        if (reduced.matches) return;
        page.classList.add('cd-motion-ready');
        revealObserver = new IntersectionObserver(entries => entries.forEach(entry => {
            if (entry.isIntersecting) reveal(entry.target);
        }), { threshold: .08, rootMargin: '0px 0px -5% 0px' });

        headings.forEach(heading => {
            if (seen.has(heading)) return;
            gsap.set(heading.querySelectorAll('.cd-line-content'), { y: 85, opacity: 0 });
            revealObserver.observe(heading);
        });
        blocks.forEach(block => {
            if (seen.has(block)) return;
            // A heading owns its own mask animation; animating its entire parent would double its travel.
            const travel = block.querySelector('[data-text-reveal]') ? 0 : 65;
            gsap.set(block, { y: travel, opacity: 0 });
            revealObserver.observe(block);
        });
        photos.forEach(photo => {
            if (seen.has(photo)) return;
            gsap.set(photo, { clipPath: 'inset(10% 0% 10% 0%)', opacity: 0 });
            gsap.set(photo.querySelector('img'), { scale: 1.08 });
            revealObserver.observe(photo);
        });
        parallaxObserver = new IntersectionObserver(entries => {
            entries.forEach(entry => entry.isIntersecting ? visiblePhotos.add(entry.target) : visiblePhotos.delete(entry.target));
            scheduleParallax();
        });
        parallaxPhotos.forEach(photo => parallaxObserver.observe(photo));
    }

    page.addEventListener('click', event => {
        const link = event.target.closest('a[href]');
        if (!lenis || !link || event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || link.target || link.hasAttribute('download')) return;
        const url = new URL(link.href, window.location.href);
        if (url.origin !== location.origin || url.pathname !== location.pathname || !url.hash) return;
        const target = document.getElementById(decodeURIComponent(url.hash.slice(1)));
        if (!target) return;
        event.preventDefault();
        target.setAttribute('tabindex', '-1');
        if (location.hash !== url.hash) history.pushState(null, '', url.hash);
        scrollTo(target, target);
    });
    page.addEventListener('focusin', event => {
        if (!canAnimate) return;
        const parent = event.target.closest('[data-reveal]');
        if (parent) {
            seen.add(parent);
            gsap.killTweensOf(parent);
            gsap.set(parent, { opacity: 1, y: 0 });
            const heading = parent.querySelector('[data-text-reveal]');
            if (heading) reveal(heading);
        }
    });
    desktop.addEventListener('change', configureScroll);
    reduced.addEventListener('change', () => { configureScroll(); configureReveals(); });
    window.addEventListener('hashchange', () => { if (lenis) lenis.scrollTo(window.scrollY, { immediate: true }); });
    window.addEventListener('pagehide', () => {
        lenis?.destroy(); lenis = null;
        if (frame) cancelAnimationFrame(frame); frame = 0;
        revealObserver?.disconnect(); parallaxObserver?.disconnect(); visiblePhotos.clear();
        gsap?.killTweensOf([...blocks, ...photos, ...headings.flatMap(heading => [...heading.querySelectorAll('.cd-line-content')])]);
    });
    window.addEventListener('pageshow', event => { if (event.persisted) { configureScroll(); configureReveals(); } });
    configureScroll();
    configureReveals();
})();
