// Zamanı gelen hatırlatmaları gösterir: sayfada bir kart, sayfa arka
// plandaysa ayrıca masaüstü bildirimi. Harici bir bildirim servisi
// kullanılmadığı için Takvim+ bir sekmede açık olmalıdır.

import { fill, h, icon, iconButton } from "./ui.js";
import { api } from "./api.js";
import { colorOf, prefs, setPrefs } from "./state.js";
import { onDataChange, toEvent } from "./data.js";
import { addDays, addMinutes, format, formatTimes, isToday } from "./dates.js";

const SYNC_INTERVAL = 10 * 60000;  // liste sunucudan bu aralıkla yenilenir
const TICK_INTERVAL = 10000;       // zamanı gelen var mı diye bakma aralığı
const LOOK_BACK_HOURS = 24;        // sayfa kapalıyken kaçırılanlar için
const MISSED_LIMIT = 10;           // biten etkinlik en çok bu kadar dakika sonra hatırlatılır
export const SNOOZE_MINUTES = 10;

const container = document.getElementById("alerts");

let occurrences = [];              // önümüzdeki bir günün hatırlatmaları
const cards = new Map();           // hatırlatma anahtarı → { item, el, text }
let openEvent = () => { };

const closeAllButton = h("button", {
    type: "button", class: "btn btn-outline", hidden: true,
    onClick: () => {
        mark([...cards.values()].flatMap((card) => card.item.keys), { closed: true });
        tick();
    }
}, "Tümünü kapat");

// ---------- Sekmeler arasında paylaşılan durum ----------

const STORE_KEY = "takvim.alerts";

/** { anahtar: { notified, closed, snoozedUntil } }; zamanlar milisaniyedir. */
function readStore() {
    try {
        return JSON.parse(localStorage.getItem(STORE_KEY)) ?? {};
    } catch {
        return memoryStore;
    }
}

let memoryStore = {};

function mark(keys, changes) {
    const store = readStore();
    const oldest = Date.now() - 3 * 86400000;

    for (const key of keys) store[key] = { ...store[key], ...changes, at: Date.now() };
    for (const key of Object.keys(store)) if (store[key].at < oldest) delete store[key];

    memoryStore = store;
    try {
        localStorage.setItem(STORE_KEY, JSON.stringify(store));
    } catch { /* depolama kapalıysa durum bu sekmede kalır */ }
}

// Başka sekmede kapatılan veya ertelenen kart burada da kalkar
addEventListener("storage", (e) => { if (e.key === STORE_KEY) tick(); });

// ---------- Zamanı gelenleri bulma ----------

const keyOf = (x) => `${x.reminderId}@${x.remindAtUtc}`;

export async function sync() {
    const now = new Date();

    try {
        const list = await api.reminders.list(addMinutes(now, -LOOK_BACK_HOURS * 60), addDays(now, 1));

        occurrences = list
            .filter((x) => x.isEnabled)
            .map((x) => ({ key: keyOf(x), remindAt: new Date(x.remindAtUtc), event: toEvent(x.event) }));
        tick();
    } catch { /* bağlantı yoksa eldeki listeyle devam edilir */ }
}

/** Etkinlik başına en son hatırlatma; öncekiler onunla birlikte görülmüş sayılır. */
function findDue() {
    const now = Date.now();
    const store = readStore();
    const due = new Map();

    for (const x of occurrences) {
        const { closed, snoozedUntil } = store[x.key] ?? {};
        const isOver = +x.event.end + MISSED_LIMIT * 60000 < now;

        if (+x.remindAt > now || closed || snoozedUntil > now || (isOver && !snoozedUntil)) continue;

        const keys = due.get(x.event.key)?.keys ?? [];
        due.set(x.event.key, { ...x, keys: [...keys, x.key] }); // liste zaman sırasındadır
    }

    return [...due.values()];
}

