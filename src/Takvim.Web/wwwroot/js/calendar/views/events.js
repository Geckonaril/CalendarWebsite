// Etkinliklerim: kullanıcının bütün etkinliklerinde arama ve filtreleme.
// Arama metni ve filtreler adres satırındadır; yenileme ve geri tuşu
// aynı sonuçları açar.

import { classes, closePopover, fill, h, icon, openPopover } from "../ui.js";
import { api } from "../api.js";
import { calendarOf, categoryOf, changed, prefs, state } from "../state.js";
import { hidePendingDeletes, toEvent } from "../data.js";
import { reportLoad } from "../connection.js";
import {
    addDays, format, formatTimes, fromKey, isSameDay, startOfDay, startOfWeek, toKey
} from "../dates.js";
import { describeRule } from "../recurrence.js";
import { eventProps, listDay } from "./parts.js";

export const label = "Etkinliklerim";

const PAGE_SIZE = 30;

const EMPTY = {
    text: "", calendars: [], categories: [], when: "",
    hasReminder: false, isRecurring: false, period: "upcoming"
};

let query = { ...EMPTY };
let pages = 1;             // yüklenen sayfa sayısı
let counts = null;         // { upcoming, past }
let requestId = 0;
let onQueryChange = () => { };

export const getText = () => query.text;
export const setOnQueryChange = (callback) => { onQueryChange = callback; };

/** Ölçütlerin bir kısmını değiştirir; liste baştan yüklenir. */
export function setQuery(changes) {
    query = { ...query, ...changes };
    pages = 1;
    onQueryChange();
}

const hasFilters = () =>
    query.calendars.length > 0 || query.categories.length > 0 || query.when !== "" ||
    query.hasReminder || query.isRecurring;

const clearFilters = () => setQuery({ ...EMPTY, text: query.text, period: query.period });

// ---------- Adres satırı ----------

export function toParams() {
    const params = new URLSearchParams({ view: "events" });
    const add = (name, value) => value && params.set(name, value);

    add("q", query.text.trim());
    add("calendar", query.calendars.join(","));
    add("category", query.categories.join(","));
    add("when", query.when);
    add("reminder", query.hasReminder && "1");
    add("recurring", query.isRecurring && "1");
    add("period", query.period === "past" && "past");

    return params;
}

export function fromParams(params) {
    const ids = (name) => (params.get(name) ?? "").split(",").map(Number).filter(Number.isInteger).filter(Boolean);

    query = {
        text: (params.get("q") ?? "").slice(0, 100),
        calendars: ids("calendar"),
        categories: ids("category"),
        when: rangeOf(params.get("when")) ? params.get("when") : "",
        hasReminder: params.has("reminder"),
        isRecurring: params.has("recurring"),
        period: params.get("period") === "past" ? "past" : "upcoming"
    };
    pages = 1;
}

// ---------- Tarih filtresi ----------

const RANGES = [["", "Tüm tarihler"], ["today", "Bugün"], ["week", "Bu hafta"], ["month", "Bu ay"], ["year", "Bu yıl"]];

/** Filtrenin [ilk gün, son gün] karşılığı; "2026-12-01..2026-12-31" özel aralıktır. */
function rangeOf(when) {
    const today = startOfDay(new Date());
    const [y, m] = [today.getFullYear(), today.getMonth()];

    if (when === "today") return [today, today];
    if (when === "week") {
        const first = startOfWeek(today, prefs.weekStart);
        return [first, addDays(first, 6)];
    }
    if (when === "month") return [new Date(y, m, 1), new Date(y, m + 1, 0)];
    if (when === "year") return [new Date(y, 0, 1), new Date(y, 11, 31)];

    const [first, last] = (when ?? "").split("..").map(fromKey);
    return first && last && first <= last ? [first, last] : null;
}

function describeRange() {
    const preset = RANGES.find(([value]) => value === query.when);
    if (preset) return query.when ? preset[1] : "Tarih";

    const [first, last] = rangeOf(query.when);
    return isSameDay(first, last) ? format.date(first) : format.date.range(first, last);
}

