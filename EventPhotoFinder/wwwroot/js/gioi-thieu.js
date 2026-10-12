// Close the mobile menu after following an on-page navigation link.
const introductionMenu = document.getElementById('main-navigation');
introductionMenu?.querySelectorAll('a[href^="/#"]').forEach(link => {
    link.addEventListener('click', () => {
        if (window.matchMedia('(max-width: 991.98px)').matches) {
            bootstrap.Collapse.getOrCreateInstance(introductionMenu, { toggle: false }).hide();
        }
    });
});
