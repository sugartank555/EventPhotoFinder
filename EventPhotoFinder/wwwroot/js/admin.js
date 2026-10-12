// Keep the Bootstrap offcanvas state and accessibility attributes in sync with desktop navigation.
const adminSidebar = document.getElementById('admin-sidebar');
const adminDesktop = window.matchMedia('(min-width: 992px)');
adminSidebar?.addEventListener('hidden.bs.offcanvas', () => {
    if (adminDesktop.matches) adminSidebar.removeAttribute('aria-hidden');
});
adminDesktop.addEventListener('change', event => {
    if (!adminSidebar) return;
    if (event.matches) {
        bootstrap.Offcanvas.getInstance(adminSidebar)?.hide();
        adminSidebar.removeAttribute('aria-hidden');
    } else if (!adminSidebar.classList.contains('show')) {
        adminSidebar.setAttribute('aria-hidden', 'true');
    }
});
