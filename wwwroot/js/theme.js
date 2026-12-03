// Light/dark theme.
// A saved choice first, with no saved choice we follow the OS setting.
// Loaded in <head> without defer so the theme is set before first paint (no flash).
(() => {
    const KEY = 'demeter-theme';
    const root = document.documentElement;
    const media = window.matchMedia('(prefers-color-scheme: dark)');

    const read = () => {
        try {
            const value = localStorage.getItem(KEY);
            return value === 'light' || value === 'dark' ? value : null;
        } catch {
            return null;
        }
    };

    const write = value => {
        try { localStorage.setItem(KEY, value); } catch { }
    };

    const effective = () => read() ?? (media.matches ? 'dark' : 'light');

    const apply = () => {
        const theme = effective();
        if (root.dataset.theme !== theme) root.dataset.theme = theme;
    };

    apply();

    // Blazor enhanced navigation can reset attributes on <html>
    new MutationObserver(apply).observe(root, { attributes: true, attributeFilter: ['data-theme'] });

    // Delegated so the toggle keeps working after enhanced navigation.
    document.addEventListener('click', e => {
        if (!e.target.closest('[data-theme-toggle]')) return;
        write(effective() === 'dark' ? 'light' : 'dark');
        apply();
    });

    // Follow OS changes (only matters when nothing is saved) and other tabs' choices.
    media.addEventListener('change', apply);
    window.addEventListener('storage', e => { if (e.key === KEY) apply(); });
})();
