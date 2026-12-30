// Tema sayfa çizilmeden önce uygulanır; aksi hâlde koyu temada sayfa
// açılırken beyaz bir parlama görünür. Bu yüzden modül değildir ve bekletir.
(() => {
    let theme = "system";

    try {
        theme = JSON.parse(localStorage.getItem("takvim.prefs"))?.theme ?? theme;
    } catch { /* depolama kapalı */ }

    if (theme === "system") {
        theme = matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
    }

    document.documentElement.dataset.bsTheme = theme;
})();
