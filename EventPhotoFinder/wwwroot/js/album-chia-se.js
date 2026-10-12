(() => {
    const gallery = document.querySelector('[data-shared-progress-url]');
    if (!gallery || gallery.dataset.pending !== 'true') return;
    const feedback = gallery.querySelector('[data-shared-progress-message]');
    const refreshKey = 'epf-gallery-refresh:' + location.pathname;
    let failures = 0;
    async function poll() {
        if (document.hidden) { setTimeout(poll, 2500); return; }
        try {
            const response = await fetch(gallery.dataset.sharedProgressUrl, { credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error('unavailable');
            const state = await response.json();
            const changed = state.total !== Number(gallery.dataset.total) || state.completed !== Number(gallery.dataset.completed);
            if (changed) {
                // Avoid discarding a selfie selected for submission, an open viewer or photo selection.
                const busy = document.querySelector('input[name="selfie"]')?.files.length || document.querySelector('#photo-viewer')?.open || document.querySelector('[data-match-select]:checked');
                let recentRefresh = 0;
                try { recentRefresh = Number(sessionStorage.getItem(refreshKey) || 0); } catch {}
                if (!busy && (!state.pending || Number(gallery.dataset.total) === 0 || Date.now() - recentRefresh >= 10000)) {
                    try { sessionStorage.setItem(refreshKey, String(Date.now())); } catch {}
                    location.reload(); return;
                }
                feedback.hidden = false;
                feedback.textContent = 'Có ảnh mới sẵn sàng. ';
                const refresh = document.createElement('button'); refresh.type = 'button'; refresh.className = 'btn btn-sm btn-outline-primary'; refresh.textContent = 'Cập nhật ảnh'; refresh.addEventListener('click', () => location.reload()); feedback.append(refresh);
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