// ---------- Yükleme ----------

const toRequest = (page) => {
    const range = rangeOf(query.when);

    return {
        q: query.text.trim() || null,
        calendarId: query.calendars,
        categoryId: query.categories,
        from: range?.[0],
        to: range && addDays(range[1], 1),
        hasReminder: query.hasReminder || null,
        isRecurring: query.isRecurring || null,
        period: query.period,
        page,
        pageSize: PAGE_SIZE
    };
};

export async function load() {
    const id = ++requestId;

    state.isLoading = true;
    changed();

    try {
        const responses = await Promise.all(
            Array.from({ length: pages }, (_, i) => api.events.search(toRequest(i + 1))));
        if (id !== requestId) return; // bu arada başka bir şey arandı

        const [first] = responses;
        state.results = responses.flatMap((r) => r.items).map(toEvent);
        counts = { upcoming: first.upcomingCount, past: first.pastCount };
        state.isLoading = false;
        hidePendingDeletes();
        reportLoad("view");
    } catch (error) {
        if (id !== requestId) return;
        state.isLoading = false;
        reportLoad("view", error);
    }
}

/** Listeden çıkılınca yoldaki yanıtlar takvimi etkilemesin. */
export function leave() {
    requestId++;
    state.results = [];
    counts = null;
}

// ---------- Çizim ----------

// Filtre düğmeleri her çizimde yeniden oluşturulmaz; klavye odağı kaybolmasın
const filterButton = (text, onClick, isMenu) => {
    const el = h("button", {
        type: "button", class: "filter", onClick,
        "aria-haspopup": isMenu && "dialog", "aria-pressed": isMenu ? null : "false"
    }, h("span", null, text), isMenu && icon("down"));

    return el;
};

const whenButton = filterButton("Tarih", () => openWhenFilter(), true);
const calendarButton = filterButton("Takvim", () => openListFilter(calendarButton, "Takvimler", "calendars", state.calendars), true);
const categoryButton = filterButton("Kategori", () => openListFilter(categoryButton, "Kategoriler", "categories", state.categories), true);
const reminderButton = filterButton("Hatırlatıcılı", () => setQuery({ hasReminder: !query.hasReminder }));
const recurringButton = filterButton("Tekrarlanan", () => setQuery({ isRecurring: !query.isRecurring }));
const clearButton = h("button", { type: "button", class: "filter is-clear", onClick: clearFilters }, icon("close"), "Temizle");

const periodButton = (period) => h("button", {
    type: "button", onClick: () => query.period !== period && setQuery({ period })
});
const periods = { upcoming: periodButton("upcoming"), past: periodButton("past") };
const PERIOD_NAMES = { upcoming: "Yaklaşan", past: "Geçmiş" };

const list = h("div", { class: "result-list" });
const root = h("div", { class: "list-view" },
    h("div", { class: "list-inner" },
        h("div", { class: "filters", role: "group", "aria-label": "Filtreler" },
            whenButton, calendarButton, categoryButton, reminderButton, recurringButton, clearButton),
        h("div", { class: "segmented periods", role: "group", "aria-label": "Dönem" },
            periods.upcoming, periods.past),
        list));

export function render(stage) {
    if (root.parentElement !== stage) {
        fill(stage, root);
        root.scrollTop = 0;
    }

    renderFilters();

    const items = state.results.filter((ev) => !ev.isDeleted);
    const total = counts?.[query.period] ?? 0;
    const days = Map.groupBy(items, (ev) => toKey(ev.firstDay));

    fill(list,
        [...days].map(([key, events]) => listDay(fromKey(key), events.map(resultItem))),
        counts && items.length === 0 && emptyState(),
        items.length > 0 && state.results.length < total && h("button", {
            type: "button", class: "btn btn-ghost agenda-more", onClick: () => { pages++; load(); }
        }, "Daha fazla göster"));
}

