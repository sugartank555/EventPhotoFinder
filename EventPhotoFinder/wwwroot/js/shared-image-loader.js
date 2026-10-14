(() => {
    'use strict';
    const gallery = document.querySelector('[data-shared-progress-url]') ||
        (document.querySelector('img[data-photo-src]') ? document : null);
    if (!gallery) return;
    const limit = window.matchMedia('(max-width: 767px)').matches ? 3 : 6;
    const jobs = new Map(), queue = [];
    let active = 0, paused = false, started = false, startTimer;
    function pump() {
        if (paused || !started) return;
        while (active < limit && queue.length) {
            const job = queue.shift();
            if (job.state !== 'queued' || !job.visible) continue;
            job.state = 'loading'; active++;
            job.image.loading = 'eager'; // Visibility is already managed by this queue.
            job.image.closest('.photo-tile')?.classList.add('photo-loading');
            const finish = () => {
                if (job.state !== 'loading') return;
                clearTimeout(job.timer);
                job.image.removeEventListener('load', finish);
                job.image.removeEventListener('error', finish);
                job.state = 'done'; active--; pump();
            };
            job.cancel = () => {
                clearTimeout(job.timer);
                job.image.removeEventListener('load', finish);
                job.image.removeEventListener('error', finish);
                if (job.state === 'loading') active--;
                job.state = 'idle';
                // Never assign an empty src: some browsers request the document itself.
                job.image.removeAttribute('src');
            };
            job.image.addEventListener('load', finish);
            job.image.addEventListener('error', finish);
            job.timer = setTimeout(() => {
                if (job.state !== 'loading' || paused) return;
                job.cancel(); job.state = 'done';
                job.image.dispatchEvent(new Event('error')); pump();
            }, 20000);
            job.image.src = job.url;
        }
    }
    function enqueue(job) {
        if (!job.visible || job.state !== 'idle') return;
        job.state = 'queued'; queue.push(job); pump();
    }
    const observer = typeof IntersectionObserver === 'function' ? new IntersectionObserver(entries => {
        for (const entry of entries) {
            const job = jobs.get(entry.target);
            if (job && entry.isIntersecting) { job.visible = true; enqueue(job); }
        }
    }, { rootMargin: '200px' }) : null;
    function schedule(image, url) {
        let job = jobs.get(image);
        if (job && job.url === url) return;
        if (job) {
            if (job.state === 'loading') job.cancel();
            job.url = url; job.state = 'idle'; enqueue(job);
        } else {
            job = { image, url, state: 'idle', visible: !observer };
            jobs.set(image, job);
            if (observer) observer.observe(image); else enqueue(job);
        }
        image.dataset.photoSrc = url;
    }
    function release(image) {
        const job = jobs.get(image);
        if (!job) return;
        if (job.state === 'loading') job.cancel();
        job.state = 'done'; observer?.unobserve(image); jobs.delete(image); pump();
    }
    window.SharedImageLoader = { schedule, release };
    gallery.querySelectorAll('img[data-photo-src]').forEach(image => schedule(image, image.dataset.photoSrc));
    function resume() {
        clearTimeout(startTimer);
        startTimer = setTimeout(() => {
            if (paused) return;
            started = true; for (const job of jobs.values()) enqueue(job); pump();
        }, 250);
    }
    window.addEventListener('pagehide', () => {
        paused = true; started = false; clearTimeout(startTimer); queue.length = 0;
        for (const job of jobs.values()) {
            if (job.state === 'loading') job.cancel();
            else if (job.state === 'queued') job.state = 'idle';
        }
    });
    window.addEventListener('pageshow', event => { if (event.persisted) { paused = false; resume(); } });
    resume();
})();