function tick() {
    const due = findDue();

    for (const [key, card] of cards) {
        if (due.some((x) => x.key === key)) continue;
        card.el.remove();
        cards.delete(key);
    }

    for (const item of due) {
        const card = cards.get(item.key) ?? showCard(item);
        card.text.textContent = whenText(item.event);

        if (readStore()[item.key]?.notified) continue;
        mark(item.keys, { notified: true });
        notify(item.event.title, {
            body: [whenText(item.event), formatTimes(item.event), item.event.location].filter(Boolean).join(" · "),
            tag: item.key,
            onClick: () => openEvent(item.event, cards.get(item.key)?.el)
        });
    }

    closeAllButton.hidden = cards.size < 3;
}

/** "10 dakika sonra", "Şimdi başlıyor", "5 dakika önce başladı" */
function whenText(ev) {
    if (ev.allDay) return isToday(ev.start) ? "Bugün, tüm gün" : `${format.dayMonth(ev.start)}, tüm gün`;

    const minutes = Math.round((ev.start - Date.now()) / 60000);
    const amount = Math.abs(minutes);
    const length = amount < 60 ? `${amount} dakika`
        : amount < 1440 ? [`${Math.floor(amount / 60)} saat`, amount % 60 && `${amount % 60} dakika`].filter(Boolean).join(" ")
            : `${Math.round(amount / 1440)} gün`;

    if (minutes === 0) return "Şimdi başlıyor";
    if (minutes > 0) return `${length} sonra`;
    return ev.end < new Date() ? "Az önce bitti" : `${length} önce başladı`;
}

// ---------- Sayfadaki kart ----------

function showCard(item) {
    const { event: ev, keys } = item;
    const text = h("strong");
    const close = () => { mark(keys, { closed: true }); tick(); };

    const el = h("section", { class: "alert-card", role: "alert", style: { "--c": colorOf(ev) } },
        h("header", null, icon("bell"), text, iconButton("close", "Kapat", close)),
        h("button", { type: "button", class: "alert-event", onClick: () => { openEvent(ev, el); close(); } },
            h("b", null, ev.title),
            h("span", null, [ev.allDay ? null : formatTimes(ev), ev.location].filter(Boolean).join(" · "))),
        h("footer", null,
            h("button", {
                type: "button", class: "btn btn-ghost",
                onClick: () => {
                    mark(keys, { snoozedUntil: Date.now() + SNOOZE_MINUTES * 60000, notified: false });
                    tick();
                }
            }, `${SNOOZE_MINUTES} dk ertele`),
            h("button", { type: "button", class: "btn btn-primary", onClick: close }, "Tamam")));

    container.append(el);

    const card = { item, el, text };
    cards.set(item.key, card);
    return card;
}

// ---------- Masaüstü bildirimi ----------

/** "granted", "denied", "default" veya tarayıcı desteklemiyorsa "unsupported" */
export const permission = () =>
    "Notification" in window && isSecureContext ? Notification.permission : "unsupported";

export const canNotify = () => prefs.notify && permission() === "granted";

/** İzin ister; kullanıcının bir düğmeye basmasıyla çağrılmalıdır. */
export async function enableNotifications() {
    if (permission() === "default") await Notification.requestPermission();
    setPrefs({ notify: true });
    return canNotify();
}

function notify(title, { body, tag, onClick, isTest }) {
    // Sayfa zaten önündeyse kart yeterlidir
    if (!canNotify() || (document.hasFocus() && !isTest)) return;

    try {
        const notification = new Notification(title, { body, tag, lang: "tr", icon: "/favicon.ico" });

        notification.onclick = () => {
            window.focus();
            notification.close();
            onClick?.();
        };
    } catch { /* Android'de yalnızca sayfadaki kart gösterilir */ }
}

export const sendTestNotification = () => notify("Takvim+ bildirimi", {
    body: "Hatırlatmaların bu şekilde görünecek.", tag: "test", isTest: true
});

// ---------- Başlangıç ----------

/** onOpen(ev, el): karttaki veya bildirimdeki etkinliğe tıklanınca. */
export function initNotifier(onOpen) {
    openEvent = onOpen;
    onDataChange(sync);
    fill(container, closeAllButton);

    setInterval(tick, TICK_INTERVAL);
    setInterval(sync, SYNC_INTERVAL);
    sync();
}
