// Yöneticinin yayınladığı duyurular takvimin üstünde tek tek gösterilir.
// Kapatılan duyuru bu tarayıcıda bir daha çıkmaz.

import { fill, h, icon, iconButton, linkify } from "./ui.js";
import { api } from "./api.js";

const STORE_KEY = "takvim.announcements";

const bar = document.getElementById("announcement");
const dismissed = new Set(readDismissed());

let announcements = [];

function readDismissed() {
    try {
        return JSON.parse(localStorage.getItem(STORE_KEY)) ?? [];
    } catch {
        return [];
    }
}

function dismiss(id) {
    dismissed.add(id);

    try {
        localStorage.setItem(STORE_KEY, JSON.stringify([...dismissed].slice(-100)));
    } catch { /* depolama kapalıysa sayfa yenilenene kadar gizli kalır */ }

    render();
}

function render() {
    const [current, ...rest] = announcements.filter((x) => !dismissed.has(x.id));

    bar.hidden = !current;
    if (!current) return;

    bar.classList.remove("is-open");
    fill(bar,
        icon("megaphone"),
        h("div", null,
            h("strong", null, current.title),
            h("p", null, linkify(current.message)),
            rest.length > 0 && h("small", null, `${rest.length} duyuru daha`)),
        iconButton("close", "Duyuruyu kapat", () => dismiss(current.id)));
}

// Küçük ekranda takvime yer kalsın diye kısaltılır; dokununca tamamı açılır
bar.addEventListener("click", (e) => {
    if (!e.target.closest("a, button")) bar.classList.toggle("is-open");
});

export async function loadAnnouncements() {
    try {
        announcements = await api.announcements.list();
        render();
    } catch { /* takvim duyurular olmadan da çalışır */ }
}
