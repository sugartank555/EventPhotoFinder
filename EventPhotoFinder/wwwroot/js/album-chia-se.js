(() => {
    const gallery = document.querySelector('[data-shared-progress-url]');
    if (!gallery || gallery.dataset.pending !== 'true') return;
    const feedback = gallery.querySelector('[data-shared-progress-message]');
    let failures = 0;
    async function poll() {
        if (document.hidden) { setTimeout(poll, 2500); return; }
        try {
            const response = await fetch(gallery.dataset.sharedProgressUrl, { credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error('unavailable');
            const state = await response.json();
            const changed = state.total !== Number(gallery.dataset.total) || state.completed !== Number(gallery.dataset.completed);
            if (changed) {
                // Keep in-flight images, selected photos and selfies intact. A full
                // reload can repeatedly cancel slow image downloads during imports.
                feedback.hidden = false;
                if (!feedback.querySelector('button')) {
                    feedback.textContent = 'Có ảnh mới sẵn sàng. ';
                    const refresh = document.createElement('button'); refresh.type = 'button'; refresh.className = 'btn btn-sm btn-outline-primary'; refresh.textContent = 'Cập nhật ảnh'; refresh.addEventListener('click', () => location.reload()); feedback.append(refresh);
                }
            }
            failures = 0;
            if (!state.pending) { if (!changed) { feedback.hidden = true; } return; }
        } catch {
            if (++failures >= 3) { feedback.hidden = false; feedback.textContent = 'Chưa cập nhật được ảnh. Vui lòng tải lại trang.'; return; }
        }
        setTimeout(poll, 2500);
    }
    setTimeout(poll, 1500);
})();
