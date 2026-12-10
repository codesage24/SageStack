(() => {
    const key = "SageStack.Theme";
    const system = window.matchMedia("(prefers-color-scheme: dark)");
    let preference;
    try { preference = localStorage.getItem(key); } catch { /* Storage may be disabled. */ }

    function apply() {
        const theme = preference === "dark" || preference === "light"
            ? preference
            : (system.matches ? "dark" : "light");
        document.documentElement.dataset.theme = theme;
    }

    window.toggleSageTheme = () => {
        preference = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
        apply();
        try { localStorage.setItem(key, preference); } catch { /* Keep the choice for this visit. */ }
    };
    system.addEventListener("change", apply);
    window.addEventListener("storage", event => {
        if (event.key === key || event.key === null) {
            preference = event.newValue;
            apply();
        }
    });
    apply();
})();
