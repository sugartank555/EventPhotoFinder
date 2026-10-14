(() => {
    'use strict';
    document.querySelectorAll('[data-selfie-form]').forEach(form => {
        const input = form.querySelector('input[name="selfie"]');
        const feedback = form.querySelector('[data-selfie-feedback]');
        if (!input || !feedback) return;
        const limit = Number(form.dataset.selfieMaxMb || 200) * 1024 * 1024;
        function validate() {
            const file = input.files?.[0];
            let error = '';
            if (file && (file.size <= 0 || file.size > limit)) error = `Ảnh cần có dung lượng từ 1 byte đến ${limit / 1024 / 1024} MB. Chọn ảnh nhỏ hơn để thử lại.`;
            else if (file && (!/\.(jpe?g|png)$/i.test(file.name) || file.type && !['image/jpeg', 'image/png'].includes(file.type))) error = 'Chọn ảnh JPEG hoặc PNG. Nếu ảnh là HEIC, hãy chuyển sang JPEG trước khi tìm.';
            input.setCustomValidity(error);
            feedback.textContent = error || (file ? 'Đã chọn ảnh. Xác nhận đồng ý rồi bấm tìm ảnh.' : 'Chọn ảnh rõ mặt hoặc chụp bằng camera để bắt đầu.');
            feedback.classList.toggle('text-danger', !!error);
            if (error) input.setAttribute('aria-invalid', 'true'); else input.removeAttribute('aria-invalid');
            return !error;
        }
        input.addEventListener('change', validate);
        form.addEventListener('submit', event => {
            if (event.defaultPrevented) return;
            if (!validate() || !form.checkValidity()) { event.preventDefault(); form.reportValidity(); return; }
            feedback.textContent = 'Đang tìm ảnh… Giữ trang mở cho đến khi có kết quả.';
        });
        window.addEventListener('pageshow', event => {
            if (event.persisted) { input.value = ''; input.setCustomValidity(''); input.removeAttribute('aria-invalid'); }
            validate();
        });
        validate();
    });
})();
