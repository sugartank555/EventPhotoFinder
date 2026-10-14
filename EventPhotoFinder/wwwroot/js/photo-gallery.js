(() => {
    const now = () => globalThis.performance?.now?.() ?? Date.now();
    const stats = window.EventPhotoPerformance = { updates: 0, lastDomUpdateMs: 0, loaded: 0, errors: 0, lastImageLoadMs: 0 };
    function watch(image) {
        if (image.dataset.watched) return;
        image.dataset.watched = 'true';
        const tile = image.closest('.photo-tile');
        if (!tile) return;
        image.dataset.loadStarted = String(now());
        const ready = () => { stats.loaded++; stats.lastImageLoadMs = now() - Number(image.dataset.loadStarted); tile.classList.remove('photo-loading', 'photo-error'); tile.querySelector('[data-image-retry]')?.remove(); };
        const failed = () => {
            stats.errors++;
            tile.classList.remove('photo-loading'); tile.classList.add('photo-error');
            if (tile.querySelector('[data-image-retry]')) return;
            const retry = document.createElement('button'); retry.type = 'button'; retry.dataset.imageRetry = '';
            retry.className = 'photo-retry'; retry.textContent = 'Thử tải lại ảnh';
            retry.addEventListener('click', () => {
                retry.remove(); tile.classList.remove('photo-error'); tile.classList.add('photo-loading');
                // Re-enter the authorized endpoint for a fresh signature. No automatic retry loop.
                const url = new URL(tile.dataset.photoUrl || image.src, location.href);
                url.searchParams.set('retry', Date.now()); image.hidden = false; image.dataset.loadStarted = String(now());
                if (image.dataset.photoSrc && window.SharedImageLoader) window.SharedImageLoader.schedule(image, url.href);
                else image.src = url.href;
            });
            tile.append(retry);
        };
        image.addEventListener('load', ready); image.addEventListener('error', failed);
        if (image.dataset.photoSrc && !image.getAttribute('src')) tile.classList.add('photo-loading');
        else if (image.complete) { if (image.naturalWidth) ready(); else failed(); }
        else tile.classList.add('photo-loading');
    }
    function update(gallery, photos, shared = false) {
        const started = now();
        const managed = Boolean(window.SharedImageLoader && (shared || gallery.id === 'drive-gallery' || gallery.querySelector('[data-photo-src]')));
        let grid = gallery.querySelector('.photo-grid');
        if (!grid) { grid = document.createElement('div'); grid.className = 'photo-grid'; gallery.querySelector('.shared-empty')?.remove(); gallery.querySelector('.empty')?.remove(); gallery.append(grid); }
        const existing = new Map([...grid.children].map(tile => [tile.dataset.photoId, tile]));
        for (const [index, photo] of photos.entries()) {
            let tile = existing.get(String(photo.id));
            if (!tile) { tile = document.createElement('div'); tile.className = 'photo-tile'; tile.dataset.photoId = String(photo.id); grid.append(tile); }
            let image = tile.querySelector('img');
            if (photo.url && !image) {
                tile.querySelector('.photo-placeholder')?.remove();
                image = document.createElement('img'); image.alt = photo.ten;
                if (managed) { image.width = photo.width > 0 ? photo.width : 1200; image.height = photo.height > 0 ? photo.height : 800; }
                image.loading = index < 8 ? 'eager' : 'lazy'; image.fetchPriority = index < 4 ? 'high' : 'auto'; image.decoding = 'async'; tile.append(image);
            }
            if (image) {
                const old = tile.dataset.photoUrl || image.getAttribute('src');
                tile.dataset.photoUrl = photo.url || '';
                if (photo.url && old !== photo.url) {
                    tile.classList.add('photo-loading'); image.hidden = false; image.dataset.loadStarted = String(now());
                    if (managed) window.SharedImageLoader.schedule(image, photo.url);
                    else image.src = photo.url;
                }
                watch(image);
            }
            let opener = tile.querySelector('.photo-open');
            if (photo.xemUrl) {
                if (!opener) { opener = document.createElement('a'); opener.className = 'photo-open'; opener.dataset.lightbox = ''; tile.append(opener); }
                opener.href = photo.xemUrl; opener.dataset.originalUrl = photo.gocUrl || photo.xemUrl;
                opener.dataset.coverAllowed = String(photo.chonBia); opener.dataset.originalReady = String(photo.gocSanSang);
                opener.dataset.photoName = photo.ten; opener.dataset.photoId = String(photo.id); opener.setAttribute('aria-label', 'Xem ảnh ' + photo.ten);
            }
            let name = tile.querySelector('strong');
            if (!name) { name = document.createElement('strong'); tile.append(name); }
            name.textContent = photo.ten; name.title = photo.ten;
            if (!shared) {
                let status = tile.querySelector('.badge');
                if (!status) { status = document.createElement('span'); status.className = 'badge tone-secondary'; tile.append(status); }
                status.textContent = photo.trangThai;
            }
            if (shared && photo.taiAnh && photo.gocSanSang && document.getElementById('download-selected') && !tile.querySelector('[data-match-select]')) {
                const label = document.createElement('label'); label.className = 'match-select';
                const checkbox = document.createElement('input'); checkbox.type = 'checkbox'; checkbox.name = 'hinhAnhIds'; checkbox.value = photo.id;
                checkbox.setAttribute('form', 'download-selected'); checkbox.dataset.matchSelect = ''; checkbox.dataset.size = photo.size;
                checkbox.setAttribute('aria-label', 'Chọn ' + photo.ten); label.append(checkbox); tile.append(label);
            }
        }
        // Stable ascending pages keep existing nodes and scroll position. The server caps each page at 48.
        const keep = new Set(photos.map(p => String(p.id)));
        for (const [id, tile] of existing) if (!keep.has(id)) {
            const image = tile.querySelector('img');
            if (image) window.SharedImageLoader?.release(image);
            tile.remove();
        }
        window.EventPhotoViewer?.refresh();
        stats.updates++; stats.lastDomUpdateMs = now() - started;
    }
    document.querySelectorAll('.photo-tile img').forEach(watch);
    window.EventPhotoGallery = { update };
})();
