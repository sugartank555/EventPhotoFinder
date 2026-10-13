(() => {
    const menu = document.getElementById('studio-menu');
    const desktop = matchMedia('(min-width: 992px)');
    menu?.addEventListener('hidden.bs.offcanvas', () => { if (desktop.matches) menu.removeAttribute('aria-hidden'); });
    desktop.addEventListener('change', event => {
        if (!menu) return;
        if (event.matches) { bootstrap.Offcanvas.getInstance(menu)?.hide(); menu?.removeAttribute('aria-hidden'); }
        else if (!menu?.classList.contains('show')) menu?.setAttribute('aria-hidden', 'true');
    });
    document.querySelectorAll('[data-confirm]').forEach(form => form.addEventListener('submit', event => { if (!confirm(form.dataset.confirm)) event.preventDefault(); }));
    document.querySelectorAll('[data-image-fallback]').forEach(image => {
        const fallback = () => { image.hidden = true; if (image.nextElementSibling) image.nextElementSibling.hidden = false; };
        image.addEventListener('error', fallback);
        if (image.complete && !image.naturalWidth) fallback();
    });
    document.querySelectorAll('[data-expiry-days]').forEach(button => button.addEventListener('click', () => {
        const input = document.getElementById('NgayHetHan');
        const date = new Date(button.dataset.start + 'T00:00:00Z');
        date.setUTCDate(date.getUTCDate() + Number(button.dataset.expiryDays) - 1);
        input.value = date.toISOString().slice(0, 10);
        input.reportValidity();
    }));
    document.querySelectorAll('[data-copy]').forEach(button => button.addEventListener('click', async () => {
        const input = document.getElementById(button.dataset.copy);
        const feedback = document.getElementById('copy-feedback');
        try { await navigator.clipboard.writeText(input.value); feedback.textContent = 'Đã sao chép liên kết.'; }
        catch { input.focus(); input.select(); feedback.textContent = 'Hãy nhấn Ctrl+C hoặc chọn Sao chép trên thiết bị để sao chép liên kết.'; }
    }));
    document.querySelectorAll('[data-selfie-form]').forEach(form => {
        let prepared = false;
        const input = form.querySelector('input[name="selfie"]');
        input?.addEventListener('change', () => { prepared = false; });
        form.addEventListener('submit', async event => {
            if (prepared) return;
            event.preventDefault();
            const file = input.files[0], submitter = event.submitter || form.querySelector('button[type="submit"],button:not([type])');
            let feedback = form.querySelector('[data-selfie-feedback]');
            if (!feedback) { feedback = document.createElement('p'); feedback.dataset.selfieFeedback = ''; feedback.setAttribute('role', 'status'); form.append(feedback); }
            feedback.textContent = '';
            if (!file) { input.reportValidity(); return; }
            if (file.size > 200 * 1048576) { feedback.textContent = 'Ảnh vượt giới hạn 200 MB. Hãy chọn ảnh nhỏ hơn.'; return; }
            if (!['image/jpeg', 'image/png', ''].includes(file.type)) { feedback.textContent = 'Hãy chọn ảnh JPEG hoặc PNG.'; return; }
            const originalLabel = submitter?.textContent;
            if (submitter) { submitter.disabled = true; submitter.textContent = 'Đang chuẩn bị ảnh…'; }
            let bitmap;
            try {
                bitmap = await createImageBitmap(file);
                if (bitmap.width * bitmap.height > 40000000) throw new Error('pixels');
                if (Math.max(bitmap.width, bitmap.height) > 4096 || file.size > 10 * 1048576) {
                    const scale = Math.min(1, 4096 / Math.max(bitmap.width, bitmap.height));
                    const canvas = document.createElement('canvas');
                    canvas.width = Math.max(1, Math.round(bitmap.width * scale)); canvas.height = Math.max(1, Math.round(bitmap.height * scale));
                    const context = canvas.getContext('2d');
                    context.fillStyle = '#fff'; context.fillRect(0, 0, canvas.width, canvas.height);
                    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
                    const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.95));
                    if (!blob) throw new Error('encode');
                    const transfer = new DataTransfer(); transfer.items.add(new File([blob], 'selfie-tim-anh.jpg', { type: 'image/jpeg' })); input.files = transfer.files;
                    canvas.width = 0; canvas.height = 0;
                }
                prepared = true;
                feedback.textContent = 'Đang tìm ảnh theo khuôn mặt…';
                if (submitter) { submitter.disabled = false; submitter.textContent = originalLabel; }
                form.requestSubmit(submitter);
            } catch (error) {
                feedback.textContent = error.message === 'pixels' ? 'Ảnh vượt 40 triệu pixel. Hãy cắt ảnh chân dung nhỏ hơn.' : 'Không đọc được ảnh. Hãy chọn một ảnh JPEG/PNG khác.';
                if (submitter) { submitter.disabled = false; submitter.textContent = originalLabel; }
            } finally { bitmap?.close(); }
        });
    });
    const viewer = document.getElementById('photo-viewer');
    let viewerPhotos = [], viewerIndex = 0, viewerGeneration = 0, viewerTrigger;
    function showPhoto(index, original = false) {
        if (!viewerPhotos.length) return;
        viewerIndex = (index + viewerPhotos.length) % viewerPhotos.length;
        const photo = viewerPhotos[viewerIndex], generation = ++viewerGeneration;
        const originalReady = photo.dataset.originalReady !== 'false';
        original = original && originalReady;
        const originalUrl = photo.dataset.originalUrl || photo.href;
        const download = new URL(originalUrl, location.href); download.searchParams.set('taiVe', 'true'); document.getElementById('viewer-download').href = download.href;
        const stage = document.getElementById('viewer-stage');
        const loading = document.getElementById('viewer-loading');
        loading.hidden = false; loading.textContent = original ? 'Đang tải ảnh gốc…' : 'Đang tải ảnh xem trước…';
        const originalButton = document.getElementById('viewer-original');
        if (originalButton) {
            originalButton.disabled = !originalReady;
            originalButton.textContent = !originalReady ? 'Ảnh gốc chưa sẵn sàng' : original ? 'Xem ảnh nhẹ' : 'Xem ảnh gốc';
            originalButton.setAttribute('aria-pressed', String(original));
        }
        const downloadLink = document.getElementById('viewer-download');
        downloadLink.hidden = !originalReady || downloadLink.dataset.downloadAllowed === 'false';
        const coverId = document.getElementById('viewer-cover-id');
        if (coverId) {
            coverId.value = photo.dataset.photoId || '';
            document.getElementById('viewer-cover').disabled = !coverId.value || photo.dataset.coverAllowed !== 'true';
        }
        document.getElementById('viewer-counter').textContent = (viewerIndex + 1) + ' / ' + viewerPhotos.length;
        document.getElementById('viewer-name').textContent = photo.dataset.photoName || photo.getAttribute('aria-label');
        const image = new Image(); image.alt = photo.dataset.photoName || 'Ảnh trong album';
        image.addEventListener('load', () => { if (generation === viewerGeneration) loading.hidden = true; });
        image.addEventListener('error', () => { if (generation === viewerGeneration) loading.textContent = 'Không tải được ảnh. Vui lòng thử mở lại hoặc chọn chất lượng khác.'; });
        stage.replaceChildren(image); image.src = original ? originalUrl : photo.href;
        document.getElementById('viewer-prev').disabled = viewerPhotos.length < 2;
        document.getElementById('viewer-next').disabled = viewerPhotos.length < 2;
    }
    document.addEventListener('click', event => {
        const trigger = event.target.closest('[data-lightbox]');
        if (!trigger || !viewer || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault(); viewerTrigger = trigger;
        viewerPhotos = [...document.querySelectorAll('[data-lightbox]')];
        viewer.showModal(); document.body.classList.add('viewer-open');
        showPhoto(viewerPhotos.indexOf(trigger)); document.getElementById('viewer-close').focus();
    });
    document.getElementById('viewer-original')?.addEventListener('click', () => showPhoto(viewerIndex, document.getElementById('viewer-original').getAttribute('aria-pressed') !== 'true'));
    document.getElementById('viewer-close')?.addEventListener('click', () => viewer.close());
    document.getElementById('viewer-prev')?.addEventListener('click', () => showPhoto(viewerIndex - 1));
    document.getElementById('viewer-next')?.addEventListener('click', () => showPhoto(viewerIndex + 1));
    viewer?.addEventListener('keydown', event => {
        if (event.key === 'Escape') { event.preventDefault(); viewer.close(); return; }
        if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') { event.preventDefault(); showPhoto(viewerIndex + (event.key === 'ArrowLeft' ? -1 : 1)); }
    });
    viewer?.addEventListener('close', () => {
        viewerGeneration++; document.getElementById('viewer-stage').replaceChildren();
        document.body.classList.remove('viewer-open'); viewerTrigger?.focus();
    });
    viewer?.addEventListener('click', event => { if (event.target === viewer || event.target.id === 'viewer-stage') viewer.close(); });
    let swipeStart;
    viewer?.addEventListener('touchstart', event => { swipeStart = event.changedTouches[0].clientX; }, { passive: true });
    viewer?.addEventListener('touchend', event => {
        if (swipeStart === undefined) return;
        const movement = event.changedTouches[0].clientX - swipeStart;
        if (Math.abs(movement) > 60) showPhoto(viewerIndex + (movement < 0 ? 1 : -1));
        swipeStart = undefined;
    }, { passive: true });
    const selections = [...document.querySelectorAll('[data-match-select]')];
    const selectAll = document.querySelector('[data-select-matches]');
    const downloadSelected = document.querySelector('[data-download-selected]');
    function updateSelections() {
        const chosen = selections.filter(box => box.checked); const selected = chosen.length; const bytes = chosen.reduce((sum, box) => sum + Number(box.dataset.size || 0), 0);
        const label = document.querySelector('[data-selected-count]');
        if (label) label.textContent = selected + ' ảnh đã chọn · ' + (bytes / 1048576).toFixed(1) + ' MB';
        if (downloadSelected) downloadSelected.disabled = selected === 0 || selected > 25 || bytes > 500 * 1048576;
        if (selectAll) { selectAll.checked = selected === Math.min(25, selections.length); selectAll.indeterminate = selected > 0 && !selectAll.checked; }
    }
    selectAll?.addEventListener('change', () => {
        const checked = selectAll.checked; let count = 0, total = 0;
        selections.forEach(box => {
            const size = Number(box.dataset.size || 0);
            box.checked = checked && count < 25 && total + size <= 500 * 1048576;
            if (box.checked) { count++; total += size; }
        });
        updateSelections();
    });
    selections.forEach(box => box.addEventListener('change', () => {
        if (selections.filter(item => item.checked).length > 25) { box.checked = false; alert('Mỗi lượt tải ZIP tối đa 25 ảnh.'); }
        updateSelections();
    }));
    document.getElementById('download-selected')?.addEventListener('submit', event => {
        const chosen = selections.filter(box => box.checked); const selected = chosen.length; const bytes = chosen.reduce((sum, box) => sum + Number(box.dataset.size || 0), 0);
        if (!selected || selected > 25 || bytes > 500 * 1048576) { event.preventDefault(); return; }
        const label = document.querySelector('[data-selected-count]'); if (label) label.textContent = 'Đang chuẩn bị tải ' + selected + ' ảnh gốc…';
    });
    const progress = document.querySelector('[data-progress-url]');
    if (!progress) return;
    let stopped = false;
    let failures = 0;
    let galleryState = "";
    async function poll() {
        if (stopped) return;
        if (document.hidden) { setTimeout(poll, 1000); return; }
        const feedback = document.getElementById('poll-status');
        try {
            const response = await fetch(progress.dataset.progressUrl, { credentials: 'same-origin', headers: { Accept: 'application/json' }, cache: 'no-store' });
            if (!response.ok || !response.headers.get('content-type')?.includes('application/json')) throw new Error('unavailable');
            const state = await response.json();
            progress.querySelectorAll('[data-count]').forEach(element => { element.textContent = Number(state[element.dataset.count]).toLocaleString('vi-VN'); });
            const badge = document.getElementById('album-status');
            badge.textContent = state.trangThai;
            badge.className = 'badge tone-' + (['success', 'danger', 'warning', 'info', 'secondary'].includes(state.mau) ? state.mau : 'secondary');
            const summary = document.querySelector('[data-job-summary]');
            const job = state.jobs[0];
            if (summary && job) {
                let row = summary.querySelector('.job-item');
                if (!row) {
                    row = document.createElement('div');
                    row.className = 'job-item';
                    row.innerHTML = '<div><strong data-job-name></strong><small><span data-job-number></span> · <span data-job-state></span></small></div><progress max="100"></progress><span data-job-percent></span><p data-job-error class="text-danger" hidden></p>';
                    summary.replaceChildren(row);
                }
                row.dataset.jobId = String(job.id);
                row.querySelector('[data-job-name]').textContent = job.ten;
                row.querySelector('[data-job-number]').textContent = '#' + job.id;
                row.querySelector('[data-job-state]').textContent = job.trangThai;
                row.querySelector('progress').value = job.tienDo;
                row.querySelector('progress').setAttribute('aria-label', 'Tiến độ tác vụ ' + job.id);
                row.querySelector('[data-job-percent]').textContent = job.tienDo + '%';
                const error = row.querySelector('[data-job-error]');
                error.textContent = job.loi || '';
                error.hidden = !job.loi;
            } else if (summary) {
                const empty = document.createElement('p');
                empty.textContent = 'Chưa có tác vụ.';
                summary.replaceChildren(empty);
            }
            const gallery = document.getElementById('drive-gallery');
            const signature = JSON.stringify(state.anh);
            if (gallery && signature !== galleryState) {
                galleryState = signature;
                let grid = gallery.querySelector('.photo-grid');
                if (!grid) { grid = document.createElement('div'); grid.className = 'photo-grid'; gallery.replaceChildren(grid); }
                const keep = new Set(state.anh.map(photo => String(photo.id)));
                [...grid.children].forEach(tile => { if (!keep.has(tile.dataset.photoId)) tile.remove(); });
                state.anh.forEach((photo, index) => {
                    let tile = [...grid.children].find(node => node.dataset.photoId === String(photo.id));
                    if (!tile) { tile = document.createElement('div'); tile.className = 'photo-tile'; tile.dataset.photoId = String(photo.id); }
                    // Keep the same image element while its source is unchanged: no repeated downloads.
                    if (tile.dataset.photoUrl !== (photo.url || '') || !tile.children.length) {
                        tile.dataset.photoUrl = photo.url || '';
                        tile.replaceChildren();
                        if (photo.url) {
                            const img = document.createElement('img'); img.src = photo.url; img.alt = photo.ten; img.loading = index < 8 ? 'eager' : 'lazy'; img.decoding = 'async';
                            img.addEventListener('error', () => { img.alt = 'Chưa tải được ảnh xem trước'; delete tile.dataset.photoUrl; galleryState = ''; });
                            tile.append(img);
                        } else { const placeholder = document.createElement('div'); placeholder.className = 'photo-placeholder'; placeholder.textContent = '▧'; tile.append(placeholder); }
                        const name = document.createElement('strong');
                        const status = document.createElement('span'); status.className = 'badge tone-secondary';
                        tile.append(name, status);
                    }
                    let opener = tile.querySelector('.photo-open');
                    if (photo.xemUrl) {
                        if (!opener) { opener = document.createElement('a'); opener.className = 'photo-open'; opener.dataset.lightbox = ''; tile.append(opener); }
                        opener.href = photo.xemUrl; opener.dataset.originalUrl = photo.gocUrl || photo.xemUrl; opener.dataset.coverAllowed = String(photo.chonBia); opener.dataset.originalReady = String(photo.gocSanSang); opener.dataset.photoName = photo.ten; opener.dataset.photoId = String(photo.id); opener.setAttribute('aria-label', 'Xem ảnh ' + photo.ten);
                    } else { opener?.remove(); }
                    tile.querySelector('strong').textContent = photo.ten; tile.querySelector('strong').title = photo.ten;
                    tile.querySelector('.badge').textContent = photo.trangThai;
                    if (grid.children[index] !== tile) grid.insertBefore(tile, grid.children[index] || null);
                });
                if (!state.anh.length) { grid.className = 'empty'; grid.textContent = state.dangXuLy ? 'Đang đọc ảnh thu nhỏ từ Drive…' : 'Chưa có ảnh JPEG/PNG được nhập.'; }
            }
            if (viewer?.open) {
                const opened = viewerPhotos[viewerIndex];
                const updated = state.anh.find(photo => String(photo.id) === opened.dataset.photoId);
                if (updated?.xemUrl) {
                    const changed = new URL(updated.xemUrl, location.href).href !== opened.href;
                    opened.href = updated.xemUrl;
                    opened.dataset.originalUrl = updated.gocUrl || updated.xemUrl;
                    const wasOriginalReady = !document.getElementById('viewer-original').disabled;
                    opened.dataset.coverAllowed = String(updated.chonBia);
                    opened.dataset.originalReady = String(updated.gocSanSang);
                    const cover = document.getElementById('viewer-cover');
                    if (cover) cover.disabled = !updated.chonBia;
                    if (changed || wasOriginalReady !== updated.gocSanSang) showPhoto(viewerIndex, document.getElementById('viewer-original').getAttribute('aria-pressed') === 'true');
                }
            }
            failures = 0;
            feedback.textContent = state.thongBao || (state.dangXuLy ? 'Đang tải ảnh từ Drive. Ảnh sẽ tự hiện khi tải xong.' : 'Đã cập nhật ảnh và tiến trình mới nhất.');
            if (!state.dangXuLy) { stopped = true; return; }
        } catch {
            failures++;
            feedback.textContent = 'Chưa cập nhật được tiến trình. Thử tải lại trang hoặc đăng nhập lại.';
            if (failures >= 3) { stopped = true; return; }
        }
        setTimeout(poll, 1000);
    }
    poll();
    window.addEventListener('pagehide', () => { stopped = true; });
})();













