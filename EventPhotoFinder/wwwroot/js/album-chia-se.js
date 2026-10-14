(() => {
    const gallery = document.querySelector('[data-shared-progress-url]');
    if (!gallery || gallery.dataset.pending !== 'true') return;
    const feedback = gallery.querySelector('[data-shared-progress-message]');
    let failures = 0;
    let photoState = '';
    let stopped = false, timer, controller, generation = 0;
    const later = delay => { clearTimeout(timer); if (!stopped) timer = setTimeout(poll, delay); };
    async function poll() {
        if (stopped) return;
        if (document.hidden) { later(2500); return; }
        const version = generation;
        const request = controller = new AbortController();
        const timeout = setTimeout(() => request.abort(), 15000);
        try {
            const response = await fetch(gallery.dataset.sharedProgressUrl, { credentials: 'same-origin', cache: 'no-store', signal: controller.signal });
            if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error('unavailable');
            const state = await response.json();
            if (stopped || version !== generation) return;
            const changed = state.total !== Number(gallery.dataset.total) || state.completed !== Number(gallery.dataset.completed);
            if (state.anh && window.EventPhotoGallery) {
                const signature = JSON.stringify(state.anh);
                if (signature !== photoState) { window.EventPhotoGallery.update(gallery, state.anh, true); photoState = signature; }
                gallery.dataset.total = String(state.total); gallery.dataset.completed = String(state.completed);
                feedback.hidden = !state.pending;
                feedback.textContent = `Đã có ${state.total} ảnh · ${state.completed} bản gốc sẵn sàng${state.pending ? ' · Đang nhập tiếp…' : ''}`;
                const count = document.querySelector('.shared-count b'); if (count) count.textContent = state.total;
                if (state.pages > 1) {
                    let nav = gallery.querySelector('.shared-pagination');
                    if (!nav) { nav = document.createElement('nav'); nav.className = 'shared-pagination'; nav.setAttribute('aria-label', 'Chuyển trang ảnh'); gallery.append(nav); }
                    const source = new URL(gallery.dataset.sharedProgressUrl, location.href);
                    const page = Number(source.searchParams.get('page') || 1);
                    const navSignature = `${page}:${state.pages}`;
                    if (nav.dataset.signature !== navSignature) {
                    nav.dataset.signature = navSignature; nav.replaceChildren();
                    for (const next of [page - 1, page + 1]) if (next >= 1 && next <= state.pages) {
                        const link = document.createElement('a'); const url = new URL(source.href);
                        url.pathname = url.pathname.replace(/\/tien-do$/, ''); url.searchParams.set('page', next);
                        link.href = url.href; link.textContent = next < page ? '← Trang trước' : 'Trang sau →'; nav.append(link);
                    }
                    const label = document.createElement('span'); label.textContent = `Trang ${page} / ${state.pages}`; nav.append(label);
                    }
                }
            } else if (changed) {
                // Keep in-flight images, selected photos and selfies intact. A full
                // reload can repeatedly cancel slow image downloads during imports.
                feedback.hidden = false;
                if (!feedback.querySelector('button')) {
                    feedback.textContent = 'Có ảnh mới sẵn sàng. ';
                    const refresh = document.createElement('button'); refresh.type = 'button'; refresh.className = 'btn btn-sm btn-outline-primary'; refresh.textContent = 'Cập nhật ảnh'; refresh.addEventListener('click', () => location.reload()); feedback.append(refresh);
                }
            }
            failures = 0;
            if (!state.pending) { gallery.dataset.pending = 'false'; if (!changed) { feedback.hidden = true; } return; }
        } catch {
            if (stopped || version !== generation) return;
            if (++failures >= 3) { feedback.hidden = false; feedback.textContent = 'Chưa cập nhật được ảnh. Vui lòng tải lại trang.'; return; }
        } finally { clearTimeout(timeout); if (controller === request) controller = null; }
        if (stopped || version !== generation) return;
        later(2500);
    }
    window.addEventListener('pagehide', () => { stopped = true; generation++; clearTimeout(timer); controller?.abort(); });
    window.addEventListener('pageshow', event => { if (event.persisted && gallery.dataset.pending === 'true') { stopped = false; later(1500); } });
    later(1500);
})();