function renderFilters() {
    const set = (button, text, isActive) => {
        button.firstElementChild.textContent = text;
        button.classList.toggle("is-active", isActive);
        if (button.hasAttribute("aria-pressed")) button.setAttribute("aria-pressed", String(isActive));
    };

    // Tek seçimde adı, çoklu seçimde sayısı yazılır
    const summary = (name, ids, find) =>
        ids.length === 0 ? name : ids.length === 1 ? find(ids[0])?.name ?? name : `${name} · ${ids.length}`;

    set(whenButton, describeRange(), query.when !== "");
    set(calendarButton, summary("Takvim", query.calendars, calendarOf), query.calendars.length > 0);
    set(categoryButton, summary("Kategori", query.categories, categoryOf), query.categories.length > 0);
    set(reminderButton, "Hatırlatıcılı", query.hasReminder);
    set(recurringButton, "Tekrarlanan", query.isRecurring);
    clearButton.hidden = !hasFilters();

    for (const [period, button] of Object.entries(periods)) {
        button.setAttribute("aria-pressed", String(period === query.period));
        fill(button, PERIOD_NAMES[period], counts && h("span", { class: "count" }, String(counts[period])));
    }
}

function resultItem(ev) {
    const category = categoryOf(ev.categoryId);
    const words = fold(query.text).split(/\s+/).filter(Boolean);
    const time = ev.allDay ? "Tüm gün"
        : isSameDay(ev.start, ev.end) ? formatTimes(ev) : `${format.time(ev.start)} →`;

    const details = [
        ev.recurrenceRule && describeRule(ev.recurrenceRule, ev.start),
        !isSameDay(ev.firstDay, ev.lastDay) && format.date.range(ev.firstDay, ev.lastDay),
        calendarOf(ev.calendarId)?.name,
        ev.location
    ].filter(Boolean).join(" · ");

    return h("button", eventProps(ev, "agenda-item"),
        h("span", { class: "dot" }),
        h("time", null, time),
        h("span", { class: "agenda-text" },
            h("b", null, highlight(ev.title, words), " ",
                ev.reminders.some((r) => r.isEnabled) && icon("bell")),
            h("small", null, highlight(details, words)),
            matchIn(ev.description, words)),
        category && h("span", { class: "tag", style: { "--c": category.colorHex } }, highlight(category.name, words)));
}

/** Sonuç yoksa diğer dönemi veya ölçütleri kaldırmayı önerir. */
function emptyState() {
    const other = query.period === "upcoming" ? "past" : "upcoming";
    const isFiltered = query.text.trim() !== "" || hasFilters();
    const isNew = !isFiltered && counts[other] === 0;

    return h("div", { class: "empty-state" },
        icon(isFiltered ? "search" : "calendar"),
        h("strong", null, isNew ? "Henüz etkinliğin yok"
            : isFiltered ? "Eşleşen etkinlik bulunamadı"
                : query.period === "upcoming" ? "Yaklaşan etkinliğin yok" : "Geçmiş etkinliğin yok"),
        isNew && h("p", null, "Takvimde boş bir yere tıklayarak ilk etkinliğini ekleyebilirsin."),
        counts[other] > 0 && h("button", {
            type: "button", class: "btn btn-outline", onClick: () => setQuery({ period: other })
        }, other === "past" ? `Geçmişteki ${counts.past} etkinliği göster` : `Yaklaşan ${counts.upcoming} etkinliği göster`),
        counts[other] === 0 && isFiltered && h("button", {
            type: "button", class: "btn btn-outline", onClick: () => setQuery(EMPTY)
        }, "Aramayı ve filtreleri temizle"));
}

// ---------- Eşleşen metni vurgulama ----------

// API ile aynı eşleştirme (SearchText.cs). Harf sayısı değişmediği için
// bulunan yer asıl metinde de aynıdır.
const LETTERS = "ÇçĞğIıİÖöŞşÜüÂâÎîÛû";
const REPLACEMENTS = "ccggiiioossuuaaiiuu";

