// Closes the header user menu on outside click, Escape, or choosing a link.
// Delegated on document so it keeps working across Blazor enhanced navigation.
(() => {
    const openMenus = () => document.querySelectorAll('details.user-menu[open]');

    document.addEventListener('click', e => {
        openMenus().forEach(menu => {
            const outside = !menu.contains(e.target);
            const link = e.target.closest('a.menu-item');
            if (outside || link) menu.removeAttribute('open');
        });
    });

    document.addEventListener('keydown', e => {
        if (e.key !== 'Escape') return;
        openMenus().forEach(menu => {
            menu.removeAttribute('open');
            menu.querySelector('summary')?.focus();
        });
    });
})();