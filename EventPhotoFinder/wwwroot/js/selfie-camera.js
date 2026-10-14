(() => {
    document.querySelectorAll('[data-selfie-camera]').forEach(control => {
        const form = control.closest('form'), input = form.querySelector('input[name="selfie"]');
        const dialog = control.querySelector('dialog'), video = control.querySelector('video'), preview = control.querySelector('img');
        const get = name => control.querySelector(`[data-camera-${name}]`);
        const status = get('status'), capture = get('capture'), retake = get('retake'), use = get('use');
        let generation = 0, stream, blob, previewUrl;
        function stop() {
            generation++;
            stream?.getTracks().forEach(track => track.stop());
            stream = undefined; video.srcObject = null;
            capture.disabled = true;
        }
        function clearPreview() {
            if (previewUrl) URL.revokeObjectURL(previewUrl);
            previewUrl = undefined; blob = undefined;
            preview.removeAttribute('src'); preview.hidden = true;
        }
        function close() { stop(); clearPreview(); if (dialog.open) dialog.close(); }
        async function start() {
            stop(); clearPreview();
            const current = generation;
            video.hidden = false; capture.hidden = false; retake.hidden = true; use.hidden = true;
            status.textContent = 'Đang mở camera…';
            if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
                video.hidden = true;
                status.textContent = 'Camera cần kết nối HTTPS và trình duyệt hỗ trợ. Bạn vẫn có thể chọn ảnh có sẵn.';
                return;
            }
            try {
                const acquired = await navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: { ideal: 'user' }, width: { ideal: 1920 }, height: { ideal: 1920 } } });
                if (current !== generation || !dialog.open) { acquired.getTracks().forEach(track => track.stop()); return; }
                stream = acquired; video.srcObject = stream;
                await video.play();
                if (current !== generation || !dialog.open) return;
                status.textContent = 'Giữ máy ổn định rồi bấm Chụp ảnh.';
                capture.disabled = false;
            } catch (error) {
                if (current !== generation || !dialog.open) return;
                stop(); video.hidden = true;
                status.textContent = error.name === 'NotAllowedError' ? 'Bạn chưa cấp quyền camera. Hãy cho phép camera trong trình duyệt hoặc chọn ảnh có sẵn.' : 'Không mở được camera. Hãy đóng ứng dụng đang dùng camera, thử lại hoặc chọn ảnh có sẵn.';
                retake.hidden = false;
            }
        }
        get('open').addEventListener('click', () => {
            if (dialog.open) return;
            dialog.showModal(); start();
        });
        capture.addEventListener('click', async () => {
            if (!stream || !video.videoWidth || !video.videoHeight || capture.disabled) return;
            const current = generation;
            capture.disabled = true;
            const canvas = document.createElement('canvas');
            const scale = Math.min(1, 1920 / Math.max(video.videoWidth, video.videoHeight));
            canvas.width = Math.max(1, Math.round(video.videoWidth * scale));
            canvas.height = Math.max(1, Math.round(video.videoHeight * scale));
            try {
                canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
                const captured = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.95));
                if (current !== generation || !dialog.open) return;
                if (!captured) throw new Error('encode');
                stop(); clearPreview(); blob = captured;
                previewUrl = URL.createObjectURL(blob); preview.src = previewUrl;
                video.hidden = true; preview.hidden = false; capture.hidden = true; retake.hidden = false; use.hidden = false;
                status.textContent = 'Kiểm tra ảnh rõ mặt. Dùng ảnh này hoặc chụp lại.';
            } catch {
                if (current !== generation || !dialog.open) return;
                capture.disabled = false; status.textContent = 'Không chụp được ảnh. Hãy thử lại hoặc chọn ảnh có sẵn.';
            } finally { canvas.width = 0; canvas.height = 0; }
        });
        use.addEventListener('click', () => {
            if (!blob) return;
            try {
                const transfer = new DataTransfer();
                transfer.items.add(new File([blob], 'selfie-camera.jpg', { type: 'image/jpeg' }));
                input.files = transfer.files;
                input.dispatchEvent(new Event('change', { bubbles: true }));
                get('selection').textContent = 'Đã chọn selfie. Bấm lọc ảnh để tìm.';
                close();
            } catch { status.textContent = 'Trình duyệt không hỗ trợ chọn ảnh vừa chụp. Hãy chọn ảnh có sẵn.'; }
        });
        retake.addEventListener('click', start);
        get('close').addEventListener('click', close);
        get('upload').addEventListener('click', () => { close(); input.click(); });
        input.addEventListener('change', () => { get('selection').textContent = ''; close(); });
        dialog.addEventListener('cancel', close);
        dialog.addEventListener('close', () => { stop(); clearPreview(); });
        window.addEventListener('pagehide', close);
        document.addEventListener('visibilitychange', () => { if (document.hidden) close(); });
    });
})();
