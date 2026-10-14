document.querySelectorAll('[data-password-toggle]').forEach(button => {
    button.addEventListener('click', () => {
        const input = document.getElementById(button.dataset.passwordToggle);
        if (!input) return;
        const showing = input.type === 'password';
        input.type = showing ? 'text' : 'password';
        button.textContent = showing ? 'Ẩn' : 'Hiện';
        button.setAttribute('aria-pressed', String(showing));
        button.setAttribute('aria-label', showing ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
    });
});

(() => {
    const form = document.querySelector('[data-login-form]');
    if (!form || typeof fetch !== 'function' || typeof AbortController !== 'function') return;
    const button = form.querySelector('[type="submit"]');
    const label = button.querySelector('span');
    const feedback = form.querySelector('[data-login-feedback]');
    const initialLabel = label.textContent;
    let pending = false, leaving = false, request = null, timeout, generation = 0;
    const reset = () => { pending = false; button.disabled = false; label.textContent = initialLabel; form.removeAttribute('aria-busy'); };
    function show(message) { feedback.hidden = false; feedback.textContent = message; }
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (pending || leaving || !form.checkValidity()) return;
        // Preserve existing unobtrusive validation, including email format rules.
        if (window.jQuery?.validator && !window.jQuery(form).valid()) return;
        const version = generation;
        const current = request = new AbortController();
        pending = true; button.disabled = true; label.textContent = 'Đang đăng nhập…';
        form.setAttribute('aria-busy', 'true'); feedback.hidden = true;
        const summary = form.querySelector('[data-valmsg-summary]'); if (summary) summary.hidden = true;
        timeout = setTimeout(() => current.abort(), 30000);
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin',
                cache: 'no-store', headers: { Accept: 'application/json' }, signal: current.signal });
            if (leaving || version !== generation) return;
            if (!response.headers.get('content-type')?.includes('application/json'))
                throw new Error(response.status === 400 ? 'Phiên biểu mẫu đã hết hạn. Vui lòng tải lại trang rồi đăng nhập.' : 'Chưa kết nối được máy chủ. Vui lòng thử lại.');
            const result = await response.json();
            if (leaving || version !== generation) return;
            if (!response.ok) { show(result.errors?.join(' ') || 'Không thể đăng nhập. Vui lòng kiểm tra thông tin.'); return; }
            const target = new URL(result.redirectUrl, location.href);
            if (!result.redirectUrl || target.origin !== location.origin || !['http:', 'https:'].includes(target.protocol) || target.username || target.password)
                throw new Error('Địa chỉ chuyển trang không hợp lệ. Vui lòng tải lại trang.');
            clearTimeout(timeout);
            // Never leave a POST in the browser's navigation history.
            form.querySelector('[name="MatKhau"]').value = '';
            location.replace(target.href);
            leaving = true;
        } catch (error) {
            if (!leaving && version === generation)
                show(error.name === 'AbortError' ? 'Kết nối quá lâu. Bạn có thể bấm Đăng nhập để thử lại.' :
                    (error instanceof TypeError ? 'Kết nối bị gián đoạn. Vui lòng thử đăng nhập lại.' : error.message));
        } finally {
            if (version === generation) { clearTimeout(timeout); request = null; if (!leaving) reset(); }
        }
    });
    window.addEventListener('pagehide', () => { leaving = true; generation++; clearTimeout(timeout); request?.abort(); reset(); });
    window.addEventListener('pageshow', event => { if (event.persisted) { leaving = false; reset(); feedback.hidden = true; } });
})();