export const fold = (text) => [...text]
    .map((c) => REPLACEMENTS[LETTERS.indexOf(c)] ?? (c.toLowerCase().length === c.length ? c.toLowerCase() : c))
    .join("");

/** Aranan kelimelerin geçtiği yerleri <mark> içine alır. */
export function highlight(text, words) {
    const folded = fold(text);
    const flags = new Uint8Array(text.length);

    for (const word of words) {
        for (let i = folded.indexOf(word); i !== -1; i = folded.indexOf(word, i + 1)) {
            flags.fill(1, i, i + word.length);
        }
    }

    const parts = [];
    for (let i = 0, start = 0; i < text.length; i++) {
        if (i + 1 < text.length && flags[i] === flags[i + 1]) continue;

        const part = text.slice(start, i + 1);
        parts.push(flags[i] ? h("mark", null, part) : part);
        start = i + 1;
    }

    return parts;
}

/** Kelime açıklamada geçiyorsa çevresindeki metin gösterilir. */
function matchIn(description, words) {
    if (!description) return null;

    const folded = fold(description);
    const index = words.map((word) => folded.indexOf(word)).filter((i) => i !== -1).sort((a, b) => a - b)[0];
    if (index === undefined) return null;

    const start = Math.max(0, index - 40);
    const text = description.slice(start, index + 80).replace(/\s+/g, " ");

    return h("small", { class: "excerpt" },
        start > 0 && "…", highlight(text, words), index + 80 < description.length && "…");
}

// ---------- Filtre balonları ----------

const filterCard = h("div", { class: "popover-card filter-card", role: "dialog", tabindex: -1 });

function openFilter(button, title, ...content) {
    const rect = button.getBoundingClientRect();

    filterCard.setAttribute("aria-label", title);
    fill(filterCard, h("h2", null, title), content);
    openPopover(filterCard, { x: rect.left - 8, y: rect.bottom + 6 });
    filterCard.querySelector("input")?.focus({ preventScroll: true });
}

/** Takvim ve kategorilerde birden çok seçim yapılabilir. */
function openListFilter(button, title, field, items) {
    openFilter(button, title,
        h("div", { class: "filter-options" }, items.map((item) =>
            h("label", { class: "side-item", style: { "--c": item.colorHex } },
                h("input", {
                    type: "checkbox",
                    checked: query[field].includes(item.id),
                    onChange: (e) => setQuery({
                        [field]: e.target.checked
                            ? [...query[field], item.id]
                            : query[field].filter((id) => id !== item.id)
                    })
                }),
                h("span", { class: "name" }, item.name)))));
}

function openWhenFilter() {
    const isCustom = !RANGES.some(([value]) => value === query.when);
    const [first, last] = rangeOf(isCustom ? query.when : "month");
    const input = (value, name) => h("input", { type: "date", class: "form-control", value: toKey(value), "aria-label": name });
    const [from, to] = [input(first, "İlk gün"), input(last, "Son gün")];
    const error = h("p", { class: "field-error", hidden: true });

    const option = (value, name, isChecked) => h("label", null,
        h("input", {
            type: "radio", name: "when", checked: isChecked,
            onChange: () => {
                if (value === "custom") return applyCustom();
                setQuery({ when: value });
                closePopover();
            }
        }), name);

    function applyCustom() {
        const when = `${from.value}..${to.value}`;
        const isValid = rangeOf(when) !== null;

        customOption.firstChild.checked = true;
        error.textContent = from.value && to.value ? "Son gün, ilk günden önce olamaz." : "İki tarihi de seç.";
        error.hidden = isValid;
        if (isValid) setQuery({ when });
    }

    const customOption = option("custom", "Tarih aralığı", isCustom);
    from.addEventListener("change", applyCustom);
    to.addEventListener("change", applyCustom);

    openFilter(whenButton, "Tarih",
        h("div", { class: "radio-list" },
            RANGES.map(([value, name]) => option(value, name, value === query.when)), customOption),
        h("div", { class: "inline-fields" }, from, h("span", null, "–"), to), error);
}
