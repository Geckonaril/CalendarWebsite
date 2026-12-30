// Uygulamanın durumu ve kullanıcının görünüm tercihleri.

import { addDays, startOfDay, daysBetween, toKey } from "./dates.js";

export const DEFAULT_COLOR = "#3563E9";

export const PALETTE = [
    ["#3563E9", "Mavi"],
    ["#0878B8", "Gökyüzü"],
    ["#0B7F78", "Turkuaz"],
    ["#1F8540", "Yeşil"],
    ["#6E7800", "Zeytin"],
    ["#A16600", "Hardal"],
    ["#C44F00", "Turuncu"],
    ["#CC2F40", "Kırmızı"],
    ["#C93084", "Pembe"],
    ["#9238C4", "Mor"],
    ["#6F5AD8", "Lavanta"],
    ["#56637A", "Grafit"]
];

export const state = {
    view: "month",
    date: startOfDay(new Date()),
    calendars: [],
    categories: [],
    events: [],
    results: [],         // "Etkinliklerim" listesindeki etkinlikler
    holidays: new Map(), // "2026-10-29" → [{ name, isHalfDay }]
    draft: null,         // henüz kaydedilmemiş etkinliğin taslağı
    openKey: null,       // ayrıntı balonu açık olan etkinlik
    error: null,
    isLoading: false
};

// ---------- Değişiklik bildirimi ----------

let onChange = () => { };
let isScheduled = false;

export const setRenderer = (render) => { onChange = render; };

/** Ekranı bir sonraki karede yeniler; aynı karedeki çağrılar birleşir. */
export function changed() {
    index = null;
    if (isScheduled) return;

    isScheduled = true;
    requestAnimationFrame(() => {
        isScheduled = false;
        onChange();
    });
}

// ---------- Tercihler (bu tarayıcıda saklanır) ----------

const PREFS_KEY = "takvim.prefs";

export const prefs = {
    theme: "system",
    density: "comfortable",
    view: "month",
    weekStart: 1,
    defaultMinutes: 60,
    showWeekends: true,
    showWeekNumbers: false,
    showHolidays: true,
    dimPast: true,
    isSidebarOpen: true,
    hiddenCategories: [],
    notify: true,             // masaüstü bildirimi
    defaultReminder: 30,      // yeni etkinliğe eklenen hatırlatıcı (dakika); null: yok
    defaultAllDayReminder: -540
};

try {
    Object.assign(prefs, JSON.parse(localStorage.getItem(PREFS_KEY)));
} catch { /* depolama kapalıysa varsayılanlarla devam edilir */ }

export function setPrefs(changes) {
    Object.assign(prefs, changes);

    try {
        localStorage.setItem(PREFS_KEY, JSON.stringify(prefs));
    } catch { /* tercih yalnızca bu oturumda geçerli olur */ }

    applyPrefs();
    changed();
}

const systemDark = matchMedia("(prefers-color-scheme: dark)");

export function applyPrefs() {
    const theme = prefs.theme === "system"
        ? (systemDark.matches ? "dark" : "light")
        : prefs.theme;

    document.documentElement.dataset.bsTheme = theme;
    document.documentElement.dataset.density = prefs.density;
}

systemDark.addEventListener("change", applyPrefs);

// ---------- Sorgular ----------

export const calendarOf = (id) => state.calendars.find((c) => c.id === id);
export const categoryOf = (id) => state.categories.find((c) => c.id === id);
export const defaultCalendar = () =>
    state.calendars.find((c) => c.isDefault) ?? state.calendars[0];

/** Etkinliğin rengi: kendi rengi, yoksa kategorisi, yoksa takvimi. */
export const colorOf = (ev) =>
    ev.colorHex ??
    categoryOf(ev.categoryId)?.colorHex ??
    calendarOf(ev.calendarId)?.colorHex ??
    DEFAULT_COLOR;

// Görünen etkinlikler ve güne göre dizini. Ay ve ajanda her gün için ayrı
// ayrı sorar; dizin olmadan her soruda bütün etkinlikler taranırdı.
let index = null; // { events, byDay: "2026-12-30" → [etkinlik] }

function buildIndex() {
    const hidden = new Set(state.calendars.filter((c) => !c.isVisible).map((c) => c.id));
    const events = state.events.filter((ev) =>
        !ev.isDeleted && !hidden.has(ev.calendarId) &&
        !prefs.hiddenCategories.includes(ev.categoryId));

    const byDay = new Map();
    for (const ev of events) {
        for (let day = ev.firstDay; day <= ev.lastDay; day = addDays(day, 1)) {
            const key = toKey(day);
            if (byDay.has(key)) byDay.get(key).push(ev);
            else byDay.set(key, [ev]);
        }
    }

    return { events, byDay };
}

const getIndex = () => (index ??= buildIndex());

/** Açık takvim ve kategorilerdeki etkinliklerden verilen günlere düşenler. */
export const eventsBetween = (firstDay, lastDay) =>
    getIndex().events.filter((ev) => ev.firstDay <= lastDay && ev.lastDay >= firstDay);

export const eventsOn = (day) => getIndex().byDay.get(toKey(day)) ?? [];

export const eventByKey = (key) =>
    [...state.events, ...state.results].find((ev) => ev.key === key);

export const holidaysOn = (day) =>
    prefs.showHolidays ? state.holidays.get(toKey(day)) ?? [] : [];

export const isPast = (ev) => prefs.dimPast && ev.end < new Date();

/** Bir günden uzun etkinlikler saat çizelgesi yerine üst satırda gösterilir. */
export const isLong = (ev) =>
    ev.allDay || daysBetween(ev.firstDay, ev.lastDay) > 1 ||
    ev.end - ev.start >= 24 * 60 * 60 * 1000;
